import { describe, expect, it } from 'vitest';
import { build, send } from './actions';
import { DUNGEONS } from './data';
import { deserialize, serialize } from './save';
import { gainXp, Game, LORD_ID, maxHp, newGame } from './state';
import { DAY_SECONDS, doorOf, findPath, GATE, makeLive, plotAt, plotRect, runDay, step, STEP, TOWN } from './town';

const run = (g: Game, seconds: number, live = makeLive(g)) => {
  for (let t = 0; t < seconds; t += STEP) step(g, live, STEP);
  return live;
};

describe('地圖', () => {
  it('每塊地都在城鎮範圍內，門口是路', () => {
    for (let c = 0; c < 30; c++) {
      const r = plotRect(c);
      expect(r.x).toBeGreaterThan(TOWN.x0);
      expect(r.x + r.w - 1).toBeLessThan(TOWN.x1);
      expect(plotAt(r.x + 1, r.y + 1)).toBe(c);
      expect(plotAt(doorOf(c).x, doorOf(c).y)).toBe(-1);
    }
  });
  it('尋路會繞過建築', () => {
    const g = newGame(1);
    const guild = g.grid.findIndex((b) => b?.id === 'guild');
    const r = plotRect(guild);
    const path = findPath(g, { x: r.x - 1, y: r.y }, { x: r.x + 2, y: r.y });
    expect(path.length).toBeGreaterThan(3);
    expect(path.every((t) => plotAt(t.x, t.y) !== guild)).toBe(true);
    expect(findPath(g, doorOf(guild), GATE).length).toBeGreaterThan(0);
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
    expect(g.day).toBe(2);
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

describe('城鎮生活', () => {
  it('鎮上的人會出現在地圖上，出征的人會走出城門', () => {
    const g = newGame(1);
    const live = run(g, 1);
    expect(live.units.map((u) => u.id).sort()).toEqual(g.members.map((m) => m.id).sort());
    send(g, 0, [g.members[1].id]);
    run(g, 0.2, live);
    expect(live.units.find((u) => u.id === g.members[1].id)?.goal.type).toBe('leave');
    run(g, 10, live);
    expect(live.units.some((u) => u.id === g.members[1].id)).toBe(false);
  });
  it('有酒館時冒險者會進去花錢', () => {
    const g = newGame(2);
    g.fame = 100;
    g.gold = 5000;
    for (const m of g.members) m.gold = 500;
    const cells = g.grid.map((b, i) => (b ? -1 : i)).filter((i) => i >= 0);
    build(g, cells[0], 'tavern');
    for (const b of g.grid) if (b) b.building = 0;
    const live = makeLive(g);
    let shop = 0;
    for (let d = 0; d < 3; d++) {
      run(g, DAY_SECONDS - 0.5, live);
      shop += g.ledger.shop;
      run(g, 0.5, live);
    }
    expect(shop).toBeGreaterThan(0);
  });
  it('冒險者會打野怪，得到經驗與金幣，但不會在城外死掉', () => {
    const g = newGame(4);
    for (const m of g.members) gainXp(m, 300);
    const live = makeLive(g);
    for (let d = 0; d < 10; d++) runDay(g, live);
    expect(g.stats.kills).toBeGreaterThan(3);
    expect(g.dead).toHaveLength(0);
    expect(g.members.every((m) => m.hp >= 1)).toBe(true);
  });
  it('在鎮上會慢慢回血', () => {
    const g = newGame(1);
    g.members = [g.members[0]];
    g.members[0].hp = 10;
    run(g, DAY_SECONDS / 2);
    expect(g.members[0].hp).toBeGreaterThan(10);
    expect(g.members[0].hp).toBeLessThanOrEqual(maxHp(g.members[0]));
  });
  it('遠征回來的人從城門走進來', () => {
    const g = newGame(1);
    const live = makeLive(g);
    for (const m of g.members) gainXp(m, 3000);
    send(g, 0, g.members.map((m) => m.id));
    for (let d = 0; d < DUNGEONS[0].days; d++) runDay(g, live);
    run(g, 0.2, live);
    const lord = live.units.find((u) => u.id === LORD_ID)!;
    expect(lord).toBeDefined();
    expect(lord.y).toBeGreaterThan(TOWN.y1 * 16);
  });
});

describe('存檔相容', () => {
  it('即時版之前的存檔補上時間欄位', () => {
    const g = newGame(1);
    const o = JSON.parse(serialize(g));
    delete o.time;
    delete o.ledger;
    const back = deserialize(JSON.stringify(o))!;
    expect(back.time).toBe(0);
    expect(back.ledger).toEqual({ shop: 0, hunt: 0 });
  });
});
