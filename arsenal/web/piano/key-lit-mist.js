// Single scattering from the keyboard's actual linear emissive atlas. No tint
// oscillator: changing the source hue/phase/glow changes the light in this volume.
export function createKeyMist({THREE:T,scene,uniforms:u,bounds=[-26.5,.10,-3.3,53,3,6.6]}){
  const min=new T.Vector3(...bounds.slice(0,3)),size=new T.Vector3(...bounds.slice(3));
  const uniforms={...u,mistMin:{value:min},mistSize:{value:size},mistAmount:{value:0}};
  const material=new T.ShaderMaterial({uniforms,transparent:true,depthTest:false,depthWrite:false,side:T.BackSide,
    vertexShader:`varying vec3 mistWorld;void main(){vec4 world=modelMatrix*vec4(position,1.);mistWorld=world.xyz;gl_Position=projectionMatrix*viewMatrix*world;}`,
    fragmentShader:`varying vec3 mistWorld;uniform vec3 mistMin,mistSize;
      uniform sampler2D kmKeyLightMap,nativeSceneDepth;uniform vec4 kmKeyLightBounds;
      uniform vec2 nativeViewport;uniform mat4 nativeInverseViewProjection;
      uniform float mistAmount,kmFieldPhase;
      float cloud(vec3 p,float t){
        p+=.65*vec3(sin(p.y*.7+t*.13),sin(p.z*.8-t*.11),cos(p.x*.23+t*.07));
        return .5+.22*sin(p.x*.8+p.y*1.7+t*.17)*sin(p.z*1.2-p.y*.6-t*.13)
          +.13*sin(p.x*1.8-p.y*2.4+p.z*1.7+t*.19);
      }
      vec3 source(vec2 p,float height){
        vec2 uv=(p-kmKeyLightBounds.xy)/kmKeyLightBounds.zw;
        // Mip footprint is a growing physical disc, in world units. Four lobes
        // soften it without repeating the expensive contour shader per ray step.
        float radius=.10+height*.65,lod=log2(max(1.,radius*1024./kmKeyLightBounds.z));
        vec2 d=radius/kmKeyLightBounds.zw;
        vec3 light=texture2DLodEXT(kmKeyLightMap,clamp(uv,vec2(0.),vec2(1.)),lod).rgb*.4;
        light+=(texture2DLodEXT(kmKeyLightMap,clamp(uv+vec2(d.x,0.),0.,1.),lod).rgb
          +texture2DLodEXT(kmKeyLightMap,clamp(uv-vec2(d.x,0.),0.,1.),lod).rgb
          +texture2DLodEXT(kmKeyLightMap,clamp(uv+vec2(0.,d.y),0.,1.),lod).rgb
          +texture2DLodEXT(kmKeyLightMap,clamp(uv-vec2(0.,d.y),0.,1.),lod).rgb)*.15;
        return light*22./(1.+height*height*1.8);
      }
      void main(){
        vec3 direction=normalize(mistWorld-cameraPosition);
        vec3 safeDirection=mix(vec3(-1.),vec3(1.),step(vec3(0.),direction))*max(abs(direction),vec3(.0001));
        vec3 first=(mistMin-cameraPosition)/safeDirection,last=(mistMin+mistSize-cameraPosition)/safeDirection;
        vec3 lo=min(first,last),hi=max(first,last);
        float enter=max(0.,max(max(lo.x,lo.y),lo.z)),leave=min(min(hi.x,hi.y),hi.z);
        // Stop at the first opaque surface instead of rejecting the entire
        // volume when its back face lies behind a black key or the piano case.
        float depth=texture2D(nativeSceneDepth,gl_FragCoord.xy/nativeViewport).r;
        vec4 surface=nativeInverseViewProjection*vec4(gl_FragCoord.xy/nativeViewport*2.-1.,depth*2.-1.,1.);
        if(depth<.999999)leave=min(leave,dot(surface.xyz/surface.w-cameraPosition,direction));
        if(leave<=enter)discard;
        float stepLength=(leave-enter)/48.,transmission=1.;vec3 light=vec3(0.);
        for(int i=0;i<48;i++){
          vec3 world=cameraPosition+direction*(enter+(float(i)+.5)*stepLength);
          vec3 q=(world-mistMin)/mistSize;
          vec3 border=smoothstep(vec3(0.),vec3(.04,.10,.12),q)*(1.-smoothstep(vec3(.96,.70,.88),vec3(1.),q));
          float density=border.x*border.y*border.z*smoothstep(.36,.72,cloud(world*.85,kmFieldPhase));
          density*=exp(-q.y*2.5)*mistAmount*.65;
          float absorption=1.-exp(-density*stepLength);
          light+=transmission*absorption*source(world.xz,max(.02,world.y));transmission*=1.-absorption;
        }
        float lit=max(light.r,max(light.g,light.b));
        float alpha=min(.38,1.-transmission)*smoothstep(0.,.035,lit);
        if(alpha<.0001)discard;
        gl_FragColor=vec4(light/alpha,alpha);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }`});
  const geometry=new T.BoxGeometry(...bounds.slice(3)),mesh=new T.Mesh(geometry,material);
  mesh.name='keyboard-contour-lit-mist';mesh.position.copy(min).addScaledVector(size,.5);mesh.renderOrder=7;mesh.visible=false;scene.add(mesh);
  return {update(amount,active=true){uniforms.mistAmount.value=amount;mesh.visible=active&&amount>.001;},dispose(){scene.remove(mesh);geometry.dispose();material.dispose();}};
}
