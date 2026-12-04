// 音樂引擎：依 src/game/music.ts 的資料，用 Web Audio 即時合成循環的 8-bit 背景音樂。
// 採「前瞻排程」：每 50 毫秒檢查一次，把接下來 0.25 秒內的音符排進音訊時鐘，節奏才會穩定準確，
// 不會因為頁面忙碌或計時器抖動而忽快忽慢。
import { getAudio, isMusicMuted, makeNoise, MASTER_VOLUME, schedule } from './audio';
import { compile, loopSeconds, stepSeconds, stepVoices, TRACKS, TrackName } from './game/music';

/** 音樂相對於音效的音量：音樂是背景，要壓在音效底下 */
export const MUSIC_VOLUME = 0.3;
const LOOKAHEAD_SECONDS = 0.25;
const TICK_MS = 50;
const CROSSFADE_SECONDS = 0.6;

interface Playing {
  name: TrackName;
  bus: GainNode;
  step: number;
  /** 下一個 step 在音訊時鐘上的時間 */
  next: number;
}

let wanted: TrackName | null = null;
let intensity = 1;
let cur: Playing | null = null;
let startDelay = 0.06;

/** 設定想聽的曲子（null 表示停止）。切換時舊的淡出、新的淡入；相同曲子不會重新開始 */
export function setMusicTrack(name: TrackName | null): void {
  wanted = name;
}

/** 戰況強度 0 到 1，決定夜晚曲子加入哪些聲部 */
export function setMusicIntensity(x: number): void {
  intensity = Math.max(0, Math.min(1, x));
}

export function musicState(): { track: TrackName | null; wanted: TrackName | null; intensity: number } {
  return { track: cur ? cur.name : null, wanted, intensity };
}

function stop(p: Playing, fade: number, now: number): void {
  const g = p.bus.gain;
  g.cancelScheduledValues(now);
  g.setValueAtTime(g.value, now);
  g.linearRampToValueAtTime(0, now + fade);
  // 淡出完成後拆掉節點，釋放資源
  setTimeout(() => p.bus.disconnect(), (fade + 0.6) * 1000);
  if (cur === p) cur = null;
}

function tick(): void {
  const a = getAudio();
  if (!a || a.ac.state !== 'running') return; // 還沒有互動、或分頁在背景
  const { ac } = a;
  const now = ac.currentTime;

  if (isMusicMuted() || wanted === null) {
    if (cur) stop(cur, wanted === null ? 1.2 : 0.15, now);
    return;
  }
  if (cur && cur.name !== wanted) {
    stop(cur, CROSSFADE_SECONDS, now);
    startDelay = 0.35; // 新曲稍晚一點進來，和淡出的舊曲交疊但不互相蓋掉
  }
  if (!cur) {
    const bus = ac.createGain();
    bus.gain.setValueAtTime(0, now);
    bus.gain.linearRampToValueAtTime(MUSIC_VOLUME, now + 0.5);
    bus.connect(a.out);
    cur = { name: wanted, bus, step: 0, next: now + startDelay };
    startDelay = 0.06;
  }
  // 分頁暫停或被卡住太久之後回來：從現在接續，不要一口氣補播
  if (cur.next < now - 0.1) cur.next = now + 0.05;

  const t = TRACKS[cur.name];
  const sec = stepSeconds(t.bpm);
  const total = compile(cur.name).totalSteps;
  while (cur.next < now + LOOKAHEAD_SECONDS) {
    schedule(ac, cur.bus, a.noise, stepVoices(cur.name, cur.step, intensity), cur.next);
    cur.next += sec;
    cur.step = (cur.step + 1) % total;
  }
}

setInterval(tick, TICK_MS);

export interface TrackMeasurement {
  /** 最大振幅（未經壓縮器，所以是保守的估計） */
  peak: number;
  rms: number;
  seconds: number;
  /** 每個小節的 rms，用來檢查沒有「整個小節突然沒聲音」 */
  barRms: number[];
  /** 最長的連續無聲時間（秒） */
  longestSilence: number;
}

/** 離線渲染一首曲子的完整一輪並量測波形（測試用，不會發出聲音） */
export async function measureTrack(name: TrackName, level = 1): Promise<TrackMeasurement> {
  const rate = 22050;
  const t = TRACKS[name];
  const sec = stepSeconds(t.bpm);
  const c = compile(name);
  const seconds = loopSeconds(name);
  const oc = new OfflineAudioContext(1, Math.ceil((seconds + 1) * rate), rate);
  const out = oc.createGain();
  out.gain.value = MASTER_VOLUME * MUSIC_VOLUME;
  out.connect(oc.destination);
  const noise = makeNoise(oc);
  for (let s = 0; s < c.totalSteps; s++) schedule(oc, out, noise, stepVoices(name, s, level), s * sec);
  const data = (await oc.startRendering()).getChannelData(0);

  let peak = 0;
  for (let i = 0; i < data.length; i++) peak = Math.max(peak, Math.abs(data[i]));
  const barLen = Math.floor(16 * sec * rate);
  const barRms: number[] = [];
  let all = 0;
  let allN = 0;
  for (let b = 0; b < 8; b++) {
    let sum = 0;
    for (let i = b * barLen; i < (b + 1) * barLen; i++) sum += data[i] * data[i];
    barRms.push(Math.sqrt(sum / barLen));
    all += sum;
    allN += barLen;
  }
  let run = 0;
  let longest = 0;
  for (let i = 0; i < Math.floor(seconds * rate); i++) {
    if (Math.abs(data[i]) < 0.002) {
      run++;
      longest = Math.max(longest, run);
    } else run = 0;
  }
  return { peak, rms: Math.sqrt(all / allN), seconds, barRms, longestSilence: longest / rate };
}
