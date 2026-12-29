"""
AI 生成的建築圖（洋紅色背景）整理成 2 倍像素圖：去背（含洋紅毛邊）、等比縮到指定寬度、收斂成 40 色、補 1 像素深色外框。

用法：python3 -I tools/ArtPreview/ai_buildings_2x.py 來源圖 輸出資料夾 名稱:x0:x1:目標寬度 ...
x0、x1 是該棟在來源圖裡的左右範圍（含招牌、木桶等），目標寬度＝佔地格數×32。
例（第 1 批）：... sources/gemini_buildings1_2026-12-29.jpg 輸出 guild:71:569:96 tavern:605:996:64 house:1070:1272:32
"""
import sys, os
import numpy as np
from PIL import Image
src, out = sys.argv[1], sys.argv[2]
specs = [a.split(':') for a in sys.argv[3:]]   # 名稱:x0:x1:目標寬度
os.makedirs(out, exist_ok=True)
rgb = np.array(Image.open(src).convert('RGB')).astype(np.float64)
r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
fg = ~(((r > 170) & (g < 110) & (b > 170) & (np.abs(r - b) < 70)) | ((r - g > 70) & (b - g > 50)))
OUT = (28, 36, 24)
for name, x0, x1, tw in specs:
    x0, x1, tw = int(x0), int(x1), int(tw)
    ys = np.where(fg[:, x0:x1].any(1))[0]
    y0, y1 = ys.min(), ys.max() + 1
    c = rgb[y0:y1, x0:x1]; m = fg[y0:y1, x0:x1].astype(np.float64)
    th = round((y1 - y0) * tw / (x1 - x0))
    # 只用前景像素平均（避免洋紅色滲進邊緣）
    pre = Image.fromarray(np.uint8(np.dstack([c * m[..., None] / 255 * 255, m * 255]).clip(0, 255)), 'RGBA')
    num = np.array(Image.fromarray(np.uint8((c * m[..., None]).clip(0, 255))).resize((tw, th), Image.BOX)).astype(np.float64)
    den = np.array(Image.fromarray(np.uint8(m * 255)).resize((tw, th), Image.BOX)).astype(np.float64) / 255
    col = num / np.maximum(den[..., None], 1e-6)
    a = den > 0.5
    img = Image.fromarray(np.uint8(col.clip(0, 255)))
    q = img.quantize(colors=40, method=Image.MEDIANCUT, dither=Image.NONE).convert('RGB')
    arr = np.dstack([np.array(q), np.where(a, 255, 0)]).astype(np.uint8)
    # 外框：透明且貼著不透明的像素塗成深色
    o = arr.copy()
    H, W = a.shape
    for y in range(H):
        for x in range(W):
            if a[y, x]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < W and 0 <= ny < H and a[ny, nx]:
                    o[y, x] = (*OUT, 255)
                    break
    # 外框會讓圖變寬 2 像素：裁回目標寬度（左右各 1）
    o = o[:, 1:-1] if o.shape[1] > tw - 0 and False else o
    Image.fromarray(o, 'RGBA').save(os.path.join(out, name + '@2x.png'))
    print(name, o.shape[1], 'x', o.shape[0])
