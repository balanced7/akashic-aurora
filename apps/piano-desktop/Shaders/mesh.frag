#version 330 core
in vec3 world,norm,emission;
in vec2 texUV;
out vec4 frag;
uniform vec3 eye,baseColor;
uniform float roughness,metalness;
uniform int glass,wood,kind;
uniform sampler2D opaqueScene,albedo;
uniform vec2 resolution;
const float PI=3.14159265;
vec3 brdf(vec3 n,vec3 v,vec3 l,vec3 light,vec3 color){
 vec3 h=normalize(v+l);float nv=max(dot(n,v),.001),nl=max(dot(n,l),0),nh=max(dot(n,h),0),vh=max(dot(v,h),0);
 float a=max(.045,roughness*roughness),a2=a*a,d=a2/(PI*pow(nh*nh*(a2-1)+1,2));
 float k=pow(roughness+1,2)/8;float g=nv/(nv*(1-k)+k)*nl/(nl*(1-k)+k);
 vec3 f0=mix(vec3(.04),color,metalness),f=f0+(1-f0)*pow(1-vh,5);
 return ((1-f)*(1-metalness)*color/PI+d*g*f/max(.004,4*nv*nl))*light*nl;
}
void main(){
 vec3 n=normalize(norm);if(!gl_FrontFacing)n=-n;
 vec3 v=normalize(eye-world),c=baseColor;
 if(wood==1)c*=texture(albedo,texUV).rgb;
 if(kind==6){
   float r=length(world.xz/vec2(65,95));
   float shadow=1-.62*exp(-dot((world.xz-vec2(0,-22))/vec2(36,46),(world.xz-vec2(0,-22))/vec2(36,46)));
   c=vec3(.012,.019,.031)*shadow;
   float ring=exp(-pow((r-1.15)*95,2))*.008;
   frag=vec4(c+vec3(.2,.52,.7)*ring,1);return;
 }
 if(glass==1){
   float fres=pow(1-max(dot(n,v),0),5.5);
   vec2 uv=gl_FragCoord.xy/resolution;
   vec2 off=n.xy*(.0015+.0035*fres);
   vec3 transmission=texture(opaqueScene,clamp(uv+off,vec2(.001),vec2(.999))).rgb;
   float softbox=pow(max(dot(reflect(-v,n),normalize(vec3(-.6,.75,.4))),0),65);
   vec3 reflection=vec3(.60,.77,.96)*(.035+.42*softbox);
   frag=vec4(transmission*vec3(.977,.987,.997)*(1-fres*.23)+reflection*fres+vec3(.45,.68,.94)*fres*.16,1);return;
 }
 vec3 color=c*(.16+.13*max(n.y,0));
 color+=brdf(n,v,normalize(vec3(-.45,.9,.55)),vec3(2.8,2.9,3.3),c);
 color+=brdf(n,v,normalize(vec3(.7,.5,-.5)),vec3(1.5,1.65,2.1),c);
 color+=brdf(n,v,normalize(vec3(-.4,.2,-.7)),vec3(.7,.5,.3),c);
 frag=vec4(color+emission,1);
}
