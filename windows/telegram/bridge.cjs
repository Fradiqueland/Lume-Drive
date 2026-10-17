'use strict';
// Third-party diagnostics must never enter the secret-bearing stdio protocol.
for (const key of ['log', 'info', 'warn', 'error', 'debug', 'trace']) console[key] = () => {};
const { Adapter, safeError } = require('./adapter.cjs');
const MAX_FRAME = 65536;
let adapter;
try {
  if (process.argv.length !== 4 || process.argv[2] !== '--library-root') throw new Error();
  adapter = new Adapter(process.argv[3]);
} catch { process.exitCode = 2; }
if (adapter) {
  let pending = Buffer.alloc(0); let stopped = false; let chain = Promise.resolve();
  const write = value => {
    let output = JSON.stringify(value);
    if (Buffer.byteLength(output) > 131072) output = JSON.stringify({ id: value.id, ok: false, error: { code: 'RESPONSE_TOO_LARGE', message: 'Resposta demasiado grande.' } });
    process.stdout.write(output + '\n');
  };
  const close = () => { stopped = true; process.stdin.pause(); chain = chain.then(() => adapter.disconnect()).catch(() => { process.exitCode = 1; }); chain.finally(() => { process.stdin.destroy(); }); };
  async function consume() {
    while (!stopped) {
      const end = pending.indexOf(10); if (end < 0) break;
      const line = pending.subarray(0, end); pending = pending.subarray(end + 1);
      let request; let id = '';
      try {
        request = JSON.parse(line.toString('utf8'));
        if (typeof request?.id !== 'string' || !/^[A-Za-z0-9_-]{1,64}$/.test(request.id)) throw new Error();
        id = request.id;
      } catch { write({ id, ok: false, error: { code: 'INVALID_FRAME', message: 'Pedido JSON inválido.' } }); continue; }
      let active=true;
      try { write({ id, ok: true, result: await adapter.handle(request,progress=>{if(active)write({id,event:'upload-progress',...progress});}) }); }
      catch (e) { write({ id, ok: false, error: safeError(e) }); }
      finally { active=false; }
      if (request.op === 'exit') { stopped = true; process.stdin.destroy(); return; }
    }
    if (!stopped) process.stdin.resume();
  }
  process.stdin.on('data', chunk => {
    process.stdin.pause();
    if (pending.length + chunk.length > MAX_FRAME) { write({ id: '', ok: false, error: { code: 'FRAME_TOO_LARGE', message: 'Pedido demasiado grande.' } }); close(); return; }
    pending = Buffer.concat([pending, chunk]); chain = chain.then(consume).catch(close);
  });
  process.stdin.on('end', () => { chain = chain.then(() => adapter.disconnect()).catch(() => { process.exitCode = 1; }).finally(() => { stopped = true; process.stdin.destroy(); }); });
  process.once('SIGINT', close); process.once('SIGTERM', close);
  process.stdin.on('error', close);
  process.stdout.on('error', close);
}
