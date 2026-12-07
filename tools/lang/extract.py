#!/usr/bin/env python3
"""把程式裡的中文字串補進翻譯表。

用法（在專案根目錄）：
    python3 tools/lang/extract.py            # 更新所有翻譯表，印出統計
    python3 tools/lang/extract.py --new ja   # 新增一個語言（建立 ja.json）

做的事：
1. 掃描 unity/Assets/BorderLord/Core 與 Game 的 .cs 檔，找出含中文的字串。
   有變數的字串（$"金幣 {g.Gold}"）會變成樣板 "金幣 {0}"。
2. 更新 unity/Assets/BorderLord/Resources/Lang/*.json：已經翻好的保留，新的字串補上空白（""＝還沒翻，遊戲會顯示中文），
   程式裡沒有直接出現的句子移到檔案最後的 "_extra" 區（不刪掉；手動加的樣板放這裡也可以，遊戲照樣會用）。
3. 輸出 tools/lang/strings.csv：每個字串出現在哪個檔案第幾行，給翻譯的人參考上下文。
"""
import csv
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = [os.path.join(ROOT, "unity/Assets/BorderLord", d) for d in ("Core", "Game")]
LANG_DIR = os.path.join(ROOT, "unity/Assets/BorderLord/Resources/Lang")
CSV_OUT = os.path.join(ROOT, "tools/lang/strings.csv")
# 程式裡沒有直接出現的句子：手動加的樣板（例如組合出來的句子），或已經不再使用的句子。遊戲照樣會用。
UNUSED = "_extra"

CJK = re.compile(r"[㐀-鿿豈-﫿]")


def unescape(s):
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            n = s[i + 1]
            out.append({"n": "\n", "t": "\t", '"': '"', "\\": "\\", "'": "'", "0": "\0", "r": "\r"}.get(n, n))
            i += 2
            continue
        out.append(c)
        i += 1
    return "".join(out)


class Lexer:
    """很小的 C# 字串掃描器：略過註解與字元常值，處理一般、逐字（@）與插值（$）字串，插值裡的字串也會收集。"""

    def __init__(self, text):
        self.t = text
        self.i = 0
        self.found = []  # (字串, 行號)

    def line(self, pos):
        return self.t.count("\n", 0, pos) + 1

    def run(self):
        t = self.t
        while self.i < len(t):
            c = t[self.i]
            if t.startswith("//", self.i):
                j = t.find("\n", self.i)
                self.i = len(t) if j < 0 else j
            elif t.startswith("/*", self.i):
                j = t.find("*/", self.i + 2)
                self.i = len(t) if j < 0 else j + 2
            elif c == "'":
                self.skip_char()
            elif c in "$@" or c == '"':
                self.maybe_string()
            else:
                self.i += 1
        return self.found

    def skip_char(self):
        t = self.t
        self.i += 1
        while self.i < len(t) and t[self.i] != "'":
            self.i += 2 if t[self.i] == "\\" else 1
        self.i += 1

    def maybe_string(self):
        t = self.t
        j = self.i
        interp = verbatim = False
        while j < len(t) and t[j] in "$@":
            interp |= t[j] == "$"
            verbatim |= t[j] == "@"
            j += 1
        if j >= len(t) or t[j] != '"':
            self.i += 1
            return
        start = self.i
        self.i = j + 1
        text = self.read_body(interp, verbatim)
        if text is not None and CJK.search(text):
            self.found.append((text, self.line(start)))

    def read_body(self, interp, verbatim):
        """從開頭的引號之後讀到結尾的引號，回傳樣板文字（插值變成 {0}、{1}…）"""
        t = self.t
        out = []
        holes = 0
        while self.i < len(t):
            c = t[self.i]
            if c == '"':
                if verbatim and t.startswith('""', self.i):
                    out.append('"')
                    self.i += 2
                    continue
                self.i += 1
                s = "".join(out)
                return s if verbatim else unescape(s)
            if c == "\\" and not verbatim:
                out.append(t[self.i:self.i + 2])
                self.i += 2
                continue
            if interp and c == "{":
                if t.startswith("{{", self.i):
                    out.append("{")
                    self.i += 2
                    continue
                self.skip_hole()
                out.append("{%d}" % holes)
                holes += 1
                continue
            if interp and t.startswith("}}", self.i):
                out.append("}")
                self.i += 2
                continue
            if c == "\n" and not verbatim:
                return None  # 不完整的字串，放棄
            out.append(c)
            self.i += 1
        return None

    def skip_hole(self):
        """略過插值 {…}，裡面的字串常值也收集起來"""
        t = self.t
        self.i += 1
        depth = 0
        while self.i < len(t):
            c = t[self.i]
            if c in "({[":
                depth += 1
            elif c in ")]":
                depth -= 1
            elif c == "}":
                if depth == 0:
                    self.i += 1
                    return
                depth -= 1
            elif c == "'":
                self.skip_char()
                continue
            elif c in '"$@':
                self.maybe_string()
                continue
            self.i += 1


def collect():
    keys = {}  # 字串 → [位置]
    for d in SRC:
        for dp, _, fs in os.walk(d):
            for f in sorted(fs):
                if not f.endswith(".cs"):
                    continue
                path = os.path.join(dp, f)
                rel = os.path.relpath(path, ROOT)
                with open(path, encoding="utf-8") as fh:
                    for s, ln in Lexer(fh.read()).run():
                        keys.setdefault(s, []).append(f"{rel}:{ln}")
    return keys


def load(path):
    if not os.path.exists(path):
        return {}
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def main():
    os.makedirs(LANG_DIR, exist_ok=True)
    if len(sys.argv) >= 3 and sys.argv[1] == "--new":
        p = os.path.join(LANG_DIR, sys.argv[2] + ".json")
        if not os.path.exists(p):
            with open(p, "w", encoding="utf-8") as fh:
                fh.write("{}\n")
            print(f"建立了 {os.path.relpath(p, ROOT)}；記得在 Game/LangKit.cs 的 Languages 加上這個語言。")

    keys = collect()
    order = list(keys)
    chars = sum(len(CJK.findall(k)) for k in order)
    print(f"程式裡共有 {len(order)} 個中文字串（樣板），約 {chars} 個中文字。")

    with open(CSV_OUT, "w", encoding="utf-8-sig", newline="") as fh:
        w = csv.writer(fh)
        w.writerow(["中文原文", "出現的位置"])
        for k in order:
            w.writerow([k, " ".join(keys[k][:5]) + (" …" if len(keys[k]) > 5 else "")])

    for f in sorted(os.listdir(LANG_DIR)):
        if not f.endswith(".json"):
            continue
        p = os.path.join(LANG_DIR, f)
        old = load(p)
        unused_old = old.pop(UNUSED, {}) or {}
        unused_old.update(old.pop("_unused", {}) or {})
        merged = {}
        for k in order:
            merged[k] = old.get(k) or unused_old.get(k) or ""
        unused = {k: v for k, v in list(old.items()) + list(unused_old.items()) if k not in merged and v}
        if unused:
            merged[UNUSED] = unused
        with open(p, "w", encoding="utf-8") as fh:
            json.dump(merged, fh, ensure_ascii=False, indent=1)
            fh.write("\n")
        done = sum(1 for k in order if merged[k])
        done_chars = sum(len(CJK.findall(k)) for k in order if merged[k])
        print(f"  {f}：已翻 {done}／{len(order)} 句（{done_chars * 100 // max(1, chars)}% 的字數）" + (f"，另外 {len(unused)} 句放在 {UNUSED}" if unused else ""))


if __name__ == "__main__":
    main()
