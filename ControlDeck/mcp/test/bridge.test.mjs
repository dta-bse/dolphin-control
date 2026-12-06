// SPDX-License-Identifier: GPL-2.0-or-later
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import { Bridge } from '../bridge.mjs';

test('native request correlation, authentication, error propagation and cleanup', async () => {
  const root = await fs.mkdtemp(path.join(os.tmpdir(), 'dolphin-bridge-'));
  const base = path.join(root, 'Dolphin-x64', 'User', 'Config', 'ControlDeck');
  const directory = path.join(base, 'a'.repeat(32));
  await fs.mkdir(directory, { recursive: true });
  const token = 'a'.repeat(36) + 'b'.repeat(36);
  await fs.writeFile(path.join(base, 'endpoint.json'), JSON.stringify({ protocol: 1, transport: 'local-file-queue', pid: process.pid, token, directory }));
  const bridge = new Bridge(root);
  let seen;
  const timer = setInterval(async () => {
    for (const name of await fs.readdir(directory)) {
      if (!name.endsWith('.request.json')) continue;
      const file = path.join(directory, name);
      try {
        const request = JSON.parse(await fs.readFile(file, 'utf8'));
        await fs.rm(file);
        seen = request;
        const reply = request.method === 'reject' ? { error: 'Invalid speed' } : { result: { speed: request.params.speed } };
        await fs.writeFile(file.replace('.request.json', '.response.json'), JSON.stringify({ id: request.id, ...reply }));
      } catch (e) { if (e.code !== 'ENOENT') throw e; }
    }
  }, 10);
  try {
    assert.deepEqual(await bridge.call('speed_set', { speed: 20.5 }), { speed: 20.5 });
    assert.equal(seen.token, token);
    assert.ok(seen.expires_at > Date.now());
    await assert.rejects(bridge.call('reject'), /Invalid speed/);
    assert.deepEqual(await fs.readdir(directory), []);
  } finally { clearInterval(timer); await fs.rm(root, { recursive: true, force: true }); }
});

test('endpoint cannot redirect writes outside the local bridge directory', async () => {
  const root = await fs.mkdtemp(path.join(os.tmpdir(), 'dolphin-bridge-'));
  const base = path.join(root, 'Dolphin-x64', 'User', 'Config', 'ControlDeck');
  await fs.mkdir(base, { recursive: true });
  await fs.writeFile(path.join(base, 'endpoint.json'), JSON.stringify({ protocol: 1, transport: 'local-file-queue', pid: process.pid, token: 'a'.repeat(72), directory: path.join(root, 'a'.repeat(32)) }));
  try { await assert.rejects(new Bridge(root).endpoint(), /Invalid local/); }
  finally { await fs.rm(root, { recursive: true, force: true }); }
});
