import {bodyVertex,bodyFragment} from './crystal-body-flow-shader.mjs';
export const BODY_FLOWS=Object.freeze([
  {value:'off',name:'Clear glass'}, {value:'tide',name:'Circuit tide'},
  {value:'rune',name:'Rune current'}, {value:'veins',name:'Dragon veins'},
  {value:'lattice',name:'Prismatic lattice'},
]);

// The original first three lathed legs have inward normals. Correct only the
// borrowed coating copy; transmission geometry and instrument shape stay intact.
export function exteriorFlowGeometry(geometry,vertices){
  if(geometry.index||!Number.isInteger(vertices)||vertices%3||vertices<0||vertices>geometry.attributes.position.count)
    throw new TypeError('Expected a non-indexed whole-triangle coating range');
  const result=geometry.clone();
  for(const a of Object.values(result.attributes))for(let v=0;v<vertices;v+=3)for(let c=0;c<a.itemSize;c++){
    const x=(v+1)*a.itemSize+c,y=(v+2)*a.itemSize+c,t=a.array[x];a.array[x]=a.array[y];a.array[y]=t;
  }
  const normal=result.attributes.normal.array;for(let i=0;i<vertices*3;i++)normal[i]=-normal[i];
  return result;
}

export function createCrystalBodyFlow(THREE,{surfaces,bodyLvl,strikeCol,first=21,ornamental=()=>true}){
  const buses=Array.from({length:12},()=>new THREE.Vector4());
  const shared={uNotes:{value:buses},uPrimary:{value:new THREE.Color('#e5a4ff')},uSecondary:{value:new THREE.Color('#48ffcf')},
    uPhase:{value:0},uDesign:{value:0},uGain:{value:1},uEnergy:{value:0}};
  const coatings=surfaces.map(({parent,geometry,name})=>{
    parent.updateMatrix();
    const material=new THREE.ShaderMaterial({name:'Crystal body flow',uniforms:{...shared,uBodyMatrix:{value:parent.matrix}},
      vertexShader:bodyVertex,fragmentShader:bodyFragment,transparent:true,depthWrite:false,depthTest:true,
      side:THREE.FrontSide,blending:THREE.AdditiveBlending});
    const mesh=new THREE.Mesh(geometry,material);mesh.name='Crystal body flow: '+name;mesh.renderOrder=6;mesh.visible=false;parent.add(mesh);
    return {parent,material,mesh};
  });
  let mode='off',gain=1,disposed=false;
  function configure(o={}){
    if(disposed)return;
    if('bodyFlow' in o)mode=BODY_FLOWS.some(x=>x.value===o.bodyFlow)?o.bodyFlow:'off';
    if('bodyGlow' in o)gain=typeof o.bodyGlow==='number'&&Number.isFinite(o.bodyGlow)?Math.max(0,Math.min(2,o.bodyGlow)):1;
    shared.uDesign.value=Math.max(0,BODY_FLOWS.findIndex(x=>x.value===mode)-1);shared.uGain.value=gain;
    for(const c of coatings)c.mesh.visible=mode!=='off'&&gain>0;
  }
  function update(dt){
    if(disposed||mode==='off')return;
    dt=Number.isFinite(dt)?Math.max(0,Math.min(.1,dt)):0;
    // All original oscillators complete whole cycles at 400pi, including hue.
    if(ornamental()!==false)shared.uPhase.value=(shared.uPhase.value+dt)%(400*Math.PI);
    for(const v of buses)v.set(0,0,0,0);
    for(let i=0;i<bodyLvl.length;i++){
      const level=Math.max(0,Math.min(1,bodyLvl[i]*2)),v=buses[(first+i)%12];
      if(level>v.w)v.set(strikeCol[i*3]*level,strikeCol[i*3+1]*level,strikeCol[i*3+2]*level,level);
    }
    shared.uEnergy.value=Math.min(1,buses.reduce((s,v)=>s+v.w,0)/3);
    for(const c of coatings)c.parent.updateMatrix();
  }
  return {configure,update,reset(){for(const v of buses)v.set(0,0,0,0);shared.uEnergy.value=0;},
    state:()=>({mode,phase:shared.uPhase.value,gain}),
    dispose(){if(disposed)return;disposed=true;for(const c of coatings){c.mesh.removeFromParent();c.material.dispose();}}};
}
