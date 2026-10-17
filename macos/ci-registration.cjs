'use strict';
const fs=require('node:fs');
const raw=process.env.LUME_APPLICATION_REGISTRATION;
if(!raw)throw Error('Configure LUME_APPLICATION_REGISTRATION with publisher application fields only.');
const data=JSON.parse(raw);
if(Object.keys(data).sort().join(',')!=='ApiHash,ApiId'||!Number.isSafeInteger(data.ApiId)||data.ApiId<=0||!/^[a-f0-9]{32}$/i.test(data.ApiHash))throw Error('Invalid publisher application registration.');
data.ApiHash=data.ApiHash.toLowerCase();
fs.writeFileSync('app-registration.json',JSON.stringify(data),{mode:0o600,flag:'wx'});
