// 《邊境領主》的城鎮地圖繪製：只讀取狀態，不改任何東西。全部用程式畫，不需要圖檔。
import { BuildingId, BUILDING_INFO, ClassId } from './game/data';
import { Game, maxHp } from './game/state';
import { DAY_SECONDS, GATE, inTownArea, isRoad, Live, MAP_H, MAP_W, plotRect, TILE, TOWN } from './game/town';

export const VIEW_W = MAP_W * TILE;
export const VIEW_H = MAP_H * TILE;

export interface ViewState {
  selected: number | null;
  hoverCell: number;
}

// ── 固定的地形：只畫一次 ──
let terrain: HTMLCanvasElement | null = null;

function hash(x: number, y: number, k = 0): number {
  let h = (x * 374761393 + y * 668265263 + k * 2147483647) | 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}

export function isTree(x: number, y: number): boolean {
  if (inTownArea(x, y)) return false;
  if (Math.abs(x - GATE.x) <= 1 && y > TOWN.y1) return false;
  // 城鎮邊緣留一圈空地
  if (x >= TOWN.x0 - 1 && x <= TOWN.x1 + 1 && y >= TOWN.y0 - 1 && y <= TOWN.y1 + 1) return false;
  return hash(x, y, 7) < 0.22;
}

function drawTerrain(): HTMLCanvasElement {
  const c = document.createElement('canvas');
  c.width = VIEW_W;
  c.height = VIEW_H;
  const ctx = c.getContext('2d')!;
  for (let y = 0; y < MAP_H; y++) {
    for (let x = 0; x < MAP_W; x++) {
      const px = x * TILE;
      const py = y * TILE;
      const town = inTownArea(x, y);
      ctx.fillStyle = town ? '#7aa65a' : '#4f7a3a';
      ctx.fillRect(px, py, TILE, TILE);
      // 草叢
      for (let i = 0; i < 3; i++) {
        const r = hash(x, y, i);
        ctx.fillStyle = r < 0.5 ? (town ? '#6c9850' : '#446a32') : town ? '#88b366' : '#5e8c45';
        ctx.fillRect(px + Math.floor(hash(x, y, i + 10) * 14), py + Math.floor(hash(x, y, i + 20) * 14), 2, 2);
      }
      if (isRoad(x, y)) {
        // 窄小徑：橫向與縱向各畫一條，交叉口兩條都畫
        const horiz = !town || (y - TOWN.y0) % 3 === 0;
        const vert = !town ? true : (x - TOWN.x0) % 3 === 0;
        const w = 8;
        const o = (TILE - w) / 2;
        ctx.fillStyle = '#c9a66b';
        if (town && horiz) ctx.fillRect(px, py + o, TILE, w);
        if (vert) ctx.fillRect(px + o, py, w, TILE);
        ctx.fillStyle = '#b8955c';
        for (let i = 0; i < 2; i++) ctx.fillRect(px + o + Math.floor(hash(x, y, i + 30) * (w - 2)), py + o + Math.floor(hash(x, y, i + 40) * (w - 2)), 2, 1);
      }
    }
  }
  // 樹
  for (let y = 0; y < MAP_H; y++) {
    for (let x = 0; x < MAP_W; x++) {
      if (!isTree(x, y)) continue;
      const px = x * TILE + 8 + (hash(x, y, 3) - 0.5) * 4;
      const py = y * TILE + 9;
      ctx.fillStyle = 'rgba(0,0,0,0.22)';
      ctx.beginPath();
      ctx.ellipse(px, py + 6, 6, 2.5, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#5b3a1e';
      ctx.fillRect(px - 1, py + 1, 3, 6);
      ctx.fillStyle = '#2f5d2a';
      ctx.beginPath();
      ctx.arc(px, py - 1, 6.5, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#3f7537';
      ctx.beginPath();
      ctx.arc(px - 2, py - 3, 3.5, 0, Math.PI * 2);
      ctx.fill();
    }
  }
  // 城鎮邊界的矮籬笆（留出每條路的出口）
  ctx.fillStyle = '#8a6a3f';
  const fence = (x: number, y: number, horiz: boolean) => {
    if (horiz) ctx.fillRect(x, y, TILE, 2);
    else ctx.fillRect(x, y, 2, TILE);
  };
  for (let x = TOWN.x0; x <= TOWN.x1; x++) {
    if (!isRoad(x, TOWN.y0 - 0) || (x - TOWN.x0) % 3 !== 0) fence(x * TILE, TOWN.y0 * TILE - 1, true);
    if ((x - TOWN.x0) % 3 !== 0 || x === TOWN.x0 || x === TOWN.x1) fence(x * TILE, (TOWN.y1 + 1) * TILE - 1, true);
  }
  for (let y = TOWN.y0; y <= TOWN.y1; y++) {
    if ((y - TOWN.y0) % 3 !== 0) {
      fence(TOWN.x0 * TILE - 1, y * TILE, false);
      fence((TOWN.x1 + 1) * TILE - 1, y * TILE, false);
    }
  }
  // 城門
  const gx = GATE.x * TILE;
  const gy = (TOWN.y1 + 1) * TILE;
  ctx.fillStyle = '#6b4a2a';
  ctx.fillRect(gx - 2, gy - 10, 3, 14);
  ctx.fillRect(gx + TILE - 1, gy - 10, 3, 14);
  ctx.fillRect(gx - 3, gy - 12, TILE + 6, 3);
  ctx.font = 'bold 7px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.fillStyle = '#fff7d6';
  ctx.fillText('往地城 ↓', gx + TILE / 2, (MAP_H - 0.3) * TILE);
  return c;
}

// ── 建築 ──
const ROOF: Record<BuildingId, string> = {
  guild: '#3b5ba5',
  tavern: '#a0522d',
  inn: '#7a4fa0',
  weapon: '#6f7680',
  armor: '#4f7a62',
  apothecary: '#2f8f7f',
  training: '#b5833a',
  temple: '#d9d4c7',
  house: '#b9473f',
};
const WALL: Partial<Record<BuildingId, string>> = { guild: '#c9c3b5', temple: '#efe9dc' };

function drawBuilding(ctx: CanvasRenderingContext2D, g: Game, cell: number, dark: number, hover: boolean): void {
  const b = g.grid[cell]!;
  const r = plotRect(cell);
  const x = r.x * TILE;
  const y = r.y * TILE;
  const s = TILE * 2;
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  ctx.fillRect(x + 4, y + s - 3, s - 4, 4);
  const newBuild = b.building > 0 && b.lv === 1;
  if (newBuild) {
    // 工地：地基與鷹架
    ctx.fillStyle = '#9c7b52';
    ctx.fillRect(x + 3, y + 18, s - 6, 12);
    ctx.strokeStyle = '#6b4a2a';
    ctx.lineWidth = 1.5;
    ctx.strokeRect(x + 4.5, y + 6.5, s - 9, 23);
    ctx.beginPath();
    ctx.moveTo(x + 4.5, y + 6.5);
    ctx.lineTo(x + s - 4.5, y + 29.5);
    ctx.moveTo(x + s - 4.5, y + 6.5);
    ctx.lineTo(x + 4.5, y + 29.5);
    ctx.stroke();
  } else {
    ctx.fillStyle = WALL[b.id] ?? '#e8dcc0';
    ctx.fillRect(x + 3, y + 13, s - 6, 17);
    ctx.fillStyle = ROOF[b.id];
    ctx.beginPath();
    ctx.moveTo(x + 0.5, y + 14);
    ctx.lineTo(x + s / 2, y + 2);
    ctx.lineTo(x + s - 0.5, y + 14);
    ctx.closePath();
    ctx.fill();
    ctx.fillStyle = 'rgba(0,0,0,0.18)';
    ctx.beginPath();
    ctx.moveTo(x + s / 2, y + 2);
    ctx.lineTo(x + s - 0.5, y + 14);
    ctx.lineTo(x + s / 2, y + 14);
    ctx.closePath();
    ctx.fill();
    // 門與窗
    ctx.fillStyle = '#5b3a1e';
    ctx.fillRect(x + 13, y + 22, 6, 8);
    ctx.fillStyle = dark > 0.15 ? '#ffd76a' : '#6d8fb5';
    ctx.fillRect(x + 6, y + 17, 4, 4);
    ctx.fillRect(x + 22, y + 17, 4, 4);
    if (b.id === 'guild') {
      ctx.fillStyle = '#5b3a1e';
      ctx.fillRect(x + s / 2, y - 6, 1, 9);
      ctx.fillStyle = '#d33c3c';
      ctx.fillRect(x + s / 2 + 1, y - 6, 6, 4);
    }
  }
  ctx.font = '10px system-ui, "Apple Color Emoji", "Segoe UI Emoji", sans-serif';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(BUILDING_INFO[b.id].icon, x + s / 2, y + (newBuild ? 18 : 10));
  // 等級點點
  const lv = newBuild ? 0 : b.lv;
  for (let i = 0; i < lv; i++) {
    ctx.fillStyle = '#ffd76a';
    ctx.fillRect(x + s - 6 - i * 4, y + s - 3, 3, 3);
  }
  if (b.building > 0) {
    tag(ctx, `🔨${b.building}天`, x + s / 2, y + s + 3, '#fff7d6');
  }
  if (hover) {
    ctx.strokeStyle = 'rgba(255,247,214,0.9)';
    ctx.lineWidth = 1;
    ctx.strokeRect(x + 0.5, y + 0.5, s - 1, s - 1);
  }
  ctx.textBaseline = 'alphabetic';
}

function tag(ctx: CanvasRenderingContext2D, text: string, x: number, y: number, color: string): void {
  ctx.font = 'bold 7px system-ui, sans-serif';
  ctx.textAlign = 'center';
  ctx.lineWidth = 2;
  ctx.strokeStyle = 'rgba(0,0,0,0.75)';
  ctx.strokeText(text, x, y);
  ctx.fillStyle = color;
  ctx.fillText(text, x, y);
}

// ── 人物 ──
const BODY: Record<ClassId, string> = {
  lord: '#c9a227',
  warrior: '#b03a2e',
  archer: '#2e8b57',
  mage: '#5b4bb7',
  priest: '#e8e8f0',
  rogue: '#3d4352',
};
const HAIR = ['#3b2a1a', '#7a4a1f', '#d9b25a', '#2a2a2a', '#a33b20', '#cfcfcf'];

function drawPerson(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  cls: ClassId,
  id: number,
  face: number,
  t: number,
  moving: boolean,
  swing: boolean,
): void {
  const bob = moving ? Math.sin(t * 14 + id) : 0;
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  ctx.beginPath();
  ctx.ellipse(x, y + 1, 4.5, 1.8, 0, 0, Math.PI * 2);
  ctx.fill();
  // 腳
  ctx.fillStyle = '#3a2c20';
  ctx.fillRect(x - 3, y - 3 + (bob > 0 ? -1 : 0), 2, 3);
  ctx.fillRect(x + 1, y - 3 + (bob < 0 ? -1 : 0), 2, 3);
  // 身體
  ctx.fillStyle = BODY[cls];
  ctx.fillRect(x - 3.5, y - 9, 7, 7);
  if (cls === 'priest') {
    ctx.fillStyle = '#d4a017';
    ctx.fillRect(x - 0.5, y - 8, 1, 5);
    ctx.fillRect(x - 2, y - 7, 4, 1);
  }
  // 頭
  ctx.fillStyle = '#f1c9a5';
  ctx.beginPath();
  ctx.arc(x, y - 12, 3.2, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = cls === 'mage' ? '#3a2f7a' : cls === 'rogue' ? '#22262f' : HAIR[id % HAIR.length];
  if (cls === 'mage') {
    ctx.beginPath();
    ctx.moveTo(x - 4.5, y - 13);
    ctx.lineTo(x, y - 21);
    ctx.lineTo(x + 4.5, y - 13);
    ctx.closePath();
    ctx.fill();
  } else ctx.fillRect(x - 3.2, y - 15.5, 6.4, 2.5);
  if (cls === 'lord') {
    ctx.fillStyle = '#ffd76a';
    ctx.fillRect(x - 3, y - 17, 6, 2);
    ctx.fillRect(x - 3, y - 19, 1, 2);
    ctx.fillRect(x - 0.5, y - 19.5, 1, 2.5);
    ctx.fillRect(x + 2, y - 19, 1, 2);
  }
  // 眼睛
  ctx.fillStyle = '#222';
  ctx.fillRect(x + face * 1.2 - 0.5, y - 12.5, 1, 1);
  // 武器
  const wx = x + face * 5;
  const lift = swing ? -3 : 0;
  ctx.strokeStyle = '#d9d9d9';
  ctx.lineWidth = 1.2;
  ctx.beginPath();
  if (cls === 'warrior' || cls === 'lord') {
    ctx.moveTo(wx, y - 5 + lift);
    ctx.lineTo(wx + face * (swing ? 6 : 1), y - 13 + lift);
  } else if (cls === 'rogue') {
    ctx.moveTo(wx, y - 5);
    ctx.lineTo(wx + face * (swing ? 5 : 2), y - 8 + lift);
  } else if (cls === 'archer') {
    ctx.strokeStyle = '#8a5a2b';
    ctx.arc(wx, y - 8, 4.5, face > 0 ? -1.2 : Math.PI - 1.2 + 0.0, face > 0 ? 1.2 : Math.PI + 1.2);
  } else {
    ctx.strokeStyle = '#8a5a2b';
    ctx.moveTo(wx, y - 1);
    ctx.lineTo(wx, y - 15);
  }
  ctx.stroke();
  if (cls === 'mage' || cls === 'priest') {
    ctx.fillStyle = cls === 'mage' ? (swing ? '#ff9de6' : '#9fd3ff') : '#ffe9a8';
    ctx.beginPath();
    ctx.arc(wx, y - 16, swing ? 2.5 : 1.8, 0, Math.PI * 2);
    ctx.fill();
  }
}

function hpBar(ctx: CanvasRenderingContext2D, x: number, y: number, ratio: number, color: string): void {
  ctx.fillStyle = 'rgba(0,0,0,0.6)';
  ctx.fillRect(x - 7, y, 14, 2.5);
  ctx.fillStyle = ratio < 0.35 ? '#e5533d' : color;
  ctx.fillRect(x - 7, y, 14 * Math.max(0, Math.min(1, ratio)), 2.5);
}

const MON_COLOR = ['#5f9e3a', '#8a6a3f', '#7a7f88', '#7c4fa0', '#b23a3a'];

function drawMonster(ctx: CanvasRenderingContext2D, m: Live['monsters'][number], t: number): void {
  const tier = Math.min(MON_COLOR.length - 1, Math.floor((m.rank - 1) / 3));
  const lunge = t - m.swing < 0.15 ? 2 : 0;
  const wob = Math.sin(t * 5 + m.id) * 0.6;
  const x = m.x;
  const y = m.y - lunge * 0.5;
  ctx.fillStyle = 'rgba(0,0,0,0.25)';
  ctx.beginPath();
  ctx.ellipse(x, y + 1, 6, 2, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = MON_COLOR[tier];
  ctx.beginPath();
  ctx.ellipse(x, y - 5 + wob, 6.5, 6 - wob * 0.5, 0, 0, Math.PI * 2);
  ctx.fill();
  if (tier >= 1) {
    ctx.fillStyle = '#e8e0c8';
    ctx.beginPath();
    ctx.moveTo(x - 5, y - 9);
    ctx.lineTo(x - 3, y - 14);
    ctx.lineTo(x - 2, y - 9);
    ctx.moveTo(x + 5, y - 9);
    ctx.lineTo(x + 3, y - 14);
    ctx.lineTo(x + 2, y - 9);
    ctx.fill();
  }
  ctx.fillStyle = '#fff';
  ctx.fillRect(x - 3.5, y - 7, 3, 3);
  ctx.fillRect(x + 0.5, y - 7, 3, 3);
  ctx.fillStyle = tier >= 3 ? '#ff3b3b' : '#111';
  ctx.fillRect(x - 2.5, y - 6, 1.5, 1.5);
  ctx.fillRect(x + 1.5, y - 6, 1.5, 1.5);
  if (m.hp < m.maxHp) hpBar(ctx, x, y - 15, m.hp / m.maxHp, '#e5a33d');
}

/** 日夜：0 是白天，接近 1 是深夜 */
export function darkness(time: number): number {
  const f = time / DAY_SECONDS;
  if (f < 0.1) return 0.45 * (1 - f / 0.1);
  if (f > 0.78) return 0.45 * Math.min(1, (f - 0.78) / 0.18);
  return 0;
}

export function drawTown(ctx: CanvasRenderingContext2D, g: Game, live: Live, view: ViewState): void {
  if (!terrain) terrain = drawTerrain();
  const t = live.clock;
  const dark = darkness(g.time);
  ctx.imageSmoothingEnabled = false;
  ctx.drawImage(terrain, 0, 0);

  // 空地
  for (let cell = 0; cell < g.grid.length; cell++) {
    if (g.grid[cell]) continue;
    const r = plotRect(cell);
    ctx.strokeStyle = cell === view.hoverCell ? 'rgba(255,247,214,0.9)' : 'rgba(255,255,255,0.22)';
    ctx.setLineDash([2, 2]);
    ctx.lineWidth = 1;
    ctx.strokeRect(r.x * TILE + 2.5, r.y * TILE + 2.5, TILE * 2 - 5, TILE * 2 - 5);
    ctx.setLineDash([]);
  }

  // 依 y 排序畫建築、人物、魔物，前後關係才會對
  type D = { y: number; draw: () => void };
  const ds: D[] = [];
  g.grid.forEach((b, cell) => {
    if (!b) return;
    const r = plotRect(cell);
    ds.push({ y: (r.y + 2) * TILE - 1, draw: () => drawBuilding(ctx, g, cell, dark, cell === view.hoverCell) });
  });
  for (const u of live.units) {
    if (u.goal.type === 'inside') continue;
    const leaving = u.goal.type === 'leave';
    const a = leaving ? undefined : u.visitor ? g.visitors.find((v) => v.id === u.id) : g.members.find((m) => m.id === u.id);
    ds.push({
      y: u.y,
      draw: () => {
        if (view.selected === u.id) {
          ctx.strokeStyle = '#ffd76a';
          ctx.lineWidth = 1.2;
          ctx.beginPath();
          ctx.ellipse(u.x, u.y + 1, 7, 3, 0, 0, Math.PI * 2);
          ctx.stroke();
        }
        ctx.globalAlpha = u.visitor ? 0.85 : 1;
        drawPerson(ctx, u.x, u.y, u.cls, u.id, u.face, t, u.path.length > 0 || u.goal.type === 'hunt', t - u.swing < 0.18);
        ctx.globalAlpha = 1;
        if (a && a.hp < maxHp(a)) hpBar(ctx, u.x, u.y - 24, a.hp / maxHp(a), '#5fd16f');
        if (u.visitor && !leaving) tag(ctx, '？', u.x + 6, u.y - 18, '#ffd76a');
        if (u.downed) tag(ctx, '💫', u.x, u.y - 26, '#fff');
      },
    });
  }
  for (const m of live.monsters) ds.push({ y: m.y, draw: () => drawMonster(ctx, m, t) });
  ds.sort((a, b) => a.y - b.y);
  for (const d of ds) d.draw();

  // 夜晚
  if (dark > 0) {
    ctx.fillStyle = `rgba(15,20,45,${dark})`;
    ctx.fillRect(0, 0, VIEW_W, VIEW_H);
    // 建築的窗光
    ctx.globalCompositeOperation = 'lighter';
    g.grid.forEach((b, cell) => {
      if (!b || (b.building > 0 && b.lv === 1)) return;
      const r = plotRect(cell);
      const cx = r.x * TILE + TILE;
      const cy = r.y * TILE + TILE + 6;
      const grad = ctx.createRadialGradient(cx, cy, 2, cx, cy, 22);
      grad.addColorStop(0, `rgba(255,190,90,${dark * 0.5})`);
      grad.addColorStop(1, 'rgba(255,190,90,0)');
      ctx.fillStyle = grad;
      ctx.fillRect(cx - 22, cy - 22, 44, 44);
    });
    ctx.globalCompositeOperation = 'source-over';
  }

  // 飄字（不受夜色影響）
  for (const f of live.fx) {
    ctx.globalAlpha = Math.max(0, 1 - f.t / 1.2);
    tag(ctx, f.text, f.x, f.y - f.t * 14, f.color);
  }
  ctx.globalAlpha = 1;
}
