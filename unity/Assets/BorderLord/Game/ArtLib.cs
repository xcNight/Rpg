// 圖案的來源：有自製美術圖就用（放在 Assets/BorderLord/Resources/Art/，規格見 docs/lord-art.md），
// 沒有就用 PixArt 程式畫的佔位圖案。所有 Sprite 都會快取。
// 一格 = 16 像素 = 1 個 Unity 單位；自製圖檔名結尾有 @2x 時，一格 = 32 像素。
using System.Collections.Generic;
using BorderLord.Core;
using UnityEngine;

namespace BorderLord.App
{
    public static class ArtLib
    {
        const int TS = World.TileSize;
        static readonly Dictionary<string, object> cache = new Dictionary<string, object>();

        static ArtLib()
        {
            // 讓 PixArt 畫地面時能用上自製的地面格與裝飾
            PixArt.UserTile = UserTilePix;
            PixArt.HasUser = HasUser;
            PixArt.Decor = Decor;
            PixArt.UserTileHi = UserTileHi;
            PixArt.WantHi = () => User("tiles/grass")?.Ppu == 32;
        }

        static T Cached<T>(string key, System.Func<T> make) where T : class
        {
            if (cache.TryGetValue(key, out var o)) return o as T;
            var v = make();
            cache[key] = v;
            return v;
        }

        // ── 自製美術圖 ──
        sealed class UserTex
        {
            public Texture2D Tex;
            public float Ppu;
        }

        /// <summary>讀取自製圖（例如 "units/warrior_idle"）；沒有就回傳 null</summary>
        static UserTex User(string key) => Cached("user:" + key, () =>
        {
            var t = Resources.Load<Texture2D>("Art/" + key);
            if (t != null) return new UserTex { Tex = Prepare(t), Ppu = 16 };
            t = Resources.Load<Texture2D>("Art/" + key + "@2x");
            if (t != null) return new UserTex { Tex = Prepare(t), Ppu = 32 };
            return null;
        });

        static Texture2D Prepare(Texture2D t)
        {
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        public static bool HasUser(string key) => User(key) != null;

        /// <summary>動畫：一列正方形畫面（格數 = 寬 ÷ 高），腳底在每格底部中央</summary>
        public static Sprite[] UserFrames(string key) => Cached("frames:" + key, () =>
        {
            var u = User(key);
            if (u == null) return null;
            int h = u.Tex.height;
            int n = Mathf.Max(1, u.Tex.width / h);
            var list = new Sprite[n];
            for (int i = 0; i < n; i++) list[i] = Sprite.Create(u.Tex, new Rect(i * h, 0, h, h), new Vector2(0.5f, 0), u.Ppu, 0, SpriteMeshType.FullRect);
            return list;
        });

        /// <summary>單張圖：pivot 指定對齊點（建築用左下角，裝飾用底部中央）</summary>
        public static Sprite UserSprite(string key, Vector2 pivot) => Cached($"single:{key}:{pivot}", () =>
        {
            var u = User(key);
            return u == null ? null : Sprite.Create(u.Tex, new Rect(0, 0, u.Tex.width, u.Tex.height), pivot, u.Ppu, 0, SpriteMeshType.FullRect);
        });

        /// <summary>有變化版的圖（tree、tree-2……）：依 seed 挑一張</summary>
        public static Sprite UserVariant(string key, int seed, Vector2 pivot)
        {
            var list = Cached("variants:" + key + pivot, () =>
            {
                var l = new List<Sprite>();
                var first = UserSprite(key, pivot);
                if (first != null) l.Add(first);
                for (int i = 2; i < 10; i++)
                {
                    var s = UserSprite($"{key}-{i}", pivot);
                    if (s == null) break;
                    l.Add(s);
                }
                return l;
            });
            return list.Count == 0 ? null : list[Mathf.Abs(seed) % list.Count];
        }

        /// <summary>地面格：一列 16×16 的變化版，依 seed 挑一格，貼成 Pix 方便合成地面</summary>
        static Pix UserTilePix(string key, int seed, int outH)
        {
            var u = User(key);
            if (u == null) return null;
            int tw = Mathf.RoundToInt(u.Ppu);
            int n = Mathf.Max(1, u.Tex.width / tw);
            int f = Mathf.Abs(seed) % n;
            var p = new Pix(TS, outH);
            // 最近鄰縮放到 16 × outH
            var src = u.Tex.GetPixels32();
            int sw = u.Tex.width, sh = u.Tex.height;
            for (int y = 0; y < outH; y++)
                for (int x = 0; x < TS; x++)
                {
                    int sx = f * tw + x * tw / TS;
                    int sy = sh - 1 - y * sh / outH;
                    p.Dot(x, y, src[sy * sw + sx]);
                }
            return p;
        }

        /// <summary>2 倍地面格（需求 A-3）：@2x 的地面圖照原尺寸（每格 32 像素）取一格；不是 @2x 的回傳 null</summary>
        static Pix UserTileHi(string key, int seed)
        {
            var u = User(key);
            if (u == null || u.Ppu != 32) return null;
            return Cached($"tilehi:{key}:{seed}", () =>
            {
                const int tw = 32;
                int n = Mathf.Max(1, u.Tex.width / tw);
                int f = Mathf.Abs(seed) % n;
                var p = new Pix(tw, tw);
                var src = u.Tex.GetPixels32();
                int sw = u.Tex.width, sh = u.Tex.height;
                for (int y = 0; y < tw; y++)
                    for (int x = 0; x < tw; x++)
                        p.Dot(x, y, src[(sh - 1 - y * sh / tw) * sw + f * tw + x]);
                return p;
            });
        }

        // ── 共用 ──
        public static Sprite White => Cached("white", () =>
        {
            var p = new Pix(4, 4);
            p.Rect(0, 0, 4, 4, new Color32(255, 255, 255, 255));
            return p.ToSprite(new Vector2(0, 0), 4);
        });

        /// <summary>自製裝飾（樹、石頭、花）貼到地面上：底部中央對準 (cx, bottom)</summary>
        static bool Decor(Pix p, string key, int seed, float cx, float bottom)
        {
            var keys = new List<string> { key };
            for (int i = 2; i < 10; i++)
            {
                if (!HasUser($"{key}-{i}")) break;
                keys.Add($"{key}-{i}");
            }
            var k = keys[Mathf.Abs(seed) % keys.Count];
            var u = User(k);
            if (u == null) return false;
            // 2 倍地面：@2x 的裝飾照原尺寸，等地面合成好再畫（座標放大兩倍）
            if (PixArt.HiCanvas != null && u.Ppu == 32)
            {
                var src2 = u.Tex.GetPixels32();
                int w2 = u.Tex.width, h2 = u.Tex.height;
                PixArt.QueueHi(hp =>
                {
                    for (int y = 0; y < h2; y++)
                        for (int x = 0; x < w2; x++)
                        {
                            var c = src2[(h2 - 1 - y) * w2 + x];
                            if (c.a > 0) hp.Dot((int)(cx * 2 - w2 / 2f) + x, (int)(bottom * 2 - h2) + y, c);
                        }
                });
                return true;
            }
            int w = Mathf.RoundToInt(u.Tex.width * 16f / u.Ppu), h = Mathf.RoundToInt(u.Tex.height * 16f / u.Ppu);
            var src = u.Tex.GetPixels32();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sx = x * u.Tex.width / w, sy = u.Tex.height - 1 - y * u.Tex.height / h;
                    var c = src[sy * u.Tex.width + sx];
                    if (c.a > 0) p.Dot((int)(cx - w / 2f) + x, (int)(bottom - h) + y, c);
                }
            return true;
        }

        // ── 地面（整個場景一張） ──
        /// <summary>地面大圖：2 倍地面時每格 32 像素（ppu 32），一格還是 1 個 Unity 單位</summary>
        static Sprite GroundSprite(Pix p, int tilesW) => p.ToSprite(new Vector2(0, 1), p.W >= tilesW * TS * 2 ? 32 : 16);
        public static Sprite TownGround(int expand = 0) => Cached("ground:town:" + expand, () => GroundSprite(PixArt.TownGround(expand), World.TownW));
        public static Sprite FieldGround(string f) => Cached("ground:" + f, () => GroundSprite(PixArt.FieldGround(f), World.FieldW));
        public static Sprite DungeonGround(int d) => Cached("ground:dungeon" + d, () => PixArt.DungeonGround(d).ToSprite(new Vector2(0, 1)));

        // ── 石板路（一格） ──
        public static Sprite Road(int seed)
        {
            if (User("tiles/road")?.Ppu == 32) return Cached("road:hi:" + (seed % 16), () => UserTileHi("tiles/road", seed % 16).ToSprite(new Vector2(0, 1), 32));
            if (HasUser("tiles/road")) return Cached("road:user:" + (seed % 16), () => UserTilePix("tiles/road", seed % 16, TS).ToSprite(new Vector2(0, 1)));
            int v = Mathf.Abs(seed) % 4;
            return Cached("road:" + v, () => PixArt.Road(v).ToSprite(new Vector2(0, 1)));
        }

        public static Sprite Sign() => UserSprite("tiles/sign", new Vector2(0.5f, 0)) ?? Cached("sign", () => PixArt.Sign().ToSprite(new Vector2(0.5f, 0)));

        // ── 建築 ──
        /// <summary>建築的圖：左下角對齊佔地的左下角</summary>
        public static Sprite Building(Placed b)
        {
            bool fresh = b.Building > 0 && b.Lv == 1;
            if (fresh)
            {
                var own = UserSprite($"buildings/{b.Id}_build", Vector2.zero);
                if (own != null) return own;
            }
            else
            {
                var lv = UserSprite($"buildings/{b.Id}_lv{b.Lv}", Vector2.zero) ?? UserSprite($"buildings/{b.Id}", Vector2.zero);
                if (lv != null) return lv;
            }
            int level = fresh ? 0 : b.Lv;
            return Cached($"building:{b.Id}:{level}", () => PixArt.Building(b.Id, level).ToSprite(Vector2.zero));
        }

        /// <summary>所有建築共用的自製施工圖（會拉伸到佔地大小），沒有就是 null</summary>
        public static Sprite SharedConstruction() => UserSprite("buildings/construction", Vector2.zero);

        // ── 人物 ──
        /// <summary>人物的一格：寬 24、高 26，腳底在 (12, 24)，面向右</summary>
        public static Sprite Person(string cls, int hairIdx, Pose pose) => Cached($"person:{cls}:{hairIdx % 6}:{pose}", () => PixArt.Person(cls, hairIdx, pose).ToSprite(new Vector2(0.5f, 2f / 26f)));

        /// <summary>
        /// 劇情對話框的頭像：有自製圖（Art/portraits/{look}.png）就用，否則把程式畫的人物裁成上半身。
        /// look 是職業代號或 noble（領主）。
        /// </summary>
        public static Sprite Portrait(string look) => UserSprite("portraits/" + look, new Vector2(0.5f, 0.5f)) ?? Cached("portrait:" + look, () =>
        {
            var full = PixArt.Person(look, look == "noble" ? 2 : look == "veteran" ? 5 : 0, Pose.Idle);
            var crop = new Pix(20, 19);
            for (int y = 0; y < crop.H; y++)
                for (int x = 0; x < crop.W; x++) crop.Set(x, y, full.Get(x + 2, y + 1));
            return crop.ToSprite(new Vector2(0.5f, 0.5f));
        });

        // ── 魔物 ──
        /// <summary>佔位魔物：依代號挑體型（不認得的用史萊姆）；首領比較大。腳底在底部中央</summary>
        public static Sprite Monster(string slug, int rank, bool boss, int frame) => Cached($"mon:{slug}:{rank}:{boss}:{frame}", () =>
        {
            int size = boss ? 40 : 24;
            return PixArt.Monster(slug, rank, boss, frame).ToSprite(new Vector2(0.5f, 2f / size));
        });
    }
}
