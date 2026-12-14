// The authored instrument behavior runs in V8. There is no DOM, WebGL context,
// browser event loop, filesystem or network API. C# owns rendering and input.
import * as Three from 'three';
import {RoundedBoxGeometry} from 'three/addons/geometries/RoundedBoxGeometry.js';
import {getDFGLUT} from 'three/src/renderers/shaders/DFGLUTData.js';
import {INSTRUMENTS as ORIGINAL_INSTRUMENTS} from '../../../arsenal/web/piano/instruments/catalog.js';
import {THEMES,THEME_CATALOG} from './themes.mjs';
const INSTRUMENTS=[...ORIGINAL_INSTRUMENTS,...THEME_CATALOG];
import keylab from '../../../arsenal/web/piano/instruments/keylab88mk3.js';
import concert from '../../../arsenal/web/piano/instruments/concert-grand.js';
import upright from '../../../arsenal/web/piano/instruments/upright.js';
import suitcase from '../../../arsenal/web/piano/instruments/suitcase-ep.js';
import synth from '../../../arsenal/web/piano/instruments/vintage-synth.js';
import crystal from '../../../arsenal/web/piano/instruments/glass-piano.js';
import aether from '../../../arsenal/web/piano/instruments/aether.js';
import solstice from '../../../arsenal/web/piano/instruments/solstice.js';
import nocturne from '../../../arsenal/web/piano/instruments/nocturne.js';
import aurora from '../../../arsenal/web/piano/instruments/light-kimi-aurora.js';
import orrery from '../../../arsenal/web/piano/instruments/light-deepseek-orrery.js';
import ornithopter from '../../../arsenal/web/piano/instruments/light-vandor-ornithopter.js';
import abyssal from '../../../arsenal/web/piano/instruments/light-vandor-abyssal.js';
import {noteColor as paletteColor} from './palette.mjs';
import {prepareShader} from './shaders.mjs';
import {studioProbe} from './studio-probe.mjs';
import {createKeyEffects,createScaleResolver} from './key-effects.mjs';
const modules=Object.fromEntries([keylab,concert,upright,suitcase,synth,crystal,aether,solstice,nocturne,aurora,orrery,ornithopter,abyssal,...THEMES].map(x=>[x.id,x]));
// Native studio reflection sampling replaces WebGL's renderer-owned PMREM bake.
class NativeEnvironment { fromEquirectangular(texture){return {texture,dispose(){}};} dispose(){} }
const THREE={...Three,PMREMGenerator:NativeEnvironment};
const black=m=>[1,3,6,8,10].includes(m%12),white=[0,-1,1,-1,2,3,-1,4,-1,5,-1,6],bc={1:.9,3:2.1,6:3+6/7,8:5,10:3+22/7};
const keyX=m=>Math.floor(m/12)*7+(black(m)?bc[m%12]:white[m%12]+.5)-38;
let scene,handle,camera,drawables=[],textures=[],textureIds=new Map(),keys=[],frame=0,options={},palette='Prism',appliedOptions={};
let history=[],seen=new Float64Array(88).fill(-1e9),state={pressed:new Map(),sounding:new Map(),notes:[],pedal:false};
let canvasCount=0,canvases=[];
let nativeClock=0,resizePending=true,keyEffects,resolveScale;
if(!globalThis.performance)globalThis.performance={now:()=>nativeClock*1000};
const array=v=>Array.from(v);
const fakeCanvas=()=>{
 const canvas={width:1,height:1,_nativeId:canvasCount++,_commands:[]};canvases.push(canvas);
 const values={font:'10px sans-serif',fillStyle:'#000',strokeStyle:'#000',globalAlpha:1,textAlign:'start',textBaseline:'alphabetic',lineWidth:1};
 const gradient=(...args)=>{const g={gradient:args,stops:[]};g.addColorStop=(n,c)=>g.stops.push([n,c]);return g;};
 const ctx=new Proxy(values,{get(o,k){if(k==='canvas')return canvas;if(k==='measureText')return text=>({width:String(text).length*(parseFloat(o.font.match(/[\d.]+px/)?.[0])||10)*.57});
   if(k==='createLinearGradient'||k==='createRadialGradient')return gradient;
   if(k==='createImageData'||k==='getImageData')return (...a)=>({width:a.at(-2),height:a.at(-1),data:new Uint8ClampedArray(a.at(-2)*a.at(-1)*4)});
   if(k in o)return o[k];return (...a)=>{canvas._commands.push([k,...a]);};},set(o,k,v){o[k]=v;canvas._commands.push(['set',k,v]);return true;}});
 canvas.getContext=()=>ctx;return canvas;
};
if(!globalThis.document)globalThis.document={createElement:tag=>{if(tag!=='canvas')throw Error('Unsupported DOM request '+tag);return fakeCanvas();}};
if(!globalThis.console)globalThis.console={warn(){},log(){},error(){}};
const noteColor=(m,v,c)=>paletteColor(m,v,c,palette);
const renderer={getContext:()=>({drawingBufferWidth:renderer.width,drawingBufferHeight:renderer.height}),info:{render:{frame:0}},getCurrentViewport:v=>v.set(0,0,renderer.width,renderer.height),getSize:v=>v.set(renderer.width,renderer.height),getDrawingBufferSize:v=>v.set(renderer.width,renderer.height),getPixelRatio:()=>1,getRenderTarget:()=>null,extensions:{has:()=>false},width:1440,height:900};
function visible(o){for(let p=o;p;p=p.parent)if(!p.visible)return false;return o.material?.visible!==false;}
function textureId(t){if(!t)return -1;if(!textureIds.has(t)){textureIds.set(t,textures.length);textures.push(t);}return textureIds.get(t);}
function value(v){if(v==null)return 0;if(v.isTexture)return {texture:textureId(v)};if(typeof v==='number'||typeof v==='boolean')return v;if(v.isColor)return [v.r,v.g,v.b];if(v.elements)return array(v.elements);if(v.toArray)return v.toArray();if(Array.isArray(v))return v.flatMap(x=>typeof x==='number'?x:value(x));if(ArrayBuffer.isView(v))return array(v);throw Error('Unsupported uniform '+v.constructor?.name);}
function textureData(t,initial){const im=t.image;if(!im)return null;const data={id:textureId(t),width:im.width,height:im.height,srgb:t.colorSpace===THREE.SRGBColorSpace,flip:t.flipY,repeat:t.wrapS===THREE.RepeatWrapping,nearest:t.magFilter===THREE.NearestFilter,minFilter:t.minFilter,mipmaps:t.generateMipmaps,anisotropy:t.anisotropy};
 if(ArrayBuffer.isView(im.data)){data.data=t.type===THREE.HalfFloatType?Array.from(im.data,THREE.DataUtils.fromHalfFloat):array(im.data);data.float=im.data instanceof Float32Array||t.type===THREE.HalfFloatType;data.channels=t.format===THREE.RedFormat?1:t.format===THREE.RGFormat?2:t.format===THREE.RGBFormat?3:4;}
 else if(im.toBuffer&&initial)data.png=im.toBuffer('image/png').toString('base64');
 else if(!initial&&im._commands?.length){data.commands=im._commands;im._commands=[];}
 return data;
}
const maps=['map','alphaMap','emissiveMap','bumpMap','normalMap','roughnessMap','metalnessMap','aoMap','clearcoatMap','clearcoatRoughnessMap','clearcoatNormalMap','transmissionMap','thicknessMap'];
function materialUniforms(m){const u={diffuse:value(m.color??new THREE.Color(1,1,1)),opacity:m.opacity,emissive:value((m.emissive??new THREE.Color()).clone().multiplyScalar(m.emissiveIntensity??1)),roughness:m.roughness??1,metalness:m.metalness??0,ior:m.ior??1.5,clearcoat:m.clearcoat??0,clearcoatRoughness:m.clearcoatRoughness??0,transmission:m.transmission??0,thickness:m.thickness??0,attenuationColor:value(m.attenuationColor??new THREE.Color(1,1,1)),attenuationDistance:Number.isFinite(m.attenuationDistance)?m.attenuationDistance:1e10,dispersion:m.dispersion??0,iridescence:m.iridescence??0,iridescenceIOR:m.iridescenceIOR??1.3,iridescenceThicknessMinimum:m.iridescenceThicknessRange?.[0]??100,iridescenceThicknessMaximum:m.iridescenceThicknessRange?.[1]??400,specularColor:value(m.specularColor??new THREE.Color(1,1,1)),specularIntensity:m.specularIntensity??1,envMapIntensity:m.envMapIntensity??1,bumpScale:m.bumpScale??1,normalScale:value(m.normalScale??new THREE.Vector2(1,1)),clearcoatNormalScale:value(m.clearcoatNormalScale??new THREE.Vector2(1,1)),reflectivity:m.reflectivity??.5,shininess:m.shininess??30,specular:value(m.specular??new THREE.Color(.1,.1,.1)),alphaTest:m.alphaTest??0};
 if(m.isMeshStandardMaterial){
  // Crystal's authored look has no environment. Add restrained studio glints,
  // rather than covering its transparent panes with a bright reflected card.
  u.nativeEnvironmentWeight=(m.envMapIntensity??1)*(m.transmission>0&&!m.envMap ? .35:1);
  u.nativeStudioMap={texture:textureId(studioProbe(THREE))};
  u.ambientLightColor=[0,0,0];
  u.nativeStudioKey=options.lighting==='Ember'?[1,.56,.24]:[1,.88,.68];
  u.nativeStudioFill=[.9,.94,1];
  u.nativeStudioRim=options.lighting==='Aurora'?[.16,1,.65]:options.lighting==='Nocturne'?[.56,.3,1]:[.38,.64,1];
 }
 if(m.isMeshStandardMaterial)u.dfgLUT={texture:textureId(getDFGLUT())};
 for(const n of maps)if(m[n]){u[n]={texture:textureId(m[n])};m[n].updateMatrix();u[n+'Transform']=array(m[n].matrix.elements);}
 if(m._nativeUniforms)for(const [n,v]of Object.entries(m._nativeUniforms))u[n]=value(v.value);
 if(m.uniforms)for(const [n,v]of Object.entries(m.uniforms))u[n]=value(v.value);
 return u;}
function lights(){const list=[];scene.traverse(o=>{if(!o.isLight||!visible(o))return;const p=new THREE.Vector3().setFromMatrixPosition(o.matrixWorld);const target=o.target?new THREE.Vector3().setFromMatrixPosition(o.target.matrixWorld):new THREE.Vector3();list.push({type:o.type,color:value(o.color.clone().multiplyScalar(o.intensity)),position:p.toArray(),target:target.toArray(),ground:o.groundColor?value(o.groundColor.clone().multiplyScalar(o.intensity)):null,distance:o.distance??0,decay:o.decay??2,angle:o.angle??0,penumbra:o.penumbra??0});});return list;}
function attributes(o,initial){const attrs={...o.geometry.attributes};if(o.isInstancedMesh){attrs.instanceMatrix=o.instanceMatrix;if(o.instanceColor)attrs.instanceColor=o.instanceColor;}const result=[];
 for(const [name,a]of Object.entries(attrs)){if(!initial&&a.version===o._nativeVersions?.[name])continue;(o._nativeVersions??={})[name]=a.version;const values=a.isInterleavedBufferAttribute?Array.from({length:a.count*a.itemSize},(_,i)=>a.data.array[Math.floor(i/a.itemSize)*a.data.stride+a.offset+i%a.itemSize]):array(a.array);result.push({name,size:a.itemSize,divisor:a.isInstancedBufferAttribute?1:0,data:values});}return result;}
function snapshot(initial){scene.updateMatrixWorld(true);renderer.info.render.frame=++frame;
 // Hooks update view-dependent candle/case uniforms and viewport-dependent lines.
 for(const o of [...drawables].sort((a,b)=>a.renderOrder-b.renderOrder))if(visible(o)&&o.name!=='glass studio-map hook')o.onBeforeRender?.(renderer,scene,camera,o.geometry,o.material,null);
 const lightList=lights(),lightCounts={};for(const l of lightList)lightCounts[l.type]=(lightCounts[l.type]??0)+1;
 const meshes=drawables.map((o,id)=>{const m=o.material,g=o.geometry;const d={id,visible:visible(o),matrix:array(o.matrixWorld.elements),attributes:attributes(o,initial),count:o.isInstancedMesh?o.count:g.isInstancedBufferGeometry?g.instanceCount:1,uniforms:materialUniforms(m),order:o.renderOrder,transparent:m.transparent,blending:m.blending,blendSrc:m.blendSrc,blendDst:m.blendDst,blendEquation:m.blendEquation,blendSrcAlpha:m.blendSrcAlpha,blendDstAlpha:m.blendDstAlpha,blendEquationAlpha:m.blendEquationAlpha,premultiplied:m.premultipliedAlpha,additive:m.blending===THREE.AdditiveBlending,depthWrite:m.depthWrite,depthTest:m.depthTest,side:m.side,transmission:(m.transmission??0)>0,start:g.drawRange.start,drawCount:Number.isFinite(g.drawRange.count)?g.drawRange.count:(g.index?.count??g.attributes.position.count)};
 if(initial){d.name=o.name||`${o.type}-${id}`;d.mode=o.isPoints?'points':o.isLineSegments?'lines':o.isLine?'lineStrip':'triangles';d.indices=g.index?array(g.index.array):null;d.vertices=g.attributes.position.count;Object.assign(d,prepareShader(THREE,o,lightCounts));d.uniforms=materialUniforms(m);}return d;});
 const tex=[];for(const t of textures){if(initial||t.version!==t._nativeVersion){t._nativeVersion=t.version;const d=textureData(t,initial);if(d)tex.push(d);}}
 return {meshes,textures:tex,lights:lightList,chord:state.chord?.name??''};}
function makeKeys(first,last,style={}){for(const b of [false,true]){const midis=Array.from({length:last-first+1},(_,i)=>first+i).filter(m=>black(m)===b);const g=new RoundedBoxGeometry(b?.56:.94,b?.64:.8,b?3.95:6.2,3,.06);const glow=new THREE.InstancedBufferAttribute(new Float32Array(midis.length*3),3);g.setAttribute('aKeyGlow',glow);
 const m=new THREE.MeshPhysicalMaterial({color:b?(style.blackColor??0x0b0c10):(style.whiteColor??0xe8e4db),roughness:b?.24:.3,clearcoat:.3,clearcoatRoughness:.18});m.onBeforeCompile=sh=>{sh.vertexShader=sh.vertexShader.replace('#include <common>','#include <common>\nattribute vec3 aKeyGlow; varying vec3 vKeyGlow;').replace('#include <begin_vertex>','#include <begin_vertex>\nvKeyGlow=aKeyGlow;');sh.fragmentShader=sh.fragmentShader.replace('#include <common>','#include <common>\nvarying vec3 vKeyGlow;').replace('#include <color_fragment>','#include <color_fragment>\nfloat notePeak=max(vKeyGlow.r,max(vKeyGlow.g,vKeyGlow.b));\nvec3 noteTint=vKeyGlow/max(notePeak,.00001);\ndiffuseColor.rgb=mix(diffuseColor.rgb,noteTint*.42,smoothstep(0.,.35,notePeak)*.88);').replace('#include <emissivemap_fragment>','#include <emissivemap_fragment>\ntotalEmissiveRadiance+=vKeyGlow;');};
 const o=new THREE.InstancedMesh(g,m,midis.length);o.name=b?'Ebony keys':'Ivory keys';const matrix=new THREE.Matrix4();midis.forEach((midi,index)=>{const y=b?.20:-.4,z=b?-3.1+3.95/2:0;o.setMatrixAt(index,matrix.makeTranslation(keyX(midi),y,z));keys.push({o,midi,y,z,index,glow});});scene.add(o);}}
function pageBody(){const m=new THREE.MeshPhysicalMaterial({color:0x050609,roughness:.24,clearcoat:1});for(const [w,h,d,x,y,z]of [[56.4,1.5,8.3,0,-1.55,-1.45],[1.5,2.95,9.5,-27.1,-.83,-1],[1.5,2.95,9.5,27.1,-.83,-1],[52.7,1.95,2.35,0,.14,-4.46]]){const o=new THREE.Mesh(new RoundedBoxGeometry(w,h,d,4,.3),m);o.position.set(x,y,z);scene.add(o);}}
globalThis.nativeInit=(id,opts='{}')=>{
 handle?.dispose?.();resizePending=true;options=JSON.parse(opts);palette=options.palette??'Prism';drawables=[];textures=[];textureIds=new Map();keys=[];history=[];seen.fill(-1e9);canvases=[];canvasCount=0;frame=0;appliedOptions={};
 let seed=12345;Math.random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return seed/4294967296;};
 scene=new THREE.Scene();camera=new THREE.PerspectiveCamera(32,1,.5,1200);camera.position.set(128,86,101);camera.lookAt(-3,1,-25);camera.updateMatrixWorld();
 const instrument=modules[id];if(id!=='page'&&!instrument)throw Error('Unknown instrument '+id);
 renderer.width=1440;renderer.height=900;
 const ctx={THREE,RoundedBoxGeometry,scene,camera,renderer,envMap:null,keyX,isBlack:black,KEY:{first:21,last:108},span:{left:-26,right:26,keyFront:3.1,keyBack:-3.1,keyTop:0,railY:1.12,floorY:-30.3},supportsKeyRange:true,framing:{w:1440,h:900,dpr:1},noteColor,ornamentalMotion:()=>options.motion!==false,options:id==='glass-piano'?{...options,glass:'crystal',lid:options.lid===false?'off':'long',desk:true,underkey:options.underkey??'off',runes:options.runes??'runes'}:{}};
 handle=instrument?.create(ctx)??{group:new THREE.Group(),update(){},stage:{floorY:-2.3}};if(!handle.group.parent)scene.add(handle.group);handle.setActive?.(true);
 // Gold uses conductor reflectance (sRGB F0 from Filament's measured-metal
 // table), without an unrelated white varnish layer over the metal.
 if(id==='glass-piano')scene.traverse(o=>{if(o.material?.name==='Crystal gold frame'){o.material.color.set(0xffd891);o.material.metalness=1;o.material.roughness=.28;o.material.clearcoat=0;}});
 const stage={...instrument?.hints,...handle.hints,...handle.stageHints,...handle.stage};if(id==='page'||stage.hideStageBody===false)pageBody();
 makeKeys(instrument?.keySpan?.first??21,instrument?.keySpan?.last??108,handle.keyStyle??instrument?.keyStyle);
 keyEffects=createKeyEffects(THREE,scene,keys,keyX);resolveScale=createScaleResolver();
 const floorY=stage.floorY??-30.3;
 const floor=new THREE.Mesh(new THREE.PlaneGeometry(1600,1600),new THREE.MeshStandardMaterial({color:0x05080e,roughness:.6}));floor.rotation.x=-Math.PI/2;floor.position.y=floorY-.08;floor.name='Native floor';scene.add(floor);
 // Studio illumination and reflections both come from the baked source rig.
 // Authored local lights and MIDI note spill remain dynamic.
 for(let i=0;i<3;i++){const l=new THREE.PointLight(0xffffff,0,18,2);l.name='Native note spill';scene.add(l);}
 handle.resize?.(ctx.framing);state={pressed:new Map(),sounding:new Map(),notes:[],pedal:false};handle.update(1/60,0,state);
 scene.traverse(o=>{if(o.geometry){if(Array.isArray(o.material))throw Error('Material array needs explicit geometry groups: '+o.name);drawables.push(o);}});
 const data=snapshot(true);data.id=id;data.name=INSTRUMENTS.find(x=>x.id===id).name;data.stage={floorY};data.views=Object.fromEntries(Object.entries(handle.views??{}).map(([k,v])=>[k,typeof v==='function'?v():v]));if(typeof handle.views?.hero==='function')handle.views.hero();if(!data.views.hero)data.views.hero={from:[56,36,72],target:[0,6,-3],fov:34};if(!data.views.close)data.views.close={from:[14,14,28],target:[0,6,-3],fov:34};if(id==='page')data.views={hero:{from:[-68,48,62],target:[0,-1,-1],fov:32},close:{from:[16,12,18],target:[0,-1,-1],fov:34}};data.first=instrument?.keySpan?.first??21;data.last=instrument?.keySpan?.last??108;
 for(const c of canvases)c._commands=[];
 return JSON.stringify(data);
};
globalThis.nativeFrame=(dt,t,json,view,projection,w,h,optionsJson)=>{
 nativeClock=t;
 options=JSON.parse(optionsJson);palette=options.palette??'Prism';const input=JSON.parse(json);state.pressed.clear();state.sounding.clear();state.pedal=input.pedal;
 for(const n of input.notes){const rec={midi:n.midi,vel:n.velocity,t0:n.strike,t:n.strike,held:n.held,strike:n.strikeId};if(n.held)state.pressed.set(n.midi,rec);if(n.sounding)state.sounding.set(n.midi,rec);const i=n.midi-21;if(n.strikeId>seen[i]){seen[i]=n.strikeId;if(n.strikeId>0&&t-n.strike<8)history.push({midi:n.midi,vel:n.velocity,t:n.strike,t0:n.strike,strike:n.strikeId});}}
 history=history.filter(n=>t-n.t<8);state.notes=history;
 state.chord=input.chord?.name?input.chord:null;
 camera.matrixWorldInverse.fromArray(JSON.parse(view));camera.matrixWorld.copy(camera.matrixWorldInverse).invert();camera.position.setFromMatrixPosition(camera.matrixWorld);camera.projectionMatrix.fromArray(JSON.parse(projection));camera.projectionMatrixInverse.copy(camera.projectionMatrix).invert();const resized=resizePending||renderer.width!==w||renderer.height!==h;renderer.width=w;renderer.height=h;if(resized){handle.resize?.({w,h,dpr:1});resizePending=false;}
 if(appliedOptions.canopy!==options.canopy)handle.setCanopy?.(options.canopy??'ribbons');if(appliedOptions.lid!==options.lid)handle.setOptions?.({lid:options.lid===false?'off':'long'});
 if(appliedOptions.underkey!==options.underkey||appliedOptions.runes!==options.runes)handle.setOptions?.({underkey:options.underkey??'off',runes:options.runes??'runes'});
 if(['soundboard','spaceBrightness','spaceDepth','spaceStars','spaceClouds','spaceSpeed','bodyFlow','bodyGlow'].some(k=>appliedOptions[k]!==options[k]))
   handle.setOptions?.({soundboard:options.soundboard??'wood',spaceBrightness:options.spaceBrightness??1,spaceDepth:options.spaceDepth??1,
     spaceStars:options.spaceStars??1,spaceClouds:options.spaceClouds??1,spaceSpeed:options.spaceSpeed??1,bodyFlow:options.bodyFlow??'off',bodyGlow:options.bodyGlow??1});
 appliedOptions={...options};handle.update(dt,t,state);
 const keyMatrix=new THREE.Matrix4(),keyColor=new THREE.Color();for(const k of keys){const n=input.notes[k.midi-21];k.o.setMatrixAt(k.index,keyMatrix.makeTranslation(keyX(k.midi),k.y-(n?.dip??0)*.25,k.z));noteColor(k.midi,100,keyColor).multiplyScalar((n?.level??0)*.8);k.glow.setXYZ(k.index,keyColor.r,keyColor.g,keyColor.b);k.glow.needsUpdate=true;k.o.instanceMatrix.needsUpdate=true;}
 keyEffects.update(dt,t,input.notes,history,options,resolveScale(options,input.harmony,t));
 const recent=input.notes.filter(n=>n.sounding).sort((a,b)=>b.strike-a.strike).slice(0,3);let index=0;scene.traverse(o=>{if(o.name==='Native note spill'){const n=recent[index++];if(n){o.position.set(keyX(n.midi),2.1,-1.4);noteColor(n.midi,n.velocity,o.color);o.intensity=n.level*12*(options.spill??1);}else o.intensity=0;}});
 return JSON.stringify(snapshot(false));
};
globalThis.nativeCatalog=()=>JSON.stringify(INSTRUMENTS);
globalThis.nativeDebug=()=>({scene,handle,drawables,textures,keyEffects:keyEffects.diagnostics()});
