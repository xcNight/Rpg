// 即時模擬：城鎮、城外練怪區、地城戰場三種場景同時運作，以固定時間步長推進（step）。
// 一天 DAY_SECONDS 秒，時間到就呼叫 endDay。
// 位置、魔物、飄字等「畫面上的東西」放在 Live 裡，不存檔；會影響結果的（金錢、經驗、血量、遠征進度）直接寫進 Game。
import { provision } from './actions';
import {
  BuildingId,
  CLASS_INFO,
  ClassId,
  DUNGEONS,
  FIELD_LIST,
  FieldId,
  FIELDS,
  fieldRank,
  firstClearFame,
  GEAR_MAX,
  gearCap,
  gearPrice,
  monsterStats,
  Bag,
  gearItem,
  MATS,
} from './data';
import { BASE_HEAL, endDay } from './day';
import { bagText, canSellGear, dungeonDrops, DUNGEON_DROP, FIELD_DROP, fieldDrops, rollDrop, stepCraft, takeStock } from './economy';
import { onDungeonClear, onFieldKill } from './quests';
import {
  addLog,
  Adventurer,
  atk,
  awayIds,
  busyIds,
  def,
  Expedition,
  Game,
  gainXp,
  levelOf,
  LORD_ID,
  lordAvailable,
  maxHp,
  rand,
  give,
} from './state';
import {
  ARENA_H,
  ARENA_W,
  doorOf,
  EXITS,
  FIELD_H,
  FIELD_W,
  fieldEntrance,
  findPath,
  GRASS_COST_WALK,
  inTown,
  openGrid,
  Placed,
  TILE,
  Tile,
  TOWN,
  TOWN_W,
  townGrid,
  WalkGrid,
} from './world';

export const DAY_SECONDS = 24;
export const STEP = 0.1;

/** 公會抽成：地城戰利品金幣有多少交給領主，其餘由存活的隊員平分 */
export const GUILD_CUT = 0.5;
/** 地城裡倒下的人在該層結束時的死亡率 */
export const DOWN_DEATH = 0.25;
/** 全滅時，沒人能把倒下的人拖回來 */
export const WIPE_DEATH = 0.55;
export const LORD_KO_DAYS = 3;

const WALK = 56; // 像素／秒（路上）
const MON_WALK = 16;
const MON_CHASE = 34;
const MELEE = 13;
const FLOOR_PAUSE = 2.5;
const FLOOR_TIMEOUT = 90;
/** 即時戰鬥的地城魔物倍率（依機器人模擬調整） */
export const DUNGEON_HP = 1.3;
export const DUNGEON_ATK = 1.1;
/** 城外野怪比地城弱 */
const FIELD_MUL = 0.8;

export type SceneKey = 'town' | `field:${FieldId}` | `dungeon:${number}`;
export const fieldScene = (f: FieldId): SceneKey => `field:${f}`;
export const dungeonScene = (e: Expedition | number): SceneKey => `dungeon:${typeof e === 'number' ? e : e.id}`;

export type Goal =
  | { type: 'idle' }
  | { type: 'wander' }
  | { type: 'visit'; uid: number }
  | { type: 'inside'; uid: number; t: number; door: Tile }
  | { type: 'toField'; field: FieldId }
  | { type: 'toTown' }
  | { type: 'hunt'; mon: number }
  | { type: 'gather'; exp: number }
  | { type: 'depart'; exp: number }
  | { type: 'leave' }
  | { type: 'fight' };

export interface Unit {
  id: number;
  cls: ClassId;
  visitor: boolean;
  scene: SceneKey;
  x: number;
  y: number;
  path: Tile[];
  goal: Goal;
  /** 發呆的剩餘秒數 */
  wait: number;
  cd: number;
  /** 倒下：城外會慢慢走回鎮上；地城裡躺著直到這層結束 */
  downed: boolean;
  /** 最近一次攻擊的時間，用來畫揮擊動作 */
  swing: number;
  face: number;
  /** 這趟在城外打倒幾隻，打夠了就回鎮上花錢 */
  kills: number;
}

export interface Monster {
  id: number;
  scene: SceneKey;
  name: string;
  rank: number;
  boss: boolean;
  x: number;
  y: number;
  hp: number;
  maxHp: number;
  atk: number;
  def: number;
  xp: number;
  gold: number;
  cd: number;
  tx: number;
  ty: number;
  hitBy: number[];
  swing: number;
}

export interface Fx {
  scene: SceneKey;
  x: number;
  y: number;
  text: string;
  color: string;
  t: number;
}

export interface Live {
  units: Unit[];
  monsters: Monster[];
  fx: Fx[];
  nextMon: number;
  spawnT: Record<FieldId, number>;
  clock: number;
  /** 上一步時已離開城鎮的遠征隊員：回來時從南門走進來 */
  wasAway: Set<number>;
  /** 地城裡兩層之間的休息倒數（不存檔，重新整理就直接開打下一層） */
  pause: Map<number, number>;
  /** 地城戰場上方的標語，例如「第 2 層」 */
  banner: Map<number, { text: string; t: number }>;
  town: { key: string; grid: WalkGrid } | null;
}

export function makeLive(g: Game): Live {
  return {
    units: [],
    monsters: [],
    fx: [],
    nextMon: 1,
    spawnT: { meadow: 1, forest: 1, wastes: 1 },
    clock: 0,
    wasAway: awayIds(g),
    pause: new Map(),
    banner: new Map(),
    town: null,
  };
}

// ── 小工具 ──
const center = (t: Tile) => ({ x: t.x * TILE + TILE / 2, y: t.y * TILE + TILE / 2 });
const dist = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y);
const sceneSize = (s: SceneKey): { w: number; h: number } =>
  s === 'town' ? { w: TOWN_W, h: 22 } : s.startsWith('field') ? { w: FIELD_W, h: FIELD_H } : { w: ARENA_W, h: ARENA_H };
const tileOf = (s: SceneKey, x: number, y: number): Tile => {
  const { w, h } = sceneSize(s);
  return { x: Math.max(0, Math.min(w - 1, Math.floor(x / TILE))), y: Math.max(0, Math.min(h - 1, Math.floor(y / TILE))) };
};
const member = (g: Game, id: number) => g.members.find((m) => m.id === id);
const label = (m: Adventurer) => (m.id === LORD_ID ? '領主' : m.name);
const expOf = (g: Game, s: SceneKey) => (s.startsWith('dungeon:') ? g.expeditions.find((e) => dungeonScene(e) === s) : undefined);

function fx(live: Live, scene: SceneKey, x: number, y: number, text: string, color: string): void {
  live.fx.push({ scene, x, y, text, color, t: 0 });
  if (live.fx.length > 60) live.fx.shift();
}

export function townWalkGrid(g: Game, live: Live): WalkGrid {
  let sig = `${g.buildings.length}:${g.roads.length}`;
  let h = 0;
  for (const b of g.buildings) h = (h * 31 + b.uid * 7 + b.x * 131 + b.y * 17) | 0;
  for (const r of g.roads) h = (h * 31 + r) | 0;
  sig += `:${h}`;
  if (!live.town || live.town.key !== sig) live.town = { key: sig, grid: townGrid(g.buildings, g.roads) };
  return live.town.grid;
}
function gridOf(g: Game, live: Live, s: SceneKey): WalkGrid {
  if (s === 'town') return townWalkGrid(g, live);
  const { w, h } = sceneSize(s);
  return openGrid(w, h);
}

function walkTo(g: Game, live: Live, u: Unit, to: Tile): boolean {
  const here = tileOf(u.scene, u.x, u.y);
  if (here.x === to.x && here.y === to.y) {
    u.path = [];
    return true;
  }
  u.path = findPath(gridOf(g, live, u.scene), here, to);
  return u.path.length > 0;
}

function followPath(g: Game, live: Live, u: Unit, dt: number, mul = 1): void {
  let budget = WALK * dt * mul;
  const grid = u.scene === 'town' ? townWalkGrid(g, live) : null;
  while (budget > 0 && u.path.length > 0) {
    const next = u.path[0];
    const c = center(next);
    // 草地走得比較慢
    const cost = grid ? grid.cost[next.y * grid.w + next.x] || GRASS_COST_WALK : 1;
    const speed = 1 / cost;
    const d = dist(u, c);
    if (d <= budget * speed) {
      u.x = c.x;
      u.y = c.y;
      budget -= d / speed;
      u.path.shift();
    } else {
      u.face = c.x > u.x + 0.1 ? 1 : c.x < u.x - 0.1 ? -1 : u.face;
      u.x += ((c.x - u.x) / d) * budget * speed;
      u.y += ((c.y - u.y) / d) * budget * speed;
      budget = 0;
    }
  }
}

function moveToward(o: { x: number; y: number }, to: { x: number; y: number }, step: number, scene: SceneKey): void {
  const d = dist(o, to);
  if (d < 0.01) return;
  const k = Math.min(1, step / d);
  const { w, h } = sceneSize(scene);
  o.x = Math.max(4, Math.min(w * TILE - 4, o.x + (to.x - o.x) * k));
  o.y = Math.max(8, Math.min(h * TILE - 2, o.y + (to.y - o.y) * k));
}

// ── 建築 ──
function usable(b: Placed): number {
  return b.building > 0 ? b.lv - 1 : b.lv;
}
function findBuilding(g: Game, id: BuildingId): Placed | undefined {
  return g.buildings.find((b) => b.id === id && usable(b) > 0);
}
function guild(g: Game): Placed {
  return g.buildings.find((b) => b.id === 'guild')!;
}

// ── 誰該在哪裡 ──
/** 這個成員現在應該在城鎮裡（沒出征，或正要走出城門） */
function belongsInTown(g: Game, id: number): boolean {
  for (const e of g.expeditions) {
    if (!e.party.includes(id)) continue;
    if (e.phase === 'gather') return true;
    if (e.phase === 'depart') return !e.left.includes(id);
    return false;
  }
  return true;
}

function spawn(live: Live, id: number, cls: ClassId, visitor: boolean, scene: SceneKey, at: { x: number; y: number }): Unit {
  const u: Unit = { id, cls, visitor, scene, x: at.x, y: at.y, path: [], goal: { type: 'idle' }, wait: 0.4, cd: 0, downed: false, swing: -9, face: 1, kills: 0 };
  live.units.push(u);
  return u;
}

function sync(g: Game, live: Live): void {
  const away = awayIds(g);
  const known = new Set<number>();
  for (const m of g.members) {
    known.add(m.id);
    const u = live.units.find((x) => x.id === m.id);
    if (u) u.visitor = false;
    if (belongsInTown(g, m.id)) {
      if (!u) spawn(live, m.id, m.cls, false, 'town', center(live.wasAway.has(m.id) ? EXITS.gate.edge : doorOf(guild(g))));
      else if (u.scene.startsWith('dungeon')) live.units = live.units.filter((x) => x !== u);
    } else {
      const e = g.expeditions.find((x) => x.party.includes(m.id))!;
      const inFight = e.phase === 'fight';
      if (u && (!inFight || u.scene !== dungeonScene(e))) live.units = live.units.filter((x) => x !== u);
    }
  }
  for (const v of g.visitors) {
    known.add(v.id);
    if (!live.units.some((x) => x.id === v.id)) spawn(live, v.id, v.cls, true, 'town', center(EXITS.gate.edge));
  }
  for (const u of [...live.units]) {
    if (known.has(u.id)) continue;
    if (u.scene !== 'town') live.units = live.units.filter((x) => x !== u);
    else if (u.goal.type !== 'leave') {
      u.goal = { type: 'leave' };
      walkTo(g, live, u, EXITS.gate.edge);
    }
  }
  live.wasAway = away;
}

// ── 城鎮裡的決定 ──
function bestField(g: Game, m: Adventurer): FieldId | null {
  let best: FieldId | null = null;
  for (const f of FIELD_LIST) {
    if (g.fame < FIELDS[f].fame) continue;
    if (fieldRank(f, g.day) <= m.lv + 1) best = f;
  }
  return best;
}

function decideTown(g: Game, live: Live, u: Unit): void {
  const m = member(g, u.id);
  if (!m) {
    // 來訪者：在酒館或公會附近閒晃
    const anchor = doorOf(findBuilding(g, 'tavern') ?? guild(g));
    walkTo(g, live, u, { x: anchor.x + Math.floor(rand(g) * 5) - 2, y: anchor.y + Math.floor(rand(g) * 2) });
    u.goal = { type: 'wander' };
    u.wait = 1 + rand(g) * 2;
    return;
  }
  // 遠征隊員：集合或出發
  const e = g.expeditions.find((x) => x.party.includes(m.id));
  if (e && e.phase === 'gather') {
    const d = doorOf(guild(g));
    const i = e.party.indexOf(m.id);
    walkTo(g, live, u, { x: d.x - 1 + (i % 3), y: d.y + Math.floor(i / 3) });
    u.goal = { type: 'gather', exp: e.id };
    return;
  }
  if (e && e.phase === 'depart') {
    walkTo(g, live, u, EXITS.gate.edge);
    u.goal = { type: 'depart', exp: e.id };
    return;
  }
  const go = (id: BuildingId) => {
    const b = id === 'guild' ? guild(g) : findBuilding(g, id);
    if (!b) return false;
    u.goal = { type: 'visit', uid: b.uid };
    return walkTo(g, live, u, doorOf(b));
  };
  const toField = () => {
    const f = bestField(g, m);
    if (!f) return false;
    u.goal = { type: 'toField', field: f };
    u.kills = 0;
    return walkTo(g, live, u, EXITS[FIELDS[f].exit].edge);
  };
  const hpRatio = m.hp / maxHp(m);
  if (u.downed || hpRatio < 0.45) {
    if (go('inn') || go('guild')) return;
  }
  if (m.id === LORD_ID) {
    decideLord(g, live, u, toField, go);
    return;
  }
  for (const k of m.weapon <= m.armor ? (['weapon', 'armor'] as const) : (['armor', 'weapon'] as const)) {
    const shop = levelOf(g, k);
    if (shop > 0 && m[k] < gearCap(shop) && m.gold >= gearPrice(m[k] + 1) && canSellGear(g, k, m[k] + 1) && go(k)) return;
  }
  const options: [() => boolean, number][] = [
    [toField, hpRatio > 0.65 ? 4 : 0],
    [() => go('tavern'), m.gold > 0 ? 2 : 0],
    [() => go('training'), 2],
    [() => go('temple'), hpRatio < 0.9 ? 1 : 0],
    [() => wander(g, live, u), 1],
  ];
  pickWeighted(g, options);
  if (u.goal.type === 'idle') u.wait = 1;
}

function pickWeighted(g: Game, options: [() => boolean, number][]): void {
  let total = options.reduce((s, [, w]) => s + w, 0);
  while (total > 0) {
    let r = rand(g) * total;
    for (const o of options) {
      if (o[1] === 0) continue;
      r -= o[1];
      if (r <= 0) {
        if (o[0]()) return;
        total -= o[1];
        o[1] = 0;
        break;
      }
    }
  }
}

function decideLord(g: Game, live: Live, u: Unit, toField: () => boolean, go: (id: BuildingId) => boolean): void {
  const act = lordAvailable(g) ? g.lordAction : 'rest';
  const stand = (b: Placed | undefined, wait: number) => {
    if (!b) return false;
    walkTo(g, live, u, doorOf(b));
    u.goal = { type: 'wander' };
    u.wait = wait;
    return true;
  };
  if (act === 'train' && toField()) return;
  if (act === 'oversee' && stand(g.buildings.find((b) => b.building > 0), 3)) return;
  if (act === 'patrol') {
    const shops = g.buildings.filter((b) => ['tavern', 'inn', 'weapon', 'armor', 'apothecary'].includes(b.id));
    if (shops.length > 0 && stand(shops[Math.floor(rand(g) * shops.length)], 2)) return;
  }
  if (act === 'recruit' && stand(findBuilding(g, 'tavern'), 4)) return;
  if (go('guild')) return;
  wander(g, live, u);
}

function wander(g: Game, live: Live, u: Unit): boolean {
  for (let i = 0; i < 6; i++) {
    const t = { x: TOWN.x0 + Math.floor(rand(g) * (TOWN.x1 - TOWN.x0 + 1)), y: TOWN.y0 + Math.floor(rand(g) * (TOWN.y1 - TOWN.y0 + 1)) };
    const grid = townWalkGrid(g, live);
    if (!inTown(t.x, t.y) || grid.cost[t.y * grid.w + t.x] === 0) continue;
    if (walkTo(g, live, u, t)) {
      u.goal = { type: 'wander' };
      u.wait = 0.5 + rand(g) * 1.5;
      return true;
    }
  }
  return false;
}

// ── 進入建築：真正花錢、補血、練功的地方 ──
const INSIDE: Partial<Record<BuildingId, number>> = { tavern: 3, inn: 5, weapon: 2, armor: 2, training: 6, temple: 4, guild: 4 };

function enter(g: Game, live: Live, u: Unit, m: Adventurer, b: Placed): void {
  const lv = usable(b);
  const door = doorOf(b);
  if (lv <= 0) {
    u.goal = { type: 'idle' };
    return;
  }
  u.goal = { type: 'inside', uid: b.uid, t: INSIDE[b.id] ?? 3, door };
  const at = center(door);
  const patrol = lordAvailable(g) && g.lordAction === 'patrol' ? 1.5 : 1;
  const income = (amount: number) => {
    g.gold += amount;
    g.ledger.shop += amount;
    g.stats.income += amount;
    fx(live, 'town', at.x, at.y - 18, `+${amount}💰`, '#f0c674');
  };
  const spend = (amount: number) => {
    const pay = Math.min(m.gold, amount);
    if (pay <= 0) return;
    m.gold -= pay;
    income(Math.round(pay * patrol));
  };
  if (m.id === LORD_ID) {
    if (b.id === 'guild') m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * 0.05);
    return;
  }
  switch (b.id) {
    case 'tavern':
      spend(2 * lv);
      break;
    case 'inn':
      m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * (0.15 + 0.1 * lv));
      spend(3 * lv);
      break;
    case 'weapon':
    case 'armor': {
      const k = b.id;
      if (m[k] < Math.min(GEAR_MAX, gearCap(lv)) && m.gold >= gearPrice(m[k] + 1) && canSellGear(g, k, m[k] + 1)) {
        const p = gearPrice(m[k] + 1);
        takeStock(g, gearItem(k, m[k] + 1));
        m.gold -= p;
        m[k]++;
        income(p);
        addLog(g, `🛒 ${m.name}買了 +${m[k]} 的${k === 'weapon' ? '武器' : '防具'}。`);
      }
      break;
    }
    case 'training':
      giveXp(g, live, 'town', m, 4 * lv, at);
      break;
    case 'guild':
      m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * 0.05);
      break;
  }
}

function giveXp(g: Game, live: Live, scene: SceneKey, m: Adventurer, amount: number, at: { x: number; y: number }): void {
  const ups = gainXp(m, amount);
  if (ups > 0) {
    fx(live, scene, at.x, at.y - 24, 'LEVEL UP!', '#8fd3ff');
    addLog(g, `⬆️ ${label(m)}升到 ${m.lv} 級。`);
  }
}

function stepTownUnit(g: Game, live: Live, u: Unit, dt: number): boolean {
  const m = member(g, u.id);
  if (u.goal.type === 'inside') {
    u.goal.t -= dt;
    if (u.goal.t <= 0) {
      const c = center(u.goal.door);
      u.x = c.x;
      u.y = c.y;
      u.goal = { type: 'idle' };
      u.wait = 0.3;
      if (m && m.hp >= maxHp(m) * 0.6) u.downed = false;
    }
    return true;
  }
  // 編進遠征隊的人，手上的事立刻放下
  if (m && busyIds(g).has(m.id) && u.goal.type !== 'gather' && u.goal.type !== 'depart') {
    u.goal = { type: 'idle' };
    u.path = [];
    u.wait = 0;
  }
  if (u.path.length > 0) {
    followPath(g, live, u, dt, u.downed ? 0.5 : 1);
    return true;
  }
  const here = tileOf('town', u.x, u.y);
  const at = (t: Tile) => here.x === t.x && here.y === t.y;
  switch (u.goal.type) {
    case 'leave':
      return !at(EXITS.gate.edge) ? (walkTo(g, live, u, EXITS.gate.edge), true) : false;
    case 'depart': {
      const e = g.expeditions.find((x) => x.id === (u.goal as { exp: number }).exp);
      if (e && at(EXITS.gate.edge)) {
        if (!e.left.includes(u.id)) e.left.push(u.id);
        return false;
      }
      u.goal = { type: 'idle' };
      return true;
    }
    case 'toField': {
      const f = u.goal.field;
      if (at(EXITS[FIELDS[f].exit].edge)) {
        const c = center(fieldEntrance(f));
        u.scene = fieldScene(f);
        u.x = c.x;
        u.y = c.y;
        u.goal = { type: 'idle' };
        u.wait = 0.2;
      } else u.goal = { type: 'idle' };
      return true;
    }
    case 'visit': {
      const uid = u.goal.uid;
      const b = g.buildings.find((x) => x.uid === uid);
      if (m && b && at(doorOf(b))) enter(g, live, u, m, b);
      else u.goal = { type: 'idle' };
      return true;
    }
    case 'gather':
      return true; // 在門口等，由 stepExpedition 決定何時出發
  }
  if (u.wait > 0) {
    u.wait -= dt;
    return true;
  }
  decideTown(g, live, u);
  return true;
}

// ── 練怪區 ──
export function maxFieldMonsters(day: number): number {
  return Math.min(7, 3 + Math.floor(day / 30));
}

function spawnFieldMonster(g: Game, live: Live, f: FieldId): void {
  const rank = fieldRank(f, g.day);
  let d = 0;
  for (let i = 0; i < DUNGEONS.length; i++) if (DUNGEONS[i].rank <= rank) d = i;
  const names = DUNGEONS[d].monsters;
  const s = monsterStats(rank, names[Math.floor(rand(g) * names.length)], false);
  // 離入口遠一點的地方
  const ent = center(fieldEntrance(f));
  let x = 0;
  let y = 0;
  for (let i = 0; i < 8; i++) {
    x = (2 + rand(g) * (FIELD_W - 4)) * TILE;
    y = (2 + rand(g) * (FIELD_H - 4)) * TILE;
    if (dist({ x, y }, ent) > 120) break;
  }
  live.monsters.push(makeMonster(live, fieldScene(f), s.name, rank, false, x, y, FIELD_MUL, FIELD_MUL, true));
}

function makeMonster(live: Live, scene: SceneKey, name: string, rank: number, boss: boolean, x: number, y: number, hpMul: number, atkMul: number, field: boolean): Monster {
  const s = monsterStats(rank, name, boss);
  return {
    id: live.nextMon++,
    scene,
    name,
    rank,
    boss,
    x,
    y,
    hp: Math.round(s.hp * hpMul),
    maxHp: Math.round(s.hp * hpMul),
    atk: s.atk * atkMul,
    def: s.def,
    xp: Math.round(s.xp * (field ? 0.7 : 1)),
    gold: Math.round(s.gold * (field ? 0.6 : 1)),
    cd: 1,
    tx: x,
    ty: y,
    hitBy: [],
    swing: -9,
  };
}

function stepFieldUnit(g: Game, live: Live, u: Unit, dt: number): boolean {
  const m = member(g, u.id);
  if (!m) return false;
  const f = u.scene.slice(6) as FieldId;
  const ent = fieldEntrance(f);
  const goHome = () => {
    if (u.goal.type === 'toTown') return;
    u.goal = { type: 'toTown' };
    walkTo(g, live, u, ent);
  };
  if (u.goal.type === 'toTown') {
    if (u.path.length > 0) {
      followPath(g, live, u, dt, u.downed ? 0.5 : 1);
      return true;
    }
    const c = center(EXITS[FIELDS[f].exit].edge);
    u.scene = 'town';
    u.x = c.x;
    u.y = c.y;
    u.goal = { type: 'idle' };
    u.wait = 0.2;
    return true;
  }
  if (u.downed || busyIds(g).has(m.id) || m.hp < maxHp(m) * 0.35 || u.kills >= 4) {
    goHome();
    return true;
  }
  const mons = live.monsters.filter((x) => x.scene === u.scene);
  if (mons.length === 0) {
    // 沒怪就晃一晃，等太久就回去
    if (u.path.length > 0) followPath(g, live, u, dt);
    else if (u.wait > 0) u.wait -= dt;
    else if (rand(g) < 0.25) goHome();
    else {
      walkTo(g, live, u, { x: 2 + Math.floor(rand(g) * (FIELD_W - 4)), y: 2 + Math.floor(rand(g) * (FIELD_H - 4)) });
      u.wait = 1.5;
    }
    return true;
  }
  if (u.goal.type !== 'hunt' || !mons.some((x) => x.id === (u.goal as { mon: number }).mon)) {
    const target = mons.sort((a, b) => dist(a, u) - dist(b, u))[0];
    u.goal = { type: 'hunt', mon: target.id };
  }
  u.path = [];
  fight(g, live, u, m, dt);
  return true;
}

// ── 共用的即時戰鬥 ──
const RANGE: Record<ClassId, number> = { lord: MELEE, warrior: MELEE, rogue: MELEE, archer: 50, mage: 38, priest: 32 };

/** 一位冒險者這一步的戰鬥：追目標、出手、補血、喝藥 */
function fight(g: Game, live: Live, u: Unit, m: Adventurer, dt: number): void {
  u.cd -= dt;
  const foes = live.monsters.filter((x) => x.scene === u.scene);
  if (foes.length === 0) return;
  let target = u.goal.type === 'hunt' ? foes.find((x) => x.id === (u.goal as { mon: number }).mon) : undefined;
  if (!target) target = foes.reduce((a, b) => (dist(a, u) <= dist(b, u) ? a : b));
  const e = expOf(g, u.scene);
  // 地城裡危急時喝藥水
  if (e && m.hp < maxHp(m) * 0.3 && (e.potions[m.id] ?? 0) > 0 && u.cd <= 0) {
    e.potions[m.id]--;
    m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * 0.5);
    fx(live, u.scene, u.x, u.y - 22, '喝藥水', '#7fd99a');
    u.cd = 0.8;
    return;
  }
  // 牧師：附近有人傷重就先補
  if (m.cls === 'priest' && u.cd <= 0) {
    let worst: { u: Unit; a: Adventurer } | null = null;
    for (const o of live.units) {
      if (o.scene !== u.scene || o.downed) continue;
      const a = member(g, o.id);
      if (!a || a.hp >= maxHp(a) * 0.6 || dist(o, u) > 70) continue;
      if (!worst || a.hp / maxHp(a) < worst.a.hp / maxHp(worst.a)) worst = { u: o, a };
    }
    if (worst) {
      const heal = Math.round(12 + atk(m) * 1.6);
      worst.a.hp = Math.min(maxHp(worst.a), worst.a.hp + heal);
      fx(live, u.scene, worst.u.x, worst.u.y - 16, `+${heal}`, '#7fd99a');
      u.cd = cooldown(m);
      u.swing = live.clock;
      return;
    }
  }
  u.face = target.x >= u.x ? 1 : -1;
  const d = dist(u, target);
  if (d > RANGE[m.cls]) {
    moveToward(u, target, WALK * dt, u.scene);
    return;
  }
  if (u.cd > 0) return;
  u.cd = cooldown(m);
  u.swing = live.clock;
  const lordNear = m.id !== LORD_ID && live.units.some((x) => x.id === LORD_ID && x.scene === u.scene && !x.downed && dist(x, u) < 90);
  const power = atk(m) * (lordNear || m.id === LORD_ID ? 1.1 : 1);
  const targets = m.cls === 'mage' ? foes.filter((x) => dist(x, target!) < 28) : [target];
  for (const t of targets) {
    const dmg = damage(power, t.def, m.cls === 'mage' ? 0.6 : 1, rand(g));
    t.hp -= dmg;
    if (!t.hitBy.includes(m.id)) t.hitBy.push(m.id);
    fx(live, u.scene, t.x + (rand(g) - 0.5) * 6, t.y - 12, `${dmg}`, '#ffffff');
    if (t.hp <= 0) killMonster(g, live, t, u, m);
  }
}

function cooldown(m: Adventurer): number {
  return Math.max(0.6, 1.25 - CLASS_INFO[m.cls].spd * 0.05);
}

function damage(attack: number, defense: number, mul: number, r: number): number {
  return Math.max(1, Math.round(attack * mul * (0.85 + r * 0.3) - defense * 0.5));
}

function killMonster(g: Game, live: Live, mon: Monster, killer: Unit, km: Adventurer): void {
  live.monsters = live.monsters.filter((x) => x !== mon);
  g.stats.kills++;
  const e = expOf(g, mon.scene);
  if (e) {
    // 地城：金幣進隊伍的戰利品，經驗全隊都有
    const rogue = e.party.some((id) => member(g, id)?.cls === 'rogue' && !e.dead.includes(id));
    e.gold += mon.gold * (rogue ? 1.25 : 1);
    e.kills++;
    for (const id of e.party) {
      const a = member(g, id);
      const uu = live.units.find((x) => x.id === id && x.scene === mon.scene);
      if (a && uu) giveXp(g, live, mon.scene, a, mon.xp, uu);
    }
    if (mon.boss) e.lines.push(`${label(km)}給了${mon.name}最後一擊！`);
    fx(live, mon.scene, mon.x, mon.y - 12, `+${Math.round(mon.gold)}💰`, '#f0c674');
    // 素材：一般魔物有機率掉，首領多掉兩份
    const table = dungeonDrops(e.dungeon);
    const got: Bag = {};
    const drop = rollDrop(g, table, mon.boss ? 1 : DUNGEON_DROP);
    if (drop) give(got, { [drop]: 1 });
    if (mon.boss) {
      give(got, { [table[Math.floor(rand(g) * table.length)]]: 1 });
      // 第三個地城起，首領必掉魔晶
      give(got, e.dungeon >= 2 ? { crystal: 1 } : { [table[Math.floor(rand(g) * table.length)]]: 1 });
    }
    give(e.items, got);
    if (Object.keys(got).length > 0) fx(live, mon.scene, mon.x, mon.y - 24, bagText(got), '#d8f0ff');
    return;
  }
  // 城外：一半歸領主，一半由出手的人平分
  killer.kills++;
  const helpers = mon.hitBy.map((id) => member(g, id)).filter((m): m is Adventurer => !!m);
  const share = helpers.filter((m) => m.id !== LORD_ID);
  const cut = Math.round(mon.gold * (share.length > 0 ? 0.5 : 1));
  g.gold += cut;
  g.ledger.hunt += cut;
  g.stats.income += cut;
  const each = share.length > 0 ? Math.floor((mon.gold - cut) / share.length) : 0;
  for (const m of share) m.gold += each;
  for (const m of helpers) giveXp(g, live, mon.scene, m, mon.xp, mon);
  fx(live, mon.scene, mon.x, mon.y - 12, `+${cut}💰`, '#f0c674');
  const f = mon.scene.slice(6) as FieldId;
  const drop = rollDrop(g, fieldDrops(f), FIELD_DROP);
  if (drop) {
    give(g.items, { [drop]: 1 });
    fx(live, mon.scene, mon.x, mon.y - 24, `+${MATS[drop].icon}`, '#d8f0ff');
  }
  onFieldKill(g, f);
}

function stepMonsters(g: Game, live: Live, dt: number): void {
  for (const f of FIELD_LIST) {
    live.spawnT[f] -= dt;
    if (live.spawnT[f] <= 0) {
      live.spawnT[f] = 4 + rand(g) * 4;
      if (live.monsters.filter((x) => x.scene === fieldScene(f)).length < maxFieldMonsters(g.day)) spawnFieldMonster(g, live, f);
    }
  }
  for (const mon of live.monsters) {
    mon.cd -= dt;
    const inDungeon = mon.scene.startsWith('dungeon');
    // 找目標：地城裡全場都看得到，戰士與領主比較會被盯上；城外只追附近的
    let target: Unit | undefined;
    let best = inDungeon ? Infinity : 60;
    for (const u of live.units) {
      if (u.scene !== mon.scene || u.downed || u.goal.type === 'toTown') continue;
      let d = dist(u, mon);
      if (inDungeon && (u.cls === 'warrior' || u.cls === 'lord')) d *= 0.6;
      if (d < best) {
        best = d;
        target = u;
      }
    }
    if (!target) {
      if (inDungeon) continue;
      if (dist(mon, { x: mon.tx, y: mon.ty }) < 2) {
        if (rand(g) < dt * 0.4) {
          mon.tx = Math.max(TILE, Math.min((FIELD_W - 1) * TILE, mon.x + (rand(g) - 0.5) * 120));
          mon.ty = Math.max(TILE, Math.min((FIELD_H - 1) * TILE, mon.y + (rand(g) - 0.5) * 80));
        }
      } else moveToward(mon, { x: mon.tx, y: mon.ty }, MON_WALK * dt, mon.scene);
      continue;
    }
    if (dist(target, mon) > MELEE) {
      moveToward(mon, target, MON_CHASE * dt, mon.scene);
      continue;
    }
    if (mon.cd > 0) continue;
    mon.cd = mon.boss ? 1.5 : 1.3;
    mon.swing = live.clock;
    const m = member(g, target.id);
    if (!m) continue;
    if (m.cls === 'rogue' && rand(g) < 0.25) {
      fx(live, mon.scene, target.x, target.y - 14, '閃避', '#ffffff');
      continue;
    }
    const dmg = damage(mon.atk, def(m), 1, rand(g));
    m.hp -= dmg;
    fx(live, mon.scene, target.x, target.y - 14, `-${dmg}`, '#ff8a80');
    if (m.hp > 0) continue;
    target.downed = true;
    target.path = [];
    if (inDungeon) {
      m.hp = 0;
      const e = expOf(g, mon.scene);
      if (e && !e.ko.includes(m.id)) e.ko.push(m.id);
      e?.lines.push(`${mon.name}擊倒了${label(m)}！`);
      fx(live, mon.scene, target.x, target.y - 24, '倒下！', '#ff8a80');
    } else {
      m.hp = 1;
      target.goal = { type: 'idle' };
      fx(live, mon.scene, target.x, target.y - 24, '倒下了！', '#ff8a80');
      addLog(g, `💫 ${label(m)}在${FIELDS[mon.scene.slice(6) as FieldId].name}被${mon.name}打倒，撤回鎮上養傷。`);
    }
  }
}

/** 同一個場景裡互相推開一點，不要疊在一起（城鎮裡不推，免得被擠出路外） */
function separate(live: Live): void {
  const bodies: { o: { x: number; y: number; scene: SceneKey }; fixed: boolean }[] = [];
  for (const u of live.units) if (u.scene !== 'town' && u.goal.type !== 'toTown') bodies.push({ o: u, fixed: u.downed });
  for (const m of live.monsters) bodies.push({ o: m, fixed: false });
  for (let i = 0; i < bodies.length; i++)
    for (let j = i + 1; j < bodies.length; j++) {
      const a = bodies[i];
      const b = bodies[j];
      if (a.o.scene !== b.o.scene) continue;
      const d = dist(a.o, b.o);
      if (d >= 9 || d === 0) continue;
      const push = (9 - d) / 2;
      const nx = (b.o.x - a.o.x) / d;
      const ny = (b.o.y - a.o.y) / d;
      if (!a.fixed) {
        a.o.x -= nx * push;
        a.o.y -= ny * push;
      }
      if (!b.fixed) {
        b.o.x += nx * push;
        b.o.y += ny * push;
      }
    }
}

// ── 遠征 ──
export function travelSeconds(e: Expedition): number {
  return DUNGEONS[e.dungeon].travel;
}

function stepExpedition(g: Game, live: Live, e: Expedition, dt: number): void {
  e.t += dt;
  // 名冊上已經不在的人（解雇、陣亡）從隊伍拿掉
  e.party = e.party.filter((id) => member(g, id));
  if (e.party.length === 0 && e.phase !== 'back') {
    g.expeditions = g.expeditions.filter((x) => x !== e);
    return;
  }
  const scene = dungeonScene(e);
  const d = DUNGEONS[e.dungeon];
  switch (e.phase) {
    case 'gather': {
      const door = center(doorOf(guild(g)));
      const ready = e.party.every((id) => {
        const u = live.units.find((x) => x.id === id);
        return u && u.scene === 'town' && u.goal.type === 'gather' && u.path.length === 0 && dist(u, door) < 40;
      });
      if (ready && e.t > 1) {
        provision(g, e);
        e.phase = 'depart';
        e.t = 0;
        e.lines.push(`隊伍（${e.party.map((id) => label(member(g, id)!)).join('、')}）從公會出發，前往${d.name}。`);
        addLog(g, `⚔️ 隊伍從公會出發，前往${d.name}。`);
        for (const u of live.units) if (e.party.includes(u.id)) u.goal = { type: 'idle' };
      }
      return;
    }
    case 'depart':
      if (e.party.every((id) => e.left.includes(id)) || e.t > 60) {
        e.phase = 'out';
        e.t = 0;
      }
      return;
    case 'out':
      if (e.t >= travelSeconds(e)) {
        e.phase = 'fight';
        e.t = 0;
        e.floor = 1;
        startFloor(g, live, e);
      }
      return;
    case 'back':
      if (e.t >= travelSeconds(e)) finish(g, live, e);
      return;
    case 'fight':
      break;
  }

  // ── 戰鬥中 ──
  const p = live.pause.get(e.id);
  if (p !== undefined) {
    if (p - dt > 0) live.pause.set(e.id, p - dt);
    else {
      live.pause.delete(e.id);
      startFloor(g, live, e);
    }
    return;
  }
  // 重新整理後戰場不見了：重開這一層
  if (!live.units.some((u) => u.scene === scene)) {
    startFloor(g, live, e);
    return;
  }
  const party = live.units.filter((u) => u.scene === scene);
  for (const u of party) {
    const m = member(g, u.id);
    if (m && !u.downed) fight(g, live, u, m, dt);
  }
  const foesLeft = live.monsters.some((m) => m.scene === scene);
  if (!foesLeft) endFloor(g, live, e, false);
  else if (party.every((u) => u.downed)) endFloor(g, live, e, true);
  else if (e.t > FLOOR_TIMEOUT) {
    e.lines.push('戰鬥陷入僵局，隊伍撤退了。');
    e.result = 'retreat';
    toBack(g, live, e);
  }
}

function startFloor(g: Game, live: Live, e: Expedition): void {
  const scene = dungeonScene(e);
  const d = DUNGEONS[e.dungeon];
  live.monsters = live.monsters.filter((m) => m.scene !== scene);
  e.t = 0;
  // 隊員就位（倒下後撐過來的人站起來，帶一點血）
  e.party.forEach((id, i) => {
    const m = member(g, id);
    if (!m) return;
    if (m.hp <= 0) m.hp = Math.max(1, Math.round(maxHp(m) * 0.15));
    let u = live.units.find((x) => x.id === id);
    if (u && u.scene !== scene) {
      live.units = live.units.filter((x) => x !== u);
      u = undefined;
    }
    const pos = { x: (2 + (i % 2)) * TILE, y: (3 + i * 1.3) * TILE };
    if (!u) u = spawn(live, id, m.cls, false, scene, pos);
    u.x = pos.x;
    u.y = pos.y;
    u.downed = false;
    u.goal = { type: 'fight' };
    u.path = [];
    u.cd = 0.5 + i * 0.1;
  });
  const boss = e.floor === d.floors;
  const names: { name: string; boss: boolean }[] = [];
  if (boss) {
    names.push({ name: d.boss, boss: true });
    const n = 1 + Math.floor(rand(g) * 2);
    for (let i = 0; i < n; i++) names.push({ name: d.monsters[Math.floor(rand(g) * d.monsters.length)], boss: false });
  } else {
    const n = 2 + Math.floor(rand(g) * 3);
    for (let i = 0; i < n; i++) names.push({ name: d.monsters[Math.floor(rand(g) * d.monsters.length)], boss: false });
  }
  names.forEach((n, i) => {
    const x = (ARENA_W - 3 - (i % 2) - (n.boss ? 0.5 : 0)) * TILE;
    const y = (2.5 + i * 1.6) * TILE;
    live.monsters.push(makeMonster(live, scene, n.name, d.rank, n.boss, x, y, DUNGEON_HP, DUNGEON_ATK, false));
  });
  const count = new Map<string, number>();
  for (const n of names) count.set(n.name, (count.get(n.name) ?? 0) + 1);
  e.lines.push(`── 第 ${e.floor} 層：${[...count].map(([n, c]) => (c > 1 ? `${n} ×${c}` : n)).join('、')}`);
  live.banner.set(e.id, { text: boss ? `第 ${e.floor} 層・首領 ${d.boss}` : `第 ${e.floor} 層`, t: 0 });
}

function endFloor(g: Game, live: Live, e: Expedition, wiped: boolean): void {
  const scene = dungeonScene(e);
  const d = DUNGEONS[e.dungeon];
  const temple = levelOf(g, 'temple');
  const deathChance = (base: number) => Math.max(0.05, base - 0.07 * temple);
  const units = live.units.filter((u) => u.scene === scene);
  const kill = (m: Adventurer, text: string) => {
    e.dead.push(m.id);
    e.lines.push(text);
    g.dead.push({ name: m.name, cls: m.cls, lv: m.lv, day: g.day, where: d.name });
    g.members = g.members.filter((x) => x !== m);
    live.units = live.units.filter((x) => x.id !== m.id);
    addLog(g, `💀 ${m.name}在${d.name}陣亡了。`);
  };
  if (wiped) {
    e.lines.push('全隊倒下了！');
    for (const u of units) {
      const m = member(g, u.id);
      if (!m) continue;
      if (m.id !== LORD_ID && rand(g) < deathChance(WIPE_DEATH)) kill(m, `💀 ${m.name}沒能回來。`);
      else m.hp = 1;
    }
    e.lines.push('倖存者扛著同伴狼狽撤回，丟下了一半的戰利品。');
    e.gold /= 2;
    e.result = 'wiped';
    toBack(g, live, e);
    return;
  }
  e.lines.push(`勝利（${Math.round(e.t)} 秒）。`);
  e.floorsCleared = e.floor;
  // 每打完一層撿到一份素材，有盜賊時兩份
  const rogue = e.party.some((id) => member(g, id)?.cls === 'rogue');
  for (let i = 0; i < (rogue ? 2 : 1); i++) {
    const drop = rollDrop(g, d.drops, 1);
    if (drop) give(e.items, { [drop]: 1 });
  }
  const priestUp = units.some((u) => u.cls === 'priest' && !u.downed);
  for (const u of units) {
    if (!u.downed) continue;
    const m = member(g, u.id);
    if (!m) continue;
    if (m.id !== LORD_ID && rand(g) < deathChance(DOWN_DEATH - (priestUp ? 0.15 : 0))) kill(m, `💀 ${m.name}倒下後再也沒有起來。`);
    else {
      m.hp = 1;
      e.lines.push(`${label(m)}重傷，勉強撐住。`);
    }
  }
  if (e.floor === d.floors) {
    e.lines.push(`🏆 打倒了${d.boss}，攻破${d.name}！`);
    e.result = 'cleared';
    toBack(g, live, e);
    return;
  }
  // 撤退判斷：有人重傷（又沒藥）或全隊血量不到四成
  const alive = e.party.map((id) => member(g, id)).filter((m): m is Adventurer => !!m);
  const ratio = alive.reduce((s, m) => s + Math.max(0, m.hp), 0) / alive.reduce((s, m) => s + maxHp(m), 0);
  const critical = alive.some((m) => m.hp / maxHp(m) < 0.2 && (e.potions[m.id] ?? 0) === 0);
  if (alive.length === 0 || ratio < 0.4 || critical) {
    e.lines.push('隊伍判斷無法再深入，帶著戰利品撤退。');
    e.result = 'retreat';
    toBack(g, live, e);
    return;
  }
  e.floor++;
  live.pause.set(e.id, FLOOR_PAUSE);
  live.banner.set(e.id, { text: '前進下一層……', t: 0 });
}

function toBack(g: Game, live: Live, e: Expedition): void {
  const scene = dungeonScene(e);
  live.units = live.units.filter((u) => u.scene !== scene);
  live.monsters = live.monsters.filter((m) => m.scene !== scene);
  live.pause.delete(e.id);
  live.banner.delete(e.id);
  e.phase = 'back';
  e.t = 0;
}

/** 回到城門：分戰利品、聲望、戰報 */
function finish(g: Game, live: Live, e: Expedition): void {
  const d = DUNGEONS[e.dungeon];
  g.expeditions = g.expeditions.filter((x) => x !== e);
  live.wasAway = new Set([...live.wasAway, ...e.party]);
  const gold = Math.round(e.gold);
  const lordGold = Math.round(gold * GUILD_CUT);
  const survivors = e.party.map((id) => member(g, id)).filter((m): m is Adventurer => !!m && m.id !== LORD_ID);
  const each = survivors.length > 0 ? Math.floor((gold - lordGold) / survivors.length) : 0;
  for (const m of survivors) m.gold += each;
  g.gold += lordGold;
  give(g.items, e.items);
  g.stats.income += lordGold;
  const extra: string[] = [`戰利品：金幣 ${gold}（公會抽成 ${lordGold}）${bagText(e.items) ? `、素材 ${bagText(e.items)}` : ''}。`];
  if (e.party.includes(LORD_ID) && e.ko.includes(LORD_ID)) {
    g.lordOutUntil = g.day + LORD_KO_DAYS - 1;
    extra.push(`領主在地城中倒下，需要休養 ${LORD_KO_DAYS} 天。`);
  }
  let fame = 0;
  if (e.result === 'cleared') {
    onDungeonClear(g, e.dungeon);
    fame = e.dungeon === g.cleared ? firstClearFame(e.dungeon) : 2 + e.dungeon;
    if (e.dungeon === g.cleared) {
      g.cleared++;
      if (e.dungeon + 1 < DUNGEONS.length) extra.push(`🗺️ 新的地城開放了：${DUNGEONS[e.dungeon + 1].name}。`);
    }
  } else if (e.floorsCleared > 0) fame = 1;
  g.fame += fame;
  if (fame > 0) extra.push(`聲望 +${fame}。`);
  const deaths = e.dead.length;
  const title = e.result === 'cleared' ? `攻破${d.name}` : e.result === 'wiped' ? `${d.name}：全隊潰敗` : `${d.name}：中途撤退`;
  g.reports.unshift({ day: g.day, title, lines: [...e.lines, ...extra], good: e.result === 'cleared' && deaths === 0 });
  g.reports = g.reports.slice(0, 30);
  g.unread++;
  addLog(
    g,
    `⚔️ 遠征隊從${d.name}回來了：${e.result === 'cleared' ? '攻破！' : e.result === 'wiped' ? '全隊潰敗。' : `打到第 ${e.floorsCleared} 層。`}${deaths > 0 ? `陣亡 ${deaths} 人。` : ''}`,
  );
  if (e.result === 'cleared' && e.dungeon === DUNGEONS.length - 1 && !g.over) {
    g.over = { won: true, day: g.day };
    addLog(g, '🎉 深淵之主倒下了，邊境迎來了和平！');
  }
}

// ── 主迴圈 ──
/** 推進 dt 秒（應傳入 STEP）。回傳這一步是否換了一天 */
export function step(g: Game, live: Live, dt: number): boolean {
  if (g.over) return false;
  live.clock += dt;
  sync(g, live);

  // 鎮上的被動回血：基本＋神殿；領主休息時更多
  const temple = levelOf(g, 'temple');
  const rest = lordAvailable(g) && g.lordAction === 'rest';
  for (const m of g.members) {
    if (!belongsInTown(g, m.id)) continue;
    const u = live.units.find((x) => x.id === m.id);
    if (u && u.scene !== 'town') continue;
    const perDay = BASE_HEAL + 0.1 * temple + (m.id === LORD_ID && rest ? 0.3 : 0);
    m.hp = Math.min(maxHp(m), m.hp + (maxHp(m) * perDay * dt) / DAY_SECONDS);
  }

  stepMonsters(g, live, dt);
  stepCraft(g, dt);
  for (const e of [...g.expeditions]) stepExpedition(g, live, e, dt);
  live.units = live.units.filter((u) => {
    if (u.scene === 'town') return stepTownUnit(g, live, u, dt);
    if (u.scene.startsWith('field')) return stepFieldUnit(g, live, u, dt);
    return true; // 地城裡的人由 stepExpedition 處理
  });
  separate(live);
  for (const f of live.fx) f.t += dt;
  live.fx = live.fx.filter((f) => f.t < 1.2);
  for (const b of live.banner.values()) b.t += dt;

  g.time += dt;
  if (g.time >= DAY_SECONDS - 1e-9) {
    g.time = 0;
    endDay(g);
    return true;
  }
  return false;
}

/** 測試與機器人用：直接跑完今天剩下的時間 */
export function runDay(g: Game, live: Live): void {
  const day = g.day;
  while (!g.over && g.day === day) step(g, live, STEP);
}
