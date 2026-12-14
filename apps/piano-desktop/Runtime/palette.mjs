// Authored in OKLCH, then stored in the renderer's linear-sRGB working space.
// Cache the hue-specific gamut search; performance frames only copy three floats.
const mod=(x,n)=>(x%n+n)%n;
function rgb(L,C,h){const a=C*Math.cos(h*Math.PI/180),b=C*Math.sin(h*Math.PI/180);
 const l=(L+.3963377774*a+.2158037573*b)**3,m=(L-.1055613458*a-.0638541728*b)**3,s=(L-.0894841775*a-1.291485548*b)**3;
 return [4.0767416621*l-3.3077115913*m+.2309699292*s,-1.2684380046*l+2.6097574011*m-.3413193965*s,-.0041960863*l-.7034186147*m+1.707614701*s];}
function maxChroma(L,h){let lo=0,hi=.4;for(let i=0;i<24;i++){const c=(lo+hi)/2,v=rgb(L,c,h);if(v.every(x=>x>=-.0001&&x<=1.0001))lo=c;else hi=c;}return lo;}
const luma=c=>c[0]*.2126+c[1]*.7152+c[2]*.0722;
function makePalette(name){const colors=Array.from({length:12},(_,pc)=>{
 const h=name==='Aurora'?173+pc*9:name==='Ember'?5+pc*4.5:mod(200+30*mod(pc*7,12),360);
 let cusp=.72,best=0;for(let L=.3;L<=.98;L+=.01){const C=maxChroma(L,h);if(C>best){best=C;cusp=L;}}
 const L=.72+(cusp-.72)*.75;return rgb(L,maxChroma(L,h)*.95,h).map(x=>Math.max(0,x));
 });const mean=Math.exp(colors.reduce((s,c)=>s+Math.log(luma(c)),0)/12);
 return Object.freeze(colors.map(c=>Object.freeze(c.map(x=>x*(mean/luma(c))**.65))));}
const palettes=Object.freeze(Object.fromEntries(['Prism','Aurora','Ember'].map(name=>[name,makePalette(name)])));
export function noteRgb(midi,palette='Prism'){return (palettes[palette]??palettes.Prism)[mod(midi,12)];}
export function noteColor(midi,velocity,target,palette='Prism'){const c=noteRgb(midi,palette);return target.setRGB(c[0],c[1],c[2]);}
