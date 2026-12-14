#version 330 core
layout(location=0) in vec3 position;
layout(location=1) in vec3 aBase;
layout(location=2) in vec3 aDir;
layout(location=3) in vec4 aParam;
layout(location=4) in vec2 aVib;
uniform mat4 view,projection;
uniform vec2 resolution;
uniform float time;
uniform vec4 strings[88];
out vec3 color;
out float across,core;
void main(){
 vec4 mv=view*vec4(position,1),clip=projection*mv;
 vec3 dv=mat3(view)*aDir;
 vec4 cb=projection*(mv+vec4(dv,0));float w=max(clip.w,1e-4);
 vec2 tangent=(cb.xy/max(cb.w,1e-4)-clip.xy/w)*resolution*.5;
 vec2 perpendicular=dot(tangent,tangent)>1e-8?normalize(vec2(-tangent.y,tangent.x)):vec2(1,0);
 float px=projection[1][1]*resolution.y*.5/w;
 vec4 nd=strings[int(aParam.w+.5)];float amp=nd.w*sin(PI*aParam.x);
 float width=max(.0275,amp*(.80+.20*sin(time*aVib.y+aVib.x)));
 float wob=amp*.22*sin(time*aVib.y*.5+aVib.x*1.7);
 float rest=max(.55,.0275*px),halfPx=max(rest,width*px);
 clip.xy+=perpendicular*(aParam.y*halfPx+wob*px)/(resolution*.5)*w;
 gl_Position=clip;color=aBase+nd.rgb*aParam.z;across=aParam.y;core=rest/halfPx;
}
