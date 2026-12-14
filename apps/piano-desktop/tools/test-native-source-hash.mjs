import * as fs from 'node:fs/promises';
import path from 'node:path';
import os from 'node:os';
import assert from 'node:assert/strict';
import {nativeSourceHash} from './native-source-hash.mjs';

const root = await fs.mkdtemp(path.join(os.tmpdir(), 'arsenal-native-hash-'));
const app = path.join(root, 'apps/piano-desktop'), engine = path.join(root, 'apps/arsenal-engine');
try {
  await fs.mkdir(app, {recursive: true}); await fs.mkdir(engine);
  for (const name of ['piano-core', 'piano-scripting', 'arsenal-engine-d3d12', 'piano-d3d12']) await fs.mkdir(path.join(root, 'apps', name));
  await fs.writeFile(path.join(app, 'Main.cs'), 'app');
  await fs.writeFile(path.join(engine, 'Engine.cs'), 'engine');
  const first = await nativeSourceHash(app);
  assert.equal(await nativeSourceHash(app), first);
  await fs.writeFile(path.join(engine, 'Engine.cs'), 'changed engine');
  const changed = await nativeSourceHash(app); assert.notEqual(changed, first);
  await fs.rename(path.join(engine, 'Engine.cs'), path.join(engine, 'Renamed.cs'));
  const renamed = await nativeSourceHash(app); assert.notEqual(renamed, changed);
  for (const ignored of ['obj', 'bin', 'Tests']) {
    await fs.mkdir(path.join(engine, ignored));
    await fs.writeFile(path.join(engine, ignored, 'Generated.cs'), 'ignored');
  }
  assert.equal(await nativeSourceHash(app), renamed);
  await fs.writeFile(path.join(app, 'Main.cs'), 'changed app');
  assert.notEqual(await nativeSourceHash(app), renamed);
  for (const name of ['piano-core', 'piano-scripting', 'arsenal-engine-d3d12', 'piano-d3d12']) {
    const before = await nativeSourceHash(app);
    await fs.writeFile(path.join(root, 'apps', name, 'Runtime.cs'), name);
    assert.notEqual(await nativeSourceHash(app), before);
  }
  const shader = path.join(root, 'apps/piano-d3d12/display.hlsl');
  const beforeShader = await nativeSourceHash(app);
  await fs.writeFile(shader, 'first shader');
  const addedShader = await nativeSourceHash(app); assert.notEqual(addedShader, beforeShader);
  await fs.writeFile(shader, 'edited shader');
  assert.notEqual(await nativeSourceHash(app), addedShader);
  const lab = path.join(root, 'apps/piano-render-lab');
  await fs.mkdir(path.join(lab, 'Shaders'), {recursive: true});
  for (const linked of ['PianoAsset.cs', 'PianoStudyRenderer.cs', 'Shaders/piano-study.hlsl']) {
    const before = await nativeSourceHash(app);
    const file = path.join(lab, linked);
    await fs.writeFile(file, 'linked source');
    const added = await nativeSourceHash(app); assert.notEqual(added, before);
    await fs.writeFile(file, 'edited linked source');
    assert.notEqual(await nativeSourceHash(app), added);
    await fs.unlink(file);
    assert.equal(await nativeSourceHash(app), before);
  }
  const beforeDiagnostic = await nativeSourceHash(app);
  await fs.writeFile(path.join(lab, 'DiagnosticOnly.cs'), 'not linked into desktop');
  assert.equal(await nativeSourceHash(app), beforeDiagnostic);
  console.log('PASS native source hashing: shared edits, app edits, HLSL, linked scene sources, renames, stable reads, ignored build/test/diagnostic output');
} finally {
  // mkdtemp created this exact directory; do not recurse through an arbitrary input.
  const target = path.resolve(root), parent = path.resolve(os.tmpdir());
  if (path.dirname(target) !== parent || !path.basename(target).startsWith('arsenal-native-hash-')) throw Error('Invalid cleanup path');
  await fs.rm(target, {recursive: true, force: true});
}
