import * as fs from 'node:fs/promises';
import path from 'node:path';
import net from 'node:net';
import {createHash} from 'node:crypto';

// The OS owns this lock; process exit releases it without a stale-file takeover.
// builder.lock is only a readable PID receipt for the launcher.
export async function acquirePreviewLock(root) {
  const canonical = await fs.realpath(root);
  const key = createHash('sha256').update(process.platform === 'win32' ? canonical.toLowerCase() : canonical).digest('hex').slice(0, 32);
  const endpoint = process.platform === 'win32' ? '\\\\.\\pipe\\arsenal-piano-preview-' + key : path.join(canonical, 'builder.sock');
  const server = net.createServer(socket => socket.destroy());
  await new Promise((resolve, reject) => {
    server.once('error', e => reject(new Error('Cannot acquire preview builder ownership: ' + e.message)));
    server.listen({path: endpoint, exclusive: true}, resolve);
  });
  const receipt = path.join(canonical, 'builder.lock'), owner = String(process.pid);
  try { await fs.writeFile(receipt, owner); }
  catch (e) { await new Promise(resolve => server.close(resolve)); throw e; }
  return async () => {
    // Keep OS ownership until the advisory receipt is removed.
    try { if (await fs.readFile(receipt, 'utf8') === owner) await fs.unlink(receipt); } catch (e) { if (e.code !== 'ENOENT') console.error(e.message); }
    await new Promise(resolve => server.close(resolve));
  };
}
