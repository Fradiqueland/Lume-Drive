'use strict';
const {Worker}=require('node:worker_threads');const path=require('node:path');
class Bridge{
 constructor(root){this.root=root;this.worker=null;this.next=0;this.pending=new Map();}
 start(){if(this.worker)return;this.worker=new Worker(path.join(__dirname,'worker.cjs'),{workerData:{root:this.root},stdout:true,stderr:true});const owned=this.worker;this.worker.stdout.resume();this.worker.stderr.resume();this.worker.on('message',m=>{const p=this.pending.get(m.id);if(!p)return;if(m.progress){p.progress?.(m.progress);return;}clearTimeout(p.timer);this.pending.delete(m.id);if(m.error)p.reject(Object.assign(new Error(m.error.message),{code:m.error.code}));else p.resolve(m.result);});this.worker.on('error',()=>{if(this.worker===owned)this.cancel();});this.worker.on('exit',()=>{if(this.worker===owned)this.cancel();});}
 call(request,progress){this.start();const id=++this.next;return new Promise((resolve,reject)=>{const timer=setTimeout(()=>this.cancel(),request.op==='upload'?15*60*1000:120000);this.pending.set(id,{resolve,reject,progress,timer});this.worker.postMessage({id,request});});}
 async cancel(){const w=this.worker;this.worker=null;for(const p of this.pending.values()){clearTimeout(p.timer);p.reject(Object.assign(new Error('Operation interrupted. Verify uploads before retrying.'),{code:'INTERRUPTED'}));}this.pending.clear();if(w)await w.terminate();}
}
module.exports={Bridge};
