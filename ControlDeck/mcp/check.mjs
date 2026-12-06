// SPDX-License-Identifier: GPL-2.0-or-later
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';
import { fileURLToPath } from 'node:url';

const at = process.argv.indexOf('--root');
const root = at >= 0 ? process.argv[at + 1] : 'C:\\Dolphin';
const client = new Client({ name: 'dolphin-connection-check', version: '0.1.0' });
await client.connect(new StdioClientTransport({ command: process.execPath, args: [fileURLToPath(new URL('./server.mjs', import.meta.url)), '--root', root] }));
try {
  const tools = await client.listTools();
  const status = JSON.parse((await client.callTool({ name: 'dolphin_status', arguments: {} })).content[0].text);
  const libraryResult = await client.callTool({ name: 'dolphin_library', arguments: {} });
  if (libraryResult.isError) throw new Error(libraryResult.content[0].text);
  const library = JSON.parse(libraryResult.content[0].text);
  console.log(JSON.stringify({ mcp: 'connected', tools: tools.tools.map(t => t.name), dolphin: status, games: library.Games?.map(g => ({ id: g.Id, title: g.Title, platform: g.Platform, mode: g.Mode, layout: g.Layout, players: g.Players, devices: g.Devices })) }, null, 2));
} finally { await client.close(); }
