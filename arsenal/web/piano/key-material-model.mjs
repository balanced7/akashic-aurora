import {bodyThemeSettings} from './material-themes.mjs';
import {parseSuffix} from './chordread.js';
import {pcOf} from './spell.js';
import {keyAddress,keySelector,keysForSelector} from './key-address.mjs';
import {fieldSettings,lightingSettings} from './key-field-model.mjs';
// Authored surface families. Shared by every key; individual identities are data.
export const KEY_FINISHES = Object.freeze([
  Object.freeze({id:'ceramic', name:'Abyssal ceramic'}),
  Object.freeze({id:'astral', name:'Astral inlay'}),
  Object.freeze({id:'metal', name:'Brushed titanium'}),
]);
const valid = id => KEY_FINISHES.some(f=>f.id===id);
// Partial recipes: absence means inheritance, never a default that erases a broader assignment.
export function materialRecipe(value){
  if(typeof value==='string')return valid(value)?{finish:value}:{};
  if(!value||typeof value!=='object'||Array.isArray(value))return {};
  const out={};if(valid(value.finish))out.finish=value.finish;
  if(value.texture==='none'||value.texture==='forge')out.texture=value.texture;
  for(const field of ['roughness','metalness','wear'])if(Number.isFinite(value[field]))out[field]=Math.max(field==='roughness'?.04:0,Math.min(1,value[field]));
  if(Number.isFinite(value.emission))out.emission=Math.max(0,Math.min(2,value.emission));
  if(typeof value.color==='string'&&/^#[0-9a-f]{6}$/i.test(value.color))out.color=value.color.toLowerCase();
  if(typeof value.accent==='string'&&/^#[0-9a-f]{6}$/i.test(value.accent))out.accent=value.accent.toLowerCase();
  return out;
}
export function materialSettings(value) {
  const v=value&&typeof value==='object'?value:{};
  const overrides={};
  if(v.overrides&&typeof v.overrides==='object') for(const [note,finish] of Object.entries(v.overrides))
    if(/^(?:[2-9]\d|10[0-8])$/.test(note)&&Number(note)>=21){
      const recipe=materialRecipe(finish);if(Object.keys(recipe).length)overrides[note]=typeof finish==='string'?finish:recipe;
    }
  const regions={};
  if(v.regions&&typeof v.regions==='object')for(const [target,value] of Object.entries(v.regions)){
    const selector=keySelector(target),recipe=materialRecipe(value);
    if(selector&&!selector.startsWith('key:')&&Object.keys(recipe).length)regions[selector]=recipe;
  }
  const body=bodyThemeSettings(v.body);
  return {...(body?{body}:{}),enabled:v.enabled===true,scope:v.scope==='all'?'all':'octave',
    collection:valid(v.collection)?v.collection:'ceramic',harmony:v.harmony===true,overrides,regions,field:fieldSettings(v.field),lighting:lightingSettings(v.lighting)};
}
export function resolveKeyMaterial(settings,value){
  const a=keyAddress(value);if(!a)return null;
  const regions=settings.regions||{};
  return {finish:settings.collection,...regions.all,...regions[a.black?'black':'white'],...regions['octave:'+a.octave],
    ...regions['note:'+a.pitchClass],...materialRecipe(settings.overrides?.[a.midi])};
}
export function keyFinish(settings,midi) { return resolveKeyMaterial(settings,midi)?.finish||settings.collection; }
export function materialAssignment(settings,selector){
  const s=keySelector(selector);return materialRecipe(s?.startsWith('key:')?settings.overrides?.[s.slice(4)]:settings.regions?.[s]);
}
export function setMaterialAssignment(settings,selector,recipe){
  const s=keySelector(selector);if(!s)return null;
  const next=materialSettings(settings),map=s.startsWith('key:')?next.overrides:next.regions,key=s.startsWith('key:')?s.slice(4):s;
  const clean=materialRecipe(recipe);if(Object.keys(clean).length)map[key]=clean;else delete map[key];
  return next;
}
// Direct editing changes only one field on the selected physical keys; group recipes remain intact.
export function setSelectedMaterialField(settings,selector,field,value){
  if(!keySelector(selector))return null;const next=materialSettings(settings);
  for(const a of keysForSelector(selector)){
    const recipe=materialRecipe(next.overrides[a.midi]);
    if(value===undefined)delete recipe[field];else Object.assign(recipe,materialRecipe({[field]:value}));
    if(Object.keys(recipe).length)next.overrides[a.midi]=recipe;else delete next.overrides[a.midi];
  }
  return next;
}
export function selectedMaterialValues(settings,selector){
  const keys=keysForSelector(selector),resolved=keys.map(a=>resolveKeyMaterial(settings,a.midi)),exact=keys.map(a=>materialRecipe(settings.overrides[a.midi]));
  const values={},assigned={},mixed={};
  for(const f of ['finish','texture','roughness','metalness','wear','emission','color','accent']){
    values[f]=resolved.find(r=>r[f]!==undefined)?.[f];assigned[f]=exact.some(r=>r[f]!==undefined);mixed[f]=resolved.some(r=>r[f]!==resolved[0]?.[f]);
  }
  return {values,assigned,mixed};
}
export function clearSelectedMaterialEdits(settings,selector){
  if(!keySelector(selector))return null;const next=materialSettings(settings);
  for(const a of keysForSelector(selector))delete next.overrides[a.midi];return next;
}
const study=(id,name,white,black)=>Object.freeze({id,name,regions:Object.freeze({white:Object.freeze(white),black:Object.freeze(black)})});
export const KEY_MATERIAL_STUDIES=Object.freeze([
  study('jade','Tidal jade',{finish:'ceramic',color:'#228e87',roughness:.3,metalness:.18,accent:'#4dffc8',emission:.5},{finish:'metal',color:'#341744',roughness:.22,metalness:.55,accent:'#cb6dff',emission:.8}),
  study('rose','Rose alloy',{finish:'metal',color:'#c5667f',roughness:.37,metalness:.38,wear:.13,accent:'#ffb389',emission:.5},{finish:'ceramic',color:'#183e70',roughness:.16,metalness:.2,accent:'#36beff',emission:.7}),
  study('amethyst','Amethyst dusk',{finish:'astral',color:'#8965b9',roughness:.28,metalness:.25,accent:'#e5a4ff',emission:.7},{finish:'metal',color:'#12585d',roughness:.48,metalness:.6,accent:'#48ffcf',emission:.9}),
  study('copper','Lunar copper',{finish:'metal',color:'#28657d',roughness:.52,metalness:.4,wear:.22,accent:'#52e0ff',emission:.5},{finish:'metal',color:'#b37942',roughness:.32,metalness:.72,wear:.15,accent:'#ffc768',emission:.65}),
  study('porcelain','Porcelain & obsidian',{finish:'ceramic',color:'#eeeae0',roughness:.16,metalness:0,wear:0},{finish:'astral',color:'#080b10',roughness:.13,metalness:0,wear:0}),
  study('satin','Satin & graphite',{finish:'ceramic',color:'#d4d9d9',roughness:.7,metalness:.05,wear:0},{finish:'metal',color:'#151a1d',roughness:.84,metalness:.12,wear:0}),
  study('relic','Relic alloy',{finish:'ceramic',color:'#c5baa0',roughness:.52,metalness:.05,wear:.6},{finish:'metal',color:'#20262b',roughness:.42,metalness:.7,wear:.5}),
  study('moonstone','Moonstone & oil-slick',{finish:'astral',color:'#dedbed',roughness:.19,metalness:.22,wear:0,accent:'#9c7dff',emission:.4},{finish:'metal',color:'#121222',roughness:.16,metalness:.82,wear:.08,accent:'#61dbd4',emission:.65}),
  study('glacial','Glacial circuit',{finish:'ceramic',color:'#d5e5e6',roughness:.74,metalness:0,wear:.12,accent:'#4ce5ff',emission:.9},{finish:'astral',color:'#101b25',roughness:.21,metalness:.25,wear:.06,accent:'#72cfff',emission:1.2}),
  study('solar','Solar forge',{finish:'ceramic',texture:'forge',color:'#e4d8bd',roughness:.43,metalness:.08,wear:.28,accent:'#ffb84a',emission:.55},{finish:'metal',texture:'forge',color:'#1c1918',roughness:.58,metalness:.74,wear:.66,accent:'#ff722d',emission:1.4}),
]);
export function materialStudy(id){const s=KEY_MATERIAL_STUDIES.find(s=>s.id===id);return s?materialSettings({enabled:true,scope:'all',collection:'ceramic',regions:s.regions}):null;}
export function keyInMaterialScope(settings,midi) {
  return settings.enabled&&Number.isInteger(midi)&&midi>=21&&midi<=108&&(settings.scope==='all'||midi>=60&&midi<=71);
}
// A visual mapping of the existing reader's named chord, never a second detector.
// Only explicit supported suffixes receive a mapping. Clusters and uncertain readings abstain.
export function harmonyFinish(info) {
  if(info?.kind!=='chord'||info?.band==='ambiguous'||info?.band==='none'||info?.no3)return null;
  const suffix=info.suffix;
  if(typeof suffix!=='string')return null;
  const parsed=parseSuffix(suffix);
  if(!parsed.known||parsed.no3||!Number.isInteger(info.root?.letter)||info.root.letter<0||info.root.letter>6||!Number.isFinite(info.root.acc))return null;
  const root=pcOf(info.root);
  const intervals=new Set((info.notes||[]).filter(n=>Number.isFinite(n.midi)).map(n=>(n.midi-root+120)%12));
  if(intervals.size<3||!intervals.has(0))return null;
  if(parsed.family==='min'&&intervals.has(3))return 'astral';
  if(parsed.family==='maj'&&intervals.has(4))return 'ceramic';
  if(parsed.family==='sus'&&(intervals.has(2)||intervals.has(5))||parsed.family==='dim'&&intervals.has(3)||parsed.family==='aug'&&intervals.has(4))return 'metal';
  return null;
}

export function materialActivity(key) {
  return Math.min(1,Math.max(0,...['glow','cueGlow','ghostLevel','holdLevel','rimLevel','target','cueTarget'].map(k=>Number.isFinite(key[k])?key[k]:0))*3);
}
export function createHarmonyFinishGate() {
  let pending=null,elapsed=0,current=null;
  return {
    update(dt,info,hasNotes) {
      const next=hasNotes?harmonyFinish(info):null;
      if(next!==pending){pending=next;elapsed=0;}
      elapsed+=Number.isFinite(dt)?Math.max(0,Math.min(.1,dt)):0;
      if(elapsed>=(next===null?.35:.24))current=next;
      return current;
    },
    reset(){pending=null;elapsed=0;current=null;},
  };
}
