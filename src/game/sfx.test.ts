import { describe, expect, it } from 'vitest';
import { durationOf, MIN_GAP_MS, RECIPES, SFX_NAMES, SfxName } from './sfx';

describe('音效配方', () => {
  it('有所有需要的音效', () => {
    for (const n of [
      'click', 'select', 'order', 'coin', 'build', 'unlock', 'slash', 'shot', 'heal', 'hurt', 'kill',
      'villagerDeath', 'wallHit', 'breach', 'bellHit', 'boss', 'nightStart', 'dawn', 'win', 'lose',
    ] as SfxName[])
      expect(SFX_NAMES).toContain(n);
  });

  for (const name of SFX_NAMES) {
    it(`${name}：參數都在合理範圍`, () => {
      const voices = RECIPES[name];
      expect(voices.length).toBeGreaterThan(0);
      for (const v of voices) {
        expect(v.dur).toBeGreaterThan(0.01);
        expect(v.dur).toBeLessThanOrEqual(1.2);
        expect(v.vol).toBeGreaterThan(0);
        expect(v.vol).toBeLessThanOrEqual(0.3);
        expect(v.at ?? 0).toBeGreaterThanOrEqual(0);
        if (v.kind === 'tone') {
          expect(v.f0).toBeGreaterThanOrEqual(30);
          expect(v.f0).toBeLessThanOrEqual(4000);
          if (v.f1 !== undefined) {
            expect(v.f1).toBeGreaterThanOrEqual(30);
            expect(v.f1).toBeLessThanOrEqual(4000);
          }
        } else {
          if (v.lp !== undefined) expect(v.lp).toBeGreaterThan(100);
          if (v.hp !== undefined) expect(v.hp).toBeGreaterThan(50);
        }
      }
    });
  }

  it('同時發聲的音量總和不會過大（避免爆音）', () => {
    for (const n of SFX_NAMES) {
      // 把每個音的開始與結束當作時間點，檢查任一時刻同時發聲的音量總和
      const voices = RECIPES[n];
      const marks = new Set<number>();
      for (const v of voices) marks.add(v.at ?? 0);
      for (const t of marks) {
        const sum = voices.filter((v) => (v.at ?? 0) <= t && t < (v.at ?? 0) + v.dur).reduce((s, v) => s + v.vol, 0);
        expect(sum, `${n} 在 ${t}s 同時發聲的音量總和`).toBeLessThanOrEqual(0.4);
      }
    }
  });

  it('戰鬥音效很短（不拖泥帶水），場面音效較長', () => {
    for (const n of ['slash', 'shot', 'hurt', 'kill', 'wallHit', 'click'] as SfxName[]) expect(durationOf(n)).toBeLessThan(0.3);
    for (const n of ['boss', 'win', 'lose', 'nightStart'] as SfxName[]) expect(durationOf(n)).toBeGreaterThan(0.6);
    for (const n of SFX_NAMES) expect(durationOf(n)).toBeLessThanOrEqual(1.3);
  });

  it('密集出現的戰鬥音效有最短間隔', () => {
    for (const n of ['slash', 'shot', 'hurt', 'kill', 'wallHit'] as SfxName[]) expect(MIN_GAP_MS[n]).toBeGreaterThanOrEqual(60);
    for (const [n, g] of Object.entries(MIN_GAP_MS)) {
      expect(SFX_NAMES).toContain(n);
      expect(g).toBeLessThan(1000);
    }
  });
});
