// 程式畫的佔位圖案（沒有自製美術圖時用）：地面、道路、城牆、樹、建築、人物、魔物。
// 全部是像素風，物件有深色外框，光從左上方來。只用到 Pix、Color32、Mathf 與核心資料，
// 可以在 Unity 以外輸出預覽圖（tools/ArtPreview）。自製美術圖的讀取在 ArtLib，透過下面的委派接進來。
using System;
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using UnityEngine;

namespace BorderLord.App
{
    public enum Pose { Idle, Step, Swing, Down }

    public static class PixArt
    {
        const int TS = World.TileSize;

        /// <summary>自製地面格：(檔名, 變化版種子, 高度) → 16×高度 的圖；沒有就回傳 null</summary>
        public static Func<string, int, int, Pix> UserTile = (k, s, h) => null;
        /// <summary>是否有這張自製圖</summary>
        public static Func<string, bool> HasUser = k => false;

        // ── 2 倍地面（需求 A-3）：有 @2x 地面圖時，地面大圖改成每格 32 像素 ──
        /// <summary>原尺寸（每格 32 像素）的自製地面格；不是 @2x 的回傳 null</summary>
        public static Func<string, int, Pix> UserTileHi = (k, s) => null;
        /// <summary>要不要用 2 倍地面（有 @2x 的草地時）</summary>
        public static Func<bool> WantHi = () => false;
        /// <summary>2 倍模式下的地面畫布（每格 32 像素）；不在 2 倍模式時是 null</summary>
        public static Pix HiCanvas { get; private set; }
        static List<Action<Pix>> hiLate;
        /// <summary>2 倍模式：等合成完再畫上去的東西（原尺寸的自製裝飾）</summary>
        public static void QueueHi(Action<Pix> draw) => hiLate?.Add(draw);

        static void BeginHi(int w, int h)
        {
            HiCanvas = WantHi() ? new Pix(w * 2, h * 2) : null;
            hiLate = HiCanvas != null ? new List<Action<Pix>>() : null;
        }

        /// <summary>
        /// 結束 2 倍模式：地面畫布（原尺寸的自製地面格）在下，程式畫的部分（牆、小路、暫代草地、花……）放大兩倍疊上去，
        /// 最後畫原尺寸的自製裝飾。不在 2 倍模式時直接回傳 p
        /// </summary>
        static Pix EndHi(Pix p)
        {
            var hi = HiCanvas;
            if (hi == null) return p;
            for (int y = 0; y < p.H; y++)
                for (int x = 0; x < p.W; x++)
                {
                    var c = p.Get(x, y);
                    if (c.a == 0) continue;
                    hi.Dot(x * 2, y * 2, c);
                    hi.Dot(x * 2 + 1, y * 2, c);
                    hi.Dot(x * 2, y * 2 + 1, c);
                    hi.Dot(x * 2 + 1, y * 2 + 1, c);
                }
            foreach (var a in hiLate) a(hi);
            HiCanvas = null;
            hiLate = null;
            return hi;
        }
        /// <summary>把自製裝飾（樹、石頭、花）貼到地面上，底部中央對準 (cx, bottom)；沒有圖就回傳 false</summary>
        public static Func<Pix, string, int, float, float, bool> Decor = (p, k, s, x, y) => false;

        static Color32 C(string hex, byte a = 255) => Pix.C(hex, a);
        static float H(int x, int y, int k = 0) => Pix.Hash(x, y, k);
        static Color32 Mix(Color32 a, Color32 b, float t) => Pix.Mix(a, b, t);
        static Color32 Mul(Color32 c, float k) => Pix.Mul(c, k);
        static readonly Color32 Line = new Color32(34, 22, 14, 255);
        static readonly Color32 ShadowC = new Color32(10, 16, 6, 80);

        // ════════════════ 地面 ════════════════
        sealed class GrassStyle
        {
            public Color32[] Tones;
            public Color32 Tuft, Tip;
            public float Tufts;
        }

        static readonly GrassStyle TownGrass = new GrassStyle { Tones = new[] { C("#6c9e4b"), C("#78ab55"), C("#86b960") }, Tuft = C("#5a8a3e"), Tip = C("#a5d277"), Tufts = 0.5f };
        static readonly GrassStyle WildGrass = new GrassStyle { Tones = new[] { C("#3b6936"), C("#44743c"), C("#4f8143") }, Tuft = C("#30592d"), Tip = C("#66994f"), Tufts = 0.8f };

        static void GrassTile(Pix p, int tx, int ty, GrassStyle s, int k)
        {
            int px = tx * TS, py = ty * TS;
            for (int y = 0; y < TS; y++)
                for (int x = 0; x < TS; x++)
                {
                    int gx = px + x, gy = py + y;
                    float n = Pix.Noise(gx, gy, 46, k) * 0.7f + Pix.Noise(gx, gy, 11, k + 1) * 0.3f + (H(gx, gy, k + 2) - 0.5f) * 0.08f;
                    int lv = n < 0.43f ? 0 : n < 0.6f ? 1 : 2;
                    var c = s.Tones[lv];
                    float sp = H(gx, gy, k + 3);
                    if (sp > 0.985f) c = s.Tip;
                    else if (sp < 0.015f) c = s.Tuft;
                    p.Set(gx, gy, c);
                }
            // 草叢：小小的 V 字
            for (int i = 0; i < 3; i++)
            {
                if (H(tx, ty, k + 10 + i) > s.Tufts) continue;
                int x = px + 2 + (int)(H(tx, ty, k + 20 + i) * 11), y = py + 3 + (int)(H(tx, ty, k + 30 + i) * 11);
                p.Set(x, y, s.Tuft);
                p.Set(x + 2, y, s.Tuft);
                p.Set(x + 1, y + 1, s.Tuft);
                p.Set(x, y - 1, s.Tip);
                p.Set(x + 2, y - 1, s.Tip);
            }
        }

        static void GroundTile(Pix p, string key, int x, int y, GrassStyle s, int k)
        {
            if (HiCanvas != null && UserTileHi(key, (int)(H(x, y, 1) * 97)) is Pix hu)
            {
                HiCanvas.Blit(hu, x * TS * 2, y * TS * 2);
                return;
            }
            var u = UserTile(key, (int)(H(x, y, 1) * 97), TS);
            if (u != null) p.Blit(u, x * TS, y * TS);
            else GrassTile(p, x, y, s, k);
        }

        static readonly Color32[] DirtTones = { C("#9c774b"), C("#ab8656"), C("#b99562") };

        /// <summary>泥土小路：邊緣不規則地和草地交錯，裡面有小石子</summary>
        static void DirtTile(Pix p, int tx, int ty, Func<int, int, bool> isPath, Color32[] tones = null)
        {
            if (HiCanvas != null && UserTileHi("tiles/dirt", (int)(H(tx, ty, 2) * 97)) is Pix hu)
            {
                HiCanvas.Blit(hu, tx * TS * 2, ty * TS * 2);
                return;
            }
            var u = UserTile("tiles/dirt", (int)(H(tx, ty, 2) * 97), TS);
            if (u != null)
            {
                p.Blit(u, tx * TS, ty * TS);
                return;
            }
            tones = tones ?? DirtTones;
            bool l = isPath(tx - 1, ty), r = isPath(tx + 1, ty), up = isPath(tx, ty - 1), dn = isPath(tx, ty + 1);
            int px = tx * TS, py = ty * TS;
            for (int y = 0; y < TS; y++)
                for (int x = 0; x < TS; x++)
                {
                    int gx = px + x, gy = py + y;
                    float edge = 99;
                    if (!l) edge = Mathf.Min(edge, x);
                    if (!r) edge = Mathf.Min(edge, TS - 1 - x);
                    if (!up) edge = Mathf.Min(edge, y);
                    if (!dn) edge = Mathf.Min(edge, TS - 1 - y);
                    // 對角也是草地時，圓一下角
                    if (l && up && !isPath(tx - 1, ty - 1)) edge = Mathf.Min(edge, Mathf.Max(x, y) + 0.5f);
                    if (r && up && !isPath(tx + 1, ty - 1)) edge = Mathf.Min(edge, Mathf.Max(TS - 1 - x, y) + 0.5f);
                    if (l && dn && !isPath(tx - 1, ty + 1)) edge = Mathf.Min(edge, Mathf.Max(x, TS - 1 - y) + 0.5f);
                    if (r && dn && !isPath(tx + 1, ty + 1)) edge = Mathf.Min(edge, Mathf.Max(TS - 1 - x, TS - 1 - y) + 0.5f);
                    float jag = 1 + Pix.Noise(gx, gy, 3, 77) * 2.2f;
                    if (edge < jag) continue;
                    float n = Pix.Noise(gx, gy, 9, 40) + (H(gx, gy, 41) - 0.5f) * 0.25f;
                    var c = tones[n < 0.4f ? 0 : n < 0.68f ? 1 : 2];
                    if (edge < jag + 1.2f) c = Mul(tones[0], 0.9f);
                    p.Set(gx, gy, c);
                }
            for (int i = 0; i < 2; i++)
            {
                int x = px + 3 + (int)(H(tx, ty, 50 + i) * 9), y = py + 3 + (int)(H(tx, ty, 60 + i) * 9);
                p.Set(x, y, C("#d2b98e"));
                p.Set(x + 1, y, C("#c4a67a"));
                p.Set(x, y + 1, Mul(tones[0], 0.8f));
                p.Set(x + 1, y + 1, Mul(tones[0], 0.8f));
            }
        }

        static void Flower(Pix p, float x, float y, Color32 c)
        {
            int ix = (int)x, iy = (int)y;
            p.Set(ix, iy + 1, C("#3f7a35"));
            p.Set(ix - 1, iy, c);
            p.Set(ix + 1, iy, c);
            p.Set(ix, iy - 1, c);
            p.Set(ix, iy, C("#ffe27a"));
        }

        static void Rock(Pix p, float cx, float bottom, float s)
        {
            var r = new Pix(16, 12);
            float x = 8, y = 11 - s * 0.7f;
            r.Ellipse(x, y, s, s * 0.7f, C("#7c776e"));
            r.Ellipse(x - s * 0.15f, y - s * 0.12f, s * 0.8f, s * 0.5f, C("#9b968b"));
            r.Ellipse(x - s * 0.35f, y - s * 0.3f, s * 0.35f, s * 0.22f, C("#bdb8ac"));
            r.Outline(Line);
            p.Ellipse(cx, bottom - 1, s + 1, 2, ShadowC);
            p.Blit(r, (int)(cx - 8), (int)(bottom - 12));
        }

        /// <summary>樹：圓圓的樹冠（三種深淺）、樹幹、外框與影子；pine 是針葉樹</summary>
        static void Tree(Pix p, float cx, float bottom, Color32[] tone, float size, bool pine, int seed)
        {
            var t = new Pix(28, 34);
            float x = 14, by = 32;
            var trunk = C("#5a3820");
            if (pine)
            {
                t.Rect(x - 1.5f, by - 6, 3, 6, trunk);
                for (int i = 0; i < 3; i++)
                {
                    float w = (9 - i * 2.2f) * size, top = by - 5 - (i + 1) * 7 * size, h = 9 * size;
                    for (int yy = 0; yy < h; yy++)
                    {
                        float hw = w * (yy + 1) / h;
                        t.Rect(x - hw, top + yy, hw * 2, 1, tone[0]);
                        t.Rect(x - hw, top + yy, hw * 1.1f, 1, tone[1]);
                        if (yy < h * 0.5f) t.Rect(x - hw * 0.6f, top + yy, hw * 0.5f, 1, tone[2]);
                    }
                }
            }
            else
            {
                t.Rect(x - 1.5f, by - 9, 3, 9, trunk);
                t.Rect(x - 1.5f, by - 9, 1, 9, Mul(trunk, 1.3f));
                float cy = by - 9 - 7 * size;
                float r = 8 * size;
                t.Circle(x, cy, r, tone[0]);
                t.Circle(x - r * 0.55f, cy + r * 0.2f, r * 0.68f, tone[0]);
                t.Circle(x + r * 0.55f, cy + r * 0.25f, r * 0.62f, tone[0]);
                t.Circle(x - r * 0.15f, cy - r * 0.15f, r * 0.8f, tone[1]);
                t.Circle(x - r * 0.6f, cy + r * 0.05f, r * 0.45f, tone[1]);
                t.Circle(x - r * 0.35f, cy - r * 0.45f, r * 0.38f, tone[2]);
                t.Circle(x + r * 0.2f, cy - r * 0.5f, r * 0.22f, tone[2]);
                // 葉子的點點
                for (int i = 0; i < 10; i++)
                {
                    int dx = (int)((H(seed, i, 1) - 0.5f) * r * 1.6f), dy = (int)((H(seed, i, 2) - 0.5f) * r * 1.4f);
                    var c = t.Get((int)x + dx, (int)cy + dy);
                    if (c.a > 0) t.Set((int)x + dx, (int)cy + dy, H(seed, i, 3) < 0.5f ? Mul(c, 0.82f) : Mul(c, 1.15f));
                }
            }
            t.Outline(Line);
            p.Ellipse(cx + 1, bottom - 1, 7 * size, 2.4f * size, ShadowC);
            p.Blit(t, (int)(cx - 14), (int)(bottom - 32));
        }

        static void Bush(Pix p, float cx, float bottom, Color32[] tone)
        {
            var t = new Pix(14, 10);
            t.Ellipse(7, 6, 6, 3.6f, tone[0]);
            t.Ellipse(6, 5, 4.5f, 2.8f, tone[1]);
            t.Ellipse(5, 4, 2, 1.4f, tone[2]);
            t.Outline(Line);
            p.Ellipse(cx, bottom - 1, 6, 1.6f, ShadowC);
            p.Blit(t, (int)(cx - 7), (int)(bottom - 10));
        }

        static Color32[] TownTreeColors => TownTree;
        static readonly Color32[] TownTree = { C("#24502c"), C("#33703a"), C("#4a8c46") };

        static bool OnTownPath(int x, int y) => World.IsExitPath(x, y);

        public static Pix TownGround(int expand = 0)
        {
            var (x0, y0, x1, y1) = World.Bounds(expand);
            bool In(int x, int y) => World.InTown(x, y, expand);
            BeginHi(World.TownW * TS, World.TownH * TS);
            var p = new Pix(World.TownW * TS, World.TownH * TS);
            for (int y = 0; y < World.TownH; y++)
                for (int x = 0; x < World.TownW; x++)
                {
                    if (In(x, y)) GroundTile(p, "tiles/grass", x, y, TownGrass, 100);
                    else GroundTile(p, "tiles/grass_wild", x, y, WildGrass, 200);
                }
            foreach (var e in World.Exits.Values)
                foreach (var t in e.Path) DirtTile(p, t.X, t.Y, OnTownPath);
            TownWall(p, x0, y0, x1, y1);
            // 城外的樹、草叢與花
            for (int y = 0; y < World.TownH; y++)
                for (int x = 0; x < World.TownW; x++)
                {
                    if (In(x, y) || World.IsExitPath(x, y)) continue;
                    bool near = x >= x0 - 1 && x <= x1 + 1 && y >= y0 - 1 && y <= y1 + 1;
                    float r = H(x, y, 7);
                    bool byPath = false;
                    foreach (var e in World.Exits.Values)
                        foreach (var t in e.Path)
                            if (Mathf.Abs(t.X - x) + Mathf.Abs(t.Y - y) <= 1) byPath = true;
                    float cx = x * TS + 8 + (H(x, y, 3) - 0.5f) * 5, bottom = y * TS + 15;
                    if (!near && r < 0.34f && !byPath)
                    {
                        if (!Decor(p, "tiles/tree", (int)(H(x, y, 8) * 97), cx, bottom)) Tree(p, cx, bottom, TownTree, 0.85f + H(x, y, 4) * 0.3f, false, x * 31 + y);
                    }
                    else if (!near && r < 0.42f && !byPath) Bush(p, cx, bottom, TownTree);
                    else if (r > 0.9f && !Decor(p, "tiles/flower", (int)(H(x, y, 6) * 97), x * TS + 8, y * TS + 10)) Flower(p, x * TS + 4 + H(x, y, 4) * 8, y * TS + 4 + H(x, y, 5) * 8, C("#e8a3d8"));
                }
            // 城內的小花
            Color32[] fc = { C("#f5f0ff"), C("#ffb3d1"), C("#ffe27a"), C("#a9c8ff") };
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (!World.IsExitPath(x, y) && H(x, y, 9) > 0.92f && !Decor(p, "tiles/flower", (int)(H(x, y, 7) * 97), x * TS + 8, y * TS + 10))
                        Flower(p, x * TS + 3 + H(x, y, 4) * 10, y * TS + 3 + H(x, y, 5) * 10, fc[(int)(H(x, y, 6) * 4)]);
            return EndHi(p);
        }

        /// <summary>城鎮四周的矮石牆，出口留空、兩側有石柱</summary>
        static void TownWall(Pix p, int x0, int y0, int x1, int y1)
        {
            var top = C("#c3bbae");
            var face = C("#968e81");
            var dark = C("#6f685e");
            // 橫的牆（上、下）：上面 3 像素是牆頂，下面 4 像素是牆面
            void HWall(int x, int y0)
            {
                int px = x * TS;
                for (int i = 0; i < TS; i++)
                {
                    int gx = px + i;
                    p.Set(gx, y0, Line);
                    p.Set(gx, y0 + 1, Mul(top, 1.08f));
                    p.Set(gx, y0 + 2, top);
                    p.Set(gx, y0 + 3, Mul(top, 0.92f));
                    for (int k = 4; k < 8; k++)
                    {
                        bool mortar = k == 5 && true ? false : false;
                        int row = k < 6 ? 0 : 1;
                        bool joint = (gx + row * 4) % 8 == 0;
                        var c = joint ? dark : Mul(face, 0.94f + H(gx / 8, y0 + row, 3) * 0.12f);
                        if (k == 6) c = dark;
                        p.Set(gx, y0 + k, c);
                    }
                    p.Set(gx, y0 + 8, Line);
                    p.Set(gx, y0 + 9, ShadowC);
                    p.Dot(gx, y0 + 10, new Color32(10, 16, 6, 40));
                }
            }
            // 直的牆（左、右）：從上方看是牆頂
            void VWall(int y, int x0)
            {
                int py = y * TS;
                for (int i = 0; i < TS; i++)
                {
                    int gy = py + i;
                    p.Set(x0, gy, Line);
                    p.Set(x0 + 1, gy, Mul(top, 1.08f));
                    p.Set(x0 + 2, gy, top);
                    p.Set(x0 + 3, gy, Mul(top, 0.9f));
                    p.Set(x0 + 4, gy, (gy % 8 == 0) ? dark : Mul(face, 0.95f));
                    p.Set(x0 + 5, gy, Line);
                    p.Dot(x0 + 6, gy, ShadowC);
                }
            }
            void Post(int cx, int y0)
            {
                p.Ellipse(cx + 1, y0 + 12, 6, 2, ShadowC);
                p.Rect(cx - 4, y0 - 2, 9, 13, Line);
                p.Rect(cx - 3, y0 - 1, 7, 4, Mul(top, 1.05f));
                p.Rect(cx - 3, y0 + 3, 7, 7, face);
                p.Rect(cx - 3, y0 + 3, 2, 7, Mul(face, 1.1f));
                p.Rect(cx + 2, y0 + 3, 2, 7, Mul(face, 0.82f));
                p.Rect(cx - 3, y0 + 6, 7, 1, dark);
            }
            int wTop = y0 * TS - 9, wBottom = (y1 + 1) * TS - 1, wLeft = x0 * TS - 6, wRight = (x1 + 1) * TS;
            for (int x = x0; x <= x1; x++)
            {
                if (!World.IsExitPath(x, y0 - 1)) HWall(x, wTop);
                if (!World.IsExitPath(x, y1 + 1)) HWall(x, wBottom);
            }
            for (int y = y0; y <= y1; y++)
            {
                if (!World.IsExitPath(x0 - 1, y)) VWall(y, wLeft);
                if (!World.IsExitPath(x1 + 1, y)) VWall(y, wRight);
            }
            // 四個角與出口兩側的石柱
            int pl = x0 * TS - 3, pr = (x1 + 1) * TS + 3, pt = y0 * TS - 11, pb = (y1 + 1) * TS - 3;
            Post(pl, pt);
            Post(pr, pt);
            Post(pl, pb);
            Post(pr, pb);
            for (int x = x0; x <= x1; x++)
            {
                if (World.IsExitPath(x, y0 - 1) && !World.IsExitPath(x - 1, y0 - 1)) Post(x * TS - 2, pt);
                if (World.IsExitPath(x, y0 - 1) && !World.IsExitPath(x + 1, y0 - 1)) Post((x + 1) * TS + 2, pt);
                if (World.IsExitPath(x, y1 + 1) && !World.IsExitPath(x - 1, y1 + 1)) Post(x * TS - 2, pb);
                if (World.IsExitPath(x, y1 + 1) && !World.IsExitPath(x + 1, y1 + 1)) Post((x + 1) * TS + 2, pb);
            }
            for (int y = y0; y <= y1; y++)
            {
                if (World.IsExitPath(x0 - 1, y) && !World.IsExitPath(x0 - 1, y - 1)) Post(pl, y * TS - 10);
                if (World.IsExitPath(x0 - 1, y) && !World.IsExitPath(x0 - 1, y + 1)) Post(pl, (y + 1) * TS - 2);
                if (World.IsExitPath(x1 + 1, y) && !World.IsExitPath(x1 + 1, y - 1)) Post(pr, y * TS - 10);
                if (World.IsExitPath(x1 + 1, y) && !World.IsExitPath(x1 + 1, y + 1)) Post(pr, (y + 1) * TS - 2);
            }
        }

        sealed class FieldStyle
        {
            public GrassStyle Grass;
            public Color32[] Dirt, Tree;
            public float Trees, Rocks;
            public bool Pine;
        }

        static readonly Dictionary<string, FieldStyle> fieldStyles = new Dictionary<string, FieldStyle>
        {
            [Data.Meadow] = new FieldStyle
            {
                Grass = new GrassStyle { Tones = new[] { C("#5b9645"), C("#67a24e"), C("#76b259") }, Tuft = C("#4b823a"), Tip = C("#9bd06f"), Tufts = 0.6f },
                Dirt = new[] { C("#9c7a4e"), C("#ab8857"), C("#b89562") }, Tree = new[] { C("#28572c"), C("#377a3a"), C("#4f9548") }, Trees = 0.12f, Rocks = 0.04f,
            },
            [Data.Forest] = new FieldStyle
            {
                Grass = new GrassStyle { Tones = new[] { C("#2c5848"), C("#33634f"), C("#3c6f58") }, Tuft = C("#234a3c"), Tip = C("#5a8f6e"), Tufts = 0.8f },
                Dirt = new[] { C("#6e583e"), C("#7b6447"), C("#877050") }, Tree = new[] { C("#163a30"), C("#1f5040"), C("#2f6a52") }, Trees = 0.3f, Rocks = 0.05f, Pine = true,
            },
            [Data.Wastes] = new FieldStyle
            {
                Grass = new GrassStyle { Tones = new[] { C("#776a51"), C("#83755a"), C("#8f8265") }, Tuft = C("#6a6047"), Tip = C("#a4987a"), Tufts = 0.3f },
                Dirt = new[] { C("#5c5040"), C("#665948"), C("#706250") }, Tree = new[] { C("#3d4a2e"), C("#4d5a38"), C("#5f6c45") }, Trees = 0.05f, Rocks = 0.14f,
            },
        };

        public static Pix FieldGround(string f)
        {
            var s = fieldStyles[f];
            int fi = Array.IndexOf(Data.FieldList, f);
            BeginHi(World.FieldW * TS, World.FieldH * TS);
            var p = new Pix(World.FieldW * TS, World.FieldH * TS);
            bool custom = HasUser("tiles/" + f);
            for (int y = 0; y < World.FieldH; y++)
                for (int x = 0; x < World.FieldW; x++) GroundTile(p, "tiles/" + f, x, y, s.Grass, 300 + fi * 10);
            // 泥土地塊（有自製地面圖時就不畫）
            if (!custom)
                for (int y = 0; y < p.H; y++)
                    for (int x = 0; x < p.W; x++)
                    {
                        float n = Pix.Noise(x, y, 34, 500 + fi) * 0.8f + Pix.Noise(x, y, 7, 510 + fi) * 0.2f;
                        if (n < 0.73f) continue;
                        float k = Pix.Noise(x, y, 8, 520 + fi);
                        var c = s.Dirt[n < 0.75f ? 0 : k < 0.45f ? 1 : 2];
                        p.Set(x, y, c);
                    }
            var ent = World.FieldEntrance(f);
            string dir = Data.Fields[f].Exit;
            var path = new HashSet<(int, int)>();
            for (int k = 0; k < 4; k++)
            {
                var t = dir == "east" ? new Tile(ent.X + k, ent.Y) : dir == "west" ? new Tile(ent.X - k, ent.Y) : dir == "south" ? new Tile(ent.X, ent.Y + k) : new Tile(ent.X, ent.Y - k);
                path.Add((t.X, t.Y));
            }
            foreach (var t in path) DirtTile(p, t.Item1, t.Item2, (x, y) => path.Contains((x, y)) || x < 0 || y < 0 || x >= World.FieldW || y >= World.FieldH, s.Dirt);
            Color32[] fc = { C("#d9a3ff"), C("#ff9ec7"), C("#ffffff") };
            for (int y = 0; y < World.FieldH; y++)
                for (int x = 0; x < World.FieldW; x++)
                {
                    bool edge = x < 1 || y < 1 || x >= World.FieldW - 1 || y >= World.FieldH - 1;
                    float r = H(x, y, 11 + fi);
                    if (Mathf.Abs(x - ent.X) + Mathf.Abs(y - ent.Y) <= 4) continue;
                    float cx = x * TS + 8, bottom = y * TS + 15;
                    if ((edge && r < 0.7f) || r < s.Trees * 0.25f)
                    {
                        if (!(f == Data.Forest && Decor(p, "tiles/tree_forest", (int)(H(x, y, 8) * 97), cx, bottom)) && !Decor(p, "tiles/tree", (int)(H(x, y, 8) * 97), cx, bottom))
                            Tree(p, cx, bottom, s.Tree, 0.85f + H(x, y, 4) * 0.3f, s.Pine && H(x, y, 5) < 0.7f, x * 17 + y * 5 + fi);
                    }
                    else if (r > 1 - s.Rocks)
                    {
                        if (!Decor(p, "tiles/rock", (int)(H(x, y, 9) * 97), cx, bottom - 3)) Rock(p, cx, bottom - 2, 3 + H(x, y, 2) * 2.5f);
                    }
                    else if (r > 1 - s.Rocks - 0.04f) Bush(p, cx, bottom, s.Tree);
                    else if (r > 0.9f && !Decor(p, "tiles/flower", (int)(H(x, y, 7) * 97), cx, bottom - 6))
                        Flower(p, x * TS + 4 + H(x, y, 4) * 8, y * TS + 4 + H(x, y, 5) * 8, fc[(int)(H(x, y, 6) * 3)]);
                }
            return EndHi(p);
        }

        // 六個地城：地板兩種顏色、牆、苔蘚或裂縫的顏色
        static readonly string[][] dungeonStyles =
        {
            new[] { "#6b5642", "#5f4c3a", "#3d3026", "#7c8a4a" },
            new[] { "#4b5e48", "#425340", "#28382c", "#6a9a50" },
            new[] { "#5f6166", "#55575c", "#33353a", "#c2a050" },
            new[] { "#4b4054", "#42384a", "#261f2e", "#7a6a90" },
            new[] { "#7a5642", "#6c4b39", "#3f2b22", "#d06a3a" },
            new[] { "#33264a", "#2b2040", "#170f24", "#a050e0" },
            new[] { "#2a1a2e", "#22142a", "#0e0814", "#ff50a0" },
        };

        public static Pix DungeonGround(int d)
        {
            var s = dungeonStyles[d];
            var p = new Pix(World.ArenaW * TS, World.ArenaH * TS);
            var a = C(s[0]);
            var b = C(s[1]);
            var accent = C(s[3]);
            for (int y = 0; y < World.ArenaH; y++)
                for (int x = 0; x < World.ArenaW; x++)
                {
                    var u = UserTile($"tiles/dungeon{d}_floor", (int)(H(x, y, d) * 97), TS);
                    if (u != null)
                    {
                        p.Blit(u, x * TS, y * TS);
                        continue;
                    }
                    // 每格兩塊石板（上下錯開）
                    for (int yy = 0; yy < TS; yy++)
                        for (int xx = 0; xx < TS; xx++)
                        {
                            int half = yy < 8 ? 0 : 1;
                            int sx = (xx + half * 8) % TS;
                            int slab = (x * 2 + (xx + half * 8) / TS) * 7 + y * 3 + half;
                            var c = Mix(a, b, H(slab, d, 4));
                            c = Mul(c, 0.94f + Pix.Noise(x * TS + xx, y * TS + yy, 5, 60 + d) * 0.12f);
                            int ly = yy % 8;
                            if (ly == 7 || sx == 15) c = Mul(c, 0.62f);
                            else if (ly == 0 || sx == 0) c = Mul(c, 1.12f);
                            p.Set(x * TS + xx, y * TS + yy, c);
                        }
                    float r = H(x, y, d + 7);
                    if (r > 0.86f)
                    {
                        // 裂縫
                        int cx = x * TS + 3 + (int)(H(x, y, 8) * 8), cy = y * TS + 2 + (int)(H(x, y, 9) * 4);
                        for (int i = 0; i < 6; i++) p.Set(cx + i / 2 + (i % 3 == 0 ? 1 : 0), cy + i, Mul(a, 0.55f));
                    }
                    else if (r < 0.1f)
                    {
                        // 苔蘚、碎石或晶體
                        int cx = x * TS + 4 + (int)(H(x, y, 8) * 8), cy = y * TS + 4 + (int)(H(x, y, 9) * 8);
                        p.Ellipse(cx, cy, 2.5f, 1.5f, Pix.Alpha(accent, 0.7f));
                        p.Set(cx - 1, cy - 1, Mul(accent, 1.3f));
                    }
                }
            // 上方的牆
            bool wallArt = false;
            for (int x = 0; x < World.ArenaW; x++)
            {
                var w = UserTile($"tiles/dungeon{d}_wall", x, 24);
                if (w == null) break;
                wallArt = true;
                p.Blit(w, x * TS, 0);
            }
            if (!wallArt)
            {
                var wc = C(s[2]);
                for (int y = 0; y < 24; y++)
                    for (int x = 0; x < p.W; x++)
                    {
                        int row = y / 5;
                        int bx = (x + (row % 2) * 6) % 12;
                        var c = Mul(wc, 0.9f + H((x + (row % 2) * 6) / 12, row, 30 + d) * 0.25f);
                        if (y % 5 == 4 || bx == 0) c = Mul(wc, 0.6f);
                        else if (y % 5 == 0) c = Mul(c, 1.18f);
                        p.Set(x, y, c);
                    }
                for (int x = 0; x < p.W; x++)
                {
                    p.Set(x, 24, Line);
                    p.Dot(x, 25, new Color32(0, 0, 0, 110));
                    p.Dot(x, 26, new Color32(0, 0, 0, 60));
                    p.Dot(x, 27, new Color32(0, 0, 0, 25));
                }
            }
            // 火把與光暈
            for (int x = 2; x < World.ArenaW; x += 5)
            {
                int cx = x * TS + 1;
                for (int yy = -16; yy <= 30; yy++)
                    for (int xx = -22; xx <= 22; xx++)
                    {
                        float dist = Mathf.Sqrt(xx * xx + (yy - 4) * (yy - 4) * 1.3f);
                        float al = Mathf.Clamp01(1 - dist / 24) * 0.28f;
                        if (al > 0) p.Dot(cx + xx, 8 + yy, new Color32(255, 180, 80, (byte)(al * 255)));
                    }
                p.Rect(cx - 1, 11, 3, 8, Line);
                p.Rect(cx, 11, 1, 7, C("#7a4f28"));
                p.Rect(cx - 2, 10, 5, 2, C("#5a5a5a"));
                p.Circle(cx + 0.5f, 7, 3, C("#ff8a2a"));
                p.Circle(cx + 0.5f, 6, 2, C("#ffc24a"));
                p.Circle(cx + 0.5f, 6.5f, 1, C("#fff6c8"));
            }
            return p;
        }

        // ════════════════ 石板路 ════════════════
        /// <summary>城鎮的石板路：不規則的石塊，上緣與左緣有灰縫，相鄰的格子能接起來</summary>
        public static Pix Road(int variant)
        {
            var p = new Pix(TS, TS);
            var pts = new List<(float x, float y)>();
            for (int i = 0; i < 6; i++) pts.Add((1 + H(variant, i, 1) * 14, 1 + H(variant, i, 2) * 14));
            Color32[] cs = { C("#b3aa9c"), C("#a69d8f"), C("#bdb4a5"), C("#a19888"), C("#b8ae9e"), C("#aaa092") };
            var mortar = C("#6e675d");
            for (int y = 0; y < TS; y++)
                for (int x = 0; x < TS; x++)
                {
                    float best = 1e9f, second = 1e9f;
                    int id = 0;
                    for (int i = 0; i < pts.Count; i++)
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                float dx = x + 0.5f - (pts[i].x + ox * TS), dy = y + 0.5f - (pts[i].y + oy * TS);
                                float dd = Mathf.Sqrt(dx * dx + dy * dy);
                                if (dd < best)
                                {
                                    second = best;
                                    best = dd;
                                    id = i;
                                }
                                else if (dd < second) second = dd;
                            }
                    Color32 c;
                    if (second - best < 1.1f || x == 0 || y == 0) c = mortar;
                    else
                    {
                        c = cs[id];
                        // 石塊左上亮、右下暗
                        float dx = x + 0.5f - pts[id].x, dy = y + 0.5f - pts[id].y;
                        if (dx + dy < -3) c = Mul(c, 1.08f);
                        else if (dx + dy > 3) c = Mul(c, 0.9f);
                        if (second - best < 2.1f) c = Mul(c, 0.88f);
                    }
                    p.Set(x, y, c);
                }
            return p;
        }

        public static Pix Sign()
        {
            var p = new Pix(14, 16);
            p.Ellipse(7, 15, 4, 1.2f, ShadowC);
            var s = new Pix(14, 16);
            s.Rect(6, 4, 2, 11, C("#6b4426"));
            s.Rect(1, 1, 12, 6, C("#a8794a"));
            s.Rect(1, 1, 12, 1, C("#c99a64"));
            s.Rect(1, 6, 12, 1, C("#7a5530"));
            s.Rect(3, 3, 7, 1, C("#5a3a20"));
            s.Outline(Line);
            p.Blit(s, 0, 0);
            return p;
        }

        // ════════════════ 建築 ════════════════
        enum WallKind { Timber, Stone }

        sealed class BStyle
        {
            public Color32 Roof, Wall;
            public WallKind Kind;
            public int Rise;
            public bool Chimney;
        }

        static readonly Dictionary<string, BStyle> bstyles = new Dictionary<string, BStyle>
        {
            [Data.Guild] = new BStyle { Roof = C("#3f64b0"), Wall = C("#d6cdbb"), Kind = WallKind.Stone, Rise = 9 },
            [Data.Tavern] = new BStyle { Roof = C("#b5582f"), Wall = C("#eedfbc"), Kind = WallKind.Timber, Rise = 8, Chimney = true },
            [Data.House] = new BStyle { Roof = C("#c44b3c"), Wall = C("#f0e3c6"), Kind = WallKind.Timber, Rise = 7, Chimney = true },
            [Data.Inn] = new BStyle { Roof = C("#7c56a8"), Wall = C("#ece0c6"), Kind = WallKind.Timber, Rise = 9 },
            [Data.Weapon] = new BStyle { Roof = C("#6c7582"), Wall = C("#bdb3a2"), Kind = WallKind.Stone, Rise = 8, Chimney = true },
            [Data.Armor] = new BStyle { Roof = C("#4d8565"), Wall = C("#d8cbb0"), Kind = WallKind.Stone, Rise = 8 },
            [Data.Apothecary] = new BStyle { Roof = C("#2f9484"), Wall = C("#ebe3c9"), Kind = WallKind.Timber, Rise = 8 },
            [Data.Temple] = new BStyle { Roof = C("#5aa59c"), Wall = C("#f4efe3"), Kind = WallKind.Stone, Rise = 9 },
            [Data.Manor] = new BStyle { Roof = C("#8e2f3a"), Wall = C("#dcd3c2"), Kind = WallKind.Stone, Rise = 10 },
            // 領主與居民的建築（暫代圖，之後由美術音樂工作區換掉）
            [Data.Tower] = new BStyle { Roof = C("#5d6470"), Wall = C("#b9b2a5"), Kind = WallKind.Stone, Rise = 14 },
            [Data.Depot] = new BStyle { Roof = C("#7d6a4c"), Wall = C("#cdbb98"), Kind = WallKind.Timber, Rise = 6 },
            [Data.Treasury] = new BStyle { Roof = C("#a3812e"), Wall = C("#e3dccb"), Kind = WallKind.Stone, Rise = 9 },
            [Data.Civic] = new BStyle { Roof = C("#4a6b8f"), Wall = C("#e0d8c6"), Kind = WallKind.Stone, Rise = 9 },
            [Data.Store] = new BStyle { Roof = C("#9c6b3a"), Wall = C("#efe2c4"), Kind = WallKind.Timber, Rise = 7 },
        };

        /// <summary>建築圖片上方預留的高度（屋頂、旗子、煙囪、塔）</summary>
        public const int Overhang = 26;

        /// <summary>建築：寬 = 佔地寬 × 16，高 = 佔地高 × 16 + Overhang，左下角對齊佔地左下角。lv 0 是工地</summary>
        public static Pix Building(string id, int lv)
        {
            var s = World.ShapeOf(id);
            var p = new Pix(s.W * TS, s.H * TS + Overhang);
            var cells = new HashSet<(int, int)>();
            foreach (var c in s.Cells) cells.Add((c.X, c.Y));
            bool Has(int x, int y) => cells.Contains((x, y));
            int oy = Overhang;
            var door = s.Door;
            bool IsDoorCell(int x, int y) => x == door.X && y + 1 == door.Y;

            if (lv == 0)
            {
                Construction(p, s.Cells, Has, oy);
                return p;
            }
            if (id == Data.Training)
            {
                TrainingYard(p, s.Cells, Has, oy, door, lv);
                return p;
            }
            if (id == Data.Farm || id == Data.Ranch || id == Data.Park || id == Data.Well)
            {
                OpenLot(p, id, s.Cells, Has, oy, door);
                return p;
            }

            var st = bstyles[id];
            int wallH = s.H == 1 ? 9 : s.H == 2 ? 13 : 15;
            var roof = st.Roof;
            var roofDark = Mul(roof, 0.7f);
            var roofLight = Mul(roof, 1.22f);

            // 屋頂（往上延伸到預留區，讓房子看起來有高度）。每一欄分成後坡（較亮、較扁）、屋脊、前坡
            var colTop = new Dictionary<int, int>();
            var colBottom = new Dictionary<int, int>();
            foreach (var c in s.Cells)
            {
                int py = c.Y * TS + oy;
                bool south = !Has(c.X, c.Y + 1), north = !Has(c.X, c.Y - 1);
                int lift = north ? st.Rise + (id == Data.Temple && c.Y == 0 ? 8 : 0) : 0;
                int y0 = py - lift, y1 = py + (south ? TS - wallH : TS);
                colTop[c.X] = colTop.TryGetValue(c.X, out var t0) ? Mathf.Min(t0, y0) : y0;
                colBottom[c.X] = colBottom.TryGetValue(c.X, out var b0) ? Mathf.Max(b0, y1) : y1;
            }
            foreach (var c in s.Cells)
            {
                int px = c.X * TS, py = c.Y * TS + oy;
                bool south = !Has(c.X, c.Y + 1), north = !Has(c.X, c.Y - 1);
                int lift = north ? st.Rise + (id == Data.Temple && c.Y == 0 ? 8 : 0) : 0;
                int y0 = py - lift, y1 = py + (south ? TS - wallH : TS);
                int top = colTop[c.X], bottom = colBottom[c.X];
                int ridge = top + Mathf.RoundToInt((bottom - top) * 0.32f);
                for (int y = y0; y < y1; y++)
                    for (int x = px; x < px + TS; x++)
                    {
                        Color32 col;
                        if (y < ridge)
                        {
                            // 後坡：瓦片列比較密、顏色比較亮
                            int ry = y - top;
                            col = Mul(roof, 1.14f);
                            if (ry % 3 == 2) col = Mul(roof, 0.98f);
                            else if ((x + (ry / 3 % 2) * 3) % 6 == 0) col = Mul(roof, 1.05f);
                        }
                        else if (y < ridge + 3)
                        {
                            // 屋脊
                            int k = y - ridge;
                            col = k == 0 ? Mul(roof, 1.4f) : k == 1 ? Mul(roof, 1.18f) : Mul(roof, 0.62f);
                            if (k < 2 && x % 4 == 0) col = Mul(roof, 1.0f);
                        }
                        else
                        {
                            int ry = y - ridge - 3;
                            int row = ry / 4, inRow = ry % 4;
                            col = roof;
                            if (inRow == 3) col = Mul(roof, 0.78f);
                            else if ((x + (row % 2) * 3) % 6 == 0) col = Mul(roof, 0.86f);
                            else if (inRow == 0) col = Mul(roof, 1.08f);
                            col = Mul(col, 1.04f - (y - ridge) / (float)Mathf.Max(1, bottom - ridge) * 0.16f);
                        }
                        if (!Has(c.X - 1, c.Y) && x - px < 1) col = Mul(col, 1.15f);
                        if (!Has(c.X + 1, c.Y) && px + TS - 1 - x < 2) col = Mul(col, 0.8f);
                        p.Set(x, y, col);
                    }
                if (north) p.Rect(px, y0, TS, 1, roofLight);
                // 屋簷：比牆突出一點的深色邊
                if (south)
                {
                    p.Rect(px, y1 - 2, TS, 2, roofDark);
                    p.Rect(px, y1 - 2, TS, 1, Mul(roof, 0.85f));
                }
            }
            if (lv >= 3)
            {
                // 三級：屋脊鑲金
                foreach (var kv in colTop)
                {
                    int ridge = kv.Value + Mathf.RoundToInt((colBottom[kv.Key] - kv.Value) * 0.32f);
                    p.Rect(kv.Key * TS, ridge, TS, 1, C("#ffd76a"));
                    for (int x = kv.Key * TS + 2; x < kv.Key * TS + TS; x += 5) p.Dot(x, ridge + 1, C("#e8a92a"));
                }
            }

            // 牆面
            foreach (var c in s.Cells)
            {
                if (Has(c.X, c.Y + 1)) continue;
                int px = c.X * TS, py = c.Y * TS + oy;
                int wy = py + TS - wallH;
                Wall(p, st, px, wy, wallH, !Has(c.X - 1, c.Y), !Has(c.X + 1, c.Y));
                if (IsDoorCell(c.X, c.Y)) Door(p, px + 5, py + TS - 1, id == Data.Guild || id == Data.Temple);
                else Window(p, px + 4, wy + (wallH >= 13 ? 4 : 2), lv, id == Data.Temple, wallH);
            }

            // 特色裝飾
            var topCell = s.Cells[0];
            foreach (var c in s.Cells) if (c.Y < topCell.Y || (c.Y == topCell.Y && c.X < topCell.X)) topCell = c;
            int roofTop = topCell.Y * TS + oy - st.Rise;
            if (st.Chimney)
            {
                int cx = (s.W - 1) * TS + (s.W == 1 ? 9 : 4);
                int cy = roofTop - 3;
                p.Rect(cx - 1, cy - 1, 6, 10, Line);
                p.Rect(cx, cy, 4, 8, C("#9a8f84"));
                p.Rect(cx, cy, 1, 8, C("#b7ada1"));
                p.Rect(cx, cy + 3, 4, 1, C("#7a7066"));
                p.Rect(cx - 1, cy - 1, 6, 2, C("#6a6058"));
                if (id == Data.Weapon)
                {
                    p.Rect(cx, cy, 4, 1, C("#ff8a2a"));
                    p.Dot(cx + 1, cy - 3, C("#cfcfcf", 160));
                    p.Dot(cx + 2, cy - 5, C("#cfcfcf", 110));
                    p.Dot(cx + 1, cy - 7, C("#cfcfcf", 70));
                }
            }
            if (id == Data.Manor)
            {
                // 領主家的紫金旗
                Flag(p, 3, roofTop + 2, C("#7a3f9a"), 2);
                Flag(p, s.W * TS - 5, roofTop + 2, C("#7a3f9a"), 2);
            }
            if (id == Data.Guild)
            {
                // 兩面旗子
                Flag(p, 3, roofTop + 2, C("#d33c3c"), lv);
                Flag(p, s.W * TS - 5, roofTop + 2, C("#e8b84a"), lv);
            }
            if (id == Data.Temple)
            {
                // 塔頂的金色十字
                int cx = TS + 7, top = roofTop - 8;
                p.Rect(cx - 1, top - 9, 4, 11, Line);
                p.Rect(cx - 3, top - 7, 8, 4, Line);
                p.Rect(cx, top - 8, 2, 9, C("#f2c94e"));
                p.Rect(cx - 2, top - 6, 6, 2, C("#f2c94e"));
                p.Dot(cx, top - 8, C("#fff2b0"));
                // 塔上的圓窗
                p.Circle(cx + 1, top + 7, 3, Line);
                p.Circle(cx + 1, top + 7, 2, C("#7fb8e8"));
                p.Dot(cx, top + 6, C("#e8f6ff"));
            }
            if (id == Data.Inn)
            {
                // 屋頂上的老虎窗
                for (int i = 0; i < s.W; i++)
                {
                    int x = i * TS + 5, y = roofTop + 6;
                    p.Rect(x - 1, y - 3, 8, 9, Line);
                    p.Rect(x, y - 2, 6, 2, Mul(roof, 0.75f));
                    p.Rect(x, y, 6, 5, st.Wall);
                    p.Rect(x + 1, y + 1, 4, 3, C("#6fa3c8"));
                    p.Dot(x + 1, y + 1, C("#d6ecf8"));
                }
            }
            if (id == Data.Tavern)
            {
                // 門邊的酒桶
                int dx = door.X * TS + (door.X == 0 ? 12 : 1), by = s.H * TS + oy - 1;
                p.Rect(dx - 1, by - 6, 6, 7, Line);
                p.Rect(dx, by - 5, 4, 5, C("#9a6534"));
                p.Rect(dx, by - 4, 4, 1, C("#5e3b1e"));
                p.Rect(dx, by - 2, 4, 1, C("#5e3b1e"));
                p.Rect(dx, by - 5, 1, 5, C("#b8804a"));
            }
            p.InnerOutline(Line);

            // 招牌（民宅與神殿不用）
            if (id != Data.House && id != Data.Temple)
            {
                int cx = door.X * TS + 8;
                int cy = (door.Y - 1) * TS + oy + (TS - wallH) / 2 - 2;
                if (s.H == 1 || id == Data.Apothecary) cy = topCell.Y * TS + oy - st.Rise / 2 + 2;
                Plaque(p, id, cx, cy);
            }
            return p;
        }

        static void Wall(Pix p, BStyle st, int px, int wy, int wallH, bool leftEnd, bool rightEnd)
        {
            var w = st.Wall;
            var timber = C("#5e3c22");
            for (int y = wy; y < wy + wallH; y++)
                for (int x = px; x < px + TS; x++)
                {
                    int ly = y - wy;
                    Color32 c;
                    if (st.Kind == WallKind.Stone)
                    {
                        int row = ly / 3;
                        int bx = (x + (row % 2) * 4) % 8;
                        c = Mul(w, 0.93f + H((x + (row % 2) * 4) / 8, row + wy, 5) * 0.12f);
                        if (ly % 3 == 2 || bx == 0) c = Mul(w, 0.78f);
                    }
                    else
                    {
                        c = Mul(w, 0.97f + Pix.Noise(x, y, 4, 9) * 0.06f);
                        if (ly < 2 || (leftEnd && x - px < 2) || (rightEnd && px + TS - 1 - x < 2) || (!leftEnd && x == px)) c = timber;
                    }
                    // 屋簷底下的陰影
                    if (ly == 0 || (ly == 1 && st.Kind == WallKind.Stone)) c = Mul(c, 0.7f);
                    // 牆腳的石頭
                    if (ly >= wallH - 2) c = ly == wallH - 1 ? C("#6d665c") : C("#8d857a");
                    p.Set(x, y, c);
                }
        }

        static void Door(Pix p, int x, int bottom, bool big)
        {
            int w = big ? 7 : 6, h = big ? 10 : 8;
            if (big) x -= 1;
            int top = bottom - h;
            p.Rect(x - 1, top - 1, w + 2, h + 1, Line);
            p.Rect(x, top, w, h, C("#7a4a24"));
            for (int i = 1; i < w; i += 2) p.Rect(x + i, top + 1, 1, h - 1, C("#683e1d"));
            p.Rect(x, top, 1, h, C("#9a6334"));
            // 拱形門楣
            p.Set(x, top, Line);
            p.Set(x + w - 1, top, Line);
            p.Set(x + w - 2, top + h / 2, C("#e8c35a"));
            // 門前的石階
            p.Rect(x - 1, bottom, w + 2, 1, C("#a39a8c"));
        }

        static void Window(Pix p, int x, int y, int lv, bool stained, int wallH)
        {
            int w = 8, h = wallH >= 13 ? 6 : 4;
            p.Rect(x - 1, y - 1, w, h + 2, Line);
            if (stained)
            {
                p.Rect(x, y, w - 2, h, C("#4f7fc8"));
                p.Rect(x, y, 3, h / 2 + 1, C("#d8584a"));
                p.Rect(x + 3, y + h / 2, 3, h - h / 2, C("#f2c94e"));
            }
            else
            {
                p.Rect(x, y, w - 2, h, C("#6fa3c8"));
                p.Rect(x, y, 2, 1, C("#d6ecf8"));
                p.Rect(x + 3, y, 1, h, C("#4a3424"));
                p.Rect(x, y + h / 2, w - 2, 1, C("#4a3424"));
            }
            // 窗台
            p.Rect(x - 1, y + h, w, 1, C("#c9b896"));
            if (lv >= 2 && !stained)
            {
                // 二級以上：窗台花箱
                p.Rect(x - 1, y + h + 1, w, 2, C("#7a4a24"));
                p.Dot(x, y + h, C("#e85a7a"));
                p.Dot(x + 2, y + h, C("#ffd25a"));
                p.Dot(x + 4, y + h, C("#e85a7a"));
                p.Dot(x + 1, y + h, C("#4f9e4a"));
                p.Dot(x + 3, y + h, C("#4f9e4a"));
            }
        }

        static void Flag(Pix p, int x, int base0, Color32 c, int lv)
        {
            int top = base0 - 14;
            p.Rect(x - 1, top - 1, 3, 16, Line);
            p.Rect(x, top, 1, 15, C("#d8c08a"));
            int fw = lv >= 2 ? 7 : 5;
            p.Rect(x + 1, top, fw + 1, 6, Line);
            p.Rect(x + 1, top + 1, fw, 4, c);
            p.Rect(x + 1, top + 1, fw, 1, Mul(c, 1.25f));
            p.Dot(x, top - 1, C("#ffd76a"));
        }

        /// <summary>招牌：木框的小牌子，上面畫店的圖示</summary>
        static void Plaque(Pix p, string id, int cx, int cy)
        {
            p.Rect(cx - 6, cy - 6, 13, 13, Line);
            p.Rect(cx - 5, cy - 5, 11, 11, C("#8a5d33"));
            p.Rect(cx - 4, cy - 4, 9, 9, C("#f6ead0"));
            var d = Line;
            switch (id)
            {
                case Data.Guild: // 盾
                    p.Rect(cx - 3, cy - 3, 7, 4, C("#3e5fa8"));
                    p.Rect(cx - 2, cy + 1, 5, 2, C("#3e5fa8"));
                    p.Rect(cx - 1, cy + 3, 3, 1, C("#3e5fa8"));
                    p.Rect(cx, cy - 2, 1, 4, C("#ffd76a"));
                    p.Rect(cx - 2, cy - 1, 5, 1, C("#ffd76a"));
                    break;
                case Data.Tavern: // 酒杯
                    p.Rect(cx - 3, cy - 2, 5, 6, C("#e8b04a"));
                    p.Rect(cx - 3, cy - 3, 5, 2, C("#ffffff"));
                    p.Rect(cx + 2, cy - 1, 2, 1, d);
                    p.Rect(cx + 3, cy - 1, 1, 3, d);
                    p.Rect(cx + 2, cy + 1, 2, 1, d);
                    break;
                case Data.Inn: // 床
                    p.Rect(cx - 4, cy + 1, 9, 2, C("#7a52a3"));
                    p.Rect(cx - 4, cy - 1, 3, 2, C("#ffffff"));
                    p.Rect(cx - 4, cy - 2, 1, 6, d);
                    p.Rect(cx + 4, cy + 1, 1, 3, d);
                    break;
                case Data.Weapon: // 劍
                    p.Line(cx - 2, cy + 2, cx + 3, cy - 3, C("#8a9099"));
                    p.Line(cx - 2, cy + 1, cx + 2, cy - 3, C("#d0d6dd"));
                    p.Rect(cx - 4, cy + 1, 4, 1, d);
                    p.Rect(cx - 3, cy + 2, 1, 2, C("#8a5a2b"));
                    break;
                case Data.Armor: // 胸甲
                    p.Rect(cx - 3, cy - 3, 7, 6, C("#4c7d62"));
                    p.Rect(cx - 1, cy - 3, 3, 1, C("#f6ead0"));
                    p.Rect(cx - 3, cy - 3, 1, 6, C("#6aa080"));
                    break;
                case Data.Manor: // 王冠
                    p.Rect(cx - 3, cy - 1, 7, 4, C("#e8b84a"));
                    p.Dot(cx - 3, cy - 2, C("#e8b84a"));
                    p.Dot(cx, cy - 3, C("#e8b84a"));
                    p.Dot(cx + 3, cy - 2, C("#e8b84a"));
                    p.Dot(cx, cy + 1, C("#d2483a"));
                    break;
                case Data.Apothecary: // 藥瓶
                    p.Rect(cx - 1, cy - 4, 3, 2, C("#c9b46a"));
                    p.Circle(cx + 0.5f, cy + 1, 3, C("#2f8f80"));
                    p.Dot(cx - 1, cy, C("#a8f0e0"));
                    break;
            }
        }

        static void Construction(Pix p, List<Tile> cells, Func<int, int, bool> has, int oy)
        {
            var wood = C("#7a5530");
            var woodL = C("#a07440");
            foreach (var c in cells)
            {
                int px = c.X * TS, py = c.Y * TS + oy;
                // 地基
                p.Rect(px, py + 2, TS, TS - 2, C("#a8875c"));
                for (int i = 0; i < 4; i++) p.Rect(px + (int)(H(c.X, c.Y, i) * 12), py + 4 + (int)(H(c.X, c.Y, i + 9) * 9), 3, 2, C("#94744c"));
                if (!has(c.X, c.Y + 1)) p.Rect(px, py + TS - 3, TS, 3, C("#8d857a"));
            }
            foreach (var c in cells)
            {
                int px = c.X * TS, py = c.Y * TS + oy;
                // 鷹架：只在外圍立柱子，北邊與南邊各一條橫木
                if (!has(c.X - 1, c.Y)) p.Rect(px + 1, py - 6, 2, TS + 3, wood);
                if (!has(c.X + 1, c.Y)) p.Rect(px + TS - 3, py - 6, 2, TS + 3, wood);
                if (!has(c.X, c.Y - 1))
                {
                    p.Rect(px, py - 5, TS, 2, woodL);
                    p.Line(px + 3, py - 3, px + TS - 4, py + 6, wood);
                }
                if (!has(c.X, c.Y + 1)) p.Rect(px, py + 3, TS, 2, woodL);
            }
            // 木材堆
            var first = cells[cells.Count - 1];
            int bx = first.X * TS + 4, by = first.Y * TS + oy + TS - 4;
            p.Rect(bx, by - 3, 8, 3, C("#c08a50"));
            p.Rect(bx + 1, by - 5, 6, 2, C("#d29a5a"));
            p.InnerOutline(Line);
        }

        /// <summary>沒有屋頂的建築：農地（田畦）、畜牧場（草地、柵欄、羊）、公園（草地、樹）、水井（石井與小屋頂）</summary>
        static void OpenLot(Pix p, string id, List<Tile> cells, Func<int, int, bool> has, int oy, Tile door)
        {
            var wood = C("#7a5530");
            var woodL = C("#a8794a");
            foreach (var c in cells)
            {
                int px = c.X * TS, py = c.Y * TS + oy;
                for (int y = 0; y < TS; y++)
                    for (int x = 0; x < TS; x++)
                    {
                        float n = Pix.Noise(px + x, py + y, 6, 71);
                        Color32 col;
                        if (id == Data.Farm) col = (py + y) % 4 < 2 ? (n < 0.5f ? C("#7a5a34") : C("#86643b")) : (n < 0.5f ? C("#6f9a3c") : C("#7fae46"));
                        else if (id == Data.Well) col = n < 0.5f ? C("#9d9686") : C("#aba393");
                        else col = n < 0.4f ? C("#5f9a43") : n < 0.7f ? C("#6aa74b") : C("#76b354");
                        p.Set(px + x, py + y, col);
                    }
                if (id == Data.Farm || id == Data.Ranch)
                {
                    if (!has(c.X, c.Y - 1)) { p.Rect(px, py, TS, 2, wood); p.Rect(px, py, TS, 1, woodL); }
                    if (!has(c.X - 1, c.Y)) p.Rect(px, py, 2, TS, wood);
                    if (!has(c.X + 1, c.Y)) p.Rect(px + TS - 2, py, 2, TS, wood);
                    if (!has(c.X, c.Y + 1) && !(c.X == door.X && c.Y + 1 == door.Y)) { p.Rect(px, py + TS - 3, TS, 3, wood); p.Rect(px, py + TS - 3, TS, 1, woodL); }
                }
            }
            int x0 = cells.Min(c => c.X) * TS, y0 = cells.Min(c => c.Y) * TS + oy;
            int w = (cells.Max(c => c.X) + 1) * TS - x0, h = (cells.Max(c => c.Y) + 1) * TS + oy - y0;
            if (id == Data.Ranch)
            {
                // 小穀倉與兩隻羊
                p.Rect(x0 + 3, y0 + 3, 14, 12, C("#a3402f"));
                p.Rect(x0 + 3, y0 + 3, 14, 3, C("#7c2f22"));
                p.Rect(x0 + 8, y0 + 9, 4, 6, C("#5b2a1e"));
                foreach (var (sx, sy) in new[] { (x0 + w - 12, y0 + h - 14), (x0 + w / 2, y0 + h - 10) })
                {
                    p.Ellipse(sx + 1, sy + 4, 5, 1.4f, ShadowC);
                    p.Ellipse(sx, sy, 5, 3.5f, C("#f3efe4"));
                    p.Rect(sx + 3, sy - 2, 3, 3, C("#3b332c"));
                }
            }
            else if (id == Data.Park)
            {
                Tree(p, x0 + 8, y0 + h - 4, TownTreeColors, 0.8f, false, 3);
                Tree(p, x0 + w - 9, y0 + 14, TownTreeColors, 0.7f, false, 7);
                p.Rect(x0 + 10, y0 + h - 12, 10, 2, C("#8a6238"));
                p.Rect(x0 + 10, y0 + h - 10, 2, 3, C("#5e4024"));
                p.Rect(x0 + 18, y0 + h - 10, 2, 3, C("#5e4024"));
            }
            else if (id == Data.Well)
            {
                int cx = x0 + w / 2, cy = y0 + h - 7;
                p.Ellipse(cx, cy + 2, 7, 2, ShadowC);
                p.Ellipse(cx, cy, 6, 3.5f, C("#7d776c"));
                p.Ellipse(cx, cy - 1, 4, 2, C("#2f4a63"));
                p.Rect(cx - 6, cy - 16, 2, 16, C("#6b4a2a"));
                p.Rect(cx + 4, cy - 16, 2, 16, C("#6b4a2a"));
                p.Rect(cx - 8, cy - 19, 16, 4, C("#8e3b2e"));
                p.Rect(cx - 8, cy - 19, 16, 1, Line);
            }
        }

        static void TrainingYard(Pix p, List<Tile> cells, Func<int, int, bool> has, int oy, Tile door, int lv)
        {
            foreach (var c in cells)
            {
                int px = c.X * TS, py = c.Y * TS + oy;
                for (int y = 0; y < TS; y++)
                    for (int x = 0; x < TS; x++)
                    {
                        float n = Pix.Noise(px + x, py + y, 6, 70);
                        p.Set(px + x, py + y, n < 0.4f ? C("#b08c5c") : n < 0.7f ? C("#bc9866") : C("#c6a472"));
                    }
            }
            var wood = C("#7a5530");
            var woodL = C("#a8794a");
            // 木柵欄（門口留空）
            foreach (var c in cells)
            {
                int px = c.X * TS, py = c.Y * TS + oy;
                void Rail(int x, int y, int w, int h)
                {
                    p.Rect(x, y, w, h, wood);
                    p.Rect(x, y, w, 1, woodL);
                }
                if (!has(c.X, c.Y - 1)) Rail(px, py, TS, 2);
                if (!has(c.X - 1, c.Y)) Rail(px, py, 2, TS);
                if (!has(c.X + 1, c.Y)) Rail(px + TS - 2, py, 2, TS);
                if (!has(c.X, c.Y + 1) && !(c.X == door.X && c.Y + 1 == door.Y)) Rail(px, py + TS - 3, TS, 3);
                // 柵欄柱
                if (!has(c.X, c.Y - 1) || !has(c.X - 1, c.Y)) p.Rect(px, py - 3, 3, 5, wood);
                if (!has(c.X, c.Y + 1) && !(c.X == door.X && c.Y + 1 == door.Y)) p.Rect(px + TS - 3, py + TS - 6, 3, 6, wood);
            }
            // 稻草人與武器架
            for (int i = 0; i < cells.Count; i += 2)
            {
                var c = cells[i];
                int x = c.X * TS + 8, y = c.Y * TS + oy + 12;
                p.Ellipse(x + 1, y + 1, 4, 1.4f, new Color32(0, 0, 0, 60));
                p.Rect(x - 1, y - 8, 2, 9, C("#5b3a1e"));
                p.Rect(x - 4, y - 7, 8, 2, C("#d8c08a"));
                p.Rect(x - 3, y - 5, 6, 4, C("#e2c98e"));
                p.Rect(x - 3, y - 4, 6, 1, C("#a8794a"));
                p.Circle(x, y - 10, 2.6f, C("#ead7a8"));
                p.Dot(x - 1, y - 11, Line);
            }
            if (lv >= 2)
            {
                var last = cells[1];
                int rx = last.X * TS + 3, ry = last.Y * TS + oy + 4;
                p.Rect(rx, ry, 10, 1, wood);
                for (int k = 0; k < 3; k++) p.Rect(rx + 1 + k * 3, ry - 4, 1, 8, C("#c8ccd2"));
            }
            p.InnerOutline(Line);
        }

        // ════════════════ 人物 ════════════════
        static readonly Dictionary<string, string[]> bodyColors = new Dictionary<string, string[]>
        {
            // 衣服、衣服暗部、手臂與褲子
            [Data.Master] = new[] { "#2f6e8a", "#245468", "#4a3a2a" },
            ["noble"] = new[] { "#7a3f9a", "#5a2a74", "#5a2a74" },
            ["knight"] = new[] { "#8a2f3a", "#6a2028", "#5a5e66" },
            ["smith"] = new[] { "#7a5a3a", "#5a3f28", "#3a2c20" },
            ["merchant"] = new[] { "#b8862a", "#8a6420", "#4a2a5a" },
            ["keeper"] = new[] { "#8a8a92", "#6a6a72", "#5a5a62" },
            ["veteran"] = new[] { "#6b5a3a", "#4a3f28", "#3a2c20" },
            [Data.Warrior] = new[] { "#9aa2ae", "#6f7783", "#7a3a2c" },
            [Data.Archer] = new[] { "#3f8a4c", "#2d6638", "#6b4a2a" },
            [Data.Mage] = new[] { "#5d4bbd", "#40338a", "#40338a" },
            [Data.Priest] = new[] { "#f2f0f6", "#c9c4d6", "#c9b46a" },
            [Data.Rogue] = new[] { "#40485a", "#2a303e", "#2a2e38" },
        };
        static readonly string[] hair = { "#4a321e", "#8a5226", "#e0b85c", "#2c2a2a", "#b0402a", "#d8d8d8" };
        static readonly Color32 Skin = new Color32(244, 206, 168, 255);
        static readonly Color32 SkinDark = new Color32(220, 172, 132, 255);

        /// <summary>人物的一格：寬 24、高 26，腳底在 (12, 24)，面向右</summary>
        public static Pix Person(string cls, int hairIdx, Pose pose)
        {
            var c = bodyColors[cls];
            var main = C(c[0]);
            var shade = C(c[1]);
            var limb = C(c[2]);
            var hc = C(hair[Mathf.Abs(hairIdx) % hair.Length]);
            var f = new Pix(24, 26);
            const int x = 12, y = 24;
            if (pose == Pose.Down)
            {
                f.Rect(x - 7, y - 4, 10, 4, main);
                f.Rect(x - 7, y - 1, 10, 1, shade);
                f.Rect(x - 9, y - 3, 2, 3, limb);
                f.Circle(x + 5, y - 3, 3.2f, Skin);
                f.Rect(x + 3, y - 6, 5, 2, hc);
                f.Dot(x + 5, y - 3, Line);
                f.Dot(x + 7, y - 3, Line);
                f.Outline(Line);
                var down = new Pix(24, 26);
                down.Ellipse(x, y, 9, 2.2f, ShadowC);
                down.Blit(f, 0, 0);
                return down;
            }
            int bob = pose == Pose.Step ? 1 : 0;
            bool swing = pose == Pose.Swing;

            // 公會長背著行商的皮包；領主有披風
            if (cls == Data.Master)
            {
                f.Rect(x - 7, y - 11, 4, 6, C("#8a5a2b"));
                f.Rect(x - 7, y - 9, 4, 1, C("#5e3b1e"));
                f.Dot(x - 5, y - 8, C("#e8c35a"));
            }
            if (cls == "noble")
            {
                f.Rect(x - 5, y - 11, 4, 10, C("#b8323a"));
                f.Rect(x - 5, y - 2, 3, 1, C("#8a2228"));
            }
            // 盾（戰士）背在左邊
            if (cls == Data.Warrior)
            {
                f.Rect(x - 8, y - 11, 5, 7, C("#8a5a2b"));
                f.Rect(x - 7, y - 10, 3, 5, C("#b88040"));
                f.Dot(x - 6, y - 8, C("#e8c35a"));
            }
            // 腳
            f.Rect(x - 3, y - 3 - bob, 2, 3, limb);
            f.Rect(x + 1, y - 3 + (bob > 0 ? 0 : 0), 2, 3 - bob, limb);
            f.Rect(x - 3, y - 1 - bob, 2, 1, Line);
            f.Rect(x + 1, y - 1, 2, 1, Line);
            // 身體
            bool robe = cls == Data.Mage || cls == Data.Priest || cls == "noble" || cls == "keeper";
            if (robe)
            {
                f.Rect(x - 3, y - 10, 7, 8, main);
                f.Rect(x - 4, y - 4, 9, 2, main);
                f.Rect(x + 2, y - 10, 2, 8, shade);
                f.Rect(x - 4, y - 3, 9, 1, shade);
            }
            else
            {
                f.Rect(x - 3, y - 10, 7, 7, main);
                f.Rect(x + 2, y - 10, 2, 7, shade);
                f.Rect(x - 3, y - 5, 7, 1, C("#5a3a20"));
                f.Dot(x, y - 5, C("#e8c35a"));
            }
            if (cls == Data.Priest)
            {
                f.Rect(x, y - 9, 1, 4, C("#d4a017"));
                f.Rect(x - 1, y - 8, 3, 1, C("#d4a017"));
            }
            if (cls == Data.Warrior || cls == "knight")
            {
                f.Rect(x - 3, y - 10, 7, 1, C("#c8ced6"));
                f.Rect(x - 4, y - 10, 2, 2, C("#c8ced6"));
            }
            // 頭
            int hy = y - 14;
            f.Circle(x + 0.5f, hy, 4, Skin);
            f.Rect(x + 3, hy - 1, 1, 3, SkinDark);
            // 頭髮或頭盔、帽子
            switch (cls)
            {
                case "knight":
                    f.Rect(x - 3, hy - 4, 8, 2, C("#cfcfcf"));
                    f.Rect(x - 4, hy - 3, 2, 4, C("#cfcfcf"));
                    f.Rect(x - 1, hy + 2, 4, 2, C("#cfcfcf"));
                    break;
                case Data.Warrior:
                    f.Rect(x - 3, hy - 4, 8, 4, C("#a7b0ba"));
                    f.Rect(x - 4, hy - 3, 2, 5, C("#a7b0ba"));
                    f.Rect(x - 3, hy - 4, 8, 1, C("#d5dbe0"));
                    f.Rect(x + 1, hy - 1, 1, 3, C("#7a838e"));
                    f.Rect(x - 1, hy - 7, 2, 3, C("#c8402f"));
                    break;
                case Data.Mage:
                    f.Rect(x - 5, hy - 3, 11, 2, main);
                    for (int i = 0; i < 7; i++) f.Rect(x - 3 + i * 0.4f, hy - 4 - i, 6 - i * 0.8f, 1, main);
                    f.Rect(x - 1, hy - 10, 2, 1, shade);
                    f.Rect(x - 4, hy - 2, 2, 3, hc);
                    f.Rect(x - 5, hy - 3, 11, 1, C("#e8c35a"));
                    break;
                case Data.Priest:
                    f.Rect(x - 3, hy - 4, 8, 3, C("#f2f0f6"));
                    f.Rect(x - 4, hy - 3, 2, 6, C("#f2f0f6"));
                    f.Rect(x, hy - 4, 1, 2, C("#d4a017"));
                    break;
                case "keeper":
                    f.Rect(x - 3, hy - 4, 8, 3, C("#6a6a72"));
                    f.Rect(x - 4, hy - 3, 2, 7, C("#6a6a72"));
                    f.Rect(x - 1, hy + 2, 4, 3, C("#d8d8d8"));
                    break;
                case Data.Rogue:
                    f.Rect(x - 3, hy - 4, 8, 3, C("#2a303e"));
                    f.Rect(x - 4, hy - 3, 2, 7, C("#2a303e"));
                    f.Rect(x - 2, hy + 1, 6, 2, C("#2a303e"));
                    break;
                case Data.Archer:
                    f.Rect(x - 3, hy - 4, 8, 2, hc);
                    f.Rect(x - 4, hy - 3, 2, 4, hc);
                    f.Rect(x - 3, hy - 5, 7, 2, C("#2d6638"));
                    f.Rect(x - 5, hy - 7, 1, 3, C("#e85a4a"));
                    break;
                case "noble":
                    f.Rect(x - 3, hy - 4, 8, 2, hc);
                    f.Rect(x - 5, hy - 3, 3, 9, hc);
                    f.Rect(x - 3, hy - 4, 7, 1, C("#ffd24a"));
                    f.Dot(x + 1, hy - 5, C("#9fd3ff"));
                    break;
                case Data.Master:
                    f.Rect(x - 3, hy - 3, 8, 2, hc);
                    f.Rect(x - 4, hy - 2, 2, 4, hc);
                    f.Rect(x - 5, hy - 4, 11, 2, C("#6b4426"));
                    f.Rect(x - 3, hy - 7, 7, 3, C("#7a4e2a"));
                    f.Rect(x - 3, hy - 5, 7, 1, C("#e8c35a"));
                    f.Rect(x - 4, hy - 8, 1, 3, C("#e85a4a"));
                    break;
                default:
                    f.Rect(x - 3, hy - 4, 8, 2, hc);
                    f.Rect(x - 4, hy - 3, 2, 5, hc);
                    break;
            }
            // 眼睛（面向右）
            f.Dot(x + 1, hy, Line);
            f.Dot(x + 3, hy, Line);
            // 武器
            int wx = x + 5;
            var steel = C("#dde3ea");
            var wood = C("#8a5a2b");
            if (cls == Data.Warrior || cls == Data.Master || cls == "knight" || cls == "veteran")
            {
                if (swing)
                {
                    f.Line(wx - 1, y - 7, wx + 6, y - 10, steel);
                    f.Line(wx - 1, y - 8, wx + 5, y - 11, C("#ffffff"));
                    f.Rect(wx - 2, y - 8, 2, 3, C("#e8c35a"));
                }
                else
                {
                    f.Rect(wx, y - 17, 1, 10, steel);
                    f.Rect(wx + 1, y - 16, 1, 9, C("#aab2bc"));
                    f.Rect(wx - 1, y - 7, 4, 1, C("#e8c35a"));
                    f.Rect(wx, y - 6, 2, 2, C("#6b4426"));
                }
            }
            else if (cls == "noble") { }
            else if (cls == Data.Rogue)
            {
                if (swing) f.Line(wx - 1, y - 6, wx + 5, y - 8, steel);
                else f.Rect(wx, y - 10, 1, 4, steel);
                f.Rect(wx - 1, y - 6, 3, 1, C("#6b4426"));
            }
            else if (cls == Data.Archer)
            {
                for (int a = -6; a <= 6; a++)
                {
                    float ang = a * 0.22f;
                    f.Set(Mathf.RoundToInt(wx - 2 + Mathf.Cos(ang) * 5), Mathf.RoundToInt(y - 9 + Mathf.Sin(ang) * 6), wood);
                }
                f.Rect(wx - 2, y - 15, 1, 12, C("#e8e2d0"));
                if (swing) f.Line(wx - 2, y - 9, wx + 6, y - 9, steel);
            }
            else
            {
                f.Rect(wx, y - 17, 1, 16, wood);
                f.Rect(wx + 1, y - 16, 1, 14, Mul(wood, 0.75f));
                var orb = cls == Data.Mage ? (swing ? C("#ff9de6") : C("#9fd3ff")) : C("#ffe9a8");
                f.Circle(wx + 0.5f, y - 18, swing ? 2.6f : 2, orb);
                f.Dot(wx, y - 19, C("#ffffff"));
            }
            // 手
            if (cls == "noble") f.Rect(x - 1, y - 7, 3, 2, Skin);
            else f.Rect(wx - 2, y - 8, 2, 2, Skin);
            f.Outline(Line);
            var o = new Pix(24, 26);
            o.Ellipse(x, y + 0.5f, 5.5f, 1.8f, ShadowC);
            o.Blit(f, 0, 0);
            return o;
        }

        // ════════════════ 魔物 ════════════════
        enum Body { Humanoid, Beast, Flyer, Spider, Worm, Slime, Ghost, Mushroom, Golem, Tentacle }

        sealed class MStyle
        {
            public Body Body;
            public string Main, Dark, Eye;
            public string Extra;
        }

        static readonly Dictionary<string, MStyle> mstyles = new Dictionary<string, MStyle>
        {
            ["goblin"] = new MStyle { Body = Body.Humanoid, Main = "#6aa63f", Dark = "#4a7a2a", Eye = "#ffdd44", Extra = "ears,club" },
            ["bat"] = new MStyle { Body = Body.Flyer, Main = "#6a4a8a", Dark = "#45305e", Eye = "#ff5050", Extra = "bat" },
            ["rat"] = new MStyle { Body = Body.Beast, Main = "#8a8278", Dark = "#625b53", Eye = "#ff5050", Extra = "rat" },
            ["goblin_chief"] = new MStyle { Body = Body.Humanoid, Main = "#5f9a38", Dark = "#3f6e22", Eye = "#ffdd44", Extra = "ears,club,crown" },
            ["wolf"] = new MStyle { Body = Body.Beast, Main = "#7d8796", Dark = "#59616e", Eye = "#ffdd44", Extra = "wolf" },
            ["mushroom"] = new MStyle { Body = Body.Mushroom, Main = "#c8402f", Dark = "#8a2a20", Eye = "#222222" },
            ["bandit"] = new MStyle { Body = Body.Humanoid, Main = "#6b4a2a", Dark = "#4a321c", Eye = "#222222", Extra = "hood,dagger,skin" },
            ["mist_bear"] = new MStyle { Body = Body.Beast, Main = "#7a5a3c", Dark = "#563e28", Eye = "#bfe8ff", Extra = "bear" },
            ["spider"] = new MStyle { Body = Body.Spider, Main = "#4a3a5a", Dark = "#2e2440", Eye = "#ff4040" },
            ["gargoyle"] = new MStyle { Body = Body.Flyer, Main = "#7d828a", Dark = "#5a5e66", Eye = "#ffb040", Extra = "horns" },
            ["kobold"] = new MStyle { Body = Body.Humanoid, Main = "#b8703a", Dark = "#8a4f24", Eye = "#ffdd44", Extra = "snout,pick" },
            ["iron_centipede"] = new MStyle { Body = Body.Worm, Main = "#7a838e", Dark = "#4f5660", Eye = "#ff4040" },
            ["skeleton"] = new MStyle { Body = Body.Humanoid, Main = "#e8e2cc", Dark = "#b0a88e", Eye = "#ff4040", Extra = "skull,sword" },
            ["ghoul"] = new MStyle { Body = Body.Humanoid, Main = "#7f9a7a", Dark = "#5a7056", Eye = "#ffee66", Extra = "claws" },
            ["wraith"] = new MStyle { Body = Body.Ghost, Main = "#a8b8d8", Dark = "#7080a8", Eye = "#40e0ff" },
            ["lich"] = new MStyle { Body = Body.Humanoid, Main = "#5a3a7a", Dark = "#3a2452", Eye = "#40ff90", Extra = "robe,skull,staff,crown" },
            ["harpy"] = new MStyle { Body = Body.Flyer, Main = "#c89a5a", Dark = "#8a6638", Eye = "#ffdd44", Extra = "bird" },
            ["drake"] = new MStyle { Body = Body.Flyer, Main = "#4f9a5a", Dark = "#336a3c", Eye = "#ffdd44", Extra = "dragon" },
            ["rock_golem"] = new MStyle { Body = Body.Golem, Main = "#8a7f70", Dark = "#5e564b", Eye = "#ffb040" },
            ["red_wyvern"] = new MStyle { Body = Body.Flyer, Main = "#c8402f", Dark = "#8a2a20", Eye = "#ffdd44", Extra = "dragon" },
            ["demon"] = new MStyle { Body = Body.Humanoid, Main = "#b0302a", Dark = "#7a1e1a", Eye = "#ffdd44", Extra = "horns,claws,tail" },
            ["shadow_knight"] = new MStyle { Body = Body.Humanoid, Main = "#3a3450", Dark = "#221e32", Eye = "#c060ff", Extra = "helm,sword" },
            ["void_tentacle"] = new MStyle { Body = Body.Tentacle, Main = "#6a3a9a", Dark = "#45246a", Eye = "#ff60e0" },
            ["abyss_lord"] = new MStyle { Body = Body.Humanoid, Main = "#4a2a6a", Dark = "#2e1846", Eye = "#ff3b3b", Extra = "horns,claws,robe,crown" },
        };

        static readonly string[] tierColor = { "#6aa63f", "#8a6a3f", "#7a7f88", "#7c4fa0", "#b23a3a", "#4a2a6a" };

        /// <summary>佔位魔物：依代號挑體型與顏色（不認得的用史萊姆）；首領畫得比較大。frame 0、1 是兩格待機動畫</summary>
        public static Pix Monster(string slug, int rank, bool boss, int frame)
        {
            if (slug == null || !mstyles.TryGetValue(slug, out var st))
            {
                int tier = Mathf.Min(tierColor.Length - 1, (rank - 1) / 3);
                st = new MStyle { Body = Body.Slime, Main = tierColor[tier], Dark = tierColor[tier], Eye = tier >= 3 ? "#ff3b3b" : "#111111" };
            }
            float k = boss ? 1.65f : 1;
            int size = boss ? 40 : 24;
            var f = new Pix(size, size);
            float x = size / 2f, y = size - 2;
            var main = C(st.Main);
            var dark = st.Dark == st.Main ? Mul(main, 0.72f) : C(st.Dark);
            var light = Mul(main, 1.25f);
            var eye = C(st.Eye);
            string ex = st.Extra ?? "";
            bool Has(string s) => ex.Contains(s);
            float bob = frame == 1 ? 1 : 0;
            switch (st.Body)
            {
                case Body.Humanoid:
                {
                    bool robe = Has("robe");
                    float top = y - 15 * k + bob;
                    // 腳
                    if (!robe)
                    {
                        f.Rect(x - 3 * k, y - 4 * k, 2 * k, 4 * k, dark);
                        f.Rect(x + 1 * k, y - 4 * k, 2 * k, 4 * k, dark);
                    }
                    // 身體
                    if (robe)
                    {
                        f.Rect(x - 4 * k, top + 6 * k, 8 * k, 9 * k - bob, main);
                        f.Rect(x - 5 * k, y - 3 * k, 10 * k, 3 * k, main);
                        f.Rect(x + 2 * k, top + 6 * k, 2 * k, 9 * k, dark);
                    }
                    else
                    {
                        f.Rect(x - 3.5f * k, top + 6 * k, 7 * k, 6 * k, main);
                        f.Rect(x + 1.5f * k, top + 6 * k, 2 * k, 6 * k, dark);
                    }
                    if (Has("skull") && !robe)
                    {
                        for (int i = 0; i < 3; i++) f.Rect(x - 2.5f * k, top + (7 + i * 1.7f) * k, 5 * k, 0.8f * k, dark);
                    }
                    if (Has("tail")) f.Line(x - 4 * k, y - 4 * k, x - 8 * k, y - 8 * k, dark);
                    // 頭
                    var head = Has("skin") ? Skin : Has("skull") ? C("#ece6d2") : main;
                    float hy = top + 3 * k;
                    if (Has("helm")) head = main;
                    f.Circle(x + 0.5f * k, hy, 3.6f * k, head);
                    f.Rect(x + 2.5f * k, hy - 1 * k, 1 * k, 3 * k, Mul(head, 0.82f));
                    if (Has("snout")) f.Rect(x + 3 * k, hy, 3 * k, 2 * k, head);
                    if (Has("ears"))
                    {
                        f.Line(x - 3 * k, hy - 1 * k, x - 7 * k, hy - 3 * k, head);
                        f.Line(x - 3 * k, hy, x - 7 * k, hy - 2 * k, head);
                        f.Line(x + 4 * k, hy - 1 * k, x + 7 * k, hy - 3 * k, head);
                    }
                    if (Has("hood"))
                    {
                        f.Rect(x - 3.5f * k, hy - 4 * k, 7 * k, 3 * k, dark);
                        f.Rect(x - 4.5f * k, hy - 3 * k, 2 * k, 6 * k, dark);
                        f.Rect(x - 2 * k, hy + 1.5f * k, 6 * k, 1.5f * k, C("#3a3a3a"));
                    }
                    if (Has("helm"))
                    {
                        f.Rect(x - 3.5f * k, hy - 4 * k, 7.5f * k, 3 * k, Mul(main, 1.3f));
                        f.Rect(x - 0.5f * k, hy - 6.5f * k, 1.5f * k, 3 * k, C("#c060ff"));
                    }
                    if (Has("horns"))
                    {
                        var horn = C("#e8e0c8");
                        f.Line(x - 2 * k, hy - 3 * k, x - 4 * k, hy - 7 * k, horn);
                        f.Line(x + 3 * k, hy - 3 * k, x + 5 * k, hy - 7 * k, horn);
                    }
                    if (Has("crown"))
                    {
                        var gold = C("#ffd24a");
                        f.Rect(x - 3 * k, hy - 5.5f * k, 7 * k, 2 * k, gold);
                        f.Rect(x - 3 * k, hy - 7 * k, 1 * k, 1.5f * k, gold);
                        f.Rect(x, hy - 7 * k, 1 * k, 1.5f * k, gold);
                        f.Rect(x + 3 * k, hy - 7 * k, 1 * k, 1.5f * k, gold);
                    }
                    f.Rect(x + 1 * k, hy - 0.5f * k, 1.2f * k, 1.2f * k, eye);
                    f.Rect(x + 3 * k, hy - 0.5f * k, 1.2f * k, 1.2f * k, eye);
                    // 武器
                    float wx = x + 5 * k, wy = top + 9 * k;
                    if (Has("club"))
                    {
                        f.Line(wx - 1 * k, wy + 2 * k, wx + 1 * k, wy - 5 * k, C("#8a5a2b"));
                        f.Circle(wx + 1.2f * k, wy - 5 * k, 1.8f * k, C("#9a6534"));
                    }
                    if (Has("dagger")) f.Rect(wx, wy - 3 * k, 1 * k, 4 * k, C("#dde3ea"));
                    if (Has("pick"))
                    {
                        f.Line(wx, wy + 2 * k, wx, wy - 5 * k, C("#8a5a2b"));
                        f.Line(wx - 3 * k, wy - 5 * k, wx + 3 * k, wy - 6 * k, C("#a7b0ba"));
                    }
                    if (Has("sword")) f.Line(wx, wy + 1 * k, wx + 2 * k, wy - 8 * k, C("#dde3ea"));
                    if (Has("staff"))
                    {
                        f.Line(wx, y, wx, top, C("#6b4426"));
                        f.Circle(wx, top - 1 * k, 2 * k, eye);
                    }
                    if (Has("claws"))
                    {
                        f.Rect(wx - 1 * k, wy, 2 * k, 2 * k, dark);
                        f.Dot((int)(wx + 1 * k), (int)(wy + 2 * k), C("#ffffff"));
                    }
                    f.Rect(wx - 2 * k, wy, 2 * k, 2 * k, Has("skin") ? Skin : head);
                    break;
                }
                case Body.Beast:
                {
                    bool bear = Has("bear"), rat = Has("rat");
                    float bw = (bear ? 8 : rat ? 5 : 7) * k, bh = (bear ? 5.5f : rat ? 3 : 4) * k;
                    float leg = (rat ? 2 : 4) * k;
                    float by = y - bh * 0.5f - leg + bob * 0.5f;
                    // 腳
                    f.Rect(x - bw + 1 * k, by + bh * 0.5f, 2 * k, leg, dark);
                    f.Rect(x + bw - 3 * k, by + bh * 0.5f, 2 * k, leg, dark);
                    f.Rect(x - bw + 3.5f * k, by + bh * 0.5f, 2 * k, leg - bob, Mul(dark, 0.85f));
                    f.Rect(x + bw - 5.5f * k, by + bh * 0.5f, 2 * k, leg - bob, Mul(dark, 0.85f));
                    // 尾巴
                    if (rat) f.Line(x - bw, by, x - bw - 5 * k, by - 3 * k + bob, C("#d8a8a0"));
                    else if (!bear) f.Line(x - bw, by - 1 * k, x - bw - 3 * k, by - 4 * k, dark);
                    f.Ellipse(x, by, bw, bh, main);
                    f.Ellipse(x - 1 * k, by - bh * 0.35f, bw * 0.7f, bh * 0.45f, light);
                    f.Ellipse(x, by + bh * 0.5f, bw * 0.8f, bh * 0.35f, dark);
                    // 頭
                    float hx = x + bw - 1 * k, hy = by - bh * 0.6f;
                    f.Circle(hx, hy, (bear ? 4 : rat ? 2.6f : 3.2f) * k, main);
                    f.Rect(hx + 1.5f * k, hy, (bear ? 3 : 3.5f) * k, 2 * k, main);
                    f.Dot((int)(hx + 4.5f * k), (int)hy, Line);
                    if (!rat)
                    {
                        f.Line(hx - 1.5f * k, hy - 2 * k, hx - 2 * k, hy - 5 * k, dark);
                        f.Line(hx + 0.5f * k, hy - 2 * k, hx + 0.5f * k, hy - 5 * k, dark);
                    }
                    else f.Circle(hx - 1 * k, hy - 2.5f * k, 1.4f * k, C("#d8a8a0"));
                    f.Rect(hx + 1 * k, hy - 1 * k, 1.2f * k, 1.2f * k, eye);
                    break;
                }
                case Body.Flyer:
                {
                    bool dragon = Has("dragon"), bat = Has("bat"), bird = Has("bird");
                    float fy = y - (bat ? 10 : 8) * k + bob * 1.5f;
                    float flap = frame == 1 ? -3 * k : 2 * k;
                    var wing = dragon ? Mul(main, 0.8f) : dark;
                    // 翅膀（兩格動畫：上下拍）
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float tipX = x + side * 9 * k, tipY = fy + flap - 3 * k;
                        for (int i = 0; i <= 8; i++)
                        {
                            float t = i / 8f;
                            float wx0 = x + side * 2 * k, wy0 = fy;
                            float ex1 = Mathf.Lerp(wx0, tipX, t), ey1 = Mathf.Lerp(wy0, tipY, t);
                            f.Line(ex1, ey1, ex1 - side * 1 * k, ey1 + (4 - t * 3) * k, wing);
                        }
                    }
                    if (!bat)
                    {
                        // 腳
                        f.Rect(x - 2 * k, y - 4 * k, 1.5f * k, 4 * k - bob * 1.5f, C("#e8b04a"));
                        f.Rect(x + 1 * k, y - 4 * k, 1.5f * k, 4 * k - bob * 1.5f, C("#e8b04a"));
                    }
                    f.Ellipse(x, fy + 1 * k, (bat ? 3.5f : 4.5f) * k, (bat ? 3.5f : 5) * k, main);
                    f.Ellipse(x - 1 * k, fy, 2 * k, 2 * k, light);
                    if (dragon) f.Line(x - 4 * k, fy + 3 * k, x - 9 * k, fy + 6 * k, main);
                    float hx = x + (bat ? 0 : 3.5f) * k, hy = fy - (bat ? 2 : 5) * k;
                    var head = bird ? Skin : main;
                    f.Circle(hx, hy, (bat ? 3 : 3.2f) * k, head);
                    if (bat)
                    {
                        f.Line(hx - 2 * k, hy - 2 * k, hx - 3 * k, hy - 5 * k, main);
                        f.Line(hx + 2 * k, hy - 2 * k, hx + 3 * k, hy - 5 * k, main);
                    }
                    if (dragon)
                    {
                        f.Rect(hx + 2 * k, hy, 3 * k, 2 * k, main);
                        f.Line(hx - 1 * k, hy - 2 * k, hx - 3 * k, hy - 5 * k, C("#e8e0c8"));
                    }
                    if (Has("horns"))
                    {
                        f.Line(hx - 1 * k, hy - 2 * k, hx - 3 * k, hy - 5 * k, C("#e8e0c8"));
                        f.Line(hx + 2 * k, hy - 2 * k, hx + 3 * k, hy - 5 * k, C("#e8e0c8"));
                    }
                    if (bird) f.Rect(hx - 3 * k, hy - 3 * k, 5 * k, 3 * k, C("#c8402f"));
                    f.Rect(hx + 0.5f * k, hy - 0.5f * k, 1.2f * k, 1.2f * k, eye);
                    if (!bat) f.Rect(hx + 2 * k, hy - 0.5f * k, 1.2f * k, 1.2f * k, eye);
                    break;
                }
                case Body.Spider:
                {
                    float sy = y - 5 * k + bob * 0.5f;
                    for (int i = 0; i < 4; i++)
                    {
                        float lx = x - 3 * k + i * 2 * k;
                        float kneeY = sy - 4 * k + (i % 2 == frame ? 1 : 0) * k;
                        f.Line(lx, sy, lx - 4 * k, kneeY, dark);
                        f.Line(lx - 4 * k, kneeY, lx - 6 * k, y, dark);
                        f.Line(lx, sy, lx + 4 * k, kneeY, dark);
                        f.Line(lx + 4 * k, kneeY, lx + 6 * k, y, dark);
                    }
                    f.Ellipse(x - 2 * k, sy - 1 * k, 5 * k, 4 * k, main);
                    f.Ellipse(x - 3 * k, sy - 2.5f * k, 2.5f * k, 1.5f * k, light);
                    f.Circle(x + 3.5f * k, sy, 2.8f * k, dark);
                    f.Dot((int)(x + 4 * k), (int)(sy - 1 * k), eye);
                    f.Dot((int)(x + 5.5f * k), (int)(sy - 1 * k), eye);
                    f.Dot((int)(x + 4.8f * k), (int)(sy), eye);
                    break;
                }
                case Body.Worm:
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float sx = x - 8 * k + i * 3 * k;
                        float sy = y - 4 * k - Mathf.Sin(i * 0.9f + frame * 1.2f) * 2 * k;
                        f.Line(sx, sy + 2 * k, sx - 1 * k, y, dark);
                        f.Line(sx, sy + 2 * k, sx + 1 * k, y, dark);
                        f.Circle(sx, sy, 2.6f * k, i % 2 == 0 ? main : Mul(main, 0.85f));
                        f.Rect(sx - 1 * k, sy - 2 * k, 2 * k, 1 * k, light);
                    }
                    float hx = x + 9 * k, hy = y - 6 * k;
                    f.Circle(hx, hy, 3.4f * k, dark);
                    f.Line(hx + 2 * k, hy + 1 * k, hx + 5 * k, hy + 3 * k, C("#e8e0c8"));
                    f.Rect(hx + 0.5f * k, hy - 1.5f * k, 1.4f * k, 1.4f * k, eye);
                    break;
                }
                case Body.Ghost:
                {
                    float gy = y - 9 * k + bob * 1.5f;
                    var body = Pix.Alpha(main, 0.88f);
                    f.Circle(x, gy - 2 * k, 6 * k, body);
                    f.Rect(x - 6 * k, gy - 2 * k, 12 * k, 7 * k, body);
                    for (int i = 0; i < 4; i++) f.Circle(x - 4.5f * k + i * 3 * k, gy + 5 * k + ((i + frame) % 2) * k, 1.6f * k, body);
                    f.Circle(x - 2 * k, gy - 4 * k, 2 * k, Pix.Alpha(light, 0.8f));
                    f.Rect(x - 1 * k, gy - 3 * k, 2 * k, 2.5f * k, Line);
                    f.Rect(x + 2.5f * k, gy - 3 * k, 2 * k, 2.5f * k, Line);
                    f.Dot((int)(x), (int)(gy - 2 * k), eye);
                    f.Dot((int)(x + 3.5f * k), (int)(gy - 2 * k), eye);
                    f.Ellipse(x + 1.5f * k, gy + 1.5f * k, 1.5f * k, 1 * k, Line);
                    break;
                }
                case Body.Mushroom:
                {
                    float my = y + bob;
                    f.Rect(x - 1.5f * k, my - 4 * k, 1.5f * k, 4 * k, C("#e8dcc0"));
                    f.Rect(x + 1 * k, my - 4 * k, 1.5f * k, 4 * k - bob, C("#e8dcc0"));
                    f.Rect(x - 3 * k, my - 9 * k, 6 * k, 6 * k, C("#f2e8d0"));
                    f.Rect(x + 1.5f * k, my - 9 * k, 1.5f * k, 6 * k, C("#d8ccb0"));
                    f.Ellipse(x, my - 11 * k, 8 * k, 4.5f * k, main);
                    f.Rect(x - 8 * k, my - 10 * k, 16 * k, 1.5f * k, dark);
                    f.Circle(x - 3.5f * k, my - 12.5f * k, 1.3f * k, C("#ffffff"));
                    f.Circle(x + 2.5f * k, my - 13 * k, 1.1f * k, C("#ffffff"));
                    f.Circle(x + 5.5f * k, my - 11 * k, 0.9f * k, C("#ffffff"));
                    f.Dot((int)(x + 0.5f * k), (int)(my - 7 * k), eye);
                    f.Dot((int)(x + 2.2f * k), (int)(my - 7 * k), eye);
                    break;
                }
                case Body.Golem:
                {
                    float gy = y - 1 * k + bob * 0.5f;
                    f.Rect(x - 5 * k, gy - 4 * k, 3 * k, 4 * k, dark);
                    f.Rect(x + 2 * k, gy - 4 * k, 3 * k, 4 * k, dark);
                    f.Ellipse(x, gy - 9 * k, 7 * k, 6 * k, main);
                    f.Ellipse(x - 2 * k, gy - 11 * k, 3.5f * k, 2.5f * k, light);
                    f.Circle(x - 8 * k, gy - 7 * k + bob, 2.6f * k, dark);
                    f.Circle(x + 8 * k, gy - 7 * k - bob, 2.6f * k, dark);
                    f.Circle(x + 1 * k, gy - 15 * k, 3 * k, main);
                    f.Rect(x + 1 * k, gy - 15.5f * k, 1.5f * k, 1.2f * k, eye);
                    f.Rect(x + 3 * k, gy - 15.5f * k, 1.5f * k, 1.2f * k, eye);
                    f.Line(x - 3 * k, gy - 8 * k, x + 1 * k, gy - 6 * k, Mul(dark, 0.8f));
                    break;
                }
                case Body.Tentacle:
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float bx = x - 5 * k + i * 5 * k;
                        for (int s2 = 0; s2 < 10; s2++)
                        {
                            float t = s2 / 9f;
                            float tx = bx + Mathf.Sin(t * 4 + i * 2 + frame * 1.5f) * 2 * k;
                            float ty = y - t * (12 + i % 2 * 3) * k;
                            f.Circle(tx, ty, (2.6f - t * 1.6f) * k, s2 % 3 == 0 ? dark : main);
                        }
                    }
                    f.Ellipse(x, y - 1 * k, 9 * k, 2.5f * k, Mul(dark, 0.7f));
                    f.Circle(x, y - 6 * k, 2.4f * k, C("#ffd0f4"));
                    f.Circle(x, y - 6 * k, 1.2f * k, eye);
                    break;
                }
                default:
                {
                    float wob = frame == 1 ? 0.6f : -0.6f;
                    f.Ellipse(x, y - 6 * k + wob, 7.5f * k, (6.5f - wob * 0.5f) * k, main);
                    f.Ellipse(x, y - 2 * k, 6.5f * k, 2.5f * k, dark);
                    f.Ellipse(x - 2.5f * k, y - 9 * k, 2.5f * k, 1.6f * k, Mul(main, 1.4f));
                    f.Rect(x - 3 * k, y - 8 * k, 2 * k, 3 * k, C("#ffffff"));
                    f.Rect(x + 1.5f * k, y - 8 * k, 2 * k, 3 * k, C("#ffffff"));
                    f.Rect(x - 2.5f * k, y - 7 * k, 1.2f * k, 1.6f * k, eye);
                    f.Rect(x + 2 * k, y - 7 * k, 1.2f * k, 1.6f * k, eye);
                    break;
                }
            }
            f.Outline(Line);
            var o = new Pix(size, size);
            o.Ellipse(x, y + 0.5f, 7 * k, 2 * k, ShadowC);
            o.Blit(f, 0, 0);
            return o;
        }
    }
}
