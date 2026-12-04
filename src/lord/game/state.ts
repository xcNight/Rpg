// 一局的狀態與基本操作。純資料、不碰畫面，所有亂數都由存在狀態裡的種子推進，重新整理不會改變結果。
import {
  ARMOR_DEF,
  BuildingId,
  CLASS_INFO,
  ClassId,
  GRID_H,
  GRID_W,
  guildCapacity,
  HIRE_CLASSES,
  MAX_LEVEL,
  NAMES,
  WEAPON_ATK,
  xpToNext,
} from './data';

export interface Adventurer {
  id: number;
  name: string;
  cls: ClassId;
  lv: number;
  xp: number;
  hp: number;
  /** 個人的錢，會花在鎮上的商店 */
  gold: number;
  weapon: number;
  armor: number;
  /** 被招募進公會的日子，用來顯示資歷 */
  joined: number;
}

export interface Building {
  id: BuildingId;
  lv: number;
  /** 還要幾天才蓋好（升級中也算）；0 代表可以使用 */
  building: number;
}

export interface Visitor extends Adventurer {
  /** 會待到第幾天（含） */
  until: number;
  fee: number;
}

export interface Expedition {
  dungeon: number;
  party: number[];
  departed: number;
  returns: number;
  /** 出發時就算好的結果，回來時才套用 */
  result: import('./combat').ExpeditionResult;
}

export type LordAction = 'rest' | 'patrol' | 'oversee' | 'recruit' | 'train';

export interface Report {
  day: number;
  title: string;
  lines: string[];
  good: boolean;
}

export interface Game {
  v: 1;
  seed: number;
  rng: number;
  day: number;
  /** 今天已經過了幾秒（即時模式，一天 DAY_SECONDS 秒） */
  time: number;
  /** 今天到目前為止的收入，結束一天時結算進日誌 */
  ledger: { shop: number; hunt: number };
  gold: number;
  mats: number;
  fame: number;
  nextId: number;
  /** GRID_W × GRID_H 的格子，null 是空地 */
  grid: (Building | null)[];
  members: Adventurer[];
  visitors: Visitor[];
  expeditions: Expedition[];
  /** 已經攻破的地城（打倒首領）數量；下一個可挑戰的是 cleared */
  cleared: number;
  lordAction: LordAction;
  /** 領主昏迷到第幾天（含），期間不能行動也不能出征 */
  lordOutUntil: number;
  /** 最近發生的事（舊的在前，最多保留 LOG_MAX 則） */
  log: string[];
  reports: Report[];
  /** 戰報收件匣：回來的隊伍，尚未被玩家看過 */
  unread: number;
  dead: { name: string; cls: ClassId; lv: number; day: number; where: string }[];
  stats: { expeditions: number; kills: number; income: number };
  over: null | { won: boolean; day: number };
}

export const LORD_ID = 0;
export const LOG_MAX = 60;

export function addLog(g: Game, line: string): void {
  g.log.push(line);
  if (g.log.length > LOG_MAX) g.log.splice(0, g.log.length - LOG_MAX);
}

// ── 亂數：mulberry32，狀態存在 game.rng ──
export function rand(g: Game): number {
  g.rng = (g.rng + 0x6d2b79f5) | 0;
  let t = g.rng;
  t = Math.imul(t ^ (t >>> 15), t | 1);
  t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
}
export function randInt(g: Game, lo: number, hi: number): number {
  return lo + Math.floor(rand(g) * (hi - lo + 1));
}
export function pick<T>(g: Game, arr: readonly T[]): T {
  return arr[Math.floor(rand(g) * arr.length)];
}

// ── 冒險者數值 ──
export function maxHp(a: Pick<Adventurer, 'cls' | 'lv'>): number {
  const c = CLASS_INFO[a.cls];
  return Math.round(c.hp + c.gHp * (a.lv - 1));
}
export function atk(a: Pick<Adventurer, 'cls' | 'lv' | 'weapon'>): number {
  const c = CLASS_INFO[a.cls];
  return Math.round(c.atk + c.gAtk * (a.lv - 1) + WEAPON_ATK * a.weapon);
}
export function def(a: Pick<Adventurer, 'cls' | 'lv' | 'armor'>): number {
  const c = CLASS_INFO[a.cls];
  return Math.round(c.def + c.gDef * (a.lv - 1) + ARMOR_DEF * a.armor);
}
/** 粗略的戰力，給介面與機器人參考 */
export function power(a: Adventurer): number {
  return Math.round((maxHp(a) / 4 + atk(a) * 2 + def(a) * 1.5) * (a.cls === 'lord' ? 1.1 : 1));
}

/** 加經驗並處理升級，回傳升了幾級 */
export function gainXp(a: Adventurer, xp: number): number {
  if (a.lv >= MAX_LEVEL) return 0;
  a.xp += Math.round(xp);
  let ups = 0;
  while (a.lv < MAX_LEVEL && a.xp >= xpToNext(a.lv)) {
    a.xp -= xpToNext(a.lv);
    const before = maxHp(a);
    a.lv++;
    a.hp += maxHp(a) - before;
    ups++;
  }
  if (a.lv >= MAX_LEVEL) a.xp = 0;
  return ups;
}

export function makeAdventurer(g: Game, cls: ClassId, lv: number): Adventurer {
  const used = new Set([...g.members, ...g.visitors].map((m) => m.name));
  const free = NAMES.filter((n) => !used.has(n));
  const name = free.length > 0 ? pick(g, free) : `${pick(g, NAMES)}二世`;
  const a: Adventurer = { id: g.nextId++, name, cls, lv, xp: 0, hp: 0, gold: 20 + 10 * lv, weapon: 0, armor: 0, joined: g.day };
  a.hp = maxHp(a);
  // 高等級的冒險者自帶一點裝備
  a.weapon = Math.min(3, Math.floor((lv - 1) / 4));
  a.armor = Math.min(3, Math.floor((lv - 1) / 5));
  return a;
}

export function newGame(seed: number): Game {
  const g: Game = {
    v: 1,
    seed,
    rng: seed,
    day: 1,
    time: 0,
    ledger: { shop: 0, hunt: 0 },
    gold: 400,
    mats: 0,
    fame: 0,
    nextId: 1,
    grid: Array(GRID_W * GRID_H).fill(null),
    members: [],
    visitors: [],
    expeditions: [],
    cleared: 0,
    lordAction: 'rest',
    lordOutUntil: 0,
    log: [],
    reports: [],
    unread: 0,
    dead: [],
    stats: { expeditions: 0, kills: 0, income: 0 },
    over: null,
  };
  // 公會在正中間
  g.grid[Math.floor(GRID_H / 2) * GRID_W + Math.floor(GRID_W / 2) - 1] = { id: 'guild', lv: 1, building: 0 };
  const lord: Adventurer = { id: LORD_ID, name: '你', cls: 'lord', lv: 1, xp: 0, hp: 0, gold: 0, weapon: 0, armor: 0, joined: 1 };
  lord.hp = maxHp(lord);
  g.members.push(lord);
  // 開局兩位：一位戰士與一位隨機職業
  g.members.push(makeAdventurer(g, 'warrior', 1));
  g.members.push(makeAdventurer(g, pick(g, HIRE_CLASSES.filter((c) => c !== 'warrior')), 1));
  addLog(g, '你接下了這塊邊境領地。公會裡只有兩位冒險者，先從哥布林洞窟開始吧。');
  return g;
}

// ── 查詢 ──
export function buildings(g: Game, id: BuildingId): Building[] {
  return g.grid.filter((b): b is Building => b !== null && b.id === id);
}
/** 已經可以使用的最高等級（蓋好的）；升級中的建築仍以原等級運作 */
export function levelOf(g: Game, id: BuildingId): number {
  let best = 0;
  for (const b of buildings(g, id)) best = Math.max(best, b.building > 0 ? b.lv - 1 : b.lv);
  return best;
}
export function awayIds(g: Game): Set<number> {
  return new Set(g.expeditions.flatMap((e) => e.party));
}
/** 留在鎮上（沒有出征）的成員，含領主 */
export function inTown(g: Game): Adventurer[] {
  const away = awayIds(g);
  return g.members.filter((m) => !away.has(m.id));
}
export function lord(g: Game): Adventurer {
  return g.members.find((m) => m.id === LORD_ID)!;
}
export function lordAvailable(g: Game): boolean {
  return !awayIds(g).has(LORD_ID) && g.lordOutUntil < g.day;
}
/** 公會成員（不含領主）人數與上限 */
export function hiredCount(g: Game): number {
  return g.members.filter((m) => m.id !== LORD_ID).length;
}
export function capacity(g: Game): number {
  return guildCapacity(Math.max(1, levelOf(g, 'guild')));
}
