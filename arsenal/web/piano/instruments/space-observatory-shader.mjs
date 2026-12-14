// A bounded stack of emitting and absorbing cloud layers beneath the aperture.
// Analytic filtered stars retain integrated energy as their cores become subpixel.
export const observatoryFunctions=`
uniform float uStars,uClouds;
float dustNoise(vec3 p){
  vec3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
  vec2 q=i.xy+vec2(37.,157.)*i.z;
  float a=mix(mix(hash21(q),hash21(q+vec2(1.,0.)),f.x),mix(hash21(q+vec2(0.,1.)),hash21(q+1.),f.x),f.y);
  q+=vec2(37.,157.);
  float b=mix(mix(hash21(q),hash21(q+vec2(1.,0.)),f.x),mix(hash21(q+vec2(0.,1.)),hash21(q+1.),f.x),f.y);
  return mix(a,b,f.z);
}
float dustCloud(vec3 p){
  float value=.55*dustNoise(p);p=p*2.03+vec3(7.,11.,3.);
  value+=.27*dustNoise(p);p=p*2.01+vec3(13.,5.,17.);
  return value+.13*dustNoise(p);
}
vec3 fineStars(vec2 q,float seed,float density,float gain){
  vec2 id=floor(q),jitter=vec2(hash21(id+seed),hash21(id+seed+31.));
  float pick=hash21(id+seed+83.),hero=step(.974,pick);
  vec2 d=fract(q)-(.2+.6*jitter);
  float radius=mix(.009,.022,pow(jitter.x,3.))*(1.+hero*1.5);
  float footprint=max(length(fwidth(q)),.001);
  float variance=radius*radius+footprint*footprint*.2;
  float core=exp(-dot(d,d)/(2.*variance))*radius*radius/variance;
  float halo=exp(-length(d)*22.)*.075*(.2+hero);
  float spikeWidth=max(.004,footprint*.35);
  float spike=(exp(-abs(d.x)/spikeWidth)*exp(-abs(d.y)*18.)+
    exp(-abs(d.y)/spikeWidth)*exp(-abs(d.x)*18.))*.055*hero*.004/spikeWidth;
  vec3 tint=mix(vec3(1.,.84,.64),vec3(.61,.77,1.),smoothstep(.12,.88,jitter.y));
  tint=mix(tint,vec3(.92,.88,1.),hero*.6);
  float twinkle=.95+.05*sin(uTime*.6+pick*62.831853);
  return tint*(core*6.+halo+spike)*gain*step(1.-density,pick)*twinkle;
}
vec3 observatory(vec3 position){
  vec3 delta=position-uEye;
  vec3 ray=delta/max(length(delta),.0001);
  vec2 slope=ray.xz/max(abs(ray.y),.28);
  vec2 surface=position.xz;
  vec2 drift=vec2(sin(uTime*.03),cos(uTime*.02))*.27;
  vec3 light=vec3(0.);float through=1.;
  // Stable samples: no frame-random dithering or temporal noise.
  for(int layer=0;layer<10;layer++){
    float depth=3.+float(layer)*3.1;
    vec2 p=(surface+slope*depth*uDepth+vec2(3.,40.))*.061;
    vec3 v=vec3(p+drift,depth*.076);
    float broad=dustCloud(v*.78+vec3(2.,4.,1.));
    vec2 warp=vec2(broad,dustCloud(v*.73+vec3(17.,3.,9.)))-.43;
    float gas=dustCloud(v*1.9+vec3(warp*2.7,0.));
    float filaments=dustCloud(v*5.1+vec3(warp*4.,0.));
    float spine=p.y+.43*p.x+.48*sin(p.x*1.1+broad*2.);
    float lane=exp(-spine*spine*1.25);
    float density=pow(smoothstep(.30,.70,gas),2.)*lane;
    // Emitting knots and soft strands, rather than noise isocontours that read as
    // a swimming-pool caustic. Absorption reveals dark dust in front of them.
    float ridge=pow(smoothstep(.36,.69,filaments),2.);
    float rift=smoothstep(.49,.70,dustCloud(v*2.6+vec3(13.,7.,4.)));
    float alpha=(1.-exp(-density*.48))*uClouds;
    vec3 tint=mix(vec3(.18,.025,.44),vec3(.025,.36,.46),smoothstep(.34,.6,broad));
    tint=mix(tint,vec3(.65,.16,.24),smoothstep(.55,.69,gas)*.6);
    vec3 registerDistance=(surface.x-vec3(-19.,0.,19.))/17.;
    float response=dot(uPulse,exp(-registerDistance*registerDistance));
    vec3 source=tint*(.25+ridge*2.0)*(1.+response*.45);
    light+=through*source*alpha;
    through*=exp(-(density*.13+rift*.72*lane)*uClouds);
  }
  vec3 colour=vec3(.0011,.0017,.006)*through+light;
  vec3 farStars=fineStars((surface+slope*68.*uDepth)*.91,51.8,.43,.26);
  vec3 middleStars=fineStars((surface+slope*33.*uDepth)*.52,19.4,.52,.52);
  vec3 nearStars=fineStars((surface+slope*13.*uDepth)*.25,7.3,.47,.83);
  colour+=(farStars*through+middleStars*(.35+.65*through)+nearStars)*uStars;
  return colour;
}`;
