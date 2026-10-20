'use strict';
const fs=require('node:fs/promises'),path=require('node:path'),{promisify}=require('node:util');
const exec=promisify(require('node:child_process').execFile);
const layout=require('./build-paths.cjs');
async function main(){
 const arch=process.argv[2];if(process.platform!=='darwin'||process.arch!==arch)throw Error('Wrong native runner architecture');
 const bundle=layout.bundle,binary=path.join(bundle,'Contents','MacOS','Lume Drive');
 await exec('/usr/bin/codesign',['--verify','--deep','--strict',bundle]);
 await exec('/usr/bin/lipo',[binary,'-verify_arch','arm64','x86_64']);
 const evidence=path.join(__dirname,'evidence','native-smoke');
 await exec(binary,['--smoke',evidence],{timeout:120000,maxBuffer:1024*1024});
 const result=JSON.parse(await fs.readFile(path.join(evidence,'smoke.json'),'utf8'));
 if(result.platform!=='darwin'||result.architecture!==arch||result.version!==layout.version)throw Error('Wrong native application architecture or version');
 await exec(binary,['--smoke',evidence,'--smoke-vault','write'],{timeout:120000,maxBuffer:1024*1024});
 const relocated=path.join(__dirname,'release','persistence-check','Lume Drive.app');
 await fs.mkdir(path.dirname(relocated));
 await exec('/usr/bin/ditto',[bundle,relocated],{timeout:120000,maxBuffer:1024*1024});
 await exec('/usr/bin/codesign',['--verify','--deep','--strict',relocated]);
 await exec(path.join(relocated,'Contents','MacOS','Lume Drive'),['--smoke',evidence,'--smoke-vault','read'],{timeout:120000,maxBuffer:1024*1024});
 const vault=JSON.parse(await fs.readFile(path.join(evidence,'vault-read.json'),'utf8'));
 if(!vault.encrypted||!vault.persistedAcrossRestart||!vault.synthetic||vault.network!==false)throw Error('Native encrypted vault verification failed');
 console.log('Native Universal UI and encrypted synthetic vault restart/relocation passed on '+arch+'. Real Telegram account operations were not performed.');
}
main().catch(e=>{console.error(e.message);process.exitCode=1;});
