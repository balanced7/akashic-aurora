// Original first four body designs from 6a6f/body-surface-shader.mjs.
// Fixed legacy shader; pitch-class data uses uniforms, so no texture slots change.
export const bodyVertex=`
  uniform mat4 uBodyMatrix;
  varying vec3 vBody,vBodyNormal,vBodyView;
  void main(){
    vBody=(uBodyMatrix*vec4(position,1.)).xyz;
    vBodyNormal=normalize(mat3(uBodyMatrix)*normal);
    vec3 view=-(modelViewMatrix*vec4(position,1.)).xyz;
    vBodyView=mat3(uBodyMatrix)*vec3(dot(view,modelViewMatrix[0].xyz),dot(view,modelViewMatrix[1].xyz),dot(view,modelViewMatrix[2].xyz));
    gl_Position=projectionMatrix*modelViewMatrix*vec4(position+normal*.035,1.);
  }`;
export const bodyFragment=`
  varying vec3 vBody,vBodyNormal,vBodyView;
  uniform vec4 uNotes[12];
  uniform vec3 uPrimary,uSecondary;
  uniform float uPhase,uDesign,uGain,uEnergy;
  uniform vec4 uResponse[12];
  uniform float uDepth,uReaction;
  float line(float d,float width){return 1.-smoothstep(width,width+max(fwidth(d),.035),abs(d));}
  float segment(vec2 p,vec2 a,vec2 b){vec2 e=b-a;return length(p-a-e*clamp(dot(p-a,e)/dot(e,e),0.,1.));}
  float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
  
  vec2 pattern(vec2 q){
    vec2 result=vec2(0.);
    if(uDesign<.5){
      // Paired routes with long 45-degree turns and different terminal positions.
      vec2 cell=floor(q/9.),p=mod(q,9.)-4.5;
      float id=hash(cell),turn=clamp(p.y+1.8,0.,2.3)-1.15;
      float d=abs(p.x-turn),wire=line(d,.085)+.4*line(d-.47,.045);
      float pad=line(length(p-vec2(1.15,2.8))-.48,.075);
      float bridge=line(p.y+3.1,.06)*step(abs(p.x),2.8)*step(.57,id);
      result=vec2(clamp(wire+pad+bridge,0.,1.),line(d,.5)*.12);
    }else if(uDesign<1.5){
      // An engraved alphabet: six deterministic glyph constructions, not one repeated tile.
      vec2 cell=floor(q/7.5),p=mod(q,7.5)-3.75;
      float id=floor(hash(cell)*6.);
      p.x*=mod(id,2.)<.5?1.:-1.;
      float d=segment(p,vec2(-.8,-2.1),vec2(-.8,2.1));
      d=min(d,segment(p,vec2(-.8,1.9),vec2(1.45,.5)));
      d=min(d,segment(p,vec2(1.45,.5),vec2(-.8,-.5)));
      if(id>1.5)d=min(d,segment(p,vec2(-.8,-.5),vec2(1.45,-1.8)));
      if(id>3.5)d=min(d,segment(p,vec2(1.45,-1.8),vec2(1.45,1.8)));
      if(id<1.5)d=min(d,segment(p,vec2(-1.8,-.8),vec2(.2,.8)));
      float border=line(max(abs(p.x)*.85,abs(p.y)*.68)-2.12,.035)*.22;
      result=vec2(line(d,.085)+border,line(d,.48)*.12);
    }else if(uDesign<2.5){
      // Long, continuously changing veins. No per-key or per-panel texture reset.
      vec2 p=q*.13;
      float field=p.x+1.3*sin(p.y*.62+uPhase*.22)+.57*sin(p.x*.81-p.y*.46-uPhase*.17);
      float d=abs(sin(field*2.2));
      float fork=abs(sin(field*4.4+p.y*.34+sin(p.x)));
      result=vec2(line(d,.055)+.32*line(fork,.028),line(d,.3)*.2);
    }else{
    // Interlocking diamonds and broken concentric facets, with a slow interference beat.
    vec2 p=vec2(q.x+q.y,q.x-q.y)*.7071;
    vec2 cell=floor(p/8.),f=mod(p,8.)-4.;
    float d=min(abs(f.x),abs(f.y));
    float ring=abs(f.x)+abs(f.y);
    float facets=line(ring-2.45,.07)+.35*line(ring-3.05,.045);
    float cut=step(.2,fract(atan(f.y,f.x)*1.273+hash(cell)));
    result=vec2(.45*line(d,.065)+facets*cut,line(d,.45)*.1);
    }
    return result;
  }
  void main(){
    vec3 p=vBody,n=pow(abs(normalize(vBodyNormal)),vec3(8.));n/=max(dot(n,vec3(1.)),.001);
    
    vec2 ink=pattern(p.zy)*n.x+pattern(p.xz)*n.y+pattern(p.xy)*n.z;
    if(ink.x+ink.y<.001)discard;
    float sweep=p.x*.072-p.z*.052+p.y*.085-uPhase*.7;
    float wave=pow(.5+.5*cos(sweep+sin(p.z*.06+uPhase*.13)*.65),5.);
    float afterglow=pow(.5+.5*cos(sweep-.65),2.);
    float bus=clamp(floor((p.x+31.82)*12./63.64),0.,11.);
    vec4 note=uNotes[int(bus)];
    float hue=.5+.5*sin(sweep*.45+p.y*.025);
    vec3 colour=mix(uPrimary,uSecondary,hue);
    vec3 noteColour=note.rgb/max(note.a,.001);
    colour=mix(colour,noteColour,.18*note.a);
    float energy=.3+uEnergy*.55+note.a*.8;
    float luminance=(.09+wave*1.65+afterglow*.12)*energy;
    // Retain dark space and saturated cores; broad light is subordinate to the engraving.
    vec3 light=colour*(ink.x*luminance+ink.y*wave*.55)*uGain;
    gl_FragColor=vec4(light,1.);
    
    #include <tonemapping_fragment>
    #include <colorspace_fragment>
  }`;
