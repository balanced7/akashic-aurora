import {spaceVertexShader,spaceFragmentShader} from './space-soundboard-shader.mjs';

export const SPACE_BEDS=Object.freeze([
  {value:'wood',name:'Spruce soundboard'},
  {value:'midnight',name:'Midnight starfield · recovered'},
  {value:'nebula',name:'Violet nebula · recovered'},
  {value:'galaxy',name:'Spiral galaxy · recovered'},
  {value:'observatory',name:'Starlit observatory'},
]);
const bounded=(v,fallback,max=2)=>typeof v==='number'&&Number.isFinite(v)?Math.max(0,Math.min(max,v)):fallback;
const PERIOD=200*Math.PI;

// Both materials are registered once. Live selection changes only visibility and
// uniforms, which is also compatible with the native initial-only shader export.
export function createSpaceSoundboard(THREE,{mesh,wood,ornamental=()=>true}){
  const uniforms={uEye:{value:new THREE.Vector3()},uPulse:{value:new THREE.Vector3()},
    uTime:{value:0},uDesign:{value:0},uGain:{value:1},uDepth:{value:1},uStars:{value:1},uClouds:{value:1}};
  const material=new THREE.ShaderMaterial({name:'Cosmic soundboard',uniforms,
    vertexShader:spaceVertexShader,fragmentShader:spaceFragmentShader,side:THREE.DoubleSide,
    transparent:false,depthTest:true,depthWrite:true});
  const cosmos=new THREE.Mesh(mesh.geometry,material);cosmos.name='Cosmic soundboard';
  cosmos.position.copy(mesh.position);cosmos.quaternion.copy(mesh.quaternion);cosmos.scale.copy(mesh.scale);
  cosmos.renderOrder=mesh.renderOrder;cosmos.visible=false;mesh.parent.add(cosmos);
  const inverse=new THREE.Matrix4();
  cosmos.onBeforeRender=(_renderer,_scene,camera)=>{
    // Native hosts supply authoritative matrices without a matching quaternion.
    // getWorldPosition/worldToLocal would update matrices and can corrupt that view.
    inverse.copy(cosmos.matrixWorld).invert();
    uniforms.uEye.value.setFromMatrixPosition(camera.matrixWorld).applyMatrix4(inverse);
  };
  let mode='wood',speed=1,disposed=false;
  function configure(o={}){
    if(disposed)return;
    if('soundboard' in o){mode=SPACE_BEDS.some(b=>b.value===o.soundboard)?o.soundboard:'wood';
      cosmos.visible=mode!=='wood';mesh.visible=mode==='wood';
      uniforms.uDesign.value={nebula:0,midnight:1,galaxy:2,observatory:3}[mode]??0;}
    for(const [key,name] of [['spaceBrightness','uGain'],['spaceDepth','uDepth'],['spaceStars','uStars'],['spaceClouds','uClouds']])
      if(key in o)uniforms[name].value=bounded(o[key],1);
    if('spaceSpeed' in o)speed=bounded(o.spaceSpeed,1);
    // Read older browser recipes without rewriting their stored values.
    if('spaceGlow' in o&&!('spaceBrightness' in o))uniforms.uGain.value={quiet:.5,balanced:1,luminous:1.8}[o.spaceGlow]??1;
    if(typeof o.spaceDepth==='string')uniforms.uDepth.value={shallow:.35,deep:1,abyss:1.8}[o.spaceDepth]??1;
  }
  function update(dt,levels){
    if(disposed||mode==='wood')return;
    dt=Number.isFinite(dt)?Math.max(0,Math.min(.1,dt)):0;
    if(ornamental()!==false)uniforms.uTime.value=(uniforms.uTime.value+dt*speed)%PERIOD;
    let bass=0,middle=0,treble=0;
    for(let i=0;i<(levels?.length||0);i++){
      const value=Number.isFinite(levels[i])?Math.max(0,Math.min(2,levels[i])):0;
      if(i<levels.length/3)bass+=value;else if(i<levels.length*2/3)middle+=value;else treble+=value;
    }
    const a=1-Math.exp(-dt/.55),p=uniforms.uPulse.value;
    p.x+=(1-Math.exp(-bass*.35)-p.x)*a;p.y+=(1-Math.exp(-middle*.35)-p.y)*a;p.z+=(1-Math.exp(-treble*.35)-p.z)*a;
  }
  return {configure,update,reset(){uniforms.uPulse.value.set(0,0,0);},
    state:()=>({mode,phase:uniforms.uTime.value,gain:uniforms.uGain.value,depth:uniforms.uDepth.value}),
    dispose(){if(disposed)return;disposed=true;cosmos.removeFromParent();material.dispose();mesh.material=wood;mesh.visible=true;}};
}
