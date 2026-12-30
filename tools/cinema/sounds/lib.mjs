// What make.mjs works with: sound as one or two Float32Arrays, 48000 samples a second.
import { execFileSync } from 'child_process';
import fs from 'fs';
export const RATE = 48000;
export const FFMPEG = process.env.FFMPEG || 'ffmpeg';
export const db = v => 20 * Math.log10(Math.max(1e-9, v)), power = d => 10 ** (d / 20);
const kept = {};
/// A recording, one array for each channel.
export function load(file, channels = 1, from = 0, seconds = 0) {
  const key = [file, channels, from, seconds].join('|'); if (kept[key]) return kept[key];
  const cut = [...(from ? ['-ss', String(from)] : []), ...(seconds ? ['-t', String(seconds)] : [])];
  const b = execFileSync(FFMPEG, ['-v', 'error', ...cut, '-i', file, '-ac', String(channels), '-ar', String(RATE), '-f', 'f32le', '-'], { maxBuffer: 1 << 30 });
  const all = new Float32Array(b.buffer.slice(b.byteOffset, b.byteOffset + (b.length & ~3)));
  if (channels === 1) return kept[key] = [all];
  const n = Math.floor(all.length / channels), out = Array.from({ length: channels }, () => new Float32Array(n));
  for (let i = 0; i < n; i++) for (let c = 0; c < channels; c++) out[c][i] = all[i * channels + c];
  return kept[key] = out;
}
export function saveWav(file, chans) {
  const n = chans[0].length, c = chans.length, b = Buffer.alloc(44 + n * 2 * c);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 2 * c, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(c, 22);
  b.writeUInt32LE(RATE, 24); b.writeUInt32LE(RATE * 2 * c, 28); b.writeUInt16LE(2 * c, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(n * 2 * c, 40);
  let p = 44; for (let i = 0; i < n; i++) for (let k = 0; k < c; k++) { b.writeInt16LE(Math.max(-32768, Math.min(32767, Math.round(chans[k][i] * 32767))), p); p += 2; }
  fs.writeFileSync(file, b);
}
export function fft(re, im) {
  const n = re.length;
  for (let i = 1, j = 0; i < n; i++) { let bit = n >> 1; for (; j & bit; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { let t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
  for (let len = 2; len <= n; len <<= 1) { const a = -2 * Math.PI / len, half = len >> 1;
    for (let k = 0; k < half; k++) { const c = Math.cos(a * k), s = Math.sin(a * k);
      for (let i = k; i < n; i += len) { const j = i + half, r = re[j] * c - im[j] * s, m = re[j] * s + im[j] * c; re[j] = re[i] - r; im[j] = im[i] - m; re[i] += r; im[i] += m; } } }
}
export function spectrum(x, from, len) {
  let n = 8192; while (n < len) n <<= 1;
  const re = new Float64Array(n), im = new Float64Array(n);
  for (let i = 0; i < len; i++) re[i] = (x[from + i] || 0) * (0.5 - 0.5 * Math.cos(2 * Math.PI * i / len));
  fft(re, im); const p = new Float64Array(n / 2); for (let i = 0; i < n / 2; i++) p[i] = re[i] * re[i] + im[i] * im[i]; p.n = n; return p;
}
/// Share of the energy in each octave, dB below the whole
export function bands(p) {
  let all = 0; for (const v of p) all += v;
  return [31, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000].map(f => { let s = 0; for (let i = Math.ceil(f / Math.SQRT2 * p.n / RATE); i < Math.min(p.length, f * Math.SQRT2 * p.n / RATE); i++) s += p[i]; return Math.round(10 * Math.log10(s / all + 1e-9)); });
}
export function envelope(x, ms = 5) { const w = Math.round(RATE * ms / 1000), e = new Float32Array(Math.floor(x.length / w)); for (let i = 0; i < e.length; i++) { let s = 0; for (let k = 0; k < w; k++) s += x[i * w + k] ** 2; e[i] = Math.sqrt(s / w); } e.step = w; return e; }
export function onsets(x, { over = 10, floor = -55, gap = 0.12, ms = 4 } = {}) {
  const e = envelope(x, ms), out = []; let last = -1e9; const back = Math.round(60 / ms);
  for (let i = 1; i < e.length; i++) { let before = 0; for (let k = 2; k <= back; k++) before += e[i - k] ?? 0; before /= back - 1;
    if (db(e[i]) > floor && db(e[i]) - db(before + 1e-6) > over && (i - last) * ms / 1000 > gap) { out.push(i * e.step / RATE); last = i; } }
  return out;
}
export function filter(x, [b0, b1, b2, a0, a1, a2]) { const y = new Float32Array(x.length); let x1 = 0, x2 = 0, y1 = 0, y2 = 0; for (let i = 0; i < x.length; i++) { const v = (b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; } return y; }
const w = f => 2 * Math.PI * f / RATE;
export const low = (x, f, q = 0.707) => { const c = Math.cos(w(f)), s = Math.sin(w(f)) / (2 * q); return filter(x, [(1 - c) / 2, 1 - c, (1 - c) / 2, 1 + s, -2 * c, 1 - s]); };
export const high = (x, f, q = 0.707) => { const c = Math.cos(w(f)), s = Math.sin(w(f)) / (2 * q); return filter(x, [(1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + s, -2 * c, 1 - s]); };
export const bell = (x, f, q, g) => { const c = Math.cos(w(f)), s = Math.sin(w(f)) / (2 * q), a = 10 ** (g / 40); return filter(x, [1 + s * a, -2 * c, 1 - s * a, 1 + s / a, -2 * c, 1 - s / a]); };
export const shelfHigh = (x, f, g) => { const A = 10 ** (g / 40), c = Math.cos(w(f)), s = Math.sin(w(f)) / 2 * Math.SQRT2, r = 2 * Math.sqrt(A) * s; return filter(x, [A * ((A + 1) + (A - 1) * c + r), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - r), (A + 1) - (A - 1) * c + r, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - r]); };
/// K-weighted loudness (as in LUFS): of the loudest `window` seconds, or of the whole
export function loudness(chans, window = 0) {
  let s2 = null; for (const x of chans) { const k = filter(filter(x, [1.53512485958697, -2.69169618940638, 1.19839281085285, 1, -1.69065929318241, 0.73248077421585]), [1, -2, 1, 1, -1.99004745483398, 0.99007225036621]); s2 ??= new Float64Array(k.length); for (let i = 0; i < k.length; i++) s2[i] += k[i] * k[i]; }
  if (!window) { let s = 0; for (const v of s2) s += v; return -0.691 + 10 * Math.log10(s / s2.length + 1e-12); }
  const n = Math.round(RATE * window); let s = 0, top = 0; for (let i = 0; i < s2.length + n; i++) { s += (s2[i] ?? 0) - (s2[i - n] ?? 0); if (s > top) top = s; } return -0.691 + 10 * Math.log10(top / n + 1e-12);
}
