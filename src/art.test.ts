import { describe, expect, it } from 'vitest';
import { ART, ArtName, PALETTE, TILE_PX } from './art';

describe('像素美術資料', () => {
  const names = Object.keys(ART) as ArtName[];

  it('有所有需要的圖', () => {
    for (const n of [
      'militia', 'archer', 'healer', 'zombie', 'wolf', 'soldier', 'demon', 'ram',
      'bossUndead', 'bossWolf', 'bossSiege', 'bossBlood',
      'grass1', 'grass2', 'grass3', 'floor', 'wall', 'wallCracked', 'barricade', 'house', 'bell', 'arrow',
    ])
      expect(names).toContain(n);
  });

  for (const name of names) {
    it(`${name}：${TILE_PX}×${TILE_PX}，只使用調色盤裡的顏色`, () => {
      const rows = ART[name];
      expect(rows).toHaveLength(TILE_PX);
      rows.forEach((r, y) => {
        expect(r.length, `第 ${y} 行長度（${r}）`).toBe(TILE_PX);
        for (const ch of r) if (ch !== '.') expect(PALETTE[ch], `未知顏色「${ch}」在第 ${y} 行`).toBeDefined();
      });
    });
  }

  it('角色與敵人都有輪廓色（避免在地形上糊成一團）', () => {
    for (const n of ['militia', 'archer', 'healer', 'zombie', 'wolf', 'soldier', 'demon', 'ram', 'bossUndead', 'bossWolf', 'bossSiege', 'bossBlood'] as const) {
      expect(ART[n].join('')).toContain('k');
    }
  });

  it('調色盤顏色都是合法的色碼，且互不相同', () => {
    const values = Object.values(PALETTE);
    for (const v of values) expect(v).toMatch(/^#[0-9a-f]{6}$/);
    expect(new Set(values).size).toBe(values.length);
  });

  it('不同的圖不會完全一樣（排除複製貼上忘了改）', () => {
    const seen = new Map<string, string>();
    for (const n of names) {
      const key = ART[n].join('|');
      expect(seen.get(key), `${n} 與 ${seen.get(key)} 相同`).toBeUndefined();
      seen.set(key, n);
    }
  });
});
