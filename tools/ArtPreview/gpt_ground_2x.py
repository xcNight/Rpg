"""
把 ChatGPT 生成的「地面＋裝飾」圖（tools/ArtPreview/sources/gpt_ground_2026-12-29.png）整理成遊戲用的 32 格像素圖。

那張圖的版面：左半是 4 列地面（草地、野外草地、泥土、石板路），每格約 256×256，第 4 欄只有半格；
右半是洋紅色背景上的樹、針葉樹、石頭、花、路牌。每個「像素」約 8×8。

處理：整張收斂成 40 色 → 每個 8×8 色塊取最常見的顏色縮成 1 像素 → 地面每格 32×32、修掉格子外圍的淺色框線
→ 裝飾去掉洋紅色背景。輸出檔名結尾加 @2x。

用法：python3 -I tools/ArtPreview/gpt_ground_2x.py 來源.png 輸出資料夾
（只適用這一張的版面；之後的圖版面不同時，照這支改座標。）
"""
import sys, os
import numpy as np
from PIL import Image
from collections import Counter
src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
im = Image.open(src).convert('RGB')
# 整張先收斂成 40 色，避免每格顏色飄來飄去
pal = im.quantize(colors=40, method=Image.MEDIANCUT, dither=Image.NONE)
P = pal.getpalette()[:120]
Q = np.array(pal)
def color(i): return tuple(P[i*3:i*3+3]) + (255,)
def down(x0, y0, w, h, n_w, n_h):
    """把 (x0,y0,w,h) 這塊縮成 n_w×n_h：每個像素塊取最常見的顏色"""
    o = Image.new('RGBA', (n_w, n_h))
    for j in range(n_h):
        for i in range(n_w):
            a = Q[y0 + j*h//n_h + 1: y0 + (j+1)*h//n_h - 1, x0 + i*w//n_w + 1: x0 + (i+1)*w//n_w - 1]
            o.putpixel((i, j), color(Counter(a.ravel().tolist()).most_common(1)[0][0]))
    return o
rows = [(0, 255), (255, 510), (510, 765), (765, 1024)]
cols = [(0, 256), (256, 512), (512, 768)]
names = ['grass', 'grass_wild', 'dirt', 'road']
tiles = {}
for (y0, y1), n in zip(rows, names):
    tiles[n] = [down(x0, y0, x1 - x0, y1 - y0, 32, 32) for x0, x1 in cols]
# 有花的草地：第 4 欄只有半格，把花搬到第 1 格上
part = down(768, 0, 120, 255, 15, 32)
flower = tiles['grass'][0].copy()
for y in range(11, 20):
    for x in range(3, 11):
        p = part.getpixel((x, y))
        if p[0] > p[1] + 30:  # 紅色或黃色花瓣
            flower.putpixel((x + 10, y), p)
tiles['grass'].append(flower)
for n, ts in tiles.items():
    s = Image.new('RGBA', (32 * len(ts), 32))
    for i, t in enumerate(ts):
        s.paste(t, (32 * i, 0))
    s.save(os.path.join(out, n + '@2x.png'))
# 裝飾：去掉洋紅色背景，找出每個物件的範圍
rgb = np.array(im).astype(int)
mag = (rgb[:, :, 0] > 200) & (rgb[:, :, 1] < 80) & (rgb[:, :, 2] > 200)
objs = {'tree': (900, 70, 1130, 385), 'tree-2': (1130, 110, 1340, 385), 'tree-3': (1340, 130, 1520, 385),
        'tree_forest': (905, 460, 1150, 930), 'rock': (1150, 560, 1350, 720), 'flower': (1395, 540, 1480, 660), 'sign': (1365, 740, 1510, 940)}
for n, (x0, y0, x1, y1) in objs.items():
    m = ~mag[y0:y1, x0:x1]
    ys, xs = np.where(m)
    bx0, bx1, by0, by1 = x0 + xs.min(), x0 + xs.max() + 1, y0 + ys.min(), y0 + ys.max() + 1
    nw, nh = round((bx1 - bx0) / 8), round((by1 - by0) / 8)
    o = down(bx0, by0, bx1 - bx0, by1 - by0, nw, nh)
    # 洋紅色的格子改成透明
    for y in range(nh):
        for x in range(nw):
            r, g, b, a = o.getpixel((x, y))
            if r > 180 and g < 90 and b > 180:
                o.putpixel((x, y), (0, 0, 0, 0))
    o.save(os.path.join(out, n + '@2x.png'))
    print(n, o.size)
# 地面：格子外圍有一圈淺色框線，用往內一格的像素蓋掉（石板路的外圍是石縫，保留）
for n in ('grass', 'grass_wild', 'dirt'):
    p = os.path.join(out, n + '@2x.png')
    a = np.array(Image.open(p).convert('RGBA'))
    for i in range(a.shape[1] // 32):
        t = a[:, i * 32:(i + 1) * 32]
        t[0] = t[1]; t[-1] = t[-2]; t[:, 0] = t[:, 1]; t[:, -1] = t[:, -2]
    Image.fromarray(a).save(p)
