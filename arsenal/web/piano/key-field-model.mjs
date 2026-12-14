import {MATERIAL_THEMES} from './material-themes.mjs';
import {KEY_OPTICS} from './key-optics-model.mjs';

export const KEY_FIELDS=Object.freeze([
  ...KEY_OPTICS,
  ...MATERIAL_THEMES.map(({id,name,description})=>Object.freeze({id,name,description})),
  Object.freeze({id:'off',name:'Off · individual engravings',description:'Each key keeps its own material markings.'}),
  Object.freeze({id:'duotone',name:'Scarlet & cobalt',description:'Flowing black inlays edged with red and blue light. Continuous ribbons cross ivory and obsidian; the letter area stays quiet.'}),
  Object.freeze({id:'aurora',name:'Aurora river',description:'Broad cyan and violet ribbons flow across neighbouring keys.'}),
  Object.freeze({id:'veins',name:'Ember veins',description:'Branching molten seams drift through the keyboard.'}),
  Object.freeze({id:'prism',name:'Prism tide',description:'Large opalescent facets bend and change colour together.'}),
  Object.freeze({id:'liquid',name:'Liquid interference',description:'Luminous pools merge and separate like liquid metal.'}),
  Object.freeze({id:'plasma',name:'Plasma braid',description:'Two flowing filaments weave together, opening into bright knots.'}),
  Object.freeze({id:'contour',name:'Living contours',description:'Luminous topographic lines curl through a slowly changing landscape.'}),
  Object.freeze({id:'patina',name:'Patina currents',description:'Turquoise, violet and coral topographic rings. Light travels along an anchored map; played notes illuminate its contours.'}),
  Object.freeze({id:'resonance',name:'Engraved resonance',description:'Fine metal engravings bend into overlapping wavefronts from your notes; held notes do not restart them.'}),
]);
const knob=(id,label,min,max,value,group='form',unit='ratio',step=.01)=>Object.freeze({id,label,type:'range',range:{min,max,step},default:value,group,unit,recBlocked:true});
export const FIELD_CONTROLS=Object.freeze([
  knob('strength','Pattern coverage',0,1,.8),knob('scale','Pattern size',.2,5,1),
  knob('rotation','Pattern rotation',-180,180,0,'form','deg'),knob('warp','Distortion',0,2,1),
  knob('morph','Shape morph',0,1,0),knob('width','Band width',.25,4,1),
  knob('speed','Motion speed · zero freezes',0,2,.6,'motion'),
  knob('glow','Pattern glow',0,4,1,'colour'),knob('hue','Colour shift',0,360,0,'colour','deg'),
  knob('saturation','Colour saturation',0,2,1,'colour'),
  knob('response','Note reaction',0,2,1,'response'),
  knob('decay','Ripple decay',.3,6,2.4,'response','sec'),
  knob('relief','Surface relief',0,2,.7,'response'),
  knob('depth','Optical depth',0,2,1,'form'),
  knob('mist','Luminous mist · whole keyboard',0,1.5,0,'colour'),
]);
export const LIGHT_CONTROLS=Object.freeze([
  knob('studio','Studio lights',0,1.5,1,'lighting','ratio',.001),knob('reflections','Key reflections',0,1.5,1,'lighting'),
]);
const controlsSettings=(v,list)=>Object.fromEntries(list.map(d=>[d.id,bounded(v?.[d.id],d.default,d.range.min,d.range.max)]));
export const FIELD_PALETTES=Object.freeze([
  {id:'native',name:'Original colours',a:'#55e8c8',b:'#a052ff'},
  {id:'cyber',name:'Cyber mint & violet',a:'#30ffb4',b:'#b026ff'},
  {id:'sunset',name:'Coral & electric blue',a:'#ff6548',b:'#238bff'},
  {id:'acid',name:'Lime & ultraviolet',a:'#ccff20',b:'#8033ff'},
  {id:'glacier',name:'Ice & amber',a:'#59d9ff',b:'#ffaa32'},
]);
const bounded=(n,fallback,min,max)=>Number.isFinite(n)?Math.max(min,Math.min(max,n)):fallback;
export function fieldSettings(value){
  const v=value&&typeof value==='object'?value:{};
  return {style:KEY_FIELDS.some(f=>f.id===v.style)?v.style:'off',...controlsSettings(v,FIELD_CONTROLS),palette:FIELD_PALETTES.some(p=>p.id===v.palette)?v.palette:'native'};
}
export const lightingSettings=value=>controlsSettings(value,LIGHT_CONTROLS);
// Host face corners are rest-pose world coordinates. Mesh geometry is centered locally.
export function keyFieldOrigin(face){
  if(!face||face.length!==12||!Array.from(face).every(Number.isFinite))return null;
  return {x:(face[0]+face[3])*.5,z:(face[2]+face[8])*.5};
}
// Shader phase coefficients are integral hundredths: a 200*pi period preserves every wave.
export const FIELD_PERIOD=200*Math.PI;
export function advanceFieldPhase(phase,dt,speed){
  const step=Number.isFinite(dt)?Math.max(0,Math.min(.1,dt)):0;
  return (phase+step*bounded(speed,0,0,2))%FIELD_PERIOD;
}
