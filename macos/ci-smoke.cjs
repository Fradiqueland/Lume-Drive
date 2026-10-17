'use strict';
const fs=require('node:fs/promises'),path=require('node:path'),{promisify}=require('node:util');
const exec=promisify(require('node:child_process').execFile);
async function main(){
 const arch=process.argv[2];if(process.platform!=='darwin'||process.arch!==arch)throw Error('Wrong native runner architecture');
 const bundle=path.join(__dirname,'release','Lume Drive-universal.app'),binary=path.join(bundle,'Contents','MacOS','Lume Drive');
 await exec('/usr/bin/codesign',['--verify','--deep','--strict',bundle]);
 await exec('/usr/bin/lipo',['-verify_arch','arm64','x86_64',binary]);
 const evidence=path.join(__dirname,'evidence','native-smoke');
 await exec(binary,['--smoke',evidence],{timeout:120000,maxBuffer:1024*1024});
 const result=JSON.parse(await fs.readFile(path.join(evidence,'smoke.json'),'utf8'));
 if(result.platform!=='darwin'||result.architecture!==arch)throw Error('Wrong native application architecture');
 console.log('Native Universal smoke test passed on '+arch+'. Real Telegram and Keychain validation are still pending.');
}
main().catch(e=>{console.error(e.message);process.exitCode=1;});
