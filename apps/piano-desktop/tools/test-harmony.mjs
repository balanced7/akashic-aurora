import assert from 'node:assert/strict';
import {createHarmony as createSourceHarmony,SCALES} from '../Runtime/harmony.mjs';
import vm from 'node:vm';
import {readFile} from 'node:fs/promises';
const bundle=await readFile(new URL('../Assets/harmony.js',import.meta.url),'utf8');
for(const bundled of [false,true]){
let checks=0;
function createHarmony(options={}){if(!bundled)return createSourceHarmony(options);const context=vm.createContext({});vm.runInContext(bundle,context);context.harmonyConfigure(JSON.stringify(options));let events=[];return {message:(data,time)=>events.push({data,time}),advance:time=>{const result=JSON.parse(context.harmonyAdvance(JSON.stringify(events),time));events=[];return result;},configure:value=>context.harmonyConfigure(JSON.stringify(value)),reset:()=>{events=[];context.harmonyReset();},debug:()=>JSON.parse(context.harmonyDiagnostics())};}

const pack=(s,a,b=0)=>s|(a<<8)|(b<<16);
const on=(h,n,t=0,c=0)=>h.message(pack(0x90+c,n,100),t);
const off=(h,n,t,c=0)=>h.message(pack(0x80+c,n),t);
const cc=(h,n,v,t,c=0)=>h.message(pack(0xb0+c,n,v),t);
function chord(notes,options={}){const h=createHarmony(options);notes.forEach(n=>on(h,n));return h.advance(.4);}
const families=[[[0,4,7],'major'],[[0,3,7],'minor'],[[0,4,7,10],'dominant seventh'],[[0,4,7,11],'major seventh'],[[0,3,7,10],'minor seventh'],[[0,3,7,11],'minor major seventh'],[[0,3,6],'diminished'],[[0,3,6,9],'diminished seventh'],[[0,3,6,10],'half-diminished seventh'],[[0,4,8],'augmented'],[[0,2,7],'suspended second'],[[0,5,7],'suspended fourth'],[[0,4,7,10,14],'dominant ninth'],[[0,3,7,10,14,17],'minor eleventh']];
for(let root=0;root<12;root++)for(const [ivs,word]of families){const r=chord(ivs.map(x=>48+root+x));assert(r.chord.name,`${root} ${word} named`);assert(r.chord.fullName.includes(word),`${r.chord.name}: ${r.chord.fullName} needs ${word}`);checks++;}
for(let root=0;root<12;root++)for(const ivs of [[4,7,12],[7,12,16]]){const r=chord(ivs.map(x=>48+root+x));assert(r.chord.name.includes('/'),'inversion bass');assert.equal(r.chord.root,root);checks++;}
assert(chord([48,52,55,57]).chord.alternatives.length>0,'sixth/minor seventh ambiguity');checks++;
assert(chord([48,55,60,62,70]).chord.omissions.includes('third'),'missing third is visible');checks++;
assert(chord([52,58,62,69]).chord.alternatives.some(a=>a.rootless)||chord([52,58,62,69]).chord.rootless,'rootless interpretation preserved');checks++;
{
 const h=createHarmony();on(h,60);on(h,64,.04);on(h,67,.08);assert.equal(h.advance(.1).chord.name,'');assert.equal(h.advance(.2).chord.name,'C');
 on(h,62,.25);assert.equal(h.advance(.4).chord.name,'C');off(h,62,.45);assert.equal(h.advance(.55).chord.name,'C');
 on(h,62,.6);assert(h.advance(.95).chord.name.includes('9'),'held addition accepted');checks+=4;
}
{
 const h=createHarmony({boundary:'Pedal'});[60,64,67].forEach(n=>on(h,n));h.advance(.2);cc(h,64,127,.3);[60,64,67].forEach(n=>off(h,n,.4));
 cc(h,64,127,.45,1);on(h,62,.5);assert.equal(h.advance(.8).chord.name,'C');assert(h.advance(.8).latched);
 cc(h,64,0,.9,1);assert.equal(h.advance(1).chord.name,'C','unrelated lift');cc(h,64,0,1.1);assert.equal(h.advance(1.4).chord.name,'');assert(!h.advance(1.4).latched);checks+=3;
}
{
 const h=createHarmony({boundary:'Pedal'});[60,64,67].forEach(n=>{on(h,n,0,0);on(h,n,0,1);});h.advance(.2);for(const c of [0,1]){cc(h,64,127,.3,c);[60,64,67].forEach(n=>off(h,n,.4,c));}
 on(h,62,.5);h.advance(.8);cc(h,64,0,.9);assert(h.advance(1).latched);cc(h,121,0,1.1,1);assert(!h.advance(1.4).latched);checks+=2;
}
for(const controller of [120,121,123]){const h=createHarmony();on(h,60);cc(h,64,127,.1);off(h,60,.2);cc(h,controller,0,.3);const r=h.advance(.6);assert.equal(r.sounding.length,controller===123?1:0);checks++;}
{
 const h=createHarmony();on(h,60);off(h,60,.02);on(h,60,.03);off(h,60,.04);assert.equal(h.advance(.2).trail.length,2,'short taps and retriggers retained');h.reset();assert.equal(h.advance(1).trail.length,0);checks+=2;
}
function run(root,scale,{locked=true,passing=false}={}){
 const h=createHarmony({tonic:locked?root:-1});let t=0;
 // Repeated, sustained resting tonic followed by two articulated runs.
 for(let round=0;round<2;round++){
  on(h,48+root,t);off(h,48+root,t+.7);h.advance(t+.8);t+=.85;
  for(const iv of scale.intervals){on(h,60+root+iv,t);off(h,60+root+iv,t+.18);h.advance(t+.2);t+=.23;}
  if(passing){on(h,60+root+1,t);off(h,60+root+1,t+.035);h.advance(t+.05);t+=.07;}
 }
 on(h,60+root,t);off(h,60+root,t+.8);return {h,t:t+.9,result:h.advance(t+.9)};
}
for(let root=0;root<12;root++)for(const scale of SCALES){const {result}=run(root,scale);assert.equal(result.mode.id,scale.id,`${root}: ${scale.id} got ${result.mode.id}`);assert.equal(result.mode.status,'Likely');checks++;}
for(const scale of SCALES.slice(0,7)){const {result}=run(2,scale,{locked:false});assert.equal(result.mode.tonic,2,scale.id+' tonic');assert.equal(result.mode.id,scale.id,scale.id+' auto');checks++;}
{
 const h=createHarmony({tonic:2});for(const [i,n]of [62,65,69,72,62,65,69,72].entries()){on(h,n,i*.3);off(h,n,i*.3+.2);h.advance(i*.3+.25);}const r=h.advance(3);assert.notEqual(r.mode.status,'Likely','D minor seventh does not establish Dorian');checks++;
}
{
 const h=createHarmony({key:'C major'});for(const [i,n]of [60,62,64,65,67,69,71].entries()){on(h,n,i*.25);off(h,n,i*.25+.15);h.advance(i*.25+.2);}assert.notEqual(h.advance(2).mode.status,'Likely','pitch set and spelling key do not establish tonic');checks++;
}
{
 const {h,t,result}=run(0,SCALES.find(s=>s.id==='dorian'),{passing:true});assert.equal(result.mode.id,'dorian');assert.equal(result.mode.status,'Likely');assert.equal(h.advance(t+9).mode.name,'');assert.equal(h.advance(t+9).trail.length,0);checks+=3;
}
{
 const h=createHarmony();for(let i=0;i<1000;i++){on(h,60+i%12,i*.001);off(h,60+i%12,i*.001+.0005);}const r=h.advance(1.5);assert(r.trail.length<=48);assert(h.debug().history<=256);assert(JSON.stringify(r).length<32768);checks+=3;
}
{
 const h=createHarmony();cc(h,64,127,0);on(h,60,0);off(h,60,.1);off(h,60,1);assert.equal(h.advance(1.1).trail[0].duration,.1,'duplicate note-off cannot rewrite physical duration');checks++;
}
{
 const h=createHarmony();for(const [i,n]of [60,62,64,65,67,69,71].entries()){on(h,n,i*.2);off(h,n,i*.2+.1);}on(h,60,2);on(h,60,4);assert.equal(h.advance(4.2).trail.length,9,'held restrike is not a silent phrase boundary');checks++;
}
assert.deepEqual(chord([50,53,57,60,64,67]).chord.formula,['1','♭3','5','♭7','9','11'],'compound extension degrees');checks++;
{
 const h=createHarmony({boundary:'Pedal'});[60,64,67].forEach(n=>on(h,n));h.advance(.2);cc(h,64,127,.3);[60,64,67].forEach(n=>off(h,n,.4));on(h,62,.5);h.advance(.8);h.configure({tonic:2});assert(h.advance(.9).latched,'tonic lock preserves pedal boundary');assert.equal(h.advance(.9).chord.name,'C');checks++;
}
for(const controller of [120,123]){const h=createHarmony();cc(h,64,127,0);on(h,60,0);off(h,60,.1);cc(h,controller,0,1);assert.equal(h.advance(1.1).trail[0].duration,.1,'controller does not lengthen a released note');checks++;}
for(let root=0;root<12;root++){assert(chord([0,3,7,11,14].map(iv=>48+root+iv)).chord.fullName.includes('minor major ninth'));checks++;}
{
 const c=run(0,SCALES[0],{locked:false}).result.mode,d=run(2,SCALES[1],{locked:false}).result.mode;
 assert.equal(c.name,'C Ionian · major');assert.equal(d.name,'D Dorian','same white-key set, different resting center');checks++;
}
{
 const {h,t}=run(0,SCALES[0]);h.configure({tonic:2});let time=t+2;
 for(let round=0;round<2;round++)for(const iv of [0,2,3,5,7,9,10]){on(h,62+iv,time);off(h,62+iv,time+.2);h.advance(time+.22);time+=.26;}
 const r=h.advance(time+.3);assert.equal(r.mode.id,'dorian','new phrase replaces old scale evidence');assert(r.trail.every(n=>n.time>=t+2));checks++;
}
{
 const h=createHarmony({tonic:0});on(h,60,2);off(h,60,1);assert.equal(h.advance(3).sounding.length,0,'arrival order wins over backward source timestamp');checks++;
}
{
 const h=createHarmony();[60,64,67].forEach(n=>on(h,n,0));[60,64,67].forEach(n=>off(h,n,.035));const r=h.advance(.15);assert.equal(r.chord.name,'C','staccato attack survives its grouping delay');assert.equal(r.chord.status,'Recent');assert.equal(r.sounding.length,0);assert.equal(h.advance(.5).chord.name,'');
 for(const gap of [.06,.15]){const melody=createHarmony();for(const [i,n]of [60,64,67].entries()){on(melody,n,i*gap);off(melody,n,i*gap+.03);melody.advance(i*gap+.04);}assert.equal(melody.advance(gap*2+.12).chord.name,'','separate melody attacks do not become a staccato chord');checks++;}checks++;
}
{
 const h=createHarmony();[60,64,67].forEach(n=>on(h,n,0));[60,64,67].forEach(n=>off(h,n,.035));[55,59,62].forEach(n=>on(h,n,.06));[55,59,62].forEach(n=>off(h,n,.095));assert.equal(h.advance(.2).chord.name,'G','two separate staccato triads are not merged');h.reset();assert.equal(h.advance(.22).chord.name,'');checks+=2;
}
{
 for(const [midis,key,minor,expected]of [
   [[55,59,62,65],'C major','tonic','5^7'],
   [[59,62,65,67],'C major','tonic','5^7/7'],
   [[57,60,64],'A minor','tonic','1m'],
   [[57,60,64],'A minor','relative','6m'],
   [[56,60,61,65],'Db major','tonic','1maj7/5']]){
   const r=chord(midis,{nashville:true,numberKey:key,minor});
   assert.equal(r.numbers.text,expected,`${r.chord.name} in ${key}`);assert(r.numbers.display&&!r.numbers.display.includes('^'));checks++;
 }
 const h=createHarmony({nashville:true,numberKey:'C major'});[60,64,67].forEach(n=>on(h,n));
 assert.equal(h.advance(.4).numbers.text,'1');h.configure({numberKey:'F major'});
 assert.equal(h.advance(.5).numbers.text,'5','key change updates a held chord');
 h.configure({nashville:false});assert.equal(h.advance(.6).numbers.display,'');
 assert.equal(chord([60,61,62],{nashville:true}).numbers.display,'','clusters are not numbered');checks+=4;
}
console.log(`${checks} harmony checks passed (${bundled?"isolated bundle":"source"})`);

}
