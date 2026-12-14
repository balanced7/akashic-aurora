// Authored browser material shader, extracted without its DOM/UI controller.
// Source: E:/AI-Setup/arsenal/web/piano/key-materials.js, 2026-12-11.
import {forgeGlobals,forgePattern,forgeSurface,forgeRoughness,forgeMetalness,forgeCoat} from '../../../arsenal/web/piano/key-forge-shader.mjs';
import {fieldGlobals,fieldPattern,fieldSurface,fieldRoughness,fieldMetalness,fieldThemeRoughness,fieldThemeMetalness,fieldEmission} from '../../../arsenal/web/piano/key-field-shader.mjs';
const installed=new WeakMap();
const globals=`
varying vec3 kmPosition;
varying vec3 kmNormal;
uniform float kmEnabled, kmTime, kmActivity, kmEnergy, kmSeed, kmWidth, kmBlack;
uniform vec3 kmWeights;
uniform float kmMidi, kmPitchClass, kmOctave, kmColorMix;
uniform vec3 kmSurface, kmSurfaceMask, kmColor;
uniform vec3 kmCustomAccent;
uniform float kmAccentMix, kmEmission, kmEmissionMix;
uniform float kmScaleRole,kmScaleLevel,kmScaleStyle;
float kmStroke(float d,float width){float aa=max(fwidth(d),.0015);return 1.-smoothstep(width,width+aa,d);}
float kmSegment(vec2 p,vec2 a,vec2 b){vec2 q=p-a,e=b-a;return length(q-e*clamp(dot(q,e)/dot(e,e),0.,1.));}
`;
const surface=`
float kmTop=kmEnabled*smoothstep(.45,.95,kmNormal.y);
float kmMask=0.; float kmGrain=0.; float kmHeight=0.;
float kmWearMask=0.;
float kmForgeCrack=0.,kmForgePit=0.,kmForgeBrush=0.,kmForgeEdge=0.;
vec3 kmAccent=vec3(.12,.47,.53);
${fieldPattern}
if(kmEnabled>.5){
  vec2 p=(kmPosition.xz-vec2(0.,mix(1.1,0.,kmBlack)))/kmWidth;
  float seed=kmSeed;
  float ring=kmStroke(abs(length(p)-.31),.009);
  float spine=kmStroke(kmSegment(p,vec2(0.,-.36),vec2(0.,.36)),.008);
  float chevron=min(kmSegment(p,vec2(-.22,-.08),vec2(0.,.13)),kmSegment(p,vec2(.22,-.08),vec2(0.,.13)));
  float bars=kmStroke(chevron,.009);
  float orbit=kmStroke(abs(length(p*vec2(1.,1.35))-.23),.007);
  float crossLine=min(kmSegment(p,vec2(-.23,-.23),vec2(.23,.23)),kmSegment(p,vec2(-.23,.23),vec2(.23,-.23)));
  float dots=kmStroke(length(p-vec2(.17*sin(seed*2.4),.16*cos(seed*1.7))),.025);
  float edges=kmStroke(abs(abs(p.x)-.41),.006)*smoothstep(.45,.8,abs(p.y));
  vec3 patterns=vec3(max(spine,bars),max(orbit,kmStroke(crossLine,.007)),max(ring,bars*.7));
  kmMask=clamp(dot(patterns,kmWeights)+dots*.6+edges*.35,0.,1.)*kmTop;
  ${forgePattern}
  kmMask*=1.-kmFieldMix;
  float phase=kmPosition.x*105.+sin(kmPosition.z*2.+seed)*.25;
  kmGrain=sin(phase)*exp(-.65*pow(fwidth(phase),2.));
  kmAccent=mat3(vec3(.08,.42,.49),vec3(.42,.28,.65),vec3(.53,.38,.18))*kmWeights;
  kmAccent=mix(kmAccent,kmAccent.brg,.12*sin(seed));
  kmAccent=mix(kmAccent,kmCustomAccent,kmAccentMix);
  vec3 finishWhite=mat3(vec3(.68,.80,.80),vec3(.79,.75,.87),vec3(.54,.61,.65))*kmWeights;
  vec3 finishBlack=mat3(vec3(.018,.052,.065),vec3(.04,.026,.07),vec3(.045,.055,.065))*kmWeights;
  vec3 base=mix(finishWhite,finishBlack,kmBlack);
  float quiet=1.-kmActivity;
  base=mix(base,kmColor,kmColorMix);
  diffuseColor.rgb=mix(diffuseColor.rgb,kmColor,kmColorMix*quiet);
  diffuseColor.rgb=mix(diffuseColor.rgb,base,kmTop*.65*quiet);
  diffuseColor.rgb=mix(diffuseColor.rgb,kmAccent*.5,kmMask*.43*quiet);
  kmHeight=(-kmMask*.006+kmGrain*.0012*kmWeights.z*(1.-kmForge))*(.35+.65*quiet);
  // Wear is local to each physical key; it favors exposed edges and longitudinal contact scratches.
  if(kmSurface.z>.001){
    float identity=kmMidi*.011+kmPitchClass*.13+kmOctave*.031;
    float edgeWear=smoothstep(.28,.49,abs(kmPosition.x)/kmWidth);
    float weather=.5+.5*sin(kmPosition.x*37.+identity)*sin(kmPosition.z*29.+identity);
    float scratchPhase=kmPosition.x*147.+sin(kmPosition.z*3.+identity);
    float scratches=pow(.5+.5*sin(scratchPhase),12.)*exp(-.65*pow(fwidth(scratchPhase),2.));
    kmWearMask=kmSurface.z*clamp(edgeWear*weather+scratches*.3,0.,1.)*(1.-kmForge);
    vec3 substrate=mix(vec3(.25,.19,.11),vec3(.25,.14,.065),kmBlack);
    diffuseColor.rgb=mix(diffuseColor.rgb,substrate,kmWearMask*.6*quiet);
    kmHeight-=kmWearMask*.003;
  }
  ${forgeSurface}
  ${fieldSurface}
}
`;

// Install once per material, preserving existing callbacks and cache keys. No material properties are overwritten.
export function patchKeyMaterial(material,uniforms) {
  if(installed.has(material))return installed.get(material);
  const previous=material.onBeforeCompile,previousKey=material.customProgramCacheKey;
  const cache=previousKey.call(material);
  material.onBeforeCompile=function(shader,renderer){
    previous.call(this,shader,renderer);Object.assign(shader.uniforms,uniforms);
    shader.vertexShader='varying vec3 kmPosition; varying vec3 kmNormal; varying vec3 kmViewNormal; varying vec3 kmLocalView;\n'+shader.vertexShader;
    shader.vertexShader=shader.vertexShader.replace('#include <begin_vertex>','#include <begin_vertex>\nkmPosition=position;kmNormal=normal;kmViewNormal=normalize(normalMatrix*normal);vec4 keyLocal=vec4(position,1.);\n#ifdef USE_INSTANCING\nkeyLocal=instanceMatrix*keyLocal;\n#endif\nvec3 keyView=-(modelViewMatrix*keyLocal).xyz;kmLocalView=vec3(dot(keyView,modelViewMatrix[0].xyz),dot(keyView,modelViewMatrix[1].xyz),dot(keyView,modelViewMatrix[2].xyz));');
    shader.fragmentShader=globals+forgeGlobals+fieldGlobals+shader.fragmentShader;
    shader.fragmentShader=shader.fragmentShader.replace('#include <color_fragment>','#include <color_fragment>\n'+surface);
    shader.fragmentShader=shader.fragmentShader.replace('#include <roughnessmap_fragment>',`#include <roughnessmap_fragment>
      roughnessFactor=mix(roughnessFactor,clamp(dot(kmWeights,vec3(.27,.21,.33))+kmGrain*.045*kmWeights.z,.14,.58),kmTop*(1.-.75*kmActivity));
      roughnessFactor=mix(roughnessFactor,kmSurface.x,kmEnabled*kmSurfaceMask.x*(1.-.75*kmActivity));
      if(kmWearMask>0.)roughnessFactor=clamp(roughnessFactor+kmWearMask*.15, .04, 1.);
      ${forgeRoughness}
      ${fieldRoughness}
      ${fieldThemeRoughness}`);
    shader.fragmentShader=shader.fragmentShader.replace('#include <metalnessmap_fragment>',`#include <metalnessmap_fragment>
      metalnessFactor=mix(metalnessFactor,dot(kmWeights,vec3(.06,.32,.78)),kmTop*(1.-kmActivity));
      metalnessFactor=mix(metalnessFactor,kmSurface.y,kmEnabled*kmSurfaceMask.y*(1.-kmActivity));
      ${forgeMetalness}
      ${fieldMetalness}
      ${fieldThemeMetalness}`);
    shader.fragmentShader=shader.fragmentShader.replace('#include <lights_physical_fragment>','#include <lights_physical_fragment>\n'+forgeCoat);
    shader.fragmentShader=shader.fragmentShader.replace('#include <lights_fragment_end>',`#include <lights_fragment_end>
      reflectedLight.indirectDiffuse*=kmReflections;reflectedLight.indirectSpecular*=kmReflections;
      #ifdef USE_CLEARCOAT
        clearcoatSpecularIndirect*=kmReflections;
      #endif
      #ifdef USE_SHEEN
        sheenSpecularIndirect*=kmReflections;
      #endif`);
    shader.fragmentShader=shader.fragmentShader.replace('#include <normal_fragment_maps>',`#include <normal_fragment_maps>
      if(kmEnabled>.5){
        vec3 q0=dFdx(-vViewPosition),q1=dFdy(-vViewPosition);
        vec3 r1=cross(q1,normal),r2=cross(normal,q0);float determinant=dot(q0,r1);
        vec3 gradient=sign(determinant)*(dFdx(kmHeight)*r1+dFdy(kmHeight)*r2);
        normal=normalize(max(abs(determinant),.000001)*normal-gradient*kmTop);
      }`);
    shader.fragmentShader=shader.fragmentShader.replace('#include <emissivemap_fragment>',`#include <emissivemap_fragment>
      float ripple=.5+.5*sin(kmPosition.z*2.5-kmTime*1.8+kmSeed);
      float engravingLight=mix(.035+.11*kmEnergy*ripple,kmEmission*(.85+.15*ripple),kmEmissionMix);
      totalEmissiveRadiance+=kmAccent*kmMask*engravingLight*(1.-kmActivity);
      ${fieldEmission}`);
  };
  material.customProgramCacheKey=()=>cache+'|piano-key-finish-v9';material.needsUpdate=true;
  const handle={uniforms,dispose(){material.onBeforeCompile=previous;material.customProgramCacheKey=previousKey;material.needsUpdate=true;installed.delete(material);}};
  installed.set(material,handle);return handle;
}

