'use strict';
// Read only the verified temporary upload snapshot. Never transcode its bytes.
const { Worker, isMainThread, parentPort, workerData } = require('node:worker_threads');
const fallback = () => ({ mimeType: 'application/octet-stream', forceFile: true, attributes: [] });
const duration = n => Number.isFinite(n) && n > 0 && n < 2147483647;
const text = value => typeof value === 'string' ? value.replace(/[\u0000-\u001f\u007f]/g, '').slice(0, 128) : undefined;

async function inspect(file) {
  const { fileTypeFromFile } = await import('file-type');
  const type = await fileTypeFromFile(file);
  if (!type) return fallback();
  const result = { mimeType: type.mime, forceFile: true, attributes: [] };
  if (/^(image\/(png|jpeg|webp|gif)|application\/pdf)$/.test(type.mime)) {
    result.forceFile = false; // A document keeps original bytes, unlike a compressed Telegram photo.
    return result;
  }
  if (!/^(audio\/|video\/)/.test(type.mime)) return fallback();
  const { parseFile, TrackType } = await import('music-metadata');
  const metadata = await parseFile(file, { duration: true, skipCovers: true });
  const tracks = metadata.format.trackInfo || [];
  const video = tracks.find(t => t.type === TrackType.video);
  if (video) {
    // Only MP4/H.264 is advertised as an inline video. Other codecs keep a file attachment.
    const w = video.video?.displayWidth || video.video?.pixelWidth;
    const h = video.video?.displayHeight || video.video?.pixelHeight;
    const seconds = video.duration || metadata.format.duration;
    if (type.mime !== 'video/mp4' || !/^avc[13]$/.test(video.codecId || '') || !duration(seconds) ||
        !Number.isInteger(w) || !Number.isInteger(h) || w < 1 || h < 1 || w > 16384 || h > 16384) return result;
    result.forceFile = false;
    // No streaming promise: MP4 may have its index at the end. The client can cache it first.
    result.attributes.push({ kind: 'video', duration: seconds, w, h });
  } else {
    const seconds = metadata.format.duration;
    if (!duration(seconds) || !tracks.some(t => t.type === TrackType.audio) || !/^audio\//.test(type.mime)) return result;
    result.forceFile = false;
    result.attributes.push({ kind: 'audio', duration: Math.max(1, Math.ceil(seconds)), title: text(metadata.common.title), performer: text(metadata.common.artist) });
  }
  return result;
}

function inspectMedia(file) {
  return new Promise(resolve => {
    let worker, timer, settled = false;
    const finish = async value => {
      if (settled) return; settled = true; clearTimeout(timer);
      if (worker) { try { await worker.terminate(); } catch {} }
      resolve(value);
    };
    try {
      worker = new Worker(__filename, { workerData: { file }, resourceLimits: { maxOldGenerationSizeMb: 96, maxYoungGenerationSizeMb: 16 }, stdout: true, stderr: true });
      worker.stdout.resume(); worker.stderr.resume();
      timer = setTimeout(() => finish(fallback()), 15000);
      worker.once('message', finish);
      worker.once('error', () => finish(fallback()));
      worker.once('exit', () => finish(fallback()));
    } catch { finish(fallback()); }
  });
}
if (!isMainThread) inspect(workerData.file).then(value => parentPort.postMessage(value), () => parentPort.postMessage(fallback()));
module.exports = { inspectMedia };
