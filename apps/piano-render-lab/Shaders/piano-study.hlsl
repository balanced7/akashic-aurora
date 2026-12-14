cbuffer Frame : register(b0) {
    row_major float4x4 ViewProjection;
    float4 Eye;
    float4 Viewport; // width, height, reference pixel scale, projection Y scale
    float4 Options; // reserved, debug view, exposure, unused
};
cbuffer Material : register(b1) {
    float4 BaseRoughness;
    float4 Surface; // metalness, clearcoat, coat roughness, thin glass
    float4 Features; // environment weight, string, wood map, IOR
    float4 Identity;
};
Texture2D<float4> Studio : register(t0);
Texture2D<float4> Wood : register(t1);
SamplerState LinearClamp : register(s0);
SamplerState AnisotropicWrap : register(s1);
struct Vertex {
    float3 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0;
    float4 parameter : TEXCOORD1; float3 color : COLOR0;
    float4 w0 : WORLD0; float4 w1 : WORLD1; float4 w2 : WORLD2; float4 w3 : WORLD3;
    float4 n0 : INORMAL0; float4 n1 : INORMAL1; float4 n2 : INORMAL2;
    float4 emission : EMISSION0;
};
struct Fragment {
    float4 position : SV_Position;
#if SAMPLE_SHADING
    sample float3 world : TEXCOORD0;
    sample float3 normal : TEXCOORD1;
    sample float2 uv : TEXCOORD2;
#else
    float3 world : TEXCOORD0;
    centroid float3 normal : TEXCOORD1;
    float2 uv : TEXCOORD2;
#endif
    float3 color : COLOR0;
    float2 ribbon : TEXCOORD3;
    nointerpolation float3 emission : TEXCOORD4;
};
Fragment VS(Vertex i) {
    Fragment o;
    float4x4 model=float4x4(i.w0,i.w1,i.w2,i.w3);
    o.world=mul(float4(i.position,1),model).xyz;
    o.normal=mul(i.normal,float3x3(i.n0.xyz,i.n1.xyz,i.n2.xyz));
    o.uv=i.uv;o.color=i.color;o.ribbon=0;
    o.emission=i.emission.rgb;
    o.position=mul(float4(o.world,1),ViewProjection);
    if(Features.y>0) {
        float3 direction=mul(float4(i.normal,0),model).xyz;
        float4 next=mul(float4(o.world+direction,1),ViewProjection);
        float w=max(o.position.w,1e-4);
        float2 tangent=(next.xy/max(next.w,1e-4)-o.position.xy/w)*Viewport.xy*.5;
        float2 across=dot(tangent,tangent)>1e-8?normalize(float2(-tangent.y,tangent.x)):float2(1,0);
        float halfWidth=max(.55*Viewport.z,.03*length(direction)*Viewport.w*Viewport.y*.5/w);
        o.position.xy+=across*i.parameter.y*(halfWidth+.5)/(Viewport.xy*.5)*w;
        o.ribbon=float2(i.parameter.y*(halfWidth+.5)/halfWidth,1);
    }
    return o;
}
float3 safeNormal(float3 n) { return n*rsqrt(max(dot(n,n),1e-12)); }
float3 cubeUv(float3 r) {
    float3 a=abs(r);float f;float2 p;
    if(a.x>=a.y&&a.x>=a.z){f=r.x>0?0:1;p=float2(r.x>0?-r.z:r.z,r.y)/max(a.x,1e-8);}
    else if(a.y>=a.z){f=r.y>0?2:3;p=float2(r.x,r.y>0?-r.z:r.z)/max(a.y,1e-8);}
    else{f=r.z>0?4:5;p=float2(r.z>0?r.x:-r.x,r.y)/max(a.z,1e-8);}
    return float3(p*.5+.5,f);
}
float3 probe(float3 r,int level) {
    float3 p=cubeUv(r);float2 tile=float2(32,302);
    if(level==0)tile=float2(128,0);if(level==1)tile=float2(64,130);
    if(level==2)tile=float2(32,196);if(level==3)tile=float2(16,230);
    if(level==4)tile=float2(16,248);if(level==5)tile=float2(16,266);
    if(level==6)tile=float2(16,284);
    float2 uv=(float2(p.z*(tile.x+2)+1.5,tile.y+1.5)+p.xy*(tile.x-1))/float2(780,336);
    float3 g=Studio.SampleLevel(LinearClamp,uv,0).rgb;
    return g.r*float3(1,.88,.68)+g.g*float3(.9,.94,1)+g.b*float3(.38,.64,1);
}
float3 radiance(float3 r,float roughness) {
    float lod=saturate(roughness)*6;int level=(int)floor(lod);
    return lerp(probe(r,level),probe(r,min(level+1,6)),frac(lod))*Features.x;
}
// Split-sum DFG fit. Perceptual roughness remains in [0,1]; the source atlas
// already contains the GGX convolution at roughness = level/6.
float2 dfg(float roughness,float nv) {
    float4 r=roughness*float4(-1,-.0275,-.572,.022)+float4(1,.0425,1.04,-.04);
    float a004=min(r.x*r.x,exp2(-9.28*nv))*r.x+r.y;
    return float2(-1.04,1.04)*a004+r.zw;
}
float3 specular(float3 n,float3 v,float3 f0,float roughness) {
    float2 ab=dfg(roughness,saturate(dot(n,v)));
    return radiance(reflect(-v,n),roughness)*max(0,f0*ab.x+ab.y);
}
float3 lobes(float3 n,float3 v,float3 f0) {
    float nv=saturate(dot(n,v));float fc=.04+.96*pow(1-nv,5);
    return specular(n,v,f0,BaseRoughness.w)*(1-Surface.y*fc)
        +Surface.y*specular(n,v,.04,Surface.z);
}
float4 PS(Fragment i,bool front:SV_IsFrontFace) : SV_Target {
    if(Features.y>0) {
        float footprint=fwidth(i.ribbon.x),a=0;
        [unroll] for(int k=0;k<5;k++)a+=(1-smoothstep(.72,1,abs(i.ribbon.x+(k-2)*.2*footprint)))*.2;
        return float4(i.color*Options.z,a);
    }
    float3 n=safeNormal(i.normal)*(front?1:-1),v=safeNormal(Eye.xyz-i.world);
    float3 color=BaseRoughness.rgb;
    // Initial port of the standard key response; theme/rune materials remain
    // separate shader families. Keep zero-emission material studies unchanged.
    float notePeak=max(i.emission.r,max(i.emission.g,i.emission.b));
    color=lerp(color,i.emission/max(notePeak,.00001)*.42,smoothstep(0,.35,notePeak)*.88);
    if(Features.z>0)color*=Wood.Sample(AnisotropicWrap,i.uv).rgb;
    float dielectric=pow((Features.w-1)/(Features.w+1),2);
    float3 f0=lerp(dielectric.xxx,color,Surface.x);
    float3 reflection=lobes(n,v,f0);
    if(Options.y==1)return float4(n*.5+.5,1);
    if(Options.y==2)return float4(BaseRoughness.www,1);
    if(Options.y==3 || Options.y==5)return float4(Identity.rgb,1);
    if(Options.y==4)return float4(reflection*Options.z,1);
    float nv=saturate(dot(n,v));float3 fresnel=f0+(1-f0)*pow(1-nv,5);
    float3 diffuse=probe(n,7)*Features.x*color*(1-Surface.x)*(1-fresnel)/3.14159265;
    diffuse*=1-Surface.y*(.04+.96*pow(1-nv,5));
    if(Surface.w>0) {
        // First slice: reflection-only thin shell with Fresnel transmission.
        // No screen-space refraction or absorption; do not claim glass parity.
        float alpha=saturate(dielectric+(1-dielectric)*pow(1-nv,5));
        return float4(reflection*Options.z,alpha);
    }
    return float4((diffuse+reflection+i.emission)*Options.z,1);
}
