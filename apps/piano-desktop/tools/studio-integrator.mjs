import {studioSource,cross,normalize} from '../Runtime/studio-rig.mjs';
function radical(i){i=((i>>>16)|(i<<16))>>>0;i=(((i&0x55555555)<<1)|((i&0xaaaaaaaa)>>>1))>>>0;i=(((i&0x33333333)<<2)|((i&0xcccccccc)>>>2))>>>0;i=(((i&0x0f0f0f0f)<<4)|((i&0xf0f0f0f0)>>>4))>>>0;i=(((i&0x00ff00ff)<<8)|((i&0xff00ff00)>>>8))>>>0;return i/4294967296;}
export function studioKernel(roughness,irradiance=false,samples=1024){
 const alpha=roughness*roughness,result=[];
 for(let i=0;i<samples;i++){
  const u=(i+.5)/samples,phi=2*Math.PI*radical(i);
  if(irradiance){const sin=Math.sqrt(u);result.push([sin*Math.cos(phi),sin*Math.sin(phi),Math.sqrt(1-u),Math.PI,1]);}
  else {const c=Math.sqrt((1-u)/(1+(alpha*alpha-1)*u)),s=Math.sqrt(1-c*c),z=2*c*c-1;if(z>0)result.push([2*c*s*Math.cos(phi),2*c*s*Math.sin(phi),z,z,z]);}
 }
 return result;
}
export function integrateStudio(n,kernel,source=studioSource){
 const t=normalize(cross(Math.abs(n[2])<.99?[0,0,1]:[1,0,0],n)),b=cross(n,t),value=[0,0,0];let weight=0;
 for(const [kx,ky,kz,w,normalization]of kernel){const l=[t[0]*kx+b[0]*ky+n[0]*kz,t[1]*kx+b[1]*ky+n[1]*kz,t[2]*kx+b[2]*ky+n[2]*kz],c=source(l);for(let k=0;k<3;k++)value[k]+=c[k]*w;weight+=normalization;}
 return value.map(v=>v/weight);
}
