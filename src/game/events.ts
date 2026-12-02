// 每日事件：第 2 天起每天早上出現一個，必須先處理才能入夜。
// 事件由種子與當天的狀態決定（可重現）；處理的結果寫進存檔。
import { BAD_TRAITS, GOOD_TRAITS, NAME_POOL, ORIGIN_INFO, ORIGIN_LIST, TRAIT_INFO } from './people';
import type { Run } from './run';
import { makeRng } from './rng';
import { RosterEntry, VILLAGER_STATS, VillagerKind } from './sim';

export type EventId = 'refugee' | 'merchant' | 'deserter' | 'spoilage' | 'illness' | 'cache' | 'priest';
export const EVENT_LIST: EventId[] = ['refugee', 'merchant', 'deserter', 'spoilage', 'illness', 'cache', 'priest'];

export interface DayEvent {
  id: EventId;
  resolved: boolean;
  /** 事件牽涉的鎮民編號（逃跑、傷寒） */
  target?: number;
  /** 流民事件中的新人，抽出時就決定，讓玩家先看到他的出身與特質再決定 */
  newcomer?: RosterEntry;
  /** 處理後的結果文字，重新整理後仍會顯示 */
  result?: string[];
}

export interface EventChoice {
  label: string;
  hint: string;
  enabled: boolean;
  /** 不能選時的原因 */
  reason?: string;
}

export interface EventView {
  title: string;
  body: string;
  choices: EventChoice[];
}

/** 事件出現的相對機率：壞事件稍多、流民較少見，避免「一直收留流民」成為必勝策略 */
export const EVENT_WEIGHT: Record<EventId, number> = {
  refugee: 0.6,
  merchant: 1,
  deserter: 1.2,
  spoilage: 1.2,
  illness: 1.2,
  cache: 1,
  priest: 0.8,
};
/** 流民抵達時的血量比例：長途跋涉，到的時候是虛弱的 */
export const NEWCOMER_HP_RATIO = 0.6;

/** 小鎮最多容納的人數 */
export const MAX_ROSTER = 10;
export const MERCHANT_TRADES = [
  { give: { food: 3 }, get: { iron: 3 }, label: '糧食 3 換鐵料 3' },
  { give: { wood: 4 }, get: { food: 6 }, label: '木石 4 換糧食 6' },
  { give: { iron: 2 }, get: { wood: 6 }, label: '鐵料 2 換木石 6' },
] as const;
const DESERTER_PERSUADE_FOOD = 2;
const DESERTER_THREAT_SUCCESS = 0.6;
const DESERTER_THEFT_FOOD = 3;
const SPOILAGE_LOSS = 3;
const SPOILAGE_WOOD_COST = 2;
const ILLNESS_FOOD_COST = 2;
const ILLNESS_DAMAGE = 25;
const CACHE_SUCCESS = 0.65;
const CACHE_INJURY = 25;
const PRIEST_FOOD = 2;
const PRIEST_HEAL = 20;
const PRIEST_BUFF = 1.1;

const find = (run: Run, id: number | undefined) => run.roster.find((r) => r.id === id);

function eligible(run: Run, id: EventId): boolean {
  switch (id) {
    case 'refugee':
      return run.roster.length < MAX_ROSTER;
    case 'deserter':
      return run.roster.length >= 4;
    case 'spoilage':
      return run.resources.food >= SPOILAGE_LOSS;
    case 'illness':
      return run.roster.length >= 1;
    default:
      return true;
  }
}

/** 抽一位隨機的新鎮民：只會是民兵或弓手，特質不限 */
function makeNewcomer(run: Run, rng: () => number): RosterEntry {
  const kind: VillagerKind = rng() < 0.5 ? 'militia' : 'archer';
  const origins = ORIGIN_LIST.filter((o) => ORIGIN_INFO[o].kinds.includes(kind));
  const origin = origins[Math.floor(rng() * origins.length)];
  const traits = [...GOOD_TRAITS, ...BAD_TRAITS];
  const trait = traits[Math.floor(rng() * traits.length)];
  const used = new Set(run.roster.map((r) => r.name));
  const names = NAME_POOL.filter((n) => !used.has(n));
  const id = Math.max(0, ...run.roster.map((r) => r.id)) + 1;
  const name = names.length > 0 ? names[Math.floor(rng() * names.length)] : `旅人${id}`;
  const maxHp = Math.round(VILLAGER_STATS[kind].hp * (TRAIT_INFO[trait].hpMul ?? 1));
  return { id, kind, name, hp: Math.ceil(maxHp * NEWCOMER_HP_RATIO), maxHp, origin, trait };
}

/** 決定今天的事件。第 1 天沒有事件；同一種事件不會連續出現；不適用的會被略過 */
export function rollEvent(run: Run): void {
  if (run.night <= 1) {
    run.event = null;
    return;
  }
  const rng = makeRng(run.seed * 7919 + run.night * 104729 + 17);
  const pool = EVENT_LIST.filter((id) => id !== run.lastEvent && eligible(run, id));
  if (pool.length === 0) {
    run.event = null;
    return;
  }
  // 依權重抽選
  const total = pool.reduce((sum, e) => sum + EVENT_WEIGHT[e], 0);
  let roll = rng() * total;
  let id = pool[pool.length - 1];
  for (const e of pool) {
    roll -= EVENT_WEIGHT[e];
    if (roll < 0) {
      id = e;
      break;
    }
  }
  const ev: DayEvent = { id, resolved: false };
  if (id === 'refugee') ev.newcomer = makeNewcomer(run, rng);
  if (id === 'deserter') {
    // 膽小的人最容易想逃
    const timid = run.roster.filter((r) => r.trait === 'timid');
    const from = timid.length > 0 ? timid : run.roster;
    ev.target = from[Math.floor(rng() * from.length)].id;
  }
  if (id === 'illness') ev.target = run.roster[Math.floor(rng() * run.roster.length)].id;
  run.event = ev;
  run.lastEvent = id;
}

/** 今天是否可以入夜：沒有事件，或事件已處理 */
export function canStartNight(run: Run): boolean {
  return run.event === null || run.event.resolved;
}

const has = (run: Run, k: 'wood' | 'food' | 'iron', n: number) => run.resources[k] >= n;
const lack = (run: Run, k: 'wood' | 'food' | 'iron', n: number) =>
  has(run, k, n) ? undefined : `${{ wood: '木石', food: '糧食', iron: '鐵料' }[k]}不足（需要 ${n}）`;

/** 事件的畫面資料：標題、說明與各選項（含不能選的原因）。沒有事件回傳 null */
export function describeEvent(run: Run): EventView | null {
  const ev = run.event;
  if (!ev) return null;
  const choice = (label: string, hint: string, reason?: string): EventChoice => ({
    label,
    hint,
    enabled: reason === undefined,
    reason,
  });
  const target = find(run, ev.target);
  const tName = target?.name ?? '某人';

  switch (ev.id) {
    case 'refugee': {
      const n = ev.newcomer!;
      const o = ORIGIN_INFO[n.origin];
      const t = TRAIT_INFO[n.trait];
      const full = run.roster.length >= MAX_ROSTER ? '小鎮已住不下更多人' : undefined;
      return {
        title: '流民求收留',
        body: `${o.label}${n.name}（${VILLAGER_STATS[n.kind].label}）帶著行李來到城門前，懇求收留。擅長：${o.skill}。特質：${t.label}（${t.desc}）。`,
        choices: [choice('收留他', '多一個戰力，但每晚也多一張嘴', full), choice('婉拒', '什麼都不會發生')],
      };
    }
    case 'merchant':
      return {
        title: '商人路過',
        body: '一位行商願意交易，但只肯做一筆。',
        choices: [
          ...MERCHANT_TRADES.map((t) => {
            const k = Object.keys(t.give)[0] as 'wood' | 'food' | 'iron';
            return choice(t.label, '', lack(run, k, t.give[k as keyof typeof t.give] as number));
          }),
          choice('不交易', ''),
        ],
      };
    case 'deserter':
      return {
        title: '有人想逃跑',
        body: `${tName}收拾好行李，想趁夜離開小鎮。`,
        choices: [
          choice(`好言挽留（糧食 ${DESERTER_PERSUADE_FOOD}）`, '他會留下', lack(run, 'food', DESERTER_PERSUADE_FOOD)),
          choice('放他走', '失去一位鎮民，但他留下了行囊（木石 +2、鐵料 +1）'),
          choice('嚴詞威嚇', `${Math.round(DESERTER_THREAT_SUCCESS * 100)}% 會乖乖留下，否則他會帶走 ${DESERTER_THEFT_FOOD} 糧食出走`),
        ],
      };
    case 'spoilage':
      return {
        title: '糧倉鬧鼠',
        body: '老鼠啃壞了一部分存糧。',
        choices: [
          choice('放著不管', `損失 ${Math.min(SPOILAGE_LOSS, run.resources.food)} 糧食`),
          choice(`花木石 ${SPOILAGE_WOOD_COST} 加固糧倉`, '不會有損失', lack(run, 'wood', SPOILAGE_WOOD_COST)),
        ],
      };
    case 'illness':
      return {
        title: '傷寒',
        body: `${tName}發起了高燒。`,
        choices: [
          choice(`熬藥照料（糧食 ${ILLNESS_FOOD_COST}）`, '他很快就退燒', lack(run, 'food', ILLNESS_FOOD_COST)),
          choice('隔離休養', `他的血量會減少 ${ILLNESS_DAMAGE}`),
        ],
      };
    case 'cache':
      return {
        title: '發現舊倉庫',
        body: '搜刮隊在廢墟中發現一座半塌的倉庫。',
        choices: [
          choice('進去搜刮', `${Math.round(CACHE_SUCCESS * 100)}% 滿載而歸，否則有人受傷（血量 -${CACHE_INJURY}）但仍有些收穫`),
          choice('太危險，無視', ''),
        ],
      };
    case 'priest':
      return {
        title: '遊方神父',
        body: '一位神父願意為小鎮祈福，只收微薄的供奉。',
        choices: [
          choice(`供奉糧食 ${PRIEST_FOOD}`, `全員回復 ${PRIEST_HEAL} 點血量`, lack(run, 'food', PRIEST_FOOD)),
          choice('供奉鐵料 1', '下一夜全員戰力 +10%', lack(run, 'iron', 1)),
          choice('婉拒', ''),
        ],
      };
  }
}

function remove(run: Run, id: number): void {
  run.roster = run.roster.filter((r) => r.id !== id);
  delete run.jobs[id];
}

const hurt = (r: RosterEntry, n: number) => {
  r.hp = Math.max(1, r.hp - n);
};

/**
 * 處理事件：套用所選選項的結果，回傳結果文字。
 * 沒有事件、事件已處理、選項不存在或不能選時回傳 null，且不改變任何狀態。
 * 結果由種子、夜數與選項決定，所以重新整理後不會變。
 */
export function resolveEvent(run: Run, index: number): string[] | null {
  const ev = run.event;
  const view = describeEvent(run);
  if (!ev || ev.resolved || !view) return null;
  const c = view.choices[index];
  if (!c || !c.enabled) return null;

  const rng = makeRng(run.seed * 131 + run.night * 7 + index * 1013 + 5);
  const r = run.resources;
  const target = find(run, ev.target);
  const out: string[] = [];

  switch (ev.id) {
    case 'refugee':
      if (index === 0) {
        const n = { ...ev.newcomer! };
        run.roster.push(n);
        run.jobs[n.id] = 'rest';
        out.push(`${n.name} 加入了小鎮。`);
      } else out.push('你婉拒了他，流民默默離去。');
      break;
    case 'merchant':
      if (index < MERCHANT_TRADES.length) {
        const t = MERCHANT_TRADES[index];
        for (const [k, n] of Object.entries(t.give)) r[k as 'wood' | 'food' | 'iron'] -= n;
        for (const [k, n] of Object.entries(t.get)) r[k as 'wood' | 'food' | 'iron'] += n;
        out.push(`成交：${t.label}。`);
      } else out.push('商人聳聳肩，推著車走了。');
      break;
    case 'deserter':
      if (!target) break;
      if (index === 0) {
        r.food -= DESERTER_PERSUADE_FOOD;
        out.push(`${target.name} 被你說服，留了下來。`);
      } else if (index === 1) {
        remove(run, target.id);
        r.wood += 2;
        r.iron += 1;
        out.push(`${target.name} 離開了小鎮，留下的行囊裡有木石 2、鐵料 1。`);
      } else if (rng() < DESERTER_THREAT_SUCCESS) {
        out.push(`${target.name} 被嚇住了，乖乖留了下來。`);
      } else {
        const stolen = Math.min(DESERTER_THEFT_FOOD, r.food);
        r.food -= stolen;
        remove(run, target.id);
        out.push(`${target.name} 趁亂帶走了 ${stolen} 糧食逃走了。`);
      }
      break;
    case 'spoilage':
      if (index === 0) {
        const lost = Math.min(SPOILAGE_LOSS, r.food);
        r.food -= lost;
        out.push(`糧食損失 ${lost}。`);
      } else {
        r.wood -= SPOILAGE_WOOD_COST;
        out.push('糧倉加固完成，沒有損失。');
      }
      break;
    case 'illness':
      if (!target) break;
      if (index === 0) {
        r.food -= ILLNESS_FOOD_COST;
        out.push(`${target.name} 喝了藥，很快退燒了。`);
      } else {
        hurt(target, ILLNESS_DAMAGE);
        out.push(`${target.name} 臥病在床，血量減少了 ${ILLNESS_DAMAGE}。`);
      }
      break;
    case 'cache':
      if (index === 1) {
        out.push('你決定不冒這個險。');
      } else if (rng() < CACHE_SUCCESS) {
        r.wood += 3;
        r.food += 3;
        r.iron += 1;
        out.push('滿載而歸：木石 +3、糧食 +3、鐵料 +1。');
      } else {
        const who = run.roster[Math.floor(rng() * run.roster.length)];
        hurt(who, CACHE_INJURY);
        r.wood += 2;
        out.push(`倉庫崩塌，${who.name} 受傷了（血量 -${CACHE_INJURY}），但搶出了木石 2。`);
      }
      break;
    case 'priest':
      if (index === 0) {
        r.food -= PRIEST_FOOD;
        for (const m of run.roster) m.hp = Math.min(m.maxHp, m.hp + PRIEST_HEAL);
        out.push(`神父為眾人祈福，全員回復了 ${PRIEST_HEAL} 點血量。`);
      } else if (index === 1) {
        r.iron -= 1;
        for (const m of run.roster) m.powerMul = Math.max(m.powerMul ?? 1, PRIEST_BUFF);
        out.push('神父為武器祝聖，下一夜全員戰力 +10%。');
      } else out.push('神父微微欠身，默默離開。');
      break;
  }
  ev.resolved = true;
  ev.result = out;
  return out;
}
