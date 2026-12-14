// A local authoring tool. It publishes complete revisions; the app never reads
// files under construction and release builds keep using embedded resources.
import * as fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {createHash,randomUUID} from 'node:crypto';
import {spawn} from 'node:child_process';
import {acquirePreviewLock} from './preview-lock.mjs';
import {nativeSourceHash} from './native-source-hash.mjs';
const app=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..'),repo=path.resolve(app,'../..');
const args=process.argv.slice(2),i=args.indexOf('--root');
if(i<0||!args[i+1])throw Error('Usage: node tools/live-preview.mjs --root <preview directory> [--once] [--parent-pid <pid>]');
const root=path.resolve(args[i+1]),once=args.includes('--once'),pi=args.indexOf('--parent-pid'),parent=pi<0?0:Number(args[pi+1]);
const hash=bytes=>createHash('sha256').update(bytes).digest('hex');
await fs.mkdir(root,{recursive:true});
const releaseLock=await acquirePreviewLock(root);
async function atomic(name,value){const temporary=path.join(root,name+'.'+process.pid+'.tmp');await fs.writeFile(temporary,JSON.stringify(value,null,2));await fs.rename(temporary,path.join(root,name));}
const status=(state,message)=>atomic('build-status.json',{state,message,pid:process.pid,time:new Date().toISOString()});
async function files(directory,extensions){const found=[];for(const e of await fs.readdir(directory,{withFileTypes:true})){if(['node_modules','obj','bin','artifacts','.live-preview'].includes(e.name))continue;const p=path.join(directory,e.name);if(e.isDirectory())found.push(...await files(p,extensions));else if(extensions.includes(path.extname(e.name)))found.push(p);}return found;}
async function snapshot(){const names=[...await files(path.join(app,'Runtime'),['.mjs']),...await files(path.join(repo,'arsenal/web/piano'),['.js','.mjs','.json']),path.join(repo,'arsenal/web/piano.js'),path.join(app,'tools/build-instruments.mjs'),path.join(app,'tools/bake-studio.mjs'),path.join(app,'tools/studio-integrator.mjs'),path.join(app,'Shaders/post.frag'),path.join(app,'Shaders/fullscreen.vert')].sort();const data=new Map();for(const p of names)data.set(path.relative(repo,p),await fs.readFile(p));return {data,hash:hash(Buffer.concat([...data].flatMap(([p,b])=>[Buffer.from(p+'\0'),b])))};}
const nativeHash=()=>nativeSourceHash(app);
function run(cwd,output){return new Promise((resolve,reject)=>{const child=spawn(process.execPath,['tools/build-instruments.mjs','--output-dir',output],{cwd,windowsHide:true,stdio:['ignore','pipe','pipe']});let detail='';child.stdout.on('data',b=>{detail=(detail+b).slice(-6000);});child.stderr.on('data',b=>{detail=(detail+b).slice(-6000);});const timeout=setTimeout(()=>child.kill(),90000);child.on('error',e=>{clearTimeout(timeout);reject(e);});child.on('exit',code=>{clearTimeout(timeout);code===0?resolve():reject(Error(detail||'Visual export failed: '+code));});});}
async function removeSnapshot(directory){const parent=path.resolve(root,'sources');const target=path.resolve(directory);if(path.dirname(target)!==parent||!(path.basename(target).match(/^[a-zA-Z0-9_-]+$/)))throw Error('Invalid snapshot cleanup path');await fs.rm(target,{recursive:true,force:true});}
async function pruneRevisions(){
 const parent=path.resolve(root,'revisions');
 const entries=(await fs.readdir(parent,{withFileTypes:true})).filter(e=>e.isDirectory()&&!e.isSymbolicLink()&&/^\d{13}-[0-9a-f]{8}$/.test(e.name)).sort((a,b)=>b.name.localeCompare(a.name));
 for(const entry of entries.slice(8)){
  const target=path.resolve(parent,entry.name);if(path.dirname(target)!==parent)throw Error('Invalid revision cleanup path');
  await fs.rm(target,{recursive:true,force:true});
 }
}
let seen='',nativeSeen='',restart=false,exiting=false;
process.on('SIGTERM',()=>{exiting=true;});process.on('SIGINT',()=>{exiting=true;});
try{
 while(!exiting){
  if(parent){try{process.kill(parent,0);}catch{break;}}
  try{
  const next=await snapshot(),currentNative=await nativeHash();
  if(!nativeSeen)nativeSeen=currentNative;
  else if(currentNative!==nativeSeen){nativeSeen=currentNative;restart=true;await status('restart','Native code changed — restart Live Preview to apply menu/input changes.');}
  if(next.hash!==seen){
   seen=next.hash;const revision=Date.now()+'-'+randomUUID().slice(0,8),directory=path.join(root,'sources',revision),output=path.join(root,'revisions',revision);
   await status('building','Building visual update…');
   try{
    for(const [relative,bytes]of next.data){const dest=path.join(directory,relative);await fs.mkdir(path.dirname(dest),{recursive:true});await fs.writeFile(dest,bytes);}
    const snapshotApp=path.join(directory,'apps/piano-desktop');await fs.symlink(await fs.realpath(path.join(app,'node_modules')),path.join(snapshotApp,'node_modules'),'junction');
    await run(snapshotApp,output);
    if((await snapshot()).hash!==next.hash){seen='';await status('building','New edit received — rebuilding the latest version…');}
    else{
     for(const name of ['post.frag','fullscreen.vert'])await fs.writeFile(path.join(output,name),next.data.get(path.join('apps','piano-desktop','Shaders',name)));
     const manifest={schema:1,revision,files:{}};for(const name of (await fs.readdir(output)).sort())manifest.files[name]=hash(await fs.readFile(path.join(output,name)));
     await atomic('current.json',manifest);await status(restart?'restart':'ready',restart?'Visuals ready; native code changes need a restart.':'Watching for visual edits');console.log('Published '+revision);
     await pruneRevisions().catch(e=>console.error('Old preview cleanup: '+e.message));
    }
   }catch(e){if(['ENOENT','EBUSY','EACCES','EPERM'].includes(e.code))seen='';await status('error','Build failed — keeping the last working visuals. '+e.message.slice(-1500));console.error(e.message);if(once)process.exitCode=1;}
   finally{await removeSnapshot(directory);}
  }
  }catch(e){
   // Editors can briefly remove a source during an atomic save. Retry next scan.
   seen='';console.error(e.message);
   await status('waiting','Waiting for source files — keeping the last working visuals. '+e.message.slice(-800)).catch(()=>{});
   if(once)process.exitCode=1;
  }
  if(once)break;await new Promise(resolve=>setTimeout(resolve,750));
 }
}finally{try{if(!once)await status('stopped','Visual builder stopped. Restart Live Preview to reconnect.');}finally{await releaseLock();}}
