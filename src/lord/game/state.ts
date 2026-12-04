// 一局的狀態與基本操作。純資料、不碰畫面，所有亂數都由存在狀態裡的種子推進，重新整理不會改變結果。
import {
  ARMOR_DEF,
  BuildingId,
  CLASS_INFO,
  ClassId,
  guildCapacity,
  HIRE_CLASSES,
  MAX_LEVEL,
  NAMES,
  WEAPON_ATK,
  xpToNext,
  Bag,
  ItemId,
  ShopId,
} from './data';
import { Placed, startingRoads } from './world';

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


export interface Visitor extends Adventurer {
  /** 會待到第幾天（含） */
  until: number;
  fee: number;
}

/**
 * 遠征的階段：
 * gather 在公會門口集合 → depart 一起走出南門 → out 行軍 → fight 逐層即時戰鬥 → back 回程，從南門走回來
 */
export type ExpPhase = 'gather' | 'depart' | 'out' | 'fight' | 'back';

export interface Expedition {
  id: number;
  dungeon: number;
  party: number[];
  phase: ExpPhase;
  /** 這個階段已經過了幾秒 */
  t: number;
  /** 正在打第幾層（從 1 起算，0 是還沒開打） */
  floor: number;
  /** 出發階段已經走出城門的人 */
  left: number[];
  /** 每人身上的藥水 */
  potions: Record<string, number>;
  gold: number;
  /** 帶回來的素材 */
  items: Bag;
  kills: number;
  /** 這趟陣亡的人（已經從名冊移除） */
  dead: number[];
  /** 這趟曾經倒下的人（領主倒下要昏迷休養） */
  ko: number[];
  /** 打完（擊敗該層所有敵人）的層數 */
  floorsCleared: number;
  lines: string[];
  result: null | 'cleared' | 'retreat' | 'wiped';
  departedDay: number;
}

export type QuestKind = 'hunt' | 'collect' | 'craft' | 'dungeon';
export interface Quest {
  id: number;
  kind: QuestKind;
  /** 練怪區、素材、商品或地城（索引的字串） */
  target: string;
  count: number;
  progress: number;
  gold: number;
  fame: number;
  /** 額外的素材獎勵 */
  reward: Bag;
  /** 最後一天（含） */
  deadline: number;
  accepted: boolean;
}

export type EventId = 'merchant' | 'bard' | 'scholar' | 'vein' | 'traveler' | 'storm' | 'festival' | 'quarrel';
export interface GameEvent {
  id: EventId;
  day: number;
  /** 跟這個事件有關的人（例如爭吵的兩位） */
  who: number[];
}

export type LordAction = 'rest' | 'patrol' | 'oversee' | 'recruit' | 'train';

export interface Report {
  day: number;
  title: string;
  lines: string[];
  good: boolean;
}

export interface Game {
  v: 3;
  seed: number;
  rng: number;
  day: number;
  /** 今天已經過了幾秒（即時模式，一天 DAY_SECONDS 秒） */
  time: number;
  /** 今天到目前為止的收入，結束一天時結算進日誌 */
  ledger: { shop: number; hunt: number };
  gold: number;
  fame: number;
  /** 倉庫裡的素材 */
  items: Bag;
  /** 商店做好、等著賣的商品 */
  stock: Partial<Record<ItemId, number>>;
  /** 每間商店正在做的東西（t 是已經做了幾秒） */
  craft: Partial<Record<ShopId, { item: ItemId; t: number }>>;
  /** 暫停生產的商店 */
  craftOff: ShopId[];
  quests: Quest[];
  /** 正在等玩家選擇的事件 */
  event: GameEvent | null;
  nextId: number;
  nextUid: number;
  /** 城鎮裡的建築（自由擺放，形狀見 BUILDING_INFO.shape） */
  buildings: Placed[];
  /** 道路格子（tileIndex） */
  roads: number[];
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
    v: 3,
    seed,
    rng: seed,
    day: 1,
    time: 0,
    ledger: { shop: 0, hunt: 0 },
    gold: 400,
    fame: 0,
    items: {},
    stock: {},
    craft: {},
    craftOff: [],
    quests: [],
    event: null,
    nextId: 1,
    nextUid: 2,
    // 公會在城鎮中央，門口對著大街
    buildings: [{ uid: 1, id: 'guild', x: 12, y: 8, lv: 1, building: 0 }],
    roads: startingRoads(),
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
export function buildings(g: Game, id: BuildingId): Placed[] {
  return g.buildings.filter((b) => b.id === id);
}
/** 已經可以使用的最高等級（蓋好的）；升級中的建築仍以原等級運作 */
export function levelOf(g: Game, id: BuildingId): number {
  let best = 0;
  for (const b of buildings(g, id)) best = Math.max(best, b.building > 0 ? b.lv - 1 : b.lv);
  return best;
}
/** 已經編進遠征隊的人（含還在集合中的） */
export function busyIds(g: Game): Set<number> {
  return new Set(g.expeditions.flatMap((e) => e.party));
}
/** 已經離開城鎮的遠征隊員（集合中的人還在鎮上） */
export function awayIds(g: Game): Set<number> {
  return new Set(g.expeditions.filter((e) => e.phase !== 'gather').flatMap((e) => e.party));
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
  return !busyIds(g).has(LORD_ID) && g.lordOutUntil < g.day;
}
/** 公會成員（不含領主）人數與上限 */
export function hiredCount(g: Game): number {
  return g.members.filter((m) => m.id !== LORD_ID).length;
}
export function capacity(g: Game): number {
  return guildCapacity(Math.max(1, levelOf(g, 'guild')));
}

// ── 素材 ──
export function have(g: Game, bag: Bag): boolean {
  return Object.entries(bag).every(([k, n]) => (g.items[k as keyof Bag] ?? 0) >= (n ?? 0));
}
export function take(g: Game, bag: Bag): void {
  for (const [k, n] of Object.entries(bag)) g.items[k as keyof Bag] = (g.items[k as keyof Bag] ?? 0) - (n ?? 0);
}
export function give(target: Bag, bag: Bag): void {
  for (const [k, n] of Object.entries(bag)) target[k as keyof Bag] = (target[k as keyof Bag] ?? 0) + (n ?? 0);
}
