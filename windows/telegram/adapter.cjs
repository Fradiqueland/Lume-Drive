'use strict';
const fs = require('node:fs/promises');
const path = require('node:path');
const crypto = require('node:crypto');
const { Api, TelegramClient } = require('teleproto');
const { StringSession } = require('teleproto/sessions');
const { CustomFile } = require('teleproto/client/uploads');
const { computeCheck } = require('teleproto/Password');
const { Logger } = require('teleproto/extensions/Logger');
const bigInt = require('big-integer');
const { inspectMedia } = require('./media.cjs');
const { getAppropriatedPartSize } = require('teleproto/Utils');
const MAX_SIZE = 512 * 1024 * 1024;
const PREFIX = 'LUME_DRIVE_V1\n';
const HEX32 = /^[a-f0-9]{32}$/;
const HEX64 = /^[a-f0-9]{64}$/;
class SafeError extends Error { constructor(code, message) { super(message); this.code = code; } }
function fail(code, message) { throw new SafeError(code, message); }
function requireThat(value, message = 'Pedido invÃ¡lido.') { if (!value) fail('INVALID_REQUEST', message); }
function credentials(r) { requireThat(Number.isSafeInteger(r.apiId) && r.apiId > 0 && r.apiId <= 2147483647 && typeof r.apiHash === 'string' && HEX32.test(r.apiHash)); }
function validName(name) { return typeof name === 'string' && name.length > 0 && Buffer.byteLength(name, 'utf8') <= 400 && !/[\u0000-\u001f\u007f]/.test(name); }
function metadata(value) { return value && value.version === 2 && typeof value.channelId === 'string' && /^[1-9]\d{0,18}$/.test(value.channelId) && HEX32.test(value.uploadId) && validName(value.name) && Number.isSafeInteger(value.size) && value.size >= 0 && value.size <= MAX_SIZE && HEX64.test(value.sha256); }
function randomId(uploadId) { return bigInt(crypto.createHash('sha256').update('LUME_DRIVE_V1:' + uploadId).digest().readBigInt64LE().toString()); }
function parseMessage(message, channelId) {
  if (!(message instanceof Api.Message) || !Number.isSafeInteger(message.id) || message.id <= 0 || !(message.peerId instanceof Api.PeerChannel) || message.peerId.channelId.toString() !== channelId || typeof message.message !== 'string' || !message.message.startsWith(PREFIX) || Buffer.byteLength(message.message) > 4096) return null;
  let m; try { m = JSON.parse(message.message.slice(PREFIX.length)); } catch { return null; }
  if (!metadata(m) || m.channelId !== channelId || !(message.media instanceof Api.MessageMediaDocument) || !(message.media.document instanceof Api.Document) || message.media.document.size.toString() !== String(m.size)) return null;
  return { messageId: message.id, channelId, name: m.name, size: m.size, sha256: m.sha256, uploadId: m.uploadId };
}
function channelInfo(channel) {
  if (!(channel instanceof Api.Channel) || !channel.broadcast || channel.megagroup || channel.left || channel.kicked || channel.username || (channel.usernames || []).some(x => x.active) || !(channel.creator || channel.adminRights?.postMessages) || !channel.accessHash || typeof channel.title!=='string' || channel.title.length>256 || Buffer.byteLength(channel.title)>512) return null;
  return { id:channel.id.toString(),accessHash:channel.accessHash.toString(),title:channel.title };
}
async function noLinks(target, directory) {
  const resolved = path.resolve(target); let current = path.parse(resolved).root;
  for (const part of resolved.slice(current.length).split(path.sep).filter(Boolean)) {
    current = path.join(current, part); const stat = await fs.lstat(current);
    requireThat(!stat.isSymbolicLink(), 'LigaÃ§Ãµes no caminho da biblioteca nÃ£o sÃ£o permitidas.');
  }
  const stat = await fs.lstat(resolved);
  requireThat(directory ? stat.isDirectory() : stat.isFile(), 'Tipo de ficheiro inesperado.');
  return stat;
}
function factory(session, apiId, apiHash) {
  return new TelegramClient(new StringSession(session), apiId, apiHash, {
    baseLogger: new Logger('none'), requestRetries: 2, connectionRetries: 1, reconnectRetries: 0,
    autoReconnect: false, floodSleepThreshold: 0, downloadRetries: 1, maxConcurrentDownloads: 1,
    deviceModel: 'Lume Drive Desktop', appVersion: '0.7.2',
    downloadPool: { requestRetries: 0, requestDeadlineMs: 60000, download: { partSize: 524288, sessions: 1, inFlight: 2, maxSessions: 1, maxWindow: 2 }, upload: { partSize: 524288, sessions: 1, inFlight: 1, maxSessions: 1, maxWindow: 1 } }
  });
}
function safeError(err) {
  if (err instanceof SafeError) return { code: err.code, message: err.message };
  const known = {
    PHONE_CODE_INVALID: ['CODE_INVALID', 'CÃ³digo incorreto.'], PHONE_CODE_EXPIRED: ['CODE_EXPIRED', 'O cÃ³digo expirou; inicia novamente.'],
    PASSWORD_HASH_INVALID: ['PASSWORD_INVALID', 'Palavra-passe incorreta.'], API_ID_INVALID: ['API_INVALID', 'Credenciais da aplicaÃ§Ã£o invÃ¡lidas.'],
    PHONE_NUMBER_INVALID: ['PHONE_INVALID', 'NÃºmero de telefone invÃ¡lido.'], AUTH_KEY_UNREGISTERED: ['SESSION_INVALID', 'SessÃ£o invÃ¡lida; autentica novamente.'],
    SESSION_REVOKED: ['SESSION_INVALID', 'SessÃ£o revogada; autentica novamente.']
  };
  if (['CHANNEL_PRIVATE','CHAT_WRITE_FORBIDDEN','CHAT_ADMIN_REQUIRED','CHANNEL_INVALID'].includes(err?.errorMessage)) return {code:'STORAGE_INVALID',message:'O canal deve ser privado, permitir publicação e ter eliminação automática desativada.'};
  const entry = known[err?.errorMessage];
  if (entry) return { code: entry[0], message: entry[1] };
  if (/^FLOOD_WAIT_\d+$/.test(err?.errorMessage || '')) return { code: 'RATE_LIMIT', message: 'O Telegram pediu uma pausa. Tenta mais tarde.' };
  return { code: 'OPERATION_FAILED', message: 'NÃ£o foi possÃ­vel concluir a operaÃ§Ã£o. Verifica a ligaÃ§Ã£o e tenta novamente quando adequado.' };
}
class Adapter {
  constructor(root, makeClient = factory, passwordCheck = computeCheck) {
    requireThat(typeof root === 'string' && path.isAbsolute(root));
    this.root = path.resolve(root); this.makeClient = makeClient; this.passwordCheck = passwordCheck; this.client = null; this.state = 'disconnected'; this.userId = null; this.owned = new Set(); this.shareTargets=new Map(); this.shareExpires=0;
  }
  async stage() {
    await noLinks(this.root, true);
    const dir = path.join(this.root, 'telegram-staging');
    try { await fs.mkdir(dir); } catch (e) { if (e.code !== 'EEXIST') throw e; }
    await noLinks(dir, true);
    const name = crypto.randomBytes(16).toString('hex') + '.bin'; const target = path.join(dir, name);
    const handle = await fs.open(target, 'wx', 0o600); this.owned.add(target);
    return { name, target, handle };
  }
  async remove(target) { await fs.unlink(target).catch(e => { if (e.code !== 'ENOENT') throw e; }); this.owned.delete(target); }
  async disconnect() {
    if (this.client) { await this.client.disconnect(); this.client = null; }
    this.shareTargets.clear();this.shareExpires=0;
    this.state = 'disconnected'; this.userId = null; this.phone = this.phoneCodeHash = undefined;
    for (const target of this.owned) await this.remove(target);
    return { state: this.state };
  }
  async authorized(user) {
    user = user || await this.client.getMe();
    requireThat(user instanceof Api.User && !user.bot && /^\d+$/.test(user.id.toString()), 'Ã‰ necessÃ¡ria uma conta pessoal.');
    this.userId = user.id.toString(); this.state = 'authorized'; this.phone = this.phoneCodeHash = undefined;
    return { state: this.state, userId: this.userId, displayName: [user.firstName, user.lastName].filter(Boolean).join(' ') || this.userId, session: this.client.session.save() };
  }
  account(expected) { requireThat(this.state === 'authorized' && this.client && typeof expected === 'string' && expected === this.userId, 'A conta ativa nÃ£o corresponde Ã  conta autorizada para esta operaÃ§Ã£o.'); }
  async storage(r) {
    this.account(r.expectedUserId);
    const target=r.storage;
    if(!target || typeof target.id!=='string' || !/^[1-9]\d{0,18}$/.test(target.id) || typeof target.accessHash!=='string' || !/^-?\d{1,19}$/.test(target.accessHash)) fail('STORAGE_INVALID','Seleciona um canal privado vÃ¡lido.');
    const channel=new Api.InputChannel({channelId:bigInt(target.id),accessHash:bigInt(target.accessHash)});
    const full=await this.client.invoke(new Api.channels.GetFullChannel({channel}));
    const found=(full.chats||[]).find(x=>x.id?.toString()===target.id),info=channelInfo(found);
    if(!info || !(full.fullChat instanceof Api.ChannelFull) || full.fullChat.id?.toString()!==target.id || (full.fullChat.ttlPeriod || 0)!==0)fail('STORAGE_INVALID','O canal deve ser privado, permitir publicaÃ§Ã£o e ter eliminaÃ§Ã£o automÃ¡tica desativada.');
    return {info,peer:new Api.InputPeerChannel({channelId:bigInt(info.id),accessHash:bigInt(info.accessHash)})};
  }
  async findStorage(r) {
    this.account(r.expectedUserId);
    const marker='LUME_DRIVE_STORAGE_V1:'+this.userId;
    const dialogs=Array.from(await this.client.getDialogs({limit:500}));requireThat(dialogs.length<=500);
    const candidates=dialogs.map(x=>x.entity).filter(x=>x instanceof Api.Channel&&x.creator&&x.broadcast&&!x.megagroup&&!x.left&&x.accessHash);
    if(candidates.length>100)fail('STORAGE_CHOICE_REQUIRED','Seleciona o canal privado existente.');
    const matches=[];
    for(const channel of candidates) {
      let full;
      try {full=await this.client.invoke(new Api.channels.GetFullChannel({channel:new Api.InputChannel({channelId:channel.id,accessHash:channel.accessHash})}));}
      catch(e) {if(['CHANNEL_PRIVATE','CHANNEL_INVALID'].includes(e?.errorMessage))continue;throw e;}
      if(full.fullChat?.about===marker)matches.push(channel);
    }
    if(matches.length>1)fail('STORAGE_CHOICE_REQUIRED','Seleciona o canal privado existente.');
    if(matches.length===1)return {state:'found',storage:(await this.storage({...r,storage:channelInfo(matches[0])})).info};
    if(dialogs.length===500)fail('STORAGE_CHOICE_REQUIRED','Seleciona o canal privado existente.');
    return {state:'missing'};
  }
  async createStorage(r) {
    this.account(r.expectedUserId);
    // The host persists intent immediately before this operation, after discovery.
    // Omit the optional creation TTL. Verify auto-delete before selecting storage.
    let result;
    try {result=await this.client.invoke(new Api.channels.CreateChannel({broadcast:true,title:'Lume Drive',about:'LUME_DRIVE_STORAGE_V1:'+this.userId}),undefined,{maxRetryCount:0});}
    catch(e) {
      const reason=e?.errorMessage;
      if(['CHANNELS_TOO_MUCH','CHANNELS_ADMIN_LOCATED_TOO_MUCH','USER_RESTRICTED','TTL_PERIOD_INVALID','CHAT_TITLE_EMPTY','CHAT_ABOUT_TOO_LONG','API_ID_INVALID'].includes(reason))fail('STORAGE_NOT_CREATED_'+reason,'Canal não criado.');
      if(/^FLOOD_WAIT_\d+$/.test(reason||''))fail('STORAGE_NOT_CREATED_RATE_LIMIT','Canal não criado.');
      fail('STORAGE_CREATION_UNCERTAIN','Não foi possível confirmar a criação do canal.');
    }
    const created=(result?.chats||[]).filter(x=>x instanceof Api.Channel&&x.creator&&x.title==='Lume Drive'&&channelInfo(x));
    if(created.length!==1)fail('STORAGE_CREATION_UNCERTAIN','Não foi possível confirmar a criação do canal.');
    const info=channelInfo(created[0]);
    const full=await this.client.invoke(new Api.channels.GetFullChannel({channel:new Api.InputChannel({channelId:created[0].id,accessHash:created[0].accessHash})}));
    if(!(full.fullChat instanceof Api.ChannelFull)||full.fullChat.id.toString()!==info.id)fail('STORAGE_CREATION_UNCERTAIN','Não foi possível confirmar a criação do canal.');
    if((full.fullChat.ttlPeriod||0)!==0) {
      await this.client.invoke(new Api.messages.SetHistoryTTL({peer:new Api.InputPeerChannel({channelId:created[0].id,accessHash:created[0].accessHash}),period:0}),undefined,{maxRetryCount:0});
    }
    return (await this.storage({...r,storage:info})).info;
  }
  async handle(r, onProgress) {
    requireThat(r && typeof r === 'object' && !Array.isArray(r) && typeof r.op === 'string');
    switch (r.op) {
      case 'status': return { state: this.state, version: '0.7.2' };
      case 'disconnect': case 'exit': return this.disconnect();
      case 'auth-begin': {
        credentials(r); requireThat(typeof r.phone === 'string' && /^\+[1-9]\d{5,14}$/.test(r.phone));
        await this.disconnect(); this.client = this.makeClient('', r.apiId, r.apiHash); await this.client.connect();
        const response = await this.client.invoke(new Api.auth.SendCode({ phoneNumber: r.phone, apiId: r.apiId, apiHash: r.apiHash, settings: new Api.CodeSettings({}) }));
        if (!(response instanceof Api.auth.SentCode) || ![Api.auth.SentCodeTypeApp, Api.auth.SentCodeTypeSms, Api.auth.SentCodeTypeCall].some(Type => response.type instanceof Type)) {
          await this.disconnect(); fail('AUTH_UNSUPPORTED', 'Este mÃ©todo de autenticaÃ§Ã£o nÃ£o Ã© suportado. Usa uma conta existente com cÃ³digo por Telegram, SMS ou chamada.');
        }
        this.phone = r.phone; this.phoneCodeHash = response.phoneCodeHash; this.state = 'code'; return { state: this.state };
      }
      case 'auth-code': {
        requireThat(this.state === 'code' && typeof r.code === 'string' && /^\d{3,12}$/.test(r.code));
        let response;
        try { response = await this.client.invoke(new Api.auth.SignIn({ phoneNumber: this.phone, phoneCodeHash: this.phoneCodeHash, phoneCode: r.code })); }
        catch (e) { if (e.errorMessage === 'SESSION_PASSWORD_NEEDED') { this.state = 'password'; return { state: this.state }; } throw e; }
        if (!(response instanceof Api.auth.Authorization)) fail('AUTH_UNSUPPORTED', 'A criaÃ§Ã£o de contas nÃ£o Ã© suportada.');
        return this.authorized(response.user);
      }
      case 'auth-password': {
        requireThat(this.state === 'password' && typeof r.password === 'string' && r.password.length > 0 && r.password.length <= 1024);
        const config = await this.client.invoke(new Api.account.GetPassword());
        const response = await this.client.invoke(new Api.auth.CheckPassword({ password: await this.passwordCheck(config, r.password) }));
        if (!(response instanceof Api.auth.Authorization)) fail('AUTH_UNSUPPORTED', 'Resposta de autenticaÃ§Ã£o nÃ£o suportada.');
        return this.authorized(response.user);
      }
      case 'connect': {
        credentials(r); requireThat(typeof r.session === 'string' && r.session.length > 0 && r.session.length <= 10000);
        await this.disconnect(); this.client = this.makeClient(r.session, r.apiId, r.apiHash); await this.client.connect();
        if (!await this.client.isUserAuthorized()) { await this.disconnect(); fail('SESSION_INVALID', 'SessÃ£o invÃ¡lida; autentica novamente.'); }
        return this.authorized();
      }
      case 'channels': {
        this.account(r.expectedUserId);const dialogs=Array.from(await this.client.getDialogs({limit:500}));requireThat(dialogs.length<=500);
        const channels=dialogs.map(x=>channelInfo(x.entity)).filter(Boolean);
        return {items:channels.slice(0,100),examined:dialogs.length,hasMore:dialogs.length===500||channels.length>100};
      }
      case 'verify-storage': return (await this.storage(r)).info;
      case 'find-storage': return this.findStorage(r);
      case 'create-storage': return this.createStorage(r);
      case 'list': {
        const destination=await this.storage(r); const offsetId = r.offsetId === undefined ? 0 : r.offsetId;
        requireThat(Number.isSafeInteger(offsetId) && offsetId >= 0 && offsetId <= 2147483647);
        const messages = await this.client.getMessages(destination.peer, { limit: 50, offsetId });
        const raw = Array.from(messages); requireThat(raw.length <= 50);
        const ids = raw.map(m => m.id).filter(id => Number.isSafeInteger(id) && id > 0 && (!offsetId || id < offsetId));
        if (raw.length && ids.length !== raw.length) fail('REMOTE_INVALID', 'A paginaÃ§Ã£o devolvida nÃ£o Ã© vÃ¡lida.');
        return { items: raw.map(m => parseMessage(m, destination.info.id)).filter(Boolean), nextOffset: ids.length ? Math.min(...ids) : 0, hasMore: raw.length === 50 };
      }
      case 'upload': return this.upload(r, onProgress);
      case 'download': return this.download(r);
      case 'preview': return this.download(r,true);
      case 'share-targets': return this.targets(r);
      case 'share': return this.share(r);
      default: fail('INVALID_REQUEST', 'OperaÃ§Ã£o desconhecida.');
    }
  }
  async upload(r, onProgress) {
    const context = { sent: false, onProgress };
    try { return await this.uploadImpl(r, context); }
    catch (e) {
      if (context.sent) fail('UPLOAD_UNCERTAIN', 'O envio pode ter sido concluÃ­do. Atualiza a lista e verifica antes de voltar a enviar.');
      fail('UPLOAD_NOT_SENT', safeError(e).message);
    }
  }
  async uploadImpl(r, context) {
    const destination=await this.storage(r);
    const meta = { version: 2, channelId:destination.info.id,uploadId: r.uploadId, name: r.name, size: r.size, sha256: r.sha256 };
    requireThat(metadata(meta));let source;
    let lastPhase, lastBytes=-1, lastTime=0;
    const report=(phase,sentBytes)=>{
      if(typeof context.onProgress!=='function')return;
      sentBytes=Math.max(0,Math.min(r.size,Math.floor(sentBytes)));const now=Date.now();
      if(phase===lastPhase&&(sentBytes<=lastBytes||(now-lastTime<250&&sentBytes!==r.size)))return;
      lastPhase=phase;lastBytes=sentBytes;lastTime=now;context.onProgress({phase,sentBytes,totalBytes:r.size});
    };
    report('preparing',0);
    if(r.linkedId!=null){
      requireThat(HEX32.test(r.linkedId)&&r.blobName==null);const catalogPath=path.join(this.root,'catalog.json');const catalogStat=await noLinks(catalogPath,false);requireThat(catalogStat.size<=16*1024*1024);
      const catalog=JSON.parse(await fs.readFile(catalogPath,'utf8'));requireThat(catalog.Version===1&&Array.isArray(catalog.Items)&&catalog.Items.length<=10000);
      const entries=catalog.Items.filter(x=>x?.Id===r.linkedId);requireThat(entries.length===1);const item=entries[0];
      requireThat(item.Kind==='file'&&!item.Trashed&&item.BlobName==null&&item.Name===r.name&&item.Size===r.size&&item.Sha256===r.sha256&&typeof item.SourcePath==='string'&&path.isAbsolute(item.SourcePath));
      source=path.resolve(item.SourcePath);const relative=path.relative(this.root,source);requireThat(relative==='..'||relative.startsWith('..'+path.sep)||path.isAbsolute(relative));
    }else{requireThat(typeof r.blobName==='string'&&/^[a-f0-9]{32}\.bin$/.test(r.blobName));source=path.join(this.root,'blobs',r.blobName);}
    const stat = await noLinks(source, false);
    requireThat(stat.size === r.size && stat.size <= MAX_SIZE, 'O ficheiro local foi alterado.');
    const stage = await this.stage(); let input; let sent = false;
    try {
      input = await fs.open(source, 'r'); const opened = await input.stat();
      requireThat(opened.isFile() && opened.size === stat.size && opened.ino === stat.ino && opened.dev === stat.dev);
      const hash = crypto.createHash('sha256'); let total = 0; const buffer = Buffer.alloc(1024 * 1024);
      while (true) {
        const { bytesRead } = await input.read(buffer, 0, buffer.length, null); if (!bytesRead) break;
        total += bytesRead; requireThat(total <= r.size && total <= MAX_SIZE, 'O ficheiro local foi alterado.');
        hash.update(buffer.subarray(0, bytesRead)); await stage.handle.writeFile(buffer.subarray(0, bytesRead));report('preparing',total);
      }
      await input.close(); input = null; await stage.handle.close();
      requireThat(total === r.size && hash.digest('hex') === r.sha256, 'O conteÃºdo local nÃ£o corresponde ao resumo SHA-256.');
      const presentation = await inspectMedia(stage.target);
      const attributes = [new Api.DocumentAttributeFilename({ fileName: r.name }), ...presentation.attributes.map(a => a.kind === 'audio' ? new Api.DocumentAttributeAudio({duration:a.duration,title:a.title,performer:a.performer}) : new Api.DocumentAttributeVideo({duration:a.duration,w:a.w,h:a.h}))];
      const partSize=getAppropriatedPartSize(bigInt(r.size))*1024,partCount=Math.ceil(r.size/partSize);
      report('uploading',0);
      const file = await this.client.uploadFile({ file: new CustomFile(r.name, r.size, stage.target), workers: 1, maxBufferSize: 1024 * 1024, onProgress:fraction=>{if(Number.isFinite(fraction))report('uploading',Math.round(Math.max(0,Math.min(1,fraction))*partCount)*partSize);} });
      report('confirming',r.size);
      const fresh=await this.storage(r);
      const request = new Api.messages.SendMedia({ peer: fresh.peer, media: new Api.InputMediaUploadedDocument({ file, mimeType: presentation.mimeType, attributes, forceFile: presentation.forceFile }), message: PREFIX + JSON.stringify(meta), randomId: randomId(r.uploadId) });
      sent = true; context.sent = true;
      const response = await this.client.invoke(request, undefined, { maxRetryCount: 0 });
      const matches = (response.updates || []).map(u => u.message).map(m => parseMessage(m, destination.info.id)).filter(m => m && m.uploadId === r.uploadId && m.sha256 === r.sha256 && m.size === r.size && m.name === r.name);
      if (matches.length !== 1) fail('UPLOAD_UNCERTAIN', 'O envio pode ter sido concluÃ­do. Atualiza a lista e verifica antes de voltar a enviar.');
      return { messageId: matches[0].messageId, channelId:destination.info.id,uploadId: r.uploadId, sha256: r.sha256, size: r.size };
    } catch (e) {
      if (sent) fail('UPLOAD_UNCERTAIN', 'O envio pode ter sido concluÃ­do. Atualiza a lista e verifica antes de voltar a enviar.');
      throw e;
    } finally {
      if (input) await input.close(); await stage.handle.close();
      try { await this.remove(stage.target); } catch (e) { if (sent) fail('UPLOAD_UNCERTAIN', 'O envio pode ter sido concluÃ­do, mas a limpeza local falhou. Verifica a lista antes de repetir.'); throw e; }
    }
  }
  async previewStage(id) {
    requireThat(HEX32.test(id));const directory=path.join(this.root,'preview-cache',id);await noLinks(directory,true);
    const owner=path.join(directory,'owner.txt');const stat=await noLinks(owner,false);requireThat(stat.size<=128&&await fs.readFile(owner,'utf8')==='LUME_PREVIEW_V1:'+id);
    const target=path.join(directory,'payload.bin');const handle=await fs.open(target,'wx',0o600);this.owned.add(target);return {target,handle,name:'payload.bin'};
  }
  async targets(r) {
    this.account(r.expectedUserId);this.shareTargets.clear();const dialogs=Array.from(await this.client.getDialogs({limit:200}));const items=[];
    for(const dialog of dialogs){const x=dialog.entity;let peer,key,title;
      if(x instanceof Api.User&&!x.deleted&&!x.bot&&(x.self||x.accessHash)){key='user:'+x.id;title=[x.firstName,x.lastName].filter(Boolean).join(' ')||key;peer=x.self?new Api.InputPeerSelf():new Api.InputPeerUser({userId:x.id,accessHash:x.accessHash});}
      else if(x instanceof Api.Chat&&!x.left&&!x.kicked&&!x.deactivated&&!x.migratedTo){key='chat:'+x.id;title=x.title;peer=new Api.InputPeerChat({chatId:x.id});}
      else if(x instanceof Api.Channel&&!x.left&&!x.kicked&&x.accessHash&&(x.megagroup||x.creator||x.adminRights?.postMessages)){key='channel:'+x.id;title=x.title;peer=new Api.InputPeerChannel({channelId:x.id,accessHash:x.accessHash});}
      if(!peer||!title||this.shareTargets.has(key))continue;
      this.shareTargets.set(key,peer);items.push({key,title:String(title).slice(0,96)});
    }
    this.shareExpires=Date.now()+5*60*1000;return {items,hasMore:dialogs.length===200};
  }
  async share(r) {
    let destination,peer,id;
    try {
      destination=await this.storage(r);requireThat(HEX32.test(r.shareId)&&HEX32.test(r.uploadId)&&Number.isSafeInteger(r.messageId)&&r.messageId>0);
      peer=this.shareTargets.get(r.targetKey);requireThat(peer&&Date.now()<this.shareExpires);
      const messages=await this.client.getMessages(destination.peer,{ids:[r.messageId]});const selected=messages.length===1?parseMessage(messages[0],destination.info.id):null;
      requireThat(selected&&selected.uploadId===r.uploadId&&selected.messageId===r.messageId&&!messages[0].noforwards);
      id=bigInt(crypto.createHash('sha256').update('LUME_DRIVE_SHARE_V1:'+r.shareId).digest().readBigInt64LE().toString());
    } catch {fail('SHARE_NOT_SENT','A partilha não foi enviada. Atualiza os destinos e verifica as permissões.');}
    let result;
    try {result=await this.client.invoke(new Api.messages.ForwardMessages({fromPeer:destination.peer,id:[r.messageId],randomId:[id],toPeer:peer,dropAuthor:true,dropMediaCaptions:true}),undefined,{maxRetryCount:0});}
    catch(e){if(['CHAT_FORWARDS_RESTRICTED','CHAT_WRITE_FORBIDDEN','USER_BANNED_IN_CHANNEL','CHAT_ADMIN_REQUIRED','PEER_ID_INVALID','MESSAGE_ID_INVALID','USER_IS_BLOCKED','YOU_BLOCKED_USER','CHAT_SEND_MEDIA_FORBIDDEN'].includes(e?.errorMessage))fail('SHARE_NOT_SENT','A partilha não foi enviada. Atualiza os destinos e verifica as permissões.');fail('SHARE_UNCERTAIN','Resultado da partilha incerto. Confirma na conversa de destino antes de repetir.');}
    const receipt=(result?.updates||[]).find(x=>x instanceof Api.UpdateMessageID&&x.randomId?.toString()===id.toString()&&Number.isSafeInteger(x.id)&&x.id>0);
    if(!receipt)fail('SHARE_UNCERTAIN','Resultado da partilha incerto. Confirma na conversa de destino antes de repetir.');return {messageId:receipt.id};
  }
  async download(r,temporary=false) {
    const destination=await this.storage(r); requireThat(Number.isSafeInteger(r.messageId) && r.messageId > 0 && r.messageId <= 2147483647 && HEX32.test(r.uploadId));
    const messages = await this.client.getMessages(destination.peer, { ids: [r.messageId] });
    requireThat(messages.length === 1); const m = parseMessage(messages[0], destination.info.id);
    if (!m || m.uploadId !== r.uploadId || m.messageId !== r.messageId) fail('REMOTE_INVALID', 'O ficheiro remoto nÃ£o corresponde ao registo selecionado.');
    const stage = temporary?await this.previewStage(r.previewId):await this.stage(); const hash = crypto.createHash('sha256'); let total = 0; let success = false;
    try {
      const writer = { write: async data => { requireThat(Buffer.isBuffer(data)); total += data.length; if (total > m.size || total > MAX_SIZE) fail('REMOTE_INVALID', 'O tamanho remoto excede o limite.'); hash.update(data); await stage.handle.writeFile(data); } };
      await this.client.downloadMedia(messages[0], { outputFile: writer });
      await stage.handle.close();
      if (total !== m.size || hash.digest('hex') !== m.sha256) fail('HASH_MISMATCH', 'O ficheiro recebido nÃ£o passou a verificaÃ§Ã£o SHA-256.');
      success = true; if(!temporary)this.owned.delete(stage.target);
      return { name: m.name, sha256: m.sha256, size: m.size, stagingName: stage.name };
    } finally { await stage.handle.close(); if (!success) await this.remove(stage.target); }
  }
}
module.exports = { Adapter, SafeError, safeError, parseMessage, channelInfo,randomId, MAX_SIZE, PREFIX, factory };
