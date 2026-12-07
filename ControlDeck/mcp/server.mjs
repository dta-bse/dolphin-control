// SPDX-License-Identifier: GPL-2.0-or-later
import { Server } from '@modelcontextprotocol/sdk/server/index.js';
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js';
import { CallToolRequestSchema, ListToolsRequestSchema } from '@modelcontextprotocol/sdk/types.js';
import fs from 'node:fs/promises';
import path from 'node:path';
import { execFile, spawn } from 'node:child_process';
import { promisify } from 'node:util';
import { randomUUID } from 'node:crypto';
import { Bridge } from './bridge.mjs';

const exec = promisify(execFile);
const at = process.argv.indexOf('--root');
const root = path.resolve(at >= 0 ? process.argv[at + 1] : process.env.DOLPHIN_ROOT || 'C:\\Dolphin');
const bridge = new Bridge(root);
const panel = path.join(root, 'Panel', 'DolphinPanel.exe');
const object = (properties = {}, required = []) => ({ type: 'object', properties, required, additionalProperties: false });
const game = { type: 'string', pattern: '^[A-Z0-9]{6}$', description: 'Installed game ID, for example RZTE01. Use library first.' };
const tools = [
  { name: 'dolphin_status', description: 'Read native Dolphin connection, current game, pause state and exact speed. No input automation.', inputSchema: object(), annotations: { readOnlyHint: true } },
  { name: 'dolphin_library', description: 'List games installed on this PC and available controller modes. No game bytes leave this PC.', inputSchema: object(), annotations: { readOnlyHint: true } },
  { name: 'dolphin_set_mode', description: 'Choose a saved controller preset, such as resort-bowling or sports-tennis, and reload it through the native bridge. Preserves player devices unless supplied. Does not navigate the in-game sport menus.', inputSchema: object({ game_id: game, mode: { type: 'string', pattern: '^[a-z0-9-]+$' }, players: { type: 'integer', minimum: 1, maximum: 4 }, devices: { type: 'array', items: { type: 'integer', minimum: 0, maximum: 3 }, minItems: 4, maxItems: 4 } }, ['game_id', 'mode']) },
  { name: 'dolphin_control', description: 'Direct native controls: pause, resume, exact live speed (0 means unlimited), reload controller profiles, launch an installed library path, stop, or save/load a numbered savestate. Use only actions requested by the owner.', inputSchema: object({ action: { enum: ['pause', 'resume', 'speed', 'reload_controls', 'launch', 'stop', 'save_state', 'load_state'] }, speed: { type: 'number', minimum: 0, maximum: 1000 }, slot: { type: 'integer', minimum: 1, maximum: 10 }, path: { type: 'string' } }, ['action']) },
  { name: 'dolphin_game_settings', description: 'Read or save per-game speed, graphics and master audio. Wii Sports USA revision 1 also supports independent music muting. Saved settings apply on the next game launch; use dolphin_control for live speed.', inputSchema: object({ game_id: game, speed: { type: 'number', minimum: 0, maximum: 1000 }, shader: { type: 'string', maxLength: 80 }, resolution: { type: 'integer', minimum: 1, maximum: 12 }, wireframe: { type: 'boolean' }, remove_fog: { type: 'boolean' }, show_fps: { type: 'boolean' }, show_speed: { type: 'boolean' }, vsync: { type: 'boolean' }, muted: { type: 'boolean' }, volume: { type: 'integer', minimum: 0, maximum: 100 }, mute_music: { type: 'boolean' } }, ['game_id']) },
  { name: 'dolphin_open_panel', description: 'Open the installed Dolphin Control Panel when the owner asks to see it. No mouse or keyboard automation.', inputSchema: object() }
];
async function panelCommand(command) {
  const directory = path.join(root, 'Panel', 'Requests');
  await fs.mkdir(directory, { recursive: true });
  const file = path.join(directory, `${randomUUID()}.mcp.json`);
  try {
    await fs.writeFile(file, JSON.stringify(command), { flag: 'wx', mode: 0o600 });
    try { await exec(panel, ['--mcp-command', file], { windowsHide: true, timeout: 20000 }); }
    catch (error) { throw new Error('Panel command failed: ' + error.message); }
    const reply = JSON.parse(await fs.readFile(file + '.result.json', 'utf8'));
    if (reply.Error) throw new Error(reply.Error);
    return reply;
  } finally {
    await Promise.all([file, file + '.result.json'].map(f => fs.rm(f, { force: true }).catch(() => {})));
  }
}
async function call(name, args = {}) {
  if (!tools.some(t => t.name === name)) throw new Error('Unknown tool.');
  if (args.game_id && !/^[A-Z0-9]{6}$/.test(args.game_id)) throw new Error('Invalid game ID.');
  if ('speed' in args && (typeof args.speed !== 'number' || !Number.isFinite(args.speed) || (args.speed !== 0 && (args.speed < .05 || args.speed > 1000)))) throw new Error('Speed must be 0 or 0.05 through 1000.');
  if (name === 'dolphin_status') {
    try { return { connected: true, ...await bridge.call('status') }; }
    catch (e) { return { connected: false, reason: e.message, panel_installed: await fs.access(panel).then(() => true, () => false) }; }
  }
  if (name === 'dolphin_library') return panelCommand({ Operation: 'library' });
  if (name === 'dolphin_set_mode') {
    const result = await panelCommand({ Operation: 'mode', GameId: args.game_id, Mode: args.mode, Players: args.players, Devices: args.devices });
    try {
      const status = await bridge.call('status');
      result.Live = status.game_id === args.game_id ? await bridge.call('controls_reload') : false;
      if (!result.Live) result.NextStep = 'Saved for the next launch of this game.';
    }
    catch (e) { result.Live = false; result.NextStep = 'Saved on disk. Start the custom Dolphin build, or click Sync controls once in the current panel.'; }
    return result;
  }
  if (name === 'dolphin_game_settings') {
    const fields = { speed: 'Speed', shader: 'Shader', resolution: 'Resolution', wireframe: 'Wireframe', remove_fog: 'RemoveFog', show_fps: 'ShowFps', show_speed: 'ShowSpeed', vsync: 'VSync', muted: 'Muted', volume: 'Volume', mute_music: 'MusicMuted' };
    const command = { GameId: args.game_id, ReadOnly: !Object.keys(fields).some(k => k in args) };
    for (const [key, target] of Object.entries(fields)) if (key in args) command[target] = args[key];
    const saved = await panelCommand({ Operation: 'settings', Lab: command });
    if (saved.Success === false) throw new Error(saved.Error || 'Could not save game preferences.');
    if ('volume' in args || 'muted' in args) {
      try {
        await bridge.call('game_audio_set', { game_id: args.game_id, muted: saved.Preferences.Muted, volume: saved.Volume });
        saved.MasterAudioLive = true;
      } catch { saved.MasterAudioLive = false; }
    }
    return saved;
  }
  if (name === 'dolphin_open_panel') {
    await fs.access(panel);
    const child = spawn(panel, [], { detached: true, stdio: 'ignore', windowsHide: false });
    await new Promise((resolve, reject) => { child.once('spawn', resolve); child.once('error', reject); });
    child.unref(); return { opened: true };
  }
  const methods = { pause: ['paused_set', { paused: true }], resume: ['paused_set', { paused: false }], speed: ['speed_set', { speed: args.speed }], reload_controls: ['controls_reload', {}], launch: ['launch', { path: args.path }], stop: ['stop', {}], save_state: ['savestate_save', { slot: args.slot }], load_state: ['savestate_load', { slot: args.slot }] };
  if (!methods[args.action]) throw new Error('Unknown action.');
  return bridge.call(...methods[args.action]);
}
const server = new Server({ name: 'dolphin-control', version: '0.1.1' }, { capabilities: { tools: {} } });
server.setRequestHandler(ListToolsRequestSchema, async () => ({ tools }));
server.setRequestHandler(CallToolRequestSchema, async request => {
  try { return { content: [{ type: 'text', text: JSON.stringify(await call(request.params.name, request.params.arguments)) }] }; }
  catch (e) { return { isError: true, content: [{ type: 'text', text: e.message }] }; }
});
await server.connect(new StdioServerTransport());
