// Build-time only: preserve the authored instrument meshes; no JS ships in the app.
import * as THREE from 'three';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { createCanvas } from '@napi-rs/canvas';
import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { gzipSync } from 'node:zlib';
import { fileURLToPath } from 'node:url';
const source = new URL('../../../arsenal/web/piano/instruments/glass-piano.js', import.meta.url);
const original = await readFile(source, 'utf8');
globalThis.document = { createElement: tag => {
  if (tag !== 'canvas') throw new Error(`Unexpected DOM dependency: ${tag}`);
  return createCanvas(1, 1);
}};
const { default: instrument } = await import(source.href);
const scene = new THREE.Scene();
const black = m => [1,3,6,8,10].includes(m % 12);
const whiteOffset = [0,-1,1,-1,2,3,-1,4,-1,5,-1,6];
const blackCenter = {1:.9,3:2.1,6:3+6/7,8:5,10:3+22/7};
const keyX = m => Math.floor(m/12)*7 + (black(m) ? blackCenter[m%12] : whiteOffset[m%12]+.5) - 38;
const handle = instrument.create({THREE, scene, keyX, isBlack:black,
  KEY:{first:21,last:108}, span:{left:-26,right:26},
  options:{glass:'crystal',lid:'long',desk:true,underkey:'off'},
});
handle.update(1/60,0,{pressed:new Map(),sounding:new Map(),notes:[],pedal:false});
scene.updateMatrixWorld(true);
const visible = o => { for(let p=o;p;p=p.parent) if(!p.visible) return false; return true; };
const visibleOn = new Set(); scene.traverse(o=>{if(visible(o)) visibleOn.add(o);});
handle.setOptions({lid:'off'});
const lid = new Set(); scene.traverse(o=>{if(visibleOn.has(o)&&!visible(o)) lid.add(o);});
handle.setOptions({lid:'long'}); scene.updateMatrixWorld(true);
const list = [];
const arr = a => Array.from(a, n => Number(n.toFixed(7)));
const m4 = new THREE.Matrix4();
scene.traverse(o=>{
  if(!o.isMesh || !visible(o)) return;
  const g=o.geometry, mat=o.material;
  if(Array.isArray(mat)) throw new Error('Material groups need an explicit export implementation');
  // The hidden etch and under-key shader surfaces have no rest geometry to export.
  if(mat.isShaderMaterial && !g.attributes.aParam) return;
  if(mat.map && mat.transparent && !mat.transmission) return;
  const string=!!g.attributes.aParam;
  const kind = string?'strings':o.isInstancedMesh?
    (g.attributes.aGlow?'hammerHead':o.count===88?'hammer':o.count===68?'damper':o.count===3?'pedal':'static'):'static';
  const vertices=[];
  if(!g.attributes.normal && !string) g.computeVertexNormals();
  for(let i=0;i<g.attributes.position.count;i++) {
    const fields=string?['position','aBase','aDir','aParam','aVib']:['position','normal'];
    for(const f of fields) {
      const a=g.attributes[f];
      for(let k=0;k<a.itemSize;k++) vertices.push(a.array[i*a.itemSize+k]);
    }
    if(!string) {
      vertices.push(g.attributes.aTip?.getX(i)??0);
      const uv=new THREE.Vector2(g.attributes.uv?.getX(i)??0,g.attributes.uv?.getY(i)??0);
      if(mat.map){mat.map.updateMatrix();uv.applyMatrix3(mat.map.matrix);}
      vertices.push(uv.x,uv.y);
    }
  }
  const matrices=[],notes=[];
  for(let i=0;i<(o.isInstancedMesh?o.count:1);i++) {
    if(o.isInstancedMesh) {o.getMatrixAt(i,m4); m4.premultiply(o.matrixWorld);}
    else m4.copy(o.matrixWorld);
    matrices.push(...m4.elements); notes.push(['hammer','hammerHead','damper'].includes(kind)?i:0);
  }
  list.push({name:o.name||`${kind}-${list.length}`,kind,lid:lid.has(o),
    vertices:arr(vertices),indices:g.index?Array.from(g.index.array):Array.from({length:g.attributes.position.count},(_,i)=>i),
    matrices:arr(matrices),notes,color:mat.color?arr(mat.color.toArray()):[1,1,1],
    metalness:mat.metalness??0,roughness:mat.roughness??.6,
    glass:!!mat.transmission,opacity:mat.opacity??1,wood:!!mat.map&&!mat.transparent,
    texturePng:mat.map?.image?.toBuffer?mat.map.image.toBuffer('image/png').toString('base64'):null});
});
for(const isBlack of [false,true]) {
  const g=new RoundedBoxGeometry(isBlack?.56:.94,isBlack?.64:.8,isBlack?3.95:6.2,3,isBlack?.06:.07);
  const v=[], matrices=[],notes=[];
  for(let i=0;i<g.attributes.position.count;i++) v.push(...['position','normal'].flatMap(n=>[g.attributes[n].getX(i),g.attributes[n].getY(i),g.attributes[n].getZ(i)]),0,0,0);
  for(let m=21;m<=108;m++) if(black(m)===isBlack) {
    m4.makeTranslation(keyX(m),isBlack?.52-.32:-.4,isBlack?-3.1+3.95/2:0);
    matrices.push(...m4.elements);notes.push(m-21);
  }
  list.push({name:isBlack?'Black keys':'Ivory keys',kind:'key',lid:false,vertices:arr(v),
    indices:g.index?Array.from(g.index.array):Array.from({length:g.attributes.position.count},(_,i)=>i),
    matrices:arr(matrices),notes,color:new THREE.Color(isBlack?0x0b0c10:0xe8e4db).toArray(),
    metalness:0,roughness:isBlack?.24:.3,glass:false,opacity:1,wood:false});
}
const counts={...handle.info}; delete counts.underKey;
if(counts.hammers!==88||counts.strings!==229||counts.dampers!==68||counts.pedals!==3)
  throw new Error(`Instrument topology changed: ${JSON.stringify(counts)}`);
for(const [kind,count] of [['hammer',88],['hammerHead',88],['damper',68],['pedal',3],['key',88]])
  if(list.filter(x=>x.kind===kind).reduce((s,x)=>s+x.notes.length,0)!==count) throw new Error(`Bad ${kind} mapping`);
const asset={version:2,threeVersion:THREE.REVISION,exporterVersion:2,source:'arsenal/web/piano/instruments/glass-piano.js',
  sha256:createHash('sha256').update(original).digest('hex'),counts,meshes:list};
const target=new URL('../Assets/crystal.scene.json.gz',import.meta.url);
await mkdir(new URL('../Assets/',import.meta.url),{recursive:true});
const data=gzipSync(JSON.stringify(asset),{level:9}); await writeFile(target,data);
console.log(JSON.stringify({asset:fileURLToPath(target),bytes:data.length,counts,
  meshes:list.map(x=>({name:x.name,kind:x.kind,vertices:x.vertices.length/(x.kind==='strings'?15:9),instances:x.notes.length,glass:x.glass,lid:x.lid}))},null,2));
