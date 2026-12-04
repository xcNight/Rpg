// 結束一天：施工、鎮上生活、稅收與薪水、遠征隊歸來、冒險者來訪。
import { RECRUIT_POSTER } from './actions';
import {
  BUILDING_INFO,
  CLASS_INFO,
  DUNGEONS,
  firstClearFame,
  gearCap,
  gearPrice,
  HIRE_CLASSES,
  houseTax,
  YEAR_DAYS,
} from './data';
import {
  Adventurer,
  awayIds,
  Expedition,
  Game,
  gainXp,
  inTown,
  levelOf,
  lord,
  LORD_ID,
  lordAvailable,
  makeAdventurer,
  maxHp,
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
  for (const b of g.grid) {
    if (!b || b.building === 0) continue;
    b.building = Math.max(0, b.building - (act === 'oversee' ? 2 : 1));
    if (b.building === 0) log.push(`🔨 ${BUILDING_INFO[b.id].name}${b.lv > 1 ? `升到 ${b.lv} 級` : '完工'}了。`);
  }

  // ── 鎮上生活：回血、消費、訓練 ──
  const tavern = levelOf(g, 'tavern');
  const inn = levelOf(g, 'inn');
  const temple = levelOf(g, 'temple');
  const training = levelOf(g, 'training');
  const wShop = levelOf(g, 'weapon');
  const aShop = levelOf(g, 'armor');
  let shopIncome = 0;
  for (const m of inTown(g)) {
    const heal = BASE_HEAL + 0.1 * inn + 0.1 * temple + (m.id === LORD_ID && act === 'rest' ? 0.3 : 0);
    m.hp = Math.min(maxHp(m), Math.round(m.hp + maxHp(m) * heal));
    if (training > 0) gainLog(m, 8 * training, log);
    if (m.id === LORD_ID) continue;
    // 消費：先買裝備（較便宜的那件），再上酒館與旅店
    const buy = (kind: 'weapon' | 'armor', shop: number) => {
      if (shop === 0 || m[kind] >= gearCap(shop)) return false;
      const p = gearPrice(m[kind] + 1);
      if (m.gold < p) return false;
      m.gold -= p;
      m[kind]++;
      shopIncome += p;
      log.push(`🛒 ${m.name}買了 +${m[kind]} 的${kind === 'weapon' ? '武器' : '防具'}。`);
      return true;
    };
    if (m.weapon <= m.armor) buy('weapon', wShop) || buy('armor', aShop);
    else buy('armor', aShop) || buy('weapon', wShop);
    for (const [lv, per] of [
      [tavern, 3],
      [inn, 3],
    ]) {
      if (lv === 0) continue;
      const pay = Math.min(m.gold, per * lv);
      m.gold -= pay;
      shopIncome += pay;
    }
  }
  if (act === 'patrol') shopIncome = Math.round(shopIncome * 1.5);
  income += shopIncome;

  // ── 領主自己的行動 ──
  if (act === 'train') gainLog(lord(g), 12 + 4 * lord(g).lv, log);

  // ── 稅收 ──
  let tax = 0;
  for (const b of g.grid) if (b && b.id === 'house') tax += houseTax(b.building > 0 ? b.lv - 1 : b.lv);
  income += tax;
  g.gold += income;
  g.stats.income += income;

  // ── 維護費與薪水 ──
  let upkeep = 0;
  for (const b of g.grid) if (b) upkeep += BUILDING_INFO[b.id].upkeep * b.lv;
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
  log.unshift(`💰 收入 ${income}（商店 ${shopIncome}、稅 ${tax}），支出 ${upkeep + paid}（維護 ${upkeep}、薪水 ${paid}）。`);

  const poster = act === 'recruit' && g.gold >= RECRUIT_POSTER;
  if (poster) g.gold -= RECRUIT_POSTER;

  // ── 進入新的一天 ──
  g.day++;

  // ── 遠征隊歸來 ──
  for (const e of g.expeditions.filter((x) => x.returns <= g.day)) returnHome(g, e, log);
  g.expeditions = g.expeditions.filter((x) => x.returns > g.day);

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

  if (!g.over && g.day > YEAR_DAYS) {
    g.over = { won: false, day: YEAR_DAYS };
    log.push('一年過去了，王都派來的使者到了……');
  }
  g.log = log;
}

function gainLog(m: Adventurer, xp: number, log: string[]): void {
  const ups = gainXp(m, xp);
  if (ups > 0) log.push(`⬆️ ${m.id === LORD_ID ? '領主' : m.name}升到 ${m.lv} 級。`);
}

function returnHome(g: Game, e: Expedition, log: string[]): void {
  const r = e.result;
  const d = DUNGEONS[e.dungeon];
  const extra: string[] = [];
  for (const o of r.members) {
    const m = g.members.find((x) => x.id === o.id);
    if (!m) continue;
    if (o.died) {
      g.members = g.members.filter((x) => x !== m);
      g.dead.push({ name: m.name, cls: m.cls, lv: m.lv, day: g.day, where: d.name });
      continue;
    }
    m.hp = Math.min(maxHp(m), o.hp);
    m.gold += o.gold;
    const ups = gainXp(m, o.xp);
    if (ups > 0) extra.push(`⬆️ ${m.id === LORD_ID ? '領主' : m.name}升到 ${m.lv} 級。`);
    if (m.id === LORD_ID && o.downed) {
      g.lordOutUntil = g.day + LORD_KO_DAYS - 1;
      extra.push(`領主在地城中倒下，需要休養 ${LORD_KO_DAYS} 天。`);
    }
  }
  g.gold += r.lordGold;
  g.mats += r.mats;
  g.stats.kills += r.kills;
  g.stats.income += r.lordGold;
  let fame = 0;
  if (r.cleared) {
    fame = e.dungeon === g.cleared ? firstClearFame(e.dungeon) : 2 + e.dungeon;
    if (e.dungeon === g.cleared) {
      g.cleared++;
      extra.push(e.dungeon + 1 < DUNGEONS.length ? `🗺️ 新的地城開放了：${DUNGEONS[e.dungeon + 1].name}。` : '');
    }
  } else fame = r.floors > 0 ? 1 : 0;
  g.fame += fame;
  if (fame > 0) extra.push(`聲望 +${fame}。`);

  const deaths = r.members.filter((o) => o.died).length;
  const title = r.cleared ? `攻破${d.name}` : r.wiped ? `${d.name}：全隊潰敗` : r.retreated ? `${d.name}：中途撤退` : d.name;
  g.reports.unshift({ day: g.day, title, lines: [...r.lines, ...extra.filter(Boolean)], good: r.cleared && deaths === 0 });
  g.reports = g.reports.slice(0, 30);
  g.unread++;
  log.push(`⚔️ 遠征隊從${d.name}回來了：${r.cleared ? '攻破！' : r.wiped ? '全隊潰敗。' : `打到第 ${r.floors} 層。`}${deaths > 0 ? `陣亡 ${deaths} 人。` : ''}`);

  if (r.cleared && e.dungeon === DUNGEONS.length - 1 && !g.over) {
    g.over = { won: true, day: g.day };
    log.push('🎉 深淵之主倒下了，邊境迎來了和平！');
  }
}
