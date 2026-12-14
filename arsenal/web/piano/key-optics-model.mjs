// Key-only families: these never consume an index in the paired body-theme array.
export const KEY_OPTICS=Object.freeze([
  {id:'copper-prism',name:'Copper prism',description:'Sculpted copper · morphing RGB landscape · luminous mist'},
  {id:'tidal-caustics',name:'Tidal caustics',description:'Deep turquoise glass · refracted light pools · silver wave crests'},
  {id:'opal-vault',name:'Opal vault',description:'Layered jewel glass · parallax mineral chambers · violet fire'},
].map(Object.freeze));
export const isKeyOptics=id=>KEY_OPTICS.some(f=>f.id===id);
const region=(color,accent,metalness)=>({finish:'metal',color,accent,metalness,roughness:.24,wear:0,emission:.08});
export const KEY_OPTICS_LOOKS=Object.freeze([
  { ...KEY_OPTICS[0],study:'copper',regions:{white:region('#ad603d','#4fffd7',.78),black:region('#291526','#fb78dd',.82)},
    field:{style:'copper-prism',strength:1,scale:1.25,warp:.85,morph:.65,width:1.1,speed:.85,glow:1.1,depth:1.1,mist:.38,relief:1,response:1.2,decay:3,palette:'native'},lighting:{studio:.36,reflections:.68}},
  { ...KEY_OPTICS[1],study:'glacial',regions:{white:region('#147d91','#5bfff3',.24),black:region('#092d49','#4f8fff',.32)},
    field:{style:'tidal-caustics',strength:1,scale:1.2,warp:.8,morph:.5,width:1,speed:.75,glow:1.1,depth:1.2,mist:.19,relief:1.25,response:1.3,decay:3.4,palette:'native'},lighting:{studio:.38,reflections:.55}},
  { ...KEY_OPTICS[2],study:'moonstone',regions:{white:region('#324b70','#9bffdb',.18),black:region('#17172d','#c67aff',.3)},
    field:{style:'opal-vault',strength:1,scale:1.15,warp:.65,morph:.55,width:.9,speed:.65,glow:.85,depth:1.35,mist:.24,relief:.8,response:1,decay:3.8,palette:'native'},lighting:{studio:.34,reflections:.8}},
]);
