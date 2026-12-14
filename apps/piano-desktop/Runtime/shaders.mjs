// ShaderMaterial equations and material-injection anchors stay identical to the
// pinned Three source. Only platform conventions and final presentation differ.
import {levels,width,height} from './studio-probe-data.mjs';
const environment=`
uniform float studioStrength,nativeEnvironmentWeight;
uniform sampler2D nativeStudioMap;
uniform vec3 nativeStudioKey,nativeStudioFill,nativeStudioRim;
uniform float nativeIblDiffuse=1.,nativeIblSpecular=1.;
vec3 nativeCubeUv(vec3 r){
 vec3 a=abs(r);float f;vec2 p;
 if(a.x>=a.y&&a.x>=a.z){f=r.x>0.?0.:1.;p=vec2(r.x>0.?-r.z:r.z,r.y)/a.x;}
 else if(a.y>=a.z){f=r.y>0.?2.:3.;p=vec2(r.x,r.y>0.?-r.z:r.z)/a.y;}
 else{f=r.z>0.?4.:5.;p=vec2(r.z>0.?r.x:-r.x,r.y)/a.z;}
 return vec3(p*.5+.5,f);
}
vec3 nativeProbe(vec3 direction,int level){
 vec3 p=nativeCubeUv(direction);vec2 tile=vec2(32.,302.);
 ${levels.map(({size,row},i)=>`if(level==${i})tile=vec2(${size}.,${row}.);`).join('\n')}
 vec2 uv=(vec2(p.z*(tile.x+2.)+1.5,tile.y+1.5)+p.xy*(tile.x-1.))/vec2(${width}.,${height}.);
 vec3 groups=texture(nativeStudioMap,uv).rgb;
 return groups.r*nativeStudioKey+groups.g*nativeStudioFill+groups.b*nativeStudioRim;
}
vec3 nativeStudio(vec3 r,float rough){
 r=normalize((vec4(r,0.)*viewMatrix).xyz);
 // Broaden only subpixel specular detail; the atlas has explicit GGX levels.
 float footprint=max(length(dFdx(r)),length(dFdy(r)));
 float lod=clamp(max(rough,sqrt(footprint*.35))*6.,0.,6.);
 int lo=int(floor(lod));
 return mix(nativeProbe(r,lo),nativeProbe(r,min(lo+1,6)),fract(lod))*studioStrength*nativeEnvironmentWeight*nativeIblSpecular;
}
vec3 nativeIrradiance(vec3 n){
 n=normalize((vec4(n,0.)*viewMatrix).xyz);
 // The Studio reflections control scales specular only. Turning reflections
 // down must not extinguish the scene's illumination.
 return nativeProbe(n,7)*nativeEnvironmentWeight*nativeIblDiffuse;
}
`;
export function prepareShader(T,o,counts){
 const m=o.material;let vertex,fragment,uniforms={};
 if(m.isShaderMaterial){vertex=m.vertexShader;fragment=m.fragmentShader;uniforms=m.uniforms;}
 else {const type=m.isMeshStandardMaterial?'physical':m.isMeshPhongMaterial?'phong':m.isMeshLambertMaterial?'lambert':'basic';const source=T.ShaderLib[type];vertex=source.vertexShader;fragment=source.fragmentShader;uniforms=T.UniformsUtils.clone(source.uniforms);const shader={vertexShader:vertex,fragmentShader:fragment,uniforms};m.onBeforeCompile(shader,{capabilities:{isWebGL2:true}});({vertexShader:vertex,fragmentShader:fragment,uniforms}=shader);m._nativeUniforms=uniforms;
 // Material defaults are provided by the native uploader; only injected refs are retained.
 for(const name of Object.keys(T.ShaderLib[type].uniforms))delete m._nativeUniforms[name];
 if(m.isMeshStandardMaterial){fragment=fragment.replace('#include <common>','#include <common>\n'+environment).replace('#include <lights_fragment_maps>',`#include <lights_fragment_maps>\niblIrradiance += nativeIrradiance(geometryNormal);\nradiance += nativeStudio(reflect(-geometryViewDir,geometryNormal),material.roughness);\n#ifdef USE_CLEARCOAT\nclearcoatRadiance += nativeStudio(reflect(-geometryViewDir,geometryClearcoatNormal),material.clearcoatRoughness);\n#endif`);}
 }
 // Integrate the authored alpha profile over a pixel footprint, including the
 // outside half-pixel. Widening only the inward ramp would dim narrow strings.
 if(fragment.includes('uDensCap')&&fragment.includes('vAcross')){
   vertex=vertex.replace('vCol = aBase + nd.rgb * aParam.z;','vec3 noteLight=nd.rgb*aParam.z*nativeNoteGain; float baseY=dot(aBase,vec3(.2126,.7152,.0722)),noteY=dot(noteLight,vec3(.2126,.7152,.0722)); vCol=aBase*(1.-.8*noteY/max(baseY+noteY,.00001))+noteLight;').replace('max(uMinPx,','max(uMinPx * nativeRenderScale,')
     .replace('aParam.y * halfPx + wob','aParam.y * (halfPx + .5) + wob')
     .replace('vAcross = aParam.y;','vAcross = aParam.y * (halfPx + .5) / halfPx;');
   const start=fragment.indexOf('void main()');
   fragment=fragment.slice(0,start)+`
float ribbonAlpha(float across){
 float d=abs(across);if(d>=1.)return 0.;
 float dens=min(inversesqrt(max(1.-d*d,1e-3)),uDensCap)*uDensNorm;
 float blur=dens*pow(vCore,uConserve)*(1.-smoothstep(.86,1.,d));
 float solid=1.-smoothstep(.72,1.,d);
 return clamp(mix(solid,blur,smoothstep(0.,.55,1.-vCore)),0.,1.);
}
void main(){
 float footprint=fwidth(vAcross),a=0.;
 for(int i=0;i<5;i++)a+=ribbonAlpha(vAcross+(float(i)-2.)*.2*footprint)*.2;
 gl_FragColor=vec4(vCol,a);
}`;
 }
 // Preserve authored output-pixel clamps when the scene is supersampled.
 if(vertex.includes('gl_PointSize'))vertex=vertex
   .replace('max(0.1,-mv.z),1.0,48.0)','max(0.1,-mv.z),1.0*nativeRenderScale,48.0*nativeRenderScale)')
   .replace('/ -mv.z, 1.0, 6.5)','/ -mv.z, 1.0*nativeRenderScale, 6.5*nativeRenderScale)')
   .replace('max(size, 1.6)','max(size, 1.6*nativeRenderScale)');
 const defines={NUM_DIR_LIGHTS:counts.DirectionalLight??0,NUM_POINT_LIGHTS:counts.PointLight??0,NUM_SPOT_LIGHTS:counts.SpotLight??0,NUM_HEMI_LIGHTS:counts.HemisphereLight??0,NUM_RECT_AREA_LIGHTS:0,NUM_DIR_LIGHT_SHADOWS:0,NUM_POINT_LIGHT_SHADOWS:0,NUM_SPOT_LIGHT_SHADOWS:0,NUM_SPOT_LIGHT_MAPS:0,NUM_SPOT_LIGHT_SHADOWS_WITH_MAPS:0,NUM_CLIPPING_PLANES:0,UNION_CLIPPING_PLANES:0,DEPTH_PACKING:0,...m.defines};
 if(m.isMeshPhysicalMaterial)defines.PHYSICAL='';
 if(!m.transparent&&m.blending===T.NormalBlending)defines.OPAQUE='';if(m.premultipliedAlpha)defines.PREMULTIPLIED_ALPHA='';
 if(o.isInstancedMesh){defines.USE_INSTANCING='';if(o.instanceColor)defines.USE_INSTANCING_COLOR='';}
 if(m.vertexColors&&o.geometry.attributes.color)defines.USE_COLOR='';
 if(m.side===T.DoubleSide)defines.DOUBLE_SIDED='';if(m.side===T.BackSide)defines.FLIP_SIDED='';
 for(const key of ['transmission','clearcoat','iridescence','dispersion'])if((m[key]??0)>0)defines['USE_'+key.toUpperCase()]='';
 for(const name of ['map','alphaMap','emissiveMap','bumpMap','normalMap','roughnessMap','metalnessMap','aoMap','clearcoatMap','clearcoatRoughnessMap','clearcoatNormalMap','transmissionMap','thicknessMap'])if(m[name]){defines['USE_'+name.toUpperCase()]='';defines[name.toUpperCase()+'_UV']='uv';}
 if(m.normalMap)defines.USE_NORMALMAP_TANGENTSPACE='';if(m.alphaTest>0)defines.USE_ALPHATEST='';
 if(o.name==='Native floor'){
 vertex=vertex.replace('#include <common>','#include <common>\nvarying vec3 nativeFloorWorld;').replace('#include <begin_vertex>','#include <begin_vertex>\nnativeFloorWorld=(modelMatrix*vec4(transformed,1.)).xyz;');
 fragment=fragment.replace('#include <opaque_fragment>',`#include <opaque_fragment>
 // The distant ground converges to the same backdrop as the empty framebuffer.
 // Multiplying opaque color by zero would cut a black horizon through the halo.
 vec2 bgUv=gl_FragCoord.xy/nativeViewport;
 vec2 bgP=(bgUv-vec2(.5,.53))*vec2(nativeViewport.x/nativeViewport.y,1.);
 vec2 bgFade=1.-smoothstep(vec2(.35),vec2(.5),abs(bgUv-.5));
 vec3 backdrop=vec3(.018,.025,.040)*exp(-dot(bgP,bgP)*4.)*bgFade.x*bgFade.y;
 float floorWeight=1.-smoothstep(20.,70.,length(nativeFloorWorld.xz-vec2(0.,-24.)));
 gl_FragColor.rgb=mix(backdrop,gl_FragColor.rgb,floorWeight);
 `).replace('#include <common>','#include <common>\nvarying vec3 nativeFloorWorld; uniform vec2 nativeViewport;');
 }
 fragment=fragment.replace('totalEmissiveRadiance+=vKeyGlow;','totalEmissiveRadiance+=vKeyGlow*nativeNoteGain;').replace('totalEmissiveRadiance += vGlow;','totalEmissiveRadiance += vGlow*nativeNoteGain;');
 const defs=Object.entries(defines).map(([k,v])=>'#define '+k+' '+v).join('\n');
 const expand=s=>s.replace(/#include\s+<([\w_]+)>/g,(_,name)=>{
   if(['tonemapping_fragment','colorspace_fragment','dithering_fragment'].includes(name))return '';
   if(!(name in T.ShaderChunk))throw Error('Unknown shader chunk '+name);return expand(T.ShaderChunk[name]);
 });
 const finish=(s,stage)=>{s='uniform float nativeNoteGain=1.;\n'+expand(s).replace(/precision\s+(highp|mediump|lowp)\s+\w+\s*;/g,'').replace(/#pragma unroll_loop_(start|end)/g,'');
 s=s.replace(/UNROLLED_LOOP_INDEX/g,'i');
 const prefix=stage==='vertex'?`#define attribute in\n#define varying out\nuniform mat4 modelMatrix,modelViewMatrix,projectionMatrix,viewMatrix;uniform mat3 normalMatrix;uniform vec3 cameraPosition;uniform bool isOrthographic;in vec3 position,normal;in vec2 uv,uv1,uv2,uv3;\n#ifdef USE_COLOR\nin vec3 color;\n#endif\n#ifdef USE_INSTANCING\nin mat4 instanceMatrix;\n#endif\n#ifdef USE_INSTANCING_COLOR\nin vec3 instanceColor;\n#endif\n`:`#define varying in\nout vec4 nativeFrag;\n#define gl_FragColor nativeFrag\nuniform mat4 viewMatrix;uniform vec3 cameraPosition;uniform bool isOrthographic;\n`;
 const fragmentColor=stage==='fragment'&&o.instanceColor&&!defines.hasOwnProperty('USE_COLOR')?'\n#define USE_COLOR\n':'';
 return '#version 330 core\n'+defs+fragmentColor+'\nuniform float nativeRenderScale;\n#define highp\n#define mediump\n#define lowp\n#define texture2D texture\n#define textureCube texture\n#define texture2DLodEXT textureLod\n#define textureCubeLodEXT textureLod\n'+prefix+s;};
 return {vertexShader:finish(vertex,'vertex'),fragmentShader:finish(fragment,'fragment')};
}
