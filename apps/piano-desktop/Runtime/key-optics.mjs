import {fieldGlobals,fieldPattern,fieldEmission} from '../../../arsenal/web/piano/key-field-shader.mjs';
import {causticsVertexShader,causticsFragmentShader} from '../../../arsenal/web/piano/key-caustics.js';
import {createKeyMist} from '../../../arsenal/web/piano/key-lit-mist.js';

// Native GL renders these named meshes into bounded linear-light targets before
// the scene. They never enter the visible scene passes or the D3D migration lab.
export function createNativeKeyOptics(T,scene,u){
  u.kmCaustics={value:0};u.kmCausticBounds={value:new T.Vector4(-36,-10,72,20)};
  u.kmKeyLightMap={value:0};u.kmKeyLightBounds={value:new T.Vector4(-26.5,-3.3,53,6.6)};
  const caustics=new T.Mesh(new T.PlaneGeometry(1,1,256,96),new T.ShaderMaterial({uniforms:u,
    vertexShader:causticsVertexShader,fragmentShader:causticsFragmentShader,
    transparent:true,blending:T.AdditiveBlending,depthTest:false,depthWrite:false,side:T.DoubleSide}));
  caustics.name='Native key caustics atlas';caustics.visible=false;scene.add(caustics);
  const mist=createKeyMist({THREE:T,scene,uniforms:u,bounds:[-26.5,.10,-3.3,53,3.0,6.6]});
  const emitters=[];
  function add(o,uniforms,black){
    const vertex=`attribute vec4 aNativeKey;attribute float aNativeActivity;
      varying vec4 sourceKey;varying float sourceActivity;varying vec3 kmPosition,kmNormal,kmLocalView,kmViewNormal,vViewPosition;
      uniform vec4 kmKeyLightBounds;
      void main(){
        sourceKey=aNativeKey;sourceActivity=aNativeActivity;kmPosition=position;kmNormal=normal;
        vec4 world=modelMatrix*instanceMatrix*vec4(position,1.);
        vec3 view=-(viewMatrix*world).xyz;vViewPosition=view;
        kmViewNormal=normalize(normalMatrix*normal);
        kmLocalView=vec3(dot(view,modelViewMatrix[0].xyz),dot(view,modelViewMatrix[1].xyz),dot(view,modelViewMatrix[2].xyz));
        gl_Position=vec4((world.xz-kmKeyLightBounds.xy)/kmKeyLightBounds.zw*2.-1.,0.,1.);
      }`;
    const fragment=`varying vec4 sourceKey;varying float sourceActivity;
      varying vec3 kmPosition,kmNormal,vViewPosition;
      uniform float nativeOriginZ,kmEnabled,kmBlack,kmWidth,kmLength,kmScaleStyle;
      uniform vec3 kmColor,kmCustomAccent;
      #define kmActivity sourceActivity
      #define kmFieldOrigin vec3(sourceKey.y,0.,nativeOriginZ)
      #define kmScaleRole sourceKey.w
      #define kmScaleLevel step(.5,sourceKey.w)
      ${fieldGlobals.replace('uniform vec3 kmFieldOrigin,','uniform vec3 ')}
      void main(){
        if(kmNormal.y<=0.)discard;
        float kmTop=kmEnabled*smoothstep(.45,.95,kmNormal.y);vec3 totalEmissiveRadiance=vec3(0.);
        ${fieldPattern}
        ${fieldEmission}
        gl_FragColor=vec4(max(totalEmissiveRadiance,vec3(0.)),1.);
      }`;
    const material=new T.ShaderMaterial({uniforms,vertexShader:vertex,fragmentShader:fragment,
      depthTest:false,depthWrite:false,side:T.DoubleSide});
    const mesh=new T.InstancedMesh(o.geometry,material,o.count);mesh.instanceMatrix=o.instanceMatrix;
    mesh.name='Native key emission atlas '+(black?'black':'white');mesh.renderOrder=black?2:1;
    mesh.visible=false;scene.add(mesh);emitters.push(mesh);
  }
  return {add,update(amount,active,water){
    caustics.visible=water;
    for(const mesh of emitters)mesh.visible=active&&amount>.001;
    mist.update(amount,active);
  }};
}
