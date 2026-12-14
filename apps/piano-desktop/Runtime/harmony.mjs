// Pure ordered-event analysis. This module runs only in the harmony worker, never in a frame.
import {Theory} from '../Assets/theory.mjs';
import {installReader,parseSuffix} from '../../../arsenal/web/piano/chordread.js';
import {spellNote,nameOf,pcOf} from '../../../arsenal/web/piano/spell.js';
import {nashvilleFromName,formatNumber} from '../../../arsenal/web/piano/nashville.js';
installReader(Theory);
const mod=n=>(n%12+12)%12;
const spell=(pc,key)=>nameOf(spellNote(mod(pc),key||null));
const degrees=['1','♭2','2','♭3','3','4','♭5','5','♭6','6','♭7','7'];
import {SCALES} from './scales.mjs';
export {SCALES};
const EMPTY_CHORD=()=>({name:'',fullName:'',root:-1,status:'Listening',notes:[],formula:[],alternatives:[],omissions:[],rootless:false,tags:[]});
const EMPTY_MODE=()=>({id:'',name:'',tonic:-1,status:'Listening',detail:'Play a phrase to reveal its tonal color.',degrees:[],characteristic:[],alternatives:[]});
const baseNames={'':'major',m:'minor',dim:'diminished',dim7:'diminished seventh',aug:'augmented','+':'augmented',sus2:'suspended second',sus4:'suspended fourth','7':'dominant seventh',maj7:'major seventh',m7:'minor seventh',mmaj7:'minor major seventh',m7b5:'half-diminished seventh','6':'major sixth',m6:'minor sixth','7sus4':'dominant seventh, suspended fourth','7#5':'dominant seventh, augmented fifth','maj7#5':'major seventh, augmented fifth','7b5':'dominant seventh, flattened fifth','5':'power chord'};
const tensionNames={1:'flattened ninth',2:'ninth',3:'sharpened ninth',5:'eleventh',6:'sharpened eleventh',8:'flattened thirteenth',9:'thirteenth'};
function fullQuality(suffix){
 const p=parseSuffix(suffix);let words=baseNames[p.base]??p.family;
 if(p.base==='m(maj7)')words='minor major seventh';
 if(!p.known)return words+' · '+suffix;
 const regular=/^(maj|m)?(9|11|13)(?!\d)/.exec(suffix);
 if(suffix.startsWith('m(maj9)'))words='minor major ninth'+(suffix.slice(7)?' · '+suffix.slice(7):'');
 else if(regular){const family=regular[1]==='maj'?'major':regular[1]==='m'?'minor':'dominant';words=family+' '+({9:'ninth',11:'eleventh',13:'thirteenth'}[regular[2]]);}
 else if(p.tensions.length)words+=', added '+p.tensions.map(n=>tensionNames[n]??degrees[n]).join(', ');
 // Preserve every alteration even when the regular extension was expanded above.
 if(regular){const alterations=suffix.slice(regular[0].length);if(alterations)words+=' · '+alterations;}
 return words;
}
function formulaOf(suffix){const p=parseSuffix(suffix);return Object.entries(p.tones).map(([semi,step])=>{const expected=[0,2,4,5,7,9,11][step],delta=Number(semi)-expected,degree=step+1+(p.tensions.includes(Number(semi))?7:0);return {degree,text:(delta<0?'♭'.repeat(-delta):'♯'.repeat(delta))+degree};}).sort((a,b)=>a.degree-b.degree).map(d=>d.text);}
function readChord(midis,key,previous){
 if(!midis.length)return EMPTY_CHORD();
 const info=Theory.detect(midis,0,{key:key||null,prev:previous>=0?{root:previous}:null});
 const actual=info?.notes?.map(n=>n.name)??midis.map(n=>spell(n,key));
 if(info?.kind!=='chord')return {...EMPTY_CHORD(),status:info?.kind==='cluster'?'Tone cluster':'Listening',notes:[...new Set(actual)]};
 const primary=info.readings?.find(r=>r.name.replace('(no3)','')===info.name)??info.readings?.find(r=>r.root===pcOf(info.root));
 const omissions=[...(info.no3||primary?.omit.no3?['third']:[]),...(primary?.omit.no5?['fifth']:[])];
 const root=pcOf(info.root),suffix=primary?.suffix??info.suffix;
 const alternatives=(info.readings??[]).filter(r=>r!==primary&&r.name.replace('(no3)','')!==info.name).slice(0,3).map(r=>({name:r.name,rootless:!!r.omit.rootless}));
 if(info.rootless&&!alternatives.some(a=>a.name===info.rootless.name))alternatives.unshift({name:info.rootless.name,rootless:true});
 return {name:info.name,fullName:nameOf(info.root)+' '+fullQuality(suffix)+(info.bass?' over '+nameOf(info.bass):''),root,
  status:info.band==='clear'?'Clear':info.band==='leaning'?'Likely':'Ambiguous',notes:[...new Set(actual)],formula:formulaOf(suffix),
  alternatives:alternatives.slice(0,3),omissions,rootless:!!primary?.omit.rootless,tags:(info.tags??[]).map(t=>t.tag)};
}

export function createHarmony(initial={}){
 let options={boundary:'Notes',tonic:-1,key:'',nashville:false,numberKey:'C major',minor:'tonic',...initial};
 let keys=new Map(),pedals=new Array(16).fill(false),history=[],owners=new Set();
 let now=0,lastAttack=-1e9,lastPhysical=-1e9,quietSince=-1e9,groupStart=-1e9;
 let result=EMPTY_CHORD(),mode=EMPTY_MODE(),signature='',chordMidis=[],previous=-1;
 let attackChord=[],attackChordAt=-1e9;
 let lastMode=-1e9,modeChallenger='',challengerSince=0;
 const sounding=()=>[...new Set([...keys.values()].filter(n=>n.ringing).map(n=>n.midi))].sort((a,b)=>a-b);
 const hasHeld=()=>[...keys.values()].some(n=>n.held);
 function configure(value){const priorBoundary=options.boundary;options={...options,...value};if(!['Notes','Pedal'].includes(options.boundary))options.boundary='Notes';options.tonic=Number.isInteger(options.tonic)&&options.tonic>=0&&options.tonic<12?options.tonic:-1;if(priorBoundary!==options.boundary)owners.clear();if(owners.size)result=readChord(chordMidis,options.key,previous);else signature='!';lastMode=-1e9;mode=EMPTY_MODE();modeChallenger='';}
 function reset(){keys.clear();pedals.fill(false);history=[];owners.clear();result=EMPTY_CHORD();mode=EMPTY_MODE();signature='';chordMidis=[];attackChord=[];attackChordAt=-1e9;previous=-1;lastMode=lastAttack=lastPhysical=quietSince=groupStart=-1e9;modeChallenger='';}
 function release(n,t){if(n.held){n.held=false;if(n.event)n.event.end=t;lastPhysical=t;}if(!pedals[n.channel])n.ringing=false;}
 function cleanOwners(){for(const id of owners){const n=keys.get(id);if(!n||!n.ringing||!pedals[n.channel])owners.delete(id);}}
 function message(data,time){
  // Arrival order wins over differing source clocks. Never re-order note-off behind note-on.
  now=Math.max(now,Number.isFinite(time)?time:now);const status=data&255,kind=status&240,c=status&15,a=(data>>8)&127,b=(data>>16)&127;
  if(kind===0x90&&b>0&&a>=21&&a<=108){
   const wasQuiet=!hasHeld(),rested=wasQuiet&&now-quietSince>1.5;
   if(wasQuiet)attackChord=[];
   const id=c*128+a,old=keys.get(id);if(old?.held)release(old,now);
   if(rested){history=[];mode=EMPTY_MODE();modeChallenger='';}
   if(options.boundary==='Pedal'&&result.name)for(const [owner,n]of keys)if(n.ringing&&!n.held&&pedals[n.channel])owners.add(owner);
   if(now-lastAttack>.09)groupStart=now;
   const event={midi:a,channel:c,time:now,end:null,velocity:b};history.push(event);if(history.length>256)history.splice(0,history.length-256);
   keys.set(id,{midi:a,channel:c,held:true,ringing:true,event});lastAttack=lastPhysical=now;
   const overlap=[...new Set([...keys.values()].filter(n=>n.held).map(n=>n.midi))].sort((a,b)=>a-b);
   if(new Set(overlap.map(mod)).size>=3){attackChord=overlap;attackChordAt=now;}
  }else if(kind===0x80||kind===0x90&&b===0){const n=keys.get(c*128+a);if(n)release(n,now);}
  else if(kind===0xb0){
   if(a===64||a===121){pedals[c]=a===64&&b>=64;if(!pedals[c])for(const n of keys.values())if(n.channel===c&&!n.held)n.ringing=false;}
   if(a===120||a===123)for(const n of keys.values())if(n.channel===c){release(n,now);if(a===120)n.ringing=false;}
  }
  cleanOwners();for(const [id,n]of keys)if(!n.held&&!n.ringing)keys.delete(id);
  if(!hasHeld())quietSince=lastPhysical;
 }
 function rankModes(t){
  if(!history.length)return EMPTY_MODE();
  const weight=new Array(12).fill(0),anchors=new Array(12).fill(0),counts=new Array(12).fill(0);
  const groups=[];
  for(const n of history){
   const duration=Math.max(0,Math.min(n.end??t,t)-n.time),age=t-n.time,pc=n.midi%12;
   if(age>12)continue;
   const w=(.04+Math.min(1.1,duration)*1.6)*(0.6+n.velocity/127*.4)*Math.exp(-age/8);
   weight[pc]+=w;counts[pc]++;if(duration>=.55)anchors[pc]++;
   if(!groups.length||n.time-groups.at(-1)>.06)groups.push(n.time);
  }
  const total=weight.reduce((a,b)=>a+b,0),max=Math.max(...weight),seen=weight.map(w=>w>=Math.max(.12,max*.055));
  if(groups.length<5||seen.filter(Boolean).length<4)return EMPTY_MODE();
  const ranked=[];
  for(let tonic=0;tonic<12;tonic++){
   if(options.tonic>=0&&options.tonic!==tonic)continue;
   const others=Math.max(...weight.filter((_,i)=>i!==tonic));
   const anchored=options.tonic>=0||(weight[tonic]>others*1.25&&anchors[tonic]>=2);
   for(const scale of SCALES){
    const pcs=scale.intervals.map(i=>mod(tonic+i)),inside=pcs.reduce((sum,p)=>sum+weight[p],0)/total;
    const heard=scale.intervals.filter(i=>seen[mod(tonic+i)]),gates=scale.characteristic.filter(i=>seen[mod(tonic+i)]);
    const complete=heard.length>=Math.min(6,scale.intervals.length)&&gates.length===scale.characteristic.length;
    const score=inside*4+heard.length/scale.intervals.length*.8+(options.tonic>=0?0:weight[tonic]/max*.65+Math.min(2,anchors[tonic])*.12);
    ranked.push({scale,tonic,score,inside,heard,gates,anchored,complete});
   }
  }
  ranked.sort((a,b)=>b.score-a.score);
  const best=ranked[0],margin=best.score-(ranked[1]?.score??0);
  const likely=best.anchored&&best.complete&&best.inside>.93&&margin>.08;
  const nameOfMode=r=>spell(r.tonic,options.key)+' '+r.scale.name;
  const displayDegree=i=>best.scale.id==='lydian'&&i===6?'♯4':degrees[i];
  return {id:best.scale.id,name:nameOfMode(best),tonic:best.tonic,status:likely?'Likely':'Possible',
   detail:!best.anchored?'Tonic is still open. Rest on a center, or lock one below.':!best.complete?'More characteristic tones will distinguish this phrase.':!likely?'Several scales still fit this phrase.':'Heard '+best.gates.map(displayDegree).join(' · ')+(options.tonic>=0?' · tonic locked':' · resting-tone evidence'),
   degrees:best.heard.map(displayDegree),characteristic:best.gates.map(displayDegree),
   alternatives:ranked.slice(1).filter(r=>r.inside>.93&&r.score>=best.score-.55).slice(0,3).map(r=>nameOfMode(r))};
 }
 function advance(time){
  now=Math.max(now,Number.isFinite(time)?time:now);const active=sounding();
  history=history.filter(n=>now-n.time<=12);
  if(!hasHeld()&&now-lastPhysical>8){history=[];mode=EMPTY_MODE();}
  // A staccato chord may have ended before the 90 ms grouping window. Retain only
  // a genuinely overlapping chord briefly; rapid monophonic notes are not unioned.
  const burst=active.length===0&&now-attackChordAt<.35?attackChord:[];
  const recent=burst.length>=3;
  const analysisNotes=recent?burst:active,sig=analysisNotes.join(',');
  const grouped=now-lastAttack>=.09||now-groupStart>=.25;
  // Removing the core chord may resolve immediately; a new melody tone gets a short audition.
  const oldPcs=signature.split(',').filter(Boolean).map(Number).map(mod),containsCore=oldPcs.length>=3&&oldPcs.every(pc=>active.some(n=>mod(n)===pc));
  const melodyWait=result.name&&containsCore&&active.length>signature.split(',').length;
  if(!owners.size&&sig!==signature&&grouped&&(!melodyWait||now-lastAttack>=.3)){
   result=readChord(analysisNotes,options.key,previous);if(result.root>=0)previous=result.root;signature=sig;chordMidis=analysisNotes;
  }
  if(now-lastMode>=.2){
   lastMode=now;const next=rankModes(now),id=next.tonic+':'+next.id;
   if(!next.name||!mode.name||mode.status!=='Likely'||id===mode.tonic+':'+mode.id){mode=next;modeChallenger='';}
   else {if(modeChallenger!==id){modeChallenger=id;challengerSince=now;}if(now-challengerSince>=.6){mode=next;modeChallenger='';}}
  }
  const number=options.nashville?nashvilleFromName(result.name,options.numberKey,{minor:options.minor}):null;
  const numbers={enabled:!!options.nashville,text:number?.text??'',display:formatNumber(number)?.display??'',key:options.numberKey,minor:options.minor};
  return {time:now,chord:recent&&result.name?{...result,status:'Recent'}:result,mode,numbers,latched:owners.size>0,sounding:active,
   trail:history.slice(-48).map(n=>({midi:n.midi,name:spell(n.midi,options.key),time:n.time,duration:Math.max(0,(n.end??now)-n.time)})),
   status:'Ready'};
 }
 configure(options);
 return {message,advance,configure,reset,debug:()=>({history:history.length,keys:keys.size,owners:owners.size})};
}
