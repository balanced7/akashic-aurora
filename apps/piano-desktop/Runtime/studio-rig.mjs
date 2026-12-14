// Finite angular source cards, authored in world space. RGB stores three light
// groups (warm key, neutral fill, cool rim), not display-encoded color. The same
// source function is convolved for diffuse irradiance and GGX specular radiance.
export const sources=[
 {name:'Key silk',direction:[-.45,.85,.28],width:.72,height:.38,power:8,group:0},
 {name:'Front bounce',direction:[.15,.42,1],width:1.1,height:.55,power:.8,group:1},
 {name:'Ceiling bounce',direction:[0,1,.15],width:1,height:.8,power:.55,group:1},
 {name:'Left return',direction:[-1,.3,-.1],width:.5,height:.7,power:.65,group:0},
 {name:'Edge strip',direction:[.9,.45,-.6],width:.14,height:.65,power:3.4,group:2},
];
export const normalize=v=>{const n=Math.hypot(...v);return v.map(x=>x/n);};
export const cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
export const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
const cards=sources.map(s=>{const n=normalize(s.direction),x=normalize(cross(Math.abs(n[1])>.99?[0,0,1]:[0,1,0],n));return {...s,n,x,y:cross(n,x)};});
const edge=x=>{const t=Math.max(0,Math.min(1,(1-x)/.15));return t*t*(3-2*t);};
export function studioSource(d){
 const value=[0,.018,0];
 for(const s of cards){const z=dot(d,s.n);if(z<=0)continue;
  const u=Math.abs(dot(d,s.x)/(z*s.width)),v=Math.abs(dot(d,s.y)/(z*s.height));
  value[s.group]+=s.power*edge(u)*edge(v);
 }
 return value;
}
export function cubeDirection(face,u,v){return normalize([[1,v,-u],[-1,v,u],[u,1,-v],[u,-1,v],[u,v,1],[-u,v,-1]][face]);}
