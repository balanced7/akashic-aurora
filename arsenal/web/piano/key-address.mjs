// Physical MIDI addresses are independent of detected key, enharmonic spelling and numbering mode.
const NAMES=['C','C#','D','D#','E','F','F#','G','G#','A','A#','B'];
const NATURAL={C:0,D:2,E:4,F:5,G:7,A:9,B:11};
const pc=n=>(n%12+12)%12;
export const PIANO_KEYS=Object.freeze(Array.from({length:88},(_,index)=>{
  const midi=index+21,pitchClass=midi%12,octave=Math.floor(midi/12)-1,black=[1,3,6,8,10].includes(pitchClass);
  return Object.freeze({midi,index,pitchClass,octave,black,note:NAMES[pitchClass],name:NAMES[pitchClass]+octave});
}));
const accidental=s=>[...s].reduce((n,c)=>n+(c==='#'?1:-1),0);
const normalize=s=>s.replaceAll('♯','#').replaceAll('♭','b');
export function pitchClass(value){
  if(Number.isInteger(value)&&value>=0&&value<12)return value;
  if(typeof value!=='string')return null;
  const m=normalize(value.trim()).match(/^([A-Ga-g])([#b]{0,2})$/);
  return m?pc(NATURAL[m[1].toUpperCase()]+accidental(m[2])):null;
}
export function keyAddress(value){
  let midi=value;
  if(typeof value==='string'){
    const m=normalize(value.trim()).match(/^([A-Ga-g])([#b]{0,2})(-?\d+)$/);
    if(!m)return null;
    midi=(Number(m[3])+1)*12+NATURAL[m[1].toUpperCase()]+accidental(m[2]);
  }
  return Number.isInteger(midi)&&midi>=21&&midi<=108?PIANO_KEYS[midi-21]:null;
}
export function keySelector(value){
  if(typeof value==='number'){const a=keyAddress(value);return a?'key:'+a.midi:null;}
  if(typeof value!=='string')return null;
  const s=value.trim();
  if(['all','white','black'].includes(s))return s;
  if(/^octave:[0-8]$/.test(s))return s;
  if(/^key:\d+$/.test(s))return keySelector(Number(s.slice(4)));
  if(s.startsWith('note:')){const n=s.slice(5),p=/^\d+$/.test(n)?pitchClass(Number(n)):pitchClass(n);return p===null?null:'note:'+p;}
  const a=keyAddress(s);if(a)return 'key:'+a.midi;
  const p=pitchClass(s);return p===null?null:'note:'+p;
}
export function keysForSelector(value){
  const s=keySelector(value);if(!s)return [];
  return PIANO_KEYS.filter(k=>s==='all'||s===(k.black?'black':'white')||s==='octave:'+k.octave||s==='note:'+k.pitchClass||s==='key:'+k.midi);
}
