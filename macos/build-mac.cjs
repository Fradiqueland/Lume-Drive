'use strict';
const fs=require('node:fs/promises'),path=require('node:path'),{spawn}=require('node:child_process');
const metadata=require('./package.json');
const layout=require('./build-paths.cjs');

async function run(command,args,cwd){
 await new Promise((resolve,reject)=>{
  const child=spawn(command,args,{cwd,stdio:'inherit',windowsHide:true});
  child.on('error',reject);
  child.on('exit',code=>code===0?resolve():reject(new Error('Build step failed: '+code)));
 });
}
async function npm(args,cwd){
 await run(process.platform==='win32'?'cmd.exe':'npm',process.platform==='win32'?['/d','/s','/c','npm '+args.join(' ')]:args,cwd);
}
async function main(){
 const stage=path.join(__dirname,'staging');
 await fs.mkdir(stage);
 const resources=['main.cjs','preload.cjs','store.cjs','backup.cjs','bridge.cjs','worker.cjs','translations.tsv','package.json','package-lock.json','telegram','ui','app-registration.json'];
 for(const name of resources)await fs.cp(path.join(__dirname,name),path.join(stage,name),{recursive:true,errorOnExist:true,force:false});
 await npm(['ci','--omit=dev','--ignore-scripts','--no-audit','--no-fund'],stage);
 const {packager}=await import('@electron/packager');
 const outputs=await packager({
  dir:stage,name:metadata.productName,icon:path.join(__dirname,'lume.icns'),
  platform:'darwin',arch:['arm64','x64'],electronVersion:metadata.devDependencies.electron,
  appBundleId:'net.antoniofradique.lumedrive',appVersion:metadata.version,buildVersion:metadata.version,
  asar:false,osxSign:false,prune:false,out:layout.release,overwrite:false,
  extendInfo:{LSMinimumSystemVersion:'13.0',LSApplicationCategoryType:'public.app-category.productivity',NSHumanReadableCopyright:'Created by Antonio Fradique - AntonioFradique.net'}
 });
 for(const output of outputs){
  const target=path.join(output,'Lume Drive.app','Contents','Resources','app');
  const arch=output.endsWith('arm64')?'arm64':'x64';
  await fs.copyFile(path.join(__dirname,'package-lock.json'),path.join(target,'package-lock.json'));
  await npm(['ci','--omit=dev','--ignore-scripts','--no-bin-links','--no-audit','--no-fund','--os=darwin','--cpu='+arch],target);
 }
 console.log(JSON.stringify(outputs));
}
main().catch(error=>{console.error(error.message);process.exitCode=1;});
