// 像素繪圖工具：把 art.ts 的文字圖轉成圖片並快取，以及只用整數方塊畫線、畫圓的小函式。
// 所有繪製都關閉平滑，確保每個像素都是銳利的方塊。
import { ART, ArtName, PALETTE, TILE_PX } from './art';

const cache = new Map<ArtName, HTMLCanvasElement>();

/** 取得某張圖（第一次用到時才生成）。 */
export function sprite(name: ArtName): HTMLCanvasElement {
  let c = cache.get(name);
  if (c) return c;
  const rows = ART[name];
  c = document.createElement('canvas');
  c.width = TILE_PX;
  c.height = TILE_PX;
  const g = c.getContext('2d')!;
  rows.forEach((row, y) => {
    for (let x = 0; x < row.length; x++) {
      const ch = row[x];
      if (ch === '.') continue;
      g.fillStyle = PALETTE[ch];
      g.fillRect(x, y, 1, 1);
    }
  });
  cache.set(name, c);
  return c;
}

export interface DrawOpts {
  /** 水平翻轉 */
  flip?: boolean;
  /** 順時針旋轉幾個 90 度 */
  quarter?: 0 | 1 | 2 | 3;
  /** 整數倍放大 */
  scale?: number;
}

/** 在整數座標畫一張圖（左上角為 x, y） */
export function drawSprite(ctx: CanvasRenderingContext2D, name: ArtName, x: number, y: number, o: DrawOpts = {}): void {
  const img = sprite(name);
  const size = TILE_PX * (o.scale ?? 1);
  if (!o.flip && !o.quarter) {
    ctx.drawImage(img, x, y, size, size);
    return;
  }
  ctx.save();
  ctx.translate(x + size / 2, y + size / 2);
  if (o.quarter) ctx.rotate((o.quarter * Math.PI) / 2);
  if (o.flip) ctx.scale(-1, 1);
  ctx.drawImage(img, -size / 2, -size / 2, size, size);
  ctx.restore();
}

export const color = (key: string): string => PALETTE[key];

export function rect(ctx: CanvasRenderingContext2D, x: number, y: number, w: number, h: number, fill: string): void {
  ctx.fillStyle = fill;
  ctx.fillRect(Math.round(x), Math.round(y), w, h);
}

/** 布雷森漢直線：只畫 1 像素方塊。dash > 0 時畫成虛線（每 dash 格亮、dash 格暗） */
export function line(ctx: CanvasRenderingContext2D, x0: number, y0: number, x1: number, y1: number, fill: string, dash = 0): void {
  x0 = Math.round(x0);
  y0 = Math.round(y0);
  x1 = Math.round(x1);
  y1 = Math.round(y1);
  const dx = Math.abs(x1 - x0);
  const dy = -Math.abs(y1 - y0);
  const sx = x0 < x1 ? 1 : -1;
  const sy = y0 < y1 ? 1 : -1;
  let err = dx + dy;
  ctx.fillStyle = fill;
  for (let i = 0; ; i++) {
    if (dash === 0 || Math.floor(i / dash) % 2 === 0) ctx.fillRect(x0, y0, 1, 1);
    if (x0 === x1 && y0 === y1) break;
    const e2 = 2 * err;
    if (e2 >= dy) {
      err += dy;
      x0 += sx;
    }
    if (e2 <= dx) {
      err += dx;
      y0 += sy;
    }
  }
}

/** 中點圓：只畫 1 像素方塊。dashed 時只畫一部分，做出虛線的感覺 */
export function circle(ctx: CanvasRenderingContext2D, cx: number, cy: number, r: number, fill: string, dashed = false): void {
  cx = Math.round(cx);
  cy = Math.round(cy);
  r = Math.round(r);
  if (r < 1) return;
  ctx.fillStyle = fill;
  const plot = (x: number, y: number) => {
    if (dashed && (((x + y) % 4) + 4) % 4 >= 2) return;
    ctx.fillRect(cx + x, cy + y, 1, 1);
  };
  let x = r;
  let y = 0;
  let err = 1 - r;
  while (x >= y) {
    for (const [a, b] of [[x, y], [y, x], [-y, x], [-x, y], [-x, -y], [-y, -x], [y, -x], [x, -y]]) plot(a, b);
    y++;
    if (err < 0) err += 2 * y + 1;
    else {
      x--;
      err += 2 * (y - x) + 1;
    }
  }
}

/** 虛線矩形外框 */
export function dashedRect(ctx: CanvasRenderingContext2D, x: number, y: number, w: number, h: number, fill: string): void {
  ctx.fillStyle = fill;
  for (let i = 0; i < w; i++) {
    if (Math.floor(i / 2) % 2 === 0) {
      ctx.fillRect(x + i, y, 1, 1);
      ctx.fillRect(x + i, y + h - 1, 1, 1);
    }
  }
  for (let j = 0; j < h; j++) {
    if (Math.floor(j / 2) % 2 === 0) {
      ctx.fillRect(x, y + j, 1, 1);
      ctx.fillRect(x + w - 1, y + j, 1, 1);
    }
  }
}

/** 3×5 的像素驚嘆號，用來表示「被嚇到」 */
export function bang(ctx: CanvasRenderingContext2D, x: number, y: number, fill: string): void {
  ctx.fillStyle = fill;
  ctx.fillRect(x + 1, y, 1, 3);
  ctx.fillRect(x + 1, y + 4, 1, 1);
}

/**
 * 把畫布放大成「整數倍」顯示：像素才不會被不均勻地拉伸。
 * 會考慮螢幕的像素密度（手機常是 2 到 3 倍），挑不超過容器寬度的最大整數倍。
 */
export function fitCanvas(canvas: HTMLCanvasElement, container: HTMLElement, pad = 0, maxCssWidth = Infinity): void {
  const dpr = window.devicePixelRatio || 1;
  const avail = Math.min(container.clientWidth - pad, maxCssWidth);
  const scale = Math.max(1, Math.floor((avail * dpr) / canvas.width));
  canvas.style.width = `${(canvas.width * scale) / dpr}px`;
  canvas.style.height = `${(canvas.height * scale) / dpr}px`;
}
