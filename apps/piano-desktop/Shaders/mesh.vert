#version 330 core
layout(location=0) in vec3 position;
layout(location=1) in vec3 normal;
layout(location=2) in float tip;
layout(location=3) in mat4 model;
layout(location=7) in float noteIndex;
layout(location=8) in vec2 texcoord;
uniform mat4 view, projection;
uniform vec4 motion[88]; // string level, key dip, hammer angle, damper lift
uniform vec4 colors[88]; // RGB, hammer flash
uniform int kind;
uniform float pedal;
out vec3 world, norm, emission;
out vec2 texUV;
mat3 rx(float a){float c=cos(a),s=sin(a);return mat3(1,0,0,0,c,s,0,-s,c);}
void main(){
 int i=int(noteIndex+.5);vec3 p=position,n=normal;vec4 m=motion[i];
 if(kind==2||kind==3){p=rx(m.z)*p;n=rx(m.z)*n;}
 if(kind==5&&gl_InstanceID==2){p=rx(-.11*pedal)*p;n=rx(-.11*pedal)*n;}
 vec3 w=(model*vec4(p,1)).xyz;n=mat3(model)*n;
 if(kind==1){vec3 pivot=vec3(model[3].x,0,-9.1);w=pivot+rx(-.045*m.y)*(w-pivot);n=rx(-.045*m.y)*n;}
 if(kind==4)w.y+=.5*m.w;
 emission=vec3(0);
 if(kind==3)emission=colors[i].rgb*colors[i].a*tip;
 if(kind==1)emission=colors[i].rgb*m.x*.38;
 world=w;norm=n;texUV=texcoord;gl_Position=projection*view*vec4(w,1);
}
