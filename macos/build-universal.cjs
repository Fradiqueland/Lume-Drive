'use strict';
// Native macOS preparation. An ad-hoc signature is for testing, not Developer ID.
const fs=require('node:fs/promises'),path=require('node:path');
const {promisify}=require('node:util'),exec=promisify(require('node:child_process').execFile);
async function main(){
 if(process.platform!=='darwin')throw new Error('A macOS computer or macOS CI runner is required. No files were changed.');
 const root=path.join(__dirname,'release');
 const slice=arch=>path.join(root,'Lume Drive-darwin-'+arch,'Lume Drive.app');
 const output=path.join(root,'Lume Drive-universal.app');
 try{await fs.lstat(output);throw new Error('Universal output already exists; preserve it and use a fresh build directory.');}catch(e){if(e.code!=='ENOENT')throw e;}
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
 await fs.writeFile(path.join(__dirname,'evidence','universal-build.json'),JSON.stringify({architectures:stdout.trim(),platform:process.platform,minimumMacOS:'13.0',signature:'ad-hoc for native testing only',publisherSigned:false,notarized:false,liveTelegramTested:false},null,2));
 const zip=path.join(root,'LumeDrive-Mac-Universal-validation.zip');
 try{await fs.lstat(zip);throw new Error('Archive already exists');}catch(e){if(e.code!=='ENOENT')throw e;}
 await exec('/usr/bin/ditto',['-c','-k','--sequesterRsrc','--keepParent',output,zip]);
 console.log('Universal native validation bundle created. Final release verification remains required.');
}
main().catch(e=>{console.error(e.message);process.exitCode=1;});
