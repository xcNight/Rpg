// 程式畫圖用的小畫布：座標原點在左上角、y 往下（和網頁版的 canvas 一樣），最後轉成 Unity 的 Texture2D／Sprite。
// 沒有自製美術圖時，所有佔位圖案都由這裡畫出來。
using UnityEngine;

namespace BorderLord.App
{
    public sealed class Pix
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

        public Texture2D ToTexture()
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(false, false);
            return t;
        }

        /// <summary>pivot 是 0～1 的比例（0.5, 0 代表底部中央）；一格 16 像素 = 1 個 Unity 單位</summary>
        public Sprite ToSprite(Vector2 pivot, float ppu = 16)
        {
            var t = ToTexture();
            return Sprite.Create(t, new UnityEngine.Rect(0, 0, W, H), pivot, ppu, 0, SpriteMeshType.FullRect);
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
