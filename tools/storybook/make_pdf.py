#!/usr/bin/env python3
"""產生《邊境公會》角色與主線劇情的 PDF。

對話直接從遊戲程式（Core/Story.cs、Core/SideQuests.cs）讀出來，所以 PDF 和遊戲裡的內容一致。
改了劇情之後重新執行就好：

    python3 tools/storybook/make_pdf.py [頭像圖片資料夾] [輸出檔]

頭像圖片用 tools/ArtPreview 輸出（portrait_*.png）；沒有就不放頭像。
需要：reportlab、中文字型（預設找文泉驛正黑）。
"""
import datetime
import os
import re
import sys

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (Image, KeepTogether, PageBreak, Paragraph, SimpleDocTemplate, Spacer, Table,
                                TableStyle)

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STORY = os.path.join(ROOT, "unity/Assets/BorderLord/Core/Story.cs")
SIDE = os.path.join(ROOT, "unity/Assets/BorderLord/Core/SideQuests.cs")
PORTRAITS = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "preview")
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "docs/角色與主線劇情.pdf")

# ── 字型 ──
FONT_PATHS = ["/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc", "C:/Windows/Fonts/msjh.ttc"]
for fp in FONT_PATHS:
    if os.path.exists(fp):
        pdfmetrics.registerFont(TTFont("CJK", fp, subfontIndex=0))
        break
else:
    sys.exit("找不到中文字型，請在 FONT_PATHS 加上字型檔的位置")

# ── 配色（羊皮紙與木頭，和遊戲介面一致） ──
INK = colors.HexColor("#2b2118")
MUTED = colors.HexColor("#6b5a48")
GOLD = colors.HexColor("#a8741a")
WOOD = colors.HexColor("#5a3a22")
PAPER = colors.HexColor("#f6eedc")
LINE = colors.HexColor("#d9c7a3")
NOTE_BG = colors.HexColor("#fbf3e1")
WARN = colors.HexColor("#9a3b2a")


def st(name, **kw):
    base = dict(fontName="CJK", fontSize=10.5, leading=16, textColor=INK, wordWrap="CJK")
    base.update(kw)
    return ParagraphStyle(name, **base)


S = {
    "title": st("title", fontSize=30, leading=40, textColor=WOOD, alignment=TA_CENTER),
    "subtitle": st("subtitle", fontSize=14, leading=22, textColor=GOLD, alignment=TA_CENTER),
    "cover_note": st("cover_note", fontSize=10, leading=16, textColor=MUTED, alignment=TA_CENTER),
    "h1": st("h1", fontSize=20, leading=28, textColor=WOOD, spaceBefore=4, spaceAfter=8),
    "h2": st("h2", fontSize=14.5, leading=22, textColor=GOLD, spaceBefore=10, spaceAfter=4),
    "h3": st("h3", fontSize=11.5, leading=18, textColor=WOOD, spaceBefore=8, spaceAfter=2),
    "body": st("body"),
    "small": st("small", fontSize=9, leading=13.5, textColor=MUTED),
    "cell": st("cell", fontSize=9.5, leading=14),
    "cellb": st("cellb", fontSize=9.5, leading=14, textColor=WOOD),
    "who": st("who", fontSize=9.5, leading=15, textColor=WOOD),
    "line": st("line", fontSize=10, leading=15.5),
    "narr": st("narr", fontSize=10, leading=15.5, textColor=MUTED),
    "choice": st("choice", fontSize=10, leading=15.5, textColor=GOLD),
}


def P(text, style="body"):
    return Paragraph(text, S[style])


def esc(t):
    return t.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;").replace("\\n", "<br/>")


# ── 從程式讀劇情 ──
SPEAKERS = {
    "N": ("旁白", None), "Y": ("賽恩", "master"), "L": ("艾莉諾", "noble"), "K": ("提歐", "warrior"),
    "B": ("哈爾德", "knight"), "Gd": ("瑪格", "smith"), "Mc": ("奧斯瓦德", "merchant"), "Kp": ("灰袍旅人", "keeper"),
    "R": ("格倫", "veteran"),
}
LINE_RE = re.compile(r'\b(N|Y|L|K|B|Gd|Mc|Kp|R)\("((?:[^"\\]|\\.)*)"\)')
LABEL_RE = re.compile(r'Label = \$?"((?:[^"\\]|\\.)*)"')


def scenes_of(path):
    """回傳 {場景 Id: {"lines": [(講話者, 台詞)], "choices": [選項]}}，依程式裡的順序"""
    text = open(path, encoding="utf-8").read()
    out = {}
    marks = [(m.start(), m.group(1)) for m in re.finditer(r'Id = "([a-z0-9_]+)"', text)]
    for i, (pos, sid) in enumerate(marks):
        end = marks[i + 1][0] if i + 1 < len(marks) else len(text)
        block = text[pos:end]
        out[sid] = {
            "lines": [(w, t) for w, t in LINE_RE.findall(block)],
            "choices": LABEL_RE.findall(block),
        }
    return out


SC = scenes_of(STORY)


def portrait(look, size=14 * mm):
    if not look:
        return ""
    p = os.path.join(PORTRAITS, f"portrait_{look}.png")
    return Image(p, width=size, height=size * 19 / 20) if os.path.exists(p) else ""


def dialogue(sid):
    """一段對話：左邊講話者、右邊台詞；旁白用灰字"""
    sc = SC.get(sid)
    if not sc:
        return [P(f"（找不到場景 {sid}）", "small")]
    rows = []
    for w, t in sc["lines"]:
        name = SPEAKERS[w][0]
        if w == "N":
            rows.append([P("旁白", "small"), P(esc(t), "narr")])
        else:
            rows.append([P(name, "who"), P(esc(t), "line")])
    for c in sc["choices"]:
        rows.append([P("選擇", "who"), P("▸ " + esc(re.sub(r"\{[^}]*\}", "…", c)), "choice")])
    tb = Table(rows, colWidths=[22 * mm, 140 * mm])
    tb.setStyle(TableStyle([
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 4), ("RIGHTPADDING", (0, 0), (-1, -1), 4),
        ("TOPPADDING", (0, 0), (-1, -1), 2), ("BOTTOMPADDING", (0, 0), (-1, -1), 2),
        ("LINEBEFORE", (1, 0), (1, -1), 0.6, LINE),
    ]))
    return [tb]


def scene(title, sid, when, effect=None):
    head = [P(f"{title}", "h3"), P(f"觸發：{when}" + (f"　｜　效果：{effect}" if effect else ""), "small"), Spacer(1, 3)]
    return [KeepTogether(head + dialogue(sid)), Spacer(1, 4)]


def table(rows, widths, header=True, zebra=True):
    data = [[P(esc(c) if isinstance(c, str) else c, "cellb" if (header and r == 0) else "cell") if isinstance(c, str) else c
             for c in row] for r, row in enumerate(rows)]
    tb = Table(data, colWidths=widths, repeatRows=1 if header else 0)
    style = [
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("GRID", (0, 0), (-1, -1), 0.5, LINE),
        ("LEFTPADDING", (0, 0), (-1, -1), 5), ("RIGHTPADDING", (0, 0), (-1, -1), 5),
        ("TOPPADDING", (0, 0), (-1, -1), 4), ("BOTTOMPADDING", (0, 0), (-1, -1), 4),
    ]
    if header:
        style.append(("BACKGROUND", (0, 0), (-1, 0), PAPER))
    if zebra:
        for r in range(1 if header else 0, len(rows)):
            if r % 2 == 0:
                style.append(("BACKGROUND", (0, r), (-1, r), colors.HexColor("#fdfaf3")))
    tb.setStyle(TableStyle(style))
    return tb


def note(text, color=GOLD):
    tb = Table([[P(text, "cell")]], colWidths=[162 * mm])
    tb.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, -1), NOTE_BG), ("LINEBEFORE", (0, 0), (0, -1), 3, color),
        ("LEFTPADDING", (0, 0), (-1, -1), 8), ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 6),
    ]))
    return tb


def on_page(c, doc):
    if doc.page == 1:
        return
    c.saveState()
    c.setFont("CJK", 8.5)
    c.setFillColor(MUTED)
    c.drawString(20 * mm, 12 * mm, "《邊境公會》角色與主線劇情")
    c.drawRightString(190 * mm, 12 * mm, f"第 {doc.page} 頁")
    c.setStrokeColor(LINE)
    c.line(20 * mm, 15 * mm, 190 * mm, 15 * mm)
    c.restoreState()


# ── 內容 ──
story = []
today = datetime.date.today()

# 封面
story += [Spacer(1, 50 * mm), P("邊境公會", "title"), Spacer(1, 6), P("角色與主線劇情", "subtitle"), Spacer(1, 14)]
faces = [portrait(l, 16 * mm) for l in ["master", "noble", "warrior", "knight", "smith", "merchant", "keeper", "veteran"]]
if all(faces):
    ft = Table([faces], colWidths=[19 * mm] * len(faces))
    ft.setStyle(TableStyle([("ALIGN", (0, 0), (-1, -1), "CENTER")]))
    story += [ft, Spacer(1, 14)]
story += [
    P(f"依遊戲目前的內容整理（{today.year} 年 {today.month} 月 {today.day} 日）", "cover_note"),
    P("對話全文直接取自遊戲程式，和遊戲裡看到的一致", "cover_note"),
    P("遊戲名稱、人物與地名都是暫定，可以再修改", "cover_note"),
    PageBreak(),
]

# 目錄
story += [P("目錄", "h1")]
for t in ["一、世界觀", "二、角色一覽", "三、主線總覽", "四、序章　路過的行商", "五、第一章　站穩腳步", "六、第二章　金秤商會",
          "七、第三章　邊境的威脅", "八、第四章　深淵之門", "九、結局之後", "十、選擇與分歧", "十一、支線",
          "十二、設計與遊戲目前的差異", "十三、待補的內容"]:
    story.append(P(t, "body"))
story.append(PageBreak())

# 一、世界觀
story += [P("一、世界觀", "h1"),
          P("基調：王道奇幻，平常輕鬆，關鍵處嚴肅。經營遊戲的劇情要短：每段對話幾句話，重點放在「接下來要做什麼」。", "small"), Spacer(1, 6)]
story.append(table([
    ["地點", "說明"],
    ["霜溪鎮", "王國北方刺寒山原上的小鎮，靠一條小溪和一座舊礦坑起家，礦坑廢棄後慢慢沒落。北境戰爭爆發後被魔物大軍打成半座廢墟，前任領主守城戰死。故事的舞台，玩家的公會就開在這裡。"],
    ["北方山脈與封印", "霜溪鎮北邊是連到永夜之地的山脈。往西北穿過荒地，守望荒原北緣飛龍盤據的斷崖下，有一道古老的封印，封著「深淵」。封印要靠魔晶維持，很少人相信它真的存在。"],
    ["最近的異狀", "魔物越來越多，連鎮外的小路都不安全。真正的原因是封印正在變弱（第三章揭曉）。"],
    ["金秤商會", "王都的大商會，想壟斷邊境的貿易。暗中雇人偷挖廢棄礦坑裡的魔晶，讓封印更加不穩（第二章揭曉）。"],
], [32 * mm, 130 * mm]))
story += [Spacer(1, 8), P("王國與周邊（依作者的手繪世界地圖）", "h2")]
story.append(table([
    ["地區", "說明"],
    ["王都 索拉", "艾爾德蘭王國的中央，五個地區以道路連到這裡。金秤商會的總部。"],
    ["刺寒山原（北）", "礦多、寒冷、土地較貧瘠。霜溪鎮在這裡，周邊的山脊上散著寒脊礦村。"],
    ["巨木森林（東北）", "泥土多、溼熱。"],
    ["雙河平原（西）", "兩條河流經，土地肥沃、氣候溫暖。"],
    ["潮痕海岸（南，銀灣東岸）", "溫暖，有海洋遺跡，臨銀灣。"],
    ["赤砂沙漠（東）", "炎熱，遺跡很多。"],
    ["王都以東", "一條河流和一片草地，通往瓦倫王國。"],
], [32 * mm, 130 * mm]))
story += [Spacer(1, 6), table([
    ["勢力", "說明"],
    ["永夜之地・魔族（北）", "隔著封印線。封印由艾爾德蘭王國和三冠共和國共同守護。封印一弱，魔物就從深淵（魔族土地往南的裂口）湧進來。"],
    ["守望荒原・封印之地（西北）", "在王國邊界外、靠近邊界，夾在刺寒山原、三冠共和國與永夜之地之間。遊戲裡就是西側荒地盡頭的深淵之門。因為在領地外，兩國都以為對方會負責，最後只剩灰袍旅人一個守門人。"],
    ["三冠共和國（西）", "洛文、伊斯塔、卡爾德三國組成，和王國一起守護封印。"],
    ["瓦倫王國（東）", "對王國施壓。"],
    ["梅瑞亞自由聯邦（南）", "在銀灣以南。結局「失散的白帆夥伴往南方去了」，之後的劇情就往這裡追查。"],
], [32 * mm, 130 * mm])]
W2 = [40 * mm, 122 * mm]
W3 = [30 * mm, 40 * mm, 92 * mm]
story += [Spacer(1, 8), P("王國的城鎮（依繁榮度）", "h2"), table([
    ["城鎮（地區）", "繁榮度", "城鎮的樣子"],
    ["王都 索拉（中央）", "★★★★★", "王國最大的城市，王宮、貴族與各大商會的總部都在這裡"],
    ["瑟瓦港（潮痕海岸）", "★★★★", "臨銀灣的港都，和梅瑞亞自由聯邦往來的船都在這裡靠岸"],
    ["莫蘭城（雙河平原）", "★★★", "王國的糧倉，兩條河交會處的市集城，富足但保守"],
    ["卡沙巴（赤砂沙漠）", "★★", "綠洲小城，冒險者很多卻沒有像樣的公會"],
    ["歐瑞爾村（巨木森林）", "★", "蓋在巨木樹根之間的村子，外人很少來"],
    ["霜溪鎮（刺寒山原）", "☆", "故事的舞台，開局最沒落；經營得好會從「村」長成「城」"],
], [40 * mm, 22 * mm, 100 * mm])]
story += [Spacer(1, 8), P("兩場戰爭", "h2"), table([
    ["戰爭", "經過與影響"],
    ["東境戰爭（主角小時候）", "瓦倫王國往西擴張，在東境開戰。主角在這場戰爭中失去家人，之後一個人流浪。"],
    ["北境戰爭（故事開始前半個月）", "封印變弱，魔物大軍打到霜溪鎮，前任領主奧古斯特守城戰死；運魔晶的隊伍被攔截，封印更弱。主角聽到消息才往北走。"],
], W2)]
story += [Spacer(1, 8), P("各國的統治者", "h2"), table([
    ["國家", "統治者", "個性與立場"],
    ["艾爾德蘭王國", "國王 列奧波德三世", "年邁謹慎，只看重王都和南方貿易，對北方邊境冷淡"],
    ["瓦倫王國", "國王 康拉德二世（鐵冠王）", "年輕、有野心，一直想往西擴張"],
    ["三冠共和國", "卡爾德國王 托爾文", "緊鄰守望荒原，依古約守護封印；務實寡言，認為王國早就背約"],
    ["", "洛文女王 希爾德加德", "外交手腕高明，暗地裡和金秤商會做生意，對灰石商會施壓"],
    ["", "伊斯塔國王 馬提亞斯", "學者出身，書院收藏最多封印古籍"],
    ["梅瑞亞自由聯邦", "港區區督 伊莎朵拉", "商人出身，管碼頭與貿易，和瑟瓦港領主柯爾賓是老交情"],
    ["", "中區區督 維克多", "前傭兵團長，管治安，主張聯邦不插手北方的事"],
    ["", "南區區督 塔莉亞", "年輕的農場主，管糧食與移民，流亡者多半在她的區裡落腳"],
    ["永夜之地（魔族）", "永夜王 莫德拉斯", "人類只知道這個名字，沒有人見過他"],
], W3)]
story += [Spacer(1, 8), P("三大勢力怎麼做決定", "h2"), table([
    ["勢力", "決議方式"],
    ["瓦倫王國", "國王主權一切。全國用城牆分三區劃分階級：冠城區（王族與貴族）、鐵砧區（中產居民）、邊牆區（平民）；跨區要通行證。"],
    ["三冠共和國", "三位國王共識決，三人都同意才算數。修補封印要三國都點頭，所以拖了這麼多年。"],
    ["梅瑞亞自由聯邦", "分三區，各有一位區督（由區民選出，任期四年）。18 名聯邦議員投票決定，每區 6 名，過半數（10 票）通過；區督執行決議、沒有投票權。"],
], W2)]
story += [Spacer(1, 8), P("王國各地的領主", "h2"),
          P("王國不設爵位。每座城鎮由一個家族世代擔任領主，領地由國王授予。", "small"), table([
    ["城鎮", "領主", "個性與立場"],
    ["王都 索拉", "國王直轄", "由王宮直接管理"],
    ["莫蘭城", "羅德里克・霍爾姆", "古老世家，保守重規矩；北方的糧食由他供應，看不起沒落的凡斯家"],
    ["瑟瓦港", "尼可萊・柯爾賓", "祖父是船商，花錢向王室買下領地；柯爾賓家族經營藍錨商會"],
    ["卡沙巴", "薩米爾・阿茲蘭", "管不住城裡的遺跡探險者，很羨慕霜溪鎮有公會"],
    ["歐瑞爾村", "費利克斯・林恩", "住在王都很少回來，村子由採藥的老婆婆村長葛蘿莉亞打理"],
    ["霜溪鎮", "艾莉諾・凡斯", "父親奧古斯特守城戰死，失去一切仍守著城鎮；主角的合作對象"],
], W3)]
story += [Spacer(1, 8), P("商會勢力", "h2"), table([
    ["商會", "根據地", "現況與關係"],
    ["金秤商會", "王都 索拉", "王國內最大的商會，想壟斷邊境貿易"],
    ["藍錨商會", "梅瑞亞自由聯邦 港區", "瑟瓦港領主柯爾賓家族自己的商會"],
    ["灰石商會", "三冠共和國 卡爾德", "主要勢力在托爾文的卡爾德，受到希爾德加德施壓"],
    ["白帆商會", "原本在王都 索拉", "主角自己創立，夥伴就是主角的家人；被金秤與藍錨聯手擠出王都"],
], W3)]
story += [Spacer(1, 8), P("地城（依主線順序）", "h2")]
story.append(table([
    ["地城", "首領", "主線裡的意義"],
    ["哥布林洞窟", "哥布林頭目", "序章：領主給的考驗，委託交出後七天內解決鎮外的哥布林"],
    ["迷霧森林", "霧中巨熊", "第一章：巨熊阻斷商路"],
    ["廢棄礦坑", "鐵甲蜈蚣", "第二章：金秤商會偷挖魔晶的地方"],
    ["亡者墓穴", "墓穴巫妖", "第三章：骷髏兵的來源，前任領主最後追查的地方，主角被奪走的白帆貨車被拖到這裡"],
    ["飛龍斷崖", "赤鱗飛龍", "第四章：前往封印的必經之路"],
    ["深淵之門", "深淵之主", "第四章：最終戰，重新封印深淵"],
    ["深淵裂隙", "深淵之主", "結局之後：可以反覆挑戰的高難度地城"],
], [32 * mm, 28 * mm, 102 * mm]))
story.append(PageBreak())

# 地名與環境：直接從 guild-story.md 第一節的表格讀，兩邊不會不一致
GUILD_MD = os.path.join(ROOT, "docs/guild-story.md")


def md_tables(start, end):
    """回傳 start～end 標題之間的 [(小標題, 表格列)]；粗體記號拿掉，✦ 換成字型有的＊"""
    text = open(GUILD_MD, encoding="utf-8").read()
    i = text.index(start)
    j = text.index(end, i)
    out, cap, rows = [], "", []
    for line in text[i:j].splitlines():
        line = line.strip()
        if line.startswith("|"):
            cells = [c.strip().replace("**", "").replace("✦", "＊") for c in line.strip("|").split("|")]
            if all(set(c) <= set("-: ") for c in cells):
                continue
            rows.append(cells)
        else:
            if rows:
                out.append((cap, rows))
                rows = []
            if line.startswith("**") and not line.startswith("**瓦倫"):
                cap = line.split("**")[1]
            elif line.startswith("**瓦倫"):
                cap = "瓦倫王國的三區"
    if rows:
        out.append((cap, rows))
    return out


story.append(P("地名與環境", "h2"))
story.append(P("依作者的手繪地圖整理。標＊的是新取的名字，等作者確認。", "small"))
for cap, rows in md_tables("### 地名總表與環境", "### 周邊勢力") + md_tables("**瓦倫王國的三區**", "### 王國各地的領主"):
    n = len(rows[0])
    widths = [30 * mm, 34 * mm, 98 * mm] if n == 3 else [28 * mm, 30 * mm, 30 * mm, 74 * mm]
    story += [Spacer(1, 6), P(cap, "h3"), table(rows, widths)]
story.append(PageBreak())

# 作者的手繪地圖（tools/storybook/maps/，上為北）
MAPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "maps")
story.append(P("作者的手繪地圖", "h2"))
for f, cap in [("1_factions", "勢力圖：永夜之地、守望荒原、三冠共和國、艾爾德蘭王國、瓦倫王國、梅瑞亞自由聯邦"),
               ("2_towns", "城鎮圖：各國的城鎮與分區"),
               ("3_terrain", "地形圖：草地、森林、山脈、沙漠"),
               ("4_water", "水圖：河流與湖泊"),
               ("5_sea_mist", "海與迷霧圖：深藍的波紋是海，淺藍的捲紋是迷霧")]:
    path = os.path.join(MAPS, f + ".jpg")
    if not os.path.exists(path):
        continue
    from PIL import Image as PILImage
    w, h = PILImage.open(path).size
    width = 150 * mm
    story.append(KeepTogether([Image(path, width=width, height=width * h / w), P(cap, "small"), Spacer(1, 6)]))
story.append(PageBreak())

# 二、角色
story += [P("二、角色一覽", "h1"),
          P("頭像是遊戲目前用程式畫的暫代圖，之後換成正式的劇情立繪（建議 128×128 以上）。", "small"), Spacer(1, 6)]
chars = [
    ("master", "賽恩", "主角・公會長", "序章",
     "小時候在東境戰爭中失去家人，一直流浪，後來靠自己的實力四處行商，創立白帆商會，夥伴就是家人。精明、愛算帳，但心軟。",
     "玩家本人。白帆被大商會擠出王都後，想去北境賺戰爭財，路上遇到魔物大軍，失去貨物與夥伴，被霜溪鎮的守兵救起；看到失去一切仍守著城鎮的領主，決定留下來成立冒險者公會。第三章在墓穴找到被奪走的白帆貨車，結局得知夥伴還活著。"),
    ("noble", "艾莉諾・凡斯", "霜溪鎮的年輕領主", "序章",
     "父親在北境戰爭中守城戰死，她失去一切仍守著城鎮。認真又好強，不太相信外人，對主角的信任要慢慢建立。",
     "所有建設都要向她申請，信任度決定審核結果。父親生前在調查北方封印，第三章她交出父親的日記，結局授予邊境特許狀，讓主角的商會可以跨出國境。"),
    ("warrior", "提歐", "冒險團隊「破曉之刃」隊長", "序章",
     "年輕、衝動、想出名，什麼魔物都不怕。",
     "第一支和公會合作的冒險團隊，玩家看著他們從菜鳥成長。支線「菜鳥的第一步」的委託人。可能在地城陣亡，主線不會因此卡住。"),
    ("knight", "哈爾德", "鎮上守兵隊長，老騎士", "第一章",
     "服侍過前任領主。一開始看不起冒險者：「拿錢辦事的傭兵，出了事第一個逃跑。」",
     "第三章守住第一次突襲後，主動提出城防協議，成為可靠的夥伴。"),
    ("smith", "瑪格", "流浪的鐵匠", "第二章",
     "脾氣直，熟悉礦石。第一個來鎮上開店的外來商人。",
     "可以合作的外來商人，透露舊礦坑「最近有人在挖」。支線「鐵匠的傳家錘」的委託人。"),
    ("merchant", "奧斯瓦德・梅爾", "金秤商會的代表", "第二章",
     "從王都來的大商人，說話客氣，手段強硬，想壟斷邊境的貿易。",
     "主要的競爭對手：搶市集用地、和公會搶客人。第二章結尾的選擇決定他的下場（揭發、私下交易、收購）。"),
    ("keeper", "灰袍旅人", "守護北方封印的最後一位守門人", "第四章",
     "身分不明，說話神祕。",
     "第四章揭開真相：封印要靠魔晶維持，戰爭爆發那天運魔晶的隊伍被攔截。結局交出失散的白帆夥伴託他轉交的信。"),
    ("veteran", "格倫", "老冒險者", "第三章（支線）",
     "年輕時就在這一帶闖蕩，二十年前和三個同伴進了亡者墓穴，只有他活著出來。",
     "支線「老兵的最後一戰」：成為公會兵，想再進一次墓穴找回同伴的遺物。設計上是很多支線的起點。"),
]
for look, name, role, first, personality, part in chars:
    img = portrait(look, 20 * mm)
    info = [P(f"<font size=13 color='#5a3a22'>{name}</font>　<font color='#a8741a'>{role}</font>", "body"),
            P(f"初次登場：{first}", "small"), Spacer(1, 2),
            P(f"<font color='#6b5a48'>個性</font>　{personality}", "cell"),
            P(f"<font color='#6b5a48'>劇情</font>　{part}", "cell")]
    tb = Table([[img, info]], colWidths=[24 * mm, 138 * mm])
    tb.setStyle(TableStyle([("VALIGN", (0, 0), (-1, -1), "TOP"), ("LINEBELOW", (0, 0), (-1, -1), 0.5, LINE),
                            ("TOPPADDING", (0, 0), (-1, -1), 6), ("BOTTOMPADDING", (0, 0), (-1, -1), 8)]))
    story.append(KeepTogether([tb]))
story += [Spacer(1, 8), P("配角與其他人物", "h2"), table([
    ["人物", "說明"],
    ["艾德溫（香料商）、露娜（藥草商）、布魯諾（旅店老闆）、茉兒（裁縫）", "一般的外來商人。第三章之後，霜溪鎮變成「鎮」「城」時陸續來開店，沒有劇情對話。"],
    ["冒險者、工人、偵察兵、公會兵", "名字隨機產生，會成長、受傷，也可能在地城陣亡。陣亡名單會記錄在戰報裡。"],
], [62 * mm, 100 * mm]), PageBreak()]

# 三、主線總覽
story += [P("三、主線總覽", "h1"), table([
    ["章節", "主要事件", "首領", "這一章開放的玩法"],
    ["序章　路過的行商", "行商在北境戰爭中落難，被霜溪鎮的守兵救起，提議成立公會；領主要求七天內解決哥布林", "哥布林頭目", "建設申請、委託與招標、櫃台與收購、冒險團隊、工人"],
    ["第一章　站穩腳步", "冒險者陸續到來；哈爾德看不起公會；巨熊阻斷商路", "霧中巨熊", "偵察兵、公會兵、店的定價、貸款（免費版玩到這裡）"],
    ["第二章　金秤商會", "瑪格與奧斯瓦德到來；市集用地的三方談判；礦坑偷挖魔晶的帳冊", "鐵甲蜈蚣", "外來商人、三方談判與私下行動、合作與收購"],
    ["第三章　邊境的威脅", "第一次魔物突襲；城防協議；骷髏兵來自墓穴；被奪走的白帆貨車與前任領主的日記", "墓穴巫妖", "突襲與緊急委託、城防協議、值夜班"],
    ["第四章　深淵之門", "灰袍旅人揭開封印的真相；第二章選擇的後果；準備五顆魔晶；最終戰", "赤鱗飛龍、深淵之主", "—"],
    ["結局之後", "失散的夥伴還活著、往南方去了；公會獲得邊境特許狀；自由經營", "深淵之主（裂隙）", "深淵裂隙、城鎮擴建"],
], [32 * mm, 64 * mm, 24 * mm, 42 * mm]), Spacer(1, 8),
    note("推進方式：每一章有「章節目標」（遊戲裡在畫面上方與「公會長 → 目標」隨時可以看），完成目標、攻破該章的地城就會播下一段劇情。主線不會因為冒險者陣亡或選擇而卡住。"),
    PageBreak()]

# 四～八、各章
story += [P("四、序章　路過的行商", "h1"),
          P("北境戰爭爆發，魔物大軍打到霜溪鎮。主角的白帆商會剛被擠出王都，想去北境賺一筆戰爭財，卻在山路上撞見魔物，失去貨物和夥伴，被守兵隊長哈爾德救進鎮裡。看著父親戰死、仍站在廢墟裡守護城鎮的年輕領主艾莉諾，主角提議成立冒險者公會。艾莉諾半信半疑，先借出一間沒被燒掉的倉庫，條件是七天內解決鎮外的哥布林。", "body"),
          Spacer(1, 4), P("章節目標", "h2"),
          table([["目標"], ["向領主申請土地，蓋一間自己的店"], ["等新的店完工"], ["到「委託」受理領主的委託，交給櫃台招標"], ["把領主的委託交給一支冒險團隊"],
                 ["雇用一位工人顧櫃台"], ["收購冒險者帶回來的素材"], ["攻破哥布林洞窟（把委託交給團隊後七天內）"]], [162 * mm]),
          P("劇情對話", "h2")]
story += scene("抵達霜溪鎮", "arrive", "開新局")
story += scene("第一次申請", "first_apply", "送出第一件建設申請")
story += scene("申請通過", "first_granted", "第一件申請被批准（第一件一定通過）")
story += scene("破曉之刃", "kai", "第一塊地批准之後，櫃台開門（8 點）時第一支冒險團隊上門")
story += scene("超過期限", "goblin_late", "把領主的委託交給團隊後七天，還沒攻破哥布林洞窟（只有這時才出現）", "信任度 −5")
story += scene("哥布林被趕走", "goblins_cleared", "攻破哥布林洞窟", "信任度 +10，進入第一章")
story.append(PageBreak())

story += [P("五、第一章　站穩腳步", "h1"),
          P("消息傳開，冒險者陸續來到霜溪鎮。守兵隊長哈爾德看不起冒險者，主角決定讓公會自己招募公會兵。商隊說東邊森林有巨熊出沒，貨運不進來，公會派偵察兵找到迷霧森林，打倒霧中巨熊，商路重新暢通。", "body"),
          Spacer(1, 4), P("章節目標", "h2"),
          table([["目標"], ["開第二家自己的店"], ["雇用偵察兵，在東邊森林找到熊的巢穴"], ["招募一位公會兵"], ["攻破迷霧森林，打倒霧中巨熊"]], [162 * mm]),
          P("劇情對話", "h2")]
story += scene("巨熊的傳聞", "ch1_start", "序章結束後")
story += scene("守兵隊長", "byron", "第一章開始後，第一次派偵察兵出城")
story += scene("找到迷霧森林", "forest_found", "偵察兵找到第 2 個地城")
story += scene("商路暢通", "ch1_end", "攻破迷霧森林", "信任度 +15，進入第二章；冒險者可以付費使用領主的訓練場（同時 2 人）")
story += [note("手機免費版玩到這裡結束，購買完整版才能繼續第二章（電腦版試玩版同樣）。", WARN), PageBreak()]

story += [P("六、第二章　金秤商會", "h1"),
          P("商路暢通後，來了兩位外地商人：流浪鐵匠瑪格，以及王都金秤商會的奧斯瓦德。兩邊都想要市集旁的土地，領主召開三方談判；談判前可以送禮給領主、和對手協調，或派公會兵搗亂。瑪格提到舊礦坑半夜有人在挖，公會在礦坑深處找到金秤商會偷挖魔晶的帳冊，玩家要決定怎麼處理。", "body"),
          Spacer(1, 4), P("章節目標", "h2"),
          table([["目標"], ["完成市集用地的三方談判（輸贏都會推進劇情）"], ["和外來商人合夥，或收購一家店"], ["派偵察兵調查西側荒地的舊礦坑"], ["攻破廢棄礦坑，打倒鐵甲蜈蚣"]], [162 * mm]),
          P("劇情對話", "h2")]
story += scene("兩位外地商人", "ch2_start", "第一章結束後（需要完整版）", "兩天後三方談判")
story += scene("談判之後", "talk_done", "三方談判結束")
story += scene("礦坑的痕跡", "mine_found", "偵察兵找到第 3 個地城")
story += scene("帳冊（選擇）", "ch2_end", "攻破廢棄礦坑", "依選擇而定（見第十節），進入第三章")
story += scene("商會執照", "license", "看完帳冊之後", "領主答應核發商會執照；目標清單出現「成立白帆商會」（公會 C 級、金庫 30 萬艾格爾）")
story += scene("白帆再起", "commerce_founded", "在「公會 → 商會」分頁成立商會（之後任何時候都可以，不卡主線）", "白帆商會成立，可以派商隊到其他城鎮做生意")
story.append(PageBreak())

story += [P("七、第三章　邊境的威脅", "h1"),
          P("成群的魔物往南移動，第一次突襲來襲。公會發布緊急委託，和哈爾德的守兵一起守住城鎮，哈爾德因此提出城防協議。突襲的魔物裡混著骷髏兵，足跡通往亡者墓穴，那裡正是前任領主戰死前最後追查的地方。主角在墓穴深處找到序章被奪走的白帆貨車，夥伴的腳印往外延伸，艾莉諾交出父親的日記：北方的封印正在變弱。", "body"),
          Spacer(1, 4), P("章節目標", "h2"),
          table([["目標"], ["守住第一次突襲（3 天後的晚上）"], ["和哈爾德簽訂城防協議"], ["派偵察兵到東邊森林，追查骷髏兵的來源"], ["攻破亡者墓穴，打倒墓穴巫妖"]], [162 * mm]),
          P("劇情對話", "h2")]
story += scene("南移的魔物", "ch3_start", "第二章結束後", "3 天後的晚上第一次突襲")
story += scene("城防協議（選擇）", "first_raid_done", "守住第一次突襲", "簽訂後突襲時守兵戰力 ×1.6，訓練場打七折、同時 4 人；信任度不到 40 要付 6,000 艾格爾")
story += scene("骷髏兵的足跡", "undead", "偵察兵找到第 4 個地城")
story += scene("燒毀的貨車", "ch3_end", "攻破亡者墓穴", "進入第四章")
story.append(PageBreak())

story += [P("八、第四章　深淵之門", "h1"),
          P("灰袍旅人在公會門口等著主角，說出真相：封印要靠魔晶維持，戰爭爆發那天運魔晶的隊伍被攔截，加上礦坑被亂挖，封印快撐不住了。主角打通飛龍斷崖、準備五顆魔晶，第二章的選擇也在這時揭曉後果。最後攻入深淵之門，打倒深淵之主，重新封印深淵。", "body"),
          Spacer(1, 4), P("章節目標", "h2"),
          table([["目標"], ["派偵察兵到西側荒地找到飛龍斷崖，攻破飛龍斷崖，打倒赤鱗飛龍"], ["準備 5 顆魔晶修補封印（這一章商店不會用掉最後 5 顆）"], ["派偵察兵到西側荒地找到深淵之門，攻破深淵之門，打倒深淵之主"]], [162 * mm]),
          P("劇情對話", "h2")]
story += scene("守門人", "ch4_start", "第三章結束後")
story += scene("奧斯瓦德的報復", "ch4_mercs", "第二章選了「揭發」才會出現", "2 天後的晚上傭兵來襲")
story += scene("說好的魔晶", "ch4_deal", "第二章選了「私下交易」才會出現", "魔晶 +3；40% 機率被領主發現，信任度 −20")
story += scene("瑪格的閒聊", "ch4_bought", "第二章選了「收購」才會出現")
story += scene("五顆魔晶", "seal_ready", "攻破飛龍斷崖、倉庫有 5 顆魔晶", "交出 5 顆魔晶，偵察兵可以找到深淵之門")
story += scene("結局", "ending", "攻破深淵之門", "主線完成；信任度 +20、聲望 +20")
story.append(PageBreak())

# 九、結局之後
story += [P("九、結局之後", "h1"), P("遊戲沒有結束，可以一直經營下去：", "body"), Spacer(1, 4), table([
    ["內容", "說明"],
    ["深淵裂隙", "派偵察兵到西側荒地可以找到第七個地城（建議 18 級），掉落大量魔晶，可以反覆挑戰。"],
    ["城鎮成長", "繁榮度提高後，霜溪鎮從「村」變成「鎮」「城」，領主會蓋更多民宅、有更多商人來開店。電腦版的城牆會往外擴建。"],
    ["公會等級", "完成委託、守住突襲、攻破地城會累積點數，公會等級從 E 升到 S。"],
    ["支線與事件", "支線與 36 種隨機事件繼續發生。"],
    ["夥伴的下落", "結局得知失散的白帆夥伴往南方去了：預留給之後的劇情線。"],
], [32 * mm, 130 * mm]), PageBreak()]

# 十、選擇與分歧
story += [P("十、選擇與分歧", "h1"),
          P("玩家的做法會影響後面的發展，但不會讓遊戲卡關。", "body"), Spacer(1, 4),
          P("第二章結尾：怎麼處理金秤商會的帳冊", "h2"), table([
              ["選擇", "當下的效果", "第四章的發展"],
              ["揭發：把帳冊交給領主", "信任度 +10；奧斯瓦德被趕出霜溪鎮，商會的店被查封", "奧斯瓦德帶傭兵回來報復：最終戰前多一場夜間突襲"],
              ["私下交易：換取沉默", "得到 8,000 艾格爾；奧斯瓦德成為合夥人", "奧斯瓦德送來 3 顆魔晶；40% 機率被領主發現，信任度 −20"],
              ["收購：趁醜聞低價買下商會的店", "花錢（店價的一半）買下商會所有的店；奧斯瓦德離開", "瑪格閒聊；鎮上的商業由公會主導"],
          ], [44 * mm, 60 * mm, 58 * mm]), Spacer(1, 8),
          P("第二章：三方談判前的私下行動", "h2"), table([
              ["行動", "說明"],
              ["送禮給領主（3,200 艾格爾）", "談判時比較有利；但有 20% 機率被說出去，信任度 −15、聲望 −4"],
              ["和對手協調（2,400 艾格爾）", "關係夠好（或 30% 運氣）時，奧斯瓦德答應退出，用地直接歸公會；被拒絕時關係變差"],
              ["派公會兵搗亂（要有公會兵在鎮上）", "成功率 45%，每多一位公會兵 +10%；成功會削弱對手的籌碼，但有 30% 被守兵看到，信任度 −10、聲望 −5"],
          ], [44 * mm, 118 * mm]), Spacer(1, 8),
          P("談判本身比的是：公會的出價、領主的信任度、送的禮，對上奧斯瓦德的財力。贏了拿到市集用地（在上面申請的建築直接通過）；輸了劇情照樣推進。", "small"), Spacer(1, 8),
          P("第三章：城防協議", "h2"),
          P("守住第一次突襲後可以馬上簽，也可以之後在「公會長」面板簽。信任度不到 40 時要另外付 6,000 艾格爾。", "body"), Spacer(1, 8),
          P("冒險者的命運", "h2"),
          P("提歐、格倫等有名字的冒險者可能在地城陣亡。陣亡後相關的支線會失敗，主線照常進行。", "body"),
          PageBreak()]

# 十一、支線（依 SideQuests.cs 的順序；出現時機與內容的說明寫在 SIDE_INFO，新增支線時補一筆）
SIDE_INFO = {
    "kai_first": ("第一章", "讓提歐的武器、防具都到 +2，升到 5 級"),
    "rock_last": ("第三章、發現 4 個地城後", "格倫成為公會兵；公會長帶他攻破亡者墓穴"),
    "gerda_hammer": ("瑪格進駐、聲望到 40", "在東邊森林打倒 15 隻魔物，找回家傳鐵錘"),
    "lord_diary": ("第二章三方談判之後", "攻破迷霧森林、廢棄礦坑、亡者墓穴各一次，找回前任領主散落的日記"),
    "byron_drill": ("簽訂城防協議之後", "公會兵增加到 3 位，並和守兵一起再守住一次突襲"),
    "keeper_tablet": ("第三章、聲望到 120（能去西側荒地）", "在西側荒地打倒 18 隻魔物，拼回 3 塊石碑碎片"),
    "old_ledger": ("白帆商會升到 3 級、藍錨開始提防你", "派商隊到瑟瓦港和王都各跑一趟，找出藍錨與金秤當年聯手擠垮白帆的舊帳"),
}
side_text = open(SIDE, encoding="utf-8").read()
side_defs = []
for m in re.finditer(r'Id = "([a-z0-9_]+)", Title = "([^"]+)", Giver = ([^,]+),', side_text):
    sid, title, giver = m.group(1), m.group(2), m.group(3).strip()
    giver = "艾莉諾" if giver == "Town.LordName" else giver.strip('"')
    j = side_text.find("new SideDef", m.end())
    block = side_text[m.start(): j if j > 0 else len(side_text)]
    reward = re.search(r'RewardText = \$?"([^"]*)"', block).group(1)
    side_defs.append((sid, title, giver, reward, block))
story += [P(f"十一、支線（目前有 {len(side_defs)} 條）", "h1"),
          P("支線由人物提出，提出的人頭上會出現「！」，在「公會長 → 目標」接受。同時最多進行 3 條，關鍵人物陣亡就失敗。", "body"), Spacer(1, 4),
          table([["支線", "委託人", "出現時機", "內容", "獎勵"]] +
                [[t, gv, SIDE_INFO.get(sid, ("", ""))[0], SIDE_INFO.get(sid, ("", ""))[1], rw] for sid, t, gv, rw, _ in side_defs],
                [28 * mm, 16 * mm, 32 * mm, 46 * mm, 40 * mm]), Spacer(1, 6)]
for sid, title, _, _, block in side_defs:
    offer = block[block.index("Offer ="): block.index("Steps =")]
    finish = block[block.index("Finish ="):]
    SC["_o"] = {"lines": LINE_RE.findall(offer), "choices": []}
    SC["_f"] = {"lines": LINE_RE.findall(finish), "choices": []}
    story += [KeepTogether([P(f"{title}：提出時", "h3")] + dialogue("_o")), Spacer(1, 3),
              KeepTogether([P(f"{title}：完成時", "h3")] + dialogue("_f")), Spacer(1, 6)]
story += scene("舊帳：怎麼處理（選擇）", "ledger_choice", "支線「舊帳」完成後",
               "公開：藍錨 −30、金秤 −20、聲望 +10、信任度 +5｜談判：藍錨關係回到中立、得到 5 萬艾格爾")
story.append(PageBreak())

# 十二、差異
story += [P("十二、設計與遊戲目前的差異", "h1"),
          P("比對故事設計文件（docs/guild-story.md）和遊戲裡實際做的內容。要以哪一邊為準，請你決定。", "body"), Spacer(1, 4),
          table([
              ["項目", "設計", "遊戲目前"],
              ["主角名字", "由玩家取名，預設「賽恩」", "固定叫「賽恩」，還沒有取名畫面"],
              ["序章的條件", "領主給一小塊地，要蓋公會的櫃台", "領主借出一間空倉庫當公會；目標是申請土地蓋一間自己的店"],
              ["序章的破曉之刃", "目標之一是「登記第一支冒險團隊」", "開局就已經在公會裡，直接來打招呼"],
              ["第一章的目標", "完成領主的三件委託", "改成開第二家店、雇偵察兵、招募公會兵、打倒巨熊"],
              ["開放時機", "偵察兵在第一章結尾開放，公會兵在第二章", "都在第一章就開放（教學比較順）"],
              ["第二章結尾", "格倫看到魔晶說「跟北方封印用的是同一種」", "沒有這段（格倫改在第三章的支線才登場）"],
              ["收購之後", "奧斯瓦德不甘心，偶爾在支線裡搗亂", "還沒有相關的支線"],
              ["和領主的關係", "信任度高時領主提供守兵與資金、第四章親自送行；信任度低時要繳更多稅", "只做了「信任度不到 40 時城防協議要付 6,000 艾格爾」；稅率固定"],
          ], [28 * mm, 64 * mm, 70 * mm]), Spacer(1, 8),
          note("這次整理時順便修正了一處過時的文字：序章結尾原本寫著「第一章會在之後的版本加入」，已經拿掉。"),
          PageBreak()]

# 十三、待補
story += [P("十三、待補的內容", "h1"), table([
    ["項目", "說明"],
    ["另一條劇情線", "你說會補的部分。可以接在結局之後（往南方追查失散的夥伴），或和主線平行（例如奧斯瓦德、哈爾德、艾莉諾的個人故事）。"],
    ["更多支線", "設計裡還列了：失散的商隊（結局後）、村民的日常、奧斯瓦德在收購之後搗亂。"],
    ["完整的世界觀", "地理、城鎮、統治者、領主、商會與兩場戰爭已整理在第一節。還缺：王國的歷史、守門人一族的來歷。"],
    ["劇情立繪", "八位有對話的角色（見第二節），建議 128×128 以上。"],
    ["人名、地名定稿", "提案寫在 docs/guild-story.md 第一節「名稱定稿」，確認後一次全部替換。"],
], [32 * mm, 130 * mm]), Spacer(1, 10),
    note("寫好的劇情或支線，用這份 PDF 的格式（誰說的、說什麼、什麼時候觸發、有什麼效果）給我，我就能直接接進遊戲。對話可以寫長一點，我會再依遊戲節奏調整。"),
]

doc = SimpleDocTemplate(OUT, pagesize=A4, leftMargin=20 * mm, rightMargin=20 * mm, topMargin=18 * mm, bottomMargin=20 * mm,
                        title="邊境公會：角色與主線劇情", author="邊境公會")
doc.build(story, onFirstPage=on_page, onLaterPages=on_page)
print("輸出：", OUT)
