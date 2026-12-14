import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {gunzipSync} from 'node:zlib';
import {createCanvas} from '@napi-rs/canvas';
import vm from 'node:vm';
globalThis.document={createElement:()=>createCanvas(1,1)};
await import('../Runtime/instruments.mjs');
const identity=JSON.stringify([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);
let checks=0;
const input=(midis,strikeId=1)=>JSON.stringify({pedal:false,chord:midis.length?{name:'C',nns:'',key:''}:null,notes:Array.from({length:88},(_,i)=>({midi:i+21,velocity:100,strike:midis.includes(i+21)?0:-1e9,strikeId:midis.includes(i+21)?strikeId:0,held:midis.includes(i+21),sounding:midis.includes(i+21),level:midis.includes(i+21)?.8:0,dip:midis.includes(i+21)?1:0}))});
const frame=(t,midis,id=1)=>JSON.parse(nativeFrame(1/60,t,input(midis,id),identity,identity,1440,900,'{}'));
const catalogue=JSON.parse(nativeCatalog());assert.equal(catalogue.length,16);checks++;
const nativeCatalogue=await readFile(new URL('../Core/InstrumentCatalog.cs',import.meta.url),'utf8');assert.deepEqual([...nativeCatalogue.matchAll(/new\("([^"]+)","([^"]+)"/g)].map(m=>({id:m[1],name:m[2]})),catalogue,'native menu catalogue parity');
for(const {id}of catalogue){
 const init=JSON.parse(nativeInit(id));const baked=JSON.parse(gunzipSync(await readFile(new URL(`../Assets/collection/${id}.json.gz`,import.meta.url))));
 assert.equal(init.meshes.length,baked.meshes.length,id+' topology');assert.equal(nativeDebug().handle.group.visible,true,id+' activated');
 for(const texture of baked.textures){if(texture.data)assert.equal(texture.data.length,texture.width*texture.height*texture.channels,id+' texture size');else assert(texture.png?.startsWith('iVBOR'),id+' canvas PNG');}
 for(const texture of baked.textures){assert.equal(typeof texture.minFilter,'number',id+' minification metadata');assert.equal(typeof texture.mipmaps,'boolean',id+' mipmap metadata');if(texture.float&&texture.channels===2)assert.equal(texture.mipmaps,false,id+' DFG LUT stays non-mipmapped');}
 for(const mesh of baked.meshes){for(const a of mesh.attributes)assert(a.data.every(Number.isFinite),id+' finite '+a.name);if(mesh.fragmentShader.includes('uniform sampler2D dfgLUT')){const tex=baked.textures.find(t=>t.id===mesh.uniforms.dfgLUT.texture);assert(tex?.float&&tex.channels===2&&tex.width===16,id+' DFG LUT');}if(mesh.name.includes('strings'))assert(mesh.blending===5||mesh.transparent,id+' strings blend');}
 frame(0,[60,64,67]);for(let i=1;i<=60;i++)frame(i/60,[60,64,67]);const held=frame(1.1,[60,64,67]);assert.equal(held.chord,'C',id+' chord');
 assert.equal(frame(1.2,[]).chord,'',id+' rest');checks+=4;
 console.log('PASS '+id+' assets, finite attributes, chord/hold/release');
}
assert(JSON.parse(nativeInit('suitcase-ep')).meshes.filter(x=>x.visible).length>3,'suitcase body is visible');checks++;
nativeInit('light-deepseek-orrery');const bands=nativeDebug().drawables.find(o=>o.geometry.attributes.aPlume);frame(0,[]);const glowBefore=bands.geometry.attributes.aGlow.array[39];frame(.1,[60]);frame(.2,[60]);assert(bands.geometry.attributes.aGlow.array[39]>glowBefore,'active Orrery bands react to notes');checks++;
nativeInit('page');nativeFrame(1/60,0,input([]),identity,identity,800,1200,'{}');nativeInit('light-deepseek-orrery');let resized=0;const resize=nativeDebug().handle.resize;nativeDebug().handle.resize=f=>{resized++;assert.equal(f.w,800);assert.equal(f.h,1200);resize(f);};nativeFrame(1/60,.1,input([60]),identity,identity,800,1200,'{}');assert.equal(resized,1,'new instrument receives current viewport even at unchanged dimensions');assert.equal(nativeDebug().drawables.find(o=>o.material.uniforms?.uScale).material.uniforms.uScale.value,600,'Orrery point size follows framebuffer height');checks+=2;
nativeInit('light-vandor-ornithopter');const first=frame(0,[60]);const a=first.meshes.find(m=>m.id===nativeDebug().drawables.findIndex(o=>o.name==='wing-membranes'));const b=first.meshes.find(m=>m.id===nativeDebug().drawables.findIndex(o=>o.name==='wing-light'));assert(a.attributes.some(x=>x.name==='aState')&&b.attributes.some(x=>x.name==='aState'));checks++;
for(let i=1;i<=60;i++)frame(i/60,[60]);const wing=nativeDebug().drawables.find(o=>o.name==='wing-membranes');const strike=wing.geometry.attributes.aStrike;assert(strike.array[39*strike.itemSize]>.5,'held wing strike age must advance');checks++;
frame(1.1,[60],2);assert(strike.array[39*strike.itemSize]<.1,'new strike resets wing age');checks++;
console.log(`${checks} collection checks passed`);
const uprightAssets=JSON.parse(gunzipSync(await readFile(new URL('../Assets/collection/upright.json.gz',import.meta.url))));
assert(uprightAssets.textures.some(t=>t.anisotropy===8&&t.mipmaps&&t.minFilter===1008),'upright keeps authored trilinear anisotropic surface texture');
const crystalAssets=JSON.parse(gunzipSync(await readFile(new URL('../Assets/collection/glass-piano.json.gz',import.meta.url))));
assert(crystalAssets.meshes.some(m=>m.fragmentShader.includes('fwidth(vAcross)')),'crystal strings filter at the fragment footprint');
assert(!crystalAssets.meshes.some(m=>m.fragmentShader.includes('smoothstep(1.0, 0.86, d)')),'remove undefined inverted string smoothstep');
// Exercise the actual isolated bundle without Node's DOM/performance conveniences.
const sandbox=vm.createContext({});vm.runInContext(await readFile(new URL('../Assets/instruments.js',import.meta.url),'utf8'),sandbox);
for(const {id}of catalogue){sandbox.nativeInit(id);const next=JSON.parse(sandbox.nativeFrame(1/60,1,input([60,64,67]),identity,identity,1440,900,'{}'));assert.equal(next.chord,'C');console.log('PASS isolated runtime '+id);}

const source=await readFile(new URL('../Runtime/instruments.mjs',import.meta.url),'utf8');assert(!source.includes('Theory.detect')&&!source.includes('installReader'),'rendering has no harmony evaluator');
const cached=JSON.parse(input([60,64,67]));cached.chord={name:'Dm11',nns:'',key:'D minor'};assert.equal(JSON.parse(sandbox.nativeFrame(1/60,2,JSON.stringify(cached),identity,identity,1440,900,'{}')).chord,'Dm11','instrument consumes the worker result without re-analysis');
