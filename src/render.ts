// 畫面繪製（像素風）：只讀取遊戲狀態，不修改它。
// 畫布是 W×H 格、每格 16 像素的低解析度（320×240），再由 fitCanvas 以整數倍放大顯示。
import { ArtName, TILE_PX } from './art';
import type { Disaster } from './game/disaster';
import { BARRICADE_HP, Enemy, Game, H, RING, Villager, VILLAGER_STATS, W, WALL_HP } from './game/sim';
import { bang, circle, color, dashedRect, drawSprite, line, rect } from './pixel';

export const TILE = TILE_PX;

const VILLAGER_ART = { militia: 'militia', archer: 'archer', healer: 'healer' } as const;
const ENEMY_ART: Record<Disaster, ArtName> = { undead: 'zombie', wolves: 'wolf', siege: 'soldier', bloodMoon: 'demon' };
const BOSS_ART: Record<Disaster, ArtName> = {
  undead: 'bossUndead',
  wolves: 'bossWolf',
  siege: 'bossSiege',
  bloodMoon: 'bossBlood',
};
const GRASS: ArtName[] = ['grass1', 'grass2', 'grass3'];

/** 每個單位的面向與是否正在移動（用來決定翻轉與走路晃動） */
interface Motion {
  x: number;
  y: number;
  face: 1 | -1;
  movedAt: number;
}
const motions = new WeakMap<object, Motion>();

function motionOf(u: { x: number; y: number }, now: number): { face: 1 | -1; moving: boolean } {
  let m = motions.get(u);
  if (!m) {
    m = { x: u.x, y: u.y, face: 1, movedAt: -1e9 };
    motions.set(u, m);
  }
  const dx = u.x - m.x;
  const dy = u.y - m.y;
  if (Math.abs(dx) > 0.001) m.face = dx < 0 ? -1 : 1;
  if (Math.hypot(dx, dy) > 0.002) m.movedAt = now;
  m.x = u.x;
  m.y = u.y;
  return { face: m.face, moving: now - m.movedAt < 160 };
}

/** 血條：黑框、深灰底、依比例變色的填色 */
function hpBar(ctx: CanvasRenderingContext2D, cx: number, top: number, w: number, ratio: number): void {
  const x = Math.round(cx - w / 2);
  rect(ctx, x - 1, top - 1, w + 2, 3, color('k'));
  rect(ctx, x, top, w, 1, color('g'));
  const fill = Math.max(0, Math.min(w, Math.round(w * ratio)));
  rect(ctx, x, top, fill, 1, ratio > 0.6 ? color('l') : ratio > 0.3 ? color('Y') : color('r'));
}

/** 腳下的陰影（兩個疊起來的半透明方塊，湊成橢圓） */
function shadow(ctx: CanvasRenderingContext2D, cx: number, cy: number, half: number): void {
  ctx.fillStyle = 'rgba(0,0,0,0.35)';
  ctx.fillRect(cx - half, cy, half * 2, 2);
  ctx.fillRect(cx - half + 1, cy + 2, half * 2 - 2, 1);
}

interface Drawable {
  y: number;
  draw: () => void;
}

export function render(ctx: CanvasRenderingContext2D, g: Game, selectedId: number | null, daylight = false): void {
  ctx.imageSmoothingEnabled = false;
  const now = performance.now();

  // ── 地形 ──
  for (let y = 0; y < H; y++) {
    for (let x = 0; x < W; x++) {
      const i = y * W + x;
      const t = g.tiles[i];
      const px = x * TILE;
      const py = y * TILE;
      const inside = x > 5 && x < 14 && y > 3 && y < 11;
      const gate = RING.includes(i);
      const ground: ArtName = inside || gate ? 'floor' : GRASS[(x * 7 + y * 13) % 3];
      if (t === 1) {
        drawSprite(ctx, g.structHp[i] < WALL_HP * 0.5 ? 'wallCracked' : 'wall', px, py);
      } else {
        drawSprite(ctx, ground, px, py);
        if (t === 3) drawSprite(ctx, 'house', px, py);
        else if (t === 2) drawSprite(ctx, 'bell', px, py);
        else if (t === 4) drawSprite(ctx, 'barricade', px, py);
      }
      // 受損的城牆與路障顯示耐久條
      if (t === 1 || t === 4) {
        const max = t === 1 ? WALL_HP : BARRICADE_HP;
        if (g.structHp[i] < max) hpBar(ctx, px + 8, py + 2, 12, g.structHp[i] / max);
      }
    }
  }

  // ── 白天：標出缺口與今晚的來襲方向 ──
  if (daylight) {
    for (const i of RING) {
      if (g.tiles[i] === 0) dashedRect(ctx, (i % W) * TILE + 1, Math.floor(i / W) * TILE + 1, TILE - 2, TILE - 2, color('Y'));
    }
    ctx.fillStyle = 'rgba(208, 70, 72, 0.22)';
    for (const side of g.cfg.sides) {
      if (side === 'west') ctx.fillRect(0, 2 * TILE, TILE, 11 * TILE);
      if (side === 'east') ctx.fillRect((W - 1) * TILE, 2 * TILE, TILE, 11 * TILE);
      if (side === 'south') ctx.fillRect(2 * TILE, (H - 1) * TILE, 16 * TILE, TILE);
      if (side === 'north') ctx.fillRect(3 * TILE, 0, 14 * TILE, TILE);
    }
    const bob = Math.floor(now / 350) % 2; // 箭頭輕輕晃動
    for (const side of g.cfg.sides) {
      const marks: [number, number, 0 | 1 | 2 | 3][] =
        side === 'west' ? [[bob, 4 * TILE, 0], [bob, 7 * TILE, 0], [bob, 10 * TILE, 0]]
        : side === 'east' ? [[(W - 1) * TILE - bob, 4 * TILE, 2], [(W - 1) * TILE - bob, 7 * TILE, 2], [(W - 1) * TILE - bob, 10 * TILE, 2]]
        : side === 'south' ? [[5 * TILE, (H - 1) * TILE - bob, 3], [9 * TILE, (H - 1) * TILE - bob, 3], [14 * TILE, (H - 1) * TILE - bob, 3]]
        : [[5 * TILE, bob, 1], [9 * TILE, bob, 1], [14 * TILE, bob, 1]];
      for (const [mx, my, q] of marks) drawSprite(ctx, 'arrow', mx, my, { quarter: q });
    }
  }

  // ── 被選取鎮民的射程圈與移動路線 ──
  const sel = g.villagers.find((v) => v.id === selectedId && v.alive);
  if (sel) {
    circle(ctx, sel.x * TILE, sel.y * TILE, (VILLAGER_STATS[sel.kind].range + sel.rangeBonus) * TILE, color('w'), true);
    let px = sel.x * TILE;
    let py = sel.y * TILE;
    for (const p of sel.path) {
      line(ctx, px, py, p.x * TILE, p.y * TILE, color('w'), 2);
      px = p.x * TILE;
      py = p.y * TILE;
    }
  }

  // ── 單位：依 y 排序，下方的蓋在上方的前面 ──
  const list: Drawable[] = [];
  for (const e of g.enemies) list.push({ y: e.y, draw: () => drawEnemy(ctx, e, g.cfg.disaster, now) });
  for (const v of g.villagers) if (v.alive) list.push({ y: v.y, draw: () => drawVillager(ctx, v, v.id === selectedId, now) });
  list.sort((a, b) => a.y - b.y);
  for (const d of list) d.draw();

  // ── 攻擊與治療特效 ──
  for (const fx of g.effects) {
    const x1 = fx.x1 * TILE;
    const y1 = fx.y1 * TILE - 4;
    const x2 = fx.x2 * TILE;
    const y2 = fx.y2 * TILE - 4;
    if (fx.kind === 'shot') {
      line(ctx, x1, y1, x2, y2, color('Y'));
      rect(ctx, x2 - 1, y2 - 1, 3, 3, color('w'));
    } else if (fx.kind === 'heal') {
      line(ctx, x1, y1, x2, y2, color('l'), 1);
      const lift = Math.round((0.3 - fx.ttl) * 20); // 小十字往上飄
      const cx = Math.round(x2);
      const cy = Math.round(y2) - 10 - lift;
      rect(ctx, cx - 1, cy, 3, 1, color('l'));
      rect(ctx, cx, cy - 1, 1, 3, color('l'));
    } else {
      // 近戰：目標處閃一個白色十字
      const cx = Math.round(x2);
      const cy = Math.round(y2);
      rect(ctx, cx - 2, cy, 5, 1, color('w'));
      rect(ctx, cx, cy - 2, 1, 5, color('w'));
    }
  }

  // ── 光線：夜晚越接近黎明越亮（分階層，不做平滑漸層）；白天略微偏暖 ──
  if (daylight) {
    ctx.fillStyle = 'rgba(218, 212, 94, 0.07)';
  } else {
    const dark = Math.round((0.35 * (1 - g.time / g.nightLength)) * 20) / 20;
    ctx.fillStyle = `rgba(20, 12, 60, ${Math.max(0, dark)})`;
  }
  ctx.fillRect(0, 0, W * TILE, H * TILE);
}

function drawVillager(ctx: CanvasRenderingContext2D, v: Villager, selected: boolean, now: number): void {
  const { face, moving } = motionOf(v, now);
  const cx = Math.round(v.x * TILE);
  const cy = Math.round(v.y * TILE);
  const bob = moving && Math.floor(now / 140) % 2 === 0 ? -1 : 0;
  shadow(ctx, cx, cy + 3, 5);
  drawSprite(ctx, VILLAGER_ART[v.kind], cx - 8, cy - 11 + bob, { flip: face < 0 });
  if (selected) {
    // 白色四角框住被選取的鎮民
    const x0 = cx - 8;
    const y0 = cy - 13;
    const x1 = cx + 7;
    const y1 = cy + 5;
    ctx.fillStyle = color('w');
    const corner = (x: number, y: number, sx: 1 | -1, sy: 1 | -1) => {
      ctx.fillRect(sx > 0 ? x : x - 2, y, 3, 1); // 橫的一小段
      ctx.fillRect(x, sy > 0 ? y : y - 2, 1, 3); // 直的一小段
    };
    corner(x0, y0, 1, 1);
    corner(x1, y0, -1, 1);
    corner(x0, y1, 1, -1);
    corner(x1, y1, -1, -1);
  }
  hpBar(ctx, cx, cy - 15 + bob, 10, v.hp / v.maxHp);
  if (v.fleeTimer > 0) bang(ctx, cx + 5, cy - 20, color('Y')); // 被嚇到逃跑中
}

function drawEnemy(ctx: CanvasRenderingContext2D, e: Enemy, d: Disaster, now: number): void {
  const { face, moving } = motionOf(e, now);
  const cx = Math.round(e.x * TILE);
  const cy = Math.round(e.y * TILE);
  const bob = moving && Math.floor(now / 160) % 2 === 0 ? -1 : 0;
  if (e.kind === 'boss') {
    shadow(ctx, cx, cy + 2, 10);
    drawSprite(ctx, BOSS_ART[d], cx - 16, cy - 26 + bob, { flip: face < 0, scale: 2 });
    hpBar(ctx, cx, cy - 30 + bob, 24, e.hp / e.maxHp);
    return;
  }
  shadow(ctx, cx, cy + 3, e.kind === 'ram' ? 7 : 5);
  drawSprite(ctx, e.kind === 'ram' ? 'ram' : ENEMY_ART[d], cx - 8, cy - 11 + bob, { flip: face < 0 });
  if (e.kind === 'ram' || e.hp < e.maxHp) hpBar(ctx, cx, cy - 15 + bob, e.kind === 'ram' ? 12 : 10, e.hp / e.maxHp);
}

/** 營地的夜景：星空、遠山、帳篷與跳動的營火。畫布為 160×64，由 fitCanvas 放大 */
export function renderCampScene(ctx: CanvasRenderingContext2D, now: number): void {
  ctx.imageSmoothingEnabled = false;
  const Wc = 160;
  const Hc = 64;
  // 天空：由上到下 4 條色帶，帶與帶之間用棋盤格抖色
  const bands = ['#140c1c', '#1d1a3a', '#30346d', '#442434'];
  const bandH = 10;
  for (let i = 0; i < bands.length; i++) {
    rect(ctx, 0, i * bandH, Wc, bandH, bands[i]);
    if (i + 1 < bands.length) {
      ctx.fillStyle = bands[i + 1];
      for (let x = 0; x < Wc; x++) for (let y = 0; y < 2; y++) if ((x + y) % 2 === 0) ctx.fillRect(x, (i + 1) * bandH - 2 + y, 1, 1);
    }
  }
  rect(ctx, 0, 40, Wc, Hc - 40, '#442434');
  // 星星（有的會閃）
  const stars: [number, number][] = [[10, 5], [34, 12], [52, 4], [78, 9], [101, 3], [123, 13], [141, 6], [150, 18], [24, 22], [66, 20], [112, 24]];
  stars.forEach(([x, y], i) => {
    if ((Math.floor(now / 500) + i) % 4 !== 0) rect(ctx, x, y, 1, 1, i % 3 === 0 ? color('Y') : color('w'));
  });
  // 月亮
  rect(ctx, 128, 8, 7, 7, color('w'));
  rect(ctx, 130, 8, 5, 5, color('Y'));
  rect(ctx, 131, 8, 2, 2, color('w'));
  // 遠山
  ctx.fillStyle = '#1d1a3a';
  for (let x = 0; x < Wc; x++) {
    const h = 6 + Math.round(5 * Math.sin(x / 11) + 3 * Math.sin(x / 4.3));
    ctx.fillRect(x, 40 - h, 1, h);
  }
  // 地面
  rect(ctx, 0, 40, Wc, Hc - 40, color('d'));
  ctx.fillStyle = color('l');
  for (const [x, y] of [[8, 46], [30, 55], [48, 44], [90, 52], [118, 47], [140, 57], [70, 60], [20, 60]]) ctx.fillRect(x, y, 1, 1);
  // 帳篷（左）
  for (let i = 0; i < 12; i++) {
    const w = 2 + i * 2;
    rect(ctx, 30 - w / 2, 28 + i, w, 1, i < 11 ? color('b') : color('k'));
  }
  rect(ctx, 28, 36, 4, 4, color('k'));
  rect(ctx, 29, 37, 2, 3, color('p'));
  // 營火：木柴與三層火焰，依時間跳動
  const t = Math.floor(now / 110);
  const fx = 84;
  const fy = 52;
  rect(ctx, fx - 7, fy + 2, 14, 2, color('k'));
  rect(ctx, fx - 6, fy + 1, 12, 2, color('b'));
  const flick = (n: number) => ((t * 7 + n * 13) % 5) - 2; // 偽隨機 -2..2
  for (const [w, h, c, off] of [[9, 12, color('r'), 0], [6, 9, color('o'), 1], [3, 6, color('Y'), 2]] as const) {
    const hh = h + (flick(off) > 0 ? 1 : 0);
    for (let row = 0; row < hh; row++) {
      const ww = Math.max(1, Math.round(w * (1 - row / (hh + 1))));
      rect(ctx, fx - Math.floor(ww / 2) + (row > hh / 2 ? Math.sign(flick(row)) : 0), fy - row, ww, 1, c);
    }
  }
  // 火星往上飄
  for (let i = 0; i < 4; i++) {
    const age = (t + i * 5) % 16;
    rect(ctx, fx - 5 + ((i * 7 + age) % 11), fy - 8 - age, 1, 1, age < 10 ? color('Y') : color('o'));
  }
  // 火光：營火周圍由外而內疊加的階梯式圓形光暈（用一列一列的方塊湊成圓，保持像素感）
  ctx.fillStyle = 'rgba(210, 125, 44, 0.07)';
  for (const r of [26, 19, 12]) {
    for (let dy = -r; dy <= r; dy++) {
      const half = Math.floor(Math.sqrt(r * r - dy * dy));
      ctx.fillRect(fx - half, fy - 6 + Math.floor(dy * 0.6), half * 2, 1);
    }
  }
}
