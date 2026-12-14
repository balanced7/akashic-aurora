// Same display-linear grading policy as piano-desktop/Shaders/post.frag.
// Grade covered samples BEFORE resolve. Encode SDR only after that average.
cbuffer Output : register(b0) { float Exposure, PaperWhite, PeakNits, Richness; float Hdr, SdrWhite, Samples, LinearOutput; };
Texture2DMS<float4> Scene : register(t0);
float4 VS(uint id : SV_VertexID) : SV_Position { return float4(id==2?3:-1,id==1?3:-1,0,1); }
float3 rich(float3 c) {
    return lerp(c,float3(1.224940176*c.r-.224940176*c.g,-.042056955*c.r+1.042056955*c.g,
        -.019637555*c.r-.078636046*c.g+1.098273601*c.b),Richness);
}
float3 gamut(float3 c) {
    float y=saturate(dot(c,float3(.2126,.7152,.0722))), t=1;float3 d=c-y;
    for(int i=0;i<3;i++){if(d[i]>0)t=min(t,(1-y)/d[i]);else if(d[i]<0)t=min(t,-y/d[i]);}
    return saturate(y+t*d);
}
float3 grade(float3 c) {
    c=max(c*Exposure,0);float low=min(c.r,min(c.g,c.b));c-=low<.08?low-6.25*low*low:.04;
    float peak=max(c.r,max(c.g,c.b));
    if(Hdr>0) {
        float limit=max(1,PeakNits/PaperWhite),knee=.76;
        if(peak>knee){float shoulder=limit-knee;float mapped=knee+shoulder*(1-exp(-(peak-knee)/shoulder));c=(c/peak)*mapped;}
        return rich(c)*PaperWhite/80;
    }
    if(peak>=.76){float mapped=1-.24*.24/(peak+.24-.76);c=(c/peak)*mapped;c=lerp(c,mapped,1-1/(.15*(peak-mapped)+1));}
    return gamut(rich(c));
}
float4 PS(float4 position : SV_Position) : SV_Target {
    float3 c=0;for(int i=0;i<(int)Samples;i++)c+=grade(Scene.Load(int2(position.xy),i).rgb);
    c/=Samples;
    if(Hdr==0){if(LinearOutput>0)c*=SdrWhite/80;else c=lerp(12.92*c,1.055*pow(max(c,0),1/2.4)-.055,step(.0031308,c));}
    return float4(c,1);
}
