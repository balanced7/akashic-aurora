// Height and analytic gradient, shared by the receiver and refracted light sheet.
// Every time coefficient is an integer hundredth, preserving the host's 200*pi wrap.
export const waterMath=`
vec3 opticalWater(vec2 p,float t,float morph,float warp){
  vec2 k0=vec2(1.17,.31),k1=vec2(-.54,1.39),k2=vec2(.73,1.03),k3=vec2(2.05,-.83);
  vec4 a=vec4(dot(p,k0)+t*.23,dot(p,k1)-t*.17,dot(p,k2)+t*.11,dot(p,k3)-t*.19);
  // Time-only amplitude envelopes preserve the analytic spatial gradient.
  // The changing interference deforms the shared pool without a texture scroll.
  vec4 breathing=.82+.18*sin(t*vec4(.07,.11,.13,.09)+vec4(0.,1.7,3.1,4.8));
  vec4 amp=vec4(.29,.22,.16,.075)*mix(.65,1.35,morph)*breathing; amp.zw*=.45+warp*.55;
  vec4 s=sin(a)*amp,c=cos(a)*amp;
  return vec3(dot(s,vec4(1.)),k0*c.x+k1*c.y+k2*c.z+k3*c.w);
}
`;
