// Recovered source: 6a6f space-soundboard.js. Original three designs retained.
import {observatoryFunctions} from './space-observatory-shader.mjs';
export const spaceVertexShader=`varying vec3 bedPosition;
void main(){bedPosition=position;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`;
export const legacySpaceFragmentShader=`
varying vec3 bedPosition;
uniform vec3 uEye,uPulse;
uniform float uTime,uDesign,uGain,uDepth;
float hash21(vec2 p){vec3 q=fract(vec3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return fract((q.x+q.y)*q.z);}
float noise2(vec2 p){
  vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
  return mix(mix(hash21(i),hash21(i+vec2(1.,0.)),f.x),mix(hash21(i+vec2(0.,1.)),hash21(i+1.),f.x),f.y);
}
float cloud(vec2 p){
  float n=0.,a=.53;
  for(int i=0;i<4;i++){n+=a*noise2(p);p=mat2(.8,.6,-.6,.8)*p*2.03+vec2(7.1,3.7);a*=.48;}
  return n;
}
vec3 stars(vec2 q,float seed,float density){
  vec2 cell=floor(q),h=vec2(hash21(cell+seed),hash21(cell+seed+37.2));
  float choice=hash21(cell+seed+83.1),size=mix(.008,.022,h.x);
  vec2 d=fract(q)-(.18+.64*h);
  float pixel=max(length(fwidth(q)),.002),variance=size*size+pixel*pixel*.18;
  // Widen subpixel stars with conserved energy instead of blinking in/out of pixels.
  float core=exp(-dot(d,d)/(2.*variance))*size*size/variance;
  float glow=exp(-length(d)*42.)*.025;
  float twinkle=.92+.08*sin(uTime*.8+choice*62.831853);
  vec3 colour=mix(vec3(1.,.72,.43),vec3(.48,.72,1.),h.y);
  return colour*(core*5.+glow)*step(1.-density,choice)*twinkle;
}
void main(){
  vec3 ray=normalize(bedPosition-uEye);
  // These are ray intersections below the aperture. Clamp grazing views so depth
  // stays calm near the horizon; each star layer still has a different parallax.
  vec2 slope=ray.xz/max(abs(ray.y),.32);
  vec2 surface=bedPosition.xz;
  vec2 p=(surface+slope*7.*uDepth+vec2(2.,37.))*.073;
  float t=uTime;
  vec2 drift=vec2(sin(t*.03),cos(t*.02))*.32;
  vec2 warp=vec2(cloud(p+drift+7.),cloud(p-drift-13.));
  float gas=cloud(p*1.7+warp*2.1+drift);
  float wisps=cloud(p*3.8+warp*3.-drift);
  float lane=exp(-pow((p.y+.46*p.x+sin(p.x*1.3+warp.x)*.5)*.85,2.));
  float veil=smoothstep(.28,.79,gas)*lane;
  float filaments=pow(max(0.,1.-abs(wisps-.48)*3.8),5.)*veil;
  float dust=smoothstep(.36,.68,cloud(p*2.4-warp));
  vec3 ink=vec3(.0014,.0018,.007);
  vec3 violet=vec3(.16,.025,.30),cyan=vec3(.012,.19,.24);
  vec3 colour=ink+mix(violet,cyan,smoothstep(.32,.70,warp.y))*veil*(.32+filaments*1.7);
  colour*=1.-dust*.68;
  if(uDesign>1.5){
    vec2 g=p*vec2(.86,1.12);
    float r=length(g),angle=atan(g.y,g.x);
    float arms=pow(.5+.5*cos(angle*2.-r*4.8+t*.02+warp.x*.8),7.);
    float disc=exp(-r*1.5),core=exp(-r*r*18.);
    colour=ink+vec3(.12,.08,.32)*disc*.25;
    colour+=mix(vec3(.12,.10,.42),vec3(.40,.13,.22),gas)*arms*disc*(.4+wisps)*.9;
    colour+=vec3(.62,.38,.19)*core*.55;
  }else if(uDesign>.5){
    // A quieter Milky Way: more open darkness, finer stars, a thin blue dust lane.
    colour=ink*.4+vec3(.018,.035,.10)*veil*.24*(1.-dust*.8);
  }
  float bass=exp(-pow((surface.x+19.)/14.,2.));
  float middle=exp(-pow(surface.x/14.,2.));
  float treble=exp(-pow((surface.x-19.)/14.,2.));
  float response=dot(uPulse,vec3(bass,middle,treble));
  colour*=1.+response*.7;
  colour+=vec3(.018,.027,.048)*response*veil;
  colour+=stars((surface+slope*12.*uDepth)*.29,3.1,.55)*.55;
  colour+=stars((surface+slope*29.*uDepth)*.47,17.3,.40)*.35;
  colour+=stars((surface+slope*63.*uDepth)*.73,43.7,.25)*.23;
  gl_FragColor=vec4(colour*uGain,1.);
}`;
export const spaceFragmentShader=legacySpaceFragmentShader
  // Desktop GLSL reserves noise2 as a vector-valued built-in (WebGL did not).
  .replaceAll(/\bnoise2\b/g,'spaceNoise2')
  .replace('void main(){',observatoryFunctions+'\nvoid main(){\nif(uDesign>2.5){gl_FragColor=vec4(observatory(bedPosition)*uGain,1.);return;}')
  .replace('  colour+=stars(', '  colour*=uClouds;\n  colour+=stars(')
  .replaceAll('colour+=stars(', 'colour+=uStars*stars(');
