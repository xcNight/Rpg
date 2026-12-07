// 程式畫圖用的小畫布：座標原點在左上角、y 往下（和網頁版的 canvas 一樣），最後轉成 Unity 的 Texture2D／Sprite。
// 沒有自製美術圖時，所有佔位圖案都由這裡畫出來。
// 這個檔案只用到 Color32 與 Mathf，可以在 Unity 以外編譯（tools/ArtPreview 用來輸出預覽圖）；轉成貼圖的部分在 PixUnity.cs。
using UnityEngine;

namespace BorderLord.App
{
    public sealed partial class Pix
    {
        public readonly int W, H;
        readonly Color32[] px;

        public Pix(int w, int h)
        {
            W = w;
            H = h;
            px = new Color32[w * h];
        }

        public static Color32 C(string hex, byte a = 255)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            Color32 c32 = c;
            c32.a = a;
            return c32;
        }

        /// <summary>畫一個點（會做 alpha 混色）</summary>
        public void Dot(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            int i = (H - 1 - y) * W + x;
            if (c.a == 255)
            {
                px[i] = c;
                return;
            }
            var d = px[i];
            float a = c.a / 255f;
            float da = d.a / 255f;
            float oa = a + da * (1 - a);
            if (oa <= 0) return;
            px[i] = new Color32(
                (byte)((c.r * a + d.r * da * (1 - a)) / oa),
                (byte)((c.g * a + d.g * da * (1 - a)) / oa),
                (byte)((c.b * a + d.b * da * (1 - a)) / oa),
                (byte)(oa * 255));
        }

        public void Rect(float x, float y, float w, float h, Color32 c)
        {
            int x0 = Mathf.RoundToInt(x), y0 = Mathf.RoundToInt(y), x1 = Mathf.RoundToInt(x + w), y1 = Mathf.RoundToInt(y + h);
            for (int yy = y0; yy < y1; yy++)
                for (int xx = x0; xx < x1; xx++) Dot(xx, yy, c);
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color32 c)
        {
            if (rx <= 0 || ry <= 0) return;
            for (int yy = Mathf.FloorToInt(cy - ry); yy <= Mathf.CeilToInt(cy + ry); yy++)
                for (int xx = Mathf.FloorToInt(cx - rx); xx <= Mathf.CeilToInt(cx + rx); xx++)
                {
                    float dx = (xx + 0.5f - cx) / rx, dy = (yy + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1) Dot(xx, yy, c);
                }
        }

        public void Circle(float cx, float cy, float r, Color32 c) => Ellipse(cx, cy, r, r, c);

        public void Line(float x0, float y0, float x1, float y1, Color32 c)
        {
            int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0))) + 1;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n;
                Dot(Mathf.RoundToInt(x0 + (x1 - x0) * t), Mathf.RoundToInt(y0 + (y1 - y0) * t), c);
            }
        }

        /// <summary>貼上另一張畫布（例如把石板路貼到地面上）</summary>
        public void Blit(Pix src, int x, int y)
        {
            for (int yy = 0; yy < src.H; yy++)
                for (int xx = 0; xx < src.W; xx++)
                {
                    var c = src.px[(src.H - 1 - yy) * src.W + xx];
                    if (c.a > 0) Dot(x + xx, y + yy, c);
                }
        }

        public Color32 Get(int x, int y) => x < 0 || y < 0 || x >= W || y >= H ? new Color32(0, 0, 0, 0) : px[(H - 1 - y) * W + x];

        /// <summary>直接覆蓋一個點（不混色）</summary>
        public void Set(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return;
            px[(H - 1 - y) * W + x] = c;
        }

        /// <summary>依覆蓋比例（0～1）混色畫一個點，給反鋸齒的圓角用</summary>
        public void Blend(int x, int y, Color32 c, float cover)
        {
            if (cover <= 0) return;
            if (cover >= 1)
            {
                Dot(x, y, c);
                return;
            }
            c.a = (byte)(c.a * cover);
            Dot(x, y, c);
        }

        /// <summary>外框：在圖案外圍一圈透明的點畫上顏色（人物、魔物、樹）</summary>
        public void Outline(Color32 c, int threshold = 100)
        {
            var src = (Color32[])px.Clone();
            bool Solid(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && src[(H - 1 - y) * W + x].a >= threshold;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (Solid(x, y)) continue;
                    if (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1)) px[(H - 1 - y) * W + x] = c;
                }
        }

        /// <summary>內框：圖案最外圈的點改成框線色（建築這種佔滿格子、外面沒有空間的圖）</summary>
        public void InnerOutline(Color32 c, int threshold = 100)
        {
            var src = (Color32[])px.Clone();
            bool Solid(int x, int y) => x >= 0 && y >= 0 && x < W && y < H && src[(H - 1 - y) * W + x].a >= threshold;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!Solid(x, y)) continue;
                    if (!Solid(x - 1, y) || !Solid(x + 1, y) || !Solid(x, y - 1) || !Solid(x, y + 1)) px[(H - 1 - y) * W + x] = c;
                }
        }

        public static Color32 Mix(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), (byte)(a.a + (b.a - a.a) * t));
        }

        /// <summary>變亮（k > 1）或變暗（k < 1）</summary>
        public static Color32 Mul(Color32 c, float k) => new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), c.a);

        public static Color32 Alpha(Color32 c, float a)
        {
            c.a = (byte)Mathf.Clamp(a * 255, 0, 255);
            return c;
        }

        /// <summary>平滑的值雜訊（0～1），s 是格子大小</summary>
        public static float Noise(float x, float y, float s, int k = 0)
        {
            x /= s;
            y /= s;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float a = Hash(x0, y0, k), b = Hash(x0 + 1, y0, k), c = Hash(x0, y0 + 1, k), d = Hash(x0 + 1, y0 + 1, k);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>用字元畫的小圖：每個字元查 palette 的顏色，'.' 是透明</summary>
        public static Pix FromRows(string[] rows, System.Collections.Generic.Dictionary<char, Color32> palette)
        {
            int h = rows.Length, w = 0;
            foreach (var r in rows) w = Mathf.Max(w, r.Length);
            var p = new Pix(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (palette.TryGetValue(rows[y][x], out var c)) p.Set(x, y, c);
            return p;
        }

        /// <summary>和網頁版相同的雜湊，讓佔位地面的花紋位置一致</summary>
        public static float Hash(int x, int y, int k = 0)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + k * 2147483647;
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                return (uint)(h ^ (int)((uint)h >> 16)) / 4294967296f;
            }
        }
    }
}
