// SPDX-License-Identifier: GPL-2.0-or-later
import test from 'node:test';
import assert from 'node:assert/strict';
import { Client } from '@modelcontextprotocol/sdk/client/index.js';
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js';
import { fileURLToPath } from 'node:url';
import os from 'node:os';
import path from 'node:path';

test('real MCP initialize, tool discovery, disconnected status, and invalid speed', async () => {
  const client = new Client({ name: 'protocol-test', version: '1.0.0' });
  const transport = new StdioClientTransport({ command: process.execPath, args: [fileURLToPath(new URL('../server.mjs', import.meta.url)), '--root', path.join(os.tmpdir(), 'dolphin-nonexistent-test')] });
  try {
    await client.connect(transport);
    const { tools } = await client.listTools();
    assert.equal(tools.length, 6);
    const status = await client.callTool({ name: 'dolphin_status', arguments: {} });
    assert.equal(JSON.parse(status.content[0].text).connected, false);
    const rejected = await client.callTool({ name: 'dolphin_control', arguments: { action: 'speed', speed: .001 } });
    assert.equal(rejected.isError, true);
    assert.match(rejected.content[0].text, /Speed must/);
  } finally { await client.close(); }
});
