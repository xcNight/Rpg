// Pix 轉成 Unity 的貼圖與 Sprite（只有這部分需要 Unity）。
using UnityEngine;

namespace BorderLord.App
{
    public sealed partial class Pix
    {
        public Texture2D ToTexture(bool smooth = false)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = smooth ? FilterMode.Bilinear : FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>pivot 是 0～1 的比例（0.5, 0 代表底部中央）；一格 16 像素 = 1 個 Unity 單位</summary>
        public Sprite ToSprite(Vector2 pivot, float ppu = 16)
        {
            var t = ToTexture();
            return Sprite.Create(t, new UnityEngine.Rect(0, 0, W, H), pivot, ppu, 0, SpriteMeshType.FullRect);
        }

        /// <summary>介面用的九宮格 Sprite：border 是四邊不拉伸的寬度（像素，左、下、右、上）</summary>
        public Sprite ToUiSprite(Vector4 border, float ppu = 200, bool smooth = true)
        {
            var t = ToTexture(smooth);
            return Sprite.Create(t, new UnityEngine.Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
        }
    }
}
