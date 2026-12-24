// A music bed for the montage: node music.js <out.wav> <seconds> [slow ranges "a-b,c-d" in seconds, where it drops to a pulse]
// 120 BPM so a beat is 15 frames at 30 fps; D minor (Dm Bb F C), kick, snare, hats, bass, pad and an arpeggio.
// Adapted from the 2026-11 trailer's sound.js music section.
const fs = require('fs');
const [outPath, secArg, slowArg] = process.argv.slice(2);
const SR = 48000, dur = +secArg, N = Math.ceil(dur * SR);
const L = new Float32Array(N), R = new Float32Array(N);
const slows = (slowArg || '').split(',').filter(Boolean).map(s => s.split('-').map(Number));
const slowAt = t => slows.some(([a, b]) => t >= a && t < b);
let seed = 12345;
const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const noise = () => rnd() * 2 - 1;
function add(i, v, pan = 0) { if (i < 0 || i >= N) return; L[i] += v * Math.min(1, 1 - pan); R[i] += v * Math.min(1, 1 + pan); }
const BPM = 120, beat = 60 / BPM, bar = beat * 4;
const roots = [38, 34, 41, 36];
const chords = [[50, 53, 57], [46, 50, 53], [53, 57, 60], [48, 52, 55]];
const hz = m => 440 * Math.pow(2, (m - 69) / 12);
const saw = ph => 2 * (ph - Math.floor(ph + 0.5));
function kick(t0, g) { const i0 = Math.round(t0 * SR); for (let k = 0; k < SR * 0.35; k++) { const t = k / SR; const ph = 2 * Math.PI * (45 * t + 110 * (1 - Math.exp(-t * 28)) / 28); add(i0 + k, g * Math.sin(ph) * Math.exp(-t * 7)); } }
function snare(t0, g) { const i0 = Math.round(t0 * SR); let lp = 0; for (let k = 0; k < SR * 0.25; k++) { const t = k / SR; const n = noise(); lp += 0.5 * (n - lp); add(i0 + k, g * ((n - lp) * 0.8 * Math.exp(-t * 18) + 0.4 * Math.sin(2 * Math.PI * 190 * t) * Math.exp(-t * 30)), 0.1); } }
function hat(t0, g) { const i0 = Math.round(t0 * SR); let lp = 0; for (let k = 0; k < SR * 0.05; k++) { const t = k / SR; const n = noise(); lp += 0.8 * (n - lp); add(i0 + k, g * (n - lp) * Math.exp(-t * 90), -0.3); } }
function boom(t0, g) { const i0 = Math.round(t0 * SR); let lp = 0; for (let k = 0; k < SR * 1.6; k++) { const t = k / SR; const n = noise(); lp += 0.02 * (n - lp); add(i0 + k, g * (Math.sin(2 * Math.PI * (38 * t + 60 * (1 - Math.exp(-t * 6)) / 6)) * 0.8 + lp * 3) * Math.exp(-t * 2.2)); } }
function bassNote(t0, len, m, g) { const i0 = Math.round(t0 * SR), f = hz(m); let lp = 0; for (let k = 0; k < SR * len; k++) { const t = k / SR; const env = Math.min(1, t * 200) * Math.exp(-t * 3); const s = saw(f * t) + 0.5 * saw(f * 1.005 * t); const cut = 0.04 + 0.25 * Math.exp(-t * 12); lp += cut * (s - lp); add(i0 + k, g * lp * env); } }
function pad(t0, len, ms, g) { const i0 = Math.round(t0 * SR); let lp = 0; for (let k = 0; k < SR * len; k++) { const t = k / SR; const env = Math.min(1, t / 0.4) * Math.min(1, (len - t) / 0.4); let s = 0; ms.forEach((m, j) => { const f = hz(m + 12); s += saw(f * t + j * 0.3) * 0.5 + saw(f * 1.004 * t) * 0.5; }); lp += 0.03 * (s - lp); add(i0 + k, g * lp * env * 0.33, Math.sin(t * 0.7) * 0.4); } }
function arp(t0, m, g) { const i0 = Math.round(t0 * SR), f = hz(m); let lp = 0; for (let k = 0; k < SR * 0.16; k++) { const t = k / SR; const s = saw(f * t) * 0.6 + Math.sign(Math.sin(2 * Math.PI * f * 2 * t)) * 0.2; lp += 0.18 * (s - lp); add(i0 + k, g * lp * Math.exp(-t * 16), 0.35); } }
const intro = bar;           // one bar of drone and rising hats, then the groove
const end = dur - 3;         // the last 3 s: a hit and the ring-out under the title
for (let k = 0; k < Math.round(intro * SR); k++) { const t = k / SR; add(k, (0.05 + 0.1 * t / intro) * (Math.sin(2 * Math.PI * hz(26) * t) + 0.12 * saw(hz(38) * t))); }
for (let q = 0; q < 8; q++) hat(q * beat / 2, 0.03 + 0.012 * q);
snare(intro - beat / 2, 0.2); snare(intro - beat / 4, 0.25);
for (let b = 0; ; b++) {
  const t0 = intro + b * bar; if (t0 >= end) break;
  const ch = b % 4;
  pad(t0, Math.min(bar, end - t0 + 0.4), chords[ch], 0.15);
  for (let q = 0; q < 8; q++) {
    const t = t0 + q * beat / 2; if (t >= end) break;
    const s = slowAt(t) ? 0.22 : 1;
    if (q % 2 === 0) kick(t, 0.5 * s);
    if (q === 2 || q === 6) snare(t, 0.3 * s);
    hat(t, 0.09 * s); hat(t + beat / 4, 0.045 * s);
    bassNote(t, beat / 2 * 0.95, roots[ch] + (q === 7 ? 12 : 0), 0.2 * s);
    const tones = chords[ch].concat([chords[ch][0] + 12]);
    arp(t, tones[q % 4] + 12, 0.06 * s); arp(t + beat / 4, tones[(q + 2) % 4] + 12, 0.04 * s);
  }
}
boom(end, 0.7); kick(end, 0.7); pad(end, 3, chords[0], 0.12);
let peak = 0; for (let i = 0; i < N; i++) peak = Math.max(peak, Math.abs(L[i]), Math.abs(R[i]));
const gain = 0.9 / peak;
const buf = Buffer.alloc(44 + N * 4);
buf.write('RIFF', 0); buf.writeUInt32LE(36 + N * 4, 4); buf.write('WAVE', 8); buf.write('fmt ', 12);
buf.writeUInt32LE(16, 16); buf.writeUInt16LE(1, 20); buf.writeUInt16LE(2, 22); buf.writeUInt32LE(SR, 24); buf.writeUInt32LE(SR * 4, 28);
buf.writeUInt16LE(4, 32); buf.writeUInt16LE(16, 34); buf.write('data', 36); buf.writeUInt32LE(N * 4, 40);
for (let i = 0; i < N; i++) { buf.writeInt16LE(Math.round(Math.max(-1, Math.min(1, L[i] * gain)) * 32767), 44 + i * 4); buf.writeInt16LE(Math.round(Math.max(-1, Math.min(1, R[i] * gain)) * 32767), 46 + i * 4); }
fs.writeFileSync(outPath, buf);
console.log(`music: ${dur}s to ${outPath}`);
