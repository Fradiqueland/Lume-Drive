'use strict';
const fs=require('node:fs/promises'),path=require('node:path'),{createWriteStream}=require('node:fs'),{pipeline}=require('node:stream/promises'),{Transform}=require('node:stream');
const {atomic,id,check,hash,noLinks,MAX_SIZE}=require('./store.cjs');
const LIMIT=2*1024**3;
async function create(store,destination){
 check(!store.inside(destination),'Choose a destination outside application data');
 const files=store.data.Items.filter(x=>x.Kind==='file');check(files.reduce((n,x)=>n+x.Size,0)<=LIMIT,'Backup limit is 2 GiB');
 const sources=new Map();for(const x of files){check(x.Size<=MAX_SIZE,'Backup file limit is 512 MiB');sources.set(x.Id,await store.source(x));check(path.resolve(destination)!==path.resolve(sources.get(x.Id)),'Cannot replace an original file');}
 const manifest={format:'LUME_MAC_BACKUP_V1',catalog:structuredClone(store.data),settings:store.settings};
 for(const x of manifest.catalog.Items){delete x.SourcePath;if(x.Kind==='file')x.BlobName=x.Id+'.bin';}
 const temp=destination+'.'+id()+'.tmp';
 try{const {ZipArchive}=await import('archiver');const zip=new ZipArchive({zlib:{level:6}});const done=pipeline(zip,createWriteStream(temp,{flags:'wx',mode:0o600}));zip.append(JSON.stringify(manifest),{name:'manifest.json'});for(const x of files)zip.file(sources.get(x.Id),{name:'files/'+x.Id+'.bin'});await Promise.all([zip.finalize(),done]);
 // Verify the bytes in the finished archive before replacing any prior backup.
 const inspection=await unpack(store,temp);await cleanup(inspection.stage,inspection.names);await fs.rename(temp,destination);
 }finally{await fs.unlink(temp).catch(e=>{if(e.code!=='ENOENT')throw e;});}
}
async function cleanup(stage,names){for(const name of names)await fs.unlink(path.join(stage,name)).catch(e=>{if(e.code!=='ENOENT')throw e;});await fs.rmdir(stage);}
async function unpack(store,source){
 check((await noLinks(source)).size<=LIMIT+32*1024**2,'Backup is too large');
 const stage=path.join(store.root,'backup-'+id());await fs.mkdir(stage,{mode:0o700});const names=[];
 try{const zip=await new Promise((resolve,reject)=>require('yauzl').open(source,{lazyEntries:true,autoClose:true},(e,z)=>e?reject(e):resolve(z)));let total=0,count=0,manifest=null;const seen=new Set();
 await new Promise((resolve,reject)=>{let failed=false;const fail=e=>{if(failed)return;failed=true;zip.close();reject(e);};zip.on('error',fail);zip.on('end',resolve);zip.on('entry',entry=>{(async()=>{
 check(++count<=10001&&!seen.has(entry.fileName),'Duplicate or excessive ZIP entries');seen.add(entry.fileName);
 check(entry.fileName==='manifest.json'||/^files\/[a-f0-9]{32}\.bin$/.test(entry.fileName),'Invalid backup entry');check(((entry.externalFileAttributes>>>16)&0xf000)!==0xa000,'Links are not permitted');check(!(entry.generalPurposeBitFlag&1),'Encrypted ZIP is unsupported');
 total+=entry.uncompressedSize;check(total<=LIMIT+16*1024**2&&entry.uncompressedSize<=(entry.fileName==='manifest.json'?16*1024**2:MAX_SIZE),'Backup exceeds limits');
 const stream=await new Promise((r,j)=>zip.openReadStream(entry,(e,s)=>e?j(e):r(s)));let bytes=0;const bound=new Transform({transform(chunk,_encoding,cb){bytes+=chunk.length;cb(bytes>entry.uncompressedSize?new Error('Invalid entry size'):null,chunk);}});
 const name=entry.fileName==='manifest.json'?'manifest.json':entry.fileName.slice(6);names.push(name);await pipeline(stream,bound,createWriteStream(path.join(stage,name),{flags:'wx',mode:0o600}));check(bytes===entry.uncompressedSize,'Truncated entry');if(name==='manifest.json')manifest=JSON.parse(await fs.readFile(path.join(stage,name),'utf8'));if(!failed)zip.readEntry();
 })().catch(fail);});zip.readEntry();});
 check(manifest?.format==='LUME_MAC_BACKUP_V1','Not a Lume Drive Mac backup');store.validate(manifest.catalog);const files=manifest.catalog.Items.filter(x=>x.Kind==='file');check(seen.size===files.length+1,'Unexpected backup files');for(const x of files){check(x.SourcePath==null&&x.BlobName===x.Id+'.bin'&&seen.has('files/'+x.BlobName),'Invalid backup reference');const p=path.join(stage,x.BlobName);check((await fs.stat(p)).size===x.Size&&await hash(p)===x.Sha256,'Backup checksum mismatch');}return {stage,names,manifest};
 }catch(e){await cleanup(stage,names);throw e;}
}
async function restore(store,source){
 const {stage,names,manifest}=await unpack(store,source);const added=[];const previous=structuredClone(store.data);let saved=false;
 try{check(store.data.Items.length+manifest.catalog.Items.length+1<=10000,'Library limit reached');const root=store.item(store.unique('Restored backup',null),'folder',null),map=new Map(manifest.catalog.Items.map(x=>[x.Id,id()]));const items=manifest.catalog.Items.map(x=>({...x,Id:map.get(x.Id),ParentId:x.ParentId?map.get(x.ParentId):root.Id,...(x.TrashRootId?{TrashRootId:map.get(x.TrashRootId)}:{})}));for(const x of items.filter(x=>x.Kind==='file')){const old=x.BlobName;x.BlobName=x.Id+'.bin';const dest=path.join(store.root,'blobs',x.BlobName);await fs.copyFile(path.join(stage,old),dest,require('node:fs').constants.COPYFILE_EXCL);added.push(dest);}store.data.Items.push(root,...items);await store.save();saved=true;return items.length;
 }finally{if(!saved){store.data=previous;for(const p of added)await fs.unlink(p);}await cleanup(stage,names);}
}
module.exports={create,restore};
