import {createNativeKeyOptics} from './key-optics.mjs';
import {KEY_OPTICS} from '../../../arsenal/web/piano/key-optics-model.mjs';
import {patchKeyMaterial} from './key-material-shader.mjs';
import {KEY_LOOK_PRESETS,keyLookPreset} from '../../../arsenal/web/piano/key-look-presets.mjs';
import {resolveKeyMaterial} from '../../../arsenal/web/piano/key-material-model.mjs';
import {MATERIAL_THEMES} from '../../../arsenal/web/piano/material-themes.mjs';
import {FIELD_PALETTES,advanceFieldPhase} from '../../../arsenal/web/piano/key-field-model.mjs';
import {createScaleMaterial} from '../../../arsenal/web/piano/key-scale-material.js';
import {SCALES} from './scales.mjs';
export {KEY_LOOK_PRESETS};
export function resolveScale(options,harmony,time){
 if(options.scaleHighlight===false)return {mask:0,tonic:-1};
 const auto=(options.scaleChoice??'Auto')==='Auto';
 if(auto&&(!harmony||harmony.status!=='Ready'||harmony.mode?.status!=='Likely'||time-harmony.time>.5||time<harmony.time))return {mask:0,tonic:-1};
 const id=auto?harmony.mode.id:options.scaleChoice,tonic=auto?harmony.mode.tonic:options.scaleTonic;
 const scale=SCALES.find(s=>s.id===id);if(!scale||!Number.isInteger(tonic)||tonic<0||tonic>11)return {mask:0,tonic:-1};
 return {mask:scale.intervals.reduce((mask,n)=>mask|(1<<((n+tonic)%12)),0),tonic};
}
// Confidence describes the latest evidence, not the lifetime of a phrase.
// Hold the established guide through ambiguous notes, marking it as tentative.
// Listening/reset and stale worker output are explicit boundaries, never timers
// that repeatedly flash a guide during a continuing phrase.
export function createScaleResolver(){
 let guide=null,candidate='',since=0;
 const clear=()=>{guide=null;candidate='';};
 return (options,harmony,time)=>{
   if(options.scaleHighlight===false||(options.scaleChoice??'Auto')!=='Auto'){
     clear();return resolveScale(options,harmony,time);
   }
   if(!harmony||harmony.status!=='Ready'||!Number.isFinite(harmony.time)||time-harmony.time>.5||time<harmony.time||!['Likely','Possible'].includes(harmony.mode?.status)){
     clear();return {mask:0,tonic:-1};
   }
   const next=resolveScale(options,harmony,time);
   if(next.mask){
     const id=harmony.mode.id+':'+next.tonic;
     if(!guide||guide.id===id){guide={...next,id};candidate='';}
     else {if(candidate!==id){candidate=id;since=time;}if(time-since>=.6){guide={...next,id};candidate='';}}
   }else candidate='';
   return guide?{...guide,uncertain:!next.mask||candidate!==''}:{mask:0,tonic:-1};
 };
}
const scaleStyles=['glass','flow','inlay','holo','aurora','circuit','prism','piping','velvet','current','gold','opal','ember'];

// Two key draws and two optional scale draws, regardless of the chosen finish.
// Shared pattern coordinates are the rest pose, never the depressed key pose.
export function createKeyEffects(T,scene,keys,keyX){
 const U=value=>({value}),v3=(...a)=>new T.Vector3(...a),color=c=>new T.Color(c);
 const waves=new Float32Array(48),seen=new Float64Array(88).fill(-1),groups=[];
 let cursor=0,strikes=0,phase=0,lastLook='',recipe=keyLookPreset('jade-river');
 const shared={kmOpticsWeights:U(v3()),kmFieldDepth:U(1),kmThemeWeights:U(new Float32Array(8)),kmFieldWeights:U(v3()),kmFieldWeights2:U(v3()),kmFieldWeights3:U(v3()),kmFieldWaves:U(waves),
   kmFieldPhase:U(0),kmFieldStrength:U(0),kmFieldScale:U(1),kmReflections:U(1),kmFieldColorA:U(color('#55e8c8')),kmFieldColorB:U(color('#a052ff')),kmFieldPaletteMix:U(0)};
 for(const f of ['rotation','warp','morph','width','glow','hue','saturation','response','decay','relief'])shared['kmField'+f[0].toUpperCase()+f.slice(1)]=U(0);
 const optics=createNativeKeyOptics(T,scene,shared);
 for(const o of [...new Set(keys.map(k=>k.o))]){
   const members=keys.filter(k=>k.o===o),black=members[0].midi%12===1||[3,6,8,10].includes(members[0].midi%12),w=black?.56:.94,len=black?3.95:6.2;
   const data=new T.InstancedBufferAttribute(new Float32Array(members.length*4),4),activity=new T.InstancedBufferAttribute(new Float32Array(members.length),1);o.geometry.setAttribute('aNativeKey',data);o.geometry.setAttribute('aNativeActivity',activity);
   const u={...shared,kmFieldOrigin:U(v3()),kmFieldValid:U(1),kmEnabled:U(0),kmTime:U(0),kmActivity:U(0),kmEnergy:U(0),kmScaleRole:U(0),kmScaleLevel:U(0),kmScaleStyle:U(0),
     kmSeed:U(0),kmWidth:U(w),kmLength:U(len),kmForge:U(0),kmBlack:U(Number(black)),kmMidi:U(0),kmPitchClass:U(0),kmOctave:U(0),kmWeights:U(v3(1,0,0)),
     kmSurface:U(v3(.35,0,0)),kmSurfaceMask:U(v3()),kmColor:U(color('#ffffff')),kmColorMix:U(0),kmCustomAccent:U(color('#ffffff')),kmAccentMix:U(0),kmEmission:U(0),kmEmissionMix:U(0),nativeOriginZ:U(members[0].z)};
   optics.add(o,u,black);
   patchKeyMaterial(o.material,u);
   const patch=o.material.onBeforeCompile;
   o.material.onBeforeCompile=function(sh,r){
     patch.call(this,sh,r);
     sh.vertexShader='attribute vec4 aNativeKey; attribute float aNativeActivity; varying vec4 nativeKeyData; varying float nativeActivity;\n'+sh.vertexShader;
     sh.vertexShader=sh.vertexShader.replace('#include <begin_vertex>','#include <begin_vertex>\nnativeKeyData=aNativeKey;nativeActivity=aNativeActivity;');
     const macros={kmMidi:'nativeKeyData.x',kmPitchClass:'mod(nativeKeyData.x,12.)',kmOctave:'(floor(nativeKeyData.x/12.)-1.)',
       kmSeed:'(mod(nativeKeyData.x,12.)*.618+(floor(nativeKeyData.x/12.)-1.)*.17)',kmActivity:'nativeActivity',kmEnergy:'min(1.,nativeKeyData.z)',
       kmFieldOrigin:'vec3(nativeKeyData.y,0.,nativeOriginZ)',kmScaleRole:'nativeKeyData.w',kmScaleLevel:'step(.5,nativeKeyData.w)'};
     sh.fragmentShader=sh.fragmentShader.replace(/uniform (float|vec3) ([^;]+);/g,(all,type,names)=>{const keep=names.split(',').map(s=>s.trim()).filter(n=>!(n in macros));return keep.length?'uniform '+type+' '+keep.join(',')+';':'';});
     sh.fragmentShader='varying vec4 nativeKeyData; varying float nativeActivity; uniform float nativeOriginZ;\n'+Object.entries(macros).map(([k,v])=>'#define '+k+' ('+v+')\n').join('')+sh.fragmentShader;
   };
   const count=members.length*2,g=new T.PlaneGeometry(1,1),light=new T.InstancedBufferAttribute(new Float32Array(count*4),4),sizes=new T.InstancedBufferAttribute(new Float32Array(count*2),2),seed=new T.InstancedBufferAttribute(new Float32Array(count),1),accent=new T.InstancedBufferAttribute(new Float32Array(count*3),3);
   g.setAttribute('keyLight',light);g.setAttribute('faceSize',sizes);g.setAttribute('lightSeed',seed);g.setAttribute('keyAccent',accent);
   const scaleMaterial=createScaleMaterial(T);scaleMaterial.uniforms.playedMarker.value=1;
   const overlay=new T.InstancedMesh(g,scaleMaterial,count);overlay.name='Native scale guidance '+(black?'black':'white');overlay.renderOrder=6;scene.add(overlay);
   for(let i=0;i<members.length;i++){sizes.setXY(i*2,w-.035,len-.04);sizes.setXY(i*2+1,w-.035,black?.52:.66);seed.setX(i*2,members[i].midi*.618);seed.setX(i*2+1,members[i].midi*.618);}
   groups.push({members,o,data,activity,u,overlay,light,accent,w,len,black});
 }
 function apply(options){
   const id=options.keyLook??'original';recipe=keyLookPreset(id)??keyLookPreset('jade-river');lastLook=id;
   const f=recipe.field,palette=FIELD_PALETTES.find(p=>p.id===f.palette);
   shared.kmFieldWeights.value.set(...['aurora','veins','prism'].map(x=>Number(f.style===x)));
   shared.kmFieldWeights2.value.set(...['liquid','plasma','contour'].map(x=>Number(f.style===x)));
   shared.kmFieldWeights3.value.set(...['patina','resonance','duotone'].map(x=>Number(f.style===x)));
   shared.kmOpticsWeights.value.set(...KEY_OPTICS.map(p=>Number(f.style===p.id)));
   MATERIAL_THEMES.forEach((p,i)=>shared.kmThemeWeights.value[i]=Number(f.style===p.id));
   shared.kmFieldScale.value=f.scale;shared.kmFieldColorA.value.set(palette.a);shared.kmFieldColorB.value.set(palette.b);shared.kmFieldPaletteMix.value=Number(f.palette!=='native');
   // These are key-material reflection weights, not the room or HDR calibration.
   shared.kmReflections.value=id==='original'?1:recipe.lighting.reflections;
   for(const name of ['rotation','warp','morph','width','glow','hue','saturation','response','decay','relief'])shared['kmField'+name[0].toUpperCase()+name.slice(1)].value=f[name];
   for(const group of groups){const {u,black}=group,r=resolveKeyMaterial(recipe,black?61:60),i=['ceramic','astral','metal'].indexOf(r.finish);
     u.kmEnabled.value=Number(id!=='original');u.kmWeights.value.set(Number(i===0),Number(i===1),Number(i===2));u.kmForge.value=Number(r.texture==='forge');
     u.kmSurface.value.set(r.roughness??.35,r.metalness??0,r.wear??0);u.kmSurfaceMask.value.set(Number(r.roughness!==undefined),Number(r.metalness!==undefined),0);
     u.kmColor.value.set(r.color??'#ffffff');u.kmColorMix.value=Number(!!r.color);u.kmCustomAccent.value.set(r.accent??'#ffffff');u.kmAccentMix.value=Number(!!r.accent);u.kmEmission.value=r.emission??0;u.kmEmissionMix.value=Number(r.emission!==undefined);
   }
 }
 function update(dt,t,notes,history,options,scale){
   if(lastLook!==(options.keyLook??'original'))apply(options);
   const f=recipe.field,motion=options.motion!==false,speed=f.speed*(options.keyFlowSpeed??1),step=Math.max(0,Math.min(dt,.1));
   phase=advanceFieldPhase(phase,motion?step:0,speed);shared.kmFieldPhase.value=phase;
   shared.kmFieldStrength.value=f.strength*(options.keyPatternStrength??1);shared.kmFieldGlow.value=f.glow*(options.keyPatternGlow??1);
   shared.kmFieldDepth.value=f.depth*(options.keyOpticalDepth??1);
   const surfaceActive=KEY_OPTICS.some(p=>p.id===f.style)&&shared.kmFieldStrength.value>.001;
   const active=surfaceActive&&shared.kmFieldGlow.value>.001;
   optics.update(f.mist*(options.keyMist??1),active,surfaceActive&&f.style==='tidal-caustics');
   for(let i=0;i<48;i+=4){waves[i+2]+=motion?step*speed/.6:0;if(!motion||waves[i+2]>f.decay*6)waves[i+3]=0;}
   // History contains sub-frame taps too. Never turn a held note into new ripples.
   for(const n of history){const i=n.midi-21;if(n.strike<=seen[i])continue;seen[i]=n.strike;if(!motion||t-n.t>f.decay*6)continue;
     const k=keys.find(k=>k.midi===n.midi);if(!k)continue;const j=cursor*4;waves.set([keyX(n.midi),k.z,Math.max(0,t-n.t)*speed/.6,Math.min(1,n.vel/127)],j);cursor=(cursor+1)%12;strikes++;
   }
   const matrix=new T.Matrix4(),q=new T.Quaternion().setFromAxisAngle(v3(1,0,0),-Math.PI/2),front=new T.Quaternion(),mask=scale?.mask??0,tonic=scale?.tonic??-1;
   for(const group of groups){const {u,members,data,activity,overlay,light,accent,w,len,black}=group;
     u.kmTime.value=phase;u.kmScaleStyle.value=Number(options.scaleStyle==='current');
     overlay.visible=!!mask;overlay.material.uniforms.clock.value=phase;overlay.material.uniforms.uncertain.value=Number(!!scale?.uncertain);overlay.material.uniforms.style.value=Math.max(0,scaleStyles.indexOf(options.scaleStyle??'piping'));
     members.forEach((k,i)=>{const n=notes[k.midi-21],role=(mask&(1<<(k.midi%12)))?(k.midi%12===tonic?2:1):0;
       const a=n?.held?1:Math.max(n?.sounding?.85:0,Math.min(1,(n?.level??0)*3)),dip=(n?.dip??0)*.25;
       data.setXYZW(i,k.midi,keyX(k.midi),n?.level??0,role);activity.setX(i,a);
       for(let face=0;face<2;face++){const j=i*2+face;light.setXYZW(j,1,role,a,face);accent.setXYZ(j,u.kmCustomAccent.value.r,u.kmCustomAccent.value.g,u.kmCustomAccent.value.b);}
       matrix.compose(v3(keyX(k.midi),k.y+(black?.32:.4)+.009-dip,k.z),q,v3(w-.035,len-.04,1));overlay.setMatrixAt(i*2,matrix);
       matrix.compose(v3(keyX(k.midi),k.y-dip,k.z+len*.5+.009),front,v3(w-.035,black?.52:.66,1));overlay.setMatrixAt(i*2+1,matrix);
     });data.needsUpdate=activity.needsUpdate=light.needsUpdate=accent.needsUpdate=overlay.instanceMatrix.needsUpdate=true;
   }
 }
 apply({keyLook:'original'});
 return {update,diagnostics:()=>({look:lastLook,phase,strikes,waves:Array.from(waves),groups:groups.length,scaleWeights:groups.map(g=>g.u.kmScaleStyle.value),scales:groups.map(g=>Array.from(g.light.array))})};
}
