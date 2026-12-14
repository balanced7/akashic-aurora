import {waterMath} from './key-water-shader.mjs';
export const opticsGlobals=`
${waterMath}
uniform vec3 kmOpticsWeights;
uniform float kmFieldDepth;
uniform sampler2D kmCaustics;
uniform vec4 kmCausticBounds;
varying vec3 kmLocalView;
vec3 opalSpectrum(float x){return .04+.96*pow(.5+.5*cos(x+vec3(0.,2.094,4.189)),vec3(1.7));}
float opticalLine(float d,float width,float footprint){float aa=max(footprint,.001);return (1.-smoothstep(width,width+aa,abs(d)))*min(1.,width/aa);}
float copperTerrain(vec2 q,float t,float morph,float warp){
  // Large, non-rigid bends join neighbouring keys; independently breathing
  // harmonics reshape the islands instead of translating a repeated texture.
  q+=warp*.68*vec2(sin(q.y*.83+t*.23),sin(q.x*.61-t*.17));
  float breathing=.65+.35*sin(t*.13+q.x*.09);
  return sin(q.x*.73+t*.17)+(.55+.3*breathing)*cos(q.y*1.27-t*.21)
    +(.25+morph*.65)*sin(q.x*1.33+q.y*.77+t*.31)*breathing;
}
ThemeSurface opticalSurface(float id,vec2 p,vec2 view,vec2 rest,vec2 restView,float t,float morph,float warp,float width,float depth,vec3 wave,float dark){
  ThemeSurface s;s.color=vec3(0.);s.light=vec3(0.);s.rough=.23;s.metal=.5;s.height=0.;
  if(id<.5){
    vec2 q=p*.40;
    // An approximate height intersection moves engraved layers with the actual view.
    for(int i=0;i<3;i++){float h=copperTerrain(q,t,morph,warp);q=p*.40-view*h*.045*depth;}
    float h=copperTerrain(q,t,morph,warp),levels=h*(3.2+morph*2.8);
    float line=opticalLine(fract(levels+.5)-.5,.022*width,fwidth(levels));
    float rim=opticalLine(fract(levels+.5)-.5-.045,.012*width,fwidth(levels));
    float tide=.5+.5*sin(q.x*.9-q.y*.6-t*.21+wave.x*.7);
    vec3 rgb=opalSpectrum(h*1.6+q.x*.17-t*.13);
    float oxidation=smoothstep(.25,.85,.5+.5*sin(h*1.3+q.y*.7));
    vec3 copper=mix(vec3(.48,.16,.065),vec3(.085,.30,.29),oxidation*.72);
    s.color=copper*mix(1.,.22,dark)*(.7+.3*tide)+rgb*line*.13;
    s.light=rgb*(line*(.65+1.5*pow(tide,4.)+wave.y*.9)+rim*.28+wave.z*.45);
    s.rough=mix(.35,.15,line);s.metal=.82;s.height=h*.055-line*.008;
  }else if(id<1.5){
    vec3 water=opticalWater(p,t,morph,warp);
    vec2 refractedRest=rest-restView*depth*.28;
    vec2 uv=(refractedRest-kmCausticBounds.xy)/kmCausticBounds.zw;
    float focused=texture2D(kmCaustics,clamp(uv,.001,.999)).r*16.;
    float caustic=clamp(focused-.72,0.,8.);
    float depthShade=.5+.5*sin(p.x*.24+p.y*.43+water.x);
    vec3 pool=mix(vec3(.012,.12,.27),vec3(.025,.42,.40),depthShade);
    s.color=pool*mix(1.,.23,dark)*(.72+min(focused,2.)*.2);
    s.light=mix(vec3(.11,.83,.72),vec3(.48,.73,1.),depthShade)*caustic*.5+vec3(.05,.27,.4)*wave.z*.24;
    s.rough=.13+.06*depthShade;s.metal=mix(.25,.5,dark);s.height=water.x*.18+wave.x*.025;
  }else{
    // Four translucent mineral strata. Opposite camera directions reveal opposite edges.
    float transmission=1.;vec3 jewel=vec3(0.);float height=0.;
    for(int i=0;i<4;i++){
      float z=(float(i)+1.)*.29;
      vec2 q=p*.46-view*z*depth;
      q+=warp*.55*vec2(sin(q.y*.7+t*.17+z*2.),cos(q.x*.6-t*.23-z));
      float mineral=sin(q.x*1.4+z*3.)+cos(q.y*1.8-z*2.)
        +(.4+morph*.5*(.5+.5*sin(t*.11+z)))*sin(q.x*.8-q.y*1.2+t*.29);
      float contour=opticalLine(fract(mineral*(1.2+morph)+.5)-.5,.027*width,fwidth(mineral*(1.2+morph)));
      float opening=smoothstep(-.5,.9,mineral),fire=pow(.5+.5*sin(mineral*3.+z*4.+t*.13),4.);
      vec3 spectrum=opalSpectrum(mineral*1.4+z*3.5+t*.07+wave.x*.3);
      jewel+=spectrum*(contour*.6+fire*.2+opening*.08)*transmission;
      transmission*=.65+.22*opening;height+=mineral*.006;
    }
    s.color=(vec3(.025,.045,.09)+jewel*.2)*mix(1.,.25,dark);
    s.light=jewel*(.75+wave.y*.65)+vec3(.2,.5,.8)*wave.z*.15;
    s.rough=.14;s.metal=.23;s.height=height;
  }
  return s;
}
`;
