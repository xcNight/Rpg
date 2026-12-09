#!/usr/bin/env python3
"""產生《邊境公會》生產物的配方與素材取得 PDF。

內容直接從 Resources/Data/items.json 與 Core/Data.cs（地城、練怪區的名字與掉落）讀出來，
改了資料之後重新執行就好：

    python3 tools/itembook/make_pdf.py [輸出檔]

需要：reportlab、中文字型（預設找文泉驛正黑）。
「現在拿得到」的判斷寫在下面的 BASIC、SOON；跑商的城鎮與商會等級從 regions.json 讀。
"""
import datetime
import json
import os
import re
import sys

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import PageBreak, Paragraph, SimpleDocTemplate, Spacer, Table, TableStyle

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
DATA = os.path.join(ROOT, "unity/Assets/BorderLord/Resources/Data/items.json")
REGIONS = os.path.join(ROOT, "unity/Assets/BorderLord/Resources/Data/regions.json")
CORE = os.path.join(ROOT, "unity/Assets/BorderLord/Core/Data.cs")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "docs/生產配方與素材取得.pdf")

# ── 字型 ──
for fp in ["/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc", "C:/Windows/Fonts/msjh.ttc"]:
    if os.path.exists(fp):
        pdfmetrics.registerFont(TTFont("CJK", fp, subfontIndex=0))
        break
else:
    sys.exit("找不到中文字型，請在字型清單加上字型檔的位置")

# ── 配色（和劇情 PDF 一致） ──
INK = colors.HexColor("#2b2118")
MUTED = colors.HexColor("#6b5a48")
GOLD = colors.HexColor("#a8741a")
WOOD = colors.HexColor("#5a3a22")
LINE = colors.HexColor("#d9c7a3")
HEAD_BG = colors.HexColor("#efe2c6")
NOW_BG = colors.HexColor("#e4efd8")
SOON_BG = colors.HexColor("#fbf0d0")
LATER_BG = colors.HexColor("#f3e3dc")


def st(name, **kw):
    base = dict(fontName="CJK", fontSize=8.5, leading=12, textColor=INK, wordWrap="CJK")
    base.update(kw)
    return ParagraphStyle(name, **base)


S = {
    "title": st("title", fontSize=26, leading=36, textColor=WOOD, alignment=TA_CENTER),
    "sub": st("sub", fontSize=13, leading=20, textColor=GOLD, alignment=TA_CENTER),
    "note": st("note", fontSize=9.5, leading=15, textColor=MUTED),
    "h1": st("h1", fontSize=17, leading=24, textColor=WOOD, spaceBefore=2, spaceAfter=6),
    "h2": st("h2", fontSize=12.5, leading=18, textColor=GOLD, spaceBefore=8, spaceAfter=3),
    "body": st("body", fontSize=9.5, leading=15),
    "cell": st("cell"),
    "head": st("head", textColor=WOOD),
}

# ── 讀資料 ──
d = json.load(open(DATA, encoding="utf-8"))
core = open(CORE, encoding="utf-8").read()
DUNGEONS = re.findall(r'new DungeonInfo \{ Name = "([^"]+)"', core)
FIELDS = re.findall(r'new FieldInfo \{ Name = "([^"]+)"', core)
MATS = {m["id"]: m for m in d["materials"]}
TOWNS = json.load(open(REGIONS, encoding="utf-8"))["towns"]
SKILLS = {s["id"]: s for s in d["skills"]}
RECIPES = {r["item"]: r for r in d["recipes"]}
CLASS = {"warrior": "戰士", "archer": "弓手", "mage": "法師", "priest": "牧師", "rogue": "盜賊"}
SHOP = {"weapon": "武器店", "armor": "防具店", "apothecary": "藥鋪", "tavern": "酒館"}
KIND = {"weapon": "武器", "armor": "防具", "accessory": "飾品", "consumable": "道具"}
STAT = {"atk": "攻擊", "mag": "魔力", "def": "防禦", "spd": "速度", "hp": "生命", "heal": "回復", "xp": "經驗", "drop": "掉落"}

# ── 現在拿得到的素材 ──
BASIC = ["ore", "hide", "herb", "bone", "crystal"]
SOON = {"wheat": "居民的農地賣給公會（公會有酒館在做乾糧時，每天 1～2 份）", "meat": "居民的畜牧場賣給公會（公會有酒館在做乾糧時，每天 1 份）"}
NOW, LATER = "現在拿得到", "第五階段"


def trade(lv):
    return f"跑商（商會 {lv} 級）"


def market(m):
    """跑商買得到的城鎮：素材的產地；各地都有的素材每個市場都有。回傳（最低商會等級, 說明）"""
    if m["regions"]:
        towns = [t for t in TOWNS if t["region"] in m["regions"] and t["days"] > 0]
    else:
        towns = [t for t in TOWNS if t["days"] > 0]
    if not towns:
        return None, ""
    towns.sort(key=lambda t: (t["commerceLv"], t["days"]))
    if not m["regions"]:
        return towns[0]["commerceLv"], "各地市場都買得到"
    return towns[0]["commerceLv"], "跑商：" + "、".join(f"{t['name']}（{t['days']} 天，商會 {t['commerceLv']} 級）" for t in towns)


def basic_source(mid):
    where = [f"地城：{n}" for n, drops in zip(DUNGEONS, re.findall(r"Drops = new\[\] \{ ([^}]+) \}, Monsters", core))
             if mid.capitalize() in [x.strip() for x in drops.split(",")]]
    fields = [n for n, drops in zip(FIELDS, re.findall(r"new FieldInfo \{[^}]*Drops = new\[\] \{ ([^}]+) \}", core))
              if mid.capitalize() in [x.strip() for x in drops.split(",")]]
    parts = []
    if where:
        parts.append("地城：" + "、".join(w[3:] for w in where))
    if fields:
        parts.append("練怪區：" + "、".join(fields))
    parts.append("向冒險者收購")
    return "；".join(parts)


def mat_status(m):
    lv, mk = market(m) if "dungeon" not in m else (None, "")
    if m["id"] in BASIC:
        return NOW, basic_source(m["id"]) + (f"；{mk}" if mk else "")
    if "dungeon" in m:
        name = DUNGEONS[m["dungeon"]]
        if m.get("boss"):
            return NOW, f"{name}的首領（必掉一份）"
        rate = {1: "30% 掉 1～2 個", 2: "15% 掉 1～2 個", 3: "8% 掉 1 個"}[m["grade"]]
        return NOW, f"{name}的魔物（每隻 {rate}）"
    if m["id"] in SOON:
        return NOW, SOON[m["id"]] + (f"；{mk}" if mk else "")
    if lv is None:
        return LATER, "、".join(m["regions"]) + "的特產（還沒有城鎮賣）"
    return trade(lv), mk


MAT_STATUS = {m["id"]: mat_status(m) for m in d["materials"]}


def recipe_status(r):
    st_ = [MAT_STATUS[m][0] for m in r["mats"]]
    if all(s == NOW for s in st_):
        return NOW
    if LATER in st_:
        return LATER
    return trade(max(int(re.search(r"\d+", s).group()) for s in st_ if s != NOW))


def P(text, style="cell"):
    return Paragraph(str(text), S[style])


def table(rows, widths, status_col=None):
    data = [[P(c, "head") for c in rows[0]]] + [[P(c) for c in r] for r in rows[1:]]
    t = Table(data, colWidths=[w * mm for w in widths], repeatRows=1)
    style = [
        ("GRID", (0, 0), (-1, -1), 0.4, LINE),
        ("BACKGROUND", (0, 0), (-1, 0), HEAD_BG),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 3), ("RIGHTPADDING", (0, 0), (-1, -1), 3),
        ("TOPPADDING", (0, 0), (-1, -1), 2), ("BOTTOMPADDING", (0, 0), (-1, -1), 2),
    ]
    if status_col is not None:
        for i, r in enumerate(rows[1:], start=1):
            bg = NOW_BG if r[status_col] == NOW else SOON_BG if r[status_col].startswith("跑商") else LATER_BG
            style.append(("BACKGROUND", (status_col, i), (status_col, i), bg))
    t.setStyle(TableStyle(style))
    return t


def stats_text(s):
    out = []
    for k, v in s.items():
        if k in ("xp", "drop"):
            out.append(f"{STAT[k]} +{v:.0%}")
        else:
            out.append(f"{STAT[k]} {v:+g}" if k == "spd" else f"{STAT[k]} {v:g}")
    return "、".join(out)


def money(n):
    return f"{n:,}"


story = []
today = datetime.date.today().isoformat()
story += [Spacer(1, 45 * mm), P("《邊境公會》", "title"), P("生產物的配方與素材取得", "sub"), Spacer(1, 12 * mm),
          P(f"資料來源：Resources/Data/items.json　產生日期：{today}", "note"), Spacer(1, 4 * mm),
          P("狀態說明：<b>現在拿得到</b>＝目前遊戲裡就能取得或製作；"
            "<b>跑商（商會 N 級）</b>＝商會到 N 級後，派商隊到產地買回來；<b>第五階段</b>＝還沒做（例如圖書館）。", "note"), Spacer(1, 3 * mm),
          P("價格是一般品質、平凡稱號的基本售價（艾格爾）。品質越好越貴：優良 ×3、上級 ×10、傳奇 ×60。", "note"),
          PageBreak()]

# ── 一、素材 ──
story.append(P("一、素材的取得方式", "h1"))
story.append(P("基本五種（鐵礦、獸皮、藥草、骨頭、魔晶）從地城、練怪區取得，也可以向冒險者收購。"
               "每隻魔物依素材等級各擲一次，可以同時掉好幾種（掉落加成乘在機率上）。"
               "地城的一般魔物：基本素材 55% 掉 1～2 個；魔晶 15% 掉 1 個（只在飛龍斷崖、深淵之門、深淵裂隙）；"
               "魔物素材普通 30% 掉 1～2 個、精良 15% 掉 1～2 個、稀有 8% 掉 1 個。首領另外必掉一份首領素材。"
               "練怪區：基本素材 35% 掉 1～2 個；魔晶 10% 掉 1 個（只有西側荒地）；沒有魔物素材。"
               "其他特產要派商隊到產地買，城鎮要的商會等級見取得方式；國外城鎮還要邊境特許狀。", "body"))
groups = [
    ("基本素材", [m for m in d["materials"] if m["id"] in BASIC]),
    ("地城的魔物素材（由淺到深）", sorted([m for m in d["materials"] if "dungeon" in m], key=lambda m: (m["dungeon"], m.get("boss", False)))),
    ("居民的農牧產品", [m for m in d["materials"] if m["id"] in SOON]),
    ("各地特產", [m for m in d["materials"] if m["id"] not in BASIC and "dungeon" not in m and m["id"] not in SOON]),
]
gname = {1: "普通", 2: "精良", 3: "稀有"}
for title, ms in groups:
    story.append(P(title, "h2"))
    rows = [["素材", "分類", "等級", "價格", "取得方式", "狀態"]]
    for m in ms:
        s, how = MAT_STATUS[m["id"]]
        rows.append([m["name"], m["category"], gname[m["grade"]], money(m["price"]), how, s])
    story.append(table(rows, [30, 18, 12, 16, 140, 22], status_col=5))
story.append(PageBreak())

# ── 二、產品 ──
story.append(P("二、產品的配方", "h1"))
story.append(P("工時是遊戲裡的小時（一天 24 小時）。工匠技能：武器店的本行是鍛造、防具店是縫製；"
               "工匠的第二專長剛好對上時用第二專長的等級，否則只算本行的一半。"
               "強度＝攻擊＋魔力＋防禦＋速度×4＋生命÷5（經驗、掉落加成 ×20），冒險者用它比較要不要換裝備。", "body"))
story.append(P("<b>傳奇</b>（素質 ×3.0、價格 ×60）：每做一件，兩種機會取高的。"
               "① 配方裡有任一種稀有素材（魔晶、首領素材、龍鱗等）：0.4% ＋ 工匠技能等級 × 0.06%（10 級約 1.0%）。"
               "② 工匠真的會這個配方的技能（本行、第二專長或讀書學到的）：（技能等級 − 1）× 0.09%（1 級 0、10 級約 0.8%）。"
               "只是「手巧會一點」的半級不算。瑪格的店找回傳家錘之後算 8 級工匠。"
               "配方裡有稀有素材的產品，表裡的配方欄標了「★」。傳奇稱號另外有出現條件（例如霜溪之牙要完成瑪格的支線）。", "body"))
for kind in ["weapon", "armor", "accessory", "consumable"]:
    its = [i for i in d["items"] if i["kind"] == kind]
    if not its:
        continue
    story.append(P(f"{KIND[kind]}（{SHOP.get(its[0]['shop'], its[0]['shop'])}" + ("、酒館" if kind == "consumable" else "") + "）", "h2"))
    rows = [["產品", "店／等級", "職業", "素質", "價格", "配方（素材 × 數量）", "工時", "技能", "狀態"]]
    for i in sorted(its, key=lambda x: (x["shopLv"], ["warrior", "archer", "mage", "priest", "rogue", None].index((x.get("classes") or [None])[0]))):
        r = RECIPES[i["id"]]
        mats = "、".join(f"{MATS[m]['name']}×{n}" for m, n in r["mats"].items())
        if any(MATS[m]["grade"] == 3 for m in r["mats"]):
            mats = "★ " + mats
        if r["yield"] > 1:
            mats += f"（一次做 {r['yield']} 個）"
        cls = "、".join(CLASS[c] for c in i.get("classes", [])) or "全部"
        price = money(i["price"]) if "price" in i else "公式"
        rows.append([i["name"], f"{SHOP.get(i['shop'], i['shop'])} {i['shopLv']}", cls, stats_text(i["stats"]), price,
                     mats, f"{r['hours']:g}", SKILLS[r["skill"]]["name"] if r["skill"] else "—", recipe_status(r)])
    story.append(table(rows, [26, 20, 13, 38, 15, 70, 11, 13, 20], status_col=8))
story.append(PageBreak())

# ── 三、書籍 ──
books = [i for i in d["items"] if i["kind"] == "book"]
story.append(P("三、書籍", "h1"))
story.append(P("戰鬥書給冒險者讀，生產、經營書給工匠和店長讀。每天結帳讀一次，進度加 15～35，讀完學會技能 1 級；"
               "之後重讀累積技能經驗（越讀越少），練到這本書的上限為止，再往上要讀更高階的書。"
               "外地商人、隨機事件「旅行學者」、攻破地城（35%）現在就能拿到書；王都書店的書用商隊買回來（商會 3 級）；圖書館還沒開放。", "body"))
FOUND = {"bookstore": "王都書店", "library": "王都圖書館", "merchant": "外地商人", "event": "隨機事件"}
TIER = {1: "入門", 2: "進階", 3: "專精"}
rows = [["書名", "教的技能", "等級", "要先讀", "價格", "讀完要的進度", "技能上限", "取得方式", "狀態"]]
byid = {b["id"]: b for b in books}
for b in sorted(books, key=lambda x: (SKILLS[x["teaches"]]["kind"] != "craft", SKILLS[x["teaches"]]["kind"] != "trade", x["teaches"], x["tier"])):
    found = "、".join(FOUND.get(f, f) if not f.startswith("dungeon:") else DUNGEONS[int(f[8:])] for f in b["found"])
    now = any(f in ("merchant", "event") or f.startswith("dungeon:") for f in b["found"])
    sola = next(t for t in TOWNS if t["id"] == "sola")
    stat = NOW if now else trade(sola["commerceLv"]) if "bookstore" in b["found"] else LATER
    sk = SKILLS[b["teaches"]]
    rows.append([b["name"], f"{sk['name']}（{ {'combat': '戰鬥', 'craft': '生產', 'trade': '經營'}[sk['kind']] }）", TIER[b["tier"]],
                 byid[b["prereq"]]["name"] if b.get("prereq") else "—", money(b["price"]), b["readCost"],
                 b["skillCap"] or f"最高（{sk['maxLv']}）", found, stat])
story.append(table(rows, [32, 30, 12, 26, 15, 18, 18, 75, 20], status_col=8))


def on_page(canvas, doc):
    canvas.saveState()
    canvas.setFont("CJK", 8)
    canvas.setFillColor(MUTED)
    canvas.drawRightString(doc.pagesize[0] - 12 * mm, 8 * mm, f"《邊境公會》生產配方與素材取得　第 {doc.page} 頁")
    canvas.restoreState()


doc = SimpleDocTemplate(OUT, pagesize=landscape(A4), leftMargin=12 * mm, rightMargin=12 * mm, topMargin=12 * mm,
                        bottomMargin=14 * mm, title="邊境公會：生產配方與素材取得")
doc.build(story, onFirstPage=on_page, onLaterPages=on_page)
print("輸出：", OUT)
