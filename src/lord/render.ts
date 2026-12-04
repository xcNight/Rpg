// 《邊境領主》的繪製：城鎮、練怪區、地城戰場、行軍畫面。只讀取狀態，不改任何東西。
// 全部用程式畫（不需要圖檔）。世界座標以像素為單位（一格 TILE），由鏡頭決定縮放與位置。
import { BUILDING_INFO, BuildingId, ClassId, DUNGEONS, FIELD_LIST, FieldId, FIELDS, ITEM_LIST, MONSTER_SLUG, RECIPES } from './game/data';
import { Game, maxHp } from './game/state';
import { art, artVersion, drawAnchored, drawFrame, drawTile, frames, unitArtBase, variant } from './art';
import { DAY_SECONDS, dungeonScene, Live, SceneKey, travelSeconds } from './game/sim';
import {
  ARENA_H,
  ARENA_W,
  EXITS,
  FIELD_H,
  FIELD_W,
  fieldEntrance,
  inTown,
  isExitPath,
  Placed,
  placedCells,
  shapeOf,
  TILE,
  Tile,
  tileIndex,
  TOWN_H,
  TOWN_W,
} from './game/world';

/** 城鎮出口路牌的位置（給點擊判斷用） */
export const SIGN_AT: Record<'east' | 'north' | 'west', Tile> = { east: { x: 27, y: 10 }, north: { x: 12, y: 1 }, west: { x: 2, y: 11 } };

export interface Camera {
  x: number;
  y: number;
  zoom: number;
}

export interface Ghost {
  id: BuildingId;
  x: number;
  y: number;
  ok: boolean;
}

export interface DrawOpts {
  scene: SceneKey;
  cam: Camera;
  /** 畫布的 CSS 像素大小 */
  w: number;
  h: number;
  dpr: number;
  selected: number | null;
  hoverUid: number;
  ghost: Ghost | null;
  roadMode: boolean;
  hoverTile: Tile | null;
  /** 小視窗：不畫名字，字小一點 */
  mini: boolean;
}

export function sceneSize(scene: SceneKey): { w: number; h: number } {
  if (scene === 'town') return { w: TOWN_W * TILE, h: TOWN_H * TILE };
  if (scene.startsWith('field')) return { w: FIELD_W * TILE, h: FIELD_H * TILE };
  return { w: ARENA_W * TILE, h: ARENA_H * TILE };
}

function hash(x: number, y: number, k = 0): number {
  let h = (x * 374761393 + y * 668265263 + k * 2147483647) | 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}

// ── 地面：每種場景畫一次就快取 ──
const cache = new Map<string, HTMLCanvasElement>();
function canvasOf(w: number, h: number): [HTMLCanvasElement, CanvasRenderingContext2D] {
  const c = document.createElement('canvas');
  c.width = w;
  c.height = h;
  return [c, c.getContext('2d')!];
}

function grassTile(ctx: CanvasRenderingContext2D, x: number, y: number, base: string, dark: string, light: string): void {
  const px = x * TILE;
  const py = y * TILE;
  ctx.fillStyle = base;
  ctx.fillRect(px, py, TILE, TILE);
  for (let i = 0; i < 4; i++) {
    const r = hash(x, y, i);
    ctx.fillStyle = r < 0.5 ? dark : light;
    const gx = px + Math.floor(hash(x, y, i + 10) * 14);
    const gy = py + Math.floor(hash(x, y, i + 20) * 13);
    ctx.fillRect(gx, gy, 1, 2);
    ctx.fillRect(gx + 1, gy + 1, 1, 2);
  }
}

function flower(ctx: CanvasRenderingContext2D, x: number, y: number, color: string): void {
  ctx.fillStyle = color;
  ctx.fillRect(x - 1, y, 1, 1);
  ctx.fillRect(x + 1, y, 1, 1);
  ctx.fillRect(x, y - 1, 1, 1);
  ctx.fillRect(x, y + 1, 1, 1);
  ctx.fillStyle = '#ffe27a';
  ctx.fillRect(x, y, 1, 1);
}

function rock(ctx: CanvasRenderingContext2D, x: number, y: number, s: number, c1: string, c2: string): void {
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  ctx.beginPath();
  ctx.ellipse(x, y + s * 0.5, s * 1.1, s * 0.45, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = c1;
  ctx.beginPath();
  ctx.ellipse(x, y, s, s * 0.75, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = c2;
  ctx.beginPath();
  ctx.ellipse(x - s * 0.3, y - s * 0.3, s * 0.45, s * 0.3, 0, 0, Math.PI * 2);
  ctx.fill();
}

function tree(ctx: CanvasRenderingContext2D, px: number, py: number, dark: string, mid: string, light: string, size = 1): void {
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  ctx.beginPath();
  ctx.ellipse(px, py + 7 * size, 7 * size, 2.5 * size, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = '#4a2f1a';
  ctx.fillRect(px - 1.5 * size, py, 3 * size, 7 * size);
  ctx.fillStyle = dark;
  ctx.beginPath();
  ctx.arc(px, py - 2 * size, 7.5 * size, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = mid;
  ctx.beginPath();
  ctx.arc(px - 1.5 * size, py - 4 * size, 5.5 * size, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = light;
  ctx.beginPath();
  ctx.arc(px - 3 * size, py - 6 * size, 2.5 * size, 0, Math.PI * 2);
  ctx.fill();
}

/** 泥土小徑（城外的路） */
function dirtPath(ctx: CanvasRenderingContext2D, x: number, y: number): void {
  const px = x * TILE;
  const py = y * TILE;
  ctx.fillStyle = '#a07a4e';
  ctx.fillRect(px + 2, py, TILE - 4, TILE);
  ctx.fillRect(px, py + 2, TILE, TILE - 4);
  ctx.fillStyle = '#8c6a43';
  for (let i = 0; i < 3; i++) ctx.fillRect(px + 2 + Math.floor(hash(x, y, i + 30) * 11), py + 2 + Math.floor(hash(x, y, i + 40) * 11), 2, 1);
}

/** 地面一格：有自製圖就用圖，否則用程式畫的草地 */
function groundTile(ctx: CanvasRenderingContext2D, key: string, x: number, y: number, base: string, dark: string, light: string): void {
  const a = art(key);
  if (a) drawTile(ctx, a, hash(x, y, 1) * 97, x * TILE, y * TILE);
  else grassTile(ctx, x, y, base, dark, light);
}
function pathTile(ctx: CanvasRenderingContext2D, x: number, y: number): void {
  const a = art('tiles/dirt');
  if (a) drawTile(ctx, a, hash(x, y, 2) * 97, x * TILE, y * TILE);
  else dirtPath(ctx, x, y);
}
/** 樹：px 是中心、py 是樹冠中心（程式畫的樹的樹幹底部在 py + 7） */
function treeAt(ctx: CanvasRenderingContext2D, keys: string[], px: number, py: number, seed: number, colors: [string, string, string]): void {
  for (const k of keys) {
    const a = variant(k, seed);
    if (a) return drawAnchored(ctx, a, px, py + 8);
  }
  tree(ctx, px, py, ...colors);
}
function flowerAt(ctx: CanvasRenderingContext2D, x: number, y: number, color: string, seed: number): void {
  const a = variant('tiles/flower', seed);
  if (a) drawAnchored(ctx, a, x, y + 2);
  else flower(ctx, x, y, color);
}
function rockAt(ctx: CanvasRenderingContext2D, x: number, y: number, size: number, seed: number): void {
  const a = variant('tiles/rock', seed);
  if (a) drawAnchored(ctx, a, x, y + size * 0.6);
  else rock(ctx, x, y, size, '#77736b', '#9a958b');
}

function townGround(): HTMLCanvasElement {
  const [c, ctx] = canvasOf(TOWN_W * TILE, TOWN_H * TILE);
  for (let y = 0; y < TOWN_H; y++)
    for (let x = 0; x < TOWN_W; x++) {
      if (inTown(x, y)) groundTile(ctx, 'tiles/grass', x, y, '#7cab5a', '#6b994c', '#8fbd69');
      else groundTile(ctx, 'tiles/grass_wild', x, y, '#3f6e3a', '#365f32', '#4c7d44');
    }
  for (const e of Object.values(EXITS)) for (const t of e.path) pathTile(ctx, t.x, t.y);
  // 城牆般的矮石籬（出口留空）
  const exitAt = (x: number, y: number) => isExitPath(x, y);
  ctx.fillStyle = '#8e8a80';
  for (let x = 5; x <= 24; x++) {
    if (!exitAt(x, 2)) ctx.fillRect(x * TILE, 3 * TILE - 3, TILE, 3);
    if (!exitAt(x, 19)) ctx.fillRect(x * TILE, 19 * TILE, TILE, 3);
  }
  for (let y = 3; y <= 18; y++) {
    if (!exitAt(4, y)) ctx.fillRect(5 * TILE - 3, y * TILE, 3, TILE);
    if (!exitAt(25, y)) ctx.fillRect(25 * TILE, y * TILE, 3, TILE);
  }
  // 城外的樹與花
  for (let y = 0; y < TOWN_H; y++)
    for (let x = 0; x < TOWN_W; x++) {
      if (inTown(x, y) || isExitPath(x, y)) continue;
      const near = x >= 4 && x <= 25 && y >= 2 && y <= 19;
      const r = hash(x, y, 7);
      if (!near && r < 0.32 && !Object.values(EXITS).some((e) => e.path.some((t) => Math.abs(t.x - x) + Math.abs(t.y - y) <= 1)))
        treeAt(ctx, ['tiles/tree'], x * TILE + 8 + (hash(x, y, 3) - 0.5) * 5, y * TILE + 8, hash(x, y, 8) * 97, ['#1f4a2a', '#2c6236', '#3d7a43']);
      else if (r > 0.9) flowerAt(ctx, x * TILE + 4 + hash(x, y, 4) * 8, y * TILE + 4 + hash(x, y, 5) * 8, '#e8a3d8', hash(x, y, 6) * 97);
    }
  // 城內的小花
  for (let y = 3; y <= 18; y++)
    for (let x = 5; x <= 24; x++) if (hash(x, y, 9) > 0.93) flowerAt(ctx, x * TILE + 3 + hash(x, y, 4) * 10, y * TILE + 3 + hash(x, y, 5) * 10, ['#f5f0ff', '#ffd1e8', '#ffe27a'][Math.floor(hash(x, y, 6) * 3)], hash(x, y, 7) * 97);
  return c;
}

const FIELD_STYLE: Record<FieldId, { base: string; dark: string; light: string; dirt: string; dirt2: string; tree: [string, string, string]; trees: number; rocks: number }> = {
  meadow: { base: '#5e9a48', dark: '#4f883c', light: '#6fac55', dirt: '#a8855a', dirt2: '#977550', tree: ['#2a5a2c', '#3a7a3a', '#4f9448'], trees: 0.12, rocks: 0.04 },
  forest: { base: '#2f5c4f', dark: '#264d42', light: '#3a6b5c', dirt: '#7b6448', dirt2: '#6b563e', tree: ['#163a30', '#1f4d3e', '#2d6450'], trees: 0.3, rocks: 0.05 },
  wastes: { base: '#7d6f55', dark: '#6d604a', light: '#8c7e62', dirt: '#5e5141', dirt2: '#4f4437', tree: ['#3d4a2e', '#4d5a38', '#5f6c45'], trees: 0.05, rocks: 0.14 },
};

function fieldGround(f: FieldId): HTMLCanvasElement {
  const s = FIELD_STYLE[f];
  const [c, ctx] = canvasOf(FIELD_W * TILE, FIELD_H * TILE);
  const fi = FIELD_LIST.indexOf(f);
  const custom = !!art(`tiles/${f}`);
  for (let y = 0; y < FIELD_H; y++) for (let x = 0; x < FIELD_W; x++) groundTile(ctx, `tiles/${f}`, x, y, s.base, s.dark, s.light);
  // 泥土地塊：用幾個圓疊出不規則的形狀（有自製地面圖時就不畫）
  for (let i = 0; i < (custom ? 0 : 9); i++) {
    const cx = (2 + hash(i, fi, 1) * (FIELD_W - 4)) * TILE;
    const cy = (2 + hash(i, fi, 2) * (FIELD_H - 4)) * TILE;
    for (let k = 0; k < 6; k++) {
      ctx.fillStyle = k % 2 ? s.dirt : s.dirt2;
      ctx.beginPath();
      ctx.ellipse(cx + (hash(i, k, 3) - 0.5) * 40, cy + (hash(i, k, 4) - 0.5) * 24, 10 + hash(i, k, 5) * 16, 6 + hash(i, k, 6) * 8, 0, 0, Math.PI * 2);
      ctx.fill();
    }
  }
  // 入口的小路
  const ent = fieldEntrance(f);
  const dir = FIELDS[f].exit;
  for (let k = 0; k < 4; k++) {
    const t = dir === 'east' ? { x: ent.x + k, y: ent.y } : dir === 'west' ? { x: ent.x - k, y: ent.y } : { x: ent.x, y: ent.y - k };
    pathTile(ctx, t.x, t.y);
  }
  for (let y = 0; y < FIELD_H; y++)
    for (let x = 0; x < FIELD_W; x++) {
      const edge = x < 1 || y < 1 || x >= FIELD_W - 1 || y >= FIELD_H - 1;
      const r = hash(x, y, 11 + fi);
      if (Math.abs(x - ent.x) + Math.abs(y - ent.y) <= 4) continue;
      if ((edge && r < 0.7) || r < s.trees * 0.25) treeAt(ctx, f === 'forest' ? ['tiles/tree_forest', 'tiles/tree'] : ['tiles/tree'], x * TILE + 8, y * TILE + 8, hash(x, y, 8) * 97, s.tree);
      else if (r > 1 - s.rocks) rockAt(ctx, x * TILE + 8, y * TILE + 9, 3 + hash(x, y, 2) * 3, hash(x, y, 9) * 97);
      else if (r > 0.9) flowerAt(ctx, x * TILE + 4 + hash(x, y, 4) * 8, y * TILE + 4 + hash(x, y, 5) * 8, ['#d9a3ff', '#ff9ec7', '#ffffff'][Math.floor(hash(x, y, 6) * 3)], hash(x, y, 7) * 97);
    }
  return c;
}

const DUNGEON_STYLE = [
  { floor: '#5b4a3a', floor2: '#514233', wall: '#3b2f25', torch: true },
  { floor: '#3e5040', floor2: '#36473a', wall: '#24332a', torch: true },
  { floor: '#55575c', floor2: '#4b4d52', wall: '#2f3034', torch: true },
  { floor: '#3f3547', floor2: '#372e3f', wall: '#231c2a', torch: true },
  { floor: '#6a4a3a', floor2: '#5d4133', wall: '#3a2820', torch: true },
  { floor: '#2a1f38', floor2: '#241a31', wall: '#140e1e', torch: true },
];

function dungeonGround(d: number): HTMLCanvasElement {
  const s = DUNGEON_STYLE[d];
  const [c, ctx] = canvasOf(ARENA_W * TILE, ARENA_H * TILE);
  const floorArt = art(`tiles/dungeon${d}_floor`);
  const wallArt = art(`tiles/dungeon${d}_wall`);
  for (let y = 0; y < ARENA_H; y++)
    for (let x = 0; x < ARENA_W; x++) {
      if (floorArt) {
        drawTile(ctx, floorArt, hash(x, y, d) * 97, x * TILE, y * TILE);
        continue;
      }
      ctx.fillStyle = (x + y) % 2 ? s.floor : s.floor2;
      ctx.fillRect(x * TILE, y * TILE, TILE, TILE);
      ctx.fillStyle = 'rgba(0,0,0,0.18)';
      ctx.fillRect(x * TILE, y * TILE + TILE - 1, TILE, 1);
      ctx.fillRect(x * TILE + TILE - 1, y * TILE, 1, TILE);
      if (hash(x, y, d) > 0.88) {
        ctx.fillStyle = 'rgba(255,255,255,0.06)';
        ctx.fillRect(x * TILE + 3, y * TILE + 4, 5, 3);
      }
    }
  // 上方的磚牆
  if (wallArt) {
    for (let x = 0; x < ARENA_W; x++) drawTile(ctx, wallArt, x, x * TILE, 0, TILE, TILE * 1.5);
    return c;
  }
  ctx.fillStyle = s.wall;
  ctx.fillRect(0, 0, ARENA_W * TILE, TILE * 1.5);
  ctx.fillStyle = 'rgba(255,255,255,0.07)';
  for (let x = 0; x < ARENA_W * 2; x++) ctx.fillRect(x * 8 + ((x % 2) * 4), 4 + (x % 2) * 8, 7, 1);
  return c;
}

let cacheVersion = -1;
function ground(key: string, make: () => HTMLCanvasElement): HTMLCanvasElement {
  if (artVersion() !== cacheVersion) {
    cache.clear();
    cacheVersion = artVersion();
  }
  let c = cache.get(key);
  if (!c) {
    c = make();
    cache.set(key, c);
  }
  return c;
}

// 石板路：預先畫好一格
let cobble: HTMLCanvasElement | null = null;
function cobbleTile(): HTMLCanvasElement {
  if (cobble) return cobble;
  const [c, ctx] = canvasOf(TILE, TILE);
  ctx.fillStyle = '#8a8277';
  ctx.fillRect(0, 0, TILE, TILE);
  const stones = [
    [1, 1, 6, 4],
    [8, 1, 7, 4],
    [1, 6, 4, 4],
    [6, 6, 5, 4],
    [12, 6, 3, 4],
    [1, 11, 7, 4],
    [9, 11, 6, 4],
  ];
  stones.forEach(([x, y, w, h], i) => {
    ctx.fillStyle = ['#b3aa9c', '#a69d8f', '#bdb4a5', '#a39a8b'][i % 4];
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = 'rgba(255,255,255,0.18)';
    ctx.fillRect(x, y, w, 1);
    ctx.fillStyle = 'rgba(0,0,0,0.15)';
    ctx.fillRect(x, y + h - 1, w, 1);
  });
  cobble = c;
  return c;
}

// ── 建築：依形狀畫屋頂與南面的牆，所以任何形狀都能畫 ──
const ROOF: Record<BuildingId, [string, string]> = {
  guild: ['#3e5fa8', '#2f4a86'],
  tavern: ['#a5562f', '#874424'],
  inn: ['#7a52a3', '#5f3e82'],
  weapon: ['#707884', '#5a616c'],
  armor: ['#4c7d62', '#3b624d'],
  apothecary: ['#2f8f80', '#226c61'],
  training: ['#b98a4a', '#9a713b'],
  temple: ['#e8e2d4', '#c9c1ae'],
  house: ['#bb4a3f', '#963a31'],
};
const WALL: Partial<Record<BuildingId, string>> = { guild: '#cfc8b8', temple: '#f1ebdd', weapon: '#bdb5a5' };
const WALL_H = 9;

function drawBuilding(ctx: CanvasRenderingContext2D, b: Placed, dark: number, hover: boolean): void {
  const { cells, door } = placedCells(b.id, b.x, b.y);
  const set = new Set(cells.map((c) => tileIndex(c.x, c.y)));
  const has = (x: number, y: number) => set.has(tileIndex(x, y));
  const fresh = b.building > 0 && b.lv === 1;
  const shape = shapeOf(b.id);
  // 自製圖：施工中用 {代號}_build，沒有就用共用的 construction（拉伸到佔地大小）；完工後用等級圖或通用圖
  const ownBuild = fresh ? art(`buildings/${b.id}_build`) : null;
  const sharedBuild = fresh && !ownBuild ? art('buildings/construction') : null;
  const custom = fresh ? ownBuild : (art(`buildings/${b.id}_lv${b.lv}`) ?? art(`buildings/${b.id}`));
  // 影子
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  for (const c of cells) if (!has(c.x, c.y + 1)) ctx.fillRect(c.x * TILE + 3, (c.y + 1) * TILE - 1, TILE, 4);
  if (custom) {
    // 圖片左下角對齊佔地的左下角
    const h = custom.img.height / custom.scale;
    ctx.drawImage(custom.img, b.x * TILE, (b.y + shape.h) * TILE - h, custom.img.width / custom.scale, h);
  } else if (sharedBuild) {
    ctx.drawImage(sharedBuild.img, b.x * TILE, b.y * TILE, shape.w * TILE, shape.h * TILE);
  } else if (fresh) {
    for (const c of cells) {
      ctx.fillStyle = '#a5845a';
      ctx.fillRect(c.x * TILE, c.y * TILE + 4, TILE, TILE - 4);
      ctx.strokeStyle = '#6b4a2a';
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.moveTo(c.x * TILE + 1, c.y * TILE + 4);
      ctx.lineTo(c.x * TILE + TILE - 1, (c.y + 1) * TILE - 1);
      ctx.moveTo(c.x * TILE + TILE - 1, c.y * TILE + 4);
      ctx.lineTo(c.x * TILE + 1, (c.y + 1) * TILE - 1);
      ctx.stroke();
      ctx.strokeRect(c.x * TILE + 1.5, c.y * TILE + 4.5, TILE - 3, TILE - 6);
    }
  } else if (b.id === 'training') {
    // 訓練場：圍起來的空地＋木樁
    for (const c of cells) {
      ctx.fillStyle = '#b89463';
      ctx.fillRect(c.x * TILE, c.y * TILE, TILE, TILE);
      ctx.fillStyle = '#a7835a';
      ctx.fillRect(c.x * TILE + 3, c.y * TILE + 5, 4, 2);
    }
    ctx.fillStyle = '#6b4a2a';
    for (const c of cells) {
      if (!has(c.x, c.y - 1)) ctx.fillRect(c.x * TILE, c.y * TILE, TILE, 2);
      if (!has(c.x - 1, c.y)) ctx.fillRect(c.x * TILE, c.y * TILE, 2, TILE);
      if (!has(c.x + 1, c.y)) ctx.fillRect(c.x * TILE + TILE - 2, c.y * TILE, 2, TILE);
      if (!has(c.x, c.y + 1) && !(c.x === door.x && c.y + 1 === door.y)) ctx.fillRect(c.x * TILE, c.y * TILE + TILE - 2, TILE, 2);
    }
    cells.forEach((c, i) => {
      if (i % 2) return;
      const x = c.x * TILE + 8;
      const y = c.y * TILE + 11;
      ctx.fillStyle = '#5b3a1e';
      ctx.fillRect(x - 1, y - 8, 2, 9);
      ctx.fillStyle = '#d8c08a';
      ctx.fillRect(x - 4, y - 7, 8, 2);
      ctx.beginPath();
      ctx.fillStyle = '#e8d5a5';
      ctx.arc(x, y - 10, 2.5, 0, Math.PI * 2);
      ctx.fill();
    });
  } else {
    const [roof, roofDark] = ROOF[b.id];
    const wall = WALL[b.id] ?? '#e6d8bb';
    for (const c of cells) {
      const px = c.x * TILE;
      const py = c.y * TILE;
      const south = !has(c.x, c.y + 1);
      const roofBottom = south ? TILE - WALL_H : TILE;
      // 屋頂（北側較亮、南側較暗，做出斜面感）
      ctx.fillStyle = roof;
      ctx.fillRect(px, py - 3, TILE, roofBottom + 3);
      ctx.fillStyle = roofDark;
      if (south) ctx.fillRect(px, py + roofBottom - 3, TILE, 3);
      ctx.fillStyle = 'rgba(255,255,255,0.12)';
      for (let k = 0; k < 3; k++) ctx.fillRect(px, py - 1 + k * 4, TILE, 1);
      if (!has(c.x, c.y - 1)) {
        ctx.fillStyle = 'rgba(255,255,255,0.25)';
        ctx.fillRect(px, py - 3, TILE, 1);
      }
      if (!has(c.x - 1, c.y)) {
        ctx.fillStyle = roofDark;
        ctx.fillRect(px, py - 3, 1, roofBottom + 3);
      }
      if (!has(c.x + 1, c.y)) {
        ctx.fillStyle = roofDark;
        ctx.fillRect(px + TILE - 1, py - 3, 1, roofBottom + 3);
      }
      if (south) {
        ctx.fillStyle = wall;
        ctx.fillRect(px, py + TILE - WALL_H, TILE, WALL_H);
        ctx.fillStyle = 'rgba(0,0,0,0.12)';
        ctx.fillRect(px, py + TILE - 1, TILE, 1);
        // 門或窗
        if (c.x === door.x && c.y + 1 === door.y) {
          ctx.fillStyle = '#4a2f1a';
          ctx.fillRect(px + 5, py + TILE - 7, 6, 7);
          ctx.fillStyle = '#c99a4a';
          ctx.fillRect(px + 9, py + TILE - 4, 1, 1);
        } else {
          ctx.fillStyle = dark > 0.15 ? '#ffd76a' : '#6d8fb5';
          ctx.fillRect(px + 5, py + TILE - 7, 6, 4);
          ctx.fillStyle = wall;
          ctx.fillRect(px + 7.5, py + TILE - 7, 1, 4);
        }
      }
    }
    // 特色裝飾
    const top = cells.reduce((a, c) => (c.y < a.y || (c.y === a.y && c.x < a.x) ? c : a));
    const tx = top.x * TILE;
    const ty = top.y * TILE;
    if (b.id === 'guild') {
      ctx.fillStyle = '#5b3a1e';
      ctx.fillRect(tx + TILE * 1.5, ty - 14, 1, 12);
      ctx.fillStyle = '#d33c3c';
      ctx.fillRect(tx + TILE * 1.5 + 1, ty - 14, 7, 5);
    } else if (b.id === 'house') {
      ctx.fillStyle = '#6b5f55';
      ctx.fillRect(tx + 10, ty - 7, 3, 5);
    } else if (b.id === 'temple') {
      ctx.fillStyle = '#e8c35a';
      ctx.fillRect(tx + 7, ty - 12, 2, 9);
      ctx.fillRect(tx + 5, ty - 9, 6, 2);
    } else if (b.id === 'tavern') {
      const d = door;
      ctx.fillStyle = '#5b3a1e';
      ctx.fillRect(d.x * TILE - 2, d.y * TILE - 12, 6, 1);
      ctx.fillStyle = '#e8b04a';
      ctx.fillRect(d.x * TILE - 2, d.y * TILE - 11, 4, 4);
    }
  }
  // 招牌（圖示）
  const s = shapeOf(b.id);
  const cx = (b.x + s.w / 2) * TILE;
  const cy = (b.y + s.h / 2) * TILE - (fresh ? 0 : 4);
  ctx.font = '9px system-ui, "Apple Color Emoji", "Segoe UI Emoji", sans-serif';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  if (!custom && !sharedBuild) ctx.fillText(BUILDING_INFO[b.id].icon, cx, cy);
  ctx.textBaseline = 'alphabetic';
  // 等級
  if (!fresh)
    for (let i = 0; i < b.lv; i++) {
      ctx.fillStyle = '#ffd76a';
      ctx.fillRect(cx - 5 + i * 4, cy + 6, 3, 3);
    }
  if (hover) {
    ctx.strokeStyle = 'rgba(255,247,214,0.95)';
    ctx.lineWidth = 1;
    for (const c of cells) {
      if (!has(c.x, c.y - 1)) line(ctx, c.x * TILE, c.y * TILE, (c.x + 1) * TILE, c.y * TILE);
      if (!has(c.x, c.y + 1)) line(ctx, c.x * TILE, (c.y + 1) * TILE, (c.x + 1) * TILE, (c.y + 1) * TILE);
      if (!has(c.x - 1, c.y)) line(ctx, c.x * TILE, c.y * TILE, c.x * TILE, (c.y + 1) * TILE);
      if (!has(c.x + 1, c.y)) line(ctx, (c.x + 1) * TILE, c.y * TILE, (c.x + 1) * TILE, (c.y + 1) * TILE);
    }
  }
}

function line(ctx: CanvasRenderingContext2D, x1: number, y1: number, x2: number, y2: number): void {
  ctx.beginPath();
  ctx.moveTo(x1, y1);
  ctx.lineTo(x2, y2);
  ctx.stroke();
}

// ── 人物 ──
const BODY: Record<ClassId, [string, string]> = {
  lord: ['#c9a227', '#8a2a2a'],
  warrior: ['#a8483a', '#6b6f78'],
  archer: ['#3d8a4f', '#6b4a2a'],
  mage: ['#5b4bb7', '#3a2f7a'],
  priest: ['#ecebf4', '#c9b46a'],
  rogue: ['#3d4352', '#2a2e38'],
};
const HAIR = ['#3b2a1a', '#7a4a1f', '#d9b25a', '#2a2a2a', '#a33b20', '#cfcfcf'];

/** 攻擊動畫的長度（秒） */
const ATTACK_ANIM = 0.3;

/** 角色或魔物的自製動畫：依狀態挑動作與畫面。回傳 false 代表沒有圖 */
function drawAnimated(ctx: CanvasRenderingContext2D, prefix: string, x: number, y: number, face: number, t: number, seed: number, moving: boolean, swingAge: number, downed: boolean): boolean {
  const idle = art(`${prefix}_idle`);
  if (!idle) return false;
  const flip = face < 0;
  if (downed) {
    const down = art(`${prefix}_down`);
    if (down) drawFrame(ctx, down, 0, x, y, flip);
    else drawFrame(ctx, idle, 0, x, y, flip, true);
    return true;
  }
  const attack = art(`${prefix}_attack`);
  if (attack && swingAge < ATTACK_ANIM) {
    drawFrame(ctx, attack, Math.floor((swingAge / ATTACK_ANIM) * frames(attack)), x, y, flip);
    return true;
  }
  const walk = art(`${prefix}_walk`);
  if (walk && moving) drawFrame(ctx, walk, Math.floor(t * 8 + seed), x, y, flip);
  else drawFrame(ctx, idle, Math.floor(t * 2 + seed), x, y, flip);
  return true;
}

function drawPerson(ctx: CanvasRenderingContext2D, x: number, y: number, cls: ClassId, id: number, face: number, t: number, moving: boolean, swing: boolean, downed: boolean, swingAge = 9): void {
  const base = unitArtBase(cls, id);
  if (base && drawAnimated(ctx, `units/${base}`, x, y, face, t, id, moving, swingAge, downed)) return;
  if (downed) {
    // 躺在地上
    ctx.fillStyle = 'rgba(0,0,0,0.25)';
    ctx.beginPath();
    ctx.ellipse(x, y, 8, 2.5, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = BODY[cls][0];
    ctx.fillRect(x - 6, y - 4, 9, 4);
    ctx.fillStyle = '#f1c9a5';
    ctx.beginPath();
    ctx.arc(x + 5, y - 2, 2.8, 0, Math.PI * 2);
    ctx.fill();
    return;
  }
  const bob = moving ? Math.sin(t * 14 + id) : 0;
  const [c1, c2] = BODY[cls];
  ctx.fillStyle = 'rgba(0,0,0,0.28)';
  ctx.beginPath();
  ctx.ellipse(x, y + 1, 5, 2, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = '#3a2c20';
  ctx.fillRect(x - 3, y - 4 + (bob > 0 ? -1 : 0), 2, 4);
  ctx.fillRect(x + 1, y - 4 + (bob < 0 ? -1 : 0), 2, 4);
  // 身體與披風
  ctx.fillStyle = c2;
  ctx.fillRect(x - 4 - face, y - 10, 2, 7);
  ctx.fillStyle = c1;
  ctx.fillRect(x - 3.5, y - 10, 7, 7);
  ctx.fillStyle = 'rgba(0,0,0,0.2)';
  ctx.fillRect(x - 3.5, y - 5, 7, 1);
  if (cls === 'priest') {
    ctx.fillStyle = '#d4a017';
    ctx.fillRect(x - 0.5, y - 9, 1, 5);
    ctx.fillRect(x - 2, y - 8, 4, 1);
  }
  // 頭
  ctx.fillStyle = '#f1c9a5';
  ctx.beginPath();
  ctx.arc(x, y - 13, 3.4, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = cls === 'mage' ? '#3a2f7a' : cls === 'rogue' ? '#22262f' : HAIR[id % HAIR.length];
  if (cls === 'mage') {
    ctx.beginPath();
    ctx.moveTo(x - 5, y - 14);
    ctx.lineTo(x + face, y - 23);
    ctx.lineTo(x + 5, y - 14);
    ctx.closePath();
    ctx.fill();
  } else if (cls === 'warrior') {
    ctx.fillStyle = '#9aa0aa';
    ctx.fillRect(x - 3.6, y - 17, 7.2, 3);
    ctx.fillRect(x - 0.5, y - 19, 1, 2);
  } else ctx.fillRect(x - 3.4, y - 16.6, 6.8, 2.6);
  if (cls === 'rogue') {
    ctx.fillStyle = '#22262f';
    ctx.fillRect(x - 3.4, y - 12, 6.8, 2);
  }
  if (cls === 'lord') {
    ctx.fillStyle = '#ffd76a';
    ctx.fillRect(x - 3, y - 18, 6, 2);
    ctx.fillRect(x - 3, y - 20, 1, 2);
    ctx.fillRect(x - 0.5, y - 20.5, 1, 2.5);
    ctx.fillRect(x + 2, y - 20, 1, 2);
  }
  ctx.fillStyle = '#222';
  ctx.fillRect(x + face * 1.4 - 0.5, y - 13.5, 1, 1);
  // 武器
  const wx = x + face * 5;
  ctx.lineWidth = 1.3;
  ctx.beginPath();
  if (cls === 'warrior' || cls === 'lord') {
    ctx.strokeStyle = '#e0e0e0';
    ctx.moveTo(wx, y - 6);
    ctx.lineTo(wx + face * (swing ? 7 : 1), y - (swing ? 10 : 15));
    ctx.stroke();
    if (cls === 'warrior') {
      ctx.fillStyle = '#8a6a3a';
      ctx.fillRect(x - face * 6 - 2, y - 10, 4, 6);
    }
  } else if (cls === 'rogue') {
    ctx.strokeStyle = '#e0e0e0';
    ctx.moveTo(wx, y - 6);
    ctx.lineTo(wx + face * (swing ? 6 : 2), y - 9);
    ctx.stroke();
  } else if (cls === 'archer') {
    ctx.strokeStyle = '#8a5a2b';
    ctx.arc(wx - face * 2, y - 9, 5, face > 0 ? -1.2 : Math.PI - 1.2, face > 0 ? 1.2 : Math.PI + 1.2);
    ctx.stroke();
  } else {
    ctx.strokeStyle = '#8a5a2b';
    ctx.moveTo(wx, y - 1);
    ctx.lineTo(wx, y - 17);
    ctx.stroke();
    ctx.fillStyle = cls === 'mage' ? (swing ? '#ff9de6' : '#9fd3ff') : '#ffe9a8';
    ctx.beginPath();
    ctx.arc(wx, y - 18, swing ? 2.8 : 2, 0, Math.PI * 2);
    ctx.fill();
  }
}

function bar(ctx: CanvasRenderingContext2D, x: number, y: number, w: number, ratio: number, color: string): void {
  ctx.fillStyle = 'rgba(0,0,0,0.65)';
  ctx.fillRect(x - w / 2 - 0.5, y - 0.5, w + 1, 3);
  ctx.fillStyle = ratio < 0.35 ? '#e5533d' : color;
  ctx.fillRect(x - w / 2, y, w * Math.max(0, Math.min(1, ratio)), 2);
}

const MON_COLOR = ['#6aa63f', '#8a6a3f', '#7a7f88', '#7c4fa0', '#b23a3a', '#4a2a6a'];

/** 魔物上一格畫面的位置，用來判斷有沒有在動、面向哪邊 */
const monsterLast = new WeakMap<object, { x: number; y: number; face: number }>();

function drawMonster(ctx: CanvasRenderingContext2D, m: Live['monsters'][number], t: number): void {
  const slug = MONSTER_SLUG[m.name];
  if (slug && art(`monsters/${slug}_idle`)) {
    const last = monsterLast.get(m) ?? { x: m.x, y: m.y, face: -1 };
    const dx = m.x - last.x;
    const moving = Math.hypot(dx, m.y - last.y) > 0.05;
    const face = Math.abs(dx) > 0.05 ? Math.sign(dx) : last.face;
    monsterLast.set(m, { x: m.x, y: m.y, face });
    drawAnimated(ctx, `monsters/${slug}`, m.x, m.y, face, t, m.id, moving, t - m.swing, false);
    bar(ctx, m.x, m.y + 3, m.boss ? 22 : 14, m.hp / m.maxHp, '#e5a33d');
    return;
  }
  const tier = Math.min(MON_COLOR.length - 1, Math.floor((m.rank - 1) / 3));
  const k = m.boss ? 1.7 : 1;
  const lunge = t - m.swing < 0.15 ? 2 : 0;
  const wob = Math.sin(t * 5 + m.id) * 0.6;
  const x = m.x;
  const y = m.y - lunge * 0.5;
  ctx.fillStyle = 'rgba(0,0,0,0.28)';
  ctx.beginPath();
  ctx.ellipse(x, y + 1, 7 * k, 2.4 * k, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = MON_COLOR[tier];
  ctx.beginPath();
  ctx.ellipse(x, y - 6 * k + wob, 7 * k, (6.5 - wob * 0.5) * k, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = 'rgba(255,255,255,0.15)';
  ctx.beginPath();
  ctx.ellipse(x - 2 * k, y - 9 * k, 3 * k, 2 * k, 0, 0, Math.PI * 2);
  ctx.fill();
  if (tier >= 1 || m.boss) {
    ctx.fillStyle = '#e8e0c8';
    ctx.beginPath();
    ctx.moveTo(x - 5 * k, y - 10 * k);
    ctx.lineTo(x - 3.5 * k, y - 16 * k);
    ctx.lineTo(x - 2 * k, y - 10 * k);
    ctx.moveTo(x + 5 * k, y - 10 * k);
    ctx.lineTo(x + 3.5 * k, y - 16 * k);
    ctx.lineTo(x + 2 * k, y - 10 * k);
    ctx.fill();
  }
  ctx.fillStyle = '#fff';
  ctx.fillRect(x - 4 * k, y - 8 * k, 3 * k, 3 * k);
  ctx.fillRect(x + 1 * k, y - 8 * k, 3 * k, 3 * k);
  ctx.fillStyle = tier >= 3 || m.boss ? '#ff3b3b' : '#111';
  ctx.fillRect(x - 3 * k, y - 7 * k, 1.5 * k, 1.5 * k);
  ctx.fillRect(x + 2 * k, y - 7 * k, 1.5 * k, 1.5 * k);
  if (m.boss) {
    ctx.fillStyle = '#ffd76a';
    ctx.fillRect(x - 4, y - 21 * k * 0.9, 8, 2);
  }
  bar(ctx, x, y + 3, m.boss ? 22 : 14, m.hp / m.maxHp, '#e5a33d');
}

/** 日夜：0 是白天，接近 1 是深夜 */
export function darkness(time: number): number {
  const f = time / DAY_SECONDS;
  if (f < 0.1) return 0.42 * (1 - f / 0.1);
  if (f > 0.78) return 0.42 * Math.min(1, (f - 0.78) / 0.18);
  return 0;
}

interface Label {
  x: number;
  y: number;
  text: string;
  color: string;
}

export function drawScene(ctx: CanvasRenderingContext2D, g: Game, live: Live, o: DrawOpts): void {
  const { cam, dpr } = o;
  const t = live.clock;
  const scene = o.scene;
  const exp = scene.startsWith('dungeon:') ? g.expeditions.find((e) => dungeonScene(e) === scene) : undefined;
  const dark = scene.startsWith('dungeon') ? 0 : darkness(g.time);
  const size = sceneSize(scene);
  const toScreen = (x: number, y: number) => ({ x: (x - cam.x) * cam.zoom + o.w / 2, y: (y - cam.y) * cam.zoom + o.h / 2 });

  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.fillStyle = scene === 'town' ? '#2c4f2c' : scene.startsWith('field') ? '#1e3a30' : '#0d0a12';
  ctx.fillRect(0, 0, o.w, o.h);
  ctx.setTransform(dpr * cam.zoom, 0, 0, dpr * cam.zoom, dpr * (o.w / 2 - cam.x * cam.zoom), dpr * (o.h / 2 - cam.y * cam.zoom));
  ctx.imageSmoothingEnabled = false;

  // 地面
  if (scene === 'town') ctx.drawImage(ground('town', townGround), 0, 0);
  else if (scene.startsWith('field')) {
    const f = scene.slice(6) as FieldId;
    ctx.drawImage(ground(scene, () => fieldGround(f)), 0, 0);
  } else if (exp) ctx.drawImage(ground(`dungeon:${exp.dungeon}`, () => dungeonGround(exp.dungeon)), 0, 0);

  const labels: Label[] = [];

  if (scene === 'town') {
    const cob = cobbleTile();
    const roadArt = art('tiles/road');
    for (const r of g.roads) {
      if (roadArt) drawTile(ctx, roadArt, hash(r, 3) * 97, (r % TOWN_W) * TILE, Math.floor(r / TOWN_W) * TILE);
      else ctx.drawImage(cob, (r % TOWN_W) * TILE, Math.floor(r / TOWN_W) * TILE);
    }
    if (o.roadMode) {
      ctx.strokeStyle = 'rgba(255,255,255,0.18)';
      ctx.lineWidth = 0.5;
      for (let x = 5; x <= 25; x++) line(ctx, x * TILE, 3 * TILE, x * TILE, 19 * TILE);
      for (let y = 3; y <= 19; y++) line(ctx, 5 * TILE, y * TILE, 25 * TILE, y * TILE);
    }
    // 出口的路牌
    const signs: [string, Tile, string][] = [
      ['gate', { x: 16, y: 20 }, '⚔️ 地城'],
      ...FIELD_LIST.map((f): [string, Tile, string] => [f, SIGN_AT[FIELDS[f].exit], `${FIELDS[f].icon} ${FIELDS[f].name}${g.fame < FIELDS[f].fame ? ' 🔒' : ''}`]),
    ];
    for (const [, at, text] of signs) {
      const sx = at.x * TILE + 8;
      const sy = at.y * TILE + 12;
      const signArt = art('tiles/sign');
      if (signArt) drawAnchored(ctx, signArt, sx, sy + 1);
      else {
        ctx.fillStyle = '#5b3a1e';
        ctx.fillRect(sx - 1, sy - 10, 2, 11);
        ctx.fillStyle = '#9a7246';
        ctx.fillRect(sx - 6, sy - 12, 12, 6);
        ctx.fillStyle = '#7a5530';
        ctx.fillRect(sx - 6, sy - 7, 12, 1);
      }
      labels.push({ x: sx, y: sy - 14, text, color: '#fff2cc' });
    }
  } else if (scene.startsWith('field')) {
    const f = scene.slice(6) as FieldId;
    const ent = fieldEntrance(f);
    labels.push({ x: ent.x * TILE + 8, y: ent.y * TILE - 6, text: '🏰 回城鎮', color: '#fff2cc' });
  } else if (exp) {
    // 火把
    for (let x = 2; x < ARENA_W; x += 5) {
      const px = x * TILE;
      ctx.fillStyle = '#5b3a1e';
      ctx.fillRect(px, 10, 2, 8);
      const fl = Math.sin(t * 12 + x) * 1;
      ctx.fillStyle = '#ffb347';
      ctx.beginPath();
      ctx.arc(px + 1, 8 + fl * 0.3, 3 + fl * 0.4, 0, Math.PI * 2);
      ctx.fill();
    }
  }

  // 依 y 排序畫建築、人物、魔物
  type D = { y: number; draw: () => void };
  const ds: D[] = [];
  if (scene === 'town')
    for (const b of g.buildings) {
      const s = shapeOf(b.id);
      ds.push({ y: (b.y + s.h) * TILE - 1, draw: () => drawBuilding(ctx, b, dark, b.uid === o.hoverUid) });
      // 商店：生產中或缺貨
      if ((b.id === 'weapon' || b.id === 'armor' || b.id === 'apothecary') && !(b.building > 0 && b.lv === 1)) {
        const making = g.craft[b.id];
        const empty = ITEM_LIST.every((i) => RECIPES[i].shop !== b.id || (g.stock[i] ?? 0) === 0);
        const text = making ? `⚒ ${RECIPES[making.item].name}` : empty ? '缺貨' : '';
        if (text) labels.push({ x: (b.x + s.w / 2) * TILE, y: b.y * TILE - 6, text, color: making ? '#d8f0ff' : '#ff9e8a' });
      }
    }
  for (const u of live.units) {
    if (u.scene !== scene || u.goal.type === 'inside') continue;
    const a = u.visitor ? g.visitors.find((v) => v.id === u.id) : g.members.find((m) => m.id === u.id);
    ds.push({
      y: u.y,
      draw: () => {
        if (o.selected === u.id) {
          ctx.strokeStyle = '#ffd76a';
          ctx.lineWidth = 1.2;
          ctx.beginPath();
          ctx.ellipse(u.x, u.y + 1, 8, 3, 0, 0, Math.PI * 2);
          ctx.stroke();
        }
        const inDungeon = scene.startsWith('dungeon');
        drawPerson(ctx, u.x, u.y, u.cls, u.id, u.face, t, u.path.length > 0 || (u.goal.type === 'hunt' || u.goal.type === 'fight') && t - u.swing > 0.3, t - u.swing < 0.18, inDungeon && u.downed, t - u.swing);
        if (a && (a.hp < maxHp(a) || scene !== 'town')) bar(ctx, u.x, u.y + 3, 14, a.hp / maxHp(a), '#5fd16f');
        if (a) {
          const name = a.id === 0 ? '領主' : a.name;
          labels.push({ x: u.x, y: u.y - 24, text: u.visitor ? `？${name}` : u.downed && !inDungeon ? `💫${name}` : name, color: u.visitor ? '#ffd76a' : a.id === 0 ? '#ffe08a' : '#ffffff' });
        }
      },
    });
  }
  for (const m of live.monsters) {
    if (m.scene !== scene) continue;
    ds.push({
      y: m.y,
      draw: () => {
        drawMonster(ctx, m, t);
        labels.push({ x: m.x, y: m.y - (m.boss ? 30 : 18), text: m.name, color: m.boss ? '#ff9e8a' : '#ffc9bd' });
      },
    });
  }
  ds.sort((a, b) => a.y - b.y);
  for (const d of ds) d.draw();

  // 擺放中的建築
  if (o.ghost && scene === 'town') {
    const { cells, door } = placedCells(o.ghost.id, o.ghost.x, o.ghost.y);
    ctx.fillStyle = o.ghost.ok ? 'rgba(90,220,120,0.45)' : 'rgba(240,80,70,0.45)';
    for (const c of cells) ctx.fillRect(c.x * TILE + 0.5, c.y * TILE + 0.5, TILE - 1, TILE - 1);
    ctx.fillStyle = o.ghost.ok ? 'rgba(255,255,255,0.6)' : 'rgba(240,80,70,0.6)';
    ctx.beginPath();
    ctx.moveTo(door.x * TILE + 8, door.y * TILE + 3);
    ctx.lineTo(door.x * TILE + 12, door.y * TILE + 10);
    ctx.lineTo(door.x * TILE + 4, door.y * TILE + 10);
    ctx.fill();
  }
  if (o.roadMode && o.hoverTile && scene === 'town') {
    ctx.strokeStyle = '#ffd76a';
    ctx.lineWidth = 1;
    ctx.strokeRect(o.hoverTile.x * TILE + 0.5, o.hoverTile.y * TILE + 0.5, TILE - 1, TILE - 1);
  }

  // 夜晚
  if (dark > 0) {
    ctx.fillStyle = `rgba(12,18,48,${dark})`;
    ctx.fillRect(0, 0, size.w, size.h);
    if (scene === 'town') {
      ctx.globalCompositeOperation = 'lighter';
      for (const b of g.buildings) {
        if (b.building > 0 && b.lv === 1) continue;
        const s = shapeOf(b.id);
        const cx = (b.x + s.w / 2) * TILE;
        const cy = (b.y + s.h) * TILE;
        const r = 14 + s.w * 6;
        const grad = ctx.createRadialGradient(cx, cy, 2, cx, cy, r);
        grad.addColorStop(0, `rgba(255,190,90,${dark * 0.55})`);
        grad.addColorStop(1, 'rgba(255,190,90,0)');
        ctx.fillStyle = grad;
        ctx.fillRect(cx - r, cy - r, r * 2, r * 2);
      }
      ctx.globalCompositeOperation = 'source-over';
    }
  }
  if (exp) {
    // 地城的暗角
    const grad = ctx.createRadialGradient(size.w / 2, size.h / 2, size.h * 0.3, size.w / 2, size.h / 2, size.w * 0.7);
    grad.addColorStop(0, 'rgba(0,0,0,0)');
    grad.addColorStop(1, 'rgba(0,0,0,0.55)');
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, size.w, size.h);
  }

  // ── 螢幕座標：名字、飄字、標語（字的大小固定，不跟著縮放） ──
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.textAlign = 'center';
  ctx.lineJoin = 'round';
  const showNames = !o.mini && cam.zoom >= 1.6;
  if (showNames) {
    ctx.font = '600 11px system-ui, "Noto Sans TC", sans-serif';
    for (const l of labels) {
      const p = toScreen(l.x, l.y);
      if (p.x < -40 || p.y < -20 || p.x > o.w + 40 || p.y > o.h + 20) continue;
      ctx.lineWidth = 3;
      ctx.strokeStyle = 'rgba(0,0,0,0.8)';
      ctx.strokeText(l.text, p.x, p.y);
      ctx.fillStyle = l.color;
      ctx.fillText(l.text, p.x, p.y);
    }
  }
  ctx.font = `bold ${o.mini ? 10 : 13}px system-ui, sans-serif`;
  for (const f of live.fx) {
    if (f.scene !== scene) continue;
    const p = toScreen(f.x, f.y - f.t * 14);
    ctx.globalAlpha = Math.max(0, 1 - f.t / 1.2);
    ctx.lineWidth = 3;
    ctx.strokeStyle = 'rgba(0,0,0,0.85)';
    ctx.strokeText(f.text, p.x, p.y);
    ctx.fillStyle = f.color;
    ctx.fillText(f.text, p.x, p.y);
  }
  ctx.globalAlpha = 1;
  if (exp) {
    const b = live.banner.get(exp.id);
    if (b && b.t < 2.2) {
      ctx.globalAlpha = Math.max(0, Math.min(1, 2.2 - b.t));
      ctx.font = `bold ${o.mini ? 13 : 20}px system-ui, "Noto Sans TC", sans-serif`;
      ctx.lineWidth = 4;
      ctx.strokeStyle = 'rgba(0,0,0,0.85)';
      ctx.strokeText(b.text, o.w / 2, o.h * 0.22);
      ctx.fillStyle = '#ffe08a';
      ctx.fillText(b.text, o.w / 2, o.h * 0.22);
      ctx.globalAlpha = 1;
    }
  }
}

/** 行軍中（或回程）的小畫面：隊伍在路上走 */
export function drawTravel(ctx: CanvasRenderingContext2D, g: Game, live: Live, expId: number, w: number, h: number, dpr: number): void {
  const e = g.expeditions.find((x) => x.id === expId);
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.fillStyle = '#3f6e3a';
  ctx.fillRect(0, 0, w, h);
  if (!e) return;
  const t = live.clock;
  const scale = h / 90;
  ctx.setTransform(dpr * scale, 0, 0, dpr * scale, 0, 0);
  const vw = w / scale;
  // 捲動的地面
  const off = (t * 20) % 32;
  ctx.fillStyle = '#a07a4e';
  ctx.fillRect(0, 52, vw, 18);
  for (let x = -32; x < vw + 32; x += 32) {
    const px = e.phase === 'back' ? x + off : x - off;
    tree(ctx, px + 10, 30, '#1f4a2a', '#2c6236', '#3d7a43', 0.9);
    ctx.fillStyle = '#8c6a43';
    ctx.fillRect(px + 4, 60, 3, 1);
  }
  const party = e.party.filter((id) => !e.dead.includes(id));
  party.forEach((id, i) => {
    const m = g.members.find((x) => x.id === id);
    if (!m) return;
    const face = e.phase === 'back' ? -1 : 1;
    const x = vw / 2 + (i - party.length / 2) * 14 * -face;
    drawPerson(ctx, x, 66, m.cls, id, face, t, true, false, false);
  });
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  const left = Math.max(0, Math.ceil(travelSeconds(e) - e.t));
  const d = DUNGEONS[e.dungeon];
  ctx.font = 'bold 12px system-ui, "Noto Sans TC", sans-serif';
  ctx.textAlign = 'center';
  ctx.lineWidth = 3;
  ctx.strokeStyle = 'rgba(0,0,0,0.8)';
  const text = e.phase === 'back' ? `凱旋回城中……還要 ${left} 秒` : e.phase === 'out' ? `行軍前往${d.name}……還要 ${left} 秒` : '隊伍集合中……';
  ctx.strokeText(text, w / 2, 16);
  ctx.fillStyle = '#fff2cc';
  ctx.fillText(text, w / 2, 16);
}
