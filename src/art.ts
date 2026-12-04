// 像素美術資料：每張圖是 16 行、每行 16 個字元，字元對應 PALETTE 的顏色，「.」是透明。
// 純資料、不依賴畫面，方便用測試檢查格式。調色盤取自 DawnBringer 16 色的精神，讓所有圖用同一組顏色。

export const PALETTE: Record<string, string> = {
  k: '#140c1c', // 輪廓（近黑紫）
  p: '#442434', // 深紫
  n: '#30346d', // 深藍
  g: '#4e4a4e', // 深灰
  b: '#854c30', // 棕
  d: '#346524', // 深綠
  r: '#d04648', // 紅
  y: '#757161', // 橄欖灰
  u: '#597dce', // 藍
  o: '#d27d2c', // 橘
  s: '#8595a1', // 鋼灰
  l: '#6daa2c', // 亮綠
  f: '#d2aa99', // 膚色
  c: '#6dc2ca', // 青
  Y: '#dad45e', // 黃
  w: '#deeed6', // 近白
};

export const TILE_PX = 16;

export type ArtName =
  | 'militia' | 'archer' | 'healer'
  | 'zombie' | 'wolf' | 'soldier' | 'demon' | 'ram'
  | 'bossUndead' | 'bossWolf' | 'bossSiege' | 'bossBlood'
  | 'grass1' | 'grass2' | 'grass3' | 'floor' | 'wall' | 'wallCracked' | 'barricade' | 'house' | 'bell'
  | 'arrow';


// ───────── 地形生成器：用程式生成規則的圖樣，避免手寫長字串出錯 ─────────
type Grid = string[][];
const blank = (ch: string): Grid => Array.from({ length: TILE_PX }, () => Array<string>(TILE_PX).fill(ch));
const rows = (g: Grid): string[] => g.map((r) => r.join(''));

/** 單色底，加上零星的點綴 */
function speckled(base: string, spots: [number, number, string][]): string[] {
  const g = blank(base);
  for (const [x, y, c] of spots) g[y][x] = c;
  return rows(g);
}

/** 石磚牆：外框、四道磚帶、交錯的垂直縫，可選的裂痕 */
function wallArt(cracked: boolean): string[] {
  const g = blank('s');
  for (let i = 0; i < TILE_PX; i++) {
    g[0][i] = g[TILE_PX - 1][i] = g[i][0] = g[i][TILE_PX - 1] = 'k';
  }
  for (let x = 1; x < TILE_PX - 1; x++) g[1][x] = 'w'; // 頂部高光
  for (const y of [3, 7, 11]) for (let x = 1; x < TILE_PX - 1; x++) g[y][x] = 'g'; // 水平灰縫
  const bands: [number, number, number[]][] = [
    [1, 2, [8]],
    [4, 6, [4, 12]],
    [8, 10, [8]],
    [12, 14, [4, 12]],
  ];
  for (const [y0, y1, joints] of bands) for (const x of joints) for (let y = y0; y <= y1; y++) g[y][x] = 'g';
  if (cracked) {
    for (const [x, y] of [[6, 4], [7, 5], [7, 6], [8, 7], [8, 8], [9, 9], [9, 10], [10, 11], [5, 3], [11, 12]]) g[y][x] = 'k';
  }
  return rows(g);
}

/** 路障：四根削尖的木樁，中間釘兩道橫木 */
function barricadeArt(): string[] {
  const g = blank('.');
  for (const x0 of [1, 5, 9, 13]) {
    g[1][x0 + 1] = 's'; // 尖端
    g[2][x0 + 1] = 'k';
    for (let y = 3; y <= 14; y++) {
      g[y][x0] = 'k';
      g[y][x0 + 1] = 'b';
      g[y][x0 + 2] = 'k';
    }
  }
  for (const y of [5, 9]) {
    for (let x = 0; x < TILE_PX; x++) {
      g[y - 1][x] = 'k';
      g[y][x] = 'o';
      g[y + 1][x] = 'b';
      g[y + 2][x] = 'k';
    }
  }
  return rows(g);
}

export const ART: Record<ArtName, string[]> = {
  // ───────── 鎮民 ─────────
  militia: [
    '................',
    '.....kkkkkk.....',
    '....kssssssk....',
    '....ksswsssk....',
    '....kffffffk....',
    '....kfkffkfk....',
    '.....kffffk.....',
    '....kuuuuuuk.s..',
    '...kkuuwwuukks..',
    '...kfuuwwuuffks.',
    '...kfuuuuuukfks.',
    '....kuuuuuuk.k..',
    '....kbbkkbbk....',
    '....kbbk.kbbk...',
    '....kkkk.kkkk...',
    '................',
  ],
  archer: [
    '................',
    '.....kkkkk......',
    '....kdddddk.....',
    '...kdddlldddk...',
    '...kddffffddk.b.',
    '...kdkffkfdk.b..',
    '....kffffffk.b..',
    '....kddddddkb.s.',
    '...kdddddddkb.s.',
    '...kfdllllfkb.s.',
    '...kkdddddkkb.s.',
    '....kbbkkbbk.b..',
    '....kbbk.kbbk...',
    '....kkkk.kkkk...',
    '................',
    '................',
  ],
  healer: [
    '..............Y.',
    '.....kkkkkk..YYY',
    '....kwwwwwwk..b.',
    '...kwwffffwwk.b.',
    '...kwkffkfwk..b.',
    '....kffffffk..b.',
    '....kwwwwwwk..b.',
    '...kwwYYYYwwk.b.',
    '...kwwwYYwwwk.b.',
    '...kfwwwwwwfkkb.',
    '...kwwwwwwwwk.b.',
    '...kwwwwwwwwwk..',
    '...kwwwwwwwwwk..',
    '....kkkkkkkkk...',
    '................',
    '................',
  ],
  // ───────── 敵人 ─────────
  zombie: [
    '................',
    '......kkkk......',
    '.....kllllk.....',
    '....kllkllk.....',
    '....klrllrlk....',
    '....kllkkllk....',
    '.....kllllk.....',
    '...kkddddddkk...',
    '..klkdddddk.lk..',
    '..kllkddddk.llk.',
    '...kk.kddk.kkk..',
    '.....kddddk.....',
    '.....kd..dk.....',
    '.....kd..dk.....',
    '....kkk..kkk....',
    '................',
  ],
  wolf: [
    '................',
    '................',
    '.........k..k...',
    '........kskksk..',
    '.......kssssssk.',
    '..kk..ksswkssskk',
    '.ksskksssssskrk.',
    'kssssssssssskkk.',
    '.kssssssssssk...',
    '.kskssssssksk...',
    '.ksk.kssk.ksk...',
    '.kk..kk.kk.kk...',
    '................',
    '................',
    '................',
    '................',
  ],
  soldier: [
    '.....s..........',
    '.....s.kkkk.....',
    '.....s.krrrrk...',
    '.....skrrrrrrk..',
    '.....s.kffffk...',
    '.....s.kfkkfk...',
    '....kkkkkkkkkk..',
    '...kkrrrrrrrrkk.',
    '...kfrryyyyrrfk.',
    '...kfrrrrrrrrfk.',
    '....krrrrrrrrk..',
    '....kkbbkkbbkk..',
    '.....kbbk.kbbk..',
    '.....kkkk.kkkk..',
    '................',
    '................',
  ],
  demon: [
    '..k..........k..',
    '.kwk.kkkkkk.kwk.',
    '..kkkrrrrrrkkk..',
    '...krrYrrYrrk...',
    '...krrrrrrrrk...',
    '...krrkwwkrrk...',
    '....krrrrrrk....',
    '...kkppppppkk...',
    '..krkppppppkrk..',
    '..krkppppppkrk..',
    '...kk.kppk.kk...',
    '.....kpppk......',
    '.....kp.pk......',
    '....kkk.kkk.....',
    '................',
    '................',
  ],
  ram: [
    '................',
    '................',
    '................',
    '................',
    '................',
    '....kkkkkkkkkk..',
    '...kbbbbbbbbbsk.',
    '..kbbbbbbbbbbssk',
    '..kbbbbbbbbbbssk',
    '...kbbbbbbbbbsk.',
    '....kkkkkkkkkk..',
    '...kyyk....kyyk.',
    '..kyggyk..kyggyk',
    '..kyggyk..kyggyk',
    '...kyyk....kyyk.',
    '....kk......kk..',
  ],
  // ───────── 首領（以 2 倍大小繪製）─────────
  bossUndead: [
    '....Y.Y.Y.Y.Y...',
    '....YYYYYYYYY...',
    '.....kkkkkkk....',
    '....kwwwwwwwk...',
    '...kwwkwwwkwwk..',
    '...kwwrwwwrwwk..',
    '...kwwwkkkwwwk..',
    '....kwkwkwkwk...',
    '...kppppppppk...',
    '..kppnppppnppk..',
    '..kppnppppnppk..',
    '..kpppppppppk...',
    '..kpppnnnpppk...',
    '...kppnnnnppk...',
    '....kkkkkkkk....',
    '................',
  ],
  bossWolf: [
    '....Y.Y.Y.......',
    '....YYYYY.k..k..',
    '.........kskksk.',
    '........kssssssk',
    '..kk...ksswksssk',
    '.ksskkksssssskrk',
    'kssssssssssssskk',
    'ksssssssssssssk.',
    '.kssssssssssssk.',
    '.ksksssssssksk..',
    '.ksksssssssksk..',
    '.ksk.ksssk.ksk..',
    '.kk..kk.kk.kk...',
    '................',
    '................',
    '................',
  ],
  bossSiege: [
    '.......rr.......',
    '......krrk......',
    '.....kssssk.....',
    '....kssssssk....',
    '....ksskksswk...',
    '....kssssssk....',
    '...kkkkkkkkkk...',
    '..kssrrrrrrssk..',
    '..ksrryyyyrrsk..',
    '..ksrrryyrrrsk..',
    '..kfsrrrrrrsfk..',
    '...kkkrrrrkkk...',
    '....kbbkkbbk....',
    '....kbbk.kbbk...',
    '....kkkk.kkkk...',
    '................',
  ],
  bossBlood: [
    '.k............k.',
    'kwk..kkkkkk..kwk',
    'kwkkkrrrrrrkkkwk',
    '.kkkrrYrrYrrkkk.',
    '...krrrrrrrrk...',
    '...krrkwwkrrk...',
    '..kkkrrrrrrkkk..',
    '.krrkppppppkrrk.',
    'krrrkppYYppkrrrk',
    'krrrkppppppkrrrk',
    '.kkk.kppppk.kkk.',
    '.....kppppk.....',
    '.....kp..pk.....',
    '....kkk..kkk....',
    '................',
    '................',
  ],
  // ───────── 地形 ─────────
  grass1: speckled('d', [[7, 1, 'l'], [12, 3, 'l'], [3, 4, 'l'], [9, 6, 'l'], [2, 8, 'l'], [14, 8, 'l'], [5, 11, 'l'], [4, 14, 'l'], [12, 14, 'l']]),
  grass2: speckled('d', [[14, 1, 'l'], [5, 2, 'l'], [2, 4, 'l'], [10, 4, 'l'], [6, 7, 'l'], [1, 9, 'l'], [14, 9, 'l'], [10, 11, 'l'], [4, 13, 'l'], [9, 15, 'l']]),
  grass3: speckled('d', [[3, 1, 'l'], [11, 2, 'l'], [1, 5, 'l'], [14, 5, 'l'], [6, 7, 'l'], [9, 9, 'l'], [2, 11, 'l'], [14, 11, 'l'], [7, 13, 'l']]),
  floor: speckled('y', [[3, 2, 'g'], [11, 3, 'g'], [1, 5, 'g'], [9, 6, 'g'], [5, 9, 'g'], [13, 10, 'g'], [1, 12, 'g'], [8, 13, 'g']]),
  wall: wallArt(false),
  wallCracked: wallArt(true),
  barricade: barricadeArt(),
  house: [
    '................',
    '.....kkkkkk.....',
    '...kkrrrrrrkk...',
    '..krrrrrrrrrrk..',
    '.krrrrrrrrrrrrk.',
    'krrrrrrrrrrrrrrk',
    'kkkkkkkkkkkkkkkk',
    'kffffffffffffffk',
    'kffuuffffffuuffk',
    'kffuuffffffuuffk',
    'kffffffkkffffffk',
    'kfffffkbbkfffffk',
    'kfffffkbbkfffffk',
    'kfffffkbYkfffffk',
    'kkkkkkkkkkkkkkkk',
    '................',
  ],
  bell: [
    '................',
    '.......kk.......',
    '......kYYk......',
    '.....kYYYYk.....',
    '....kYYwYYYk....',
    '....kYYwYYYk....',
    '...kYYYYYYYYk...',
    '...kYYYYYYYYk...',
    '..kYYYYYYYYYYk..',
    '..kkkkkkkkkkkk..',
    '.....kkYYkk.....',
    '....kbbbbbbk....',
    '...kbbbbbbbbk...',
    '..kkkkkkkkkkkk..',
    '................',
    '................',
  ],
  arrow: [
    '................',
    '................',
    '................',
    '................',
    '.....r..........',
    '.....rr.........',
    '.....rrr........',
    '.....rrrr.......',
    '.....rrrrr......',
    '.....rrrr.......',
    '.....rrr........',
    '.....rr.........',
    '.....r..........',
    '................',
    '................',
    '................',
  ],
};
