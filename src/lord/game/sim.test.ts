import { describe, expect, it } from 'vitest';
import { build, send } from './actions';
import { findSpot } from './bot';
import { DUNGEONS, FIELDS } from './data';
import { deserialize, serialize } from './save';
import { DAY_SECONDS, dungeonScene, fieldScene, Live, makeLive, runDay, step, STEP } from './sim';
import { gainXp, Game, LORD_ID, maxHp, newGame } from './state';
import { doorOf, EXITS, findPath, GRASS_COST_WALK, occupancy, tileIndex, TILE, townGrid } from './world';

const run = (g: Game, seconds: number, live = makeLive(g)) => {
  const n = Math.round(seconds / STEP);
  for (let i = 0; i < n; i++) step(g, live, STEP);
  return live;
};
/** 跑到條件成立為止（最多 limit 秒） */
const until = (g: Game, live: Live, cond: () => boolean, limit = 600) => {
  for (let t = 0; t < limit && !cond(); t += STEP) step(g, live, STEP);
  return cond();
};
const strong = (g: Game, xp = 3000) => {
  for (const m of g.members) {
    gainXp(m, xp);
    m.hp = maxHp(m);
    m.weapon = 3;
    m.armor = 3;
  }
};

describe('尋路', () => {
  it('會繞過建築，而且偏好走路', () => {
    const g = newGame(1);
    const grid = townGrid(g.buildings, g.roads);
    const occ = occupancy(g.buildings);
    const guild = g.buildings[0];
    const path = findPath(grid, { x: guild.x - 1, y: guild.y }, { x: guild.x + 3, y: guild.y });
    expect(path.length).toBeGreaterThan(4);
    expect(path.every((t) => occ[tileIndex(t.x, t.y)] === 0)).toBe(true);
    // 從公會門口到四個出口都走得到
    for (const e of Object.values(EXITS)) expect(findPath(grid, doorOf(guild), e.edge).length).toBeGreaterThan(0);
    // 草地比路慢
    expect(GRASS_COST_WALK).toBeGreaterThan(1);
  });
});

describe('時間', () => {
  it('一天過完就自動結算', () => {
    const g = newGame(1);
    const live = makeLive(g);
    runDay(g, live);
    expect(g.day).toBe(2);
    expect(g.time).toBe(0);
    run(g, DAY_SECONDS / 2, live);
    expect(Math.abs(g.time - DAY_SECONDS / 2)).toBeLessThan(0.2);
  });
  it('同一個種子跑出同樣的結果', () => {
    const a = newGame(3);
    const b = newGame(3);
    run(a, DAY_SECONDS * 3);
    run(b, DAY_SECONDS * 3);
    expect(serialize(a)).toBe(serialize(b));
  });
});

describe('城鎮', () => {
  it('鎮上的人會出現在地圖上', () => {
    const g = newGame(1);
    const live = run(g, 1);
    expect(live.units.map((u) => u.id).sort()).toEqual(g.members.map((m) => m.id).sort());
  });
  it('有酒館時冒險者會進去花錢', () => {
    const g = newGame(2);
    g.fame = 100;
    g.gold = 5000;
    for (const m of g.members) m.gold = 500;
    const s = findSpot(g, 'tavern')!;
    build(g, 'tavern', s.x, s.y)!.building = 0;
    const live = makeLive(g);
    let shop = 0;
    for (let d = 0; d < 3; d++) {
      run(g, DAY_SECONDS - 0.5, live);
      shop += g.ledger.shop;
      run(g, 0.5, live);
    }
    expect(shop).toBeGreaterThan(0);
  });
  it('在鎮上會慢慢回血', () => {
    const g = newGame(1);
    g.members = [g.members[0]];
    g.members[0].hp = 10;
    run(g, DAY_SECONDS / 2);
    expect(g.members[0].hp).toBeGreaterThan(10);
  });
});

describe('練怪區', () => {
  it('冒險者沿著小路走到草原打怪，得到經驗與金幣，但不會在城外死掉', () => {
    const g = newGame(4);
    strong(g, 300);
    const live = makeLive(g);
    expect(until(g, live, () => live.units.some((u) => u.scene === fieldScene('meadow')), 120)).toBe(true);
    for (let d = 0; d < 6; d++) runDay(g, live);
    expect(g.stats.kills).toBeGreaterThan(3);
    expect(g.ledger.hunt + g.stats.income).toBeGreaterThan(0);
    expect(g.dead).toHaveLength(0);
    expect(g.members.every((m) => m.hp >= 1)).toBe(true);
  });
  it('聲望不夠的練怪區沒人去', () => {
    const g = newGame(4);
    strong(g, 20000);
    const live = makeLive(g);
    for (let d = 0; d < 3; d++) runDay(g, live);
    expect(g.fame).toBeLessThan(FIELDS.forest.fame);
    expect(live.units.some((u) => u.scene === fieldScene('forest'))).toBe(false);
  });
});

describe('遠征', () => {
  it('先在公會集合，到齊才一起從南門出發，逐層戰鬥後回來', () => {
    const g = newGame(1);
    strong(g);
    const live = makeLive(g);
    const ids = g.members.map((m) => m.id);
    const e = send(g, 0, ids)!;
    expect(e.phase).toBe('gather');
    expect(until(g, live, () => e.phase === 'depart', 60)).toBe(true);
    // 出發時大家都在公會門口附近
    expect(until(g, live, () => e.phase === 'out', 90)).toBe(true);
    expect(live.units.some((u) => ids.includes(u.id))).toBe(false);
    expect(until(g, live, () => e.phase === 'fight', DUNGEONS[0].travel + 1)).toBe(true);
    expect(live.units.filter((u) => u.scene === dungeonScene(e))).toHaveLength(3);
    expect(live.monsters.some((m) => m.scene === dungeonScene(e))).toBe(true);
    expect(until(g, live, () => g.expeditions.length === 0, 400)).toBe(true);
    expect(e.result).toBe('cleared');
    expect(g.cleared).toBe(1);
    expect(g.reports).toHaveLength(1);
    expect(g.reports[0].lines.some((l) => l.startsWith('── 第 3 層'))).toBe(true);
    expect(Object.values(g.items).reduce((a, b) => a + (b ?? 0), 0)).toBeGreaterThan(0);
    // 回來的人從南門走進來
    run(g, 0.2, live);
    const lordUnit = live.units.find((u) => u.id === LORD_ID)!;
    expect(lordUnit.scene).toBe('town');
    expect(lordUnit.y).toBeGreaterThan((EXITS.gate.edge.y - 3) * TILE);
  });
  it('太弱的隊伍會有人陣亡，但領主不會死', () => {
    let deaths = 0;
    for (let s = 0; s < 8 && deaths === 0; s++) {
      const g = newGame(100 + s);
      g.cleared = 2;
      const live = makeLive(g);
      send(g, 2, g.members.map((m) => m.id));
      until(g, live, () => g.expeditions.length === 0, 600);
      deaths = g.dead.length;
      expect(g.members.some((m) => m.id === LORD_ID)).toBe(true);
      if (deaths > 0) expect(g.members.length).toBe(3 - deaths);
    }
    expect(deaths).toBeGreaterThan(0);
  });
  it('遠征途中存檔再讀回，可以接著打完', () => {
    const g = newGame(1);
    strong(g);
    let live = makeLive(g);
    const e = send(g, 0, g.members.map((m) => m.id))!;
    until(g, live, () => e.phase === 'fight', 200);
    run(g, 1, live);
    const back = deserialize(serialize(g))!;
    expect(back).not.toBeNull();
    live = makeLive(back);
    expect(until(back, live, () => back.expeditions.length === 0, 400)).toBe(true);
    expect(back.cleared).toBe(1);
  });
});

describe('存檔相容', () => {
  it('舊版（v1）存檔不讀，直接開新局', () => {
    const o = JSON.parse(serialize(newGame(1)));
    o.v = 1;
    expect(deserialize(JSON.stringify(o))).toBeNull();
  });
});
