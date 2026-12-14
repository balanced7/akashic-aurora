import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import * as T from 'three';
import {studioSource,normalize,cubeDirection,dot} from '../Runtime/studio-rig.mjs';
import {studioKernel,integrateStudio} from './studio-integrator.mjs';
import {studioProbe} from '../Runtime/studio-probe.mjs';
import {sourceHash,bakeInputs,levels,width,height} from '../Runtime/studio-probe-data.mjs';
assert.equal(sourceHash,createHash('sha256').update(Buffer.concat(await Promise.all(bakeInputs.map(p=>readFile(new URL('../'+p,import.meta.url)))))).digest('hex'));
const texture=studioProbe(T),data=Array.from(texture.image.data,T.DataUtils.fromHalfFloat);
assert.equal(data.length,width*height*4);assert.ok(data.every(x=>Number.isFinite(x)&&x>=0));assert.equal(texture.generateMipmaps,false);
const constant=[.25,1,4];let furnaceCases=0;
for(const n of [[1,0,0],[0,1,0],[0,0,1],normalize([1,2,3])])for(let level=0;level<8;level++){
 const result=integrateStudio(n,studioKernel(level/6,level===7),()=>constant);
 result.forEach((v,k)=>assert.ok(Math.abs(v-constant[k]*(level===7?Math.PI:1))<1e-10));furnaceCases++;
}
// Evaluate the actual decoded atlas, including bilinear gutters, independently
// from the GPU sampler. Every source-map texel must point at the authored source.
let texelCases=0;
for(let face=0;face<6;face++)for(let y=1;y<=128;y+=7)for(let x=1;x<=128;x+=7){
 const expected=studioSource(cubeDirection(face,(x-1)/127*2-1,(y-1)/127*2-1));
 const offset=(y*width+face*130+x)*4;
 expected.forEach((v,k)=>assert.ok(Math.abs(data[offset+k]-v)<=Math.max(.00002,v*.001)));texelCases++;
}
function lookup(d,level){
 const a=d.map(Math.abs);let face,u,v;
 if(a[0]>=a[1]&&a[0]>=a[2]){face=d[0]>0?0:1;u=(d[0]>0?-d[2]:d[2])/a[0];v=d[1]/a[0];}
 else if(a[1]>=a[2]){face=d[1]>0?2:3;u=d[0]/a[1];v=(d[1]>0?-d[2]:d[2])/a[1];}
 else{face=d[2]>0?4:5;u=(d[2]>0?d[0]:-d[0])/a[2];v=d[1]/a[2];}
 const {size,row}=levels[level],x=face*(size+2)+1+(u*.5+.5)*(size-1),y=row+1+(v*.5+.5)*(size-1),ix=Math.floor(x),iy=Math.floor(y),tx=x-ix,ty=y-iy;
 return [0,1,2].map(k=>{const at=(dx,dy)=>data[((iy+dy)*width+ix+dx)*4+k];return (at(0,0)*(1-tx)+at(1,0)*tx)*(1-ty)+(at(0,1)*(1-tx)+at(1,1)*tx)*ty;});
}
// Independent equal-area spherical integration, rather than the bake's cosine
// importance samples. Catches an omitted or doubled PI and mismatched directions.
let maxIrradianceError=0;
for(const n of [[0,1,0],[0,-1,0],[1,0,0],[0,0,1],normalize([1,2,3])]){
 const sum=[0,0,0],count=65536;
 for(let i=0;i<count;i++){const y=1-2*(i+.5)/count,a=i*2.399963229728653,r=Math.sqrt(1-y*y),d=[Math.cos(a)*r,y,Math.sin(a)*r],w=Math.max(0,dot(n,d))*4*Math.PI/count,c=studioSource(d);for(let k=0;k<3;k++)sum[k]+=c[k]*w;}
 const actual=lookup(n,7);actual.forEach((v,k)=>{const error=Math.abs(v-sum[k])/Math.max(.05,sum[k]);maxIrradianceError=Math.max(maxIrradianceError,error);assert.ok(error<.025,`Irradiance direction mismatch: ${n}, ${k}, ${v}/${sum[k]}`);});
}
let maxSeam=0,seamLocation;
for(let level=0;level<8;level++)for(let a=0;a<3;a++)for(let b=a+1;b<3;b++)for(const sa of [-1,1])for(const sb of [-1,1])for(const rest of Array.from({length:129},(_,i)=>-1+i/64)){
 const c=3-a-b,d=[rest,rest,rest];d[a]=sa;d[b]=sb;d[c]=rest;
 const left=[...d],right=[...d];left[a]*=1.00001;right[b]*=1.00001;
 const l=lookup(left,level),r=lookup(right,level);l.forEach((v,k)=>{const error=Math.abs(v-r[k]);if(error>maxSeam){maxSeam=error;seamLocation={level,d,k,l:l[k],r:r[k]};}});
}
assert.ok(maxSeam<.002,`Atlas face seam ${maxSeam} at ${JSON.stringify(seamLocation)}`);
assert.ok(studioSource(normalize([.389,.174,-.905])).reduce((a,b)=>a+b,0)<.05,'Frontal black-key reflection direction must stay flagged dark');
console.log(JSON.stringify({furnaceCases,sourceTexels:texelCases,maxIrradianceRelativeError:maxIrradianceError,maxSeam,atlas:{width,height,bytes:texture.image.data.byteLength}},null,2));
