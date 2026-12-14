import {createCanvas} from '@napi-rs/canvas';
import {writeFile,mkdir} from 'node:fs/promises';
const c=createCanvas(256,256),g=c.getContext('2d');
g.fillStyle='#0e1626';g.beginPath();g.roundRect(0,0,256,256,48);g.fill();
const bars=[[38,69,24,85,'#68d9cc'],[69,43,24,111,'#7bbef0'],[100,25,24,129,'#ada3eb'],[131,51,24,103,'#dda9d6'],[162,80,24,74,'#f1c384'],[193,107,24,47,'#7cd8bd']];
for(const [x,y,w,h,color] of bars){g.fillStyle=color;g.beginPath();g.roundRect(x,y,w,h,5);g.fill();}
for(let i=0;i<7;i++){g.fillStyle='#e8ecf1';g.beginPath();g.roundRect(24+i*30,163,27,66,4);g.fill();}
for(const i of [0,1,3,4,5]){g.fillStyle='#0e1626';g.beginPath();g.roundRect(45+i*30,160,17,43,3);g.fill();}
const png=c.toBuffer('image/png'),header=Buffer.alloc(22);
header.writeUInt16LE(1,2);header.writeUInt16LE(1,4);header.writeUInt16LE(1,10);header.writeUInt16LE(32,12);header.writeUInt32LE(png.length,14);header.writeUInt32LE(22,18);
await mkdir(new URL('../Assets/',import.meta.url),{recursive:true});
await writeFile(new URL('../Assets/piano.ico',import.meta.url),Buffer.concat([header,png]));
