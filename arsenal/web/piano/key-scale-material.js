// Shared by the piano and the live preset thumbnails.
export function createScaleMaterial(THREE){
  return new THREE.ShaderMaterial({transparent:true,depthWrite:false,depthTest:true,side:THREE.FrontSide,
    uniforms:{clock:{value:0},style:{value:0},uncertain:{value:0},playedMarker:{value:0}},
    vertexShader:`attribute vec4 keyLight;attribute vec2 faceSize;attribute float lightSeed;attribute vec3 keyAccent;varying vec3 vAccent;
      varying vec2 vUv;varying vec2 vSize;varying vec4 vLight;varying float vSeed,vRegister;
      void main(){vUv=uv;vSize=faceSize;vLight=keyLight;vSeed=lightSeed;vAccent=keyAccent;
        vRegister=(modelMatrix*instanceMatrix*vec4(0.,0.,0.,1.)).x;
        gl_Position=projectionMatrix*modelViewMatrix*instanceMatrix*vec4(position,1.);}`,
    fragmentShader:`uniform float clock,style,uncertain,playedMarker;varying vec3 vAccent;
      varying vec2 vUv;varying vec2 vSize;varying vec4 vLight;varying float vSeed,vRegister;
      float stroke(float distance,float width){float aa=max(fwidth(distance),.002);return 1.-smoothstep(width-aa,width+aa,abs(distance));}
      void main(){
        if(vLight.x<.001||vLight.y<.5)discard;
        vec2 p=(vUv-.5)*vSize;float radius=.045;
        vec2 q=abs(p)-vSize*.5+radius;
        float sd=length(max(q,0.))+min(max(q.x,q.y),0.)-radius;
        float aa=max(fwidth(sd),.002),inside=1.-smoothstep(-aa,aa,sd);
        float rim=1.-smoothstep(.012,.035,-sd),halo=exp(min(0.,sd)*13.);
        float home=step(1.5,vLight.y),quiet=1.-vLight.z;
        float dash=mix(1.,.25+.75*smoothstep(.0,.25,sin((p.x+p.y)*25.)),uncertain);
        float flow=pow(.5+.5*sin(vUv.y*7.-clock*1.2),5.);
        float filling=style>1.5?.045:style>.5?.25+.17*flow:.39;
        filling*=mix(1.,1.5,vLight.w);
        filling*=mix(1.,1.18,home);
        // A diamond identifies the tonic even without colour. Near the visible front of each top face.
        vec2 crest=(vUv-vec2(.5,mix(style>9.5?.36:.16,.5,vLight.w)))*vSize;
        float diamond=abs(abs(crest.x)+abs(crest.y)-vSize.x*.19);
        float glyph=(1.-smoothstep(.012,.027,diamond))*home;
        float strength=(filling*quiet*quiet+(rim*.58+halo*.15+glyph*.65)*quiet)*vLight.x*dash*inside;
        vec3 tint=mix(vec3(.035,.63,.86),vec3(1.,.52,.075),home);
        vec3 ink=mix(tint*.7,tint*1.5,clamp(rim+glyph,.0,1.));
        // The original styles above are unchanged. Each new pattern has its own form and slow motion.
        if(style>2.5&&style<6.5){
          float phase=clock*.55+vSeed*6.2831853;
          float detail=0.,body=.28,edge=rim*.5+halo*.13;
          vec3 cool=vec3(.035,.63,.86);
          if(style<3.5){
            // Holographic pane: crisp corner brackets, inset edge, sparse lattice and a broad scan.
            vec2 gridP=p*vec2(7.,3.5),grid=abs(fract(gridP-.5)-.5);
            vec2 gridAA=max(fwidth(gridP),vec2(.01));
            float lattice=1.-min(smoothstep(.025,.025+gridAA.x,grid.x),smoothstep(.025,.025+gridAA.y,grid.y));
            float scan=pow(.5+.5*sin(vUv.y*7.-phase),16.);
            float bracket=step(.30,abs(vUv.x-.5))*step(.31,abs(vUv.y-.5));
            float inset=stroke(sd+.09,.009);
            detail=lattice*.12+scan*.35+inset*.25;
            edge=rim*(.3+.6*bracket)+halo*.12;
            body=.23+.08*scan;cool=mix(vec3(.035,.55,.95),vec3(.2,.95,1.),scan);
          }else if(style<4.5){
            // Broad ribbons remain visible when the keyboard is small; fine strands reward a close view.
            float a=vUv.x-.5-.25*sin(vUv.y*7.+phase);
            float b=vUv.x-.5+.27*sin(vUv.y*5.-phase*.7);
            float silk=exp(-a*a*42.),second=exp(-b*b*75.);
            float thread=stroke(a,.012)+stroke(b,.008);
            detail=silk*.31+second*.24+thread*.2;body=.2;
            cool=mix(vec3(.05,.28,.95),vec3(.05,.92,.66),silk);
          }else if(style<5.5){
            // A zig-zag rail and a parallel return trace, with round terminals and a traveling packet.
            float y=vUv.y,route=.5+.23*(abs(fract(y*2.+vSeed)*2.-1.)*2.-1.);
            float rail=stroke(vUv.x-route,.03),returnRail=stroke(vUv.x-(1.-route),.017);
            float terminal=length((vec2(vUv.x,y)-vec2(.5,.16))*vSize);
            float node=stroke(terminal-.065,.012);
            float delta=(y-fract(clock*.13+vSeed))/.075,packet=exp(-delta*delta);
            detail=rail*(.6+.55*packet)+returnRail*.3+node*.6;body=.19;
            cool=mix(vec3(.025,.5,.76),vec3(.35,1.,1.),clamp(rail*.7+node*.5+packet*.2,0.,1.));
          }else{
            // Facet bands are broad enough to read as cut glass, with antialiased diagonal seams.
            float cell=fract(vUv.y*3.+vSeed),diagonal=vUv.x+cell-1.;
            float facet=smoothstep(-.02,.02,diagonal);
            float seam=stroke(diagonal,.012);
            float sheen=pow(.5+.5*sin(vUv.x*3.+vUv.y*8.-phase*.6),6.);
            detail=seam*.32+sheen*.22;body=.22+facet*.17;
            cool=mix(vec3(.04,.62,.95),vec3(.43,.23,.95),facet*.7);
            cool=mix(cool,vec3(.35,.9,1.),sheen*.5);
          }
          // Keep amber exclusively for the tonic, and let sounding-note colors occupy the whole key.
          tint=mix(cool,vec3(1.,.52,.075),home);
          strength=((body+detail)*mix(1.,1.35,vLight.w)*quiet*quiet+(edge+glyph*.65)*quiet)*vLight.x*dash*inside;
          ink=tint*(.85+min(.7,detail+rim*.5+glyph*.6));
        }
        if(style>6.5&&style<9.5){
          // These treatments frame the authored material instead of repainting its whole top.
          float edge=stroke(sd+.025,.018),front=vLight.w;
          float rails=stroke(abs(p.x)-vSize.x*.43,.012);
          float pearl=home*glyph;
          float pulse=.8+.2*sin(clock*.7+vSeed*6.283);
          float decoration=edge*.7+halo*.10;
          if(style>7.5&&style<8.5)decoration=mix(rails*.32+glyph*.35,.28+edge*.35,front);
          if(style>8.5)decoration=edge*.27+halo*.04;
          ink=mix(max(vAccent,vec3(.035))*1.7,vec3(.8,.93,1.),clamp(pearl+home*.22,0.,1.));
          strength=(decoration*pulse+pearl*.7)*quiet*vLight.x*dash*inside;
        }
        if(style>9.5){
          // The front of a top face is uv.y=0. Keep ornament behind the lettering;
          // the front face has its own perimeter and central tonic mark.
          float room=mix(smoothstep(.27,.43,vUv.y),1.,vLight.w);
          float edge=stroke(sd+.028,.012);
          float rails=stroke(abs(p.x)-vSize.x*.43,.010);
          float base=edge*.52+rails*.16+halo*.045;
          float detail=0.;
          vec3 colour;
          if(style<10.5){
            // Gold leaf: fixed fine engraving, with illumination travelling over it.
            float thread=stroke(abs(p.x)-vSize.x*(.27+.045*sin(vUv.y*9.+vSeed*6.2831853)),.006);
            float glint=pow(.5+.5*sin(vUv.y*8.+p.x*2.-clock*.7),12.);
            detail=thread*(.14+.24*glint)*room;
            colour=mix(vec3(1.65,.63,.055),vec3(3.8,2.5,.8),glint*.7);
          }else if(style<11.5){
            // One continuous colour field across the register, never random per-key hues.
            float hue=vRegister*.12+vUv.y*2.1-clock*.21;
            vec3 jewel=.15+.85*(.5+.5*cos(hue+vec3(0.,2.1,4.2)));
            float ribbon=stroke(vUv.x-.5-.21*sin(vUv.y*7.+clock*.35+vRegister*.08),.017);
            detail=(ribbon*.24+.025)*room;
            colour=jewel*2.7;
          }else{
            // A narrow crest passes along each rail. Its trough never turns the scale off.
            float crest=pow(.5+.5*sin(vUv.y*9.-clock*1.1+vRegister*.16),14.);
            float track=stroke(abs(p.x)-vSize.x*.30,.009);
            detail=track*(.10+.52*crest)*room+rails*.28*crest;
            colour=mix(vec3(1.8,.39,.045),vec3(4.,2.4,.65),crest);
          }
          // The marker stays pearl throughout every hue/crest cycle, even at black-key tonics.
          ink=mix(colour,vec3(3.5,3.2,2.35),clamp(glyph,0.,1.));
          strength=(base+detail+glyph*.78)*quiet*vLight.x*dash*inside;
        }
        // The performance color owns a sounding key, but a small front marker
        // keeps its scale membership readable, including depressed black keys.
        float dotMark=1.-smoothstep(vSize.x*.065,vSize.x*.065+max(fwidth(length(crest)),.003),length(crest));
        float marker=mix(dotMark,glyph,home)*vLight.z*playedMarker*.72*inside;
        ink=mix(ink,vec3(.8,.93,1.),marker/max(marker+strength,.00001));
        gl_FragColor=vec4(ink,clamp(max(strength,marker),0.,.88));
        #include <colorspace_fragment>
      }`});
}
