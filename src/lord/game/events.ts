// 隨機事件：從第 3 天起，每天早上有機率發生一件事，玩家選擇怎麼處理（介面會暫停遊戲等玩家選）。
import { Bag, MATS, MatId } from './data';
import { addLog, Game, gainXp, give, have, LORD_ID, maxHp, rand, take, EventId, GameEvent } from './state';

export const EVENT_CHANCE = 0.3;

export interface Choice {
  label: string;
  /** null 代表可以選，否則是不能選的原因 */
  why: (g: Game, e: GameEvent) => string | null;
  /** 執行並回傳結果說明 */
  run: (g: Game, e: GameEvent) => string;
}
export interface EventDef {
  title: string;
  text: (g: Game, e: GameEvent) => string;
  /** 0 代表現在不會發生 */
  weight: (g: Game) => number;
  choices: Choice[];
}

const pay = (n: number) => (g: Game) => (g.gold >= n ? null : '金幣不足');
const ok = () => null;
const name = (g: Game, id: number) => g.members.find((m) => m.id === id)?.name ?? '某人';
const hired = (g: Game) => g.members.filter((m) => m.id !== LORD_ID);
const bagStr = (b: Bag) => Object.entries(b).map(([k, n]) => `${MATS[k as MatId].icon}${MATS[k as MatId].name} ×${n}`).join('、');

function buy(cost: number, bag: Bag): Choice {
  return {
    label: `買 ${bagStr(bag)}（${cost} 金幣）`,
    why: pay(cost),
    run: (g) => {
      g.gold -= cost;
      give(g.items, bag);
      return `買到了 ${bagStr(bag)}。`;
    },
  };
}

export const EVENTS: Record<EventId, EventDef> = {
  merchant: {
    title: '🐫 旅行商人',
    text: () => '一支商隊在城門口停下，帶著各地的素材，也願意收購骨頭。',
    weight: () => 3,
    choices: [
      buy(90, { ore: 5 }),
      buy(60, { herb: 5 }),
      {
        label: '賣 🦴骨頭 ×3（得 60 金幣）',
        why: (g) => (have(g, { bone: 3 }) ? null : '骨頭不夠'),
        run: (g) => {
          take(g, { bone: 3 });
          g.gold += 60;
          return '商人收下了骨頭。';
        },
      },
      { label: '不需要', why: ok, run: () => '商隊繼續上路了。' },
    ],
  },
  bard: {
    title: '🎻 吟遊詩人',
    text: () => '一位吟遊詩人想為領地寫一首歌，傳唱到各地。只要一點贊助。',
    weight: () => 2,
    choices: [
      {
        label: '贊助（60 金幣，聲望 +6）',
        why: pay(60),
        run: (g) => {
          g.gold -= 60;
          g.fame += 6;
          return '領地的名聲傳開了。';
        },
      },
      { label: '婉拒', why: ok, run: () => '吟遊詩人聳聳肩，往下一個城鎮去了。' },
    ],
  },
  scholar: {
    title: '📚 流浪學者',
    text: () => '一位學者願意為公會成員講授魔物的弱點。',
    weight: (g) => (hired(g).length > 0 ? 2 : 0),
    choices: [
      {
        label: '請他講課（80 金幣，全員經驗 +40）',
        why: pay(80),
        run: (g) => {
          g.gold -= 80;
          for (const m of g.members) gainXp(m, 40);
          return '大家聽得很認真。';
        },
      },
      { label: '不用了', why: ok, run: () => '學者留下一本筆記就離開了。' },
    ],
  },
  vein: {
    title: '⛏️ 發現礦脈',
    text: () => '城外的礦工發現了一條礦脈，只要出資就能開採。',
    weight: () => 2,
    choices: [
      {
        label: '出資開採（120 金幣，礦石 +8）',
        why: pay(120),
        run: (g) => {
          g.gold -= 120;
          give(g.items, { ore: 8 });
          return '一車車的礦石運進了倉庫。';
        },
      },
      { label: '不了', why: ok, run: () => '礦脈被其他人搶先開採了。' },
    ],
  },
  traveler: {
    title: '🧙 神秘旅人',
    text: () => '一位披著斗篷的旅人在公會過夜，臨走前留下一塊發光的石頭。',
    weight: () => 1,
    choices: [
      {
        label: '收下（魔晶 +1）',
        why: ok,
        run: (g) => {
          give(g.items, { crystal: 1 });
          return '魔晶在倉庫裡微微發光。';
        },
      },
    ],
  },
  storm: {
    title: '⛈️ 暴風雨',
    text: (g) => `昨晚一場暴風雨吹壞了不少屋頂。修繕要 ${stormCost(g)} 金幣。`,
    weight: (g) => (g.buildings.length >= 3 ? 2 : 0),
    choices: [
      {
        label: '馬上修繕',
        why: (g) => (g.gold >= stormCost(g) ? null : '金幣不足'),
        run: (g) => {
          g.gold -= stormCost(g);
          return '工匠們連夜修好了屋頂。';
        },
      },
      {
        label: '先不管（聲望 −4）',
        why: ok,
        run: (g) => {
          g.fame = Math.max(0, g.fame - 4);
          return '鎮民對破舊的街景有些失望。';
        },
      },
    ],
  },
  festival: {
    title: '🎉 收穫祭',
    text: () => '鎮民希望舉辦一場收穫祭，熱鬧一下。',
    weight: (g) => (g.day % 30 > 20 ? 3 : 1),
    choices: [
      {
        label: '舉辦（100 金幣，全員回滿血、聲望 +4）',
        why: pay(100),
        run: (g) => {
          g.gold -= 100;
          g.fame += 4;
          for (const m of g.members) m.hp = Math.max(m.hp, maxHp(m));
          return '整晚的歌聲與燈火，大家都恢復了精神。';
        },
      },
      { label: '今年就算了', why: ok, run: () => '鎮民有點失望。' },
    ],
  },
  quarrel: {
    title: '💢 冒險者爭吵',
    text: (g, e) => `${name(g, e.who[0])}和${name(g, e.who[1])}為了戰利品吵了起來。`,
    weight: (g) => (hired(g).length >= 3 ? 2 : 0),
    choices: [
      {
        label: '出面調解（40 金幣）',
        why: pay(40),
        run: (g) => {
          g.gold -= 40;
          return '兩人握手言和。';
        },
      },
      {
        label: '讓他們自己解決',
        why: ok,
        run: (g, e) => {
          // 出征中的人不會走
          const away = new Set(g.expeditions.flatMap((x) => x.party));
          const who = e.who.filter((id) => !away.has(id) && g.members.some((m) => m.id === id));
          if (who.length > 0 && rand(g) < 0.35) {
            const id = who[Math.floor(rand(g) * who.length)];
            const n = name(g, id);
            g.members = g.members.filter((m) => m.id !== id);
            return `${n}一氣之下離開了公會。`;
          }
          return '吵了一陣子，最後不了了之。';
        },
      },
    ],
  },
};

function stormCost(g: Game): number {
  return Math.max(30, 15 * g.buildings.length);
}

export const EVENT_LIST = Object.keys(EVENTS) as EventId[];

/** 每天早上：可能發生一個事件（還有事件沒處理就不會再來） */
export function rollEvent(g: Game): GameEvent | null {
  if (g.event || g.day < 3 || rand(g) >= EVENT_CHANCE) return null;
  const pool = EVENT_LIST.map((id) => [id, EVENTS[id].weight(g)] as const).filter(([, w]) => w > 0);
  let r = rand(g) * pool.reduce((s, [, w]) => s + w, 0);
  let id: EventId = pool[0][0];
  for (const [k, w] of pool) {
    r -= w;
    if (r <= 0) {
      id = k;
      break;
    }
  }
  const hs = hired(g);
  const who: number[] = [];
  if (id === 'quarrel') {
    const a = hs[Math.floor(rand(g) * hs.length)];
    const rest = hs.filter((m) => m !== a);
    who.push(a.id, rest[Math.floor(rand(g) * rest.length)].id);
  }
  g.event = { id, day: g.day, who };
  return g.event;
}

export function whyNotChoose(g: Game, i: number): string | null {
  if (!g.event) return '沒有事件';
  const c = EVENTS[g.event.id].choices[i];
  if (!c) return '沒有這個選項';
  return c.why(g, g.event);
}

export function chooseEvent(g: Game, i: number): string | null {
  if (whyNotChoose(g, i) !== null) return null;
  const e = g.event!;
  const def = EVENTS[e.id];
  const result = def.choices[i].run(g, e);
  g.event = null;
  addLog(g, `${def.title}：${result}`);
  return result;
}
