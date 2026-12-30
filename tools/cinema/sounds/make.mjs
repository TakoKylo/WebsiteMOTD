// Makes what the cinema sounds like: recordings from freesound.org (all CC0, see README.md), cut, cleaned, brought
// to a loudness and, where they go on for ever, closed to a ring. The arcade and the air of the hall are made of nothing.
//   node make.mjs [name...]     into out, with a table of what came out
import fs from 'fs';
import path from 'path';
import { load, saveWav, spectrum, bands, envelope, loudness, low, high, bell, shelfHigh, db, power, RATE } from './lib.mjs';
const here = path.dirname(new URL(import.meta.url).pathname).replace(/^\/([A-Za-z]:)/, '$1');
const only = process.argv.slice(2), sounds = {};
const source = (id, channels = 1, from = 0, seconds = 0) => load(`${here}/sources/${id}.mp3`, channels, from, seconds);
const make = (name, target, window, how) => { if (!only.length || only.some(o => name.startsWith(o))) sounds[name] = { target, window, how }; };

// ---- tools ----
const each = (chans, how) => chans.map(how);
const samples = s => Math.round(s * RATE);
function part(x, from, seconds) { const y = new Float32Array(samples(seconds)), a = samples(from); for (let i = Math.max(0, -a); i < y.length && a + i < x.length; i++) y[i] = x[a + i]; return y; }
function mix(...list) {     // [channels, dB, later by seconds]
  const n = Math.max(...list.map(([c, , late = 0]) => c[0].length + samples(late))), many = Math.max(...list.map(([c]) => c.length));
  const out = Array.from({ length: many }, () => new Float32Array(n));
  for (const [c, d = 0, late = 0] of list) { const g = power(d), s = samples(late); out.forEach((o, k) => { const x = c[k % c.length]; for (let i = 0; i < x.length; i++) o[i + s] += x[i] * g; }); }
  return out;
}
const gain = (chans, d) => each(chans, x => x.map(v => v * power(d)));
/// To a loudness: of all of it, or of its loudest moment
const level = (chans, target, window = 0) => gain(chans, target - loudness(chans, window));
function fade(x, rise, fall, bend = 1) { const y = x.slice(), a = samples(rise), b = samples(fall); for (let i = 0; i < a && i < y.length; i++) y[i] *= Math.sin(Math.PI / 2 * i / a) ** 2; for (let i = 0; i < b && i < y.length; i++) y[y.length - 1 - i] *= (Math.sin(Math.PI / 2 * i / b) ** 2) ** bend; return y; }
function pitched(x, by) {       // 0.9 is deeper and longer
  if (by === 1) return x; if (by > 1) x = low(low(x, RATE / 2 / by * 0.9), RATE / 2 / by * 0.9);
  const y = new Float32Array(Math.floor(x.length / by)), n = 16;
  for (let i = 0; i < y.length; i++) { const at = i * by, k0 = Math.floor(at); let v = 0; for (let k = k0 - n + 1; k <= k0 + n; k++) { const d = at - k; if (k < 0 || k >= x.length) continue; v += x[k] * (d === 0 ? 1 : Math.sin(Math.PI * d) / (Math.PI * d)) * (0.5 + 0.5 * Math.cos(Math.PI * d / n)); } y[i] = v; }
  return y;
}
/// A stretch that goes on for ever: its end runs into its beginning. With a hum in it, the length is chosen so that the waves meet.
function ring(chans, from, seconds, cross, hums = false) {
  const a = samples(from), x = samples(cross); let n = samples(seconds), best = 0;
  const like = m => { let s = 0, p = 0, q = 0; const c = chans[0]; for (let i = 0; i < x; i += 3) { const u = c[a + i], v = c[a + m + i]; s += u * v; p += u * u; q += v * v; } return s / Math.sqrt(p * q + 1e-20); };
  if (hums) { let at = n; for (let m = n - samples(0.03); m < n + samples(0.03); m++) { const r = like(m); if (r > best) { best = r; at = m; } } n = at; }
  if (a + n + x > chans[0].length) throw new Error('too short for a ring: ' + chans[0].length / RATE);
  const out = each(chans, c => { const y = c.slice(a, a + n); for (let i = 0; i < x; i++) { const t = Math.PI / 2 * i / x, u = Math.sin(t), v = Math.cos(t), g = 1 / Math.sqrt(1 + 2 * u * v * Math.max(0, best)); y[i] = (c[a + i] * u + c[a + n + i] * v) * g; } return y; });
  out.alike = best; return out;
}
function random(seed) { return () => { seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
/// What sticks out above -1.5 dB is rounded off, as a tape would.
const round = x => { const limit = power(-1.5), knee = limit * 0.7; return x.map(v => { const m = Math.abs(v); return m <= knee ? v : Math.sign(v) * (knee + (limit - knee) * Math.tanh((m - knee) / (limit - knee))); }); };

/// Loud and soft closer together: for music that only goes on in the background.
function even(chans, to, ratio) {
  const ms = 50, e = chans.map(c => envelope(c, ms)), step = e[0].step, n = e[0].length, d = []; let now = -60;
  for (let i = 0; i < n; i++) { const v = db(Math.sqrt(e.reduce((s, x) => s + x[i] ** 2, 0) / e.length)); now += (v - now) * (v > now ? 0.35 : 0.05); d.push(now > to ? (to - now) * (1 - 1 / ratio) : 0); }
  return each(chans, c => c.map((v, i) => { const at = i / step - 0.5, k = Math.floor(at), f = at - k, a = d[Math.max(0, Math.min(n - 1, k))], b = d[Math.max(0, Math.min(n - 1, k + 1))]; return v * power(a + (b - a) * f); }));
}

/// The hammers and the low strings step back: struck hard they thump, and through a wall nothing else of them is left.
function gentle(chans, { split = 280, limit = -34, lower = 6, strike = 0.6, most = 7 } = {}) {
  const ms = 4, lows = each(chans, x => low(low(high(high(x, 125), 125), split), split)), highs = each(chans, x => high(high(x, split), split));
  // How loud both channels are together, 4 ms at a time
  const together = list => { const e = list.map(x => envelope(x, ms)); return e[0].map((_, i) => Math.sqrt(e.reduce((s, x) => s + x[i] ** 2, 0) / e.length)); };
  // Down before the blow comes, up again slowly
  const follow = (want, up) => { const n = want.length, d = new Float32Array(n); for (let i = 0; i < n; i++) { let m = 0; for (let k = -1; k <= 3; k++) m = Math.min(m, want[Math.max(0, Math.min(n - 1, i + k))]); d[i] = m; } for (let i = 1; i < n; i++) d[i] = Math.min(d[i], d[i - 1] + (0 - d[i - 1]) * ms / up); return d; };
  const apply = (list, d) => each(list, x => x.map((v, i) => { const at = i / (RATE * ms / 1000) - 0.5, k = Math.floor(at), f = at - k, a = d[Math.max(0, Math.min(d.length - 1, k))], b = d[Math.max(0, Math.min(d.length - 1, k + 1))]; return v * power(a + (b - a) * f); }));
  const el = together(lows), eh = together(highs), deep = follow(el.map(v => Math.min(0, (limit - db(v)) * 0.85)), 260);
  let slow = eh[0]; const blow = follow(eh.map(v => { const over = db(v) - db(slow + 1e-6); slow += (v - slow) * (v > slow ? 0.05 : 0.12); return -Math.min(most, Math.max(0, over - 2) * strike); }), 60);
  const a = apply(lows, deep), b = apply(highs, blow); return b.map((x, c) => x.map((v, i) => v + a[c][i] * power(-lower)));
}

/// One noise out of a recording, from where it begins: without the air before it, dying away at its end.
function cut(id, at, seconds, { from = 60, to = 0, pitch = 1, rise = 0.004, fall = 0.12, quiet = 0 } = {}) {
  let x = part(source(id)[0], at - 0.2, seconds * pitch + 0.5);
  x = high(high(x, from), from); if (to) x = low(x, to);
  if (quiet) {      // the recording's own noise goes down with the sound
    const e = envelope(x, 4); let top = 0; for (const v of e) top = Math.max(top, v); let g = 1; const step = e.step;
    for (let i = 0; i < e.length; i++) { const want = Math.min(1, (e[i] / (top * power(-quiet))) ** 1.2); const was = g; g += (want - g) * (want > g ? 0.7 : 0.10); for (let k = 0; k < step; k++) x[i * step + k] *= was + (g - was) * k / step; }
  }
  // It begins 5 ms before the first moment that is no more than 22 dB below its loudest.
  const e = envelope(x, 2); let top = 0, first = samples(0.2) / e.step; for (let i = first; i < first + 125 && i < e.length; i++) top = Math.max(top, e[i]); while (e[first] < top * power(-22)) first++;
  return [fade(pitched(x.slice(Math.max(0, Math.round(first * e.step - samples(0.005)))), pitch).slice(0, samples(seconds)), rise, Math.min(fall, seconds * 0.8))];
}

// ---- what goes on all the time ----
make('city', -27, 0, () => {     // a quiet street at night, and now and then a car a few streets away
  const near = each(source('427841', 2, 56, 46), x => high(x, 45)), far = each(source('330427', 2, 108, 46), x => shelfHigh(high(x, 45), 3000, -3));
  return ring(mix([level(near, -27), 0], [level(far, -27), -1]), 0.5, 40, 4);
});
make('lobby', -30, 0, () => {    // people, somewhere in the house
  const talk = each(source('452398', 2, 0.5, 36), x => shelfHigh(low(low(high(x, 120), 900), 1400), 500, -6));
  return ring(talk, 0.2, 32, 3);
});
make('hall', -30, 0, () => {     // the air of a big quiet room
  return ring([1, 2].map(seed => {
    const next = random(seed * 7919), n = samples(27), x = new Float32Array(n); let brown = 0;
    for (let i = 0; i < n; i++) { const v = next() * 2 - 1; brown = brown * 0.996 + v * 0.06; x[i] = brown + v * 0.012; }
    const air = low(high(x, 38), 420), breath = low(high(x, 300), 900);
    return air.map((v, i) => v * (1 + 0.10 * Math.sin(2 * Math.PI * i / RATE / (seed === 1 ? 6 : 8))) + breath[i] * 0.35);
  }), 0.5, 24, 2);
});
make('popcorn', -27, 0, () => ring([shelfHigh(high(high(source('91262')[0], 330), 330), 5000, -3)], 4.1, 21, 0.25));
make('neon', -27, 0, () => ring([low(source('454098', 1, 2, 12)[0], 5000)], 0.2, 9, 0.8, true));
make('projector', -27, 0, () => ring([low(high(source('241886', 1, 128, 24)[0], 70), 3800)], 0.5, 18, 1, true));
make('curtain', -22, 0, () => ring([shelfHigh(high(source('715901')[0], 120), 4000, -3)], 4.6, 2.9, 0.5));
make('music', -18.5, 0, () => {     // a pianist in no hurry, out of the speakers in the lobby's ceiling
  const played = [['583527', 0, 59.2, 2.5], ['570349', 0, 45.5, 3], ['577844', 0, 51.6, 1.2]].map(([id, from, seconds, fall]) =>
    level(even(gentle(level(each(source(id, 2, from, seconds), x => fade(shelfHigh(low(x, 7500), 3500, -2), 0.02, fall)), -21)), -27, 2.6), -21));
  const out = []; let at = 1.2; for (const p of played) { out.push([p, 0, at]); at += p[0].length / RATE + 5; }
  const all = mix(...out, [[new Float32Array(samples(at))]]);
  // From the ceiling it is hardly wide.
  const [l, r] = all; return [l.map((v, i) => v * 0.78 + r[i] * 0.22), r.map((v, i) => v * 0.78 + l[i] * 0.22)];
});
make('arcade', -27, 0, arcade);

// ---- steps ----
const SOFT = '234855', HARD = '205817';
[[20.68, 0.94], [21.15, 1], [21.59, 0.92], [22.03, 0.97], [22.55, 1.03], [23.05, 0.95]].forEach(([at, pitch], i) => make(`step-soft-${i + 1}`, -23, 0.08, () => cut(SOFT, at - 0.012, 0.34, { from: 55, to: 5200, pitch, quiet: 22 })));
[[7.51, 0.97], [8.10, 1], [8.73, 0.95], [9.99, 1.02], [5.01, 0.98], [3.10, 0.96]].forEach(([at, pitch], i) => make(`step-hard-${i + 1}`, -20, 0.08, () => cut(HARD, at - 0.012, 0.30, { from: 60, to: 9000, pitch, quiet: 30 })));

// ---- doors ----
const GLASS = '125529';
[[0.20, 1], [5.33, 0.96], [10.43, 1.03]].forEach(([at, pitch], i) => make(`door-open-${i + 1}`, -20, 0.2, () => cut(GLASS, at, 0.55, { from: 60, pitch, quiet: 26, fall: 0.25 })));
[[3.31, 1], [8.57, 0.97], [13.63, 1.02]].forEach(([at, pitch], i) => make(`door-shut-${i + 1}`, -20, 0.2, () => cut(GLASS, at, 0.86, { from: 60, pitch, quiet: 28, fall: 0.2 })));
[[0.06, 1, 0.75], [1.48, 0.95, 0.95]].forEach(([at, pitch, seconds], i) => make(`hall-door-open-${i + 1}`, -21, 0.2, () => cut('715899', at, seconds, { from: 55, to: 4200, pitch, fall: 0.35 })));
[1, 0.93].forEach((pitch, i) => make(`hall-door-shut-${i + 1}`, -21, 0.2, () => cut('715898', 0.10, 0.9, { from: 50, to: 3600, pitch, fall: 0.45 })));

// ---- seats ----
const SEAT = '709778';
[[1.40, 0.9, 0.52], [0.08, 0.82, 0.48]].forEach(([at, pitch, seconds], i) => make(`seat-down-${i + 1}`, -22, 0.2, () => mix(     // cloth, the frame gives a little, a thump
  [level(cut(SOFT, 3.68, 0.42, { from: 200, to: 6000, fall: 0.3 }), -27, 0.1), 0, 0], [level(cut(SEAT, at, seconds, { from: 90, to: 2600, pitch, rise: 0.05, fall: 0.3 }), -31, 0.1), 0, 0.08],
  [level(cut(SOFT, 12.255, 0.22, { from: 45, to: 1800, pitch: 0.8, quiet: 30 }), -20, 0.1), i ? -1 : 0, 0.13])));
[[2.72, 0.95, 0.34], [0.55, 0.9, 0.30]].forEach(([at, pitch, seconds], i) => make(`seat-up-${i + 1}`, -22, 0.2, () => mix(       // the seat folds up and knocks against its back
  [level(cut(SOFT, 4.40, 0.35, { from: 200, to: 6000, fall: 0.25 }), -28, 0.1), 0, 0], [level(cut(SEAT, at, seconds, { from: 90, to: 2600, pitch, rise: 0.03, fall: 0.2 }), -31, 0.1), 0, 0.05],
  [level(cut(SOFT, 12.005, 0.22, { from: 60, to: 2600, pitch: 0.9, quiet: 30 }), -21, 0.1), 0, 0.24], [level(cut(SOFT, 12.255, 0.18, { from: 60, to: 2000, pitch: 0.95, quiet: 30 }), -29, 0.1), 0, 0.36])));

// ---- the snack bar ----
const soft = (x, f, d) => each(x, c => shelfHigh(c, f, d));
make('till-1', -21, 0.3, () => soft(cut('209578', 0.08, 1.7, { from: 160, quiet: 34, fall: 0.8 }), 6000, -5));                   // the bell, and the drawer
make('till-2', -21, 0.3, () => mix([level(cut('202531', 0.95, 1.3, { from: 160, to: 9000, fall: 0.4 }), -24, 0.2), 0, 0.18], [level(soft(cut('209578', 0.40, 1.3, { from: 300, quiet: 34, fall: 0.8, pitch: 1.03 }), 6000, -5), -22, 0.3)]));
[['264169', 0.24, 0.62], ['264168', 0.48, 0.66], ['264169', 0.60, 0.60], ['40953', 2.38, 0.62]].forEach(([id, at, seconds], i) => make(`serve-${i + 1}`, -23, 0.2, () => cut(id, at, seconds, { from: 220, to: 8000, fall: 0.3 })));       // paper
const ICE = '95741'; [[0.36, 0.50, 1.08, 1], [1.33, 1.88, 0.75, 0.96]].forEach(([at, one, two, pitch], i) => make(`pour-${i + 1}`, -23, 0.3, () => mix(    // two pieces of ice, and then the drink over them
  [level(cut(ICE, one, 0.20, { from: 500, to: 9000, pitch }), -27, 0.05)], [level(cut(ICE, two, 0.20, { from: 500, to: 9000, pitch: pitch * 1.05 }), -29, 0.05), 0, 0.15], [level(cut('721827', at, 1.35, { from: 200, to: 9000, pitch, rise: 0.08, fall: 0.35 }), -24, 0.3), 0, 0.27])));
const CORN = '575722'; [[[CORN, 0.00, 0.34, 1], [CORN, 1.09, 0.3, 0.95]], [[CORN, 0.40, 0.32, 0.97], [CORN, 1.89, 0.26, 1]], [[CORN, 1.46, 0.36, 0.94], ['663467', 0.00, 0.3, 1]], [['663467', 4.39, 0.36, 0.96], [CORN, 0.40, 0.3, 1.04]]].forEach((bites, i) =>
  make(`crunch-${i + 1}`, -23, 0.1, () => mix(...bites.map(([id, at, seconds, pitch], k) => [level(soft(cut(id, at, seconds, { from: 260, to: 7500, pitch, fall: 0.16 }), 3500, -5), k ? -27 : -23, 0.1), 0, k * (0.27 + i * 0.02)]))));
[[0.26, 0.55, 1], [4.79, 0.24, 0.97], [5.04, 0.60, 1.02]].forEach(([at, seconds, pitch], i) => make(`chew-${i + 1}`, -25, 0.12, () => soft(cut('843304', at, seconds, { from: 170, to: 4200, pitch, fall: 0.25 }), 1800, -4)));
const GULP = [1.25, 2.59, 3.96]; [['344593', 0.61, 0.62], ['529295', 0.55, 0.60], ['445523', 1.12, 0.62]].forEach(([id, at, seconds], i) => make(`sip-${i + 1}`, -25, 0.2, () => mix(     // up the straw, and down
  [level(soft(cut(id, at, seconds, { from: 240, to: 6000, rise: 0.05, fall: 0.12 }), 2500, -4), -26, 0.2)], [level(cut('667132', GULP[i], 0.16, { from: 120, to: 2600 }), -29, 0.05), 0, seconds + 0.10])));
[['468444', 0.30, 0.22, 0.86], ['468444', 1.11, 0.28, 0.82], ['468443', 0.02, 0.40, 0.84]].forEach(([id, at, seconds, pitch], i) => make(`squeak-${i + 1}`, -25, 0.1, () => soft(cut(id, at, seconds, { from: 500, to: 7000, pitch, fall: 0.08 }), 3500, -6)));
[['419341', 0.0, 0.34, 1.5], ['523230', 0.02, 0.32, 1], ['346373', 0.03, 0.26, 1.2]].forEach(([id, at, seconds, pitch], i) => make(`throw-${i + 1}`, -25, 0.1, () => cut(id, at, seconds, { from: 260, to: 5200, pitch, rise: 0.03, fall: 0.18 })));

// ---- what lands ----
const cloth = (at, seconds) => level(cut(SOFT, at, seconds, { from: 220, to: 5500, fall: 0.2 }), -27, 0.1), knock = (pitch, to) => level(cut(SOFT, 12.255, 0.20, { from: 110, to, pitch, quiet: 30 }), -22, 0.1);
[1.15, 1.25, 1.05].forEach((pitch, i) => make(`plush-${i + 1}`, -25, 0.1, () => mix([knock(pitch, 1500), 0], [cloth([3.68, 4.40, 3.70][i], 0.30), 0, 0.005])));
[1.35, 1.2, 1.5].forEach((pitch, i) => make(`food-${i + 1}`, -25, 0.1, () => mix([knock(pitch, 2200), 0], [level(cut('843304', [2.80, 5.04, 0.26][i], 0.16, { from: 250, to: 3800 }), -30, 0.05), 0, 0.01])));
[['150501', 0.02, 0.78, 1], ['401773', 0.01, 0.40, 0.84], ['150501', 0.02, 0.70, 1.12]].forEach(([id, at, seconds, pitch], i) => make(`cup-${i + 1}`, -23, 0.1, () => cut(id, at, seconds, { from: 170, to: 6500, pitch, fall: 0.2 })));
[['272065', 1.00, 0.24, 0.8], ['272065', 0.01, 0.24, 0.74], ['272065', 1.25, 0.24, 0.78]].forEach(([id, at, seconds, pitch], i) => make(`tub-${i + 1}`, -23, 0.1, () => mix(        // card, hollow
  [level(soft(cut(id, at, seconds, { from: 200, to: 5000, pitch }), 2500, -5), -25, 0.1)], [knock([1.3, 1.2, 1.4][i], 2600), -2], [level(cut('264169', [0.60, 0.24, 1.02][i], 0.28, { from: 300, to: 6000 }), -31, 0.1), 0, 0.02])));
[0.09, 1.44, 2.84].forEach((at, i) => make(`splash-${i + 1}`, -22, 0.15, () => cut('403500', at, 0.62, { from: 230, to: 9000, pitch: [1, 0.95, 1.05][i], fall: 0.35 })));
[1, 2, 3, 4].forEach(seed => make(`patter-${seed}`, -30, 0.1, () => {      // a few flakes of popcorn on the floor, light and dry
  const next = random(seed * 977), x = new Float32Array(samples(0.24));
  for (let k = 0; k < 7; k++) { const at = samples(0.005 + next() * 0.15), f = 1100 + 1900 * next(), loud = 0.35 + 0.65 * next(), ring = 0.004 + 0.005 * next(); let phase = next() * 6; for (let i = 0; i < samples(0.03) && at + i < x.length; i++) { const t = i / RATE; phase += 2 * Math.PI * f / RATE; x[at + i] += loud * Math.exp(-t / ring) * Math.min(1, i / 12) * (0.55 * Math.sin(phase) + 0.75 * (next() * 2 - 1)); } }
  return [low(high(x, 700), 5200)];
}));

// ---- air hockey ----
const TABLE = '877550', RAIL = '118604';
[[1.72, 1], [3.36, 0.97], [4.66, 1.02], [5.73, 1], [7.42, 0.98]].forEach(([at, pitch], i) => make(`mallet-${i + 1}`, -21, 0.05, () => cut(TABLE, at, 0.19, { from: 200, to: 8500, pitch, fall: 0.1, quiet: 26 })));
[[1.52, 1], [2.44, 0.97], [5.93, 1], [4.87, 1.03], [8.05, 0.98]].forEach(([at, pitch], i) => make(`rail-${i + 1}`, -22, 0.05, () => cut(RAIL, at, 0.20, { from: 180, to: 7000, pitch, fall: 0.1, quiet: 26 })));
[[3.71, 13.75], [1.52, 5.33]].forEach(([at, two], i) => make(`slot-${i + 1}`, -21, 0.1, () => mix([level(cut(RAIL, at, 0.26, { from: 150, to: 5000 }), -23, 0.05)], [level(cut('655943', two, 0.42, { from: 170, to: 6000, quiet: 20, fall: 0.25 }), -25, 0.05), 0, 0.09], [level(cut(RAIL, 4.87, 0.2, { from: 180, to: 4000, pitch: 0.9 }), -29, 0.05), 0, 0.30])));
make('hockey-air', -30, 0, () => ring([low(high(high(source('655943', 1, 0.35, 2.6)[0], 110), 110), 4200)], 0.05, 1.95, 0.5));

// ---- foosball ----
const PEGS = '369173', DROPS = '233290';
[[PEGS, 97.74, 1], [PEGS, 74.32, 0.97], ['531844', 1.00, 1], [PEGS, 84.17, 1.03], ['531844', 34.45, 0.95], [PEGS, 6.20, 0.92]].forEach(([id, at, pitch], i) => make(`foos-kick-${i + 1}`, -21, 0.05, () => cut(id, at, 0.13, { from: 170, to: 8500, pitch, fall: 0.08, quiet: 24 })));
[[208.62, 1.2], [212.52, 1.25], [211.12, 1.15], [216.38, 1.3]].forEach(([at, pitch], i) => make(`foos-wall-${i + 1}`, -23, 0.05, () => mix([level(cut(PEGS, at, 0.15, { from: 130, to: 5000, pitch, fall: 0.08, quiet: 26 }), -24, 0.05)], [level(cut(DROPS, [2.65, 3.05, 3.69, 2.65][i], 0.08, { from: 300, to: 6000, pitch: [1.1, 1, 1.05, 0.95][i], quiet: 24 }), -29, 0.05)])));
// Against the back of the goal, and then it drops into the box below and rolls away
[[138.41, 2.65, 3.69, 1], [123.33, 3.05, 2.65, 0.95], [149.10, 3.69, 3.05, 1.03]].forEach(([at, one, two, pitch], i) => make(`foos-goal-${i + 1}`, -20, 0.1, () => mix([level(cut(PEGS, at, 0.24, { from: 110, to: 7000, pitch, quiet: 28 }), -20, 0.05)], [level(cut(DROPS, one, 0.2, { from: 150, to: 4500, pitch: 0.86, quiet: 24 }), -24, 0.05), 0, 0.15],
  [level(cut(DROPS, two, 0.16, { from: 150, to: 4000, pitch: 0.8, quiet: 24 }), -29, 0.05), 0, 0.31], [level(cut(PEGS, 331.46, 0.7, { from: 90, to: 2600, pitch: 1.5, rise: 0.05, fall: 0.5 }), -31, 0.1), 0, 0.25])));
[1, 0.94].forEach((pitch, i) => make(`foos-serve-${i + 1}`, -23, 0.1, () => cut(DROPS, 1.96, 0.5, { from: 200, to: 7000, pitch, fall: 0.3 })));
[[237.54, 0.26, 1.2], [294.24, 0.2, 1.3], [237.62, 0.22, 1.4]].forEach(([at, seconds, pitch], i) => make(`foos-rod-${i + 1}`, -27, 0.08, () => cut(PEGS, at, seconds, { from: 200, to: 6000, pitch, rise: 0.012, fall: 0.12, quiet: 18 })));
[[0.33, 1], [0.0, 1.06], [0.33, 0.94]].forEach(([at, pitch], i) => make(`foos-bead-${i + 1}`, -25, 0.04, () => cut('153281', at, 0.09, { from: 500, to: 9000, pitch, quiet: 24, fall: 0.05 })));
make('foos-won-1', -23, 0.2, () => { const ding = each(cut('845095', 0.93, 1.5, { from: 400, to: 9000, pitch: 0.8, fall: 1.1 }), x => shelfHigh(x, 5000, -5)); return mix([ding], [ding, -2, 0.2]); });     // a bell on a counter, struck twice

// ---- the photo booth ----
make('booth-beep-1', -25, 0.08, () => { const n = samples(0.16); return [Float32Array.from({ length: n }, (_, i) => { const t = i / RATE, w = 2 * Math.PI * 988 * t; return (Math.sin(w) + 0.16 * Math.sin(2 * w) + 0.05 * Math.sin(3 * w)) * Math.min(1, t / 0.004) * Math.min(1, (0.16 - t) / 0.05); })]; });
// The shutter, and the bulb that goes off
[[1.94, 0.15, 1], [4.94, 0.15, 0.96], [7.94, 0.15, 1.04]].forEach(([pop, at, pitch], i) => make(`booth-flash-${i + 1}`, -20, 0.08, () => mix([level(cut('676387', at, 0.34, { from: 300, to: 8000, pitch, fall: 0.12 }), -23, 0.05)], [level(soft(cut('595044', pop, 0.5, { from: 260, to: 9000, pitch, fall: 0.35 }), 5000, -4), -21, 0.08), 0, 0.01])));
make('booth-whirr-1', -27, 0.4, () => soft(cut('616967', 5.05, 3.07, { from: 240, to: 5000, rise: 0.12, fall: 0.05 }), 2200, -5));                                                  // the paper is on its way, and the motor stops
[[0.09, 1], [0.09, 0.9]].forEach(([at, pitch], i) => make(`booth-drop-${i + 1}`, -24, 0.06, () => mix([level(cut('264169', 0.24, 0.3, { from: 400, to: 7000, pitch: 1.1 * pitch, fall: 0.2 }), -29, 0.1)], [level(cut('19244', at, 0.34, { from: 260, to: 7000, pitch, fall: 0.12 }), -24, 0.05), 0, 0.06])));
// Rings on an iron rail
[[3.42, 0.86, 1], [10.5, 0.98, 1.05], [7.45, 0.86, 1]].forEach(([at, seconds, pitch], i) => make(`booth-curtain-${i + 1}`, -24, 0.2, () => soft(cut('509111', at, seconds, { from: 260, to: 7000, pitch, rise: 0.05, fall: 0.2 }), 3000, -5)));
// ---- the fortune teller: little bars of metal, made of nothing ----
function bar(out, at, freq, loud, seconds) {     // struck once. A free bar's overtones aren't in tune with it, which is what makes it glitter
  const a = samples(at); for (const [by, much, dies] of [[1, 1, 1], [2.756, 0.32, 0.45], [5.404, 0.1, 0.22]]) { const f = freq * by; if (f > 15000) continue; const w = 2 * Math.PI * f / RATE, d = seconds * dies, n = Math.min(out.length - a, samples(d * 6)); for (let i = 0; i < n; i++) out[a + i] += Math.sin(w * i) * loud * much * Math.exp(-i / RATE / d) * Math.min(1, i / 60); }
}
make('teller-shimmer-1', -26, 0.4, () => {       // they swing against each other, faster and higher, over a few glasses that are rubbed
  const next = random(4711), n = samples(4.7), x = new Float32Array(n), scale = [0, 2, 4, 6, 7, 9, 11]; let at = 0.05, i = 0;
  while (at < 4.35) { const t = at / 4.35, step = Math.round(t * 13 + next() * 5), note = 12 * Math.floor(step / 7) + scale[step % 7]; bar(x, at, 880 * 2 ** (note / 12) * (1 + 0.004 * (next() - 0.5)), (0.12 + 0.5 * t * t) * (0.5 + 0.5 * next()), 0.28 + 0.2 * next()); at += (0.19 - 0.13 * t) * (0.7 + 0.6 * next()); i++; }
  [659.3, 830.6, 987.8, 1244.5].forEach((f, k) => { const w = 2 * Math.PI * f / RATE, beat = 2 * Math.PI * (3.1 + 0.7 * k) / RATE; for (let j = 0; j < n; j++) { const t = j / n; x[j] += 0.085 * t * t * Math.sin(w * j) * (0.72 + 0.28 * Math.sin(beat * j + k)); } });
  return [fade(shelfHigh(x, 5000, -4), 0.02, 0.3)];
});
make('teller-ding-1', -23, 0.3, () => { const x = new Float32Array(samples(2.4)); [[0, 1318.5, 0.8], [0.05, 1661.2, 0.7], [0.1, 1975.5, 0.7], [0.17, 2637, 0.9]].forEach(([at, f, loud]) => bar(x, at, f, loud, 0.62)); return [fade(shelfHigh(x, 6000, -3), 0.001, 0.8)]; });
[1, 0.93].forEach((pitch, i) => make(`booth-click-${i + 1}`, -26, 0.04, () => cut('676387', 0.15, 0.09, { from: 250, to: 4500, pitch: 0.8 * pitch, fall: 0.05 })));

// ---- three old machines in the corner of the lobby, playing to themselves ----
function arcade() {
  const seconds = 36, n = samples(seconds), dry = new Float32Array(n), next = random(20240);
  const add = (at, x) => { const s = samples(at); for (let i = 0; i < x.length; i++) dry[(s + i) % n] += x[i]; };
  // A voice of its time: a pulse with so many steps of loudness.
  const tone = (from, to, length, loud, duty = 0.5, shape = 'pulse') => { const m = samples(length), x = new Float32Array(m); let phase = 0; for (let i = 0; i < m; i++) { const t = i / m, f = from * (to / from) ** t; phase = (phase + f / RATE) % 1; const e = Math.round(15 * (1 - t) ** 0.6) / 15 * Math.min(1, i / 60) * Math.min(1, (m - i) / 90); x[i] = loud * e * (shape === 'pulse' ? (phase < duty ? 1 : -1) : shape === 'triangle' ? 4 * Math.abs(phase - 0.5) - 1 : 0); } return x; };
  const hiss = (length, loud, hold) => { const m = samples(length), x = new Float32Array(m); let v = 0; for (let i = 0; i < m; i++) { if (i % hold === 0) v = next() < 0.5 ? -1 : 1; x[i] = v * loud * (1 - i / m) ** 1.6; } return x; };
  const note = k => 440 * 2 ** ((k - 69) / 12);
  // The puck game: its tune, and between two of them a pass, a pass, a shot, and the crowd.
  const tune = [[72, 1], [76, 1], [79, 1], [84, 2], [79, 1], [84, 3], [0, 1], [81, 1], [84, 1], [88, 1], [86, 2], [83, 1], [84, 4]], beat = 0.115;
  for (const start of [1.0, 19.0]) { let at = start; for (const [k, long] of tune) { if (k) { add(at, tone(note(k), note(k), beat * long * 0.92, 0.30, 0.25)); add(at, tone(note(k - 24), note(k - 24), beat * long * 0.9, 0.26, 0.5, 'triangle')); } at += beat * long; } }
  for (const start of [6.4, 11.2, 24.8, 30.6]) { for (let i = 0; i < 4; i++) add(start + i * (0.42 + next() * 0.2), tone(520 + 80 * (i % 2), 380, 0.05, 0.25)); add(start + 2.3, hiss(0.12, 0.30, 5)); add(start + 2.5, hiss(0.9, 0.14, 9)); }
  // The one with the spaceships: four notes that go down, for ever, and a shot now and then.
  for (let i = 0; i < seconds / 0.75; i++) add(i * 0.75 + 0.2, tone([62, 58.3, 55, 52][i % 4], [58, 55, 52, 49][i % 4], 0.13, 0.30, 0.5, 'triangle'));
  for (const at of [3.3, 8.9, 9.3, 14.6, 17.2, 22.7, 27.6, 28.1, 33.9]) { add(at, tone(1900, 240, 0.24, 0.15, 0.5)); if (next() < 0.6) add(at + 0.3, hiss(0.35, 0.18, 14)); }
  // The third only says that it wants a coin.
  for (const at of [5.2, 16.4, 29.3]) { add(at, tone(note(83), note(83), 0.075, 0.24)); add(at + 0.08, tone(note(88), note(88), 0.42, 0.24)); }
  // Through a small speaker in a wooden box, and off the walls of the corner
  const box = bell(low(low(high(dry, 170), 3600), 5200), 900, 0.8, 4), wet = new Float32Array(n);
  for (const [ms, g] of [[29.7, 0.66], [37.1, 0.64], [41.1, 0.62], [43.7, 0.60]]) { const d = samples(ms / 1000), y = new Float32Array(n * 2); let damp = 0; for (let i = 0; i < n * 2; i++) { const back = i >= d ? y[i - d] : 0; damp += (back - damp) * 0.45; y[i] = box[i % n] + damp * g; } for (let i = 0; i < n; i++) wet[i] += y[n + i] * 0.25; }
  return [box.map((v, i) => v * 0.7 + wet[i] * 0.55)];
}

// ---- and out ----
fs.mkdirSync(here + '/out', { recursive: true });
console.log('name'.padEnd(18), 'chan', 'length'.padStart(8), 'peak'.padStart(6), 'loud'.padStart(6), 'most'.padStart(6), ' seam', '  octaves from 31 Hz');
for (const [name, { target, window, how }] of Object.entries(sounds)) {
  const raw = how(), chans = each(level(raw, target, window), round); let peak = 0; for (const c of chans) for (const v of c) peak = Math.max(peak, Math.abs(v));
  saveWav(`${here}/out/${name}.wav`, chans);
  const x = chans[0], n = x.length, isRing = !window; let step = 0; if (isRing) { let usual = 0; for (let i = 1; i < 4800; i++) usual += Math.abs(x[i] - x[i - 1]); step = Math.abs(x[0] - x[n - 1]) / (usual / 4799 + 1e-9); }
  console.log(name.padEnd(18), String(chans.length).padStart(4), (n / RATE).toFixed(2).padStart(7) + 's', db(peak).toFixed(1).padStart(6), loudness(chans, 0).toFixed(1).padStart(6), loudness(chans, window || 0.4).toFixed(1).padStart(6), (isRing ? step.toFixed(1) + (raw.alike ? '/' + raw.alike.toFixed(2) : '') : '').padStart(8), ' ', bands(spectrum(x, Math.floor(isRing ? n * 0.3 : 0), Math.min(n, isRing ? RATE * 4 : n))).join(' '));
}
