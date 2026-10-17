'use strict';
const {parentPort,workerData}=require('node:worker_threads');
const {Adapter,safeError}=require('./telegram/adapter.cjs');
const adapter=new Adapter(workerData.root);let chain=Promise.resolve();
parentPort.on('message',m=>{chain=chain.then(async()=>{try{const result=await adapter.handle(m.request,progress=>parentPort.postMessage({id:m.id,progress}));parentPort.postMessage({id:m.id,result});}catch(e){parentPort.postMessage({id:m.id,error:safeError(e)});}});});
