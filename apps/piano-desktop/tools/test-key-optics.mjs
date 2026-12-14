import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
await import('../Runtime/instruments.mjs');
const I=JSON.stringify([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);
const notes=Array.from({length:88},(_,i)=>({midi:i+21,velocity:0,strike:-100,strikeId:0,held:false,sounding:false,level:0,dip:0}));
const frame=options=>JSON.parse(nativeFrame(1/60,1,JSON.stringify({pedal:false,notes}),I,I,1600,900,JSON.stringify(options)));
nativeInit('page');
const objects=nativeDebug().drawables,emission=objects.filter(o=>o.name.startsWith('Native key emission atlas'));
const mist=objects.find(o=>o.name==='keyboard-contour-lit-mist'),water=objects.find(o=>o.name==='Native key caustics atlas');
assert.equal(emission.length,2);
assert(emission[0].renderOrder<emission[1].renderOrder,'black tops overwrite occluded ivory emission');
for(const source of emission){
  const keys=objects.find(o=>o.name===(source.name.endsWith('black')?'Ebony keys':'Ivory keys'));
  assert.equal(source.instanceMatrix,keys.instanceMatrix,'depression and world pose are shared');
  assert.equal(source.geometry,keys.geometry,'same physical key surface');
  assert.equal(source.material.uniforms.kmFieldPhase,keys.material._nativeUniforms.kmFieldPhase);
  assert.equal(source.material.uniforms.kmFieldGlow,keys.material._nativeUniforms.kmFieldGlow);
}
for(const id of ['copper-prism','tidal-caustics','opal-vault']){
  frame({keyLook:id});assert(mist.visible&&emission.every(e=>e.visible));assert.equal(water.visible,id==='tidal-caustics');
  const u=emission[0].material.uniforms,depth=u.kmFieldDepth.value;
  frame({keyLook:id,keyOpticalDepth:.5});assert.equal(u.kmFieldDepth.value,depth*.5);
  for(const off of [{keyPatternGlow:0},{keyPatternStrength:0},{keyMist:0}]){
    frame({keyLook:id,...off});assert(!mist.visible&&emission.every(e=>!e.visible),'disabled source has no lit fog');
  }
  frame({keyLook:id,keyPatternGlow:0});assert.equal(water.visible,id==='tidal-caustics','water refraction remains when emission is off');
  frame({keyLook:id,motion:false});const phase=u.kmFieldPhase.value;
  frame({keyLook:id,motion:false});assert.equal(u.kmFieldPhase.value,phase);
  notes[39]={...notes[39],held:true,level:1,dip:1};frame({keyLook:id});
  const key=objects.find(o=>o.name==='Ivory keys');assert(key.geometry.attributes.aNativeActivity.array.some(v=>v===1));
  notes[39]={...notes[39],held:false,level:0,dip:0};
}
for(const id of ['original','copper-contours','jade-river']){
  frame({keyLook:id});assert(!mist.visible&&!water.visible&&emission.every(e=>!e.visible),'old presets incur no optical passes');
}
const manifest=JSON.parse(await readFile(new URL('../Assets/collection/catalog.json',import.meta.url),'utf8'));
for(const file of ['key-optics.mjs','key-lit-mist.js','key-optics-shader.mjs','key-water-shader.mjs','key-field-shader.mjs','key-caustics.js']){
  const input=manifest.inputs.find(i=>i.path.endsWith('/'+file));assert(input,file+' is in native bundle');
  const bytes=await readFile(new URL('../'+input.path,import.meta.url));assert.equal(createHash('sha256').update(bytes).digest('hex'),input.sha256,file+' is fresh');
}
console.log('PASS native optics: physical source sharing, black-key occlusion order, light gating, depth, pause, activity, old presets, bundled source hashes');
