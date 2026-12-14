import {encoded,width,height} from './studio-probe-data.mjs';
let texture;
export function studioProbe(T){
 if(texture)return texture;
 // V8 has no browser atob or Node Buffer. Decode the offline little-endian FP16.
 const alphabet='ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/',data=new Uint16Array(width*height*4);
 let bits=0,value=0,byte=0;
 for(const c of encoded){if(c==='=')break;value=(value<<6)|alphabet.indexOf(c);bits+=6;if(bits>=8){bits-=8;const b=(value>>>bits)&255;data[byte>>1]|=b<<((byte&1)*8);byte++;}}
 texture=new T.DataTexture(data,width,height,T.RGBAFormat,T.HalfFloatType);
 texture.minFilter=T.LinearFilter;texture.magFilter=T.LinearFilter;texture.generateMipmaps=false;texture.flipY=false;texture.needsUpdate=true;
 return texture;
}
