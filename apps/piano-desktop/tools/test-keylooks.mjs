import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {KEY_LOOK_PRESETS,resolveScale} from '../Runtime/key-effects.mjs';
import {SCALES} from '../Runtime/scales.mjs';
await import('../Runtime/instruments.mjs');
let checks=0;const I=JSON.stringify([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);
let notes=Array.from({length:88},(_,i)=>({midi:i+21,velocity:0,strike:-100,strikeId:0,held:false,sounding:false,level:0,dip:0}));
const frame=(time,options={})=>JSON.parse(nativeFrame(1/60,time,JSON.stringify({pedal:false,notes}),I,I,853,479,JSON.stringify(options)));
nativeInit('page');const topology=nativeDebug().drawables.length;
for(const p of KEY_LOOK_PRESETS){const f=frame(1,{keyLook:p.id});assert.equal(nativeDebug().keyEffects.look,p.id);assert.equal(f.meshes.length,topology);assert.equal(nativeDebug().keyEffects.groups,2);assert(f.meshes.every(m=>m.matrix.every(Number.isFinite)));checks++;}
const cs=await readFile(new URL('../Core/KeyboardLooks.cs',import.meta.url),'utf8');for(const p of KEY_LOOK_PRESETS)assert(cs.includes('"'+p.id+'"'));checks++;
notes[39]={...notes[39],velocity:100,strike:2,strikeId:1,level:.6};frame(2.01,{keyLook:'engraved-resonance'});assert.equal(nativeDebug().keyEffects.strikes,1,'released sub-frame tap');
notes[39].strikeId=2;frame(2.01,{keyLook:'engraved-resonance'});assert.equal(nativeDebug().keyEffects.strikes,2,'same-clock restrike');
frame(2.03,{keyLook:'engraved-resonance'});assert.equal(nativeDebug().keyEffects.strikes,2,'sustained identity');checks+=3;
notes[39].strikeId=3;notes[39].strike=3;frame(3,{keyLook:'jade-river',motion:false});const phase=nativeDebug().keyEffects.phase;frame(3.1,{keyLook:'jade-river',motion:false});assert.equal(nativeDebug().keyEffects.phase,phase);frame(3.2,{keyLook:'jade-river'});assert.equal(nativeDebug().keyEffects.strikes,2,'no delayed burst on resume');checks+=2;
for(const s of SCALES)for(let tonic=0;tonic<12;tonic++){const r=resolveScale({scaleChoice:s.id,scaleTonic:tonic},null,3);assert.equal(r.tonic,tonic);assert.deepEqual(Array.from({length:12},(_,n)=>n).filter(n=>r.mask&(1<<n)),s.intervals.map(n=>(n+tonic)%12).sort((a,b)=>a-b));checks++;}
const harmony={time:4,status:'Ready',mode:{status:'Likely',id:'dorian',tonic:2}};
assert(resolveScale({},harmony,4.1).mask);for(const h of [{...harmony,time:1},{...harmony,status:'Listening'},{...harmony,mode:{...harmony.mode,status:'Possible'}}])assert.equal(resolveScale({},h,4.1).mask,0);assert.equal(resolveScale({scaleHighlight:false},harmony,4.1).mask,0);checks+=5;
frame(4,{scaleChoice:'ionian',scaleTonic:0});const data=nativeDebug().keyEffects.scales.flat();assert(data.some((v,i)=>i%4===1&&v===2));assert(data.some((v,i)=>i%4===1&&v===0));checks++;
for(const style of ['glass','flow','inlay','holo','aurora','circuit','prism','piping','velvet','current','gold','opal','ember']){frame(4,{keyLook:'jade-river',scaleChoice:'ionian',scaleTonic:0,scaleStyle:style});assert.deepEqual(nativeDebug().keyEffects.scaleWeights,[Number(style==='current'),Number(style==='current')]);checks++;}
for(const held of [true,false]){notes[39]={...notes[39],held,sounding:true,level:.02};frame(4,{scaleChoice:'ionian',scaleTonic:0});const d=nativeDebug().keyEffects.scales.flat();assert(d.some((v,i)=>i%4===2&&Math.abs(v-(held?1:.85))<1e-6));checks++;}
for(const group of nativeDebug().keyEffects.scales)for(let j=0;j<group.length;j+=8){assert.equal(group[j+3],0,'top face');assert.equal(group[j+7],1,'front face');}checks++;
nativeInit('glass-piano');frame(4,{underkey:'both',runes:'clockwork'});assert.equal(nativeDebug().handle.info.underKey.mode,'both');assert.equal(nativeDebug().handle.info.underKey.set,'clockwork');checks++;
console.log(`${checks} keyboard material / scale / rune checks passed`);
