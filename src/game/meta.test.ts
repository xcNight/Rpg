import { describe, expect, it } from 'vitest';
import { BUILDING_INFO, FORGE_IRON, HERB_GARDEN_HEAL } from './buildings';
import {
  buy,
  buyBlocker,
  embersFor,
  newMeta,
  optionsFor,
  parseMeta,
  recordRun,
  serializeMeta,
  UNLOCKS,
  WIN_BONUS,
} from './meta';
import { BASE_DISASTERS, disasterFor } from './disaster';
import { BASE_ORIGINS } from './people';
import { buildable, constructBuilding, createRun, makeRoster, resolveDay, Run, settleNight, startNight } from './run';
import { parseRun, serializeRun } from './save';
import { DEFAULT_ROSTER, update } from './sim';

const plainRun = (seed = 1, disaster?: 'undead' | 'bloodMoon') =>
  createRun(seed, 7, disaster, DEFAULT_ROSTER.map((r) => ({ ...r })));

/** 把一局直接設成已結束 */
const ended = (run: Run, status: 'won' | 'lost', night = run.night) => {
  run.status = status;
  run.night = night;
  return run;
};

describe('餘燼', () => {
  it('撐過的夜晚 ×3 ＋ 存活人數 ×2；陷落時只算撐過的夜晚', () => {
    const lost = ended(plainRun(), 'lost', 4); // 撐過 3 夜
    expect(embersFor(lost)).toMatchObject({ survivedNights: 3, survivors: 6, won: false, total: 3 * 3 + 6 * 2 });
    const first = ended(plainRun(), 'lost', 1);
    expect(embersFor(first).survivedNights).toBe(0);
  });

  it('通關額外加 15，且算滿七夜', () => {
    const won = ended(plainRun(), 'won', 7);
    expect(embersFor(won)).toMatchObject({ survivedNights: 7, won: true, total: 7 * 3 + 6 * 2 + WIN_BONUS });
  });

  it('血月的餘燼 ×1.5', () => {
    const a = ended(plainRun(1, 'undead'), 'won', 7);
    const b = ended(plainRun(1, 'bloodMoon'), 'won', 7);
    expect(embersFor(b).total).toBe(Math.round(embersFor(a).total * 1.5));
  });

  it('記錄一局：累計餘燼與統計，只能記錄已結束的局', () => {
    const meta = newMeta();
    expect(() => recordRun(meta, plainRun())).toThrow();
    const gained = recordRun(meta, ended(plainRun(), 'lost', 4));
    expect(meta).toMatchObject({ embers: gained, earned: gained, runs: 1, wins: 0, bestNights: 3 });
    recordRun(meta, ended(plainRun(), 'won', 7));
    expect(meta.runs).toBe(2);
    expect(meta.wins).toBe(1);
    expect(meta.bestNights).toBe(7);
    recordRun(meta, ended(plainRun(), 'lost', 2));
    expect(meta.bestNights).toBe(7); // 不會被較差的局蓋掉
  });

  it('真實的一局打完後可以結算餘燼', () => {
    const run = plainRun(3);
    const g = startNight(run);
    g.bellHp = 0;
    update(g, 0.1);
    settleNight(run, g);
    expect(run.status).toBe('lost');
    const meta = newMeta();
    expect(recordRun(meta, run)).toBe(0 + 6 * 2); // 第 1 夜就陷落：沒有撐過的夜晚，只有存活人數
  });
});

describe('解鎖', () => {
  it('開局沒有任何解鎖：只有基礎出身、沒有建築、沒有血月', () => {
    const { options, disasters } = optionsFor(newMeta());
    expect(options.origins).toEqual(BASE_ORIGINS);
    expect(options.buildings).toEqual([]);
    expect(disasters).toEqual(BASE_DISASTERS);
  });

  it('餘燼不足不能買，並說明還差多少，也不會扣任何東西', () => {
    const meta = newMeta();
    meta.embers = 10;
    meta.earned = 10;
    expect(buyBlocker(meta, 'origin:carpenter')).toContain('還差 15');
    expect(buy(meta, 'origin:carpenter')).toBe(false);
    expect(meta.embers).toBe(10);
    expect(meta.unlocked).toEqual([]);
  });

  it('購買會扣餘燼並解鎖；不能重複購買；不存在的項目無法購買', () => {
    const meta = newMeta();
    meta.embers = 100;
    meta.earned = 100;
    expect(buy(meta, 'origin:carpenter')).toBe(true);
    expect(meta.embers).toBe(75);
    expect(buyBlocker(meta, 'origin:carpenter')).toBe('已經解鎖');
    expect(buy(meta, 'origin:carpenter')).toBe(false);
    expect(meta.embers).toBe(75);
    expect(buy(meta, 'origin:nothing')).toBe(false);
  });

  it('解鎖後，新的一局才有對應的選項', () => {
    const meta = newMeta();
    meta.embers = 1000;
    meta.earned = 1000;
    for (const u of UNLOCKS) expect(buy(meta, u.id)).toBe(true);
    const { options, disasters } = optionsFor(meta);
    expect(options.origins).toEqual(expect.arrayContaining(['carpenter', 'scout', 'herbalist', 'mercenary', ...BASE_ORIGINS]));
    expect(options.buildings.sort()).toEqual(['forge', 'herbGarden', 'watchtower']);
    expect(disasters).toContain('bloodMoon');
  });

  it('所有解鎖的總價合理：約 10 局可以全部解鎖', () => {
    const total = UNLOCKS.reduce((s, u) => s + u.cost, 0);
    expect(total).toBeGreaterThan(200);
    expect(total).toBeLessThan(400);
  });

  it('解鎖的出身真的會出現在新的名冊與災厄抽取中', () => {
    const pool = [...BASE_ORIGINS, 'carpenter', 'herbalist', 'scout', 'mercenary'] as const;
    const seen = new Set<string>();
    for (let seed = 1; seed <= 300; seed++) for (const m of makeRoster(seed, [...pool])) seen.add(m.origin);
    for (const o of ['carpenter', 'herbalist', 'scout', 'mercenary']) expect(seen.has(o)).toBe(true);
    // 沒解鎖時永遠抽不到
    for (let seed = 1; seed <= 300; seed++) for (const m of makeRoster(seed)) expect(pool.slice(6)).not.toContain(m.origin);
    const dis = new Set<string>();
    for (let seed = 1; seed <= 200; seed++) dis.add(disasterFor(seed, [...BASE_DISASTERS, 'bloodMoon']));
    expect(dis.has('bloodMoon')).toBe(true);
    for (let seed = 1; seed <= 200; seed++) expect(disasterFor(seed)).not.toBe('bloodMoon');
  });
});

describe('永久存檔', () => {
  it('存檔後讀回相同', () => {
    const meta = newMeta();
    meta.embers = 40;
    meta.earned = 90;
    meta.runs = 3;
    meta.wins = 1;
    meta.bestNights = 5;
    meta.unlocked = ['origin:scout'];
    expect(parseMeta(serializeMeta(meta))).toEqual(meta);
  });

  const mutate = (fn: (m: any) => void) => {
    const obj = JSON.parse(serializeMeta({ ...newMeta(), embers: 10, earned: 20, runs: 2, wins: 1, unlocked: ['origin:scout'] }));
    fn(obj.meta);
    return JSON.stringify(obj);
  };
  const bad: [string, (m: any) => void][] = [
    ['餘燼為負', (m) => (m.embers = -1)],
    ['餘燼不是整數', (m) => (m.embers = 1.5)],
    ['累計小於目前', (m) => (m.earned = 5)],
    ['通關多於局數', (m) => (m.wins = 9)],
    ['未知的解鎖', (m) => (m.unlocked = ['origin:wizard'])],
    ['解鎖重複', (m) => (m.unlocked = ['origin:scout', 'origin:scout'])],
    ['解鎖不是陣列', (m) => (m.unlocked = 'origin:scout')],
    ['缺少欄位', (m) => delete m.runs],
    ['數字離譜', (m) => (m.embers = 1e12)],
  ];
  for (const [name, fn] of bad) {
    it(`壞存檔會被拒絕：${name}`, () => {
      expect(parseMeta(mutate(fn))).toBeNull();
    });
  }
  it('空值、亂碼、版本不符都回傳 null', () => {
    expect(parseMeta(null)).toBeNull();
    expect(parseMeta('garbage')).toBeNull();
    expect(parseMeta('{"v":2,"meta":{}}')).toBeNull();
    expect(parseMeta(mutate(() => {}))).not.toBeNull();
  });
});

describe('新出身的白天效果', () => {
  const run = (patch: (r: Run) => void, seed = 1) => {
    const r = plainRun(seed);
    patch(r);
    return r;
  };

  it('工匠修築只耗 1 木石', () => {
    const r = run((x) => {
      x.resources.wood = 5;
      x.defense.hp[5 * 20 + 5] = 10;
      x.jobs[1] = 'build';
      x.roster[0].origin = 'carpenter';
    });
    resolveDay(r);
    expect(r.resources.wood).toBe(4);
    expect(r.defense.hp[5 * 20 + 5]).toBe(50);
  });

  it('工匠在只剩 1 木石時也能修築，其他人不行', () => {
    const make = (origin: 'carpenter' | 'guard') =>
      run((x) => {
        x.resources.wood = 1;
        x.defense.hp[5 * 20 + 5] = 10;
        x.jobs[1] = 'build';
        x.roster[0].origin = origin;
      });
    const a = make('carpenter');
    resolveDay(a);
    expect(a.defense.hp[5 * 20 + 5]).toBe(50);
    const b = make('guard');
    expect(resolveDay(b).join()).toContain('木石不足');
  });

  it('斥候搜刮時永遠不會受傷（其他人在同樣的種子下會）', () => {
    let guardHurt = 0;
    for (let seed = 1; seed <= 300; seed++) {
      const mk = (origin: 'scout' | 'guard') =>
        run((x) => {
          x.jobs[3] = 'scavenge';
          x.roster[2].origin = origin;
        }, seed);
      const s = mk('scout');
      resolveDay(s);
      expect(s.roster[2].hp).toBe(60);
      const g = mk('guard');
      resolveDay(g);
      if (g.roster[2].hp < 60) guardHurt++;
    }
    expect(guardHurt).toBeGreaterThan(40);
  });

  it('傭兵訓練不耗鐵料，也有完整加成', () => {
    const r = run((x) => {
      x.resources.iron = 0;
      x.jobs[1] = 'train';
      x.roster[0].origin = 'mercenary';
    });
    resolveDay(r);
    expect(r.resources.iron).toBe(0);
    expect(r.roster[0].powerMul).toBeCloseTo(1.25);
  });

  it('草藥師一次照料兩位傷者，每位 70%', () => {
    const r = run((x) => {
      for (const m of x.roster) x.jobs[m.id] = 'train';
      x.jobs[4] = 'heal';
      x.roster[3].origin = 'herbalist';
      x.roster[0].hp = 10; // 葛雷 10/120
      x.roster[1].hp = 40; // 瑪莎 40/120
      x.roster[2].hp = 59; // 芬恩 59/60（比例最高，不在前兩名）
    });
    resolveDay(r);
    expect(r.roster[0].hp).toBe(10 + 28); // 40 × 0.7
    expect(r.roster[1].hp).toBe(40 + 28);
    expect(r.roster[2].hp).toBe(59);
  });

  it('草藥師只有一位傷者時，只治療那一位', () => {
    const r = run((x) => {
      for (const m of x.roster) x.jobs[m.id] = 'train';
      x.jobs[4] = 'heal';
      x.roster[3].origin = 'herbalist';
      x.roster[0].hp = 10;
    });
    const report = resolveDay(r);
    expect(r.roster[0].hp).toBe(38);
    expect(report.filter((l) => l.includes('治療'))).toHaveLength(1);
  });
});

describe('建築', () => {
  const withBuildings = (...ids: ('watchtower' | 'herbGarden' | 'forge')[]) => {
    const run = createRun(1, 7, 'undead', DEFAULT_ROSTER.map((r) => ({ ...r })), {
      origins: BASE_ORIGINS,
      buildings: ids,
    });
    run.resources.wood = 30;
    return run;
  };

  it('沒有解鎖的建築不能建造', () => {
    const run = withBuildings();
    expect(buildable(run)).toEqual([]);
    expect(constructBuilding(run, 'forge')).toBe(false);
    expect(run.resources.wood).toBe(30);
  });

  it('建造會扣木石，每座只能建一次，木石不足不能建', () => {
    const run = withBuildings('forge', 'watchtower');
    expect(constructBuilding(run, 'forge')).toBe(true);
    expect(run.resources.wood).toBe(30 - BUILDING_INFO.forge.woodCost);
    expect(constructBuilding(run, 'forge')).toBe(false);
    expect(buildable(run)).toEqual(['watchtower']);
    run.resources.wood = 7;
    expect(constructBuilding(run, 'watchtower')).toBe(false);
    expect(run.resources.wood).toBe(7);
  });

  it('鐵料工坊每天產出鐵料，當天的訓練就能用', () => {
    const run = withBuildings('forge');
    constructBuilding(run, 'forge');
    run.resources.iron = 0;
    for (const m of run.roster) run.jobs[m.id] = 'rest';
    run.jobs[1] = 'train';
    resolveDay(run);
    // 產出 1 鐵料，被訓練用掉
    expect(run.resources.iron).toBe(FORGE_IRON - 1);
    expect(run.roster[0].powerMul).toBeCloseTo(1.35); // 衛兵 +10%，有鐵料
  });

  it('藥草園每天全員回血，不超過上限', () => {
    const run = withBuildings('herbGarden');
    constructBuilding(run, 'herbGarden');
    for (const m of run.roster) run.jobs[m.id] = 'train';
    run.roster[0].hp = 100;
    run.roster[2].hp = 55;
    const report = resolveDay(run);
    expect(run.roster[0].hp).toBe(100 + HERB_GARDEN_HEAL);
    expect(run.roster[2].hp).toBe(60);
    expect(report.join()).toContain('藥草園');
  });

  it('瞭望塔讓當夜所有弓手射程 +1，其他職業不受影響', () => {
    const run = withBuildings('watchtower');
    constructBuilding(run, 'watchtower');
    const g = startNight(run);
    for (const v of g.villagers) expect(v.rangeBonus).toBe(v.kind === 'archer' ? 1 : 0);
    const plain = startNight(withBuildings('watchtower'));
    for (const v of plain.villagers) expect(v.rangeBonus).toBe(0);
  });

  it('建築效果隨存檔保留', () => {
    const run = withBuildings('forge', 'watchtower');
    constructBuilding(run, 'forge');
    const loaded = parseRun(serializeRun(run))!;
    expect(loaded).toEqual(run);
    expect(loaded.built).toEqual(['forge']);
    expect(loaded.options.buildings).toEqual(['forge', 'watchtower']);
  });

  it('舊存檔沒有選項與建築欄位時，只有基礎出身且沒有建築', () => {
    const obj = JSON.parse(serializeRun(plainRun()));
    delete obj.run.options;
    delete obj.run.built;
    const loaded = parseRun(JSON.stringify(obj))!;
    expect(loaded.options).toEqual({ origins: BASE_ORIGINS, buildings: [] });
    expect(loaded.built).toEqual([]);
  });

  const mutate = (fn: (r: any) => void) => {
    const obj = JSON.parse(serializeRun(withBuildings('forge')));
    fn(obj.run);
    return JSON.stringify(obj);
  };
  it('壞存檔會被拒絕：未知建築、重複、已建但未解鎖、出身清單不合理', () => {
    expect(parseRun(mutate((r) => (r.options.buildings = ['castle'])))).toBeNull();
    expect(parseRun(mutate((r) => (r.options.buildings = ['forge', 'forge'])))).toBeNull();
    expect(parseRun(mutate((r) => (r.built = ['watchtower'])))).toBeNull();
    expect(parseRun(mutate((r) => (r.options.origins = ['smith', 'smith'])))).toBeNull();
    expect(parseRun(mutate((r) => (r.options.origins = ['wizard'])))).toBeNull();
    expect(parseRun(mutate((r) => (r.options.origins = ['smith'])))).toBeNull(); // 沒有弓手與醫者可抽
    expect(parseRun(mutate((r) => (r.options = null)))).toBeNull();
    expect(parseRun(mutate(() => {}))).not.toBeNull();
  });
});
