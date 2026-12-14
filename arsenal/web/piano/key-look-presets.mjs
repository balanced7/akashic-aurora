import {MATERIAL_THEMES} from './material-themes.mjs';
import {KEY_OPTICS_LOOKS} from './key-optics-model.mjs';
import {materialStudy,materialSettings} from './key-material-model.mjs';
import {fieldSettings} from './key-field-model.mjs';

// Combined keyboard recipes, independent of instrument, camera, labels and MIDI.
export const KEY_LOOK_PRESETS=Object.freeze([
  ...KEY_OPTICS_LOOKS,
  {id:'amethyst-plasma',name:'Amethyst plasma',study:'amethyst',description:'Violet ceramic · mint shadows · neon filaments',field:{style:'plasma',strength:1,scale:1.2,morph:.55,glow:1.8}},
  {id:'jade-river',name:'Jade river',study:'jade',description:'Sea-green ceramic · broad aurora ribbons',field:{style:'aurora',strength:1,scale:.85,morph:.3,glow:1.5,palette:'cyber'}},
  {id:'copper-contours',name:'Copper contours',study:'copper',description:'Weathered blue metal · amber contour lines',field:{style:'contour',strength:.9,scale:1.2,morph:.4,glow:1.6,palette:'glacier'}},
  {id:'patina-currents',name:'Patina currents',study:'porcelain',description:'Jewel-tone topography · nested rings · travelling light',regions:{white:{finish:'ceramic',color:'#80bfc9',accent:'#65ffe0',roughness:.38,metalness:.16,wear:0,emission:.18},black:{finish:'metal',color:'#121b39',accent:'#c597ff',roughness:.3,metalness:.38,wear:0,emission:.22}},field:{style:'patina',strength:1,scale:1.15,morph:.3,warp:.65,width:1,speed:.4,glow:1.15,response:1.25,decay:2.8,relief:.65},lighting:{studio:.46,reflections:.65}},
  {id:'engraved-resonance',name:'Engraved resonance',study:'copper',description:'Etched bronze · interference rings · lingering resonance',field:{style:'resonance',strength:.95,scale:1.2,morph:.3,warp:.7,width:.85,speed:.6,glow:1.6,response:1.35,decay:2.1,relief:1.1},lighting:{studio:.3,reflections:.6}},
  ...MATERIAL_THEMES,
  {id:'solar-embers',name:'Solar embers',study:'solar',description:'Forged enamel · slowly moving molten seams',field:{style:'veins',strength:.75,scale:.8,speed:.35,glow:1.5}},
]);
export function keyLookPreset(id){
  const preset=KEY_LOOK_PRESETS.find(p=>p.id===id);
  return preset?materialSettings({...materialStudy(preset.study),...(preset.regions?{regions:preset.regions}:{}),...(preset.body?{body:preset.body}:{}),field:fieldSettings(preset.field),lighting:preset.lighting||{studio:.28,reflections:.35}}):null;
}
export function matchingKeyLook(settings){
  const signature=JSON.stringify(materialSettings(settings));
  return KEY_LOOK_PRESETS.find(p=>JSON.stringify(keyLookPreset(p.id))===signature)||null;
}
