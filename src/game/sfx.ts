// 音效配方：純資料，描述每個音效由哪些「音」與「雜訊」疊成。不依賴瀏覽器，方便用測試檢查。
// 引擎（src/audio.ts）依配方用 Web Audio 即時合成，所以不需要任何音檔。

export type SfxName =
  | 'click' | 'select' | 'order' | 'coin' | 'build' | 'unlock'
  | 'slash' | 'shot' | 'heal' | 'hurt' | 'kill' | 'villagerDeath'
  | 'wallHit' | 'breach' | 'bellHit' | 'boss'
  | 'nightStart' | 'dawn' | 'win' | 'lose';

/** 一個音：頻率可由 f0 滑到 f1（8-bit 常見的滑音） */
export interface ToneVoice {
  kind: 'tone';
  wave: 'square' | 'triangle' | 'sawtooth' | 'sine';
  f0: number;
  f1?: number;
  /** 相對於音效開始的延遲（秒） */
  at?: number;
  dur: number;
  vol: number;
  /**
   * 音量保持滿格的比例（0 到 1），之後才收尾。沒有設定時是「一開始最響、之後指數衰減」，
   * 適合短促的音效；音樂的長音符需要保持，所以設定這個值。
   */
  hold?: number;
}

/** 一段雜訊，可用低通／高通濾波調出「爆裂」或「沙沙」的音色 */
export interface NoiseVoice {
  kind: 'noise';
  at?: number;
  dur: number;
  vol: number;
  lp?: number;
  hp?: number;
}

export type Voice = ToneVoice | NoiseVoice;

const tone = (wave: ToneVoice['wave'], f0: number, dur: number, vol: number, extra: Partial<ToneVoice> = {}): ToneVoice => ({
  kind: 'tone', wave, f0, dur, vol, ...extra,
});
const noise = (dur: number, vol: number, extra: Partial<NoiseVoice> = {}): NoiseVoice => ({ kind: 'noise', dur, vol, ...extra });

/** 依序排開的短音（琶音、號角），每個音 step 秒 */
function arpeggio(wave: ToneVoice['wave'], freqs: number[], step: number, vol: number, hold = 1): ToneVoice[] {
  return freqs.map((f, i) => tone(wave, f, step * hold, vol, { at: i * step }));
}

export const RECIPES: Record<SfxName, Voice[]> = {
  // ── 介面 ──
  click: [tone('square', 880, 0.04, 0.10), tone('square', 1320, 0.03, 0.07, { at: 0.03 })],
  select: [tone('square', 660, 0.04, 0.10), tone('square', 990, 0.05, 0.10, { at: 0.04 })],
  order: [tone('triangle', 440, 0.08, 0.16, { f1: 587 })],
  coin: [tone('square', 988, 0.07, 0.10), tone('square', 1319, 0.20, 0.10, { at: 0.07 })],
  build: [
    noise(0.04, 0.22, { lp: 2500 }), tone('square', 180, 0.05, 0.12),
    noise(0.04, 0.22, { lp: 2500, at: 0.11 }), tone('square', 160, 0.05, 0.12, { at: 0.11 }),
  ],
  unlock: arpeggio('triangle', [659, 880, 1175, 1568], 0.07, 0.16, 1.6),
  // ── 戰鬥 ──
  slash: [noise(0.06, 0.18, { lp: 3500, hp: 600 }), tone('sawtooth', 200, 0.08, 0.10, { f1: 90 })],
  shot: [tone('square', 1300, 0.10, 0.08, { f1: 300 }), noise(0.03, 0.08, { hp: 3000 })],
  heal: arpeggio('triangle', [523, 659, 784], 0.07, 0.10, 1.4),
  hurt: [tone('square', 230, 0.12, 0.14, { f1: 110 })],
  kill: [noise(0.08, 0.16, { lp: 1400 }), tone('square', 320, 0.12, 0.09, { f1: 60 })],
  villagerDeath: [tone('sawtooth', 330, 0.45, 0.16, { f1: 82 }), noise(0.25, 0.08, { lp: 900 })],
  wallHit: [noise(0.07, 0.22, { lp: 900 }), tone('square', 120, 0.06, 0.12, { f1: 80 })],
  breach: [noise(0.35, 0.24, { lp: 1600 }), tone('sawtooth', 95, 0.35, 0.14, { f1: 40 })],
  bellHit: [tone('sine', 440, 0.7, 0.16), tone('sine', 880, 0.55, 0.09), tone('sine', 1320, 0.35, 0.05)],
  boss: [tone('sawtooth', 72, 1.0, 0.18, { f1: 46 }), tone('square', 55, 1.0, 0.07), noise(0.9, 0.10, { lp: 500 })],
  // ── 場面 ──
  nightStart: [tone('sawtooth', 110, 0.40, 0.14, { f1: 104 }), tone('sawtooth', 98, 0.55, 0.14, { at: 0.42 })],
  dawn: arpeggio('square', [392, 494, 587, 784], 0.11, 0.09, 1.5),
  win: [...arpeggio('square', [523, 523, 523, 659, 784], 0.12, 0.09, 1.3), tone('square', 1047, 0.5, 0.09, { at: 0.62 })],
  lose: arpeggio('sawtooth', [392, 330, 262, 196], 0.22, 0.12, 1.4),
};

export const SFX_NAMES = Object.keys(RECIPES) as SfxName[];

/** 同一種音效兩次播放之間的最短間隔（毫秒）。戰鬥中事件很密集，不限制會變成一團噪音 */
export const MIN_GAP_MS: Partial<Record<SfxName, number>> = {
  slash: 90,
  shot: 90,
  heal: 250,
  hurt: 120,
  kill: 90,
  wallHit: 120,
  bellHit: 300,
  villagerDeath: 300,
  click: 30,
};

/** 一個音效從開始到最後一個音結束的長度（秒） */
export function durationOf(name: SfxName): number {
  return Math.max(...RECIPES[name].map((v) => (v.at ?? 0) + v.dur));
}
