import {readFile,writeFile,readdir} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import {build} from 'esbuild';
const root=new URL('../../../',import.meta.url),assets=new URL('../Assets/',import.meta.url);
const receipt=[];
async function read(path){const bytes=await readFile(new URL(path,root));receipt.push({path,sha256:createHash('sha256').update(bytes).digest('hex')});return bytes.toString('utf8');}
const chunks=[];
for(const file of (await readdir(new URL('design/vfx-chunks/',root))).filter(f=>f.endsWith('.glsl')).sort()){
 const text=await read('design/vfx-chunks/'+file),lines=text.split(/\r?\n/),header=lines.filter(l=>l.startsWith('//!')).map(l=>l.slice(3)).join('\n');
 chunks.push({...JSON.parse(header),body:lines.filter(l=>!l.startsWith('//!')).join('\n').trim()});
}
const compositions=JSON.parse(await read('design/vfx-compositions.json')),graphs=JSON.parse(await read('design/vfx-graphs.json'));
await read('scripts/vfx-codegen.js');await read('arsenal/web/glsl/modlib.js');
await writeFile(new URL('vfx-catalog.json',assets),JSON.stringify({chunks,compositions,graphs,receipt},null,2));
const bundle=await build({entryPoints:[new URL('../Runtime/vfx-studio.mjs',import.meta.url).pathname.replace(/^\/(\w:)/,'$1')],bundle:true,platform:'neutral',format:'iife',minify:true,write:false,target:'es2022'});
await writeFile(new URL('vfx-studio.js',assets),bundle.outputFiles[0].contents);
console.log(`VFX: ${chunks.length} original chunks, ${Object.keys(compositions).length} compositions, ${Object.keys(graphs).length} graphs`);
