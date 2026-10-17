'use strict';
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const os = require('node:os');
const path = require('node:path');
const crypto = require('node:crypto');
const { spawn } = require('node:child_process');
const { Api } = require('teleproto');
const bigInt = require('big-integer');
const { Adapter, safeError, randomId, MAX_SIZE, PREFIX, parseMessage, factory } = require('../adapter.cjs');
const uploadId = '1'.repeat(32), blobName = '2'.repeat(32) + '.bin', account = '12345';
const bytes = Buffer.from('conteúdo local de teste');
const sha256 = crypto.createHash('sha256').update(bytes).digest('hex');
const storage={id:'777',accessHash:'888'};
const meta = { version: 2, channelId:storage.id, uploadId, name: 'fotografia original.jpg', size: bytes.length, sha256 };
const user = () => new Api.User({ id: bigInt(account), firstName: 'Pessoa', self: true });
function message(id = 20, metadata = meta, text) {
  return new Api.Message({ id, peerId: new Api.PeerChannel({ channelId: bigInt(storage.id) }), date: 1, message: text ?? PREFIX + JSON.stringify(metadata), media: new Api.MessageMediaDocument({ document: new Api.Document({ id: bigInt(1), accessHash: bigInt(2), fileReference: Buffer.alloc(0), date: 1, mimeType: 'application/octet-stream', size: bigInt(metadata.size), dcId: 2, attributes: [] }) }) });
}
class FakeClient {
  constructor() { this.calls = []; this.messages = []; this.authorized = true; this.session = { save: () => 'private-session-test' }; }
  async connect() { this.calls.push('connect'); }
  async disconnect() { this.calls.push('disconnect'); }
  async isUserAuthorized() { return this.authorized; }
  async getMe() { return user(); }
  async invoke(request, dc, opts) {
    this.calls.push({ request, opts });
    if(request instanceof Api.channels.GetFullChannel)return {chats:[this.channel || new Api.Channel({id:bigInt(storage.id),accessHash:bigInt(storage.accessHash),title:'Lume storage',broadcast:true,creator:true})],fullChat:new Api.ChannelFull({id:bigInt(storage.id),ttlPeriod:this.ttl || 0,about:this.about || ""})};
    if (this.onInvoke) return this.onInvoke(request);
    if (request instanceof Api.messages.SendMedia) { const m = JSON.parse(request.message.slice(PREFIX.length)); return { updates: [{ message: message(30, m) }] }; }
    if (request instanceof Api.auth.SendCode) return new Api.auth.SentCode({ type: new Api.auth.SentCodeTypeApp({ length: 5 }), phoneCodeHash: 'private-code-hash' });
    if (request instanceof Api.auth.SignIn || request instanceof Api.auth.CheckPassword) return new Api.auth.Authorization({ user: user() });
    if (request instanceof Api.account.GetPassword) return {};
    throw Error('unsupported fake');
  }
  async getDialogs(){return this.dialogs || [];}
  async getMessages(peer, options) { assert.ok(peer instanceof Api.InputPeerChannel);assert.equal(peer.channelId.toString(),storage.id); this.calls.push({ peer, options }); return this.messages; }
  async uploadFile(options) { this.uploaded = await fs.readFile(options.file.path); assert.deepEqual(this.uploaded, bytes); return new Api.InputFile({ id: bigInt(3), parts: 1, name: meta.name, md5Checksum: '' }); }
  async downloadMedia(message, options) { await options.outputFile.write(this.downloadBytes || bytes); }
}
async function fixture(t) {
  const root = await fs.mkdtemp(path.join(os.tmpdir(), 'lume-adapter-')); await fs.mkdir(path.join(root, 'blobs')); await fs.writeFile(path.join(root, 'blobs', blobName), bytes);
  const client = new FakeClient(); const adapter = new Adapter(root, () => client, async () => new Api.InputCheckPasswordEmpty());
  t.after(async () => { await adapter.disconnect(); await fs.rm(root, { recursive: true, force: true }); });
  return { root, client, adapter };
}
async function connect(adapter) { return adapter.handle({ op: 'connect', apiId: 1234, apiHash: 'a'.repeat(32), session: 'private-session-test' }); }

test('audio, video and PDF uploads preserve exact bytes and use native presentation attributes', async t => {
  for (const [name,mime,kind] of [['tone.mp3','audio/mpeg','audio'],['audio.wav','audio/wav','audio'],['video.mp4','video/mp4','video'],['document.pdf','application/pdf',null]]) {
    const {adapter,client,root}=await fixture(t);await connect(adapter);
    const content=await fs.readFile(path.join(__dirname,'../../tests/fixtures',name));await fs.writeFile(path.join(root,'blobs',blobName),content);
    const hash=crypto.createHash('sha256').update(content).digest('hex');
    client.uploadFile=async options=>{assert.deepEqual(await fs.readFile(options.file.path),content);return new Api.InputFile({id:bigInt(3),parts:1,name,md5Checksum:''});};
    const result=await adapter.handle(upload({name,size:content.length,sha256:hash}));assert.equal(result.messageId,30);
    const request=client.calls.find(x=>x.request instanceof Api.messages.SendMedia).request;
    assert.equal(request.media.mimeType,mime);assert.equal(request.media.forceFile,false);
    assert.equal(request.media.attributes[0].fileName,name);assert.ok(request.getBytes().length>0);
    const audio=request.media.attributes.find(x=>x instanceof Api.DocumentAttributeAudio),video=request.media.attributes.find(x=>x instanceof Api.DocumentAttributeVideo);
    if(kind==='audio'){assert.ok(audio.duration>0);assert.equal(video,undefined);if(name==='tone.mp3'){assert.equal(audio.title,'Synthetic tone');assert.equal(audio.performer,'Lume test');}}
    if(kind==='video'){assert.equal(video.w,160);assert.equal(video.h,96);assert.ok(video.duration>0);assert.notEqual(video.supportsStreaming,true);}
    assert.equal(JSON.parse(request.message.slice(PREFIX.length)).sha256,hash);assert.equal(adapter.owned.size,0);
  }
});

test('media probing uses signatures and falls back safely for missing, corrupt or disguised files',async t=>{
  const {inspectMedia}=require('../media.cjs');const {root}=await fixture(t);
  for(const name of ['false.mp3','false.mp4','false.jpg']){const file=path.join(root,name);await fs.writeFile(file,'not media');assert.deepEqual(await inspectMedia(file),{mimeType:'application/octet-stream',forceFile:true,attributes:[]});}
  assert.equal((await inspectMedia(path.join(root,'missing'))).forceFile,true);
  const renamed=path.join(root,'renamed.bin');await fs.copyFile(path.join(__dirname,'../../tests/fixtures/tone.mp3'),renamed);assert.equal((await inspectMedia(renamed)).attributes[0].kind,'audio');
  const png=path.join(root,'image.bin');await fs.writeFile(png,Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jXioAAAAASUVORK5CYII=','base64'));assert.equal((await inspectMedia(png)).mimeType,'image/png');
});

test('upload progress reports acknowledged parts and confirmation separately without completion events',async t=>{
  const {adapter,client,root}=await fixture(t);await connect(adapter);const content=Buffer.alloc(1024*1024,7),hash=crypto.createHash('sha256').update(content).digest('hex');await fs.writeFile(path.join(root,'blobs',blobName),content);
  client.uploadFile=async options=>{options.onProgress(0);await new Promise(r=>setTimeout(r,260));options.onProgress(0.5);options.onProgress(0.4);options.onProgress(1);return new Api.InputFile({id:bigInt(3),parts:8,name:'progress.bin',md5Checksum:''});};
  const frames=[];const result=await adapter.handle(upload({name:'progress.bin',size:content.length,sha256:hash}),update=>frames.push(update));
  assert.equal(result.messageId,30);assert.equal(frames[0].phase,'preparing');assert.ok(frames.some(x=>x.phase==='uploading'&&x.sentBytes===content.length/2));assert.equal(frames.at(-1).phase,'confirming');
  for(const frame of frames){assert.deepEqual(Object.keys(frame).sort(),['phase','sentBytes','totalBytes']);assert.equal(frame.totalBytes,content.length);assert.ok(frame.sentBytes>=0&&frame.sentBytes<=content.length);}
  assert.ok(frames.length<=8);assert.equal(frames.some(x=>x.phase==='completed'),false);
});
function upload(overrides = {}) { return { op: 'upload', ...meta, blobName, storage, expectedUserId: account, ...overrides }; }

async function linkedFixture(t) {
  const f=await fixture(t), external=await fs.mkdtemp(path.join(os.tmpdir(),'lume-linked-'));
  t.after(()=>fs.rm(external,{recursive:true,force:true}));
  const source=path.join(external,'original.txt'), id='3'.repeat(32);await fs.writeFile(source,bytes);
  const item={Id:id,Kind:'file',Name:meta.name,Size:bytes.length,Sha256:sha256,SourcePath:source,BlobName:null,Trashed:false};
  const save=()=>fs.writeFile(path.join(f.root,'catalog.json'),JSON.stringify({Version:1,Items:[item]}));await save();await connect(f.adapter);
  return {...f,source,item,save,request:upload({blobName:null,linkedId:id})};
}
test('registered external reference uploads verified snapshot and preserves original without blob copy',async t=>{
  const {adapter,client,root,source,request}=await linkedFixture(t);const before=await fs.readdir(path.join(root,'blobs'));
  const result=await adapter.handle(request);assert.equal(result.messageId,30);assert.deepEqual(client.uploaded,bytes);
  assert.deepEqual(await fs.readFile(source),bytes);assert.deepEqual(await fs.readdir(path.join(root,'blobs')),before);assert.equal(adapter.owned.size,0);
});
test('linked upload refuses forged registration, trash and metadata mismatch before publication',async t=>{
  const {adapter,client,item,save,request,root}=await linkedFixture(t);const original={...item};
  for(const mutation of [{Id:'4'.repeat(32)},{Trashed:true},{Name:'different'},{Size:1},{Sha256:'0'.repeat(64)},{SourcePath:path.join(root,'blobs',blobName)},{BlobName:blobName}]){
    Object.assign(item,original,mutation);await save();await assert.rejects(adapter.handle(request));
  }
  assert.equal(client.uploaded,undefined);assert.equal(client.calls.some(x=>x.request instanceof Api.messages.SendMedia),false);
});
test('missing or changed original cannot publish and temporary snapshot is cleaned',async t=>{
  const {adapter,client,source,request}=await linkedFixture(t);await fs.writeFile(source,Buffer.alloc(bytes.length));await assert.rejects(adapter.handle(request));assert.equal(adapter.owned.size,0);
  await fs.unlink(source);await assert.rejects(adapter.handle(request));assert.equal(client.uploaded,undefined);assert.equal(client.calls.some(x=>x.request instanceof Api.messages.SendMedia),false);
});

function privateChannel(overrides = {}) { return new Api.Channel({id:bigInt(storage.id),accessHash:bigInt(storage.accessHash),title:'Storage',broadcast:true,creator:true,...overrides}); }
test('destination is mandatory and rejects public, inaccessible, read-only and auto-delete channels', async t => {
  const {adapter,client}=await fixture(t);await connect(adapter);
  await assert.rejects(adapter.handle({op:'list',expectedUserId:account}),{code:'STORAGE_INVALID'});
  for(const changes of [{username:'public_name'},{usernames:[{active:true}]},{left:true},{megagroup:true},{creator:false},{broadcast:false}]) {
    client.channel=privateChannel(changes);
    await assert.rejects(adapter.handle({op:'verify-storage',expectedUserId:account,storage}),{code:'STORAGE_INVALID'});
  }
  client.channel=privateChannel();client.ttl=86400;
  await assert.rejects(adapter.handle({op:'list',expectedUserId:account,storage}),{code:'STORAGE_INVALID'});
  assert.equal(client.calls.some(x=>x.request instanceof Api.messages.SendMedia),false);
  client.ttl=0;client.channel=privateChannel({creator:false,adminRights:new Api.ChatAdminRights({postMessages:true})});
  assert.equal((await adapter.handle({op:'verify-storage',expectedUserId:account,storage})).id,storage.id);
});
test('permission changes during part upload prevent publication', async t => {
  const {adapter,client}=await fixture(t);await connect(adapter);
  const original=client.uploadFile.bind(client);client.uploadFile=async options=>{const file=await original(options);client.channel=privateChannel({creator:false});return file;};
  await assert.rejects(adapter.handle(upload()),{code:'UPLOAD_NOT_SENT'});
  assert.equal(client.calls.some(x=>x.request instanceof Api.messages.SendMedia),false);
});
test('channel discovery filters candidates and marks truncated results', async t => {
  const {adapter,client}=await fixture(t);await connect(adapter);
  client.dialogs=[{entity:privateChannel()},{entity:privateChannel({username:'public'})},{entity:privateChannel({creator:false})}];
  const result=await adapter.handle({op:'channels',expectedUserId:account});assert.equal(result.items.length,1);assert.equal(result.examined,3);assert.equal(result.hasMore,false);
  client.dialogs=Array.from({length:101},(_,i)=>({entity:privateChannel({id:bigInt(i+1)})}));
  const bounded=await adapter.handle({op:'channels',expectedUserId:account});assert.equal(bounded.items.length,100);assert.equal(bounded.hasMore,true);
});
test('message and metadata identities must both match the selected channel', async t => {
  const {adapter,client}=await fixture(t);await connect(adapter);
  const foreign=message();foreign.peerId=new Api.PeerChannel({channelId:bigInt(778)});
  client.messages=[foreign,message(21,{...meta,channelId:'778'}),message(22)];
  const result=await adapter.handle({op:'list',expectedUserId:account,storage});assert.deepEqual(result.items.map(x=>x.messageId),[22]);
  client.messages=[foreign];await assert.rejects(adapter.handle({op:'download',expectedUserId:account,storage,messageId:20,uploadId}));
});
test('disconnect preserves remote messages and local source without logout or delete requests', async t => {
  const {adapter,client,root}=await fixture(t);await connect(adapter);client.messages=[message()];const before=client.calls.length;
  await adapter.handle({op:'disconnect'});assert.equal(client.messages.length,1);assert.deepEqual(await fs.readFile(path.join(root,'blobs',blobName)),bytes);
  assert.deepEqual(client.calls.slice(before),['disconnect']);
});

test('offline status and real constructors/client load without connecting', async t => {
  const { adapter } = await fixture(t); assert.deepEqual(await adapter.handle({ op: 'status' }), { state: 'disconnected', version: '0.7.2' });
  const client = factory('', 1234, 'a'.repeat(32)); assert.equal(client._requestRetries, 2); await client.disconnect();
  const request = new Api.messages.SendMedia({ peer: new Api.InputPeerSelf(), message: 'x', randomId: randomId(uploadId), media: new Api.InputMediaUploadedDocument({ file: new Api.InputFile({ id: bigInt(1), parts: 1, name: 'x', md5Checksum: '' }), mimeType: 'application/octet-stream', attributes: [new Api.DocumentAttributeFilename({ fileName: 'x' })] }) });
  assert.ok(request.getBytes().length > 10);
});
test('phone code login preserves explicit state and returns session only on authorization', async t => {
  const { adapter } = await fixture(t);
  assert.deepEqual(await adapter.handle({ op: 'auth-begin', apiId: 1234, apiHash: 'a'.repeat(32), phone: '+351900000000' }), { state: 'code' });
  const auth = await adapter.handle({ op: 'auth-code', code: '12345' }); assert.equal(auth.userId, account); assert.equal(auth.session, 'private-session-test');
  assert.equal(adapter.phoneCodeHash, undefined);
});
test('2FA transition uses password provider and no automatic repetition', async t => {
  const { adapter, client } = await fixture(t); await adapter.handle({ op: 'auth-begin', apiId: 1234, apiHash: 'a'.repeat(32), phone: '+351900000000' });
  client.onInvoke = async request => { if (request instanceof Api.auth.SignIn) throw { errorMessage: 'SESSION_PASSWORD_NEEDED' }; if (request instanceof Api.account.GetPassword) return {}; return new Api.auth.Authorization({ user: user() }); };
  assert.deepEqual(await adapter.handle({ op: 'auth-code', code: '12345' }), { state: 'password' });
  assert.equal((await adapter.handle({ op: 'auth-password', password: 'private-password' })).state, 'authorized');
  assert.equal(client.calls.filter(c => c.request instanceof Api.auth.CheckPassword).length, 1);
});
test('email challenges and invalid sessions fail without signup or send-code fallback', async t => {
  const { adapter, client } = await fixture(t);
  client.onInvoke = async () => new Api.auth.SentCode({ phoneCodeHash: 'secret', type: new Api.auth.SentCodeTypeSetUpEmailRequired({}) });
  await assert.rejects(adapter.handle({ op: 'auth-begin', apiId: 1234, apiHash: 'a'.repeat(32), phone: '+351900000000' }), { code: 'AUTH_UNSUPPORTED' });
  client.authorized = false; const count = client.calls.length; await assert.rejects(connect(adapter), { code: 'SESSION_INVALID' });
  assert.equal(client.calls.slice(count).some(c => c.request), false);
});
test('upload snapshots source, targets chosen private channel, uses stable ID and disables send retries', async t => {
  const { adapter, client, root } = await fixture(t); await connect(adapter);
  const result = await adapter.handle(upload()); assert.equal(result.messageId, 30);
  const send = client.calls.find(c => c.request instanceof Api.messages.SendMedia); assert.ok(send.request.peer instanceof Api.InputPeerChannel);assert.equal(send.request.peer.channelId.toString(),storage.id); assert.deepEqual(send.opts, { maxRetryCount: 0 });
  assert.equal(send.request.randomId.toString(), randomId(uploadId).toString());
  assert.equal(randomId(uploadId).toString(), randomId(uploadId).toString());
  assert.notEqual(randomId(uploadId).toString(), randomId('3'.repeat(32)).toString());
  assert.deepEqual(await fs.readdir(path.join(root, 'telegram-staging')), []);
});
test('errors after send and ambiguous responses are UPLOAD_UNCERTAIN without raw secrets', async t => {
  const { adapter, client } = await fixture(t); await connect(adapter);
  for (const response of [null, { updates: [] }, { updates: [{ message: message() }, { message: message(21) }] }]) {
    client.onInvoke = async () => { if (!response) throw Error('private-session-test'); return response; };
    await assert.rejects(adapter.handle(upload()), e => { const safe = safeError(e); assert.equal(safe.code, 'UPLOAD_UNCERTAIN'); assert.ok(!safe.message.includes('private')); return true; });
  }
});
test('cleanup failure after send remains uncertain and retains ownership for retry', async t => {
  const { adapter, root } = await fixture(t); await connect(adapter);
  const remove = adapter.remove.bind(adapter); adapter.remove = async () => { throw Error('private-cleanup-detail'); };
  await assert.rejects(adapter.handle(upload()), { code: 'UPLOAD_UNCERTAIN' });
  assert.equal(adapter.owned.size, 1); assert.equal((await fs.readdir(path.join(root, 'telegram-staging'))).length, 1);
  adapter.remove = remove; await adapter.disconnect(); assert.equal(adapter.owned.size, 0); assert.deepEqual(await fs.readdir(path.join(root, 'telegram-staging')), []);
});
test('part upload failure guarantees no published SendMedia and exposes only UPLOAD_NOT_SENT', async t => {
  const { adapter, client } = await fixture(t); await connect(adapter);
  client.uploadFile = async () => { throw Error('private-network-details'); };
  await assert.rejects(adapter.handle(upload()), e => e.code === 'UPLOAD_NOT_SENT' && !e.message.includes('private-network'));
  assert.equal(client.calls.some(c => c.request instanceof Api.messages.SendMedia), false);
});
test('upload rejects traversals, wrong account, bounds and content changes before transmission', async t => {
  const { adapter, client } = await fixture(t); await connect(adapter);
  for (const change of [{ blobName: '../catalog.json' }, { blobName: 'C:\\secrets.bin' }, { expectedUserId: '987' }, { size: MAX_SIZE + 1 }, { sha256: '0'.repeat(64) }, { name: 'x'.repeat(401) }]) await assert.rejects(adapter.handle(upload(change)), { code: 'UPLOAD_NOT_SENT' });
  assert.equal(client.calls.some(c => c.request instanceof Api.messages.SendMedia), false);
});
test('library symlink ancestors rejected before any upload', async t => {
  const { adapter, root, client } = await fixture(t); await connect(adapter);
  const other = path.join(root, 'other'); await fs.mkdir(other); await fs.writeFile(path.join(other, blobName), bytes);
  await fs.rm(path.join(root, 'blobs'), { recursive: true });
  await fs.symlink(other, path.join(root, 'blobs'), process.platform === 'win32' ? 'junction' : 'dir');
  await assert.rejects(adapter.handle(upload())); assert.equal(client.uploaded, undefined);
});
test('list filters malformed metadata but offset covers all 50 raw messages', async t => {
  const { adapter, client } = await fixture(t); await connect(adapter);
  client.messages = Array.from({ length: 50 }, (_, i) => message(100 - i, meta, i ? 'ordinary private message' : undefined));
  const page = await adapter.handle({ op: 'list', storage, expectedUserId: account }); assert.equal(page.items.length, 1); assert.equal(page.nextOffset, 51); assert.equal(page.hasMore, true);
  client.messages = [message(50, { ...meta, sha256: 'invalid' }), message(49, { ...meta, name: '../../exact name preserved' })];
  const next = await adapter.handle({ op: 'list', storage, expectedUserId: account, offsetId: 51 }); assert.equal(next.items.length, 1); assert.equal(next.items[0].name, '../../exact name preserved'); assert.equal(next.hasMore, false); assert.equal(next.nextOffset, 49);
});
test('foreign peer and invalid document size never become accepted files', () => {
  const m = message(); m.peerId = new Api.PeerUser({ userId: bigInt(999) }); assert.equal(parseMessage(m, storage.id), null);
  const m2 = message(); m2.media.document.size = bigInt(999); assert.equal(parseMessage(m2, storage.id), null);
});
test('download checks identity/hash and returns owned random staging filename', async t => {
  const { adapter, client, root } = await fixture(t); await connect(adapter); client.messages = [message()];
  const result = await adapter.handle({ op: 'download', messageId: 20, uploadId, storage, expectedUserId: account });
  assert.match(result.stagingName, /^[a-f0-9]{32}\.bin$/); assert.equal(result.sha256, sha256); assert.deepEqual(await fs.readFile(path.join(root, 'telegram-staging', result.stagingName)), bytes);
  await adapter.disconnect(); assert.deepEqual(await fs.readFile(path.join(root, 'telegram-staging', result.stagingName)), bytes);
});
test('download mismatch and oversize writes delete only owned staging', async t => {
  const { adapter, client, root } = await fixture(t); await connect(adapter); client.messages = [message()];
  for (const bad of [Buffer.alloc(bytes.length), Buffer.alloc(bytes.length + 1)]) {
    client.downloadBytes = bad;
    await assert.rejects(adapter.handle({ op: 'download', messageId: 20, uploadId, storage, expectedUserId: account }));
    assert.deepEqual(await fs.readdir(path.join(root, 'telegram-staging')), []);
  }
});
test('unknown exceptions never expose secrets or raw diagnostic strings', () => {
  const output = JSON.stringify(safeError(Error('password=PRIVATE session=SECRET path=C:\\sensitive'))); assert.ok(!output.includes('PRIVATE')); assert.ok(!output.includes('SECRET')); assert.ok(!output.includes('sensitive'));
});
function bridgeRun(root, input) {
  return new Promise((resolve, reject) => {
    const p = spawn(process.execPath, [path.join(__dirname, '..', 'bridge.cjs'), '--library-root', root], { windowsHide: true }); let stdout = '', stderr = '';
    const timer = setTimeout(() => { p.kill(); reject(Error('bridge timeout')); }, 10000);
    p.stdout.on('data', d => stdout += d); p.stderr.on('data', d => stderr += d); p.on('error', reject);
    p.on('close', code => { clearTimeout(timer); resolve({ code, stdout, stderr }); }); p.stdin.end(input);
  });
}
test('real stdio bridge serves offline status, sanitizes invalid frames and exits on EOF', async t => {
  const { root } = await fixture(t); const r = await bridgeRun(root, '{"id":"1","op":"status"}\n{"id":"2","op":"unknown","password":"PRIVATE"}\n');
  assert.equal(r.code, 0); assert.equal(r.stderr, ''); const replies = r.stdout.trim().split('\n').map(JSON.parse); assert.equal(replies.length, 2); assert.equal(replies[0].result.state, 'disconnected'); assert.equal(replies[1].ok, false); assert.ok(!r.stdout.includes('PRIVATE'));
});
test('real bridge bounds frame allocation and never echoes frame body', async t => {
  const { root } = await fixture(t); const r = await bridgeRun(root, 'S'.repeat(70000)); assert.equal(r.stderr, ''); assert.match(r.stdout, /FRAME_TOO_LARGE/); assert.ok(r.stdout.length < 1000);
});


test('discovery is read-only; creation uses private Lume Drive title and no optional TTL',async t=>{
  const {adapter,client}=await fixture(t);await connect(adapter);
  assert.deepEqual(await adapter.handle({op:'find-storage',expectedUserId:account}),{state:'missing'});
  assert.equal(client.calls.some(x=>x.request instanceof Api.channels.CreateChannel),false);
  client.onInvoke=async request=>{
    assert.ok(request instanceof Api.channels.CreateChannel);assert.equal(request.title,'Lume Drive');assert.equal(request.broadcast,true);assert.equal(request.megagroup,undefined);assert.equal(request.ttlPeriod,undefined);
    assert.equal(request.about,'LUME_DRIVE_STORAGE_V1:'+account);assert.equal(request.getBytes().readUInt32LE(4)&16,0);
    client.channel=privateChannel({title:'Lume Drive'});return {chats:[client.channel]};
  };
  assert.equal((await adapter.handle({op:'create-storage',expectedUserId:account})).id,storage.id);
  const creates=client.calls.filter(x=>x.request instanceof Api.channels.CreateChannel);assert.equal(creates.length,1);assert.deepEqual(creates[0].opts,{maxRetryCount:0});
  await assert.rejects(adapter.handle({op:'create-storage',expectedUserId:'999'}));assert.equal(client.calls.filter(x=>x.request instanceof Api.channels.CreateChannel).length,1);
});
test('renamed dedicated channel is found without creation and invalid storage is rejected',async t=>{
  const {adapter,client}=await fixture(t);await connect(adapter);client.channel=privateChannel({title:'Renamed archive'});client.dialogs=[{entity:client.channel}];client.about='LUME_DRIVE_STORAGE_V1:'+account;
  const found=await adapter.handle({op:'find-storage',expectedUserId:account});assert.equal(found.state,'found');assert.equal(found.storage.id,storage.id);
  assert.equal(client.calls.some(x=>x.request instanceof Api.channels.CreateChannel),false);
  client.ttl=60;await assert.rejects(adapter.handle({op:'find-storage',expectedUserId:account}),{code:'STORAGE_INVALID'});
});
test('unknown create failure stays uncertain while known Telegram rejection is distinguishable',async t=>{
  const {adapter,client}=await fixture(t);await connect(adapter);client.onInvoke=async()=>{throw Error('PRIVATE network detail');};
  await assert.rejects(adapter.handle({op:'create-storage',expectedUserId:account}),{code:'STORAGE_CREATION_UNCERTAIN'});
  for(const reason of ['TTL_PERIOD_INVALID','CHANNELS_TOO_MUCH','USER_RESTRICTED','FLOOD_WAIT_60']){
    client.onInvoke=async()=>{throw {errorMessage:reason};};
    await assert.rejects(adapter.handle({op:'create-storage',expectedUserId:account}),{code:'STORAGE_NOT_CREATED_'+(reason.startsWith('FLOOD_WAIT')?'RATE_LIMIT':reason)});
  }
  assert.equal(client.calls.filter(x=>x.request instanceof Api.channels.CreateChannel).length,5);
});
test('incomplete discovery, multiple markers and public marked channel cannot trigger creation',async t=>{
  const {adapter,client}=await fixture(t);await connect(adapter);
  client.dialogs=Array.from({length:500},()=>({entity:{}}));await assert.rejects(adapter.handle({op:'find-storage',expectedUserId:account}),{code:'STORAGE_CHOICE_REQUIRED'});
  client.dialogs=Array.from({length:101},()=>({entity:privateChannel()}));await assert.rejects(adapter.handle({op:'find-storage',expectedUserId:account}),{code:'STORAGE_CHOICE_REQUIRED'});
  client.about='LUME_DRIVE_STORAGE_V1:'+account;client.dialogs=[{entity:privateChannel()},{entity:privateChannel({id:bigInt(999)})}];
  await assert.rejects(adapter.handle({op:'find-storage',expectedUserId:account}),{code:'STORAGE_CHOICE_REQUIRED'});
  client.channel=privateChannel({username:'public_name'});client.dialogs=[{entity:client.channel}];
  await assert.rejects(adapter.handle({op:'find-storage',expectedUserId:account}),{code:'STORAGE_INVALID'});
  assert.equal(client.calls.some(x=>x.request instanceof Api.channels.CreateChannel),false);
});
test('new channel inherited auto-delete is disabled before selecting the destination',async t=>{
  const {adapter,client}=await fixture(t);await connect(adapter);client.ttl=86400;
  client.onInvoke=async request=>{
    if(request instanceof Api.channels.CreateChannel){client.channel=privateChannel({title:'Lume Drive'});return {chats:[client.channel]};}
    assert.ok(request instanceof Api.messages.SetHistoryTTL);assert.equal(request.period,0);assert.equal(request.peer.channelId.toString(),storage.id);client.ttl=0;return {};
  };
  assert.equal((await adapter.handle({op:'create-storage',expectedUserId:account})).id,storage.id);
  assert.equal(client.calls.filter(x=>x.request instanceof Api.channels.CreateChannel).length,1);
  assert.equal(client.calls.filter(x=>x.request instanceof Api.messages.SetHistoryTTL).length,1);
});

async function previewLease(root,id){const dir=path.join(root,'preview-cache',id);await fs.mkdir(dir,{recursive:true});await fs.writeFile(path.join(dir,'owner.txt'),'LUME_PREVIEW_V1:'+id);return dir;}
test('preview downloads only into its owned cache, verifies bytes and cleans on disconnect',async t=>{
 const {adapter,client,root}=await fixture(t);await connect(adapter);client.messages=[message()];const id='a'.repeat(32),dir=await previewLease(root,id);
 const result=await adapter.handle({op:'preview',expectedUserId:account,storage,messageId:20,uploadId,previewId:id});assert.equal(result.stagingName,'payload.bin');assert.deepEqual(await fs.readFile(path.join(dir,'payload.bin')),bytes);assert.equal(adapter.owned.size,1);
 await adapter.disconnect();await assert.rejects(fs.stat(path.join(dir,'payload.bin')),{code:'ENOENT'});assert.deepEqual(await fs.readFile(path.join(root,'blobs',blobName)),bytes);
});
test('preview rejects unowned paths, traversal, mismatched bytes and retains normal download semantics',async t=>{
 const {adapter,client,root}=await fixture(t);await connect(adapter);client.messages=[message()];const request={op:'preview',expectedUserId:account,storage,messageId:20,uploadId};
 for(const previewId of ['../elsewhere','f'.repeat(32)])await assert.rejects(adapter.handle({...request,previewId}));
 const id='a'.repeat(32),dir=await previewLease(root,id);client.downloadBytes=Buffer.from('invalid');await assert.rejects(adapter.handle({...request,previewId:id}));await assert.rejects(fs.stat(path.join(dir,'payload.bin')),{code:'ENOENT'});
 client.downloadBytes=bytes;const saved=await adapter.handle({op:'download',expectedUserId:account,storage,messageId:20,uploadId});assert.equal(adapter.owned.size,0);await adapter.disconnect();assert.deepEqual(await fs.readFile(path.join(root,'telegram-staging',saved.stagingName)),bytes);
});
test('sharing forwards server-side to the selected destination with one send and no download',async t=>{
 const {adapter,client}=await fixture(t);await connect(adapter);client.messages=[message()];client.dialogs=[{entity:new Api.User({id:bigInt(456),accessHash:bigInt(789),firstName:'Recipient'})}];
 const targets=await adapter.handle({op:'share-targets',expectedUserId:account});assert.equal(targets.items[0].key,'user:456');let sends=0;client.downloadMedia=async()=>{throw Error('must not download');};
 client.onInvoke=async request=>{assert.ok(request instanceof Api.messages.ForwardMessages);assert.equal(request.toPeer.userId.toString(),'456');assert.equal(request.fromPeer.channelId.toString(),storage.id);assert.deepEqual(request.id,[20]);assert.equal(request.dropAuthor,true);assert.equal(request.dropMediaCaptions,true);assert.ok(request.getBytes().length>10);sends++;return {updates:[new Api.UpdateMessageID({id:77,randomId:request.randomId[0]})]};};
 assert.equal((await adapter.handle({op:'share',expectedUserId:account,storage,messageId:20,uploadId,targetKey:'user:456',shareId:'c'.repeat(32)})).messageId,77);assert.equal(sends,1);assert.deepEqual(client.calls.find(x=>x.request instanceof Api.messages.ForwardMessages).opts,{maxRetryCount:0});
});
test('sharing blocks stale destinations, wrong accounts and protected content before sending',async t=>{
 const {adapter,client}=await fixture(t);await connect(adapter);client.messages=[message()];client.dialogs=[{entity:new Api.User({id:bigInt(456),accessHash:bigInt(789),firstName:'Recipient'})}];await adapter.handle({op:'share-targets',expectedUserId:account});
 const request={op:'share',expectedUserId:account,storage,messageId:20,uploadId,targetKey:'user:456',shareId:'c'.repeat(32)};
 await assert.rejects(adapter.handle({...request,expectedUserId:'999'}),{code:'SHARE_NOT_SENT'});await assert.rejects(adapter.handle({...request,targetKey:'user:1234'}),{code:'SHARE_NOT_SENT'});
 client.messages[0].noforwards=true;await assert.rejects(adapter.handle(request),{code:'SHARE_NOT_SENT'});client.messages[0].noforwards=false;adapter.shareExpires=0;await assert.rejects(adapter.handle(request),{code:'SHARE_NOT_SENT'});assert.equal(client.calls.some(x=>x.request instanceof Api.messages.ForwardMessages),false);
});
test('sharing distinguishes server refusal and uncertain delivery without automatic retries',async t=>{
 const {adapter,client}=await fixture(t);await connect(adapter);client.messages=[message()];client.dialogs=[{entity:new Api.User({id:bigInt(456),accessHash:bigInt(789),firstName:'Recipient'})}];await adapter.handle({op:'share-targets',expectedUserId:account});
 const request={op:'share',expectedUserId:account,storage,messageId:20,uploadId,targetKey:'user:456',shareId:'c'.repeat(32)};
 client.onInvoke=async()=>{throw {errorMessage:'CHAT_FORWARDS_RESTRICTED'};};await assert.rejects(adapter.handle(request),{code:'SHARE_NOT_SENT'});
 client.onInvoke=async()=>{throw Error('PRIVATE transmission details');};await assert.rejects(adapter.handle(request),{code:'SHARE_UNCERTAIN'});
 client.onInvoke=async()=>({updates:[]});await assert.rejects(adapter.handle(request),{code:'SHARE_UNCERTAIN'});assert.equal(client.calls.filter(x=>x.request instanceof Api.messages.ForwardMessages).length,3);
});
