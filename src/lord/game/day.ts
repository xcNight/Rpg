// 結束一天：施工、稅收與薪水、冒險者來訪。鎮上生活與遠征都在即時模擬裡（sim.ts）。
import { RECRUIT_POSTER } from './actions';
import { EVENTS, rollEvent } from './events';
import { dailyQuests } from './quests';
import {
  BUILDING_INFO,
  CLASS_INFO,
  HIRE_CLASSES,
  houseTax,
  YEAR_DAYS,
  dateLabel,
} from './data';
import {
  addLog,
  Adventurer,
  awayIds,
  Game,
  gainXp,
  levelOf,
  lord,
  LORD_ID,
  lordAvailable,
  makeAdventurer,
  pick,
  rand,
  randInt,
} from './state';

/** 鎮上每天的基本回血比例 */
export const BASE_HEAL = 0.12;
export const VISITOR_STAY = 3;
export const MAX_VISITORS = 3;
export const LORD_KO_DAYS = 3;

/** 每天的薪水：等級越高越貴 */
export function salary(a: Adventurer): number {
  return a.lv + 1;
}

export function endDay(g: Game): void {
  if (g.over) return;
  const log: string[] = [];
  const act = lordAvailable(g) ? g.lordAction : 'rest';
  let income = 0;

  // ── 施工 ──
  for (const b of g.buildings) {
    if (b.building === 0) continue;
    b.building = Math.max(0, b.building - (act === 'oversee' ? 2 : 1));
    if (b.building === 0) log.push(`🔨 ${BUILDING_INFO[b.id].name}${b.lv > 1 ? `升到 ${b.lv} 級` : '完工'}了。`);
  }

  // 鎮上的回血、消費與訓練都在即時城鎮裡發生（town.ts），這裡只結算今天的帳
  const tavern = levelOf(g, 'tavern');
  const shopIncome = g.ledger.shop;
  const huntIncome = g.ledger.hunt;
  g.ledger = { shop: 0, hunt: 0 };

  // ── 領主自己的行動 ──
  if (act === 'train') gainLog(lord(g), 12 + 4 * lord(g).lv, log);

  // ── 稅收 ──
  let tax = 0;
  for (const b of g.buildings) if (b.id === 'house') tax += houseTax(b.building > 0 ? b.lv - 1 : b.lv);
  g.gold += tax;
  g.stats.income += tax;
  income = shopIncome + huntIncome + tax;

  // ── 維護費與薪水 ──
  let upkeep = 0;
  for (const b of g.buildings) upkeep += BUILDING_INFO[b.id].upkeep * b.lv;
  g.gold = Math.max(0, g.gold - upkeep);
  const unpaid: Adventurer[] = [];
  let paid = 0;
  for (const m of g.members) {
    if (m.id === LORD_ID) continue;
    const s = salary(m);
    if (g.gold >= s) {
      g.gold -= s;
      m.gold += s;
      paid += s;
    } else unpaid.push(m);
  }
  const away = awayIds(g);
  for (const m of unpaid) {
    if (away.has(m.id) || rand(g) >= 0.4) {
      log.push(`⚠️ 付不出${m.name}的薪水，${m.name}很不滿。`);
      continue;
    }
    g.members = g.members.filter((x) => x !== m);
    log.push(`💸 ${m.name}領不到薪水，離開了公會。`);
  }
  log.unshift(`💰 ${dateLabel(g.day)}結算：收入 ${income}（商店 ${shopIncome}、狩獵 ${huntIncome}、稅 ${tax}），支出 ${upkeep + paid}（維護 ${upkeep}、薪水 ${paid}）。`);

  const poster = act === 'recruit' && g.gold >= RECRUIT_POSTER;
  if (poster) g.gold -= RECRUIT_POSTER;

  // ── 進入新的一天 ──
  g.day++;

  // ── 冒險者來訪 ──
  g.visitors = g.visitors.filter((v) => v.until >= g.day);
  const chance = Math.min(0.9, 0.2 + 0.2 * tavern + g.fame / 300);
  if (g.visitors.length < MAX_VISITORS && (poster || rand(g) < chance)) {
    const base = 1 + Math.floor(g.fame / 25);
    const lv = Math.max(1, Math.min(20, base + randInt(g, -1, 1)));
    const a = makeAdventurer(g, pick(g, HIRE_CLASSES), lv);
    g.visitors.push({ ...a, until: g.day + VISITOR_STAY - 1, fee: 25 * lv + 15 });
    log.push(`🍺 ${a.name}（${CLASS_INFO[a.cls].name} ${lv} 級）來到鎮上，想加入公會。`);
  }

  // ── 委託與事件 ──
  dailyQuests(g, log);
  const ev = rollEvent(g);
  if (ev) log.push(`❗ ${EVENTS[ev.id].title}：需要你決定怎麼處理。`);

  if (!g.over && g.day > YEAR_DAYS) {
    g.over = { won: false, day: YEAR_DAYS };
    log.push('一年過去了，王都派來的使者到了……');
  }
  for (const line of log) addLog(g, line);
}

function gainLog(m: Adventurer, xp: number, log: string[]): void {
  const ups = gainXp(m, xp);
  if (ups > 0) log.push(`⬆️ ${m.id === LORD_ID ? '領主' : m.name}升到 ${m.lv} 級。`);
}
