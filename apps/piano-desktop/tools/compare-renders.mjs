// Compare exact output pixels from --render-matrix; no rescaling or alignment.
import {createCanvas,loadImage} from '@napi-rs/canvas';
import {readdir,writeFile} from 'node:fs/promises';
import {join} from 'node:path';
async function pixels(path){const image=await loadImage(path),canvas=createCanvas(image.width,image.height),ctx=canvas.getContext('2d');ctx.drawImage(image,0,0);return ctx.getImageData(0,0,image.width,image.height);}
for(const dir of process.argv.slice(2)){
 const rows=[];
 for(const name of (await readdir(dir)).filter(n=>n.endsWith('-Reference.png'))){
   const ref=await pixels(join(dir,name)),high=await pixels(join(dir,name.replace('-Reference','-High'))),ultra=await pixels(join(dir,name.replace('-Reference','-Ultra')));
   let highSquared=0,ultraSquared=0,highEdge=0,ultraEdge=0,edges=0,lightRef=0,lightUltra=0;
   for(let y=1;y<ref.height-1;y++)for(let x=1;x<ref.width-1;x++){
     const i=(y*ref.width+x)*4;let gradient=0;
     for(let c=0;c<3;c++)gradient=Math.max(gradient,Math.abs(ref.data[i+c-4]-ref.data[i+c+4]),Math.abs(ref.data[i+c-ref.width*4]-ref.data[i+c+ref.width*4]));
     for(let c=0;c<3;c++){const a=high.data[i+c]-ref.data[i+c],b=ultra.data[i+c]-ref.data[i+c];highSquared+=a*a;ultraSquared+=b*b;lightRef+=ref.data[i+c];lightUltra+=ultra.data[i+c];if(gradient>20){highEdge+=Math.abs(a);ultraEdge+=Math.abs(b);edges++;}}
   }
   const n=(ref.width-2)*(ref.height-2)*3;rows.push({image:name,width:ref.width,height:ref.height,highRmse:Math.sqrt(highSquared/n),ultraRmse:Math.sqrt(ultraSquared/n),highEdgeError:highEdge/Math.max(1,edges),ultraEdgeError:ultraEdge/Math.max(1,edges),brightnessDifferencePercent:100*(lightUltra-lightRef)/Math.max(1,lightRef)});
 }
 await writeFile(join(dir,'comparison.json'),JSON.stringify({method:'8-bit SDR pixels; exact grid; 2x Reference; edge mask is reference central difference >20',rows},null,2));
 console.log(JSON.stringify({dir,comparisons:rows.length,ultraCloser:rows.filter(r=>r.ultraRmse<r.highRmse).length,maxBrightnessDifferencePercent:Math.max(...rows.map(r=>Math.abs(r.brightnessDifferencePercent))),rows}));
}
