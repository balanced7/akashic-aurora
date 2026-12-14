#version 330 core
in vec3 color;
in float across,core;
out vec4 frag;
void main(){
 float d=min(abs(across),1),dens=min(inversesqrt(max(1-d*d,.001)),3)*.69;
 float blur=dens*pow(core,.45)*(1-smoothstep(.86,1,d));
 float solid=1-smoothstep(.72,1,d);
 frag=vec4(color,clamp(mix(solid,blur,smoothstep(0,.55,1-core)),0,1));
}
