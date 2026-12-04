import { describe, expect, it } from 'vitest';
import {
  build,
  demolish,
  dismiss,
  lordGear,
  recruit,
  send,
  setLordAction,
  upgrade,
  whyNotBuild,
  whyNotLordGear,
  whyNotRecruit,
  whyNotSend,
  whyNotUpgrade,
} from './actions';
import { simulateExpedition } from './combat';
import { buildCost, DUNGEONS, houseTax, xpToNext, YEAR_DAYS } from './data';
import { endDay, salary } from './day';
import { playBot } from './bot';
import { deserialize, serialize } from './save';
import { Adventurer, awayIds, capacity, Game, gainXp, levelOf, lord, LORD_ID, makeAdventurer, maxHp, newGame } from './state';

const empty = (g: Game) => g.grid.findIndex((b) => b === null);
const skipDays = (g: Game, n: number) => {
  for (let i = 0; i < n; i++) endDay(g);
};
const fixedRng = (seed: number) => {
  let s = seed;
  return () => {
    s = (s * 16807) % 2147483647;
    return s / 2147483647;
  };
};

describe('開局', () => {
  it('有領主、兩位冒險者與公會', () => {
    const g = newGame(1);
    expect(g.members).toHaveLength(3);
    expect(g.members[0].id).toBe(LORD_ID);
    expect(g.grid.filter((b) => b?.id === 'guild')).toHaveLength(1);
    expect(levelOf(g, 'guild')).toBe(1);
    expect(capacity(g)).toBe(4);
  });
  it('同一個種子產生同一局', () => {
    expect(serialize(newGame(42))).toBe(serialize(newGame(42)));
  });
});

describe('建造', () => {
  it('扣錢、施工數天後才生效', () => {
    const g = newGame(1);
    const cell = empty(g);
    build(g, cell, 'tavern');
    expect(g.gold).toBe(400 - buildCost('tavern', 1).gold);
    expect(levelOf(g, 'tavern')).toBe(0);
    skipDays(g, buildCost('tavern', 1).days);
    expect(levelOf(g, 'tavern')).toBe(1);
  });
  it('聲望、數量與金錢限制', () => {
    const g = newGame(1);
    expect(whyNotBuild(g, empty(g), 'temple')).toContain('聲望');
    build(g, empty(g), 'tavern');
    expect(whyNotBuild(g, empty(g), 'tavern')).toBe('只能蓋一棟');
    g.gold = 0;
    expect(whyNotBuild(g, empty(g), 'house')).toBe('金幣不足');
    const guild = g.grid.findIndex((b) => b?.id === 'guild');
    expect(whyNotBuild(g, guild, 'house')).toBe('這塊地已經有建築');
  });
  it('升級期間以原等級運作，完工後才變強', () => {
    const g = newGame(1);
    g.gold = 5000;
    g.mats = 100;
    const guild = g.grid.findIndex((b) => b?.id === 'guild');
    upgrade(g, guild);
    expect(whyNotUpgrade(g, guild)).toBe('施工中');
    expect(capacity(g)).toBe(4);
    skipDays(g, buildCost('guild', 2).days);
    expect(capacity(g)).toBe(6);
  });
  it('公會不能拆，其他可以', () => {
    const g = newGame(1);
    const guild = g.grid.findIndex((b) => b?.id === 'guild');
    demolish(g, guild);
    expect(g.grid[guild]?.id).toBe('guild');
    const c = empty(g);
    build(g, c, 'house');
    demolish(g, c);
    expect(g.grid[c]).toBeNull();
  });
  it('民宅收稅', () => {
    const g = newGame(1);
    g.members = [g.members[0]]; // 沒有薪水干擾
    build(g, empty(g), 'house');
    endDay(g); // 完工
    const before = g.gold;
    endDay(g);
    expect(g.gold - before).toBe(houseTax(1));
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
    expect(g.visitors).toHaveLength(0);
    const v2 = { ...makeAdventurer(g, 'mage', 1), until: g.day + 2, fee: 10 };
    g.visitors.push(v2);
    g.members.push(makeAdventurer(g, 'rogue', 1)); // 4 人，滿了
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
    const ups = gainXp(a, xpToNext(1) + xpToNext(2) + 1);
    expect(ups).toBe(2);
    expect(a.lv).toBe(3);
    expect(a.hp).toBe(maxHp(a));
  });
});

describe('戰鬥', () => {
  const party = (g: Game, lv: number): Adventurer[] => {
    const p = (['warrior', 'archer', 'mage', 'priest'] as const).map((c) => makeAdventurer(g, c, lv));
    for (const a of p) {
      a.weapon = 3;
      a.armor = 3;
    }
    return p;
  };
  it('同樣的亂數得到同樣的戰報', () => {
    const g = newGame(1);
    const p = party(g, 3);
    const a = simulateExpedition({ dungeon: 0, party: p, potionsEach: 0, templeLv: 0, rnd: fixedRng(7) });
    const b = simulateExpedition({ dungeon: 0, party: p, potionsEach: 0, templeLv: 0, rnd: fixedRng(7) });
    expect(a).toEqual(b);
  });
  it('高等級隊伍輕鬆攻破第一個地城', () => {
    const g = newGame(1);
    for (let s = 1; s <= 20; s++) {
      const r = simulateExpedition({ dungeon: 0, party: party(g, 8), potionsEach: 0, templeLv: 0, rnd: fixedRng(s) });
      expect(r.cleared).toBe(true);
      expect(r.members.some((m) => m.died)).toBe(false);
      expect(r.kills).toBeGreaterThan(3);
    }
  });
  it('一級的人去深淵之門會全滅，但領主不會死', () => {
    const g = newGame(1);
    const p = [lord(g), makeAdventurer(g, 'warrior', 1)];
    const r = simulateExpedition({ dungeon: DUNGEONS.length - 1, party: p, potionsEach: 0, templeLv: 0, rnd: fixedRng(3) });
    expect(r.wiped).toBe(true);
    const lo = r.members.find((m) => m.id === LORD_ID)!;
    expect(lo.died).toBe(false);
    expect(lo.downed).toBe(true);
  });
  it('藥水會被用掉', () => {
    const g = newGame(1);
    let used = 0;
    for (let s = 1; s <= 20; s++) {
      const r = simulateExpedition({ dungeon: 1, party: party(g, 2), potionsEach: 2, templeLv: 0, rnd: fixedRng(s) });
      used += r.members.reduce((t, m) => t + m.potionsUsed, 0);
    }
    expect(used).toBeGreaterThan(0);
  });
});

describe('出征', () => {
  it('檢查條件', () => {
    const g = newGame(1);
    expect(whyNotSend(g, 1, [LORD_ID])).toBe('先攻破前一個地城');
    expect(whyNotSend(g, 0, [])).toBe('至少選一位隊員');
    expect(whyNotSend(g, 0, [LORD_ID, LORD_ID])).toBe('隊員重複');
    g.lordOutUntil = g.day;
    expect(whyNotSend(g, 0, [LORD_ID])).toContain('昏迷');
  });
  it('出發後不在鎮上，幾天後回來並套用結果', () => {
    const g = newGame(1);
    const ids = g.members.map((m) => m.id);
    for (const m of g.members) {
      gainXp(m, 2000);
      m.weapon = 3;
      m.armor = 3;
    }
    send(g, 0, ids);
    expect(awayIds(g).size).toBe(3);
    expect(whyNotSend(g, 0, [LORD_ID])).toContain('正在出征');
    const result = g.expeditions[0].result;
    skipDays(g, DUNGEONS[0].days);
    expect(g.expeditions).toHaveLength(0);
    expect(g.reports).toHaveLength(1);
    expect(g.unread).toBe(1);
    expect(result.cleared).toBe(true);
    expect(g.cleared).toBe(1);
    expect(g.fame).toBeGreaterThan(0);
    expect(g.mats).toBe(result.mats);
  });
  it('陣亡的人從名冊移除並記錄', () => {
    const g = newGame(5);
    // 一級的隊伍硬闖第二個地城，多跑幾個種子一定會有人死
    g.cleared = 1;
    let deaths = 0;
    for (let s = 0; s < 10 && deaths === 0; s++) {
      const h = newGame(100 + s);
      h.cleared = 1;
      send(h, 1, h.members.map((m) => m.id));
      skipDays(h, DUNGEONS[1].days);
      deaths = h.dead.length;
      if (deaths > 0) {
        expect(h.members.length).toBe(3 - deaths);
        expect(h.members.some((m) => m.id === LORD_ID)).toBe(true);
      }
    }
    expect(deaths).toBeGreaterThan(0);
  });
});

describe('領主', () => {
  it('督工讓施工快一天', () => {
    const g = newGame(1);
    build(g, empty(g), 'tavern');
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
    g.mats = 10;
    build(g, empty(g), 'weapon');
    skipDays(g, 2);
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
    build(g, empty(g), 'tavern');
    send(g, 0, [LORD_ID, g.members[1].id]);
    skipDays(g, 3);
    const back = deserialize(serialize(g));
    expect(back).toEqual(g);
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
    expect(bad((o) => ((o.grid as unknown[])[0] = { id: 'castle', lv: 1, building: 0 }))).toBeNull();
    expect(bad((o) => (o.lordAction = 'sleep'))).toBeNull();
    expect(bad(() => {})).not.toBeNull();
  });
});

describe('平衡（機器人）', () => {
  it('樸素的機器人有時能贏、有時會輸', () => {
    const rs = Array.from({ length: 60 }, (_, i) => playBot(i * 7919 + 1));
    const rate = rs.filter((r) => r.won).length / rs.length;
    expect(rate).toBeGreaterThan(0.2);
    expect(rate).toBeLessThan(0.85);
    // 一定都至少打下前三個地城
    expect(rs.every((r) => r.cleared >= 3)).toBe(true);
  });
});
