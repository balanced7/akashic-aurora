import * as fs from 'node:fs/promises';
import path from 'node:path';
import {createHash} from 'node:crypto';

// Native dependencies are outside the visual hot-reload boundary. Changes require
// a new host; the watcher must notice shared runtime changes as well as app code.
export async function nativeSourceHash(app) {
  const repo = path.resolve(app, '../..');
  const found = [];
  async function visit(directory) {
    for (const entry of await fs.readdir(directory, {withFileTypes: true})) {
      if (entry.isSymbolicLink() || ['Tests', 'node_modules', 'bin', 'obj', 'artifacts', '.live-preview'].includes(entry.name)) continue;
      const name = path.join(directory, entry.name);
      if (entry.isDirectory()) await visit(name);
      else if (['.cs', '.csproj', '.props', '.targets', '.hlsl'].includes(path.extname(name))) found.push(name);
    }
  }
  await visit(app);
  for (const dependency of ['arsenal-engine', 'piano-core', 'piano-scripting', 'arsenal-engine-d3d12', 'piano-d3d12']) await visit(path.join(repo, 'apps', dependency));
  for (const name of ['PianoAsset.cs', 'PianoStudyRenderer.cs', 'Shaders/piano-study.hlsl']) {
    const linked = path.join(repo, 'apps/piano-render-lab', name);
    try { await fs.access(linked); found.push(linked); } catch (e) { if (e.code !== 'ENOENT') throw e; }
  }
  const hash = createHash('sha256');
  for (const name of found.sort()) {
    const data = await fs.readFile(name);
    hash.update(path.relative(repo, name).replaceAll(path.sep, '/') + '\0' + data.length + '\0');
    hash.update(data);
  }
  return hash.digest('hex');
}
