// 介面的圖案（奇幻風）：木紋框、羊皮紙、按鈕、進度條、徽章、小圖示。全部用程式畫，不需要圖檔。
// 框和按鈕畫成兩倍解析度的九宮格（UiKit 用 ppu 200 建立 Sprite，所以 2 像素 = 介面上 1 單位），圓角有反鋸齒。
// 小圖示是 12×12 的像素畫，放大顯示，和地圖的像素風一致。
// 這個檔案只用到 Pix、Color32 與 Mathf，可以在 Unity 以外輸出預覽圖（tools/ArtPreview）。
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BorderLord.App
{
    public static class UiArt
    {
        static Color32 C(string hex, byte a = 255) => Pix.C(hex, a);

        /// <summary>九宮格圖：畫布與四邊不拉伸的寬度（左、下、右、上，像素）</summary>
        public sealed class Nine
        {
            public Pix Pix;
            public float L, B, R, T;
            public Nine(Pix p, float l, float b, float r, float t)
            {
                Pix = p;
                L = l;
                B = b;
                R = r;
                T = t;
            }
        }

        // ── 圓角矩形的基本工具 ──
        /// <summary>點到圓角矩形邊緣的距離（裡面是負的）</summary>
        static float Sdf(float px, float py, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            float hx = (x1 - x0) / 2 - r, hy = (y1 - y0) / 2 - r;
            float qx = Mathf.Abs(px - cx) - hx, qy = Mathf.Abs(py - cy) - hy;
            float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
        }

        /// <summary>填滿圓角矩形；col(x, y, d) 決定每個點的顏色（d 是到邊緣的距離，裡面是負的）</summary>
        static void Fill(Pix p, float x0, float y0, float x1, float y1, float r, Func<int, int, float, Color32> col)
        {
            for (int y = Mathf.FloorToInt(y0) - 1; y <= Mathf.CeilToInt(y1); y++)
                for (int x = Mathf.FloorToInt(x0) - 1; x <= Mathf.CeilToInt(x1); x++)
                {
                    float d = Sdf(x + 0.5f, y + 0.5f, x0, y0, x1, y1, r);
                    float cover = Mathf.Clamp01(0.5f - d);
                    if (cover > 0) p.Blend(x, y, col(x, y, d), cover);
                }
        }

        static void Fill(Pix p, float x0, float y0, float x1, float y1, float r, Color32 c) => Fill(p, x0, y0, x1, y1, r, (x, y, d) => c);

        /// <summary>柔和的影子</summary>
        static void Shadow(Pix p, float x0, float y0, float x1, float y1, float r, float blur, float alpha)
        {
            for (int y = 0; y < p.H; y++)
                for (int x = 0; x < p.W; x++)
                {
                    float d = Sdf(x + 0.5f, y + 0.5f, x0, y0, x1, y1, r);
                    float t = Mathf.Clamp01((d + blur * 0.3f) / blur);
                    float a = alpha * (1 - t) * (1 - t);
                    if (a > 0.004f) p.Dot(x, y, new Color32(20, 10, 4, (byte)(a * 255)));
                }
        }

        /// <summary>木紋：橫向的紋路加上一點雜訊</summary>
        static Color32 Wood(int x, int y, Color32 c)
        {
            float warp = Pix.Noise(x, y, 26, 5) * 9;
            float grain = Mathf.Sin((y + warp) * 0.75f) * 0.5f + 0.5f;
            float streak = Pix.Noise(x * 0.25f, y * 2.2f, 6, 3);
            float k = 0.84f + 0.12f * grain + (streak - 0.5f) * 0.22f;
            // 偶爾的深色紋線
            if (Pix.Noise(x * 0.3f, y * 3f, 5, 9) > 0.78f) k -= 0.1f;
            return Pix.Mul(c, k);
        }

        /// <summary>羊皮紙：淡淡的斑駁，靠近邊緣微微變深</summary>
        static Color32 Parchment(int x, int y, float d, Color32 a, Color32 b, Color32 burn, float burnW)
        {
            float n = Pix.Noise(x, y, 22, 7) * 0.65f + Pix.Noise(x, y, 7, 8) * 0.35f;
            var c = Pix.Mix(a, b, n);
            float e = Mathf.Clamp01(1 + d / burnW);
            return Pix.Mix(c, burn, e * e * 0.55f);
        }

        static Color32 Vertical(Color32 top, Color32 bottom, float y, float y0, float y1) => Pix.Mix(top, bottom, (y - y0) / Mathf.Max(1, y1 - y0));

        static readonly Color32 Ink = new Color32(31, 18, 10, 255);
        static readonly Color32 WoodBase = new Color32(112, 72, 40, 255);

        // ── 框 ──
        /// <summary>大面板：金邊、木框、羊皮紙內頁（面板、對話框）</summary>
        public static Nine Board()
        {
            var p = new Pix(128, 128);
            float x0 = 6, y0 = 5, x1 = 122, y1 = 116;
            Shadow(p, x0, y0 + 6, x1, y1 + 6, 26, 10, 0.55f);
            Fill(p, x0, y0, x1, y1, 26, Ink);
            Fill(p, x0 + 3, y0 + 3, x1 - 3, y1 - 3, 23, (x, y, d) => Vertical(C("#ffe7a3"), C("#b37a24"), y, y0, y1));
            Fill(p, x0 + 6, y0 + 6, x1 - 6, y1 - 6, 20, (x, y, d) => Wood(x, y, WoodBase));
            // 木框上緣的亮線
            Fill(p, x0 + 6, y0 + 6, x1 - 6, y0 + 9, 2, C("#ffffff", 40));
            Fill(p, x0 + 19, y0 + 19, x1 - 19, y1 - 19, 9, C("#2a170b"));
            Fill(p, x0 + 21, y0 + 21, x1 - 21, y1 - 21, 7, (x, y, d) => Parchment(x, y, d, C("#f6e9c9"), C("#ead6aa"), C("#c9a46a"), 12));
            return new Nine(p, 40, 44, 40, 40);
        }

        /// <summary>木框：金邊加深色木紋（資源列、速度、小視窗、提示列、導覽列）</summary>
        public static Nine WoodFrame()
        {
            var p = new Pix(96, 96);
            float x0 = 4, y0 = 3, x1 = 92, y1 = 88;
            Shadow(p, x0, y0 + 5, x1, y1 + 5, 22, 8, 0.5f);
            Fill(p, x0, y0, x1, y1, 22, Ink);
            Fill(p, x0 + 3, y0 + 3, x1 - 3, y1 - 3, 19, (x, y, d) => Vertical(C("#ffe39a"), C("#a86f1e"), y, y0, y1));
            Fill(p, x0 + 6, y0 + 6, x1 - 6, y1 - 6, 16, (x, y, d) => Wood(x, y, C("#5e3c22")));
            Fill(p, x0 + 6, y0 + 6, x1 - 6, y0 + 8, 2, C("#ffffff", 34));
            return new Nine(p, 30, 34, 30, 30);
        }

        /// <summary>沒有金邊的深色木牌（標題列底下、暫停字樣）</summary>
        public static Nine Plank()
        {
            var p = new Pix(80, 80);
            float x0 = 3, y0 = 2, x1 = 77, y1 = 72;
            Shadow(p, x0, y0 + 5, x1, y1 + 5, 16, 7, 0.45f);
            Fill(p, x0, y0, x1, y1, 16, Ink);
            Fill(p, x0 + 2, y0 + 2, x1 - 2, y1 - 2, 14, (x, y, d) => Wood(x, y, C("#7a4e2a")));
            Fill(p, x0 + 2, y0 + 2, x1 - 2, y0 + 4, 2, C("#ffffff", 40));
            Fill(p, x0 + 2, y1 - 6, x1 - 2, y1 - 2, 4, C("#000000", 50));
            return new Nine(p, 22, 26, 22, 22);
        }

        /// <summary>卡片：淺色羊皮紙、棕色細框；selected 是金框</summary>
        public static Nine Card(bool selected)
        {
            var p = new Pix(72, 72);
            float x0 = 3, y0 = 2, x1 = 69, y1 = 64;
            Shadow(p, x0, y0 + 4, x1, y1 + 4, 14, 6, 0.32f);
            if (selected)
            {
                Fill(p, x0, y0, x1, y1, 14, C("#7a4a0a"));
                Fill(p, x0 + 2, y0 + 2, x1 - 2, y1 - 2, 12, (x, y, d) => Vertical(C("#ffe08a"), C("#d99a2b"), y, y0, y1));
                Fill(p, x0 + 6, y0 + 6, x1 - 6, y1 - 6, 8, (x, y, d) => Parchment(x, y, d, C("#fff8dc"), C("#fbeec4"), C("#f0cf86"), 8));
            }
            else
            {
                Fill(p, x0, y0, x1, y1, 14, C("#8a5d33"));
                Fill(p, x0 + 2, y0 + 2, x1 - 2, y1 - 2, 12, (x, y, d) => Parchment(x, y, d, C("#fdf6e2"), C("#f6e8c6"), C("#dcc193"), 9));
                Fill(p, x0 + 3, y0 + 3, x1 - 3, y0 + 5, 2, C("#ffffff", 120));
            }
            return new Nine(p, 22, 26, 22, 22);
        }

        // ── 按鈕 ──
        public enum ButtonStyle { Wood, Gold, Red, Dark }

        public static Nine Button(ButtonStyle s)
        {
            Color32 top, bottom, bevel;
            switch (s)
            {
                case ButtonStyle.Gold:
                    top = C("#ffe48f"); bottom = C("#dc9b2c"); bevel = C("#9a6210");
                    break;
                case ButtonStyle.Red:
                    top = C("#e2735e"); bottom = C("#a8382a"); bevel = C("#6e1f16");
                    break;
                case ButtonStyle.Dark:
                    top = C("#5a4636"); bottom = C("#3a2b20"); bevel = C("#21160e");
                    break;
                default:
                    top = C("#b07a48"); bottom = C("#7a4d2a"); bevel = C("#4e2f17");
                    break;
            }
            var p = new Pix(80, 80);
            float x0 = 3, y0 = 2, x1 = 77, y1 = 72;
            Shadow(p, x0, y0 + 4, x1, y1 + 4, 18, 5, 0.45f);
            Fill(p, x0, y0, x1, y1, 18, Ink);
            Fill(p, x0 + 2, y0 + 2, x1 - 2, y1 - 2, 16, (x, y, d) => y > y1 - 10 ? bevel : Vertical(top, bottom, y, y0, y1 - 10));
            // 上半部的光澤與上緣亮線
            Fill(p, x0 + 5, y0 + 4, x1 - 5, y0 + 26, 12, C("#ffffff", 46));
            Fill(p, x0 + 8, y0 + 3, x1 - 8, y0 + 5, 1, C("#ffffff", 110));
            return new Nine(p, 26, 30, 26, 26);
        }

        /// <summary>進度條的底槽</summary>
        public static Nine Track()
        {
            var p = new Pix(40, 24);
            Fill(p, 0, 0, 40, 24, 12, C("#1c0f07", 150));
            Fill(p, 1, 1, 39, 6, 4, C("#000000", 60));
            return new Nine(p, 12, 11, 12, 11);
        }

        /// <summary>進度條的填色（白色，用 Image.color 上色）</summary>
        public static Nine BarFill()
        {
            var p = new Pix(40, 24);
            Fill(p, 0, 0, 40, 24, 12, (x, y, d) => Vertical(C("#ffffff"), C("#c8c8c8"), y, 0, 24));
            Fill(p, 5, 3, 35, 8, 3, C("#ffffff", 150));
            return new Nine(p, 12, 11, 12, 11);
        }

        /// <summary>導覽列上的紅色數字徽章</summary>
        public static Pix Badge()
        {
            var p = new Pix(48, 48);
            Fill(p, 1, 1, 47, 47, 23, Ink);
            Fill(p, 3, 3, 45, 45, 21, C("#fff2d6"));
            Fill(p, 6, 6, 42, 42, 18, (x, y, d) => Vertical(C("#f2705a"), C("#b02b1c"), y, 6, 42));
            Fill(p, 12, 9, 36, 20, 6, C("#ffffff", 70));
            return p;
        }

        /// <summary>標題底下的裝飾線：左邊一顆菱形，往右淡出</summary>
        public static Nine Divider()
        {
            var p = new Pix(200, 24);
            for (int x = 22; x < 200; x++)
            {
                float a = x < 120 ? 1 : 1 - (x - 120) / 80f;
                var c = C("#8a5d33", (byte)(a * 230));
                p.Dot(x, 11, c);
                p.Dot(x, 12, c);
                var hi = C("#ffffff", (byte)(a * 90));
                p.Dot(x, 13, hi);
            }
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - 11) + Mathf.Abs(y + 0.5f - 12);
                    if (d <= 11) p.Blend(x, y, Ink, Mathf.Clamp01(11.5f - d));
                    if (d <= 8.5f) p.Blend(x, y, Vertical(C("#ffe39a"), C("#c27f1c"), y, 3, 21), Mathf.Clamp01(9 - d));
                }
            return new Nine(p, 30, 0, 90, 0);
        }

        /// <summary>教學提示的醒目框：中間透明、金色粗框加外光暈</summary>
        public static Nine Highlight()
        {
            var p = new Pix(96, 96);
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 96; x++)
                {
                    float d = Sdf(x + 0.5f, y + 0.5f, 14, 14, 82, 82, 18);
                    // 框外的光暈
                    if (d > 0 && d < 12) p.Dot(x, y, C("#ffd24a", (byte)(150 * (1 - d / 12) * (1 - d / 12))));
                }
            Fill(p, 14, 14, 82, 82, 18, (x, y, d) => d > -7 ? (d > -2 || d < -5.5f ? Ink : C("#ffd24a")) : new Color32(0, 0, 0, 0));
            return new Nine(p, 40, 40, 40, 40);
        }

        /// <summary>導覽列目前分頁後面的光暈</summary>
        public static Pix Glow()
        {
            var p = new Pix(128, 96);
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x + 0.5f - 64) / 64, dy = (y + 0.5f - 48) / 48;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - r);
                    if (a > 0) p.Dot(x, y, C("#ffcf5a", (byte)(a * a * 200)));
                }
            return p;
        }

        // ── 像素小圖示（12×12） ──
        static readonly Dictionary<char, Color32> pal = new Dictionary<char, Color32>
        {
            ['k'] = C("#24150b"), ['y'] = C("#f2c14e"), ['Y'] = C("#fff0a8"), ['o'] = C("#b8761e"),
            ['w'] = C("#ffffff"), ['g'] = C("#a7b0ba"), ['G'] = C("#e1e6ea"), ['d'] = C("#5d6672"),
            ['b'] = C("#9a6534"), ['B'] = C("#5e3b1e"), ['r'] = C("#d2483a"), ['R'] = C("#f28a6e"),
            ['p'] = C("#f6e7c4"), ['P'] = C("#c9a46e"), ['u'] = C("#4a7fd4"), ['U'] = C("#9cc8ff"),
            ['n'] = C("#4f9e4a"), ['N'] = C("#9ad47a"), ['v'] = C("#8a5cc8"), ['V'] = C("#c8a6ff"),
        };

        static readonly Dictionary<string, string[]> icons = new Dictionary<string, string[]>
        {
            ["gold"] = new[]
            {
                "...kkkkkk...",
                "..kyyyyyyk..",
                ".kyYYyyyyok.",
                "kyYYyooyyyok",
                "kyYyoyyoyyok",
                "kyyyoyyyyyok",
                "kyyyoyyyyyok",
                "kyyyoyyoyyok",
                "kyyyyooyyyok",
                ".kyyyyyyyok.",
                "..kooooook..",
                "...kkkkkk...",
            },
            ["ore"] = new[]
            {
                "............",
                "....kkkk....",
                "...kGGggk...",
                "..kGggggdk..",
                ".kGgguUggdk.",
                ".kggUUwgddk.",
                "kGggguUgdddk",
                "kgUggggdgddk",
                "kgUUggdddddk",
                "kgggddddddk.",
                ".kkkkkkkkk..",
                "............",
            },
            ["fame"] = new[]
            {
                ".....kk.....",
                "....kYyk....",
                "....kYyk....",
                "kkkkkYyokkkk",
                "kYYYYyyyyyok",
                ".kyYyyyyyok.",
                "..kyyyyyok..",
                "..kyyyyyok..",
                ".kyyyokyyok.",
                ".kyyok.kyok.",
                "kyyok...kook",
                "kkkk.....kkk",
            },
            ["sun"] = new[]
            {
                ".....kk.....",
                ".k...kk...k.",
                "..k.kkkk.k..",
                "...kYYyyk...",
                "..kYYyyyyk..",
                "kkkYyyyyokkk",
                "kkkyyyyyokkk",
                "..kyyyyook..",
                "...kyooook..",
                "..k.kkkk.k..",
                ".k...kk...k.",
                ".....kk.....",
            },
            ["moon"] = new[]
            {
                "....kkkk....",
                "..kkUUUkk...",
                ".kUUUkkk....",
                ".kUUk.......",
                "kUUk........",
                "kUUk........",
                "kUUk......k.",
                "kUUUk....kk.",
                ".kUUUkkkkUk.",
                ".kkUUUUUUkk.",
                "...kkUUUkk..",
                ".....kkkk...",
            },
            ["build"] = new[]
            {
                "............",
                ".kkkkkkk....",
                "kGGGGGGgk...",
                "kGgggggdk...",
                "kdddddddk...",
                ".kkkbbkkk...",
                "....kbbk....",
                "....kbBk....",
                "....kbBk....",
                "....kbBk....",
                "....kbBk....",
                ".....kk.....",
            },
            ["quest"] = new[]
            {
                "kk........kk",
                "kGk......kGk",
                ".kGk....kGk.",
                "..kGk..kGk..",
                "...kGkkGk...",
                "....kGGk....",
                "....kGGk....",
                "...kykkyk...",
                "..kyk..kyk..",
                ".kBk....kBk.",
                "kBk......kBk",
                "kk........kk",
            },
            ["board"] = new[]
            {
                "............",
                ".kkkkkkkkkk.",
                "kPppppppppPk",
                ".kppppppppk.",
                ".kpBBBBBBpk.",
                ".kppppppppk.",
                ".kpBBBBBppk.",
                ".kppppppppk.",
                ".kpBBBpprpk.",
                "kPppppprrrPk",
                ".kkkkkkkkkk.",
                "............",
            },
            ["guild"] = new[]
            {
                "....kkkk....",
                "..kkGGGGkk..",
                ".kGGGggggdk.",
                ".kGggggggdk.",
                "kGggkkkkggdk",
                "kGgk....kgdk",
                "kGgkkkkkkgdk",
                "kGgggkkgggdk",
                "kGgggkkgggdk",
                ".kdddkkdddk.",
                "..kkk..kkk..",
                "............",
            },
            ["store"] = new[]
            {
                "............",
                "..kkkkkkkk..",
                ".kbbbbbbbbk.",
                "kbbbbbbbbbbk",
                "kBBBByyBBBBk",
                "kkkkkYykkkkk",
                "kbbbbyobbbbk",
                "kbbbbkkbbbbk",
                "kbbbbbbbbbbk",
                "kBBBBBBBBBBk",
                ".kkkkkkkkkk.",
                "............",
            },
            ["lord"] = new[]
            {
                "............",
                "k....kk....k",
                "kk..kYyk..kk",
                "kyk.kYyk.kyk",
                "kYykkyykkyyk",
                "kYyyyyyyyyok",
                "kyrryyyuuyok",
                "kyRryyyUuyok",
                "kyyyyyyyyyok",
                "kooooooooook",
                ".kkkkkkkkkk.",
                "............",
            },
            ["trust"] = new[]
            {
                "............",
                ".kkk...kkk..",
                "kRRrk.kRrrk.",
                "kRrrrkrrrrok",
                "kRrrrrrrrrok",
                "krrrrrrrrrok",
                ".krrrrrrrok.",
                "..krrrrrok..",
                "...krrrok...",
                "....krok....",
                ".....kk.....",
                "............",
            },
            ["master"] = new[]
            {
                "....kkkk....",
                "...kBbbBk...",
                "..kB....Bk..",
                ".kkkkkkkkkk.",
                "kbbbbbbbbbbk",
                "kbBBByyBBBbk",
                "kbbbbYobbbbk",
                "kbbbbkkbbbbk",
                "kbbbbbbbbbbk",
                "kBbbbbbbbbBk",
                ".kkkkkkkkkk.",
                "............",
            },
            ["pause"] = new[]
            {
                "............",
                "..kkk..kkk..",
                "..kpk..kpk..",
                "..kpk..kpk..",
                "..kpk..kpk..",
                "..kpk..kpk..",
                "..kpk..kpk..",
                "..kpk..kpk..",
                "..kpk..kpk..",
                "..kPk..kPk..",
                "..kkk..kkk..",
                "............",
            },
            ["play"] = new[]
            {
                "............",
                "...kk.......",
                "...kpk......",
                "...kppk.....",
                "...kpppk....",
                "...kppppk...",
                "...kppppk...",
                "...kpppk....",
                "...kpPk.....",
                "...kPk......",
                "...kk.......",
                "............",
            },
            ["close"] = new[]
            {
                "............",
                ".kk......kk.",
                "kppk....kppk",
                ".kppk..kppk.",
                "..kppkkppk..",
                "...kppppk...",
                "...kppppk...",
                "..kppkkppk..",
                ".kppk..kppk.",
                "kPPk....kPPk",
                ".kk......kk.",
                "............",
            },
            ["left"] = new[]
            {
                "............",
                "......kk....",
                ".....kpk....",
                "....kppk....",
                "...kppk.....",
                "..kppk......",
                "..kppk......",
                "...kppk.....",
                "....kPPk....",
                ".....kPk....",
                "......kk....",
                "............",
            },
            ["minus"] = new[]
            {
                "............",
                "............",
                "............",
                "............",
                ".kkkkkkkkkk.",
                "kppppppppppk",
                "kPPPPPPPPPPk",
                ".kkkkkkkkkk.",
                "............",
                "............",
                "............",
                "............",
            },
            ["plus"] = new[]
            {
                "............",
                "....kkkk....",
                "....kppk....",
                "....kppk....",
                ".kkkkppkkkk.",
                "kppppppppppk",
                "kPPPPppPPPPk",
                ".kkkkppkkkk.",
                "....kppk....",
                "....kPPk....",
                "....kkkk....",
                "............",
            },
        };

        public static IEnumerable<string> IconNames => icons.Keys;

        /// <summary>小圖示（12×12）；"right" 是 "left" 左右翻轉</summary>
        public static Pix Icon(string name)
        {
            if (name == "right")
            {
                var l = Icon("left");
                var r = new Pix(l.W, l.H);
                for (int y = 0; y < l.H; y++)
                    for (int x = 0; x < l.W; x++) r.Set(l.W - 1 - x, y, l.Get(x, y));
                return r;
            }
            return Pix.FromRows(icons[name], pal);
        }
    }
}
