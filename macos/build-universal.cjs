'use strict';
// Native macOS preparation. An ad-hoc signature is for testing, not Developer ID.
const fs=require('node:fs/promises'),path=require('node:path');
const {promisify}=require('node:util'),exec=promisify(require('node:child_process').execFile);
const layout=require('./build-paths.cjs');
async function main(){
 if(process.platform!=='darwin')throw new Error('A macOS computer or macOS CI runner is required. No files were changed.');
 const root=layout.release;
 const slice=arch=>path.join(root,'Lume Drive-darwin-'+arch,'Lume Drive.app');
 const output=layout.bundle;
 try{await fs.lstat(output);throw new Error('Universal output already exists; preserve it and use a fresh build directory.');}catch(e){if(e.code!=='ENOENT')throw e;}
 await fs.mkdir(layout.distribution);
 const moduleDir=arch=>path.join(slice(arch),'Contents','Resources','app','node_modules');
 for(const arch of ['arm64','x64'])await fs.access(path.join(moduleDir(arch),'@cifrante','darwin-'+arch,'cifrante.node'));
 // Both slices must contain the same package paths. Cifrante selects the native
 // implementation by process.arch; these two identical copies must not be lipo'd.
 for(const arch of ['arm64','x64']){
   const other=arch==='arm64'?'x64':'arm64';
   await fs.cp(path.join(moduleDir(arch),'@cifrante','darwin-'+arch),path.join(moduleDir(other),'@cifrante','darwin-'+arch),{recursive:true,force:false,errorOnExist:true});
 }
 for(const arch of ['arm64','x64'])await fs.unlink(path.join(moduleDir(arch),'.package-lock.json')).catch(e=>{if(e.code!=='ENOENT')throw e;});
 const {makeUniversalApp}=await import('@electron/universal');
 // Packages may include a complete prebuild matrix in both app bundles. Keep
 // these architecture-specific resources unchanged; the merger verifies their
 // identical bytes before skipping lipo. Distinct Electron binaries still merge.
 await makeUniversalApp({x64AppPath:slice('x64'),arm64AppPath:slice('arm64'),outAppPath:output,x64ArchFiles:'**/node_modules/{@cifrante/darwin-*/cifrante.node,*/prebuilds/**}'});
 const {sign}=await import('@electron/osx-sign');
 await sign({app:output,platform:'darwin',identity:'-',identityValidation:false,preAutoEntitlements:false,optionsForFile:()=>({hardenedRuntime:false})});
 await exec('/usr/bin/codesign',['--verify','--deep','--strict',output]);
 const binary=path.join(output,'Contents','MacOS','Lume Drive');
 const {stdout}=await exec('/usr/bin/lipo',[binary,'-archs']);
 if(!stdout.includes('arm64')||!stdout.includes('x86_64'))throw new Error('Missing Universal architecture');
 await fs.mkdir(path.join(__dirname,'evidence'),{recursive:true});
 await fs.writeFile(path.join(__dirname,'evidence','universal-build.json'),JSON.stringify({version:layout.version,architectures:stdout.trim(),platform:process.platform,minimumMacOS:'13.0',signature:'ad-hoc integrity signature; no Developer ID',publisherSigned:false,notarized:false,liveTelegramTested:false},null,2));
 await fs.copyFile(path.join(__dirname,'README-MAC.txt'),path.join(layout.distribution,'README-MAC.txt'));
 // Electron Packager leaves runtime licenses beside its thin app outputs.
 // Retain the publisher's exact runtime notices in the Universal distribution.
 const electronDist=path.join(path.dirname(require.resolve('electron/package.json')),'dist');
 await fs.copyFile(path.join(electronDist,'LICENSE'),path.join(layout.distribution,'LICENSE-Electron.txt'));
 await fs.copyFile(path.join(electronDist,'LICENSES.chromium.html'),path.join(layout.distribution,'LICENSES.chromium.html'));
 const zip=layout.archive;
 try{await fs.lstat(zip);throw new Error('Archive already exists');}catch(e){if(e.code!=='ENOENT')throw e;}
 await exec('/usr/bin/ditto',['-c','-k','--sequesterRsrc','--keepParent',layout.distribution,zip]);
 const {stdout:checksum}=await exec('/usr/bin/shasum',['-a','256',zip]);
 await fs.writeFile(zip+'.sha256',checksum.trim().split(/\s+/)[0]+'  '+path.basename(zip)+'\n');
 console.log('Universal distribution created. Native verification must pass before distributing.');
}
main().catch(e=>{console.error(e.message);process.exitCode=1;});
