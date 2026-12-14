import {readFile} from 'node:fs/promises';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import * as modlib from '../../../arsenal/web/glsl/modlib.js';
import {createBenchCodegen} from '../../../scripts/vfx-codegen.js';
const catalog=JSON.parse(await readFile(new URL('../Assets/vfx-catalog.json',import.meta.url),'utf8'));
const sandbox={};vm.createContext(sandbox);vm.runInContext(await readFile(new URL('../Assets/vfx-studio.js',import.meta.url),'utf8'),sandbox);
const oracle=createBenchCodegen(modlib,catalog.chunks,{strict:true});let checks=0;
for(const chunk of catalog.chunks.filter(c=>c.kind!=='helper')){assert.equal(sandbox.vfxCompile(JSON.stringify({thumb:chunk.name})),oracle.thumb(chunk));checks++;}
for(const c of Object.values(catalog.compositions)){assert.equal(sandbox.vfxCompile(JSON.stringify(c)),oracle.chain(c.source,c.chain));checks++;}
for(const graph of Object.values(catalog.graphs)){assert.equal(sandbox.vfxCompile(JSON.stringify({graph})),oracle.graph(graph).src);checks++;}
for(const q of [{source:'absent'}, {source:'plasma-field',chain:['absent']}, {source:'plasma-field',chain:['add-blend']}, {source:'plasma-field',chain:['tile']}, {thumb:'absent'}, {graph:{nodes:[],edges:[]}}]){assert.throws(()=>sandbox.vfxCompile(JSON.stringify(q)));checks++;}
assert.throws(()=>sandbox.vfxCompile(JSON.stringify({graph:{nodes:[{id:'same',chunk:'plasma-field'},{id:'same',chunk:'__out'}],edges:[]}})),/Duplicate graph node/);checks++;
console.log(`${checks} native VFX compiler checks passed; output matches the original Bench composer byte for byte.`);
