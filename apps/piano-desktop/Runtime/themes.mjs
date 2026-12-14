// Original native instruments. Geometry is allocated once; MIDI changes uniforms,
// ornament phase advances only while enabled, and repeated strikes add energy.
export const THEME_CATALOG = [
  {id:'neon-archive',name:'Neon Archive'},
  {id:'astral-reliquary',name:'Astral Reliquary'}
];
const TAU=Math.PI*2;
const vertex=`varying vec2 vUv; void main(){vUv=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`;
const filtering=`
// Coverage of a narrow mark averaged over its projected pixel footprint.
float line(float d,float w){float a=max(fwidth(d),.00001);return max(0.,min(w,d+a*.5)-max(-w,d-a*.5))/a;}
float wave(float phase){float a=fwidth(phase);return .5+.5*cos(phase)*exp(-a*a*.3);}
`;
const hologram=`varying vec2 vUv;uniform float uPhase,uEnergy,uKind;uniform vec3 uTint;
${filtering}
void main(){
 vec2 p=vUv*2.-1.;float alpha=0.,light=0.;
 if(uKind<.5){
   float r=length(p),angle=atan(p.y,p.x);
   // Signed distances have continuous derivatives across the angular seam.
   float outer=line(r-.87,.005),inner=line(r-.69,.003);
   float segments=wave(angle*24.+uPhase*.12);
   float ticks=line(r-.78,.028)*pow(segments,8.);
   float aperture=line(r-(.42+.035*uEnergy),.004);
   float spokes=line(sin(angle*3.+uPhase*.2)*r,.004)*smoothstep(.47,.55,r)*(1.-smoothstep(.67,.7,r));
   float halo=exp(-pow((r-.86)*22.,2.))*.025;
   light=outer+inner*.55+ticks*.8+aperture*.8+spokes*.55;alpha=clamp(light+halo,0.,1.);
 }else{
   vec2 q=abs(p);float border=max(q.x,q.y);
   float frame=line(border-.91,.007);
   float corners=frame*smoothstep(.52,.80,min(q.x,q.y));
   float grid=(wave(p.x*39.)+wave(p.y*49.))*.024;
   float rail=line(p.y+.60,.005)*step(q.x,.74);
   float bars=0.;
   for(int i=0;i<5;i++){float x=-.58+float(i)*.29;float h=.12+.26*(.5+.5*sin(float(i)*2.1+uPhase*.35))+.20*uEnergy;
     bars+=line(p.x-x,.023)*(1.-smoothstep(h-.02,h+.02,p.y))*smoothstep(-.46,-.43,p.y);}
   float aperture=line(length(p-vec2(0.,.44))-.19,.006);
   light=corners*.9+frame*.20+rail*.6+bars*.42+aperture*.8;
   alpha=(.025+grid+light)*(1.-smoothstep(.93,.98,border));
 }
 vec3 col=uTint*(.7+light*1.8+uEnergy*.55);
 gl_FragColor=vec4(col,clamp(alpha,0.,.85));
}`;
const sigil=`varying vec2 vUv;uniform float uPhase,uEnergy,uKind;uniform vec3 uTint;
${filtering}
void main(){vec2 p=vUv*2.-1.;float r=length(p),a=atan(p.y,p.x);
 float outer=line(r-.90,.004)+line(r-.83,.0025);
 float runes=line(r-.73,.025)*pow(wave(a*18.+.5),12.);
 float petals=line(r-(.49+.045*cos(a*6.+uPhase*.15)),.004);
 float inner=line(r-.37,.003);
 float lattice=line(sin(a*3.-uPhase*.08)*r,.003)*(smoothstep(.4,.46,r)-smoothstep(.66,.70,r));
 float marks=outer*.65+runes+petals+inner*.5+lattice*.5;
 float aura=exp(-pow((r-.50)*10.,2.))*.022;
 gl_FragColor=vec4(uTint*(1.05+marks*1.4+uEnergy*.7),clamp(marks+aura,0.,.9));}`;

function voiceState(ctx){
 const level=new Float32Array(88),impulse=new Float32Array(88),seen=new Float64Array(88).fill(-1e9);
 const colors=new Float32Array(88*3),color=new ctx.THREE.Color();let phase=0,energy=0;
 return {level,colors,get phase(){return phase;},get energy(){return energy;},
   update(dt,state,time){
     dt=Math.max(0,Math.min(dt,.1));if(ctx.ornamentalMotion())phase+=dt;
     // Strike history survives a note-on and note-off between adjacent frames.
     // Strike IDs preserve distinct attacks at the same clock timestamp.
     for(const n of state.notes){const i=n.midi-21;if(i>=0&&i<88&&n.strike>seen[i]){seen[i]=n.strike;const age=Math.max(0,time-n.t);impulse[i]=Math.min(1.35,impulse[i]+Math.min(1,n.vel/127)*.85*Math.exp(-age/1.15));}}
     let total=0;
     for(let i=0;i<88;i++){
       const n=state.sounding.get(i+21),velocity=n?Math.max(0,Math.min(1,n.vel/127)):0;
       impulse[i]*=Math.exp(-dt/1.15);
       const target=Math.min(1.6,velocity*.45+impulse[i]);
       level[i]+=(target-level[i])*(1-Math.exp(-dt/(target>level[i]?.035:.48)));
       ctx.noteColor(i+21,100,color);colors.set([color.r,color.g,color.b],i*3);total+=level[i];
     }
     const target=Math.min(1,total/9);energy+=(target-energy)*(1-Math.exp(-dt/.6));
   }
 };
}

function workshop(ctx){
 const T=ctx.THREE,group=new T.Group(),materials=new Set(),geometries=new Set();
 const ownMaterial=m=>(materials.add(m),m),ownGeometry=g=>(geometries.add(g),g);
 const metal=(color,roughness=.32,metalness=.75)=>ownMaterial(new T.MeshStandardMaterial({color,roughness,metalness}));
 const lamp=(color,strength=1)=>ownMaterial(new T.MeshBasicMaterial({color:new T.Color(color).multiplyScalar(strength)}));
 const mesh=(g,m,name,parent=group)=>{ownGeometry(g);const o=new T.Mesh(g,m);o.name=name;parent.add(o);return o;};
 const instances=(g,m,n,name,parent=group)=>{ownGeometry(g);const o=new T.InstancedMesh(g,m,n);o.name=name;parent.add(o);return o;};
 const box=(size,position,m,name,parent=group)=>{const o=mesh(new ctx.RoundedBoxGeometry(...size,3,Math.min(...size)*.17),m,name,parent);o.position.set(...position);return o;};
 const tube=(points,radius,m,name,parent=group)=>mesh(new T.TubeGeometry(new T.CatmullRomCurve3(points.map(p=>new T.Vector3(...p))),192,radius,8,false),m,name,parent);
 const ring=(r,t,m,name,parent=group)=>mesh(new T.TorusGeometry(r,t,8,256),m,name,parent);
 const sheet=(shader,tint,kind,name,parent=group)=>{
   const uniforms={uPhase:{value:0},uEnergy:{value:0},uKind:{value:kind},uTint:{value:new T.Color(tint)}};
   const material=ownMaterial(new T.ShaderMaterial({uniforms,vertexShader:vertex,fragmentShader:shader,transparent:true,depthWrite:false,side:T.DoubleSide,blending:T.AdditiveBlending}));
   return mesh(new T.PlaneGeometry(2,2),material,name,parent);
 };
 return {T,group,metal,lamp,mesh,instances,box,tube,ring,sheet,ownGeometry,ownMaterial,
   dispose(){for(const g of geometries)g.dispose();for(const m of materials)m.dispose();group.removeFromParent();}};
}

function noteField(w,ctx,voices,magical){
 const {T}=w,position=[],uv=[],note=[],indices=[];
 for(let i=0;i<88;i++){
   const x=ctx.keyX(i+21),base=position.length/3;
   for(const [s,y]of [[-1,0],[1,0],[-1,1],[1,1]]){position.push(x,s,y);uv.push((s+1)/2,y);note.push(i);}
   indices.push(base,base+1,base+2,base+2,base+1,base+3);
 }
 const g=new T.BufferGeometry();g.setAttribute('position',new T.Float32BufferAttribute(position,3));g.setAttribute('uv',new T.Float32BufferAttribute(uv,2));g.setAttribute('aNote',new T.Float32BufferAttribute(note,1));g.setIndex(indices);
 const m=w.ownMaterial(new T.ShaderMaterial({transparent:true,depthWrite:false,side:T.DoubleSide,blending:T.AdditiveBlending,
   uniforms:{uNotes:{value:voices.level},uColors:{value:voices.colors},uMagic:{value:magical?1:0}},
   vertexShader:`attribute float aNote;uniform float uNotes[88],uMagic;uniform vec3 uColors[88];varying vec2 vUv;varying vec3 vColor;varying float vLevel;
void main(){int i=int(aNote+.5);float level=uNotes[i];vUv=uv;vColor=uColors[i];vLevel=level;
 float y=position.z;vec3 p=vec3(position.x+position.y*(.075+.14*level)*(1.-y*.6),.7+y*(.6+12.*level),-5.2-y*(uMagic*5.));
 gl_Position=projectionMatrix*modelViewMatrix*vec4(p,1.);}`,
   fragmentShader:`varying vec2 vUv;varying vec3 vColor;varying float vLevel;${filtering}
void main(){float across=vUv.x*2.-1.;float core=line(across,.16),soft=exp(-across*across*6.);
 float fade=(1.-smoothstep(.45,1.,vUv.y))*smoothstep(0.,.05,vUv.y);
 gl_FragColor=vec4(mix(vColor,vec3(.7,.9,1.),.18)*(1.2+core*1.9),clamp((soft*.3+core*.6)*fade*vLevel,0.,.8));}`
 }));
 return w.mesh(g,m,magical?'Resonant note filaments':'Projected note signals');
}

function consoleBody(w,magic){
 const dark=w.metal(magic?0x181727:0x091723,.32,.7),trim=w.metal(magic?0xb49459:0x6a8191,.25,.85);
 const glow=w.lamp(magic?0x6554d6:0x17b7d9,1.6);
 w.box([57,1.8,9.5],[0,-1.65,-1],dark,'Instrument plinth');
 w.box([53,.65,2],[0,.14,-4.35],dark,'Raised key rail');
 for(const x of [-27.2,27.2]){
   w.box([1.4,2.4,10],[x,-.5,-1],trim,'End cheek');
   w.box([.16,.12,8.2],[x,.76,-.7],glow,'Cheek inlay');
   w.box([1.6,10,2],[x,-7.5,-1.8],dark,'Pedestal');
   w.box([5,1,10],[x,-12.1,-2],trim,'Pedestal foot');
 }
 w.box([54,.10,.12],[0,-1,3.8],glow,'Front luminous inlay');
 const pedalMat=w.metal(0x8d9ba6,.3,.8);for(let i=-1;i<=1;i++)w.box([1.1,.25,3],[i*2.3,-12.1,4],pedalMat,'Pedal');
}

function createNeon(ctx){
 const w=workshop(ctx),{T,group}=w,voices=voiceState(ctx),sheets=[],tablets=[];
 consoleBody(w,false);noteField(w,ctx,voices,false);
 const dark=w.metal(0x0b1420,.34),chrome=w.metal(0x4f6f85,.23),cyan=w.lamp(0x16a8d2,2.0),amber=w.lamp(0xff8050,1.1);
 // Two swept rails support the tablets. Their motion follows the same curve.
 const path=new T.CatmullRomCurve3(Array.from({length:17},(_,i)=>{const a=-Math.PI*.94+i/16*Math.PI*.88;return new T.Vector3(Math.cos(a)*33,12+Math.sin(i/16*Math.PI)*7,-20+Math.sin(a)*14);}),false,'centripetal');
 for(const dy of [-1.2,1.2]){
   const points=path.getPoints(64).map(p=>[p.x,p.y+dy,p.z]);
   w.tube(points,.19,chrome,'Projection rail');w.tube(points.map(p=>[p[0],p[1]+.21,p[2]]),.055,cyan,'Rail optical conductor');
 }
 for(let i=0;i<9;i++){
   const g=new T.Group();group.add(g);const p=w.sheet(hologram,i%3===0?0xec679e:0x40d1ff,1,'Holographic tablet',g);p.scale.set(3.1,4.2,1);sheets.push(p);
   w.box([6.6,.30,.65],[0,-4.6,0],dark,'Tablet projector',g);w.box([2.4,.06,.12],[0,-4.4,.4],i%3===0?amber:cyan,'Projector lens',g);
   tablets.push(g);
 }
 const aperture=new T.Group();aperture.position.set(2,20,-32);aperture.rotation.y=-.08;group.add(aperture);
 for(let i=0;i<3;i++){
   const p=w.sheet(hologram,i===1?0xc058ab:0x48c4ec,0,'Archive aperture '+i,aperture);p.scale.setScalar(10.5-i*2.6);p.position.z=-i*1.2;sheets.push(p);
 }
 // A segmented grounded hub makes the projection's origin legible.
 for(let i=0;i<6;i++){const x=(i-2.5)*8.8;w.box([7.7,1.2,4.4],[x,-2.6,-9.5],dark,'Projection engine');w.box([5.4,.12,.2],[x,-1.9,-7.9],i===0||i===5?amber:cyan,'Engine light');}
 const pylons=[];for(const x of [-30,30]){w.box([1.4,20,2.2],[x,-2,-15],dark,'Rail mast');const o=w.box([.16,13,.22],[x,1,-13.8],cyan,'Mast conductor');pylons.push(o);}
 return {group,stage:{floorY:-12.7},keyStyle:{whiteColor:0xc9e0e6,blackColor:0x091824},
   views:{hero:{from:[56,36,76],target:[0,8,-14],fov:36,fitAspect:1.1},close:{from:[29,20,39],target:[2,6,-9],fov:40}},
   setActive(v){group.visible=v;},dispose:w.dispose,
   update(dt,t,state){voices.update(dt,state,t);const phase=voices.phase;
     tablets.forEach((g,i)=>{const u=.07+i*.105+Math.sin(phase*.15+i*.6)*.018;g.position.copy(path.getPointAt(u));g.position.y+=4.7+Math.sin(phase*.25+i)*.38;g.rotation.set(-.06,Math.sin((u-.5)*2)*.55,Math.sin(phase*.11+i)*.02);});
     for(let i=0;i<sheets.length;i++){const u=sheets[i].material.uniforms;u.uPhase.value=phase+i*1.7;u.uEnergy.value=voices.energy;}
     aperture.rotation.z=Math.sin(phase*.08)*.08;aperture.scale.setScalar(1+voices.energy*.04);
   },diagnostics:()=>({phase:voices.phase,energy:voices.energy,levels:Array.from(voices.level)})};
}

function createAstral(ctx){
 const w=workshop(ctx),{T,group}=w,voices=voiceState(ctx),orbits=[],sheets=[];
 consoleBody(w,true);noteField(w,ctx,voices,true);
 const brass=w.metal(0x9b7644,.3,.83),stone=w.metal(0x262034,.62,.3),violet=w.lamp(0x5f43cb,1.1),gold=w.lamp(0xe3ad58,1.4);
 const crystal=w.ownMaterial(new T.MeshPhysicalMaterial({color:0x99a9d9,metalness:.10,roughness:.12,clearcoat:1,transmission:.76,thickness:2.6,ior:1.48,attenuationColor:0x8474c9,attenuationDistance:10,flatShading:true,emissive:0x29265f,emissiveIntensity:.20}));
 const heart=new T.Group();heart.position.set(0,19,-27);group.add(heart);
 const profile=[[0,-8],[1.6,-4.8],[3.4,-1],[3.1,2.7],[.7,6.8],[0,9]].map(p=>new T.Vector2(...p));
 const gem=new T.LatheGeometry(profile,7).toNonIndexed();gem.computeVertexNormals();
 const core=w.mesh(gem,crystal,'Reliquary heart',heart);core.rotation.z=.17;
 const heartLight=w.mesh(new T.OctahedronGeometry(1.3,0),w.lamp(0x739ff5,2.2),'Inner heart light',heart);heartLight.scale.set(.6,2.1,.6);
 const coreInner=w.mesh(new T.OctahedronGeometry(1.5,0),gold,'Heart crown',heart);coreInner.position.y=10.7;
 for(let i=0;i<3;i++){
   const orbit=new T.Group();heart.add(orbit);const radius=11.5+i*4;
   w.ring(radius,.12,brass,'Celestial brass orbit',orbit);
   w.ring(radius-.28,.042,i===1?violet:gold,'Orbit luminous inlay',orbit);
   for(let parity=0;parity<2;parity++){
     const beads=w.instances(new T.OctahedronGeometry(.45,0),parity?violet:gold,4,'Orbital jewels',orbit),transform=new T.Object3D();
     for(let j=0;j<4;j++){const a=(j*2+parity)*TAU/8;transform.position.set(Math.cos(a)*radius,Math.sin(a)*radius,0);transform.scale.set(1,1,1.8);transform.updateMatrix();beads.setMatrixAt(j,transform.matrix);}
   }
   orbits.push(orbit);
 }
 const seal=w.sheet(sigil,0x8b68dc,0,'Suspended celestial seal');seal.position.set(0,19,-32);seal.scale.setScalar(18.5);sheets.push(seal);
 // A shallow basin, with concentric illuminated inlays, anchors the floating form.
 const basin=w.mesh(new T.CylinderGeometry(18.7,15.5,2,96),stone,'Ritual basin');basin.position.set(0,-10.8,-26);basin.scale.x=1.18;
 for(let i=0;i<3;i++){const r=w.ring(12+i*2.4,.07,i===1?gold:violet,'Basin inlay');r.rotation.x=-Math.PI/2;r.position.set(0,-9.73,-26);r.scale.y=1.18;}
 const groundSeal=w.sheet(sigil,0x4baea9,0,'Basin inscription');groundSeal.rotation.x=-Math.PI/2;groundSeal.position.set(0,-9.68,-26);groundSeal.scale.set(17,17,1);sheets.push(groundSeal);
 const shards=w.instances(new T.OctahedronGeometry(1,0),crystal,12,'Suspended crystal fragments');
 const collars=w.instances(new T.TorusGeometry(1.03,.09,8,48),brass,12,'Fragment collars');
 const fragmentTransform=new T.Object3D(),collarTilt=new T.Matrix4().makeRotationX(Math.PI/2),collarMatrix=new T.Matrix4();
 const motesGeometry=new T.BufferGeometry();motesGeometry.setAttribute('position',new T.Float32BufferAttribute(Array.from({length:96},(_,i)=>[i/96,(i*.61803398875)%1,(i*.38196601125)%1]).flat(),3));w.ownGeometry(motesGeometry);
 const motesMaterial=w.ownMaterial(new T.ShaderMaterial({transparent:true,depthWrite:false,blending:T.AdditiveBlending,
   uniforms:{uPhase:{value:0},uEnergy:{value:0},uHeight:{value:900}},
   vertexShader:`uniform float uPhase,uEnergy,uHeight;varying float vLight;varying vec3 vTint;
void main(){float a=position.x*6.2831853+uPhase*.055,r=10.+position.y*10.;
 vec3 p=vec3(cos(a)*r,4.+position.z*29.+sin(a*2.+uPhase*.13)*1.2,-26.+sin(a)*r*.45);
 vec4 mv=modelViewMatrix*vec4(p,1.);gl_Position=projectionMatrix*mv;
 gl_PointSize=clamp((.09+position.y*.12)*uHeight/max(1.,-mv.z),1.2*nativeRenderScale,5.*nativeRenderScale);
 vLight=(.12+uEnergy*.3)*(.5+.5*sin(position.z*25.+uPhase*.4));vTint=mix(vec3(.22,.8,.72),vec3(.8,.58,1.),position.y);}`,
   fragmentShader:`varying float vLight;varying vec3 vTint;void main(){float r=length(gl_PointCoord*2.-1.);float a=max(fwidth(r),.01);float cover=1.-smoothstep(1.-a,1.,r);gl_FragColor=vec4(vTint*2.,cover*exp(-r*r*3.)*vLight);}`
 }));const motes=new T.Points(motesGeometry,motesMaterial);motes.name='Suspended aether motes';group.add(motes);
 // Three curved ribs connect the keyboard and basin without filling the centre.
 for(const side of [-1,1])w.tube([[side*26,-2,-5],[side*27,-5,-12],[side*22,-9,-23],[side*12,-10,-37]],.35,brass,'Swept reliquary rib');
 return {group,stage:{floorY:-12.7},keyStyle:{whiteColor:0xe0d6d7,blackColor:0x161425},
   views:{hero:{from:[56,39,86],target:[0,10,-16],fov:37,fitAspect:1.1},close:{from:[28,22,37],target:[0,12,-20],fov:42}},
   setActive(v){group.visible=v;},dispose:w.dispose,
   resize(f){motesMaterial.uniforms.uHeight.value=f.h;},
   update(dt,t,state){voices.update(dt,state,t);const phase=voices.phase,energy=voices.energy;
     core.rotation.y=phase*.12;core.position.y=Math.sin(phase*.43)*.55;core.scale.set(1+energy*.05,1+energy*.07,1+energy*.05);
     crystal.emissiveIntensity=.20+energy*.45;
     orbits.forEach((o,i)=>o.rotation.set(.35+i*.68+Math.sin(phase*.07+i)*.13,phase*(i%2?-.065:.048)+i*.8,.16+i*.57));
     for(let i=0;i<12;i++){const a=i*TAU/12+phase*.035,r=24+Math.sin(i*2.4)*2;
       fragmentTransform.position.set(Math.cos(a)*r,5+Math.sin(a)*8+Math.sin(phase*.23+i)*.7,-26+Math.sin(a)*10);fragmentTransform.rotation.set(Math.sin(a)*.1,-a,Math.cos(a)*.18);
       fragmentTransform.scale.set(1,1,1);fragmentTransform.updateMatrix();collarMatrix.multiplyMatrices(fragmentTransform.matrix,collarTilt);collars.setMatrixAt(i,collarMatrix);
       fragmentTransform.scale.set(.7,2.8+(i%3)*.65,.7);fragmentTransform.updateMatrix();shards.setMatrixAt(i,fragmentTransform.matrix);
     }shards.instanceMatrix.needsUpdate=true;collars.instanceMatrix.needsUpdate=true;
     motesMaterial.uniforms.uPhase.value=phase;motesMaterial.uniforms.uEnergy.value=energy;
     for(let i=0;i<sheets.length;i++){const u=sheets[i].material.uniforms;u.uPhase.value=phase;u.uEnergy.value=energy;}
   },diagnostics:()=>({phase:voices.phase,energy:voices.energy,levels:Array.from(voices.level)})};
}

export const THEMES=[{id:'neon-archive',create:createNeon},{id:'astral-reliquary',create:createAstral}];
