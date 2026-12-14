import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import * as THREE from 'three';
await import('../Runtime/instruments.mjs');
const I=JSON.stringify([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);
let time=0;
const notes=Array.from({length:88},(_,i)=>({midi:i+21,velocity:0,strike:-100,strikeId:0,held:false,sounding:false,level:0,dip:0}));
const frame=(o,dt=1/60)=>JSON.parse(nativeFrame(dt,time+=dt,JSON.stringify({pedal:false,notes}),I,I,1600,900,JSON.stringify(o)));
nativeInit('glass-piano');
const objects=nativeDebug().drawables;
const bed=objects.find(o=>o.name==='Cosmic soundboard'),wood=objects.find(o=>o.name==='crystal-soundboard');
assert(bed&&wood,'native scene includes both static bed drawables');
assert.equal(bed.geometry,wood.geometry,'the original aperture is reused');
assert(!bed.visible&&wood.visible,'old settings retain wood');
const geometry=bed.geometry,material=bed.material,objectCount=objects.length,textureCount=nativeDebug().textures.length;
for(let cycle=0;cycle<4;cycle++)for(const soundboard of ['nebula','midnight','galaxy','observatory','wood']){
  const f=frame({soundboard});assert.equal(bed.visible,soundboard!=='wood');assert.equal(wood.visible,soundboard==='wood');
  assert.equal(bed.material,material);assert.equal(bed.geometry,geometry);assert.equal(nativeDebug().drawables.length,objectCount);assert.equal(nativeDebug().textures.length,textureCount);
  assert.equal(f.meshes.filter(m=>m.id===objects.indexOf(bed)||m.id===objects.indexOf(wood)).filter(m=>m.visible).length,1);
}
frame({soundboard:'observatory',spaceBrightness:.7,spaceDepth:1.3,spaceStars:.4,spaceClouds:1.2,spaceSpeed:.6});
const u=bed.material.uniforms;assert.equal(u.uGain.value,.7);assert.equal(u.uDepth.value,1.3);assert.equal(u.uStars.value,.4);assert.equal(u.uClouds.value,1.2);
const phase=u.uTime.value;frame({soundboard:'observatory',motion:false});assert.equal(u.uTime.value,phase);
frame({soundboard:'observatory',motion:false});assert.equal(u.uTime.value,phase);
frame({soundboard:'observatory',spaceSpeed:0});assert.equal(u.uTime.value,phase);
frame({soundboard:'observatory',spaceSpeed:1});assert(u.uTime.value>phase);
notes[39]={...notes[39],velocity:100,strike:time,strikeId:1,held:true,sounding:true,level:.8};
for(let i=0;i<40;i++)frame({soundboard:'observatory',motion:false});
assert(u.uPulse.value.y>0,'existing note envelope illuminates the bed');
const held=u.uPulse.value.y;notes[39]={...notes[39],held:false,sounding:false,level:0};
for(let i=0;i<300;i++)frame({soundboard:'observatory',motion:false});assert(u.uPulse.value.y<held*.01,'release returns to idle');
// Eye must be transformed through the complete instrument hierarchy.
const group=nativeDebug().handle.group;group.position.set(6,3,-8);group.rotation.y=.37;group.scale.set(1.2,.8,.9);nativeDebug().scene.updateMatrixWorld(true);
const camera=new THREE.PerspectiveCamera();camera.position.set(40,30,20);camera.updateMatrixWorld(true);
camera.matrixWorld.makeRotationY(.91).setPosition(40,30,20);camera.matrixWorldInverse.copy(camera.matrixWorld).invert();
const beforeWorld=camera.matrixWorld.toArray(),beforeInverse=camera.matrixWorldInverse.toArray();
bed.onBeforeRender(null,null,camera);const expected=new THREE.Vector3(40,30,20).applyMatrix4(bed.matrixWorld.clone().invert());assert(u.uEye.value.distanceTo(expected)<1e-6);
assert.deepEqual(camera.matrixWorld.toArray(),beforeWorld);assert.deepEqual(camera.matrixWorldInverse.toArray(),beforeInverse);
const flows=objects.filter(o=>o.name.startsWith('Crystal body flow: '));assert.equal(flows.length,4);
for(const bodyFlow of ['tide','rune','veins','lattice','off','veins']){
 frame({soundboard:'midnight',bodyFlow});assert(flows.every(o=>o.visible===(bodyFlow!=='off')));
 assert.equal(nativeDebug().drawables.length,objectCount);assert.equal(nativeDebug().textures.length,textureCount);
}
frame({bodyFlow:'veins',bodyGlow:0});assert(flows.every(o=>!o.visible));
frame({bodyFlow:'veins',motion:false});const flowPhase=flows[0].material.uniforms.uPhase.value;
frame({bodyFlow:'veins',motion:false});assert.equal(flows[0].material.uniforms.uPhase.value,flowPhase);
for(const o of flows){assert(o.material.depthTest&&!o.material.depthWrite);assert.equal(o.material.side,THREE.FrontSide);}
const wrapped=flows[0].material.uniforms.uPhase;wrapped.value=400*Math.PI-.001;
frame({bodyFlow:'veins'},.002);assert(Math.abs(wrapped.value-.001)<1e-8);
assert(Math.abs(Math.sin(.315*400*Math.PI)-Math.sin(0))<1e-10);
frame({soundboard:'invalid',spaceBrightness:NaN,spaceDepth:-10,spaceStars:1e9,spaceClouds:null,spaceSpeed:Infinity});
assert(!bed.visible&&wood.visible);for(const name of ['uGain','uDepth','uStars','uClouds','uTime'])assert(Number.isFinite(u[name].value),name+' stays finite');
const {createSpaceSoundboard}=await import('../../../arsenal/web/piano/instruments/space-soundboard.js');
const parent=new THREE.Group(),originalMaterial=new THREE.MeshBasicMaterial(),originalGeometry=new THREE.PlaneGeometry();
const original=new THREE.Mesh(originalGeometry,originalMaterial);parent.add(original);let freedGeometry=0,freedWood=0;
originalGeometry.addEventListener('dispose',()=>freedGeometry++);originalMaterial.addEventListener('dispose',()=>freedWood++);
const effect=createSpaceSoundboard(THREE,{mesh:original,wood:originalMaterial});effect.configure({soundboard:'observatory'});effect.dispose();effect.dispose();
assert.equal(parent.children.length,1);assert.equal(original.material,originalMaterial);assert(original.visible);assert.equal(freedGeometry,0);assert.equal(freedWood,0);
const manifest=JSON.parse(await readFile(new URL('../Assets/collection/catalog.json',import.meta.url),'utf8'));
for(const filename of ['space-soundboard.js','space-soundboard-shader.mjs','space-observatory-shader.mjs','crystal-body-flow.js','crystal-body-flow-shader.mjs']){
 const input=manifest.inputs.find(i=>i.path.endsWith('/'+filename));assert(input,filename+' is bundled');const bytes=await readFile(new URL('../'+input.path,import.meta.url));assert.equal(createHash('sha256').update(bytes).digest('hex'),input.sha256,filename+' is fresh');
}
console.log('PASS native space bed: static topology, live switching, preserved aperture, local eye, bounded controls, note/release, pause, disposal and bundled source hashes');
