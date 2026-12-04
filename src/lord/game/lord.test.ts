import { describe, expect, it } from 'vitest';
import {
  build,
  demolish,
  dismiss,
  lordGear,
  recruit,
  send,
  setLordAction,
  toggleRoad,
  upgrade,
  whyNotBuild,
  whyNotLordGear,
  whyNotRecruit,
  whyNotRoad,
  whyNotSend,
  whyNotUpgrade,
} from './actions';
import { findSpot, playBot } from './bot';
import { buildCost, houseTax, ROAD_COST, xpToNext, YEAR_DAYS } from './data';
import { endDay, salary } from './day';
import { deserialize, serialize } from './save';
import { Adventurer, capacity, Game, gainXp, levelOf, lord, LORD_ID, makeAdventurer, maxHp, newGame } from './state';
import { doorOf, placedCells, tileIndex, TOWN } from './world';

const skipDays = (g: Game, n: number) => {
  for (let i = 0; i < n; i++) endDay(g);
};
const spot = (g: Game, id: Parameters<typeof findSpot>[1]) => findSpot(g, id)!;
const guildOf = (g: Game) => g.buildings.find((b) => b.id === 'guild')!;

describe('開局', () => {
  it('有領主、兩位冒險者、公會與十字大街', () => {
    const g = newGame(1);
    expect(g.members).toHaveLength(3);
    expect(g.members[0].id).toBe(LORD_ID);
    expect(g.buildings.map((b) => b.id)).toEqual(['guild']);
    expect(levelOf(g, 'guild')).toBe(1);
    expect(capacity(g)).toBe(4);
    expect(g.roads.length).toBeGreaterThan(20);
    const d = doorOf(guildOf(g));
    expect(g.roads).toContain(tileIndex(d.x, d.y));
  });
  it('同一個種子產生同一局', () => {
    expect(serialize(newGame(42))).toBe(serialize(newGame(42)));
  });
});

describe('建造', () => {
  it('扣錢、施工數天後才生效', () => {
    const g = newGame(1);
    const s = spot(g, 'tavern');
    expect(build(g, 'tavern', s.x, s.y)).not.toBeNull();
    expect(g.gold).toBe(400 - buildCost('tavern', 1).gold);
    expect(levelOf(g, 'tavern')).toBe(0);
    skipDays(g, buildCost('tavern', 1).days);
    expect(levelOf(g, 'tavern')).toBe(1);
  });
  it('不能重疊、不能出界、不能擋住門口', () => {
    const g = newGame(1);
    const gd = guildOf(g);
    expect(whyNotBuild(g, 'house', gd.x, gd.y)).toBe('和其他建築重疊');
    expect(whyNotBuild(g, 'house', TOWN.x1 + 1, TOWN.y0)).toBe('超出城鎮範圍');
    const door = doorOf(gd);
    expect(whyNotBuild(g, 'house', door.x, door.y)).toBe('會擋住其他建築的門口');
  });
  it('聲望、數量與金錢限制', () => {
    const g = newGame(1);
    const s = spot(g, 'house');
    expect(whyNotBuild(g, 'temple', s.x, s.y)).toContain('聲望');
    const t = spot(g, 'tavern');
    build(g, 'tavern', t.x, t.y);
    expect(whyNotBuild(g, 'tavern', s.x, s.y)).toBe('只能蓋一棟');
    g.gold = 0;
    expect(whyNotBuild(g, 'house', s.x, s.y)).toBe('金幣不足');
  });
  it('不同建築有不同形狀', () => {
    expect(placedCells('house', 0, 0).cells).toHaveLength(1);
    expect(placedCells('inn', 0, 0).cells).toHaveLength(6);
    expect(placedCells('training', 0, 0).cells).toHaveLength(5); // L 形
    expect(placedCells('temple', 0, 0).cells).toHaveLength(7); // 十字形
  });
  it('蓋在路上會把那幾格的路拆掉', () => {
    const g = newGame(1);
    const before = g.roads.length;
    // 大街在 y = 11，把民宅放在大街上、門口在下面一格
    expect(build(g, 'house', 7, 11)).not.toBeNull();
    expect(g.roads.length).toBe(before - 1);
    expect(g.roads).not.toContain(tileIndex(7, 11));
  });
  it('升級期間以原等級運作，完工後才變強', () => {
    const g = newGame(1);
    g.gold = 5000;
    g.items.ore = 100;
    const uid = guildOf(g).uid;
    upgrade(g, uid);
    expect(whyNotUpgrade(g, uid)).toBe('施工中');
    expect(capacity(g)).toBe(4);
    skipDays(g, buildCost('guild', 2).days);
    expect(capacity(g)).toBe(6);
  });
  it('公會不能拆，其他可以', () => {
    const g = newGame(1);
    demolish(g, guildOf(g).uid);
    expect(g.buildings).toHaveLength(1);
    const s = spot(g, 'house');
    const h = build(g, 'house', s.x, s.y)!;
    demolish(g, h.uid);
    expect(g.buildings).toHaveLength(1);
  });
  it('民宅收稅', () => {
    const g = newGame(1);
    g.members = [g.members[0]];
    const s = spot(g, 'house');
    build(g, 'house', s.x, s.y);
    endDay(g);
    const before = g.gold;
    endDay(g);
    expect(g.gold - before).toBe(houseTax(1));
  });
});

describe('道路', () => {
  it('鋪路要錢、拆路不退費、不能鋪在建築上或城外', () => {
    const g = newGame(1);
    const x = 8;
    const y = 15;
    expect(g.roads).not.toContain(tileIndex(x, y));
    expect(toggleRoad(g, x, y)).toBe(true);
    expect(g.gold).toBe(400 - ROAD_COST);
    expect(toggleRoad(g, x, y)).toBe(false);
    expect(g.gold).toBe(400 - ROAD_COST);
    const gd = guildOf(g);
    expect(whyNotRoad(g, gd.x, gd.y)).toBe('這裡有建築');
    expect(whyNotRoad(g, 0, 0)).toBe('只能鋪在城鎮裡');
  });
});

describe('公會', () => {
  it('招募需要空位與費用', () => {
    const g = newGame(1);
    const v = { ...makeAdventurer(g, 'mage', 3), until: g.day + 2, fee: 90 };
    g.visitors.push(v);
    recruit(g, v.id);
    expect(g.members.some((m) => m.id === v.id)).toBe(true);
    expect(g.gold).toBe(400 - 90);
    const v2 = { ...makeAdventurer(g, 'mage', 1), until: g.day + 2, fee: 10 };
    g.visitors.push(v2);
    g.members.push(makeAdventurer(g, 'rogue', 1));
    expect(whyNotRecruit(g, v2.id)).toContain('公會已滿');
  });
  it('來訪者過期會離開', () => {
    const g = newGame(1);
    g.visitors.push({ ...makeAdventurer(g, 'mage', 1), until: g.day, fee: 10 });
    endDay(g);
    expect(g.visitors.every((v) => v.until >= g.day)).toBe(true);
  });
  it('解雇與薪水', () => {
    const g = newGame(1);
    const a = g.members[1];
    const before = a.gold;
    endDay(g);
    expect(a.gold).toBe(before + salary(a));
    dismiss(g, a.id);
    expect(g.members.some((m) => m.id === a.id)).toBe(false);
    dismiss(g, LORD_ID);
    expect(g.members.some((m) => m.id === LORD_ID)).toBe(true);
  });
  it('付不出薪水時有人會走', () => {
    let left = 0;
    for (let s = 1; s <= 30; s++) {
      const g = newGame(s);
      g.gold = 0;
      endDay(g);
      left += 3 - g.members.length;
    }
    expect(left).toBeGreaterThan(5);
  });
});

describe('經驗', () => {
  it('一次可以升好幾級，血量上限跟著提高', () => {
    const g = newGame(1);
    const a = g.members[1];
    expect(gainXp(a, xpToNext(1) + xpToNext(2) + 1)).toBe(2);
    expect(a.lv).toBe(3);
    expect(a.hp).toBe(maxHp(a));
  });
});

describe('出征的編隊', () => {
  it('檢查條件', () => {
    const g = newGame(1);
    expect(whyNotSend(g, 1, [LORD_ID])).toBe('先攻破前一個地城');
    expect(whyNotSend(g, 0, [])).toBe('至少選一位隊員');
    expect(whyNotSend(g, 0, [LORD_ID, LORD_ID])).toBe('隊員重複');
    send(g, 0, [LORD_ID]);
    expect(whyNotSend(g, 0, [LORD_ID])).toContain('別的隊伍');
    expect(g.expeditions[0].phase).toBe('gather');
    const h = newGame(1);
    h.lordOutUntil = h.day;
    expect(whyNotSend(h, 0, [LORD_ID])).toContain('昏迷');
  });
});

describe('領主', () => {
  it('督工讓施工快一天', () => {
    const g = newGame(1);
    const s = spot(g, 'tavern');
    build(g, 'tavern', s.x, s.y);
    setLordAction(g, 'oversee');
    endDay(g);
    expect(levelOf(g, 'tavern')).toBe(1);
  });
  it('張貼招募一定有人來', () => {
    const g = newGame(1);
    setLordAction(g, 'recruit');
    endDay(g);
    expect(g.visitors.length).toBe(1);
  });
  it('練劍得到經驗', () => {
    const g = newGame(1);
    setLordAction(g, 'train');
    endDay(g);
    expect(lord(g).xp + lord(g).lv).toBeGreaterThan(1);
  });
  it('打造裝備需要商店', () => {
    const g = newGame(1);
    expect(whyNotLordGear(g, 'weapon')).toBe('需要武器店');
    g.fame = 100;
    g.gold = 2000;
    g.items.ore = 10;
    const s = spot(g, 'weapon');
    build(g, 'weapon', s.x, s.y);
    skipDays(g, 2);
    expect(whyNotLordGear(g, 'weapon')).toContain('缺貨');
    g.stock.weapon1 = 2;
    lordGear(g, 'weapon');
    lordGear(g, 'weapon');
    expect(lord(g).weapon).toBe(2);
    expect(whyNotLordGear(g, 'weapon')).toBe('升級商店才能打造更好的');
  });
});

describe('一局的結束', () => {
  it('一年後結束', () => {
    const g = newGame(1);
    g.members = [g.members[0]];
    skipDays(g, YEAR_DAYS);
    expect(g.over).toEqual({ won: false, day: YEAR_DAYS });
    const day = g.day;
    endDay(g);
    expect(g.day).toBe(day);
  });
});

describe('存檔', () => {
  it('存了再讀回一模一樣', () => {
    const g = newGame(9);
    const s = spot(g, 'tavern');
    build(g, 'tavern', s.x, s.y);
    toggleRoad(g, 8, 15);
    send(g, 0, [LORD_ID, g.members[1].id]);
    skipDays(g, 3);
    expect(deserialize(serialize(g))).toEqual(g);
  });
  it('壞掉或被改過的存檔一律不讀', () => {
    expect(deserialize('不是 JSON')).toBeNull();
    expect(deserialize('{}')).toBeNull();
    const g = newGame(9);
    const bad = (f: (x: Record<string, unknown>) => void) => {
      const o = JSON.parse(serialize(g));
      f(o);
      return deserialize(JSON.stringify(o));
    };
    expect(bad((o) => (o.gold = -5))).toBeNull();
    expect(bad((o) => ((o.members as Adventurer[])[0].lv = 99))).toBeNull();
    expect(bad((o) => (o.members = (o.members as Adventurer[]).slice(1)))).toBeNull();
    expect(bad((o) => ((o.buildings as { id: string }[])[0].id = 'castle'))).toBeNull();
    expect(bad((o) => (o.buildings as unknown[]).push({ uid: 9, id: 'house', x: 12, y: 8, lv: 1, building: 0 }))).toBeNull();
    expect(bad((o) => (o.lordAction = 'sleep'))).toBeNull();
    expect(bad((o) => (o.v = 1))).toBeNull();
    expect(bad((o) => (o.items = { gold: 3 }))).toBeNull();
    expect(bad((o) => (o.stock = { sword: 1 }))).toBeNull();
    expect(bad(() => {})).not.toBeNull();
  });
});

describe('平衡（機器人）', () => {
  it('樸素的機器人有時能贏、有時會輸', () => {
    const rs = Array.from({ length: 16 }, (_, i) => playBot(i * 7919 + 1));
    const rate = rs.filter((r) => r.won).length / rs.length;
    expect(rate).toBeGreaterThan(0.15);
    expect(rate).toBeLessThan(0.9);
    expect(rs.every((r) => r.cleared >= 3)).toBe(true);
  }, 120000);
});
