// 背景音樂：純資料。每首曲子是 8 小節的循環，每小節 16 個十六分音符（step）。
// 音符寫成「音名:長度」，例如 A4:4 是從 A4 開始持續 4 個 step，.:4 是休息 4 個 step。
// 引擎（src/music.ts）依這裡的資料用 Web Audio 即時合成，所以不需要任何音檔。

import type { Voice } from './sfx';

export type TrackName = 'camp' | 'day' | 'night' | 'boss';

export const STEPS_PER_BAR = 16;
export const BARS = 8;

export type Wave = 'square' | 'triangle' | 'sawtooth' | 'sine';

export interface DrumPattern {
  /** 每小節裡哪幾個 step 有大鼓、小鼓、啪嗒（hi-hat） */
  kick: number[];
  snare: number[];
  hat: number[];
}

export interface Track {
  label: string;
  bpm: number;
  /** 各聲部：每小節一個字串 */
  lead: string[];
  bass: string[];
  arp: string[];
  drums: DrumPattern;
  waves: { lead: Wave; bass: Wave; arp: Wave };
  /** 各聲部的音量（合成前，保守設定，疊在一起不會爆） */
  vols: { lead: number; bass: number; arp: number; kick: number; snare: number; hat: number };
  /** 各聲部在「強度」達到多少時才加入（0 到 1）。強度由戰況決定，營地與白天固定為 1 */
  layers: { bass: number; arp: number; lead: number; kick: number; snare: number; hat: number };
}

// ───────── 音名與頻率 ─────────

const SEMITONE: Record<string, number> = { C: 0, D: 2, E: 4, F: 5, G: 7, A: 9, B: 11 };

/** 音名轉頻率（A4 = 440 Hz）。格式：音名 + 升降號（# 或 b，可省略）+ 八度，例如 C#4、Bb2 */
export function noteFreq(name: string): number {
  const m = /^([A-G])(#|b)?(-?\d)$/.exec(name);
  if (!m) throw new Error(`無法解析的音名：${name}`);
  const midi = 12 * (Number(m[3]) + 1) + SEMITONE[m[1]] + (m[2] === '#' ? 1 : m[2] === 'b' ? -1 : 0);
  return 440 * Math.pow(2, (midi - 69) / 12);
}

export interface NoteEvent {
  /** null 表示休息 */
  note: string | null;
  steps: number;
}

/** 解析一個小節字串，例如 'E5:6 D5:2 C5:4 .:4' */
export function parseBar(bar: string): NoteEvent[] {
  return bar
    .trim()
    .split(/\s+/)
    .map((tok) => {
      const [n, len] = tok.split(':');
      const steps = len === undefined ? 1 : Number(len);
      if (!Number.isInteger(steps) || steps < 1) throw new Error(`長度不正確：${tok}`);
      return { note: n === '.' ? null : n, steps };
    });
}

export const barSteps = (bar: string): number => parseBar(bar).reduce((s, e) => s + e.steps, 0);

// ───────── 產生規則聲部的小工具 ─────────

/** 琶音：依和弦音與順序型態，一個小節填滿 16 個 step */
function arpBars(chords: string[][], pattern: number[], stepsEach: number): string[] {
  return chords.map((c) => {
    const toks: string[] = [];
    for (let i = 0; i < STEPS_PER_BAR / stepsEach; i++) toks.push(`${c[pattern[i % pattern.length]]}:${stepsEach}`);
    return toks.join(' ');
  });
}

/** 走動的低音：根音與五度音交替（每個音 2 個 step） */
const walk = (root: string, fifth: string): string => Array.from({ length: 8 }, (_, i) => `${i % 2 === 0 ? root : fifth}:2`).join(' ');

/** 奔馳的低音：根音、根音、高八度、根音，每組 4 個 step（每個音 1 個 step） */
const gallop = (root: string, up: string): string =>
  Array.from({ length: 4 }, () => `${root}:1 ${root}:1 ${up}:1 ${root}:1`).join(' ');

// ───────── 四首曲子 ─────────

export const TRACKS: Record<TrackName, Track> = {
  // 營地：A 小調，慢板，溫暖。Am F C G Am F Dm E
  camp: {
    label: '營地',
    bpm: 70,
    lead: [
      'E5:6 D5:2 C5:4 .:4',
      'A4:4 C5:4 A4:4 G4:4',
      'E5:6 D5:2 C5:4 .:4',
      'D5:4 B4:4 G4:4 .:4',
      'C5:4 E5:4 A5:4 G5:4',
      'F5:6 E5:2 C5:4 A4:4',
      'D5:4 F5:4 A5:4 F5:4',
      'E5:8 G#4:4 B4:4',
    ],
    bass: [
      'A2:8 E3:8',
      'F2:8 C3:8',
      'C3:8 G2:8',
      'G2:8 D3:8',
      'A2:8 E3:8',
      'F2:8 C3:8',
      'D3:8 A2:8',
      'E2:8 B2:8',
    ],
    arp: arpBars(
      [['A3', 'C4', 'E4'], ['F3', 'A3', 'C4'], ['C4', 'E4', 'G4'], ['G3', 'B3', 'D4'], ['A3', 'C4', 'E4'], ['F3', 'A3', 'C4'], ['D4', 'F4', 'A4'], ['E3', 'G#3', 'B3']],
      [0, 1, 2, 1],
      2,
    ),
    drums: { kick: [], snare: [], hat: [] },
    waves: { lead: 'triangle', bass: 'triangle', arp: 'square' },
    vols: { lead: 0.07, bass: 0.10, arp: 0.03, kick: 0, snare: 0, hat: 0 },
    layers: { bass: 0, arp: 0, lead: 0, kick: 0, snare: 0, hat: 0 },
  },
  // 白天：C 大調，輕快。C G Am F C G F G
  day: {
    label: '白天',
    bpm: 96,
    lead: [
      'E5:2 G5:2 E5:2 C5:2 D5:4 .:4',
      'D5:2 B4:2 G4:2 B4:2 D5:4 .:4',
      'C5:2 E5:2 A5:2 E5:2 C5:4 .:4',
      'A4:2 C5:2 F5:2 C5:2 A4:4 .:4',
      'G5:2 E5:2 C5:2 E5:2 G5:4 E5:4',
      'B5:2 G5:2 D5:2 G5:2 B5:4 .:4',
      'A5:2 F5:2 C5:2 F5:2 A5:4 C6:4',
      'G5:2 D5:2 B4:2 D5:2 G4:8',
    ],
    bass: [walk('C3', 'G3'), walk('G2', 'D3'), walk('A2', 'E3'), walk('F2', 'C3'), walk('C3', 'G3'), walk('G2', 'D3'), walk('F2', 'C3'), walk('G2', 'D3')],
    arp: arpBars(
      [['C4', 'E4', 'G4'], ['G3', 'B3', 'D4'], ['A3', 'C4', 'E4'], ['F3', 'A3', 'C4'], ['C4', 'E4', 'G4'], ['G3', 'B3', 'D4'], ['F3', 'A3', 'C4'], ['G3', 'B3', 'D4']],
      [0, 1, 2, 1],
      2,
    ),
    drums: { kick: [0, 8], snare: [], hat: [4, 12] },
    waves: { lead: 'square', bass: 'triangle', arp: 'square' },
    vols: { lead: 0.045, bass: 0.10, arp: 0.022, kick: 0.10, snare: 0, hat: 0.02 },
    layers: { bass: 0, arp: 0, lead: 0, kick: 0, snare: 0, hat: 0 },
  },
  // 夜晚：D 小調，快速、緊張。Dm Dm Bb C Dm Dm Gm A
  night: {
    label: '夜晚',
    bpm: 126,
    lead: [
      'A4:4 .:2 D5:2 F5:4 E5:2 D5:2',
      'A4:4 .:2 C5:2 D5:8',
      'Bb4:4 .:2 D5:2 F5:4 D5:4',
      'G4:4 .:2 C5:2 E5:4 D5:4',
      'A4:4 .:2 D5:2 F5:4 A5:4',
      'G5:4 F5:4 E5:4 D5:4',
      'G4:4 Bb4:4 D5:4 Bb4:4',
      'A4:2 C#5:2 E5:4 A5:4 G5:4',
    ],
    bass: [gallop('D2', 'D3'), gallop('D2', 'D3'), gallop('Bb1', 'Bb2'), gallop('C2', 'C3'), gallop('D2', 'D3'), gallop('D2', 'D3'), gallop('G1', 'G2'), gallop('A1', 'A2')],
    arp: arpBars(
      [['D4', 'F4', 'A4'], ['D4', 'F4', 'A4'], ['Bb3', 'D4', 'F4'], ['C4', 'E4', 'G4'], ['D4', 'F4', 'A4'], ['D4', 'F4', 'A4'], ['G3', 'Bb3', 'D4'], ['A3', 'C#4', 'E4']],
      [0, 1, 2, 1],
      1,
    ),
    drums: { kick: [0, 4, 8, 12], snare: [4, 12], hat: [2, 6, 10, 14] },
    waves: { lead: 'square', bass: 'triangle', arp: 'square' },
    vols: { lead: 0.05, bass: 0.10, arp: 0.022, kick: 0.13, snare: 0.06, hat: 0.025 },
    // 敵人少時只有低音與琶音，漸漸加入鼓、啪嗒與旋律
    layers: { bass: 0, arp: 0, kick: 0.3, snare: 0.45, hat: 0.55, lead: 0.65 },
  },
  // 首領戰：E 小調，最快最重。Em F Em F Em C D B
  boss: {
    label: '首領戰',
    bpm: 144,
    lead: [
      'B4:4 E5:4 G5:4 F#5:4',
      'A4:4 C5:4 F5:4 E5:4',
      'B4:4 E5:4 G5:4 B5:4',
      'C6:4 A5:4 F5:4 C5:4',
      'E5:2 G5:2 B5:4 A5:4 G5:4',
      'G5:4 E5:4 C5:4 E5:4',
      'F#5:4 A5:4 D6:4 A5:4',
      'D#5:4 F#5:4 B5:8',
    ],
    bass: [gallop('E2', 'E3'), gallop('F2', 'F3'), gallop('E2', 'E3'), gallop('F2', 'F3'), gallop('E2', 'E3'), gallop('C2', 'C3'), gallop('D2', 'D3'), gallop('B1', 'B2')],
    arp: arpBars(
      [['E4', 'G4', 'B4'], ['F4', 'A4', 'C5'], ['E4', 'G4', 'B4'], ['F4', 'A4', 'C5'], ['E4', 'G4', 'B4'], ['C4', 'E4', 'G4'], ['D4', 'F#4', 'A4'], ['B3', 'D#4', 'F#4']],
      [0, 2, 1, 2],
      1,
    ),
    drums: { kick: [0, 4, 8, 10, 12], snare: [4, 12], hat: [0, 2, 4, 6, 8, 10, 12, 14] },
    waves: { lead: 'sawtooth', bass: 'triangle', arp: 'square' },
    vols: { lead: 0.04, bass: 0.11, arp: 0.022, kick: 0.15, snare: 0.07, hat: 0.025 },
    layers: { bass: 0, arp: 0, lead: 0, kick: 0, snare: 0, hat: 0 },
  },
};

export const TRACK_NAMES = Object.keys(TRACKS) as TrackName[];

/** 一個 step 的秒數（十六分音符） */
export const stepSeconds = (bpm: number): number => 60 / bpm / 4;

/** 整首曲子的長度（秒） */
export const loopSeconds = (name: TrackName): number => BARS * STEPS_PER_BAR * stepSeconds(TRACKS[name].bpm);

// ───────── 編譯成逐 step 的陣列，引擎每個 step 查表即可 ─────────

export interface Hit {
  freq: number;
  steps: number;
}
export interface CompiledTrack {
  totalSteps: number;
  lead: (Hit | null)[];
  bass: (Hit | null)[];
  arp: (Hit | null)[];
  kick: boolean[];
  snare: boolean[];
  hat: boolean[];
}

function compileChannel(bars: string[]): (Hit | null)[] {
  const out: (Hit | null)[] = [];
  for (const bar of bars) {
    for (const ev of parseBar(bar)) {
      out.push(ev.note === null ? null : { freq: noteFreq(ev.note), steps: ev.steps });
      for (let i = 1; i < ev.steps; i++) out.push(null);
    }
  }
  return out;
}

const cache = new Map<TrackName, CompiledTrack>();
export function compile(name: TrackName): CompiledTrack {
  let c = cache.get(name);
  if (c) return c;
  const t = TRACKS[name];
  const total = BARS * STEPS_PER_BAR;
  const flags = (steps: number[]) => Array.from({ length: total }, (_, i) => steps.includes(i % STEPS_PER_BAR));
  c = {
    totalSteps: total,
    lead: compileChannel(t.lead),
    bass: compileChannel(t.bass),
    arp: compileChannel(t.arp),
    kick: flags(t.drums.kick),
    snare: flags(t.drums.snare),
    hat: flags(t.drums.hat),
  };
  cache.set(name, c);
  return c;
}

/**
 * 某首曲子在某個 step 要發出的聲音。引擎與離線量測共用同一份，
 * 強度（0 到 1）決定哪些聲部加入：敵人少時只有低音與琶音，敵人多了才加鼓與旋律。
 */
export function stepVoices(name: TrackName, step: number, intensity: number): Voice[] {
  const t = TRACKS[name];
  const c = compile(name);
  const sec = stepSeconds(t.bpm);
  const s = step % c.totalSteps;
  const out: Voice[] = [];

  const melodic = (ch: 'lead' | 'bass' | 'arp', hold: number, lenMul: number) => {
    const hit = c[ch][s];
    if (!hit || intensity < t.layers[ch] || t.vols[ch] <= 0) return;
    out.push({ kind: 'tone', wave: t.waves[ch], f0: hit.freq, dur: Math.min(1.4, hit.steps * sec * lenMul), vol: t.vols[ch], hold });
  };
  melodic('bass', 0.85, 0.98);
  melodic('lead', 0.8, 0.95);
  melodic('arp', 0.3, 0.9); // 琶音短促、有彈撥感

  if (c.kick[s] && intensity >= t.layers.kick && t.vols.kick > 0) {
    out.push({ kind: 'tone', wave: 'sine', f0: 160, f1: 45, dur: 0.12, vol: t.vols.kick });
  }
  if (c.snare[s] && intensity >= t.layers.snare && t.vols.snare > 0) {
    out.push({ kind: 'noise', dur: 0.1, vol: t.vols.snare, hp: 1800 });
    out.push({ kind: 'tone', wave: 'triangle', f0: 200, f1: 120, dur: 0.06, vol: t.vols.snare * 0.6 });
  }
  if (c.hat[s] && intensity >= t.layers.hat && t.vols.hat > 0) {
    out.push({ kind: 'noise', dur: 0.035, vol: t.vols.hat, hp: 7000 });
  }
  return out;
}
