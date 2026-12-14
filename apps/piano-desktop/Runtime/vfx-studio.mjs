import './vfx-host.mjs';
import * as modlib from '../../../arsenal/web/glsl/modlib.js';
import {createBenchCodegen} from '../../../scripts/vfx-codegen.js';
import catalog from '../Assets/vfx-catalog.json';
const gen=createBenchCodegen(modlib,catalog.chunks,{strict:true});
globalThis.vfxCatalog=()=>JSON.stringify(catalog);
globalThis.vfxCompile=(json)=>{
 const q=JSON.parse(json);let src;
 if(q.graph){
  const {nodes,edges}=q.graph;
  if(!Array.isArray(nodes)||!Array.isArray(edges)||nodes.length>64||edges.length>128)throw Error('Graph needs at most 64 nodes and 128 edges');
  if(new Set(nodes.map(n=>n.id)).size!==nodes.length)throw Error('Duplicate graph node');
  for(const n of nodes)if(n.chunk!=='__out'&&!catalog.chunks.some(c=>c.name===n.chunk&&c.kind!=='helper'))throw Error('Unknown graph block: '+n.chunk);
  for(const e of edges)if(!nodes.some(n=>n.id===e.from)||!nodes.some(n=>n.id===e.to))throw Error('Graph edge has a missing node');
  const g=gen.graph(q.graph);if(g.err)throw Error(g.err);src=g.src;
 }
 else if(q.thumb){const c=catalog.chunks.find(c=>c.name===q.thumb);if(!c||c.kind==='helper')throw Error('Unknown technique');src=gen.thumb(c);}
 else{
  if(!catalog.chunks.some(c=>c.name===q.source&&c.kind==='source'))throw Error('Choose a source');
  if(q.chain&&(!Array.isArray(q.chain)||q.chain.length>32))throw Error('Chain needs at most 32 modifiers');
  for(const id of q.chain??[])if(!catalog.chunks.some(c=>c.name===id&&c.kind==='modifier'))throw Error('Chains accept modifiers only: '+id);
  src=gen.chain(q.source,q.chain??[]);
 }
 return typeof src==='string'?src:JSON.stringify(src);
};
