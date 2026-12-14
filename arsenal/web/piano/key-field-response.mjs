import {keyFieldOrigin} from './key-field-model.mjs';

export const KEY_WAVE_COUNT=12;
const finite=(n,fallback)=>Number.isFinite(n)?n:fallback;

// One fixed bank shared by every key material: rest-plane x/z, age, velocity.
// Strike identity, rather than brightness, distinguishes a repeat from a sustained note.
export function createKeyFieldResponse(keys){
  const sources=[];
  for(const key of keys.values()){
    const origin=keyFieldOrigin(key.face);
    if(origin)sources.push({midi:key.m,...origin,present:false,token:null});
  }
  const waves=new Float32Array(KEY_WAVE_COUNT*4);let cursor=0,strikes=0;
  const byMidi=new Map(sources.map(source=>[source.midi,source]));
  function noteOn(midi,velocity,token,suppressed=false){
    const source=byMidi.get(midi);
    if(!source||!Number.isFinite(velocity)||velocity<=0)return;
    const duplicate=source.present&&token!==null&&token!==undefined&&source.token===token;
    source.present=true;source.token=token??null;
    if(duplicate||suppressed)return;
    const i=cursor*4;waves[i]=source.x;waves[i+1]=source.z;waves[i+2]=0;
    waves[i+3]=Math.max(1/127,Math.min(1,velocity/127));
    cursor=(cursor+1)%KEY_WAVE_COUNT;strikes++;
  }
  function update(dt,sounding,{paused=false,quiet=false,speed=.6,decay=2.4}={}){
    const step=paused?0:Math.max(0,Math.min(.1,finite(dt,0)))*Math.max(0,Math.min(2,finite(speed,.6)))/.6;
    const life=Math.max(.3,Math.min(6,finite(decay,2.4)))*6;
    for(let i=0;i<waves.length;i+=4){
      if(waves[i+3]===0)continue;
      waves[i+2]+=step;
      if(quiet||waves[i+2]>life)waves[i+3]=0;
    }
    for(const source of sources){
      const note=sounding?.get?.(source.midi);
      const present=!!note&&finite(note.vel,0)>0;
      const token=present?(Number.isFinite(note.strike)?note.strike:Number.isFinite(note.t0)?note.t0:null):null;
      const fresh=present&&(!source.present||token!==source.token);
      // Consume incoming identities even when motion is held: no delayed burst on resume.
      if(fresh)noteOn(source.midi,note.vel,token,paused||quiet);
      source.present=present;source.token=token;
    }
  }
  return {waves,noteOn,update,get strikes(){return strikes;}};
}

// Small catalogue demonstrations use the same wave uniforms and shader as the piano.
export function previewKeyFieldWaves(waves,time){
  waves.fill(0);
  for(let n=0;n<3;n++){
    const i=n*4,age=((time-n*.32)%5+5)%5;
    waves[i]=1+n*2;waves[i+1]=.5;waves[i+2]=age;waves[i+3]=.55+n*.18;
  }
}
