'use strict';
// Offline stdio fixture only. It never constructs a Telegram client.
const write = value => process.stdout.write(JSON.stringify(value) + '\n');
require('readline').createInterface({input:process.stdin}).on('line',line=>{
  const q=JSON.parse(line);
  if(q.op==='pid')write({id:q.id,ok:true,result:{pid:process.pid}});
  if(q.op==='oversize')process.stdout.write('x'.repeat(131074)+'\n');
  if(q.op==='upload'){
    const progress=(phase,sentBytes)=>write({id:q.mode==='wrong-id'?'other':q.id,event:'upload-progress',phase,sentBytes,totalBytes:q.mode==='wrong-size'?q.size+1:q.size});
    progress('preparing',0);
    if(q.mode==='hang-progress'){setInterval(()=>progress('uploading',0),20);return;}
    if(q.mode==='regress')progress('uploading',80);
    progress('uploading',42);progress('uploading',100);progress('confirming',100);
    write({id:q.id,ok:true,result:{done:true}});
  }
});
