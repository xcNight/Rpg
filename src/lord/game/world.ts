// 世界的幾何：城鎮地圖、建築形狀與放置規則、通往練怪區與地城的小路、尋路。
import { BUILDING_INFO, BuildingId, FieldId, FIELDS } from './data';

export const TILE = 16;

// ── 城鎮地圖 ──
export const TOWN_W = 30;
export const TOWN_H = 22;
/** 可以蓋建築與鋪路的範圍（含） */
export const TOWN = { x0: 5, y0: 3, x1: 24, y1: 18 };

export interface Tile {
  x: number;
  y: number;
}

/** 城鎮的出口：地圖邊緣的那一格 */
export type ExitId = 'gate' | 'east' | 'north' | 'west';
export const EXITS: Record<ExitId, { edge: Tile; path: Tile[] }> = {
  // 南門：通往地城
  gate: { edge: { x: 15, y: TOWN_H - 1 }, path: line({ x: 15, y: TOWN.y1 + 1 }, { x: 15, y: TOWN_H - 1 }) },
  east: { edge: { x: TOWN_W - 1, y: 11 }, path: line({ x: TOWN.x1 + 1, y: 11 }, { x: TOWN_W - 1, y: 11 }) },
  north: { edge: { x: 11, y: 0 }, path: line({ x: 11, y: 0 }, { x: 11, y: TOWN.y0 - 1 }) },
  west: { edge: { x: 0, y: 12 }, path: line({ x: 0, y: 12 }, { x: TOWN.x0 - 1, y: 12 }) },
};
export function fieldExit(f: FieldId): ExitId {
  return FIELDS[f].exit;
}

function line(a: Tile, b: Tile): Tile[] {
  const out: Tile[] = [];
  for (let y = Math.min(a.y, b.y); y <= Math.max(a.y, b.y); y++) for (let x = Math.min(a.x, b.x); x <= Math.max(a.x, b.x); x++) out.push({ x, y });
  return out;
}

export function inTown(x: number, y: number): boolean {
  return x >= TOWN.x0 && x <= TOWN.x1 && y >= TOWN.y0 && y <= TOWN.y1;
}
export function isExitPath(x: number, y: number): boolean {
  return Object.values(EXITS).some((e) => e.path.some((t) => t.x === x && t.y === y));
}
export const tileIndex = (x: number, y: number) => y * TOWN_W + x;

/** 開局的道路：連接四個出口的十字大街 */
export function startingRoads(): number[] {
  const out: number[] = [];
  for (let x = TOWN.x0; x <= TOWN.x1; x++) out.push(tileIndex(x, 11));
  for (let y = TOWN.y0; y <= TOWN.y1; y++) out.push(tileIndex(15, y));
  for (let y = 11; y <= 12; y++) out.push(tileIndex(TOWN.x0, y));
  for (let y = TOWN.y0; y <= 11; y++) out.push(tileIndex(11, y));
  return [...new Set(out)].sort((a, b) => a - b);
}

// ── 建築形狀 ──
export interface Footprint {
  cells: Tile[];
  door: Tile;
  w: number;
  h: number;
}
const shapeCache = new Map<BuildingId, Footprint>();
export function shapeOf(id: BuildingId): Footprint {
  let f = shapeCache.get(id);
  if (!f) {
    const rows = BUILDING_INFO[id].shape;
    const cells: Tile[] = [];
    let door: Tile = { x: 0, y: rows.length };
    rows.forEach((row, y) =>
      [...row].forEach((c, x) => {
        if (c === '#') cells.push({ x, y });
        if (c === 'D') door = { x, y };
      }),
    );
    f = { cells, door, w: Math.max(...cells.map((c) => c.x)) + 1, h: Math.max(...cells.map((c) => c.y)) + 1 };
    shapeCache.set(id, f);
  }
  return f;
}

/** 放在 (x, y)（左上角）時佔的格子與門口 */
export function placedCells(id: BuildingId, x: number, y: number): { cells: Tile[]; door: Tile } {
  const s = shapeOf(id);
  return { cells: s.cells.map((c) => ({ x: x + c.x, y: y + c.y })), door: { x: x + s.door.x, y: y + s.door.y } };
}

export interface Placed {
  uid: number;
  id: BuildingId;
  x: number;
  y: number;
  lv: number;
  /** 還要幾天才蓋好（升級中也算）；0 代表可以使用 */
  building: number;
}

export function doorOf(b: Placed): Tile {
  return placedCells(b.id, b.x, b.y).door;
}

/** 每一格被哪棟建築佔（uid），0 是空地 */
export function occupancy(buildings: Placed[]): Int32Array {
  const occ = new Int32Array(TOWN_W * TOWN_H);
  for (const b of buildings) for (const c of placedCells(b.id, b.x, b.y).cells) occ[tileIndex(c.x, c.y)] = b.uid;
  return occ;
}

/** 能不能放：null 代表可以，否則是原因 */
export function whyNotPlace(buildings: Placed[], id: BuildingId, x: number, y: number): string | null {
  const { cells, door } = placedCells(id, x, y);
  if (cells.some((c) => !inTown(c.x, c.y))) return '超出城鎮範圍';
  if (!inTown(door.x, door.y) && !isExitPath(door.x, door.y)) return '門口在城外';
  const occ = occupancy(buildings);
  if (cells.some((c) => occ[tileIndex(c.x, c.y)] !== 0)) return '和其他建築重疊';
  if (occ[tileIndex(door.x, door.y)] !== 0) return '門口被擋住了';
  // 不能擋住別人的門口
  const mine = new Set(cells.map((c) => tileIndex(c.x, c.y)));
  for (const b of buildings) {
    const d = doorOf(b);
    if (mine.has(tileIndex(d.x, d.y))) return '會擋住其他建築的門口';
  }
  return null;
}

// ── 尋路（Dijkstra：路上比草地快，所以會偏好走路） ──
export const ROAD_COST_WALK = 1;
export const GRASS_COST_WALK = 1.7;

export interface WalkGrid {
  w: number;
  h: number;
  /** 0 不能走，其餘是移動成本 */
  cost: Float32Array;
}

export function townGrid(buildings: Placed[], roads: number[]): WalkGrid {
  const cost = new Float32Array(TOWN_W * TOWN_H);
  const occ = occupancy(buildings);
  const road = new Set(roads);
  for (let y = 0; y < TOWN_H; y++)
    for (let x = 0; x < TOWN_W; x++) {
      const i = tileIndex(x, y);
      if (isExitPath(x, y)) cost[i] = ROAD_COST_WALK;
      else if (inTown(x, y) && occ[i] === 0) cost[i] = road.has(i) ? ROAD_COST_WALK : GRASS_COST_WALK;
    }
  return { w: TOWN_W, h: TOWN_H, cost };
}

/** 全部可以走、成本 1 的開闊場地（練怪區、地城） */
export function openGrid(w: number, h: number): WalkGrid {
  return { w, h, cost: new Float32Array(w * h).fill(1) };
}

export function findPath(grid: WalkGrid, from: Tile, to: Tile): Tile[] {
  const { w, h, cost } = grid;
  const n = w * h;
  const clamp = (t: Tile) => ({ x: Math.max(0, Math.min(w - 1, t.x)), y: Math.max(0, Math.min(h - 1, t.y)) });
  const a = clamp(from);
  const b = clamp(to);
  const start = a.y * w + a.x;
  const goal = b.y * w + b.x;
  if (start === goal) return [];
  const dist = new Float32Array(n).fill(Infinity);
  const prev = new Int32Array(n).fill(-1);
  dist[start] = 0;
  // 二元堆積
  const heap: number[] = [start];
  const key = (i: number) => dist[i];
  const push = (i: number) => {
    heap.push(i);
    let c = heap.length - 1;
    while (c > 0) {
      const p = (c - 1) >> 1;
      if (key(heap[p]) <= key(heap[c])) break;
      [heap[p], heap[c]] = [heap[c], heap[p]];
      c = p;
    }
  };
  const pop = () => {
    const top = heap[0];
    const last = heap.pop()!;
    if (heap.length > 0) {
      heap[0] = last;
      let c = 0;
      for (;;) {
        const l = 2 * c + 1;
        const r = l + 1;
        let m = c;
        if (l < heap.length && key(heap[l]) < key(heap[m])) m = l;
        if (r < heap.length && key(heap[r]) < key(heap[m])) m = r;
        if (m === c) break;
        [heap[m], heap[c]] = [heap[c], heap[m]];
        c = m;
      }
    }
    return top;
  };
  const seen = new Uint8Array(n);
  while (heap.length > 0) {
    const cur = pop();
    if (seen[cur]) continue;
    seen[cur] = 1;
    if (cur === goal) break;
    const cx = cur % w;
    const cy = (cur - cx) / w;
    for (let k = 0; k < 4; k++) {
      const nx = cx + (k === 0 ? 1 : k === 1 ? -1 : 0);
      const ny = cy + (k === 2 ? 1 : k === 3 ? -1 : 0);
      if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
      const ni = ny * w + nx;
      // 目的地就算不能走（例如站在建築邊）也允許抵達
      const c = cost[ni] || (ni === goal ? 1 : 0);
      if (c === 0 || seen[ni]) continue;
      const d = dist[cur] + c;
      if (d < dist[ni]) {
        dist[ni] = d;
        prev[ni] = cur;
        push(ni);
      }
    }
  }
  if (prev[goal] === -1) return [];
  const path: Tile[] = [];
  for (let c = goal; c !== start; c = prev[c]) path.push({ x: c % w, y: Math.floor(c / w) });
  return path.reverse();
}

// ── 練怪區與地城的場地 ──
export const FIELD_W = 26;
export const FIELD_H = 16;
/** 練怪區的入口：在靠城鎮那一側的邊緣 */
export function fieldEntrance(f: FieldId): Tile {
  const exit = FIELDS[f].exit;
  if (exit === 'east') return { x: 0, y: 8 };
  if (exit === 'west') return { x: FIELD_W - 1, y: 8 };
  return { x: 13, y: FIELD_H - 1 };
}
export const ARENA_W = 18;
export const ARENA_H = 10;
