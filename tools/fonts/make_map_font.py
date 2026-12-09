"""
產生地圖用的精簡字型：只保留地圖上會出現的字，檔案從十幾 MB 變成幾十 KB。

字型：霞鶩文楷 TC（LXGW WenKai TC），SIL Open Font License 1.1，可以商用、嵌入遊戲。
原始字型從 Google Fonts 下載（第一次執行時自動下載到暫存資料夾）。

用到的字從這些地方收集：
  - Resources/Data/regions.json 的城鎮與地區名稱
  - Resources/Data/map_labels.json 的地名
  - 下面 EXTRA 裡預留的地名（之後的各國地圖會用到）
新增地名後重新執行一次就好：
  python3 tools/fonts/make_map_font.py

需要：pip install fonttools
"""
import json
import os
import sys
import tempfile
import urllib.request

from fontTools import subset

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RES = os.path.join(ROOT, "unity", "Assets", "BorderLord", "Resources")
OUT = os.path.join(RES, "Fonts", "LXGWWenKaiTC-Map.ttf")
SRC_URL = "https://fonts.gstatic.com/s/lxgwwenkaitc/v11/w8gDH20td8wNsI3f40DmtXZb48uK.ttf"  # Regular 400

# 預留：guild-story.md 第一節的地名（各國地圖之後會用到）
EXTRA = """
艾爾德蘭王國 王都索拉 刺寒山原 巨木森林 雙河平原 潮痕海岸 赤砂沙漠 霜溪鎮 寒脊礦村 莫蘭城 瑟瓦港 卡沙巴 歐瑞爾村
寒脊山脈 東邊森林 西側荒地 南邊草原 迷霧森林 莫河 蘭河 索拉河 界河 北風灣 銀灣 落日海 無歸之霧 無主砂原 霧邊群山 南境原野
永夜之地 守望荒原 封印 深淵之門 飛龍斷崖 三冠共和國 洛文 伊斯塔 卡爾德 灰石山脈 低語森林 千溪平原
瓦倫王國 鏡湖 鐵壁山脈 內圈 中圈 外圈 梅瑞亞自由聯邦 港區 中區 南區 翠蔭林 金穗平原
"""
BASIC = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz ・、。，：（）()-—?！!"


def collect():
    chars = set(EXTRA + BASIC)
    p = os.path.join(RES, "Data", "regions.json")
    if os.path.exists(p):
        d = json.load(open(p, encoding="utf-8"))
        for t in d.get("towns", []):
            chars |= set(t.get("name", "") + t.get("region", ""))
    p = os.path.join(RES, "Data", "map_labels.json")
    if os.path.exists(p):
        for l in json.load(open(p, encoding="utf-8")).get("labels", []):
            chars |= set(l.get("name", ""))
    chars.discard("\n")
    return "".join(sorted(chars))


def main():
    cache = os.path.join(tempfile.gettempdir(), "LXGWWenKaiTC-Regular.ttf")
    if not os.path.exists(cache):
        print("下載原始字型…")
        urllib.request.urlretrieve(SRC_URL, cache)
    text = collect()
    opts = subset.Options()
    opts.layout_features = ["*"]
    opts.name_IDs = ["*"]      # 保留版權與授權說明
    opts.name_languages = ["*"]
    opts.notdef_outline = True
    opts.drop_tables += ["DSIG"]
    font = subset.load_font(cache, opts)
    sub = subset.Subsetter(opts)
    sub.populate(text=text)
    sub.subset(font)
    missing = [c for c in text if ord(c) not in font.getBestCmap() and not c.isspace()]
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    subset.save_font(font, OUT, opts)
    print(f"{len(text)} 個字 → {OUT}（{os.path.getsize(OUT) // 1024} KB）")
    if missing:
        print("字型裡沒有的字：", "".join(missing))
        sys.exit(1)


if __name__ == "__main__":
    main()
