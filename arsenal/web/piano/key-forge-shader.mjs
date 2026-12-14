// Local-coordinate enamel and forged metal. No maps, extra passes, or time-dependent grain.
// Derivatives use continuous coordinates before cell/hash operations, and every branch is uniform.
export const forgeGlobals=`
uniform float kmForge, kmLength;
vec2 kmForgeHash(vec2 p){
  vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
  q+=dot(q,q.yzx+33.33);return fract((q.xx+q.yz)*q.zy);
}
vec2 kmForgeCells(vec2 p){
  vec2 cell=floor(p),f=fract(p);float first=8.,second=8.;
  for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
    vec2 n=vec2(float(x),float(y));
    vec2 delta=n+.25+.5*kmForgeHash(cell+n)-f;
    float d=dot(delta,delta);second=min(second,max(first,d));first=min(first,d);
  }
  return sqrt(vec2(first,second));
}
float kmForgeLine(float d,float width,float footprint){
  float aa=max(footprint,.001);
  // Conserve subpixel coverage: widening alone turns distant seals into glowing patches.
  return (1.-smoothstep(width,width+aa,d))*min(1.,width/aa);
}
`;

export const forgePattern=`
if(kmForge>.00001){
  vec2 local=kmPosition.xz;
  float identity=kmMidi*.71+kmPitchClass*.19+kmOctave*.13;
  vec2 cells=local*mix(9.,16.,kmBlack)+vec2(identity,identity*1.618);
  float cellFoot=max(length(dFdx(cells)),length(dFdy(cells)));
  float detail=1.-smoothstep(.18,.72,cellFoot);
  vec2 cellDistance=kmForgeCells(cells);
  kmForgeCrack=(1.-smoothstep(.012,.028+cellFoot*.55,cellDistance.y-cellDistance.x))*detail;
  kmForgePit=(1.-smoothstep(.08,.25,cellDistance.x))*detail;
  float brushPhase=local.x*220.+sin(local.y*1.9+identity)*.7+identity;
  kmForgeBrush=sin(brushPhase)*exp(-.65*pow(fwidth(brushPhase),2.));
  float weather=.5+.5*sin(local.x*31.+identity)*sin(local.y*13.+identity);
  float edge=max(smoothstep(.40,.49,abs(local.x)/kmWidth),smoothstep(.44,.5,abs(local.y)/kmLength));
  kmForgeEdge=edge*smoothstep(.28,.82,weather)*kmSurface.z;

  // A recessed solar seal near the player's end, with a note-specific angle and octave ticks.
  vec2 seal=(local-vec2(0.,kmLength*.5-mix(1.15,.72,kmBlack)))/kmWidth;
  float footprint=max(length(dFdx(seal)),length(dFdy(seal)));
  float a=kmPitchClass*.261799;vec2 rotated=mat2(cos(a),-sin(a),sin(a),cos(a))*seal;
  float ring=kmForgeLine(abs(length(seal)-.245),.008,footprint);
  float core=kmForgeLine(abs(length(seal)-.065),.006,footprint);
  float rays=kmForgeLine(min(abs(rotated.x),abs(rotated.y)),.006,footprint)*smoothstep(.27,.30,length(seal))*(1.-smoothstep(.36,.39,length(seal)));
  float stem=kmForgeLine(abs(seal.x),.006,footprint)*smoothstep(.28,.33,abs(seal.y))*(1.-smoothstep(.64,.72,abs(seal.y)));
  float ticks=0.;
  for(int i=0;i<8;i++){
    float y=-.48-float(i)*.065;
    ticks=max(ticks,kmForgeLine(kmSegment(seal,vec2(-.055,y),vec2(.055,y)),.005,footprint)*step(float(i),kmOctave-1.));
  }
  float solar=clamp(max(max(ring,core),max(rays,stem))+ticks*.65,0.,1.);
  kmMask=mix(kmMask,solar*kmTop,kmForge);
}
`;

export const forgeSurface=`
if(kmForge>.00001){
  float coverage=kmForge*kmTop*(1.-kmActivity);
  float crack=kmForgeCrack*(.22+.78*kmSurface.z)*(1.-kmBlack);
  float cavity=crack*.30+kmForgePit*.12*kmBlack;
  diffuseColor.rgb*=1.-cavity*coverage;
  // Warm substrate is confined to worn edges; the authored base/accent remain in control.
  vec3 bronze=mix(vec3(.22,.105,.028),kmAccent*.28,.25);
  diffuseColor.rgb=mix(diffuseColor.rgb,bronze,kmForgeEdge*coverage*.7);
  kmHeight+=kmForge*(-crack*.004-kmForgePit*.0018*kmBlack+kmForgeBrush*.00065*kmBlack-kmForgeEdge*.002)*(1.-kmActivity);
}
`;

export const forgeRoughness=`
if(kmForge>.00001){
  float detail=kmForgeCrack*.12*(1.-kmBlack)+kmForgePit*.12*kmBlack+kmForgeBrush*.035*kmBlack-kmForgeEdge*.18;
  roughnessFactor=clamp(roughnessFactor+detail*kmForge*kmTop*(1.-kmActivity),.04,1.);
}
`;
export const forgeMetalness=`
metalnessFactor=mix(metalnessFactor,max(metalnessFactor,.68),kmForgeEdge*kmForge*kmTop*(1.-kmActivity));
`;
// r186 creates PhysicalMaterial and geometryRoughness in lights_physical_fragment.
// Keep its specular antialiasing floor and geometry contribution on the added coat too.
export const forgeCoat=`
#ifdef USE_CLEARCOAT
if(kmForge>.00001&&kmEnabled>.5){
  float coverage=kmForge*kmTop*(1.-.75*kmActivity);
  material.clearcoat=mix(material.clearcoat,mix(.82,.10,kmBlack)*(1.-kmForgeEdge*.5),coverage);
  float coatRoughness=min(1.,max(roughnessFactor*.6+.03,.0525)+geometryRoughness);
  material.clearcoatRoughness=mix(material.clearcoatRoughness,coatRoughness,coverage);
}
#endif
`;
