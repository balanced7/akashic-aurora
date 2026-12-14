import {build} from 'esbuild';
import {readFile,writeFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
const bundle=await build({entryPoints:['Runtime/harmony-entry.mjs'],bundle:true,format:'iife',platform:'neutral',minify:true,write:false,target:'es2022',metafile:true});
const hash=data=>createHash('sha256').update(data).digest('hex');
await writeFile('Assets/harmony.js',bundle.outputFiles[0].contents);
await writeFile('Assets/harmony-provenance.json',JSON.stringify({sha256:hash(bundle.outputFiles[0].contents),inputs:await Promise.all(Object.keys(bundle.metafile.inputs).map(async path=>({path,sha256:hash(await readFile(path))})))},null,2));
console.log('Harmony worker bundled: '+bundle.outputFiles[0].contents.length+' bytes');
