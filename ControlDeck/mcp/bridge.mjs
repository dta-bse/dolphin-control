// SPDX-License-Identifier: GPL-2.0-or-later
import fs from 'node:fs/promises';
import path from 'node:path';
import { randomUUID } from 'node:crypto';
import { setTimeout as delay } from 'node:timers/promises';

export class Bridge {
  constructor(root) {
    this.base = path.resolve(root, 'Dolphin-x64', 'User', 'Config', 'ControlDeck');
  }
  async endpoint() {
    let e;
    try { e = JSON.parse(await fs.readFile(path.join(this.base, 'endpoint.json'), 'utf8')); }
    catch { throw new Error('Dolphin Control is not connected. Start the custom Dolphin build; stock Dolphin has no live bridge.'); }
    if (e.protocol !== 1 || e.transport !== 'local-file-queue' || !Number.isInteger(e.pid) ||
        !/^[a-f0-9-]{72}$/i.test(e.token ?? '') ||
        path.dirname(path.resolve(e.directory ?? '')) !== this.base ||
        !/^[a-f0-9]{32}$/i.test(path.basename(e.directory))) throw new Error('Invalid local Dolphin endpoint.');
    try { process.kill(e.pid, 0); } catch (err) { if (err.code !== 'EPERM') throw new Error('The Dolphin endpoint is stale. Restart the custom Dolphin build.'); }
    return e;
  }
  async call(method, params = {}, timeout = 6000) {
    const e = await this.endpoint();
    const id = randomUUID();
    const request = path.join(e.directory, `${id}.request.json`);
    const response = path.join(e.directory, `${id}.response.json`);
    const temporary = request + '.tmp';
    try {
      await fs.writeFile(temporary, JSON.stringify({ id, token: e.token, method, params, expires_at: Date.now() + Math.min(timeout, 8000) }), { flag: 'wx', mode: 0o600 });
      await fs.rename(temporary, request);
      const deadline = Date.now() + timeout;
      while (Date.now() < deadline) {
        try {
          const stat = await fs.stat(response);
          if (stat.size > 4 * 1024 * 1024) throw new Error('Dolphin response exceeds the size limit.');
          const reply = JSON.parse(await fs.readFile(response, 'utf8'));
          if (reply.id !== id) throw new Error('Mismatched Dolphin response.');
          if (reply.error) throw new Error(String(reply.error));
          return reply.result;
        } catch (err) { if (err.code !== 'ENOENT') throw err; }
        await delay(35);
      }
      throw new Error('Dolphin did not answer. A modal dialog or busy emulator may be blocking its event loop.');
    } finally {
      await Promise.all([temporary, request, response].map(file => fs.rm(file, { force: true }).catch(() => {})));
    }
  }
}
