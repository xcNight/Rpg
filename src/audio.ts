// 音效引擎：依 src/game/sfx.ts 的配方，用 Web Audio 即時合成 8-bit 風格的聲音，不需要任何音檔。
// 瀏覽器規定要「使用者點擊或按鍵之後」才能發聲，所以 AudioContext 在第一次互動時才建立。
import { durationOf, MIN_GAP_MS, RECIPES, SFX_NAMES, SfxName, Voice } from './game/sfx';

const MUTE_KEY = 'last-night.mute.v1';
const MUSIC_KEY = 'last-night.music.v1';
/** 同時最多播放幾個音效；超過就丟掉新的（戰鬥很密集時避免炸掉） */
const MAX_LIVE = 24;
/** 總音量。配方的音量刻意訂得很保守（疊在一起不會爆），這裡統一放大；壓縮器負責壓住疊加後的尖峰 */
export const MASTER_VOLUME = 2.2;

let ac: AudioContext | null = null;
let master: GainNode | null = null;
let noiseBuffer: AudioBuffer | null = null;
let muted = readMuted();
let live = 0;
const lastPlayed = new Map<SfxName, number>();

function readMuted(): boolean {
  try {
    return localStorage.getItem(MUTE_KEY) === '1';
  } catch {
    return false;
  }
}

export const isMuted = (): boolean => muted;

let musicMuted = readFlag(MUSIC_KEY);
export const isMusicMuted = (): boolean => musicMuted;
export function setMusicMuted(value: boolean): void {
  musicMuted = value;
  writeFlag(MUSIC_KEY, value);
}

function readFlag(key: string): boolean {
  try {
    return localStorage.getItem(key) === '1';
  } catch {
    return false;
  }
}
function writeFlag(key: string, value: boolean): void {
  try {
    localStorage.setItem(key, value ? '1' : '0');
  } catch {
    /* 存不了就算了 */
  }
}

/** 給音樂引擎使用：目前的音訊環境、總輸出與雜訊。互動前（尚未建立）回傳 null */
export function getAudio(): { ac: AudioContext; out: AudioNode; noise: AudioBuffer } | null {
  return ac && master && noiseBuffer ? { ac, out: master, noise: noiseBuffer } : null;
}

export function setMuted(value: boolean): void {
  muted = value;
  writeFlag(MUTE_KEY, value);
}

/** 固定種子的白色雜訊，讓每次播放的「沙沙聲」一致 */
export function makeNoise(ctx: BaseAudioContext): AudioBuffer {
  const buf = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
  const data = buf.getChannelData(0);
  let seed = 12345;
  for (let i = 0; i < data.length; i++) {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    data[i] = seed / 2147483648 - 1;
  }
  return buf;
}

/**
 * 把一組音排進音訊環境（即時或離線都可以），回傳最後一個音結束的時間。
 * 每個音都有 3 毫秒的起音與指數衰減，避免開頭和結尾的「啪」聲。
 */
export function schedule(ctx: BaseAudioContext, dest: AudioNode, noise: AudioBuffer, voices: Voice[], when: number): number {
  let end = when;
  for (const v of voices) {
    const t0 = when + (v.at ?? 0);
    const t1 = t0 + v.dur;
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(0.0001, t0);
    if (v.kind === 'tone' && v.hold !== undefined) {
      // 保持型：快速起音、維持到 hold 的位置、再收尾（音樂的長音符用）
      gain.gain.exponentialRampToValueAtTime(v.vol, t0 + 0.006);
      gain.gain.setValueAtTime(v.vol, t0 + Math.max(0.006, v.dur * v.hold));
      gain.gain.exponentialRampToValueAtTime(0.0001, t1);
    } else {
      gain.gain.exponentialRampToValueAtTime(v.vol, t0 + 0.003);
      gain.gain.exponentialRampToValueAtTime(0.0001, t1);
    }
    gain.connect(dest);
    if (v.kind === 'tone') {
      const osc = ctx.createOscillator();
      osc.type = v.wave;
      osc.frequency.setValueAtTime(v.f0, t0);
      if (v.f1 !== undefined) osc.frequency.exponentialRampToValueAtTime(v.f1, t1);
      osc.connect(gain);
      osc.start(t0);
      osc.stop(t1 + 0.02);
    } else {
      const src = ctx.createBufferSource();
      src.buffer = noise;
      src.loop = true;
      let node: AudioNode = src;
      for (const [type, freq] of [['highpass', v.hp], ['lowpass', v.lp]] as const) {
        if (freq === undefined) continue;
        const f = ctx.createBiquadFilter();
        f.type = type;
        f.frequency.value = freq;
        node.connect(f);
        node = f;
      }
      node.connect(gain);
      src.start(t0);
      src.stop(t1 + 0.02);
    }
    end = Math.max(end, t1 + 0.02);
  }
  return end;
}

// 分頁切到背景就暫停所有聲音（含音樂的排程），回來再繼續
document.addEventListener('visibilitychange', () => {
  if (!ac) return;
  if (document.hidden) void ac.suspend();
  else void ac.resume();
});

/** 在使用者第一次互動時呼叫：建立（或恢復）音訊環境。不支援 Web Audio 的瀏覽器會安靜地什麼都不做 */
export function ensureAudio(): void {
  if (ac) {
    if (ac.state === 'suspended') void ac.resume();
    return;
  }
  const AC = window.AudioContext ?? (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
  if (!AC) return;
  try {
    ac = new AC();
  } catch {
    return;
  }
  master = ac.createGain();
  master.gain.value = MASTER_VOLUME;
  // 壓縮器：多個音效疊在一起時自動壓低，避免爆音
  const comp = ac.createDynamicsCompressor();
  comp.threshold.value = -12;
  comp.knee.value = 10;
  comp.ratio.value = 8;
  master.connect(comp);
  comp.connect(ac.destination);
  noiseBuffer = makeNoise(ac);
}

export function play(name: SfxName): void {
  if (muted || !ac || !master || !noiseBuffer) return;
  if (ac.state !== 'running') {
    void ac.resume();
    return; // 還沒被允許發聲，這個音效就略過
  }
  const now = performance.now();
  if (now - (lastPlayed.get(name) ?? -1e9) < (MIN_GAP_MS[name] ?? 0)) return;
  if (live >= MAX_LIVE) return;
  lastPlayed.set(name, now);
  live++;
  const end = schedule(ac, master, noiseBuffer, RECIPES[name], ac.currentTime + 0.005);
  setTimeout(() => {
    live--;
  }, Math.max(0, (end - ac.currentTime) * 1000) + 30);
}

export interface Measurement {
  /** 最大振幅（0 到 1，超過 1 就會爆音） */
  peak: number;
  /** 有聲音的部分的均方根（音量感） */
  rms: number;
  /** 第一個聲音出現的時間（秒） */
  startsAt: number;
  /** 最後一個聲音結束的時間（秒） */
  endsAt: number;
}

/** 離線渲染一個音效並量測波形，用來驗證「有聲、不爆音、長度對」（測試用，不會發出聲音） */
export async function measure(name: SfxName): Promise<Measurement> {
  const rate = 44100;
  const seconds = durationOf(name) + 0.3;
  const oc = new OfflineAudioContext(1, Math.ceil(seconds * rate), rate);
  const out = oc.createGain();
  out.gain.value = MASTER_VOLUME;
  out.connect(oc.destination);
  schedule(oc, out, makeNoise(oc), RECIPES[name], 0);
  const data = (await oc.startRendering()).getChannelData(0);
  let peak = 0;
  let first = -1;
  let last = -1;
  let sum = 0;
  let n = 0;
  for (let i = 0; i < data.length; i++) {
    const a = Math.abs(data[i]);
    if (a > peak) peak = a;
    if (a > 0.002) {
      if (first < 0) first = i;
      last = i;
      sum += a * a;
      n++;
    }
  }
  return { peak, rms: n > 0 ? Math.sqrt(sum / n) : 0, startsAt: first < 0 ? -1 : first / rate, endsAt: last < 0 ? -1 : last / rate };
}

export { SFX_NAMES };
