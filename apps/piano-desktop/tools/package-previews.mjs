import {readFile,writeFile,mkdir} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import {resolve,join} from 'node:path';
import {KEY_LOOK_PRESETS} from '../Runtime/key-effects.mjs';
const source=process.argv[2];if(!source)throw Error('Usage: node tools/package-previews.mjs <verified native catalog directory>');
const root=resolve(source),receipt=JSON.parse(await readFile(join(root,'verification.json'),'utf8'));
const hash=bytes=>createHash('sha256').update(bytes).digest('hex');
if(receipt.hardwareMidiEnabled!==false||receipt.runtimeSha256!==hash(await readFile(new URL('../Assets/instruments.js',import.meta.url))))throw Error('Preview render must be hardware-free and match the current runtime bundle');
const catalog=JSON.parse(await readFile(new URL('../Assets/collection/catalog.json',import.meta.url),'utf8'));
const names=[...catalog.instruments.map(i=>'instrument-'+i.id),'key-original',...KEY_LOOK_PRESETS.map(p=>'key-'+p.id),...['glass','flow','inlay','holo','aurora','circuit','prism','piping','velvet','current','gold','opal','ember'].map(s=>'scale-'+s),...['runes','clockwork','ogham','zodiac'].map(s=>'rune-'+s),'space-observatory'];
const destination=new URL('../Assets/Previews/',import.meta.url);await mkdir(destination,{recursive:true});const files=[];
for(const name of names){const row=receipt.rows.find(r=>r.name===name);if(!row||row.nonFinite!==0||row.width!==564||row.height!==300)throw Error('Missing successful render '+name);const bytes=await readFile(join(root,name+'.png'));await writeFile(new URL(name+'.png',destination),bytes);files.push({name,sha256:hash(bytes),width:row.width,height:row.height});}
await writeFile(new URL('catalog.json',destination),JSON.stringify({runtimeSha256:receipt.runtimeSha256,renderer:'Native OpenGL / linear HDR scene / SDR preview capture',files},null,2));
console.log(`Packaged ${files.length} verified native preview images.`);
