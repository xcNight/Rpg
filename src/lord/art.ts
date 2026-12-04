/// <reference types="vite/client" />
// 自製美術圖的讀取。圖放在 src/lord/art/ 底下（規格見 docs/lord-art.md），建置時自動收進來；
// 找不到的圖回傳 null，由 render.ts 改用程式畫的圖形，所以可以分批換圖。

/** 建置時就知道有哪些圖（沒有任何圖時是空的） */
const urls = import.meta.glob('./art/**/*.png', { eager: true, query: '?url', import: 'default' }) as Record<string, string>;

export interface Art {
  img: HTMLImageElement;
  /** 1 倍（一格 16 像素）或 2 倍（檔名有 @2x，一格 32 像素） */
  scale: number;
}

const arts = new Map<string, Art>();
let version = 0;

for (const [path, url] of Object.entries(urls)) {
  const m = path.match(/^\.\/art\/(.+?)(@2x)?\.png$/i);
  if (!m) continue;
  const img = new Image();
  img.onload = () => version++;
  img.src = url;
  arts.set(m[1].toLowerCase(), { img, scale: m[2] ? 2 : 1 });
}

/** 每載入一張圖就加一，地面快取靠這個知道要重畫 */
export function artVersion(): number {
  return version;
}
export function artCount(): number {
  return arts.size;
}

/** 取一張已經載入好的圖，例如 art('buildings/tavern_lv1') */
export function art(key: string): Art | null {
  const a = arts.get(key);
  return a && a.img.complete && a.img.naturalWidth > 0 ? a : null;
}

/** 有變化版的圖（tree、tree-2、tree-3……）：依 seed 挑一張 */
export function variant(key: string, seed: number): Art | null {
  const list: Art[] = [];
  const base = art(key);
  if (base) list.push(base);
  for (let i = 2; i < 10; i++) {
    const a = art(`${key}-${i}`);
    if (a) list.push(a);
    else if (!arts.has(`${key}-${i}`)) break;
  }
  return list.length ? list[Math.abs(Math.floor(seed)) % list.length] : null;
}

/** 動畫：一列正方形的畫面，格數 = 寬 ÷ 高 */
export function frames(a: Art): number {
  return Math.max(1, Math.floor(a.img.width / a.img.height));
}

/**
 * 畫一格動畫：腳底（畫面底部中央）對準 (x, y)。
 * flip 會左右翻轉；lying 會把人轉 90 度躺平（沒有倒地圖時用）。
 */
export function drawFrame(ctx: CanvasRenderingContext2D, a: Art, frame: number, x: number, y: number, flip: boolean, lying = false): void {
  const fh = a.img.height;
  const n = frames(a);
  const f = ((frame % n) + n) % n;
  const w = fh / a.scale;
  const h = fh / a.scale;
  ctx.save();
  ctx.translate(x, y);
  if (lying) {
    ctx.translate(h / 2, -w / 4);
    ctx.rotate(-Math.PI / 2);
  }
  if (flip) ctx.scale(-1, 1);
  ctx.drawImage(a.img, f * fh, 0, fh, fh, -w / 2, -h, w, h);
  ctx.restore();
}

/** 地面：一列 16×16 的變化版，依 seed 挑一格畫在 (px, py) */
export function drawTile(ctx: CanvasRenderingContext2D, a: Art, seed: number, px: number, py: number, w = 16, h = 16): void {
  const tw = 16 * a.scale;
  const th = a.img.height;
  const n = Math.max(1, Math.floor(a.img.width / tw));
  const f = Math.abs(Math.floor(seed)) % n;
  ctx.drawImage(a.img, f * tw, 0, tw, th, px, py, w, h);
}

/** 裝飾與建築：圖片的底部中央對準 (cx, bottom) */
export function drawAnchored(ctx: CanvasRenderingContext2D, a: Art, cx: number, bottom: number): void {
  const w = a.img.width / a.scale;
  const h = a.img.height / a.scale;
  ctx.drawImage(a.img, cx - w / 2, bottom - h, w, h);
}

/** 冒險者的圖：有變化版（warrior-2_idle……）就依 id 分配 */
export function unitArtBase(cls: string, id: number): string | null {
  const bases: string[] = [];
  if (art(`units/${cls}_idle`)) bases.push(cls);
  for (let i = 2; i < 10; i++) {
    if (art(`units/${cls}-${i}_idle`)) bases.push(`${cls}-${i}`);
    else if (!arts.has(`units/${cls}-${i}_idle`)) break;
  }
  return bases.length ? bases[id % bases.length] : null;
}
