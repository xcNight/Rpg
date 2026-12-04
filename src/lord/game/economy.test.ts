import { describe, expect, it } from 'vitest';
import { build, provision, send } from './actions';
import { findSpot } from './bot';
import { stockCap } from './data';
import { endDay } from './day';
import { canSellGear, craftTime, nextCraft, stepCraft, toggleCraft } from './economy';
import { chooseEvent, EVENTS, rollEvent, whyNotChoose } from './events';
import { abandonQuest, acceptQuest, dailyQuests, deliverQuest, FAIL_FAME, makeQuest, onFieldKill, whyNotAccept, whyNotDeliver } from './quests';
import { deserialize, serialize } from './save';
import { Game, LORD_ID, newGame } from './state';

/** 直接蓋好一間商店 */
const shop = (g: Game, id: 'weapon' | 'armor' | 'apothecary', lv = 1) => {
  g.fame = 200;
  g.gold += 5000;
  const items = { ...g.items };
  g.items.ore = 100;
  const s = findSpot(g, id)!;
  const b = build(g, id, s.x, s.y)!;
  g.items = items;
  b.building = 0;
  b.lv = lv;
  return b;
};
const runCraft = (g: Game, seconds: number) => {
  for (let t = 0; t < seconds; t += 0.1) stepCraft(g, 0.1);
};

describe('生產', () => {
  it('有素材才會做，做好放進庫存', () => {
    const g = newGame(1);
    shop(g, 'weapon');
    expect(nextCraft(g, 'weapon')).toBeNull();
    g.items.ore = 4;
    expect(nextCraft(g, 'weapon')).toBe('weapon1');
    runCraft(g, craftTime('weapon1', 1) + 0.2);
    expect(g.stock.weapon1).toBe(1);
    expect(g.items.ore).toBeLessThanOrEqual(2);
  });
  it('高階商品要商店等級與稀有素材', () => {
    const g = newGame(1);
    shop(g, 'weapon', 1);
    g.items = { ore: 20, bone: 5, crystal: 5 };
    g.stock.weapon1 = stockCap('weapon1', 1);
    expect(nextCraft(g, 'weapon')).toBeNull();
    const h = newGame(1);
    shop(h, 'weapon', 3);
    h.items = { ore: 20, crystal: 5 };
    // 冒險者需要哪一階就先做哪一階：拿著 +4 武器的人下一件要第 3 階
    for (const m of h.members) m.weapon = 4;
    expect(nextCraft(h, 'weapon')).toBe('weapon3');
  });
  it('庫存滿了或暫停就不做', () => {
    const g = newGame(1);
    shop(g, 'apothecary');
    g.items.herb = 50;
    toggleCraft(g, 'apothecary');
    expect(nextCraft(g, 'apothecary')).toBeNull();
    toggleCraft(g, 'apothecary');
    runCraft(g, 200);
    expect(g.stock.potion).toBe(stockCap('potion', 1));
  });
  it('冒險者只能買有庫存的裝備', () => {
    const g = newGame(1);
    shop(g, 'weapon');
    expect(canSellGear(g, 'weapon', 1)).toBe(false);
    g.stock.weapon1 = 1;
    expect(canSellGear(g, 'weapon', 1)).toBe(true);
    expect(canSellGear(g, 'weapon', 3)).toBe(false); // 第 2 階要 2 級商店
  });
  it('出征的藥水從藥鋪庫存拿，不夠就少帶', () => {
    const g = newGame(1);
    shop(g, 'apothecary', 2);
    g.stock.potion = 3;
    for (const m of g.members) m.gold = 500;
    const e = send(g, 0, g.members.map((m) => m.id))!;
    provision(g, e);
    expect(Object.values(e.potions).reduce((a, b) => a + b, 0)).toBe(3);
    expect(g.stock.potion).toBe(0);
  });
});

describe('委託', () => {
  it('產生、接受、討伐進度與完成獎勵', () => {
    const g = newGame(1);
    let q = makeQuest(g)!;
    for (let i = 0; i < 20 && q.kind !== 'hunt'; i++) q = makeQuest(g)!;
    expect(q.kind).toBe('hunt');
    g.quests.push(q);
    acceptQuest(g, q.id);
    const gold = g.gold;
    for (let i = 0; i < q.count; i++) onFieldKill(g, q.target as never);
    expect(g.quests).toHaveLength(0);
    expect(g.gold).toBe(gold + q.gold);
    expect(g.fame).toBe(q.fame);
  });
  it('收集委託要手動交付，素材不夠不能交', () => {
    const g = newGame(1);
    g.quests.push({ id: 99, kind: 'collect', target: 'hide', count: 3, progress: 0, gold: 50, fame: 2, reward: { crystal: 1 }, deadline: 10, accepted: true });
    expect(whyNotDeliver(g, 99)).toContain('不夠');
    g.items.hide = 5;
    deliverQuest(g, 99);
    expect(g.items.hide).toBe(2);
    expect(g.items.crystal).toBe(1);
    expect(g.quests).toHaveLength(0);
  });
  it('接了沒完成會扣聲望；同時最多接 3 個', () => {
    const g = newGame(1);
    g.fame = 10;
    for (let i = 0; i < 4; i++) g.quests.push({ id: i + 1, kind: 'collect', target: 'ore', count: 1, progress: 0, gold: 1, fame: 1, reward: {}, deadline: 1, accepted: i < 3 });
    expect(whyNotAccept(g, 4)).toContain('最多');
    g.day = 2;
    dailyQuests(g, []);
    expect(g.fame).toBe(10 - 3 * FAIL_FAME);
    expect(g.quests.every((q) => q.deadline >= 2)).toBe(true);
    const h = newGame(1);
    h.fame = 10;
    h.quests.push({ id: 7, kind: 'collect', target: 'ore', count: 1, progress: 0, gold: 1, fame: 1, reward: {}, deadline: 9, accepted: true });
    abandonQuest(h, 7);
    expect(h.fame).toBe(10 - FAIL_FAME);
  });
  it('告示板每天會補新委託', () => {
    const g = newGame(1);
    g.members = [g.members[0]];
    for (let d = 0; d < 6; d++) endDay(g);
    expect(g.quests.length).toBeGreaterThan(0);
  });
});

describe('隨機事件', () => {
  it('會發生，選了才消失；錢不夠的選項不能選', () => {
    const g = newGame(1);
    g.day = 5;
    let e = null;
    for (let i = 0; i < 50 && !e; i++) e = rollEvent(g);
    expect(e).not.toBeNull();
    expect(rollEvent(g)).toBeNull(); // 還沒處理就不會再來
    const choices = EVENTS[g.event!.id].choices;
    g.gold = 0;
    const last = choices.length - 1;
    expect(whyNotChoose(g, last)).toBeNull();
    chooseEvent(g, last);
    expect(g.event).toBeNull();
  });
  it('每種事件的每個選項都能執行', () => {
    for (const id of Object.keys(EVENTS) as (keyof typeof EVENTS)[]) {
      EVENTS[id].choices.forEach((c, i) => {
        const g = newGame(3);
        g.gold = 1000;
        g.items = { bone: 5 };
        for (let k = 0; k < 3; k++) g.members.push({ ...g.members[1], id: 50 + k, name: `測試${k}` });
        g.event = { id, day: 3, who: [g.members[1].id, g.members[2].id] };
        expect(c.why(g, g.event)).toBeNull();
        expect(typeof chooseEvent(g, i)).toBe('string');
        expect(g.members.some((m) => m.id === LORD_ID)).toBe(true);
      });
    }
  });
});

describe('存檔轉換', () => {
  it('v2 的存檔：素材變成礦石，其他欄位補空的', () => {
    const o = JSON.parse(serialize(newGame(1)));
    o.v = 2;
    o.mats = 7;
    for (const k of ['items', 'stock', 'craft', 'craftOff', 'quests', 'event']) delete o[k];
    const g = deserialize(JSON.stringify(o))!;
    expect(g).not.toBeNull();
    expect(g.v).toBe(3);
    expect(g.items).toEqual({ ore: 7 });
    expect(g.quests).toEqual([]);
  });
});
