// End-to-end authoring drill on a private source copy and MIDI-disabled profile.
import * as fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawn} from 'node:child_process';
import assert from 'node:assert/strict';
import {acquirePreviewLock} from './preview-lock.mjs';
const app=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),repo=path.resolve(app,'../..');
const args=process.argv.slice(2),option=name=>args[args.indexOf(name)+1];
if(!args.includes('--exe')||!args.includes('--root'))throw Error('Pass --exe <native test host> --root <new diagnostic directory>');
const executable=path.resolve(option('--exe')),root=path.resolve(option('--root'));
await fs.mkdir(root);const source=path.join(root,'source'),copy=path.join(source,'apps/piano-desktop'),feed=path.join(root,'feed'),profile=path.join(root,'profile');
await fs.mkdir(copy,{recursive:true});await fs.mkdir(feed);await fs.mkdir(profile);
const rows=[];const pass=(name,detail={})=>{rows.push({name,...detail});console.log('PASS '+name);};
const delay=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function read(name){try{return JSON.parse(await fs.readFile(name,'utf8'));}catch{return null;}}
async function until(test,label,timeout=30000){const start=Date.now();while(Date.now()-start<timeout){const value=await test();if(value)return value;await delay(100);}throw Error('Timed out: '+label);}
function run(exe,argv,cwd=copy){const child=spawn(exe,argv,{cwd,windowsHide:true,stdio:['ignore','pipe','pipe']});let log='';child.stdout.on('data',b=>log+=b);child.stderr.on('data',b=>log+=b);child.done=new Promise((resolve,reject)=>{child.on('error',reject);child.on('exit',code=>resolve({code,log}));});return child;}
// Stale receipts are harmless. Simultaneous acquisition must have one owner.
await fs.writeFile(path.join(feed,'builder.lock'),'99999999');
const claims=await Promise.allSettled([acquirePreviewLock(feed),acquirePreviewLock(feed)]);
assert.equal(claims.filter(c=>c.status==='fulfilled').length,1);await claims.find(c=>c.status==='fulfilled').value();
pass('OS lock permits one owner despite stale receipt');
for(const directory of ['Runtime','Shaders'])await fs.cp(path.join(app,directory),path.join(copy,directory),{recursive:true});
await fs.mkdir(path.join(copy,'tools'));for(const file of ['live-preview.mjs','native-source-hash.mjs','preview-lock.mjs','build-instruments.mjs','bake-studio.mjs','studio-integrator.mjs'])await fs.copyFile(path.join(app,'tools',file),path.join(copy,'tools',file));
for (const name of ['piano-core', 'piano-scripting', 'arsenal-engine-d3d12', 'piano-d3d12']) await fs.mkdir(path.join(source,'apps',name));
await fs.mkdir(path.join(source,'apps/arsenal-engine'));await fs.copyFile(path.join(repo,'apps/arsenal-engine/Arsenal.Engine.csproj'),path.join(source,'apps/arsenal-engine/Arsenal.Engine.csproj'));
await fs.copyFile(path.join(app,'MainWindow.cs'),path.join(copy,'MainWindow.cs'));
await fs.mkdir(path.join(source,'arsenal/web'),{recursive:true});await fs.cp(path.join(repo,'arsenal/web/piano'),path.join(source,'arsenal/web/piano'),{recursive:true});await fs.copyFile(path.join(repo,'arsenal/web/piano.js'),path.join(source,'arsenal/web/piano.js'));
await fs.symlink(path.join(app,'node_modules'),path.join(copy,'node_modules'),'junction');
const initial=await run(process.execPath,['tools/live-preview.mjs','--root',feed,'--once']).done;assert.equal(initial.code,0,initial.log);
await fs.writeFile(path.join(profile,'settings.json'),JSON.stringify({Version:1,Input:'',Output:'',Quality:'High'}));
let host,watcher;const shader=path.join(copy,'Shaders/post.frag'),original=await fs.readFile(shader,'utf8');
const manifest=()=>read(path.join(feed,'current.json')),receipt=()=>read(path.join(profile,'live-preview-status.json')),builder=()=>read(path.join(feed,'build-status.json'));
async function acceptedAfter(revision){return until(async()=>{const m=await manifest(),r=await receipt();return m&&m.revision!==revision&&r?.accepted&&r.revision===m.revision&&r.processId===host.pid?r:null;},'accepted revision');}
try{
  const first=await manifest();host=run(executable,['--smoke','--seconds','90','--size','1000x700','--quality','High','--data-dir',profile,'--live-preview',feed]);
  watcher=run(process.execPath,['tools/live-preview.mjs','--root',feed,'--parent-pid',String(host.pid)]);
  const ready=await acceptedAfter(first.revision);pass('automatic initial update',{pid:host.pid,revision:ready.revision});
  const duplicate=await run(process.execPath,['tools/live-preview.mjs','--root',feed,'--once']).done;assert.notEqual(duplicate.code,0);assert.equal((await fs.readFile(path.join(feed,'builder.lock'),'utf8')),String(watcher.pid));pass('second process cannot replace builder ownership');
  await fs.writeFile(shader,original.replace('frag=vec4(c,1);','frag=vec4(c*vec3(.3,1.,.3),1);'));
  const changed=await acceptedAfter(ready.revision);pass('saved shader applied without restarting host',{pid:host.pid,revision:changed.revision});
  await fs.writeFile(shader,'#version 330 core\nthis is invalid GLSL');
  const rejected=await until(async()=>{const r=await receipt();return r&&!r.accepted?r:null;},'rejected shader');assert.equal(rejected.revision,changed.revision);assert.equal(rejected.processId,host.pid);pass('bad shader retained last working picture');
  const broken=await manifest();await fs.writeFile(shader,original);await acceptedAfter(broken.revision);pass('corrected shader recovered automatically');
  await fs.rename(shader,shader+'.editing');await until(async()=>(await builder())?.state==='waiting','temporary missing source');assert.equal(watcher.exitCode,null);await fs.rename(shader+'.editing',shader);
  const missing=await manifest();await acceptedAfter(missing.revision);pass('editor rename/save recovered without watcher restart');
  const good=await manifest(),runtime=path.join(copy,'Runtime/themes.mjs'),runtimeText=await fs.readFile(runtime,'utf8');await fs.writeFile(runtime,'this is invalid javascript !');
  await until(async()=>(await builder())?.state==='error','failed export');assert.equal((await manifest()).revision,good.revision);await fs.writeFile(runtime,runtimeText);await acceptedAfter(good.revision);pass('failed source build preserved revision and recovered');
  await fs.appendFile(path.join(copy,'MainWindow.cs'),'\n// native reload boundary test\n');await until(async()=>(await builder())?.state==='restart','native restart notice');assert.equal(host.exitCode,null);pass('native edit reports restart without interrupting host');
  const result=await host.done;assert.equal(result.code,0,result.log);const end=await until(async()=>watcher.exitCode!==null?watcher.done:null,'watcher shutdown',5000);assert.equal(end.code,0,end.log);pass('watcher exits with preview');
  const smoke=await read(path.join(profile,'smoke/verification.json'));assert(smoke);pass('rendered native smoke receipt',{frames:smoke.frames});
  await fs.writeFile(path.join(root,'result.json'),JSON.stringify({passed:rows.length,rows,profile},null,2));
}finally{if(host&&host.exitCode===null)host.kill();if(watcher&&watcher.exitCode===null)watcher.kill();}
