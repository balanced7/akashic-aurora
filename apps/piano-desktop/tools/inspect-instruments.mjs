import * as THREE from 'three';
import {RoundedBoxGeometry} from 'three/addons/geometries/RoundedBoxGeometry.js';
import {createCanvas} from '@napi-rs/canvas';
import {writeFile} from 'node:fs/promises';
import {INSTRUMENTS} from '../../../arsenal/web/piano/instruments/catalog.js';
globalThis.document={createElement:()=>createCanvas(1,1)};
const black=m=>[1,3,6,8,10].includes(m%12),white=[0,-1,1,-1,2,3,-1,4,-1,5,-1,6],bc={1:.9,3:2.1,6:3+6/7,8:5,10:3+22/7};
const keyX=m=>Math.floor(m/12)*7+(black(m)?bc[m%12]:white[m%12]+.5)-38;
const report=[];
for(const entry of INSTRUMENTS.filter(x=>x.id!=='page')){
 try{
 const instrument=(await import(`../../../arsenal/web/piano/instruments/${entry.id}.js`)).default;
 const scene=new THREE.Scene();const ctx={THREE,RoundedBoxGeometry,scene,keyX,isBlack:black,KEY:{first:21,last:108},span:{left:-26,right:26,keyFront:3.1,keyBack:-3.1,keyTop:0,railY:1.12},framing:{w:1440,h:900,dpr:1},options:entry.id==='glass-piano'?{glass:'crystal',lid:'long',desk:true,underkey:'off'}:{},noteColor:(m,v,c)=>c.setHSL(((m%12)*7%12)/12,.85,.5),ornamentalMotion:()=>true};
 const handle=instrument.create(ctx);handle.resize?.(ctx.framing);handle.update(1/60,0,{pressed:new Map(),sounding:new Map(),notes:[],pedal:false});scene.updateMatrixWorld(true);
 const meshes=[];scene.traverse(o=>{if(!o.geometry)return;const m=o.material;meshes.push({name:o.name,type:o.type,visible:o.visible,count:o.count,attrs:Object.fromEntries(Object.entries(o.geometry.attributes).map(([n,a])=>[n,{size:a.itemSize,count:a.count,instance:!!a.isInstancedBufferAttribute}])),material:m.type,custom:!!m.onBeforeCompile&&m.onBeforeCompile.toString()!==THREE.Material.prototype.onBeforeCompile.toString(),uniforms:m.uniforms?Object.fromEntries(Object.entries(m.uniforms).map(([n,u])=>[n,typeof u.value==='number'?u.value:u.value?.constructor.name])):null});});
 report.push({...entry,keySpan:instrument.keySpan,stage:handle.stage??handle.stageHints,views:handle.views,meshes});handle.dispose?.();
 }catch(e){report.push({...entry,error:e.stack});}
}
await writeFile(new URL('../artifacts/instrument-inventory.json',import.meta.url),JSON.stringify(report,null,2));
console.log(report.map(x=>({id:x.id,error:x.error,meshes:x.meshes?.length,shaders:x.meshes?.filter(m=>m.material==='ShaderMaterial').length})));
