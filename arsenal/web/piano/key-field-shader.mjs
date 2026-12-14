import {materialThemeGLSL} from './material-theme-shader.mjs';
import {KEY_WAVE_COUNT} from './key-field-response.mjs';
import {opticsGlobals} from './key-optics-shader.mjs';

export const fieldGlobals=`
${materialThemeGLSL}
${opticsGlobals}
uniform float kmThemeWeights[8];
varying vec3 kmViewNormal;
uniform vec3 kmFieldOrigin, kmFieldWeights, kmFieldWeights2, kmFieldWeights3;
uniform vec4 kmFieldWaves[${KEY_WAVE_COUNT}];
uniform float kmFieldResponse, kmFieldDecay, kmFieldRelief;
uniform float kmFieldValid, kmFieldPhase, kmFieldStrength, kmFieldScale;
uniform float kmFieldRotation, kmFieldWarp, kmFieldMorph, kmFieldWidth, kmFieldGlow, kmFieldHue, kmFieldSaturation, kmFieldPaletteMix, kmReflections;
uniform vec3 kmFieldColorA, kmFieldColorB;
vec2 kmFieldHash(vec2 p){
  vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));
  q+=dot(q,q.yzx+33.33);return fract((q.xx+q.yz)*q.zy);
}
vec4 kmFieldCell(vec2 p){
  vec2 base=floor(p),f=fract(p),identity=vec2(0.);float first=8.,second=8.;
  for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
    vec2 n=vec2(float(x),float(y)),h=kmFieldHash(base+n);
    vec2 delta=n+.25+.5*h-f;float d=dot(delta,delta);
    if(d<first){second=first;first=d;identity=h;}else second=min(second,d);
  }
  return vec4(sqrt(first),sqrt(second),identity);
}
float kmFieldLine(float distance,float width,float footprint){
  float aa=max(footprint,.001);
  return (1.-smoothstep(width,width+aa,distance))*min(1.,width/aa);
}
float kmFieldNoise(vec2 p){
  vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
  return mix(mix(kmFieldHash(i).x,kmFieldHash(i+vec2(1.,0.)).x,f.x),
             mix(kmFieldHash(i+vec2(0.,1.)).x,kmFieldHash(i+vec2(1.)).x,f.x),f.y);
}
`;

export const fieldPattern=`
float kmThemeTotal=0.;for(int i=0;i<8;i++)kmThemeTotal+=kmThemeWeights[i];
float kmOpticsTotal=dot(kmOpticsWeights,vec3(1.)),kmPhysicalTotal=kmThemeTotal+kmOpticsTotal;
float kmOriginalReactive=min(1.,kmFieldWeights3.x+kmFieldWeights3.y);
float kmReactive=min(1.,kmOriginalReactive+kmPhysicalTotal);
float kmThemeRough=0.,kmThemeMetal=0.;vec3 kmThemeLight=vec3(0.);
float kmFieldMix=kmFieldValid*kmFieldStrength*min(1.,dot(kmFieldWeights+kmFieldWeights2+kmFieldWeights3,vec3(1.))+kmPhysicalTotal);
float kmFieldMask=0.,kmFieldLight=0.,kmFieldRough=0.;vec3 kmFieldTint=vec3(0.);
float kmFieldPolish=0.,kmFieldHeight=0.,kmWave=0.,kmWaveEnergy=0.,kmWaveCrest=0.;
if(kmEnabled>.5&&kmFieldMix>.00001){
  // Shared keyboard coordinates: never divide by key width, use MIDI, or use a per-key seed.
  vec2 p=(kmPosition.xz+kmFieldOrigin.xz)/kmFieldScale;
  float angle=kmFieldRotation*.01745329252;
  p=mat2(cos(angle),-sin(angle),sin(angle),cos(angle))*p;
  float t=kmFieldPhase;
  // Morph changes shape/amplitude, never time frequency: the phase wrap stays continuous.
  p+=(1.-min(1.,kmPhysicalTotal+kmFieldWeights3.x))*kmFieldMorph*vec2(sin(p.y*.43+t*.13),sin(p.x*.31-t*.17))*1.7;
  if(kmReactive>.00001&&kmFieldResponse>.00001){
    // Ripples originate at physical key centres, independent of pattern scale/rotation.
    vec2 rest=kmPosition.xz+kmFieldOrigin.xz;
    for(int i=0;i<${KEY_WAVE_COUNT};i++){
      vec4 strike=kmFieldWaves[i];
      if(strike.w<=0.)continue;
      float distance=length(rest-strike.xy),age=strike.z;
      float front=distance-age*(6.+strike.w*3.);
      float envelope=exp(-pow(front/(1.+age*.4+strike.w*.4),2.))*exp(-age/max(.3,kmFieldDecay))*strike.w;
      float carrier=front*2.3;
      kmWave+=sin(carrier)*envelope;
      kmWaveEnergy+=envelope;
      kmWaveCrest+=kmFieldLine(abs(sin(carrier)),.07*kmFieldWidth,fwidth(carrier))*envelope;
    }
    kmWave=clamp(kmWave*kmFieldResponse,-1.5,1.5);
    kmWaveEnergy=1.-exp(-kmWaveEnergy*kmFieldResponse);
    kmWaveCrest=1.-exp(-kmWaveCrest*kmFieldResponse);
  }
  if(kmFieldWeights.x>.00001){
    float wave=p.y-.65-kmFieldWarp*(2.15*sin(p.x*.28+t*.35)+.5*sin(p.x*.61-t*.20));
    float ribbon=exp(-wave*wave*.9);
    float fold=p.y+.9*sin(p.x*.21-t*.13)+.5;
    float silk=exp(-fold*fold*2.);
    float footprint=fwidth(wave),threads=0.;
    for(int i=0;i<3;i++)threads+=kmFieldLine(abs(wave-(float(i)-1.)*.28),.026*kmFieldWidth,footprint);
    float mask=clamp(ribbon*.65+silk*.35,0.,1.);
    vec3 tint=mix(vec3(.035,.66,.52),vec3(.38,.08,.8),.5+.5*sin(p.x*.18+wave*.7+t*.10));
    kmFieldMask+=mask*kmFieldWeights.x;kmFieldTint+=tint*mask*kmFieldWeights.x;
    kmFieldLight+=(mask*.33+threads*.46)*kmFieldWeights.x;
    kmFieldRough-=mask*.12*kmFieldWeights.x;
  }
  if(kmFieldWeights.y>.00001){
    vec2 warp=p*.29+kmFieldWarp*vec2(.22*sin(p.y*.6+t*.12),.25*sin(p.x*.24-t*.17));
    float footprint=max(length(dFdx(warp)),length(dFdy(warp)));
    vec4 cells=kmFieldCell(warp);
    float seam=kmFieldLine(cells.y-cells.x,.018*kmFieldWidth,footprint);
    float halo=exp(-18.*(cells.y-cells.x));
    float pulse=.7+.3*sin(p.x*.40-t*.70+p.y*.8);
    float mask=clamp(seam*.8+halo*.25,0.,1.);
    vec3 tint=mix(vec3(.72,.035,.005),vec3(1.,.47,.045),seam);
    kmFieldMask+=mask*kmFieldWeights.y;kmFieldTint+=tint*mask*kmFieldWeights.y;
    kmFieldLight+=(seam*.8+halo*.16)*pulse*kmFieldWeights.y;
    kmFieldRough-=seam*.08*kmFieldWeights.y;
  }
  if(kmFieldWeights.z>.00001){
    vec2 warp=p*.34+kmFieldWarp*vec2(.4*sin(p.y*.37+t*.08),.38*sin(p.x*.19-t*.11));
    float footprint=max(length(dFdx(warp)),length(dFdy(warp)));
    vec4 cells=kmFieldCell(warp);
    float edge=kmFieldLine(cells.y-cells.x,.012*kmFieldWidth,footprint);
    float sheen=.5+.5*sin(p.x*.25+p.y*.38+t*.20+cells.z*3.);
    vec3 tint=.24+.22*cos(vec3(0.,2.1,4.2)+cells.z*5.+sin(t*.10)*1.4);
    float mask=.3+sheen*.35;
    kmFieldMask+=mask*kmFieldWeights.z;kmFieldTint+=tint*mask*kmFieldWeights.z;
    kmFieldLight+=(edge*.3+sheen*.14)*kmFieldWeights.z;
    kmFieldRough+=(cells.w-.5)*.22*kmFieldWeights.z;
  }
  if(kmFieldWeights2.x>.00001){
    vec2 q=p*.56+kmFieldWarp*.65*vec2(sin(p.y*.53+t*.16),cos(p.x*.32-t*.12));
    float liquid=sin(q.x+t*.21)+sin(q.y-t*.18)+.65*sin(q.x+q.y+t*.09);
    float line=kmFieldLine(abs(liquid),.065*kmFieldWidth,fwidth(liquid));
    float pool=smoothstep(-.4,.9,liquid),mask=.2+.48*pool+.25*line;
    vec3 tint=mix(vec3(.025,.7,.44),vec3(.5,.05,.72),pool);
    kmFieldMask+=mask*kmFieldWeights2.x;kmFieldTint+=tint*mask*kmFieldWeights2.x;
    kmFieldLight+=(line*1.8+pool*.12)*kmFieldWeights2.x;kmFieldRough-=pool*.18*kmFieldWeights2.x;
  }
  if(kmFieldWeights2.y>.00001){
    float bend=kmFieldWarp*(1.4*sin(p.x*.43+t*.24)+.35*sin(p.x*.91-t*.15));
    float d1=p.y-bend,d2=p.y+bend+sin(p.x*.2-t*.11)*.5;
    float wire=kmFieldLine(abs(d1),.075*kmFieldWidth,fwidth(d1))+kmFieldLine(abs(d2),.055*kmFieldWidth,fwidth(d2));
    float haze=exp(-d1*d1*1.8)+exp(-d2*d2*2.4),mask=clamp(haze*.3+wire*.4,0.,1.);
    vec3 tint=mix(vec3(.045,.42,.9),vec3(.8,.04,.46),.5+.5*sin(p.x*.25+t*.14));
    kmFieldMask+=mask*kmFieldWeights2.y;kmFieldTint+=tint*mask*kmFieldWeights2.y;
    kmFieldLight+=(wire*2.1+haze*.15)*kmFieldWeights2.y;kmFieldRough-=mask*.1*kmFieldWeights2.y;
  }
  if(kmFieldWeights2.z>.00001){
    vec2 q=p*.36;
    float height=sin(q.x+t*.11)+cos(q.y-t*.08)+kmFieldWarp*.7*sin(q.x*.73+q.y*1.21+t*.17);
    float lines=sin(height*(3.+kmFieldMorph*3.));
    float line=kmFieldLine(abs(lines),.06*kmFieldWidth,fwidth(lines));
    float mask=.16+line*.65,zone=.5+.5*sin(height*1.4+t*.10);
    vec3 tint=mix(vec3(.035,.72,.75),vec3(.9,.3,.06),zone);
    kmFieldMask+=mask*kmFieldWeights2.z;kmFieldTint+=tint*mask*kmFieldWeights2.z;
    kmFieldLight+=(line*1.25+.03)*kmFieldWeights2.z;kmFieldRough+=height*.025*kmFieldWeights2.z;
  }
  if(kmFieldWeights3.x>.00001){
    // An anchored relief map: nested circles join into saddles across physical keys.
    // Only light travels. No time/noise threshold can turn the finish into moving stains.
    vec2 q=p*.32;
    q+=kmFieldWarp*.24*vec2(sin(q.y*1.7+q.x*.31),sin(q.x*.81-q.y*.42));
    q.y*=mix(1.,1.7,kmFieldMorph);
    float terrain=.16*sin(q.x*.64+q.y*.9)+.09*cos(q.x*.37-q.y*1.2);
    for(int hill=0;hill<7;hill++){
      float h=float(hill)-3.;
      vec2 centre=vec2(h*3.8,.48*sin(h*2.1));
      vec2 d=q-centre;
      terrain+=(1.45+.22*cos(h*1.7))*exp(-dot(d,d)*(.52+.07*sin(h)));
    }
    float levels=terrain*(5.+kmFieldMorph*2.);
    // Derivatives of unwrapped levels prevent seams and subpixel sparkle.
    float fine=kmFieldLine(abs(fract(levels+.5)-.5),.022*kmFieldWidth,fwidth(levels));
    float major=kmFieldLine(abs(fract(levels/4.+.5)-.5),.012*kmFieldWidth,fwidth(levels/4.));
    float contour=max(fine*.62,major);
    float hueBand=.5+.5*sin(terrain*2.4+q.x*.18);
    vec3 spectrum=mix(vec3(.025,.72,.64),vec3(.12,.22,.85),smoothstep(0.,.6,hueBand));
    spectrum=mix(spectrum,vec3(.88,.12,.52),smoothstep(.48,1.,hueBand));
    spectrum=mix(spectrum,vec3(1.,.5,.24),pow(.5+.5*sin(terrain*3.1+q.y*.6),8.)*.32);
    vec3 tint=spectrum*(.5+contour*.36)+vec3(.035,.05,.07);
    // The continuous sweep creates moving highlights along fixed map contours.
    float travel=pow(.5+.5*sin(q.x*.9+q.y*1.6-t*.30),5.);
    float edgeDistance=abs(abs(kmPosition.x)-kmWidth*.5);
    float edge=kmFieldLine(edgeDistance,.012,fwidth(edgeDistance));
    kmFieldMask+=kmFieldWeights3.x;kmFieldTint+=tint*kmFieldWeights3.x;
    kmFieldLight+=(contour*(.3+travel*.8+kmWaveEnergy*.9)+kmWaveCrest*.18+edge*.10)*kmFieldWeights3.x;
    kmFieldPolish+=(.38+contour*.28)*kmFieldWeights3.x;
    kmFieldHeight+=(terrain*.0006-contour*.003)*kmFieldWeights3.x;
  }
  if(kmFieldWeights3.y>.00001){
    vec2 q=p*.38;
    float terrain=sin(q.x+t*.08)+cos(q.y-t*.06)+kmFieldWarp*.6*sin(q.x*.65+q.y*1.3+t*.11);
    terrain+=kmWave*.75;
    float bands=sin(terrain*(4.+kmFieldMorph*3.));
    float cut=kmFieldLine(abs(bands),.035*kmFieldWidth,fwidth(bands));
    float mask=.16+cut*.68+kmWaveCrest*.12;
    vec3 tint=mix(vec3(.025,.25,.32),vec3(.85,.49,.16),clamp(cut*.7+kmWaveEnergy*.6,0.,1.));
    kmFieldMask+=mask*kmFieldWeights3.y;kmFieldTint+=tint*mask*kmFieldWeights3.y;
    kmFieldLight+=(cut*(.28+kmWaveEnergy*1.5)+kmWaveCrest*.9)*kmFieldWeights3.y;
    kmFieldPolish+=(.3+cut*.5)*kmFieldWeights3.y;
    kmFieldHeight+=(-cut*.01+kmWave*.013)*kmFieldWeights3.y;
  }
  if(kmFieldWeights3.z>.00001){
    // Two analytic bends, shared across the keyboard. Ink absorbs; edge light emits.
    // Derivatives come from the unwrapped wave so the periodic seams stay clean.
    float bend=kmFieldWarp*(1.25*sin(p.x*.53+t*.30)+.40*sin(p.x*.91-t*.20));
    float wave=(p.y-bend)*mix(.78,1.10,kmFieldMorph),band=fract(wave+.5)-.5;
    // Map the shared .25–4 control into .5–2: both luminous edges stay inside each cell.
    float footprint=fwidth(wave),width=sqrt(kmFieldWidth);
    float ink=kmFieldLine(abs(band),.13*width,footprint);
    float red=kmFieldLine(abs(band+.16*width),.031*width,footprint);
    float blue=kmFieldLine(abs(band-.16*width),.026*width,footprint);
    float travel=pow(.5+.5*sin(p.x*.70+p.y*.40-t*1.20),5.);
    float hush=1.-.94*smoothstep(kmLength*.5-mix(1.9,1.35,kmBlack),kmLength*.5-.1,kmPosition.z);
    float weight=kmFieldWeights3.z*hush;
    kmFieldMask+=ink*weight;
    kmFieldTint+=mix(vec3(.003,.006,.012),vec3(.018,.025,.040),kmBlack)*ink*weight;
    kmThemeLight+=(vec3(4.,.012,.035)*red+vec3(.012,.15,5.2)*blue)*(.65+travel*.65)*weight;
    kmFieldRough-=ink*.06*weight;
    kmFieldHeight-=ink*.003*weight;
  }
  if(kmThemeTotal>.00001){
    float facing=abs(dot(normalize(kmViewNormal),normalize(vViewPosition)));
    for(int i=0;i<8;i++){
      float weight=kmThemeWeights[i];if(weight<.00001)continue;
      ThemeSurface material=themeSurface(float(i),p,t,kmFieldMorph,kmFieldWarp,kmFieldWidth,vec3(kmWave,kmWaveEnergy,kmWaveCrest),facing,kmColor,kmCustomAccent,kmBlack,0.);
      kmFieldMask+=weight;kmFieldTint+=material.color*weight;
      kmThemeLight+=material.light*weight;kmFieldHeight+=material.height*weight;
      kmThemeRough+=material.rough*weight;kmThemeMetal+=material.metal*weight;
    }
  }
  if(kmOpticsTotal>.00001){
    vec3 view=normalize(kmLocalView);
    vec2 restView=clamp(view.xz/max(abs(view.y),.35),vec2(-2.),vec2(2.));
    vec2 tangent=restView/kmFieldScale;
    tangent=mat2(cos(angle),-sin(angle),sin(angle),cos(angle))*tangent;
    for(int i=0;i<3;i++){
      float weight=kmOpticsWeights[i];if(weight<.00001)continue;
      ThemeSurface optical=opticalSurface(float(i),p,tangent,kmPosition.xz+kmFieldOrigin.xz,restView,t,kmFieldMorph,kmFieldWarp,kmFieldWidth,kmFieldDepth,vec3(kmWave,kmWaveEnergy,kmWaveCrest),kmBlack);
      kmFieldMask+=weight;kmFieldTint+=optical.color*weight;kmThemeLight+=optical.light*weight;
      kmFieldHeight+=optical.height*weight;kmThemeRough+=optical.rough*weight;kmThemeMetal+=optical.metal*weight;
    }
  }
  kmFieldTint/=max(kmFieldMask,.00001);
  vec3 palette=mix(kmFieldColorA,kmFieldColorB,.5+.5*sin(p.x*.23+p.y*.37+t*.10));
  kmFieldTint=mix(kmFieldTint,palette,kmFieldPaletteMix);
  vec3 axis=vec3(.57735026919);float hue=kmFieldHue*.01745329252;
  kmFieldTint=kmFieldTint*cos(hue)+cross(axis,kmFieldTint)*sin(hue)+axis*dot(axis,kmFieldTint)*(1.-cos(hue));
  kmThemeLight=mix(kmThemeLight,palette*length(kmThemeLight),kmFieldPaletteMix);
  kmThemeLight=kmThemeLight*cos(hue)+cross(axis,kmThemeLight)*sin(hue)+axis*dot(axis,kmThemeLight)*(1.-cos(hue));
  kmThemeLight=max(vec3(0.),mix(vec3(dot(kmThemeLight,vec3(.2126,.7152,.0722))),kmThemeLight,kmFieldSaturation));
  kmFieldTint=clamp(mix(vec3(dot(kmFieldTint,vec3(.2126,.7152,.0722))),kmFieldTint,kmFieldSaturation),0.,1.);
}
`;
export const fieldSurface=`
if(kmFieldMix>.00001){
  float coverage=kmTop*kmFieldStrength*kmFieldValid*(1.-kmActivity*(1.-.3*kmReactive));
  // Light keys receive coloured enamel; dark keys receive narrow luminous detail, keeping their silhouette.
  float finishValue=mix(mix(.62,.12,kmBlack),mix(.9,.36,kmBlack),kmReactive);
  finishValue=mix(finishValue,1.,min(1.,kmPhysicalTotal));
  diffuseColor.rgb=mix(diffuseColor.rgb,kmFieldTint*finishValue,kmFieldMask*coverage*mix(.78,.96,kmFieldWeights3.z));
  kmHeight+=kmFieldHeight*kmFieldRelief*coverage;
}
`;
export const fieldRoughness=`
if(kmEnabled>.5&&kmFieldMix>.00001)roughnessFactor=clamp(roughnessFactor+kmFieldRough*kmTop*kmFieldStrength*kmFieldValid*(1.-kmActivity),.04,1.);
if(kmOriginalReactive>.00001)roughnessFactor=mix(roughnessFactor,mix(.78,.19,clamp(kmFieldPolish/max(kmOriginalReactive,.00001),0.,1.)),kmOriginalReactive*kmTop*kmFieldStrength*kmFieldValid*(1.-kmActivity*.7));
`;
export const fieldThemeRoughness=`
if(kmPhysicalTotal>.00001)roughnessFactor=mix(roughnessFactor,kmThemeRough/max(kmPhysicalTotal,.00001),kmPhysicalTotal*kmTop*kmFieldStrength*kmFieldValid*(1.-kmActivity*.5));
`;
export const fieldMetalness=`
if(kmEnabled>.5&&kmOriginalReactive>.00001)metalnessFactor=mix(metalnessFactor,mix(.18,.92,clamp(kmFieldPolish/max(kmOriginalReactive,.00001),0.,1.)),kmOriginalReactive*kmTop*kmFieldStrength*kmFieldValid*(1.-kmActivity*.7));
`;
export const fieldThemeMetalness=`
if(kmPhysicalTotal>.00001)metalnessFactor=mix(metalnessFactor,kmThemeMetal/max(kmPhysicalTotal,.00001),kmPhysicalTotal*kmTop*kmFieldStrength*kmFieldValid*(1.-kmActivity*.5));
`;
export const fieldEmission=`
totalEmissiveRadiance+=kmThemeLight*kmTop*kmFieldStrength*kmFieldValid*kmFieldGlow*(1.-kmActivity*.65);

float scaleCurrent=mix(1.,1.+kmScaleLevel*mix(.45,.85,step(1.5,kmScaleRole)),kmScaleStyle);
totalEmissiveRadiance+=kmFieldTint*kmFieldLight*kmTop*kmFieldStrength*kmFieldValid*kmFieldGlow*mix(.6,.75,kmBlack)*(1.-kmActivity*(1.-.3*kmReactive))*scaleCurrent;
`;
