import assert from 'node:assert/strict';
import * as THREE from 'three';
import {noteRgb,noteColor} from '../Runtime/palette.mjs';
import {prepareShader} from '../Runtime/shaders.mjs';
const luminance=c=>.2126*c[0]+.7152*c[1]+.0722*c[2];
const results=[];
for(const palette of ['Prism','Aurora','Ember']){
 const colors=Array.from({length:12},(_,pc)=>noteRgb(pc,palette));
 const light=colors.map(luminance),spread=Math.max(...light)/Math.min(...light);
 assert.ok(spread<1.8,`${palette} pitch brightness spread ${spread}`);
 assert.ok(colors.every(c=>c.every(x=>Number.isFinite(x)&&x>=0)));
 const white=colors.reduce((s,c)=>s+Math.min(...c)/Math.max(...c),0)/12;
 assert.ok(white<.05,`${palette} pastel contamination ${white}`);
 assert.equal(new Set(colors.map(c=>c.join(','))).size,12);
 for(let midi=21;midi<=108;midi++)for(const velocity of [1,64,100,127]){
  assert.equal(noteRgb(midi,palette),noteRgb(midi+12,palette),'cached octave identity');
  const target=new THREE.Color();assert.equal(noteColor(midi,velocity,target,palette),target);
  assert.deepEqual(target.toArray(),noteRgb(midi,palette));
 }
 results.push({palette,brightnessSpread:spread,meanWhiteFraction:white});
}
// An activating string must never dim while its gray base gives way to color.
// Independent energy budget: removed base <= 80% of the added note energy.
const base=[.15,.155,.17],baseY=luminance(base);
for(const palette of ['Prism','Aurora','Ember'])for(let pc=0;pc<12;pc++)for(const gain of [1,2.4]){
 let previous=baseY;
 for(let step=0;step<=1000;step++){
  const light=noteRgb(pc,palette).map(x=>x*step/250*gain),noteY=luminance(light);
  const result=base.map((x,i)=>x*(1-.8*noteY/Math.max(baseY+noteY,.00001))+light[i]),y=luminance(result);
  assert.ok(y>=baseY-1e-12&&y>=previous-1e-12,'note activation must brighten monotonically');previous=y;
 }
}
// Shader injection must respect each material's environment weight without
// scaling or disabling direct lighting. Test the expanded shader, not its template.
const object=new THREE.Mesh(new THREE.BoxGeometry(),new THREE.MeshPhysicalMaterial({metalness:1,clearcoat:.2}));
const shader=prepareShader(THREE,object,{DirectionalLight:2});
const fragment=shader.fragment??shader.fragmentShader;
assert.ok(fragment.includes('studioStrength*nativeEnvironmentWeight'));
assert.ok(fragment.includes('RE_Direct'));
assert.ok(fragment.includes('clearcoatRadiance += nativeStudio'));
console.log(JSON.stringify({paletteCases:3*88*4,results,materialShader:'environment weight and direct lighting coexist'},null,2));
