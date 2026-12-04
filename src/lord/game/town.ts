// 即時城鎮：冒險者在地圖上走動、進出店家消費、到城外打野怪。
// 以固定時間步長推進（step），一天 DAY_SECONDS 秒，時間到就呼叫 endDay。
// 位置、魔物、飄字等「畫面上的東西」放在 Live 裡，不存檔；會影響遊戲的結果（金錢、經驗、血量）直接寫進 Game。
import { BuildingId, CLASS_INFO, ClassId, DUNGEONS, GEAR_MAX, gearCap, gearPrice, GRID_H, GRID_W, monsterStats } from './data';
import { BASE_HEAL, endDay } from './day';
import {
  addLog,
  Adventurer,
  atk,
  awayIds,
  def,
  Game,
  gainXp,
  levelOf,
  LORD_ID,
  lordAvailable,
  maxHp,
  rand,
} from './state';

export const DAY_SECONDS = 24;
export const STEP = 0.1;
export const TILE = 16;
export const MAP_W = 27;
export const MAP_H = 22;
/** 城鎮範圍（含），外面一圈是荒野 */
export const TOWN = { x0: 4, y0: 3, x1: 22, y1: 18 };
/** 城門：通往地城的路，從城鎮下緣走到地圖邊 */
export const GATE = { x: 13, y: MAP_H - 1 };

const WALK = 56; // 像素／秒
const MON_WALK = 18;
const MON_CHASE = 34;
const REACH = 13; // 近戰距離（像素）

export interface Tile {
  x: number;
  y: number;
}

export type Goal =
  | { type: 'idle' }
  | { type: 'wander' }
  | { type: 'visit'; cell: number }
  | { type: 'inside'; cell: number; t: number }
  | { type: 'hunt'; mon: number }
  | { type: 'leave' };

export interface Unit {
  id: number;
  cls: ClassId;
  visitor: boolean;
  x: number;
  y: number;
  path: Tile[];
  goal: Goal;
  /** 發呆的剩餘秒數 */
  wait: number;
  cd: number;
  /** 在野外倒下：走回鎮上養傷，不能戰鬥 */
  downed: boolean;
  /** 最近一次攻擊的時間，用來畫揮擊動作 */
  swing: number;
  face: number;
}

export interface Monster {
  id: number;
  name: string;
  rank: number;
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
  spawnT: number;
  /** 上一步時在外遠征的人：回來時從城門走進來 */
  wasAway: Set<number>;
  clock: number;
}

export function makeLive(g: Game): Live {
  return { units: [], monsters: [], fx: [], nextMon: 1, spawnT: 2, wasAway: awayIds(g), clock: 0 };
}

// ── 地圖 ──
export function plotRect(cell: number): { x: number; y: number; w: number; h: number } {
  const cx = cell % GRID_W;
  const cy = Math.floor(cell / GRID_W);
  return { x: TOWN.x0 + 1 + cx * 3, y: TOWN.y0 + 1 + cy * 3, w: 2, h: 2 };
}
/** 建築的門口（正下方的路） */
export function doorOf(cell: number): Tile {
  const r = plotRect(cell);
  return { x: r.x, y: r.y + 2 };
}
export function plotAt(tx: number, ty: number): number {
  for (let cell = 0; cell < GRID_W * GRID_H; cell++) {
    const r = plotRect(cell);
    if (tx >= r.x && tx < r.x + r.w && ty >= r.y && ty < r.y + r.h) return cell;
  }
  return -1;
}
export function inTownArea(tx: number, ty: number): boolean {
  return tx >= TOWN.x0 && tx <= TOWN.x1 && ty >= TOWN.y0 && ty <= TOWN.y1;
}
export function isRoad(tx: number, ty: number): boolean {
  if (inTownArea(tx, ty)) return (tx - TOWN.x0) % 3 === 0 || (ty - TOWN.y0) % 3 === 0;
  return tx === GATE.x && ty > TOWN.y1;
}

function blockedMap(g: Game): Uint8Array {
  const b = new Uint8Array(MAP_W * MAP_H);
  g.grid.forEach((bd, cell) => {
    if (!bd) return;
    const r = plotRect(cell);
    for (let y = r.y; y < r.y + r.h; y++) for (let x = r.x; x < r.x + r.w; x++) b[y * MAP_W + x] = 1;
  });
  return b;
}

/** 4 方向 BFS；起點在建築裡也可以走出來。找不到路就回傳空陣列 */
export function findPath(g: Game, from: Tile, to: Tile): Tile[] {
  const blocked = blockedMap(g);
  const idx = (x: number, y: number) => y * MAP_W + x;
  const prev = new Int32Array(MAP_W * MAP_H).fill(-1);
  const start = idx(from.x, from.y);
  const goal = idx(to.x, to.y);
  prev[start] = start;
  const q = [start];
  for (let qi = 0; qi < q.length; qi++) {
    const cur = q[qi];
    if (cur === goal) break;
    const cx = cur % MAP_W;
    const cy = Math.floor(cur / MAP_W);
    for (const [dx, dy] of [
      [1, 0],
      [-1, 0],
      [0, 1],
      [0, -1],
    ]) {
      const nx = cx + dx;
      const ny = cy + dy;
      if (nx < 0 || ny < 0 || nx >= MAP_W || ny >= MAP_H) continue;
      const n = idx(nx, ny);
      if (prev[n] !== -1 || (blocked[n] && n !== goal)) continue;
      prev[n] = cur;
      q.push(n);
    }
  }
  if (prev[goal] === -1) return [];
  const path: Tile[] = [];
  for (let c = goal; c !== start; c = prev[c]) path.push({ x: c % MAP_W, y: Math.floor(c / MAP_W) });
  return path.reverse();
}

const center = (t: Tile) => ({ x: t.x * TILE + TILE / 2, y: t.y * TILE + TILE / 2 });
const tileOf = (x: number, y: number): Tile => ({
  x: Math.max(0, Math.min(MAP_W - 1, Math.floor(x / TILE))),
  y: Math.max(0, Math.min(MAP_H - 1, Math.floor(y / TILE))),
});
const dist = (a: { x: number; y: number }, b: { x: number; y: number }) => Math.hypot(a.x - b.x, a.y - b.y);

function fx(live: Live, x: number, y: number, text: string, color: string): void {
  live.fx.push({ x, y, text, color, t: 0 });
  if (live.fx.length > 40) live.fx.shift();
}

/** 已經蓋好、可以進去的某種建築 */
function findBuilding(g: Game, id: BuildingId): number {
  return g.grid.findIndex((b) => b !== null && b.id === id && (b.building === 0 || b.lv > 1));
}
function guildCell(g: Game): number {
  return g.grid.findIndex((b) => b?.id === 'guild');
}

function walkTo(g: Game, u: Unit, to: Tile): boolean {
  const p = findPath(g, tileOf(u.x, u.y), to);
  u.path = p;
  return p.length > 0 || (tileOf(u.x, u.y).x === to.x && tileOf(u.x, u.y).y === to.y);
}

// ── 同步：讓地圖上的人和名冊一致 ──
function sync(g: Game, live: Live): void {
  const away = awayIds(g);
  const ids = new Set<number>();
  const spawn = (id: number, cls: ClassId, visitor: boolean, atGate: boolean) => {
    const t = atGate ? GATE : doorOf(guildCell(g));
    const c = center(t);
    live.units.push({ id, cls, visitor, x: c.x, y: c.y, path: [], goal: { type: 'idle' }, wait: 0.5, cd: 0, downed: false, swing: -9, face: 1 });
  };
  for (const m of g.members) {
    ids.add(m.id);
    const u = live.units.find((x) => x.id === m.id);
    if (away.has(m.id)) {
      if (u && u.goal.type !== 'leave') leave(g, u);
      continue;
    }
    if (!u) spawn(m.id, m.cls, false, live.wasAway.has(m.id));
    else u.visitor = false;
  }
  for (const v of g.visitors) {
    ids.add(v.id);
    if (!live.units.some((x) => x.id === v.id)) spawn(v.id, v.cls, true, true);
  }
  for (const u of live.units) if (!ids.has(u.id) && u.goal.type !== 'leave') leave(g, u);
  live.wasAway = away;
}

function leave(g: Game, u: Unit): void {
  u.goal = { type: 'leave' };
  u.downed = false;
  walkTo(g, u, GATE);
}

// ── 冒險者的決定 ──
function decide(g: Game, live: Live, u: Unit, m: Adventurer | undefined): void {
  if (!m) {
    // 來訪者：在酒館或公會附近閒晃
    const anchor = doorOf(findBuilding(g, 'tavern') >= 0 ? findBuilding(g, 'tavern') : guildCell(g));
    const t = { x: anchor.x + Math.floor(rand(g) * 5) - 2, y: anchor.y };
    if (isRoad(t.x, t.y)) walkTo(g, u, t);
    u.goal = { type: 'wander' };
    u.wait = 1 + rand(g) * 2;
    return;
  }
  const hpRatio = m.hp / maxHp(m);
  const go = (id: BuildingId) => {
    const cell = id === 'guild' ? guildCell(g) : findBuilding(g, id);
    if (cell < 0) return false;
    u.goal = { type: 'visit', cell };
    return walkTo(g, u, doorOf(cell));
  };
  if (u.downed || hpRatio < 0.45) {
    if (go('inn') || go('guild')) return;
  }
  if (m.id === LORD_ID) {
    decideLord(g, live, u, m);
    return;
  }
  // 錢夠就去買裝備
  for (const k of m.weapon <= m.armor ? (['weapon', 'armor'] as const) : (['armor', 'weapon'] as const)) {
    const shop = levelOf(g, k);
    if (shop > 0 && m[k] < gearCap(shop) && m.gold >= gearPrice(m[k] + 1) && go(k)) return;
  }
  const options: [() => boolean, number][] = [
    [() => hunt(g, live, u, m), hpRatio > 0.65 ? 4 : 0],
    [() => go('tavern'), m.gold > 0 ? 2 : 0],
    [() => go('training'), 2],
    [() => go('temple'), hpRatio < 0.9 ? 1 : 0],
    [() => wander(g, u), 1],
  ];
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
  u.wait = 1;
}

function decideLord(g: Game, live: Live, u: Unit, m: Adventurer): void {
  const act = lordAvailable(g) ? g.lordAction : 'rest';
  const goCell = (cell: number) => {
    if (cell < 0) return false;
    u.goal = { type: 'visit', cell };
    return walkTo(g, u, doorOf(cell));
  };
  if (act === 'train' && hunt(g, live, u, m)) return;
  if (act === 'oversee') {
    const site = g.grid.findIndex((b) => b !== null && b.building > 0);
    if (site >= 0) {
      walkTo(g, u, doorOf(site));
      u.goal = { type: 'wander' };
      u.wait = 3;
      return;
    }
  }
  if (act === 'patrol') {
    const shops = g.grid.map((b, i) => (b && ['tavern', 'inn', 'weapon', 'armor', 'apothecary'].includes(b.id) ? i : -1)).filter((i) => i >= 0);
    if (shops.length > 0) {
      walkTo(g, u, doorOf(shops[Math.floor(rand(g) * shops.length)]));
      u.goal = { type: 'wander' };
      u.wait = 2;
      return;
    }
  }
  if (act === 'recruit' && findBuilding(g, 'tavern') >= 0) {
    walkTo(g, u, doorOf(findBuilding(g, 'tavern')));
    u.goal = { type: 'wander' };
    u.wait = 4;
    return;
  }
  if (goCell(guildCell(g))) return;
  wander(g, u);
}

function wander(g: Game, u: Unit): boolean {
  for (let i = 0; i < 6; i++) {
    const t = { x: TOWN.x0 + Math.floor(rand(g) * (TOWN.x1 - TOWN.x0 + 1)), y: TOWN.y0 + Math.floor(rand(g) * (TOWN.y1 - TOWN.y0 + 1)) };
    if (!isRoad(t.x, t.y)) continue;
    if (walkTo(g, u, t)) {
      u.goal = { type: 'wander' };
      u.wait = 0.5 + rand(g) * 1.5;
      return true;
    }
  }
  return false;
}

function hunt(g: Game, live: Live, u: Unit, m: Adventurer): boolean {
  const ok = live.monsters.filter((x) => x.rank <= m.lv + 1);
  if (ok.length === 0) return false;
  const target = ok.sort((a, b) => dist(a, u) - dist(b, u))[0];
  u.goal = { type: 'hunt', mon: target.id };
  u.path = [];
  return true;
}

// ── 進入建築：真正花錢、補血、練功的地方 ──
const INSIDE: Partial<Record<BuildingId, number>> = { tavern: 3, inn: 5, weapon: 2, armor: 2, training: 6, temple: 4, guild: 4 };

function enter(g: Game, live: Live, u: Unit, m: Adventurer, cell: number): void {
  const b = g.grid[cell];
  if (!b) {
    u.goal = { type: 'idle' };
    return;
  }
  const lv = b.building > 0 ? b.lv - 1 : b.lv;
  if (lv <= 0) {
    u.goal = { type: 'idle' };
    return;
  }
  u.goal = { type: 'inside', cell, t: INSIDE[b.id] ?? 3 };
  const door = center(doorOf(cell));
  const patrol = lordAvailable(g) && g.lordAction === 'patrol' ? 1.5 : 1;
  const earn = (amount: number) => {
    const pay = Math.min(m.gold, amount);
    if (pay <= 0) return;
    m.gold -= pay;
    const got = Math.round(pay * patrol);
    g.gold += got;
    g.ledger.shop += got;
    g.stats.income += got;
    fx(live, door.x, door.y - 18, `+${got}💰`, '#f0c674');
  };
  if (m.id === LORD_ID) {
    if (b.id === 'guild') m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * 0.05);
    return;
  }
  switch (b.id) {
    case 'tavern':
      earn(2 * lv);
      break;
    case 'inn':
      m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * (0.15 + 0.1 * lv));
      earn(3 * lv);
      break;
    case 'weapon':
    case 'armor': {
      const k = b.id;
      if (m[k] < Math.min(GEAR_MAX, gearCap(lv)) && m.gold >= gearPrice(m[k] + 1)) {
        const p = gearPrice(m[k] + 1);
        m.gold -= p;
        m[k]++;
        g.gold += p;
        g.ledger.shop += p;
        g.stats.income += p;
        fx(live, door.x, door.y - 18, `+${p}💰`, '#f0c674');
        addLog(g, `🛒 ${m.name}買了 +${m[k]} 的${k === 'weapon' ? '武器' : '防具'}。`);
      }
      break;
    }
    case 'training':
      xp(g, live, m, 4 * lv, door);
      break;
    case 'guild':
      m.hp = Math.min(maxHp(m), m.hp + maxHp(m) * 0.05);
      break;
  }
}

function xp(g: Game, live: Live, m: Adventurer, amount: number, at: { x: number; y: number }): void {
  const ups = gainXp(m, amount);
  if (ups > 0) {
    fx(live, at.x, at.y - 24, 'LEVEL UP!', '#8fd3ff');
    addLog(g, `⬆️ ${m.id === LORD_ID ? '領主' : m.name}升到 ${m.lv} 級。`);
  }
}

// ── 野外魔物 ──
export function fieldRank(day: number): number {
  return Math.max(1, Math.min(12, 1 + Math.floor((day - 1) / 10)));
}

function randomWild(g: Game): Tile {
  for (;;) {
    const t = { x: Math.floor(rand(g) * MAP_W), y: Math.floor(rand(g) * MAP_H) };
    if (!inTownArea(t.x, t.y) && !(t.x === GATE.x && t.y > TOWN.y1)) return t;
  }
}

function spawnMonster(g: Game, live: Live): void {
  const rank = fieldRank(g.day);
  let d = 0;
  for (let i = 0; i < DUNGEONS.length; i++) if (DUNGEONS[i].rank <= rank) d = i;
  const names = DUNGEONS[d].monsters;
  const s = monsterStats(rank, names[Math.floor(rand(g) * names.length)], false);
  const t = center(randomWild(g));
  live.monsters.push({
    id: live.nextMon++,
    name: s.name,
    rank,
    x: t.x,
    y: t.y,
    // 野怪比地城裡的弱一些
    hp: Math.round(s.hp * 0.8),
    maxHp: Math.round(s.hp * 0.8),
    atk: s.atk * 0.8,
    def: s.def,
    xp: Math.round(s.xp * 0.7),
    gold: Math.round(s.gold * 0.6),
    cd: 1,
    tx: t.x,
    ty: t.y,
    hitBy: [],
    swing: -9,
  });
}

export function maxMonsters(day: number): number {
  return Math.min(7, 2 + Math.floor(day / 20));
}

function damage(attack: number, defense: number, mul: number, r: number): number {
  return Math.max(1, Math.round(attack * mul * (0.85 + r * 0.3) - defense * 0.5));
}

function stepMonsters(g: Game, live: Live, dt: number): void {
  live.spawnT -= dt;
  if (live.spawnT <= 0) {
    live.spawnT = 5 + rand(g) * 4;
    if (live.monsters.length < maxMonsters(g.day)) spawnMonster(g, live);
  }
  for (const mon of live.monsters) {
    mon.cd -= dt;
    // 附近有冒險者在野外就追過去打，否則四處晃
    let target: Unit | undefined;
    let best = 48;
    for (const u of live.units) {
      if (u.visitor || u.downed || u.goal.type === 'inside' || u.goal.type === 'leave') continue;
      const t = tileOf(u.x, u.y);
      if (inTownArea(t.x, t.y) && !(u.goal.type === 'hunt' && u.goal.mon === mon.id)) continue;
      const d = dist(u, mon);
      if (d < best) {
        best = d;
        target = u;
      }
    }
    if (target) {
      if (best > REACH) moveToward(mon, target, MON_CHASE * dt, true);
      else if (mon.cd <= 0) {
        mon.cd = 1.3;
        mon.swing = live.clock;
        const m = g.members.find((x) => x.id === target!.id);
        if (!m) continue;
        if (m.cls === 'rogue' && rand(g) < 0.25) {
          fx(live, target.x, target.y - 14, '閃避', '#ffffff');
          continue;
        }
        const dmg = damage(mon.atk, def(m), 1, rand(g));
        m.hp -= dmg;
        fx(live, target.x, target.y - 14, `-${dmg}`, '#ff8a80');
        if (m.hp <= 0) {
          m.hp = 1;
          target.downed = true;
          target.goal = { type: 'idle' };
          target.wait = 1.5;
          fx(live, target.x, target.y - 22, '倒下了！', '#ff8a80');
          addLog(g, `💫 ${m.id === LORD_ID ? '領主' : m.name}在城外被${mon.name}打倒，撤回鎮上養傷。`);
        }
      }
    } else {
      if (dist(mon, { x: mon.tx, y: mon.ty }) < 2) {
        if (rand(g) < dt * 0.5) {
          const t = center(randomWild(g));
          // 只在附近晃
          if (dist(t, mon) < 80) {
            mon.tx = t.x;
            mon.ty = t.y;
          }
        }
      } else moveToward(mon, { x: mon.tx, y: mon.ty }, MON_WALK * dt, true);
    }
  }
}

function moveToward(o: { x: number; y: number }, to: { x: number; y: number }, step: number, stayWild: boolean): void {
  const d = dist(o, to);
  if (d < 0.01) return;
  const k = Math.min(1, step / d);
  const nx = o.x + (to.x - o.x) * k;
  const ny = o.y + (to.y - o.y) * k;
  if (stayWild) {
    const t = tileOf(nx, ny);
    if (inTownArea(t.x, t.y)) return;
  }
  o.x = nx;
  o.y = ny;
}

function killMonster(g: Game, live: Live, mon: Monster): void {
  live.monsters = live.monsters.filter((x) => x !== mon);
  g.stats.kills++;
  const helpers = mon.hitBy.map((id) => g.members.find((m) => m.id === id)).filter((m): m is Adventurer => !!m);
  const share = helpers.filter((m) => m.id !== LORD_ID);
  const cut = Math.round(mon.gold * (share.length > 0 ? 0.5 : 1));
  g.gold += cut;
  g.ledger.hunt += cut;
  g.stats.income += cut;
  const each = share.length > 0 ? Math.floor((mon.gold - cut) / share.length) : 0;
  for (const m of share) m.gold += each;
  for (const m of helpers) xp(g, live, m, mon.xp, mon);
  fx(live, mon.x, mon.y - 12, `+${cut}💰`, '#f0c674');
}

// ── 冒險者的移動與戰鬥 ──
function stepUnit(g: Game, live: Live, u: Unit, dt: number): boolean {
  const m = g.members.find((x) => x.id === u.id);
  u.cd -= dt;

  if (u.goal.type === 'inside') {
    u.goal.t -= dt;
    if (u.goal.t <= 0) {
      const door = center(doorOf(u.goal.cell));
      u.x = door.x;
      u.y = door.y;
      u.goal = { type: 'idle' };
      u.wait = 0.3;
      if (m && m.hp >= maxHp(m) * 0.6) u.downed = false;
    }
    return true;
  }

  if (u.goal.type === 'hunt') {
    const goal = u.goal;
    const mon = live.monsters.find((x) => x.id === goal.mon);
    if (!m || !mon || u.downed || m.hp < maxHp(m) * 0.3) {
      u.goal = { type: 'idle' };
      u.path = [];
      return true;
    }
    const d = dist(u, mon);
    const range = m.cls === 'archer' ? 48 : m.cls === 'mage' ? 36 : m.cls === 'priest' ? 30 : REACH;
    if (d > range) {
      // 先走路出城，到了荒野再直線追
      const here = tileOf(u.x, u.y);
      if (inTownArea(here.x, here.y) || u.path.length > 0) {
        if (u.path.length === 0) walkTo(g, u, tileOf(mon.x, mon.y));
        followPath(u, WALK * dt);
        if (u.path.length > 0 && rand(g) < dt) walkTo(g, u, tileOf(mon.x, mon.y));
      } else moveToward(u, mon, WALK * dt, false);
      u.face = mon.x >= u.x ? 1 : -1;
      return true;
    }
    u.path = [];
    u.face = mon.x >= u.x ? 1 : -1;
    if (u.cd > 0) return true;
    u.cd = Math.max(0.6, 1.25 - CLASS_INFO[m.cls].spd * 0.05);
    u.swing = live.clock;
    const allyHurt =
      m.cls === 'priest'
        ? live.units
            .map((x) => ({ x, a: g.members.find((mm) => mm.id === x.id) }))
            .filter((o) => o.a && o.x.goal.type !== 'inside' && dist(o.x, u) < 60 && o.a.hp < maxHp(o.a) * 0.6)
            .sort((p, q) => p.a!.hp / maxHp(p.a!) - q.a!.hp / maxHp(q.a!))[0]
        : undefined;
    if (allyHurt && allyHurt.a) {
      const heal = Math.round(12 + atk(m) * 1.6);
      allyHurt.a.hp = Math.min(maxHp(allyHurt.a), allyHurt.a.hp + heal);
      fx(live, allyHurt.x.x, allyHurt.x.y - 14, `+${heal}`, '#7fd99a');
      return true;
    }
    const targets = m.cls === 'mage' ? live.monsters.filter((x) => dist(x, mon) < 28) : [mon];
    for (const t of targets) {
      const dmg = damage(atk(m) * (live.units.some((x) => x.id === LORD_ID && dist(x, u) < 64 && x.goal.type !== 'inside') ? 1.1 : 1), t.def, m.cls === 'mage' ? 0.6 : 1, rand(g));
      t.hp -= dmg;
      if (!t.hitBy.includes(m.id)) t.hitBy.push(m.id);
      fx(live, t.x + (rand(g) - 0.5) * 6, t.y - 12, `${dmg}`, '#ffffff');
      if (t.hp <= 0) killMonster(g, live, t);
    }
    return true;
  }

  if (u.path.length > 0) {
    followPath(u, (u.downed ? 0.5 : 1) * WALK * dt);
    return true;
  }
  // 抵達目的地
  if (u.goal.type === 'leave') return false;
  if (u.goal.type === 'visit' && m) {
    const door = doorOf(u.goal.cell);
    const here = tileOf(u.x, u.y);
    if (here.x === door.x && here.y === door.y) enter(g, live, u, m, u.goal.cell);
    else u.goal = { type: 'idle' };
    return true;
  }
  if (u.wait > 0) {
    u.wait -= dt;
    return true;
  }
  decide(g, live, u, m);
  return true;
}

function followPath(u: Unit, step: number): void {
  while (step > 0 && u.path.length > 0) {
    const c = center(u.path[0]);
    const d = dist(u, c);
    if (d <= step) {
      u.x = c.x;
      u.y = c.y;
      step -= d;
      u.path.shift();
    } else {
      u.face = c.x > u.x + 0.1 ? 1 : c.x < u.x - 0.1 ? -1 : u.face;
      u.x += ((c.x - u.x) / d) * step;
      u.y += ((c.y - u.y) / d) * step;
      step = 0;
    }
  }
}

/** 推進 dt 秒（應傳入 STEP）。回傳這一步是否換了一天 */
export function step(g: Game, live: Live, dt: number): boolean {
  if (g.over) return false;
  live.clock += dt;
  sync(g, live);

  // 鎮上的被動回血：基本＋神殿；領主休息時更多
  const away = awayIds(g);
  const temple = levelOf(g, 'temple');
  const rest = lordAvailable(g) && g.lordAction === 'rest';
  for (const m of g.members) {
    if (away.has(m.id)) continue;
    const perDay = BASE_HEAL + 0.1 * temple + (m.id === LORD_ID && rest ? 0.3 : 0);
    m.hp = Math.min(maxHp(m), m.hp + (maxHp(m) * perDay * dt) / DAY_SECONDS);
  }

  stepMonsters(g, live, dt);
  live.units = live.units.filter((u) => stepUnit(g, live, u, dt));
  for (const f of live.fx) f.t += dt;
  live.fx = live.fx.filter((f) => f.t < 1.2);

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
