// Serves this folder on this PC only, for what a made-up address can't do (video files).
import { createServer } from 'node:http';
import { createReadStream, statSync } from 'node:fs';
import { join, extname } from 'node:path';
const port = +(process.argv[2] || 8931), root = process.argv[3] || import.meta.dirname;
const types = { '.html': 'text/html; charset=utf-8', '.mp4': 'video/mp4', '.webm': 'video/webm' };
createServer((q, r) => {
  const file = join(root, decodeURIComponent(new URL(q.url, 'http://x').pathname).replace(/\.\./g, ''));
  let size; try { size = statSync(file).size; } catch { r.writeHead(404).end(); return; }
  const h = { 'Content-Type': types[extname(file)] || 'application/octet-stream', 'Accept-Ranges': 'bytes', 'Access-Control-Allow-Origin': '*' };
  const m = /bytes=(\d+)-(\d*)/.exec(q.headers.range || '');
  if (m) { const a = +m[1], b = m[2] ? +m[2] : size - 1; r.writeHead(206, { ...h, 'Content-Range': `bytes ${a}-${b}/${size}`, 'Content-Length': b - a + 1 }); createReadStream(file, { start: a, end: b }).pipe(r); }
  else { r.writeHead(200, { ...h, 'Content-Length': size }); createReadStream(file).pipe(r); }
}).listen(port, '127.0.0.1');
