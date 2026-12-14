import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import vm from 'node:vm';
import {createHash} from 'node:crypto';
const sandbox=vm.createContext({});vm.runInContext(await readFile(new URL('../Assets/instruments.js',import.meta.url),'utf8'),sandbox);
const identity=JSON.stringify([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);
let checks=0;
for(const id of ['neon-archive','astral-reliquary']){
 const init=opts=>JSON.parse(sandbox.nativeInit(id,JSON.stringify(opts??{})));
 const frame=(time,notes=[],opts={},pedal=false)=>{
   const input=Array.from({length:88},(_,i)=>({midi:i+21,velocity:0,strike:-1e9,strikeId:0,held:false,sounding:false,level:0,dip:0,...notes.find(n=>n.midi===i+21)}));
   const result=JSON.parse(sandbox.nativeFrame(1/60,time,JSON.stringify({pedal,notes:input}),identity,identity,853,479,JSON.stringify(opts)));
   for(const m of result.meshes){assert(m.matrix.every(Number.isFinite));for(const a of m.attributes)assert(a.data.every(Number.isFinite));}
   return JSON.parse(JSON.stringify(sandbox.nativeDebug().handle.diagnostics()));
 };
 const note=(strikeId=1,extra={})=>({midi:60,velocity:100,strike:strikeId/60,strikeId,held:true,sounding:true,level:.8,dip:1,...extra});
 // Instance transforms are animated state, not construction topology. Their
 // layout/count must match, while static geometry and compiled shaders must match exactly.
 const signature=data=>createHash('sha256').update(JSON.stringify(data.meshes.map(m=>({name:m.name,count:m.count,start:m.start,drawCount:m.drawCount,mode:m.mode,indices:m.indices,attributes:m.attributes.map(a=>a.divisor?{name:a.name,size:a.size,divisor:a.divisor,length:a.data.length}:a),vertex:m.vertexShader,fragment:m.fragmentShader})))).digest('hex');
 assert.deepEqual(signature(init()),signature(init({motion:false,palette:'Ember',spill:0})),id+' construction independent of settings');checks++;
 init();const quiet=frame(0);for(let i=1;i<=20;i++)frame(i/60,[note()]);const struck=frame(.35,[note()]);assert(struck.levels[39]>.5&&struck.energy>quiet.energy,id+' note visibly energizes scene');checks++;
 for(let i=22;i<=150;i++)frame(i/60,[note(1,{held:false})],{},true);const sustained=frame(2.6,[note(1,{held:false})],{},true);assert(sustained.levels[39]>.3,id+' pedal retains energy');checks++;
 const before=frame(2.62,[note(1,{held:false})],{motion:false},true);const after=frame(2.64,[note(2)],{motion:false});assert.equal(after.phase,before.phase);assert(after.levels[39]>=before.levels[39],id+' restrike adds energy while ornaments frozen');checks++;
 const resumed=frame(20,[note(2)]);assert(Math.abs(resumed.phase-after.phase-1/60)<1e-6,id+' resume uses dt, not wall clock');checks++;
 for(let i=0;i<400;i++)frame(20+i/60);const released=frame(27);assert(released.levels.every(n=>n<.01)&&released.energy<.01,id+' release returns to rest');checks++;
 init();for(let i=0;i<60;i++)frame(i/60,Array.from({length:88},(_,k)=>note(i+1,{midi:k+21,velocity:127})));const dense=frame(1,Array.from({length:88},(_,k)=>note(61,{midi:k+21,velocity:127})));assert(dense.energy<=1&&dense.levels.every(n=>n<=1.6),id+' dense retriggers are bounded');checks++;
 init();const tap=frame(.016,[note(1,{strike:0,held:false,sounding:false,level:.4})]);assert(tap.levels[39]>.05,id+' sub-frame tap survives note-off before render');checks++;
 init();frame(0,[note(1,{strike:0})]);const single=frame(.01,[note(1,{strike:0})]);
 init();frame(0,[note(1,{strike:0})]);const repeated=frame(.01,[note(2,{strike:0})]);
 assert(repeated.levels[39]>single.levels[39]+.1,id+' same-clock restrike keeps its distinct strike identity');checks++;
 init();const stale=frame(7,[note(1,{strike:0,held:false,sounding:false,level:0,dip:0})]);assert(stale.levels[39]<.008,id+' switching never replays an old released note as a new attack');checks++;
 console.log('PASS '+id+' deterministic construction, onset, pedal, restrike, freeze/resume, release, dense energy and short tap');
}
console.log(`${checks} theme checks passed in the isolated runtime`);
