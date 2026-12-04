import { describe, expect, it } from 'vitest';
import { BARS, barSteps, compile, loopSeconds, noteFreq, parseBar, STEPS_PER_BAR, stepVoices, TRACK_NAMES, TRACKS } from './music';

describe('音名與解析', () => {
  it('A4 是 440 Hz，C4 約 261.63 Hz，八度頻率加倍', () => {
    expect(noteFreq('A4')).toBeCloseTo(440, 5);
    expect(noteFreq('C4')).toBeCloseTo(261.63, 1);
    expect(noteFreq('A5')).toBeCloseTo(880, 5);
    expect(noteFreq('A3')).toBeCloseTo(220, 5);
  });

  it('升降號：C#4 比 C4 高半音，Bb3 與 A#3 相同', () => {
    expect(noteFreq('C#4') / noteFreq('C4')).toBeCloseTo(Math.pow(2, 1 / 12), 6);
    expect(noteFreq('Bb3')).toBeCloseTo(noteFreq('A#3'), 6);
  });

  it('不合法的音名會丟出錯誤', () => {
    for (const bad of ['H4', 'A', '4A', 'A#', 'Cb', 'c4', '']) expect(() => noteFreq(bad), bad).toThrow();
  });

  it('小節解析：音、休息、預設長度 1', () => {
    expect(parseBar('E5:6 .:4 D5 C5:5')).toEqual([
      { note: 'E5', steps: 6 },
      { note: null, steps: 4 },
      { note: 'D5', steps: 1 },
      { note: 'C5', steps: 5 },
    ]);
    expect(() => parseBar('E5:0')).toThrow();
    expect(() => parseBar('E5:x')).toThrow();
  });
});

describe('四首曲子', () => {
  for (const name of TRACK_NAMES) {
    const t = TRACKS[name];

    it(`${name}：每個聲部都是 ${BARS} 小節，每小節剛好 ${STEPS_PER_BAR} 個 step`, () => {
      for (const ch of ['lead', 'bass', 'arp'] as const) {
        expect(t[ch], `${name}.${ch} 的小節數`).toHaveLength(BARS);
        t[ch].forEach((bar, i) => expect(barSteps(bar), `${name}.${ch} 第 ${i + 1} 小節`).toBe(STEPS_PER_BAR));
      }
    });

    it(`${name}：所有音名都能解析，音高在合理範圍`, () => {
      for (const ch of ['lead', 'bass', 'arp'] as const) {
        for (const bar of t[ch]) {
          for (const ev of parseBar(bar)) {
            if (ev.note === null) continue;
            const f = noteFreq(ev.note);
            expect(f).toBeGreaterThan(30); // 比 B0 低很多就聽不見了
            expect(f).toBeLessThan(2200); // 比 C7 高會很刺耳
          }
        }
      }
    });

    it(`${name}：編譯後的各聲部長度都等於整首曲子的 step 數`, () => {
      const c = compile(name);
      expect(c.totalSteps).toBe(BARS * STEPS_PER_BAR);
      for (const ch of ['lead', 'bass', 'arp', 'kick', 'snare', 'hat'] as const) expect(c[ch]).toHaveLength(c.totalSteps);
    });

    it(`${name}：低音與琶音每個小節開頭都有音（循環時不會突然斷掉）`, () => {
      const c = compile(name);
      for (let bar = 0; bar < BARS; bar++) {
        expect(c.bass[bar * STEPS_PER_BAR], `${name} 低音第 ${bar + 1} 小節`).not.toBeNull();
        expect(c.arp[bar * STEPS_PER_BAR], `${name} 琶音第 ${bar + 1} 小節`).not.toBeNull();
      }
    });

    it(`${name}：鼓的位置都在小節範圍內、音量為合理值`, () => {
      for (const k of ['kick', 'snare', 'hat'] as const) for (const s of t.drums[k]) expect(s >= 0 && s < STEPS_PER_BAR).toBe(true);
      for (const v of Object.values(t.vols)) {
        expect(v).toBeGreaterThanOrEqual(0);
        expect(v).toBeLessThanOrEqual(0.2);
      }
      for (const v of Object.values(t.layers)) expect(v >= 0 && v <= 1).toBe(true);
    });

    it(`${name}：一首的長度適中（10 到 30 秒，循環才不會太煩）`, () => {
      expect(loopSeconds(name)).toBeGreaterThan(10);
      expect(loopSeconds(name)).toBeLessThan(30);
    });
  }

  it('速度：營地最慢、首領戰最快，夜晚比白天快', () => {
    expect(TRACKS.camp.bpm).toBeLessThan(TRACKS.day.bpm);
    expect(TRACKS.day.bpm).toBeLessThan(TRACKS.night.bpm);
    expect(TRACKS.night.bpm).toBeLessThan(TRACKS.boss.bpm);
  });

  it('夜晚的層次依強度加入：低音與琶音先有，鼓、啪嗒、旋律依序加入', () => {
    const l = TRACKS.night.layers;
    expect(l.bass).toBe(0);
    expect(l.arp).toBe(0);
    expect(l.kick).toBeLessThan(l.snare);
    expect(l.snare).toBeLessThan(l.hat);
    expect(l.hat).toBeLessThan(l.lead);
    expect(l.lead).toBeLessThan(1);
  });

  it('營地沒有鼓，夜晚與首領戰都有鼓', () => {
    expect(TRACKS.camp.drums.kick).toHaveLength(0);
    expect(TRACKS.night.drums.kick.length).toBeGreaterThan(0);
    expect(TRACKS.boss.drums.kick.length).toBeGreaterThan(0);
  });

  it('四首曲子互不相同', () => {
    const keys = TRACK_NAMES.map((n) => JSON.stringify([TRACKS[n].lead, TRACKS[n].bass]));
    expect(new Set(keys).size).toBe(TRACK_NAMES.length);
  });
});


describe('依強度決定聲部（stepVoices）', () => {
  const hasKick = (v: ReturnType<typeof stepVoices>) => v.some((x) => x.kind === 'tone' && x.wave === 'sine');
  const hasNoise = (v: ReturnType<typeof stepVoices>) => v.some((x) => x.kind === 'noise');

  it('夜晚：強度低時只有低音與琶音，沒有鼓', () => {
    const v = stepVoices('night', 0, 0.1);
    expect(v.length).toBeGreaterThan(0);
    expect(hasKick(v)).toBe(false);
    expect(hasNoise(v)).toBe(false);
  });

  it('夜晚：大鼓在強度 0.3 以上加入，小鼓與啪嗒更晚', () => {
    expect(hasKick(stepVoices('night', 0, 0.29))).toBe(false);
    expect(hasKick(stepVoices('night', 0, 0.31))).toBe(true);
    // step 4 有小鼓（噪音）；step 2 有啪嗒
    expect(hasNoise(stepVoices('night', 4, 0.4))).toBe(false);
    expect(hasNoise(stepVoices('night', 4, 0.5))).toBe(true);
    expect(hasNoise(stepVoices('night', 2, 0.5))).toBe(false);
    expect(hasNoise(stepVoices('night', 2, 0.6))).toBe(true);
  });

  it('夜晚：主旋律在強度 0.65 以上才加入', () => {
    // 第 1 小節 step 0 是旋律的 A4（440 Hz）起音
    const lead = (lv: number) => stepVoices('night', 0, lv).some((x) => x.kind === 'tone' && Math.abs(x.f0 - 440) < 0.5 && x.wave === 'square');
    expect(lead(0.6)).toBe(false);
    expect(lead(0.7)).toBe(true);
  });

  it('同一個 step，強度越高聲音越多（不會減少）', () => {
    for (let s = 0; s < 128; s++) {
      let prev = 0;
      for (const lv of [0, 0.2, 0.4, 0.6, 0.8, 1]) {
        const n = stepVoices('night', s, lv).length;
        expect(n).toBeGreaterThanOrEqual(prev);
        prev = n;
      }
    }
  });

  it('營地沒有任何鼓；營地、白天、首領戰不受強度影響', () => {
    for (let s = 0; s < 128; s++) {
      expect(hasKick(stepVoices('camp', s, 1))).toBe(false);
      expect(hasNoise(stepVoices('camp', s, 1))).toBe(false);
      for (const n of ['camp', 'day', 'boss'] as const) {
        expect(stepVoices(n, s, 0).length).toBe(stepVoices(n, s, 1).length);
      }
    }
  });

  it('所有聲音的參數合理，長音符使用保持型包絡', () => {
    for (const n of TRACK_NAMES) {
      for (let s = 0; s < 128; s++) {
        for (const v of stepVoices(n, s, 1)) {
          expect(v.vol).toBeGreaterThan(0);
          expect(v.vol).toBeLessThanOrEqual(0.2);
          expect(v.dur).toBeGreaterThan(0);
          expect(v.dur).toBeLessThanOrEqual(1.4);
          if (v.kind === 'tone' && v.wave !== 'sine' && v.f0 > 100) {
            if (v.hold !== undefined) {
              expect(v.hold).toBeGreaterThan(0);
              expect(v.hold).toBeLessThanOrEqual(1);
            }
          }
        }
      }
    }
    // 營地低音是 8 個 step 的二分音符，必須是保持型，否則會在前段就衰減殆盡
    const bass = stepVoices('camp', 0, 1).find((v) => v.kind === 'tone' && v.wave === 'triangle' && v.f0 < 120);
    expect(bass && bass.kind === 'tone' && bass.hold).toBeGreaterThan(0.5);
  });

  it('循環首尾相接：第 128 個 step 之後回到第 1 個', () => {
    for (const n of TRACK_NAMES) expect(stepVoices(n, 128, 1)).toEqual(stepVoices(n, 0, 1));
  });
});
