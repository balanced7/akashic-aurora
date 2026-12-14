import {waterMath} from './key-water-shader.mjs';
import {KEY_WAVE_COUNT} from './key-field-response.mjs';

// Restricted planar light transport: refracted ray footprints, additive folds,
// and their area ratio. No image textures, history buffers or secondary RAF.
export function createKeyCaustics({THREE,renderer,uniforms:u,bounds=[-36,-10,72,20]}){
  let target,geometry,material,scene,camera,signature='',passes=0,disposed=false;
  u.kmCaustics??={value:null};u.kmCausticBounds??={value:new THREE.Vector4(...bounds)};
  const supported=!!(renderer&&THREE.WebGLRenderTarget);
  const noChange=()=>({allocated:!!target,passes,size:target?[1024,256]:[0,0]});
  function init(){
    target=new THREE.WebGLRenderTarget(1024,256,{depthBuffer:false,stencilBuffer:false,
      minFilter:THREE.LinearFilter,magFilter:THREE.LinearFilter,generateMipmaps:false});
    target.texture.name='keyboard-caustic-flux';target.texture.colorSpace=THREE.NoColorSpace;
    u.kmCaustics.value=target.texture;
    geometry=new THREE.PlaneGeometry(1,1,256,96);
    material=new THREE.ShaderMaterial({uniforms:u,depthTest:false,depthWrite:false,transparent:true,
      blending:THREE.AdditiveBlending,side:THREE.DoubleSide,forceSinglePass:true,toneMapped:false,
      vertexShader:causticsVertexShader,fragmentShader:causticsFragmentShader});
    scene=new THREE.Scene();const mesh=new THREE.Mesh(geometry,material);mesh.frustumCulled=false;scene.add(mesh);camera=new THREE.Camera();
  }
  return {
    update(active){
      if(disposed||!supported||!active)return;
      const key=[u.kmFieldPhase.value,u.kmFieldScale.value,u.kmFieldRotation.value,u.kmFieldMorph.value,u.kmFieldWarp.value,
        u.kmFieldDepth.value,u.kmFieldResponse.value,u.kmFieldDecay.value,...u.kmFieldWaves.value].join(',');
      if(key===signature)return;if(!target)init();
      const saved={target:renderer.getRenderTarget(),face:renderer.getActiveCubeFace(),level:renderer.getActiveMipmapLevel(),
        viewport:renderer.getViewport(new THREE.Vector4()),scissor:renderer.getScissor(new THREE.Vector4()),scissorTest:renderer.getScissorTest(),
        color:renderer.getClearColor(new THREE.Color()).clone(),alpha:renderer.getClearAlpha(),auto:renderer.autoClear};
      try{
        renderer.setRenderTarget(target);renderer.setViewport(0,0,1024,256);renderer.setScissorTest(false);
        renderer.setClearColor(0,0);renderer.autoClear=false;renderer.clear(true,false,false);
        renderer.render(scene,camera);signature=key;passes++;
      }finally{
        renderer.setRenderTarget(saved.target,saved.face,saved.level);renderer.setViewport(saved.viewport);renderer.setScissor(saved.scissor);
        renderer.setScissorTest(saved.scissorTest);renderer.setClearColor(saved.color,saved.alpha);renderer.autoClear=saved.auto;
      }
    },
    stats:noChange,
    dispose(){if(disposed)return;disposed=true;target?.dispose();geometry?.dispose();material?.dispose();u.kmCaustics.value=null;},
  };
}

export const causticsVertexShader=`
        uniform vec4 kmCausticBounds,kmFieldWaves[${KEY_WAVE_COUNT}];
        uniform float kmFieldPhase,kmFieldScale,kmFieldRotation,kmFieldMorph,kmFieldWarp,kmFieldDepth,kmFieldResponse,kmFieldDecay;
        varying vec2 sourcePoint,landingPoint;
        ${waterMath}
        void main(){
          vec2 rest=(position.xy+.5)*kmCausticBounds.zw+kmCausticBounds.xy;
          float a=kmFieldRotation*.01745329252;mat2 rot=mat2(cos(a),-sin(a),sin(a),cos(a));
          vec3 water=opticalWater(rot*rest/kmFieldScale,kmFieldPhase,kmFieldMorph,kmFieldWarp);
          vec2 slope=vec2(dot(rot[0],water.yz),dot(rot[1],water.yz))/kmFieldScale;
          for(int i=0;i<${KEY_WAVE_COUNT};i++){
            vec4 hit=kmFieldWaves[i];if(hit.w<=0.)continue;
            vec2 d=rest-hit.xy;float distance=max(length(d),.001),age=hit.z;
            float front=distance-age*(6.+hit.w*3.),spread=1.+age*.4+hit.w*.4;
            float envelope=exp(-pow(front/spread,2.))*exp(-age/max(.3,kmFieldDecay))*hit.w*kmFieldResponse*.11;
            water.x+=sin(front*2.3)*envelope;
            slope+=d/distance*envelope*(2.3*cos(front*2.3)-2.*front/(spread*spread)*sin(front*2.3));
          }
          vec3 ray=refract(normalize(vec3(.12,-1.,.08)),normalize(vec3(-slope.x,1.,-slope.y)),1./1.333);
          float travel=(.8+kmFieldDepth*6.+water.x)/max(.12,-ray.y);
          sourcePoint=rest;landingPoint=rest+ray.xz*max(.1,travel);
          vec2 clip=(landingPoint-kmCausticBounds.xy)/kmCausticBounds.zw*2.-1.;
          gl_Position=vec4(clip,0.,1.);
        }`;
export const causticsFragmentShader=`
        varying vec2 sourcePoint,landingPoint;
        float area(vec2 a,vec2 b){return abs(a.x*b.y-a.y*b.x);}
        void main(){
          float original=area(dFdx(sourcePoint),dFdy(sourcePoint));
          float focused=area(dFdx(landingPoint),dFdy(landingPoint));
          // Regularize singular folds; encode flux in a bounded linear RGBA8 map.
          float flux=clamp(original/max(focused,original*.125),0.,8.);
          gl_FragColor=vec4(vec3(flux/16.),1.);
        }`;
