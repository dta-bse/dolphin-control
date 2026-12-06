// SPDX-License-Identifier: GPL-2.0-or-later
// Run only against an isolated, stopped development instance: this checks speed setters.
import assert from 'node:assert/strict';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';
import { fileURLToPath } from 'node:url';
import { Bridge } from './bridge.mjs';

const at = process.argv.indexOf('--root');
if (at < 0) throw Error('Supply --root for an isolated development instance.');
const root = process.argv[at + 1];
const client = new Client({ name: 'native-integration-check', version: '1' });
await client.connect(new StdioClientTransport({ command: process.execPath, args: [fileURLToPath(new URL('./server.mjs', import.meta.url)), '--root', root] }));
const invoke = async (name, args = {}) => {
  const result = await client.callTool({ name, arguments: args });
  if (result.isError) throw Error(result.content[0].text);
  return JSON.parse(result.content[0].text);
};
try {
  const first = await invoke('dolphin_status');
  assert.equal(first.connected, true, JSON.stringify(first));
  assert.equal(first.state, 'stopped', 'Use an isolated instance with no running game.');
  await invoke('dolphin_control', { action: 'speed', speed: 20.5 });
  assert.equal((await invoke('dolphin_status')).speed, 20.5);
  await invoke('dolphin_control', { action: 'speed', speed: 0 });
  assert.equal((await invoke('dolphin_status')).speed, 0);
  await invoke('dolphin_control', { action: 'speed', speed: 1 });
  const reload = await invoke('dolphin_control', { action: 'reload_controls' });
  const native = new Bridge(root);
  assert.deepEqual(await native.call('library'), []);
  await assert.rejects(native.call('speed_set', { speed: -1 }), /Speed must/);
  console.log(JSON.stringify({ passed: true, native_status: first, speed_roundtrip: [20.5, 0, 1], profile_reload: reload, invalid_speed_rejected: true }));
} finally { await client.close(); }
