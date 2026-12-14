// Original coordinated surface studies. Stable order is the shared GPU family index.
const region=(color,accent,roughness,metalness,finish='ceramic')=>({finish,color,accent,roughness,metalness,wear:0,emission:.22});
const theme=(id,name,description,white,black,field,coverage=.72)=>Object.freeze({id,name,description,study:'porcelain',regions:{white,black},field:{style:id,strength:1,scale:1,warp:.65,morph:.35,width:1,speed:.4,glow:.65,response:1,decay:3,relief:1,...field},body:{enabled:true,coverage},lighting:{studio:({opal:.62,dragon:.45,kintsugi:.7,velvet:.7,mercury:.8,atlas:.42,glacial:.65,calligraphy:.65})[id],reflections:id==='mercury'?1.2:1}});
export const MATERIAL_THEMES=Object.freeze([
  theme('opal','Black opal','Pearl & black opal · shifting fire beneath polished stone',region('#c9dcd8','#88ffd5',.18,.16),region('#101625','#b08cff',.12,.28,'astral'),{scale:1.35,glow:.38,speed:.3},.64),
  theme('dragon','Abyssal dragon','Midnight scales · bioluminescent seams · a passing sea dragon',region('#17444d','#38efda',.32,.25),region('#11152d','#c378ff',.22,.42,'metal'),{scale:1.1,glow:1.05,speed:.35,decay:3.8},.8),
  theme('kintsugi','Kintsugi afterglow','Porcelain & jade · fixed gold repairs carrying warm light',region('#e4dcca','#ffcb69',.24,.04),region('#163a32','#f2b758',.2,.16),{scale:1.25,glow:.9,speed:.3,warp:.35},.72),
  theme('velvet','Magnetic velvet','Petrol blue & aubergine · brushed satin currents',region('#285a63','#86d7cf',.75,.12),region('#341e43','#e5a1c6',.72,.12),{scale:1.2,glow:.12,speed:.3,relief:.7},.88),
  theme('mercury','Mercury tides','Brushed silver & titanium · rippling reflected light',region('#b4ced6','#a0f2ff',.2,.92,'metal'),region('#263441','#72a9ff',.16,.95,'metal'),{scale:1.3,glow:.18,speed:.5,relief:1.35,decay:3.6},.84),
  theme('atlas','Gravitational atlas','Smoked crystal · fine stars · bending orbital traces',region('#243d66','#73cbff',.2,.3,'astral'),region('#16162e','#d39aff',.15,.35,'astral'),{scale:1.1,glow:1.3,speed:.3,decay:4.3},.74),
  theme('glacial','Glacial fire','Frost & sapphire · warm fractures beneath cold crystal',region('#bcd9df','#ffce79',.62,.08),region('#142c51','#84d6ff',.18,.22,'astral'),{scale:1.15,glow:.8,speed:.3,relief:1.2},.65),
  theme('calligraphy','Living calligraphy','Ivory & ink lacquer · flowing metallic brushstrokes',region('#dfd6c4','#d8a65f',.3,.06),region('#171923','#7fe7d8',.2,.15),{scale:1.2,glow:.55,speed:.4,morph:.5,width:1.3},.8),
]);
export const themeIndex=id=>MATERIAL_THEMES.findIndex(theme=>theme.id===id);
export const isReactiveField=id=>id==='patina'||id==='resonance'||themeIndex(id)>=0;
export function bodyThemeSettings(value){
  if(!value||typeof value!=='object'||Array.isArray(value))return null;
  return {enabled:value.enabled===true,coverage:Number.isFinite(value.coverage)?Math.max(0,Math.min(1,value.coverage)):.72};
}
