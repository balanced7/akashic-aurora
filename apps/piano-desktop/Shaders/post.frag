#version 330 core
in vec2 uv;
out vec4 frag;
uniform sampler2D scene,bloom;
uniform sampler2DMS sceneMs;
uniform vec2 resolution,direction;
uniform float exposure,glow,paperWhite,peakNits,sdrWhite,colorRichness;
uniform int mode,windowsOutput,hdrOutput,samples,resolvedInput;
// Creative expansion toward Display P3, after lighting/tone mapping in Rec.709.
// D65 is unchanged. Signed scRGB is required for the extra gamut; do not clamp
// the HDR result. Matrices: W3C CSS Color 4, linear P3 -> XYZ -> linear sRGB.
vec3 richColor(vec3 c){
 vec3 p3=vec3(1.224940176*c.r-.224940176*c.g,
             -.042056955*c.r+1.042056955*c.g,
             -.019637555*c.r-.078636046*c.g+1.098273601*c.b);
 return mix(c,p3,colorRichness);
}
vec3 sdrGamut(vec3 c){
 // Compress toward equal-luminance gray, preserving the chromatic direction.
 // This avoids clipping negative wide-gamut components into a different hue.
 float y=clamp(dot(c,vec3(.2126,.7152,.0722)),0.,1.),t=1.;vec3 d=c-y;
 for(int i=0;i<3;i++){if(d[i]>0.)t=min(t,(1.-y)/d[i]);else if(d[i]<0.)t=min(t,-y/d[i]);}
 return clamp(vec3(y)+t*d,0.,1.);
}
vec3 neutral(vec3 c){
 float x=min(c.r,min(c.g,c.b));float offset=x<.08?x-6.25*x*x:.04;c-=offset;
 float peak=max(c.r,max(c.g,c.b));if(peak<.76)return c;
 float d=.24,newPeak=1-d*d/(peak+d-.76);c=(c/peak)*newPeak;
 return mix(c,vec3(newPeak),1-1/(.15*(peak-newPeak)+1));
}
// Return display-linear RGB. The SDR transfer function belongs AFTER coverage
// resolve and reduction, not on the individual antialiasing samples.
vec3 grade(vec3 c){
 c=max(c*exposure,0.);
 if(hdrOutput==1){
   float low=min(c.r,min(c.g,c.b));c-=low<.08?low-6.25*low*low:.04;
   float peak=max(c.r,max(c.g,c.b)),limit=max(1.,peakNits/paperWhite),knee=.76;
   if(peak>knee){float shoulder=limit-knee;float mapped=knee+shoulder*(1.-exp(-(peak-knee)/shoulder));c=(c/peak)*mapped;}
   return richColor(c)*paperWhite/80.;
 }
 return sdrGamut(richColor(neutral(c)));
}
vec3 reducePixel(vec2 at){
 // Exact positive area weights over the output pixel's source footprint.
 // Current quality levels are 1x, 1.5x and 2x (at most 3 texels per axis).
 vec2 size=vec2(textureSize(scene,0)),extent=size/resolution;
 vec2 lo=at*size-extent*.5,hi=lo+extent;ivec2 base=ivec2(floor(lo));
 vec3 c=vec3(0.);float total=0.;
 for(int y=0;y<3;y++)for(int x=0;x<3;x++){
   ivec2 p=base+ivec2(x,y);vec2 overlap=max(vec2(0.),min(hi,vec2(p)+1.)-max(lo,vec2(p)));
   float weight=overlap.x*overlap.y;
   if(weight>0.){c+=texelFetch(scene,clamp(p,ivec2(0),ivec2(size)-1),0).rgb*weight;total+=weight;}
 }
 return c/max(total,.00001);
}
void main(){
 if(mode==0){
   // A dim, separately lit studio backdrop reveals the glass silhouette. Its
   // edge reaches exact black; it is not a pedestal added to the final output.
   float aspect=abs(dFdy(uv.y)/dFdx(uv.x));
   vec2 p=(uv-vec2(.5,.53))*vec2(aspect,1.);
   vec2 fade=1.-smoothstep(vec2(.35),vec2(.5),abs(uv-.5));
   float halo=exp(-dot(p,p)*4.)*fade.x*fade.y;
   frag=vec4(vec3(.018,.025,.040)*halo,1.);return;
 }
 if(mode==1){
   // Integrate the source footprint before extracting bloom. Four bilinear taps
   // cover the 4x4 source pixels instead of selecting a single subpixel phase.
   vec2 texel=1.0/vec2(textureSize(scene,0));vec3 c=vec3(0);
   for(int y=-1;y<=1;y+=2)for(int x=-1;x<=1;x+=2)c+=texture(scene,uv+vec2(x,y)*texel).rgb*.25;
   float peak=max(c.r,max(c.g,c.b));
   // Ordinary white/ivory surfaces should stay crisp. Vivid note emitters can
   // glow sooner; warm key lighting alone must not lower the threshold.
   float saturation=(peak-min(c.r,min(c.g,c.b)))/max(peak,.00001);
   float threshold=mix(1.8,.9,smoothstep(.35,.8,saturation)),knee=threshold*.25;
   float soft=clamp(peak-threshold+knee,0.,2.*knee);
   soft=soft*soft/(4.*knee);
   c*=max(peak-threshold,soft)/max(peak,.00001);frag=vec4(c,1);return;
 }
 if(mode==2){
   vec3 c=texture(scene,uv).rgb*.227027;
   c+=(texture(scene,uv+direction*1.384615).rgb+texture(scene,uv-direction*1.384615).rgb)*.316216;
   c+=(texture(scene,uv+direction*3.230769).rgb+texture(scene,uv-direction*3.230769).rgb)*.070270;
   frag=vec4(c,1);return;
 }
 if(mode==4){
   ivec2 p=ivec2(gl_FragCoord.xy);vec3 light=texture(bloom,uv).rgb*glow,c=vec3(0.);
   if(resolvedInput==1)c=grade(texelFetch(scene,p,0).rgb+light);
   else{for(int i=0;i<samples;i++)c+=grade(texelFetch(sceneMs,p,i).rgb+light);c/=float(samples);}
   frag=vec4(c,1);return;
 }
 vec2 sampleUv=windowsOutput==1?vec2(uv.x,1.-uv.y):uv;
 vec3 c=reducePixel(sampleUv);
 if(hdrOutput==0){
   if(windowsOutput==0)c=mix(12.92*c,1.055*pow(max(c,0),vec3(1/2.4))-.055,step(vec3(.0031308),c));
   else c*=sdrWhite/80.;
 }
 frag=vec4(c,1);
}
