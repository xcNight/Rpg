"""
用程式畫地面像素圖（tiles/）：草地、野外草地、泥土、石板路、樹、石頭、小花。

規格照 docs/lord-art.md 第五節：每格 16×16，變化版由左到右排成一列；裝飾是單張圖、底部中央對齊。
所有顏色都從下面的 PALETTE 取，之後其他像素圖也用同一套調色盤，風格才會一致。

用法：
  python3 tools/ArtPreview/pixel_ground.py 輸出資料夾 [--preview 預覽.png]
輸出資料夾通常是 unity/Assets/BorderLord/Resources/Art/tiles

需要：pip install pillow
"""
import argparse
import math
import os
import random

from PIL import Image

# ── 調色盤（邊境公會共用）──
PALETTE = {
    "outline": "#1c2418",
    # 草地
    "g0": "#2f5a2a", "g1": "#3d6e33", "g2": "#4b823c", "g3": "#5d9546", "g4": "#76ab55",
    # 野外草地（較暗、偏冷）
    "w0": "#22402a", "w1": "#2c5030", "w2": "#376037", "w3": "#46713f", "w4": "#5a8549",
    # 泥土
    "d0": "#5e412a", "d1": "#74522f", "d2": "#8a6438", "d3": "#9f7745", "d4": "#b89159",
    # 石板
    "s0": "#4d4842", "s1": "#6e675d", "s2": "#878074", "s3": "#9c9487", "s4": "#b3ab9c", "s5": "#c9c1b1",
    # 樹
    "t0": "#3a2618", "t1": "#5a3b23", "t2": "#7a5232",
    "l0": "#1d3a22", "l1": "#28502c", "l2": "#356837", "l3": "#468142", "l4": "#61a052",
    # 花
    "fw": "#f1ead2", "fy": "#e9c24f", "fr": "#d0605a", "fb": "#8fa6d8",
}


def C(name, a=255):
    h = PALETTE[name].lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def new(w, h, fill=None):
    return Image.new("RGBA", (w, h), C(fill) if fill else (0, 0, 0, 0))


def put(im, x, y, c):
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((x, y), c)


# ── 地面 ──
def grass_tile(rng, k, flowers=False):
    t = new(16, 16, k + "2")
    # 稀疏的深淺斑點（不碰邊，變化版之間才接得起來）
    for _ in range(10):
        x, y = rng.randrange(1, 15), rng.randrange(1, 15)
        put(t, x, y, C(k + rng.choice("13")))
    # 草叢：底部深、頂端亮，2～3 像素高
    for _ in range(rng.randint(3, 5)):
        x, y = rng.randrange(2, 14), rng.randrange(4, 14)
        for dx in (-1, 0, 1):
            hgt = 2 if dx else 3
            for i in range(hgt):
                c = C(k + "1") if i == 0 else C(k + ("4" if i == hgt - 1 else "3"))
                if dx and i == hgt - 1:
                    c = C(k + "3")
                put(t, x + dx, y - i, c)
    if flowers:
        x, y = rng.randrange(3, 13), rng.randrange(3, 13)
        col = rng.choice(["fw", "fy", "fr", "fb"])
        for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            put(t, x + dx, y + dy, C(col))
        put(t, x, y, C("fy") if col != "fy" else C("fw"))
    return t


def dirt_tile(rng):
    t = new(16, 16, "d2")
    for _ in range(14):
        x, y = rng.randrange(0, 16), rng.randrange(0, 16)
        put(t, x, y, C(rng.choice(["d1", "d3", "d3"])))
    # 小石子：亮面＋影子
    for _ in range(rng.randint(1, 3)):
        x, y = rng.randrange(2, 14), rng.randrange(2, 14)
        put(t, x, y, C("d4"))
        put(t, x + 1, y, C("d3"))
        put(t, x, y + 1, C("d0"))
        put(t, x + 1, y + 1, C("d1"))
    # 一道淺淺的車轍
    if rng.random() < 0.5:
        y = rng.randrange(4, 12)
        for x in range(rng.randrange(1, 5), rng.randrange(10, 15)):
            put(t, x, y + (1 if x % 5 == 0 else 0), C("d1"))
    return t


def road_tile(rng):
    """石板路：兩列石頭（高 8），每格最右一欄固定是石縫，變化版之間接得起來"""
    t = new(16, 16, "s1")
    rows = [(0, 8), (8, 8)]
    for ry, rh in rows:
        x = 0
        widths = []
        while x < 15:
            w = rng.choice([6, 7, 8, 9])
            w = min(w, 15 - x)
            if 15 - x - w in (1, 2, 3, 4):
                w = 15 - x
            widths.append((x, w))
            x += w
        for sx, w in widths:
            base = rng.choice(["s2", "s3", "s3", "s4"])
            for yy in range(ry, ry + rh - 1):
                for xx in range(sx, sx + w - 1):
                    c = C(base)
                    if yy == ry or xx == sx:
                        c = C("s5" if base != "s2" else "s4")   # 左上亮邊
                    if yy == ry + rh - 2 or xx == sx + w - 2:
                        c = C("s1" if base == "s2" else "s2")   # 右下暗邊
                    t.putpixel((xx, yy), c)
            # 石面上的小斑點
            if w > 4:
                put(t, sx + rng.randrange(2, w - 2), ry + rng.randrange(2, rh - 2), C("s2"))
                put(t, sx + rng.randrange(2, w - 2), ry + rng.randrange(2, rh - 2), C("s4"))
    # 石縫偶爾長出一點草
    for _ in range(rng.randint(0, 2)):
        ry, rh = rng.choice(rows)
        put(t, rng.randrange(1, 14), ry + rh - 1, C("g2"))
    return t


def strip(tiles):
    out = new(16 * len(tiles), 16)
    for i, t in enumerate(tiles):
        out.paste(t, (16 * i, 0))
    return out


# ── 裝飾 ──
def outline(im):
    """在不透明圖案外圍描 1 像素深色外框"""
    src = im.copy()
    for y in range(im.height):
        for x in range(im.width):
            if src.getpixel((x, y))[3]:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < im.width and 0 <= ny < im.height and src.getpixel((nx, ny))[3] == 255:
                    im.putpixel((x, y), C("outline"))
                    break
    return im


def tree(rng, w=24, h=32, leaves=("l0", "l1", "l2", "l3", "l4"), conifer=False):
    im = new(w, h)
    cx = w // 2
    # 樹幹
    for y in range(h - (6 if conifer else 8), h - 1):
        for x in range(cx - 2, cx + 2):
            c = "t1" if x < cx else "t0"
            if x == cx - 2:
                c = "t2"
            im.putpixel((x, y), C(c))
    im.putpixel((cx - 3, h - 2), C("t1"))
    im.putpixel((cx + 2, h - 2), C("t0"))
    # 樹冠：幾個重疊的圓（光從左上來）
    if conifer:
        blobs = [(cx, 7, 5), (cx, 14, 7), (cx, h - 6, 9)]
    else:
        blobs = [(cx, h - 18, 9), (cx - 4, h - 14, 6), (cx + 4, h - 14, 6), (cx - 1, h - 22, 6)]
    for _ in range(0 if conifer else 3):
        bx, by, r = rng.choice(blobs)
        blobs.append((bx + rng.randint(-2, 2), by + rng.randint(-2, 2), max(3, r - 3)))
    for y in range(h):
        for x in range(w):
            inside = False
            for bx, by, r in blobs:
                if conifer:
                    # 三角形層：越下面越寬
                    if by - r <= y <= by and abs(x - bx) <= (y - (by - r)) * 0.9 + 0.5:
                        inside = True
                elif (x - bx) ** 2 + (y - by) ** 2 <= r * r:
                    inside = True
            if not inside:
                continue
            # 明暗：離左上光源越近越亮，加一點抖動
            lx, ly = x - (cx - 5), y - 4
            d = math.sqrt(lx * lx + ly * ly) / (h * 0.55)
            d += rng.uniform(-0.12, 0.12)
            idx = 4 if d < 0.28 else 3 if d < 0.5 else 2 if d < 0.72 else 1 if d < 0.9 else 0
            im.putpixel((x, y), C(leaves[idx]))
    # 葉叢的小亮點與暗點
    for _ in range(14):
        x, y = rng.randrange(w), rng.randrange(h)
        p = im.getpixel((x, y))
        if p[3] == 255 and p[:3] != C("t0")[:3] and p[:3] != C("t1")[:3]:
            put(im, x, y, C(leaves[min(4, rng.choice([1, 3, 4]))]))
    outline(im)
    return im


def rock(rng):
    im = new(12, 9)
    for y in range(9):
        for x in range(12):
            if ((x - 5.5) / 5.5) ** 2 + ((y - 5.5) / 4.0) ** 2 <= 1:
                d = (x - 3) + (y - 3)
                im.putpixel((x, y), C("s4" if d < 2 else "s3" if d < 6 else "s2" if d < 10 else "s1"))
    put(im, 7, 4, C("s1"))
    put(im, 8, 5, C("s1"))
    return outline(im)


def flower(rng):
    im = new(7, 7)
    col = rng.choice(["fw", "fy", "fr", "fb"])
    for y in range(3, 7):
        put(im, 3, y, C("g1"))
    put(im, 2, 5, C("g3"))
    put(im, 4, 4, C("g3"))
    for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)):
        put(im, 3 + dx, 2 + dy, C(col))
    put(im, 3, 2, C("fy") if col != "fy" else C("fw"))
    return im


def build(out, seed=7):
    rng = random.Random(seed)
    os.makedirs(out, exist_ok=True)
    res = {
        "grass.png": strip([grass_tile(rng, "g") for _ in range(5)] + [grass_tile(rng, "g", True)]),
        "grass_wild.png": strip([grass_tile(rng, "w") for _ in range(6)]),
        "dirt.png": strip([dirt_tile(rng) for _ in range(4)]),
        "road.png": strip([road_tile(rng) for _ in range(4)]),
        "tree.png": tree(rng),
        "tree-2.png": tree(rng, 22, 30),
        "tree-3.png": tree(rng, 20, 28),
        "tree_forest.png": tree(rng, 18, 30, ("w0", "w1", "w2", "w3", "w4"), conifer=True),
        "rock.png": rock(rng),
        "flower.png": flower(rng),
    }
    for name, im in res.items():
        im.save(os.path.join(out, name))
    return res


def preview(res, path, scale=4):
    """排一小塊城鎮的樣子看效果"""
    W, H = 24, 14
    rng = random.Random(3)
    im = new(W * 16, H * 16)
    tiles = {k: [res[k].crop((i * 16, 0, i * 16 + 16, 16)) for i in range(res[k].width // 16)] for k in ("grass.png", "grass_wild.png", "dirt.png", "road.png")}
    for ty in range(H):
        for tx in range(W):
            if ty == 6 and tx < 14 or tx == 13 and ty >= 6:
                k = "road.png"
            elif ty == 9 and tx >= 14:
                k = "dirt.png"
            elif tx >= 17 or ty <= 1:
                k = "grass_wild.png"
            else:
                k = "grass.png"
            im.paste(rng.choice(tiles[k]), (tx * 16, ty * 16))
    def deco(name, tx, ty):
        d = res[name]
        im.alpha_composite(d, (tx * 16 + 8 - d.width // 2, ty * 16 + 16 - d.height))
    for tx, ty in ((2, 2), (5, 3), (9, 2), (11, 4)):
        deco(rng.choice(["tree.png", "tree-2.png", "tree-3.png"]), tx, ty)
    for tx in range(17, 24, 2):
        for ty in range(1, 14, 3):
            deco("tree_forest.png", tx + (ty % 2), ty)
    for tx, ty in ((4, 9), (15, 11), (8, 12)):
        deco("rock.png", tx, ty)
    for tx, ty in ((3, 8), (6, 10), (10, 9), (2, 12), (9, 11)):
        deco("flower.png", tx, ty)
    im.resize((im.width * scale, im.height * scale), Image.NEAREST).save(path)


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--preview")
    a = ap.parse_args()
    r = build(a.out)
    if a.preview:
        preview(r, a.preview)
    print("完成：", ", ".join(sorted(r)))
