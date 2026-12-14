// Shared by the full piano, individual keys and the existing catalogue renderer.
// All families return physical surface properties; light is only one part of the material.
export const materialThemeGLSL=`
struct ThemeSurface { vec3 color; vec3 light; float rough; float metal; float height; };
vec2 tmHash(vec2 p){vec3 q=fract(vec3(p.xyx)*vec3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return fract((q.xx+q.yz)*q.zy);}
float tmNoise(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(tmHash(i).x,tmHash(i+vec2(1.,0.)).x,f.x),mix(tmHash(i+vec2(0.,1.)).x,tmHash(i+1.).x,f.x),f.y);}
float tmLine(float d,float w){float aa=max(fwidth(d),.0008);return (1.-smoothstep(w,w+aa,abs(d)))*min(1.,w/aa);}
vec3 tmSpectrum(float x){return .5+.5*cos(x+vec3(0.,2.1,4.2));}
vec3 tmCells(vec2 p){vec2 b=floor(p),f=fract(p);float a=8.,c=8.,id=0.;for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){vec2 n=vec2(float(x),float(y)),h=tmHash(b+n);float d=length(n+.2+.6*h-f);if(d<a){c=a;a=d;id=h.x;}else c=min(c,d);}return vec3(a,c,id);}
float tmSegment(vec2 p,vec2 a,vec2 b){vec2 e=b-a;return length(p-a-e*clamp(dot(p-a,e)/max(dot(e,e),.0001),0.,1.));}
ThemeSurface themeSurface(float id,vec2 p,float t,float morph,float warp,float width,vec3 wave,float facing,vec3 base,vec3 accent,float dark,float body){
  ThemeSurface s; s.color=base;s.light=vec3(0.);s.rough=.35;s.metal=.12;s.height=0.;
  float energy=clamp(wave.y,0.,1.),crest=clamp(wave.z,0.,1.);
  float edge=pow(1.-clamp(facing,0.,1.),2.);
  if(id<.5){
    // Opalescent islands shift with view angle, beneath a quiet pearly surface.
    vec2 q=p*.78+warp*.4*vec2(sin(p.y*.32+t*.09),cos(p.x*.27-t*.11));
    float mineral=tmNoise(q)+.28*tmNoise(q*3.3+5.);
    float fire=smoothstep(.5,.86,mineral+wave.x*.16);
    vec3 iridescence=mix(vec3(.03,.72,.48),vec3(.48,.09,.9),.5+.5*sin(mineral*11.+facing*7.+sin(t*.13)*.6+energy*1.5));
    iridescence=mix(iridescence,vec3(.45,.78,1.),.35*pow(.5+.5*sin(mineral*23.),6.));
    float flakes=pow(tmNoise(q*9.),5.)*.2;
    s.color=mix(base,iridescence*mix(.8,.19,dark),fire*mix(.45,.82,dark));
    s.light=iridescence*(fire*(.055+.12*edge)+flakes*.12+crest*.25);
    s.rough=mix(.23,.09,fire);s.metal=mix(.1,.38,fire);s.height=fire*.004+wave.x*.004;
  }else if(id<1.5){
    // Staggered scales share a flowing spine; the creature is a surface-light apparition.
    vec2 q=p*vec2(1.35,1.65);q.x+=sin(p.y*.45+t*.13)*warp*.4;
    float row=floor(q.y);q.x+=mod(row,2.)*.5;
    vec2 f=fract(q)-.5;float scale=length(f*vec2(1.,.8));
    float seam=tmLine(scale-.42,.018*width)*(1.-smoothstep(.2,.5,f.y));
    float tide=.5+.5*sin(p.x*.32+p.y*.6-t*.21+wave.x);
    float bead=tmLine(length(f-vec2(0.,-.28)),.026)*pow(tide,7.);
    vec2 dr=p-vec2(sin(t*.07)*14.,0.);float spine=dr.y-1.1*sin(dr.x*.55-t*.21);
    float tail=(1.-smoothstep(3.,10.,abs(dr.x)))*exp(-spine*spine*5.);
    float fins=exp(-pow(abs(spine)-(.6+.35*cos(dr.x*1.7)),2.)*70.)*(1.-smoothstep(2.,7.,abs(dr.x)));
    vec2 head=dr-vec2(-3.,1.1*sin(-1.65-t*.21));
    float skull=exp(-pow(length(head*vec2(.85,1.6))-.6,2.)*90.);
    float snout=tmLine(tmSegment(head,vec2(-.35,-.15),vec2(-1.3,-.35)),.055);
    float horn=tmLine(tmSegment(head,vec2(.15,.3),vec2(.7,1.35)),.045);
    float eye=exp(-dot(head-vec2(-.25,.18),head-vec2(-.25,.18))*110.);
    float reveal=pow(.5+.5*cos(t*.70),6.)*smoothstep(.08,.45,energy)*mix(.2,1.,body);
    s.color=base*(.7+.4*tide)+vec3(.03,.06,.07)*(1.-smoothstep(.1,.4,scale));
    s.light=mix(accent,vec3(.35,.13,.9),tide*.6)*(seam*(.09+.35*pow(tide,4.)+energy*.5)+bead*.5)+(tail+fins*.45+skull+snout+horn+eye*3.)*accent*reveal;
    s.rough=.23+scale*.36;s.metal=.35;s.height=pow(max(0.,.5-scale),2.)*.08+wave.x*.005;
  }else if(id<2.5){
    // The repaired fractures never move: only warmth travels through them.
    vec3 cells=tmCells(p*.49);float crack=cells.y-cells.x;
    float gold=tmLine(crack,.025*width),halo=exp(-crack*24.);
    float travel=.5+.5*sin(p.x*.6+p.y*.8-t*.31);
    vec3 metal=vec3(.78,.43,.1);
    s.color=mix(base*(.93+.07*cells.z),metal,gold);
    s.light=vec3(1.,.53,.12)*(gold*(.08+pow(travel,5.)*.4+energy*.9)+halo*crest*.2);
    s.rough=mix(.29,.16,gold);s.metal=mix(.04,.92,gold);s.height=gold*.011;
  }else if(id<3.5){
    // Directional-looking satin: broad highlights and antialiased brushed fibers.
    float angle=p.x*.22+p.y*.39+warp*sin(p.x*.17-t*.09)+wave.x*.7;
    float nap=pow(.5+.5*sin(angle+t*.11),3.);
    float grainPhase=p.x*74.+sin(p.y*.6)*8.;
    float fibers=sin(grainPhase)*exp(-.5*pow(fwidth(grainPhase),2.));
    float sheen=pow(1.-facing,.6)*(.35+.65*nap);
    s.color=base*(.5+nap*1.1)+accent*(sheen*.25+nap*.10+energy*.06);
    s.light=accent*(nap*.16+crest*.18);s.rough=.52+nap*.25;s.metal=.08;
    s.height=sin(angle)*.035+fibers*.0008;
  }else if(id<4.5){
    // Ripple normals bend real environment reflections; the mesh stays rigid.
    float tide=sin(p.x*.65+t*.17)+.55*sin(p.y*.9-t*.13)+warp*.4*sin(p.x*.4+p.y*.5+t*.09);
    float ripple=tide+wave.x*1.7;
    float crestLine=tmLine(sin(ripple*2.),.035*width);
    s.color=base*(.9+.1*sin(tide));s.light=accent*(crestLine*.035+crest*.15);
    s.rough=clamp(.16+.06*sin(tide)-energy*.07,.06,.35);s.metal=mix(.65,.85,dark);s.height=ripple*.065;
  }else if(id<5.5){
    vec2 q=p+wave.x*vec2(sin(p.y),cos(p.x))*.5;
    float cloud=tmNoise(q*.21+vec2(sin(t*.07),cos(t*.09)))*tmNoise(q*.51+3.);
    s.color=base*.6+vec3(.06,.035,.13)*cloud;
    for(int layer=0;layer<3;layer++){
      float l=float(layer)+1.;vec2 v=q*(1.7+l*.9)+vec2(sin(t*.03+l),cos(t*.05+l))*.17;
      vec2 cell=floor(v),h=tmHash(cell+l*17.),f=fract(v)-(.2+h*.6);
      float star=tmLine(length(f),.012/l)*step(.68,h.x);
      s.light+=mix(vec3(.4,.7,1.),vec3(1.,.72,.45),h.y)*star*(.5+l*.13);
    }
    vec2 orbit=q*.45;float radius=length(orbit),a=atan(orbit.y,orbit.x);
    float rings=tmLine(sin(radius*2.2-wave.x*.5),.018*width)*(.35+.65*pow(.5+.5*cos(a*3.+t*.11),6.));
    s.light+=accent*(rings*(.12+energy*.5)+cloud*.045+crest*.18);
    s.rough=.14;s.metal=.28;s.height=wave.x*.008;
  }else if(id<6.5){
    vec3 cell=tmCells(p*.55);float gap=cell.y-cell.x;
    float fracture=tmLine(gap,.017*width),ice=tmNoise(p*2.1);
    float frost=clamp(.62+ice*.25-energy*.75,0.,1.);
    s.color=mix(base*.65,base*(.9+ice*.4),frost)+vec3(.015,.04,.055)*cell.z;
    float shimmer=.55+.45*sin(p.x*.4-p.y*.65+t*.17+cell.z*4.);
    s.light=vec3(1.,.5,.11)*fracture*(.12+.35*shimmer+energy*.9)+accent*crest*.16;
    s.rough=mix(.11,.8,frost);s.metal=.08;s.height=(ice*.009-fracture*.009)*(1.-energy*.4);
  }else{
    // Three continuous brush paths, with widening bellies, thin tips and flowing ink.
    float ink=0.,trace=0.;
    for(int i=0;i<3;i++){
      float lane=float(i)-1.;float curve=lane*1.7+sin(p.x*.35+t*.11+lane*2.)*(.7+morph)+warp*.35*sin(p.x*.79-t*.09);
      float distance=p.y-curve-wave.x*.35;
      float belly=.035+(.5+.5*sin(p.x*.42+lane*2.+t*.07))*.19*width;
      float brush=tmLine(distance,belly);
      float fiber=.6+.4*sin(distance*150.+p.x*4.);
      fiber=mix(fiber,1.,clamp(fwidth(distance*150.),0.,1.));
      ink=max(ink,brush*fiber);trace+=tmLine(distance-belly,.014*width);
    }
    vec2 strokeP=vec2(mod(p.x+4.,8.)-4.,p.y);
    float junction=tmLine(tmSegment(strokeP,vec2(-1.7,-1.8),vec2(1.2,1.8)),.07*width);
    ink=max(ink,junction*energy);trace+=junction*crest;
    vec3 pigment=mix(vec3(.035,.04,.055),vec3(.64,.4,.13),dark);
    s.color=mix(base,pigment,ink*.92);s.light=accent*(trace*(.035+energy*.55)+crest*.12);
    s.rough=mix(.24,.4,ink);s.metal=mix(.08,.75,ink*dark);s.height=ink*.009;
  }
  s.color=max(s.color,vec3(0.));return s;
}
`;
