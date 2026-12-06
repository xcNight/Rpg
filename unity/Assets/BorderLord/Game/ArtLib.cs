// 圖案的來源：有自製美術圖就用（放在 Assets/BorderLord/Resources/Art/，規格見 docs/lord-art.md），
// 沒有就用程式畫的佔位圖案（風格和網頁版一致）。所有 Sprite 都會快取。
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
        static Pix UserTilePix(string key, int seed, int outH = 16)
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

        // ── 共用 ──
        public static Sprite White => Cached("white", () =>
        {
            var p = new Pix(4, 4);
            p.Rect(0, 0, 4, 4, new Color32(255, 255, 255, 255));
            return p.ToSprite(new Vector2(0, 0), 4);
        });

        static Color32 C(string hex, byte a = 255) => Pix.C(hex, a);
        static float H(int x, int y, int k = 0) => Pix.Hash(x, y, k);

        // ── 地面（整個場景一張） ──
        static void Grass(Pix p, int x, int y, string bas, string dark, string light)
        {
            int px = x * TS, py = y * TS;
            p.Rect(px, py, TS, TS, C(bas));
            for (int i = 0; i < 4; i++)
            {
                var c = H(x, y, i) < 0.5f ? C(dark) : C(light);
                int gx = px + (int)(H(x, y, i + 10) * 14), gy = py + (int)(H(x, y, i + 20) * 13);
                p.Rect(gx, gy, 1, 2, c);
                p.Rect(gx + 1, gy + 1, 1, 2, c);
            }
        }

        static void GroundTile(Pix p, string key, int x, int y, string bas, string dark, string light)
        {
            var u = UserTilePix(key, (int)(H(x, y, 1) * 97));
            if (u != null) p.Blit(u, x * TS, y * TS);
            else Grass(p, x, y, bas, dark, light);
        }

        static void DirtPath(Pix p, int x, int y)
        {
            var u = UserTilePix("tiles/dirt", (int)(H(x, y, 2) * 97));
            if (u != null)
            {
                p.Blit(u, x * TS, y * TS);
                return;
            }
            int px = x * TS, py = y * TS;
            p.Rect(px + 2, py, TS - 4, TS, C("#a07a4e"));
            p.Rect(px, py + 2, TS, TS - 4, C("#a07a4e"));
            for (int i = 0; i < 3; i++) p.Rect(px + 2 + (int)(H(x, y, i + 30) * 11), py + 2 + (int)(H(x, y, i + 40) * 11), 2, 1, C("#8c6a43"));
        }

        static void Flower(Pix p, float x, float y, string color)
        {
            int ix = (int)x, iy = (int)y;
            var c = C(color);
            p.Dot(ix - 1, iy, c);
            p.Dot(ix + 1, iy, c);
            p.Dot(ix, iy - 1, c);
            p.Dot(ix, iy + 1, c);
            p.Dot(ix, iy, C("#ffe27a"));
        }

        static void Rock(Pix p, float x, float y, float s)
        {
            p.Ellipse(x, y + s * 0.5f, s * 1.1f, s * 0.45f, new Color32(0, 0, 0, 64));
            p.Ellipse(x, y, s, s * 0.75f, C("#77736b"));
            p.Ellipse(x - s * 0.3f, y - s * 0.3f, s * 0.45f, s * 0.3f, C("#9a958b"));
        }

        static void Tree(Pix p, float px, float py, string dark, string mid, string light, float size = 1)
        {
            p.Ellipse(px, py + 7 * size, 7 * size, 2.5f * size, new Color32(0, 0, 0, 64));
            p.Rect(px - 1.5f * size, py, 3 * size, 7 * size, C("#4a2f1a"));
            p.Circle(px, py - 2 * size, 7.5f * size, C(dark));
            p.Circle(px - 1.5f * size, py - 4 * size, 5.5f * size, C(mid));
            p.Circle(px - 3 * size, py - 6 * size, 2.5f * size, C(light));
        }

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

        public static Sprite TownGround() => Cached("ground:town", () =>
        {
            var p = new Pix(World.TownW * TS, World.TownH * TS);
            for (int y = 0; y < World.TownH; y++)
                for (int x = 0; x < World.TownW; x++)
                {
                    if (World.InTown(x, y)) GroundTile(p, "tiles/grass", x, y, "#7cab5a", "#6b994c", "#8fbd69");
                    else GroundTile(p, "tiles/grass_wild", x, y, "#3f6e3a", "#365f32", "#4c7d44");
                }
            foreach (var e in World.Exits.Values)
                foreach (var t in e.Path) DirtPath(p, t.X, t.Y);
            // 城牆般的矮石籬（出口留空）
            var fence = C("#8e8a80");
            for (int x = 5; x <= 24; x++)
            {
                if (!World.IsExitPath(x, 2)) p.Rect(x * TS, 3 * TS - 3, TS, 3, fence);
                if (!World.IsExitPath(x, 19)) p.Rect(x * TS, 19 * TS, TS, 3, fence);
            }
            for (int y = 3; y <= 18; y++)
            {
                if (!World.IsExitPath(4, y)) p.Rect(5 * TS - 3, y * TS, 3, TS, fence);
                if (!World.IsExitPath(25, y)) p.Rect(25 * TS, y * TS, 3, TS, fence);
            }
            // 城外的樹與花
            for (int y = 0; y < World.TownH; y++)
                for (int x = 0; x < World.TownW; x++)
                {
                    if (World.InTown(x, y) || World.IsExitPath(x, y)) continue;
                    bool near = x >= 4 && x <= 25 && y >= 2 && y <= 19;
                    float r = H(x, y, 7);
                    bool byPath = false;
                    foreach (var e in World.Exits.Values)
                        foreach (var t in e.Path)
                            if (Mathf.Abs(t.X - x) + Mathf.Abs(t.Y - y) <= 1) byPath = true;
                    if (!near && r < 0.32f && !byPath)
                    {
                        float tx = x * TS + 8 + (H(x, y, 3) - 0.5f) * 5, ty = y * TS + 8;
                        if (!Decor(p, "tiles/tree", (int)(H(x, y, 8) * 97), tx, ty + 8)) Tree(p, tx, ty, "#1f4a2a", "#2c6236", "#3d7a43");
                    }
                    else if (r > 0.9f && !Decor(p, "tiles/flower", (int)(H(x, y, 6) * 97), x * TS + 8, y * TS + 10)) Flower(p, x * TS + 4 + H(x, y, 4) * 8, y * TS + 4 + H(x, y, 5) * 8, "#e8a3d8");
                }
            // 城內的小花
            string[] fc = { "#f5f0ff", "#ffd1e8", "#ffe27a" };
            for (int y = 3; y <= 18; y++)
                for (int x = 5; x <= 24; x++)
                    if (H(x, y, 9) > 0.93f && !Decor(p, "tiles/flower", (int)(H(x, y, 7) * 97), x * TS + 8, y * TS + 10))
                        Flower(p, x * TS + 3 + H(x, y, 4) * 10, y * TS + 3 + H(x, y, 5) * 10, fc[(int)(H(x, y, 6) * 3)]);
            return p.ToSprite(new Vector2(0, 1));
        });

        sealed class FieldStyle
        {
            public string Base, Dark, Light, Dirt, Dirt2;
            public string[] Tree;
            public float Trees, Rocks;
        }
        static readonly Dictionary<string, FieldStyle> fieldStyles = new Dictionary<string, FieldStyle>
        {
            [Data.Meadow] = new FieldStyle { Base = "#5e9a48", Dark = "#4f883c", Light = "#6fac55", Dirt = "#a8855a", Dirt2 = "#977550", Tree = new[] { "#2a5a2c", "#3a7a3a", "#4f9448" }, Trees = 0.12f, Rocks = 0.04f },
            [Data.Forest] = new FieldStyle { Base = "#2f5c4f", Dark = "#264d42", Light = "#3a6b5c", Dirt = "#7b6448", Dirt2 = "#6b563e", Tree = new[] { "#163a30", "#1f4d3e", "#2d6450" }, Trees = 0.3f, Rocks = 0.05f },
            [Data.Wastes] = new FieldStyle { Base = "#7d6f55", Dark = "#6d604a", Light = "#8c7e62", Dirt = "#5e5141", Dirt2 = "#4f4437", Tree = new[] { "#3d4a2e", "#4d5a38", "#5f6c45" }, Trees = 0.05f, Rocks = 0.14f },
        };

        public static Sprite FieldGround(string f) => Cached("ground:" + f, () =>
        {
            var s = fieldStyles[f];
            int fi = System.Array.IndexOf(Data.FieldList, f);
            var p = new Pix(World.FieldW * TS, World.FieldH * TS);
            bool custom = HasUser("tiles/" + f);
            for (int y = 0; y < World.FieldH; y++)
                for (int x = 0; x < World.FieldW; x++) GroundTile(p, "tiles/" + f, x, y, s.Base, s.Dark, s.Light);
            // 泥土地塊（有自製地面圖時就不畫）
            for (int i = 0; i < (custom ? 0 : 9); i++)
            {
                float cx = (2 + H(i, fi, 1) * (World.FieldW - 4)) * TS, cy = (2 + H(i, fi, 2) * (World.FieldH - 4)) * TS;
                for (int k = 0; k < 6; k++)
                    p.Ellipse(cx + (H(i, k, 3) - 0.5f) * 40, cy + (H(i, k, 4) - 0.5f) * 24, 10 + H(i, k, 5) * 16, 6 + H(i, k, 6) * 8, C(k % 2 == 1 ? s.Dirt : s.Dirt2));
            }
            var ent = World.FieldEntrance(f);
            string dir = Data.Fields[f].Exit;
            for (int k = 0; k < 4; k++)
            {
                var t = dir == "east" ? new Tile(ent.X + k, ent.Y) : dir == "west" ? new Tile(ent.X - k, ent.Y) : new Tile(ent.X, ent.Y - k);
                DirtPath(p, t.X, t.Y);
            }
            string[] fc = { "#d9a3ff", "#ff9ec7", "#ffffff" };
            for (int y = 0; y < World.FieldH; y++)
                for (int x = 0; x < World.FieldW; x++)
                {
                    bool edge = x < 1 || y < 1 || x >= World.FieldW - 1 || y >= World.FieldH - 1;
                    float r = H(x, y, 11 + fi);
                    if (Mathf.Abs(x - ent.X) + Mathf.Abs(y - ent.Y) <= 4) continue;
                    float cx = x * TS + 8, cy = y * TS + 8;
                    if ((edge && r < 0.7f) || r < s.Trees * 0.25f)
                    {
                        if (!(f == Data.Forest && Decor(p, "tiles/tree_forest", (int)(H(x, y, 8) * 97), cx, cy + 8)) && !Decor(p, "tiles/tree", (int)(H(x, y, 8) * 97), cx, cy + 8))
                            Tree(p, cx, cy, s.Tree[0], s.Tree[1], s.Tree[2]);
                    }
                    else if (r > 1 - s.Rocks)
                    {
                        if (!Decor(p, "tiles/rock", (int)(H(x, y, 9) * 97), cx, cy + 4)) Rock(p, cx, cy + 1, 3 + H(x, y, 2) * 3);
                    }
                    else if (r > 0.9f && !Decor(p, "tiles/flower", (int)(H(x, y, 7) * 97), cx, cy + 2))
                        Flower(p, x * TS + 4 + H(x, y, 4) * 8, y * TS + 4 + H(x, y, 5) * 8, fc[(int)(H(x, y, 6) * 3)]);
                }
            return p.ToSprite(new Vector2(0, 1));
        });

        static readonly string[][] dungeonStyles =
        {
            new[] { "#5b4a3a", "#514233", "#3b2f25" },
            new[] { "#3e5040", "#36473a", "#24332a" },
            new[] { "#55575c", "#4b4d52", "#2f3034" },
            new[] { "#3f3547", "#372e3f", "#231c2a" },
            new[] { "#6a4a3a", "#5d4133", "#3a2820" },
            new[] { "#2a1f38", "#241a31", "#140e1e" },
        };

        public static Sprite DungeonGround(int d) => Cached("ground:dungeon" + d, () =>
        {
            var s = dungeonStyles[d];
            var p = new Pix(World.ArenaW * TS, World.ArenaH * TS);
            for (int y = 0; y < World.ArenaH; y++)
                for (int x = 0; x < World.ArenaW; x++)
                {
                    var u = UserTilePix($"tiles/dungeon{d}_floor", (int)(H(x, y, d) * 97));
                    if (u != null)
                    {
                        p.Blit(u, x * TS, y * TS);
                        continue;
                    }
                    p.Rect(x * TS, y * TS, TS, TS, C((x + y) % 2 == 1 ? s[0] : s[1]));
                    p.Rect(x * TS, y * TS + TS - 1, TS, 1, new Color32(0, 0, 0, 46));
                    p.Rect(x * TS + TS - 1, y * TS, 1, TS, new Color32(0, 0, 0, 46));
                    if (H(x, y, d) > 0.88f) p.Rect(x * TS + 3, y * TS + 4, 5, 3, new Color32(255, 255, 255, 16));
                }
            // 上方的牆與火把
            bool wallArt = false;
            for (int x = 0; x < World.ArenaW; x++)
            {
                var w = UserTilePix($"tiles/dungeon{d}_wall", x, 24);
                if (w == null) break;
                wallArt = true;
                p.Blit(w, x * TS, 0);
            }
            if (!wallArt)
            {
                p.Rect(0, 0, World.ArenaW * TS, 24, C(s[2]));
                for (int x = 0; x < World.ArenaW * 2; x++) p.Rect(x * 8 + (x % 2) * 4, 4 + (x % 2) * 8, 7, 1, new Color32(255, 255, 255, 18));
            }
            for (int x = 2; x < World.ArenaW; x += 5)
            {
                p.Rect(x * TS, 10, 2, 8, C("#5b3a1e"));
                p.Circle(x * TS + 1, 8, 3, C("#ffb347"));
                p.Circle(x * TS + 1, 8, 1.5f, C("#fff2a8"));
            }
            return p.ToSprite(new Vector2(0, 1));
        });

        // ── 石板路（一格） ──
        public static Sprite Road(int seed)
        {
            if (HasUser("tiles/road")) return Cached("road:user:" + (seed % 16), () => UserTilePix("tiles/road", seed % 16).ToSprite(new Vector2(0, 1)));
            return Cached("road", () =>
            {
                var p = new Pix(TS, TS);
                p.Rect(0, 0, TS, TS, C("#8a8277"));
                int[][] stones = { new[] { 1, 1, 6, 4 }, new[] { 8, 1, 7, 4 }, new[] { 1, 6, 4, 4 }, new[] { 6, 6, 5, 4 }, new[] { 12, 6, 3, 4 }, new[] { 1, 11, 7, 4 }, new[] { 9, 11, 6, 4 } };
                string[] cs = { "#b3aa9c", "#a69d8f", "#bdb4a5", "#a39a8b" };
                for (int i = 0; i < stones.Length; i++)
                {
                    var s = stones[i];
                    p.Rect(s[0], s[1], s[2], s[3], C(cs[i % 4]));
                    p.Rect(s[0], s[1], s[2], 1, new Color32(255, 255, 255, 46));
                    p.Rect(s[0], s[1] + s[3] - 1, s[2], 1, new Color32(0, 0, 0, 38));
                }
                return p.ToSprite(new Vector2(0, 1));
            });
        }

        public static Sprite Sign() => UserSprite("tiles/sign", new Vector2(0.5f, 0)) ?? Cached("sign", () =>
        {
            var p = new Pix(12, 13);
            p.Rect(5, 2, 2, 11, C("#5b3a1e"));
            p.Rect(0, 0, 12, 6, C("#9a7246"));
            p.Rect(0, 5, 12, 1, C("#7a5530"));
            return p.ToSprite(new Vector2(0.5f, 0));
        });

        // ── 建築 ──
        static readonly Dictionary<string, string[]> roof = new Dictionary<string, string[]>
        {
            [Data.Guild] = new[] { "#3e5fa8", "#2f4a86" },
            [Data.Tavern] = new[] { "#a5562f", "#874424" },
            [Data.Inn] = new[] { "#7a52a3", "#5f3e82" },
            [Data.Weapon] = new[] { "#707884", "#5a616c" },
            [Data.Armor] = new[] { "#4c7d62", "#3b624d" },
            [Data.Apothecary] = new[] { "#2f8f80", "#226c61" },
            [Data.Training] = new[] { "#b98a4a", "#9a713b" },
            [Data.Temple] = new[] { "#e8e2d4", "#c9c1ae" },
            [Data.House] = new[] { "#bb4a3f", "#963a31" },
        };
        static readonly Dictionary<string, string> wall = new Dictionary<string, string> { [Data.Guild] = "#cfc8b8", [Data.Temple] = "#f1ebdd", [Data.Weapon] = "#bdb5a5" };
        /// <summary>建築圖片上方預留的高度（屋頂、旗子、煙囪凸出去的部分）</summary>
        public const int Overhang = 16;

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
            return Cached($"building:{b.Id}:{(fresh ? 0 : b.Lv)}", () => DrawBuilding(b.Id, fresh ? 0 : b.Lv));
        }

        /// <summary>所有建築共用的自製施工圖（會拉伸到佔地大小），沒有就是 null</summary>
        public static Sprite SharedConstruction() => UserSprite("buildings/construction", Vector2.zero);

        static Sprite DrawBuilding(string id, int lv)
        {
            var s = World.ShapeOf(id);
            var p = new Pix(s.W * TS, s.H * TS + Overhang);
            var cells = new HashSet<(int, int)>();
            foreach (var c in s.Cells) cells.Add((c.X, c.Y));
            bool Has(int x, int y) => cells.Contains((x, y));
            int oy = Overhang;
            var door = s.Door;
            if (lv == 0)
            {
                // 工地：地基與鷹架
                foreach (var c in s.Cells)
                {
                    int px = c.X * TS, py = c.Y * TS + oy;
                    p.Rect(px, py + 4, TS, TS - 4, C("#a5845a"));
                    var wood = C("#6b4a2a");
                    p.Line(px + 1, py + 4, px + TS - 2, py + TS - 1, wood);
                    p.Line(px + TS - 2, py + 4, px + 1, py + TS - 1, wood);
                    p.Rect(px + 1, py + 4, TS - 2, 1, wood);
                    p.Rect(px + 1, py + TS - 2, TS - 2, 1, wood);
                }
                return p.ToSprite(Vector2.zero);
            }
            if (id == Data.Training)
            {
                foreach (var c in s.Cells)
                {
                    int px = c.X * TS, py = c.Y * TS + oy;
                    p.Rect(px, py, TS, TS, C("#b89463"));
                    p.Rect(px + 3, py + 5, 4, 2, C("#a7835a"));
                }
                var wood = C("#6b4a2a");
                foreach (var c in s.Cells)
                {
                    int px = c.X * TS, py = c.Y * TS + oy;
                    if (!Has(c.X, c.Y - 1)) p.Rect(px, py, TS, 2, wood);
                    if (!Has(c.X - 1, c.Y)) p.Rect(px, py, 2, TS, wood);
                    if (!Has(c.X + 1, c.Y)) p.Rect(px + TS - 2, py, 2, TS, wood);
                    if (!Has(c.X, c.Y + 1) && !(c.X == door.X && c.Y + 1 == door.Y)) p.Rect(px, py + TS - 2, TS, 2, wood);
                }
                for (int i = 0; i < s.Cells.Count; i += 2)
                {
                    var c = s.Cells[i];
                    int x = c.X * TS + 8, y = c.Y * TS + oy + 11;
                    p.Rect(x - 1, y - 8, 2, 9, C("#5b3a1e"));
                    p.Rect(x - 4, y - 7, 8, 2, C("#d8c08a"));
                    p.Circle(x, y - 10, 2.5f, C("#e8d5a5"));
                }
            }
            else
            {
                var rc = roof[id];
                string wc = wall.TryGetValue(id, out var w) ? w : "#e6d8bb";
                const int wallH = 9;
                foreach (var c in s.Cells)
                {
                    int px = c.X * TS, py = c.Y * TS + oy;
                    bool south = !Has(c.X, c.Y + 1);
                    int roofBottom = south ? TS - wallH : TS;
                    p.Rect(px, py - 3, TS, roofBottom + 3, C(rc[0]));
                    if (south) p.Rect(px, py + roofBottom - 3, TS, 3, C(rc[1]));
                    for (int k = 0; k < 3; k++) p.Rect(px, py - 1 + k * 4, TS, 1, new Color32(255, 255, 255, 30));
                    if (!Has(c.X, c.Y - 1)) p.Rect(px, py - 3, TS, 1, new Color32(255, 255, 255, 64));
                    if (!Has(c.X - 1, c.Y)) p.Rect(px, py - 3, 1, roofBottom + 3, C(rc[1]));
                    if (!Has(c.X + 1, c.Y)) p.Rect(px + TS - 1, py - 3, 1, roofBottom + 3, C(rc[1]));
                    if (south)
                    {
                        p.Rect(px, py + TS - wallH, TS, wallH, C(wc));
                        p.Rect(px, py + TS - 1, TS, 1, new Color32(0, 0, 0, 30));
                        if (c.X == door.X && c.Y + 1 == door.Y)
                        {
                            p.Rect(px + 5, py + TS - 7, 6, 7, C("#4a2f1a"));
                            p.Dot(px + 9, py + TS - 4, C("#c99a4a"));
                        }
                        else
                        {
                            p.Rect(px + 5, py + TS - 7, 6, 4, C("#6d8fb5"));
                            p.Rect(px + 7, py + TS - 7, 1, 4, C(wc));
                        }
                    }
                }
                // 特色裝飾
                var top = s.Cells[0];
                foreach (var c in s.Cells) if (c.Y < top.Y || (c.Y == top.Y && c.X < top.X)) top = c;
                int tx = top.X * TS, ty = top.Y * TS + oy;
                if (id == Data.Guild)
                {
                    p.Rect(tx + 24, ty - 14, 1, 12, C("#5b3a1e"));
                    p.Rect(tx + 25, ty - 14, 7, 5, C("#d33c3c"));
                }
                else if (id == Data.House) p.Rect(tx + 10, ty - 7, 3, 5, C("#6b5f55"));
                else if (id == Data.Temple)
                {
                    p.Rect(tx + 7, ty - 12, 2, 9, C("#e8c35a"));
                    p.Rect(tx + 5, ty - 9, 6, 2, C("#e8c35a"));
                }
            }
            // 招牌：小圖示
            float cx = s.W * TS / 2f, cy = s.H * TS / 2f + oy - 4;
            Icon(p, id, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy));
            return p.ToSprite(Vector2.zero);
        }

        /// <summary>建築招牌上的像素小圖示（網頁版用 emoji，這裡改成畫的）</summary>
        static void Icon(Pix p, string id, int cx, int cy)
        {
            if (id == Data.Training) return;
            p.Rect(cx - 5, cy - 5, 11, 11, C("#f4ecd8"));
            p.Rect(cx - 5, cy - 5, 11, 1, C("#5b3a1e"));
            p.Rect(cx - 5, cy + 5, 11, 1, C("#5b3a1e"));
            p.Rect(cx - 5, cy - 5, 1, 11, C("#5b3a1e"));
            p.Rect(cx + 5, cy - 5, 1, 11, C("#5b3a1e"));
            var d = C("#3a2a1a");
            switch (id)
            {
                case Data.Guild: // 盾
                    p.Rect(cx - 3, cy - 3, 7, 4, C("#3e5fa8"));
                    p.Rect(cx - 2, cy + 1, 5, 2, C("#3e5fa8"));
                    p.Rect(cx - 1, cy + 3, 3, 1, C("#3e5fa8"));
                    p.Rect(cx, cy - 2, 1, 4, C("#ffd76a"));
                    break;
                case Data.Tavern: // 酒杯
                    p.Rect(cx - 3, cy - 2, 5, 6, C("#e8b04a"));
                    p.Rect(cx - 3, cy - 3, 5, 1, C("#ffffff"));
                    p.Rect(cx + 2, cy - 1, 2, 1, d);
                    p.Rect(cx + 3, cy - 1, 1, 3, d);
                    p.Rect(cx + 2, cy + 1, 2, 1, d);
                    break;
                case Data.House: // 小屋
                    p.Rect(cx - 2, cy, 5, 4, C("#bb4a3f"));
                    p.Line(cx - 3, cy, cx, cy - 3, d);
                    p.Line(cx, cy - 3, cx + 3, cy, d);
                    break;
                case Data.Inn: // 床
                    p.Rect(cx - 4, cy + 1, 9, 2, C("#7a52a3"));
                    p.Rect(cx - 4, cy - 1, 3, 2, C("#ffffff"));
                    p.Rect(cx - 4, cy + 3, 1, 1, d);
                    p.Rect(cx + 4, cy + 3, 1, 1, d);
                    break;
                case Data.Weapon: // 劍
                    p.Line(cx - 3, cy + 3, cx + 3, cy - 3, C("#8a9099"));
                    p.Rect(cx - 3, cy + 1, 3, 1, d);
                    break;
                case Data.Armor: // 胸甲
                    p.Rect(cx - 3, cy - 3, 7, 6, C("#4c7d62"));
                    p.Rect(cx - 1, cy - 3, 3, 1, C("#f4ecd8"));
                    break;
                case Data.Apothecary: // 藥瓶
                    p.Rect(cx - 1, cy - 4, 3, 2, C("#c9b46a"));
                    p.Circle(cx + 0.5f, cy + 1, 3, C("#2f8f80"));
                    break;
                case Data.Temple: // 十字
                    p.Rect(cx, cy - 4, 1, 8, C("#d4a017"));
                    p.Rect(cx - 2, cy - 2, 5, 1, C("#d4a017"));
                    break;
            }
        }

        // ── 人物 ──
        static readonly Dictionary<string, string[]> body = new Dictionary<string, string[]>
        {
            [Data.Lord] = new[] { "#c9a227", "#8a2a2a" },
            [Data.Warrior] = new[] { "#a8483a", "#6b6f78" },
            [Data.Archer] = new[] { "#3d8a4f", "#6b4a2a" },
            [Data.Mage] = new[] { "#5b4bb7", "#3a2f7a" },
            [Data.Priest] = new[] { "#ecebf4", "#c9b46a" },
            [Data.Rogue] = new[] { "#3d4352", "#2a2e38" },
        };
        static readonly string[] hair = { "#3b2a1a", "#7a4a1f", "#d9b25a", "#2a2a2a", "#a33b20", "#cfcfcf" };

        public enum Pose { Idle, Step, Swing, Down }

        /// <summary>人物的一格：寬 24、高 26，腳底在 (12, 24)，面向右</summary>
        public static Sprite Person(string cls, int hairIdx, Pose pose) => Cached($"person:{cls}:{hairIdx % hair.Length}:{pose}", () =>
        {
            var p = new Pix(24, 26);
            const int x = 12, y = 24;
            var c = body[cls];
            if (pose == Pose.Down)
            {
                p.Ellipse(x, y, 8, 2.5f, new Color32(0, 0, 0, 64));
                p.Rect(x - 6, y - 4, 9, 4, C(c[0]));
                p.Circle(x + 5, y - 2, 2.8f, C("#f1c9a5"));
                return p.ToSprite(new Vector2(0.5f, 2f / 26f));
            }
            int bob = pose == Pose.Step ? 1 : 0;
            bool swing = pose == Pose.Swing;
            p.Ellipse(x, y + 1, 5, 2, new Color32(0, 0, 0, 70));
            p.Rect(x - 3, y - 4 - bob, 2, 4, C("#3a2c20"));
            p.Rect(x + 1, y - 4 + bob - (bob > 0 ? 1 : 0), 2, 4, C("#3a2c20"));
            p.Rect(x - 5, y - 10, 2, 7, C(c[1]));
            p.Rect(x - 3.5f, y - 10, 7, 7, C(c[0]));
            p.Rect(x - 3.5f, y - 5, 7, 1, new Color32(0, 0, 0, 50));
            if (cls == Data.Priest)
            {
                p.Rect(x - 0.5f, y - 9, 1, 5, C("#d4a017"));
                p.Rect(x - 2, y - 8, 4, 1, C("#d4a017"));
            }
            p.Circle(x, y - 13, 3.4f, C("#f1c9a5"));
            string hc = cls == Data.Mage ? "#3a2f7a" : cls == Data.Rogue ? "#22262f" : hair[hairIdx % hair.Length];
            if (cls == Data.Mage)
            {
                for (int i = 0; i < 9; i++) p.Rect(x - 5 + i * 0.6f, y - 14 - i, 10 - i * 1.2f, 1, C(hc));
            }
            else if (cls == Data.Warrior)
            {
                p.Rect(x - 3.6f, y - 17, 7.2f, 3, C("#9aa0aa"));
                p.Rect(x - 0.5f, y - 19, 1, 2, C("#9aa0aa"));
            }
            else p.Rect(x - 3.4f, y - 16.6f, 6.8f, 2.6f, C(hc));
            if (cls == Data.Rogue) p.Rect(x - 3.4f, y - 12, 6.8f, 2, C("#22262f"));
            if (cls == Data.Lord)
            {
                var gold = C("#ffd76a");
                p.Rect(x - 3, y - 18, 6, 2, gold);
                p.Rect(x - 3, y - 20, 1, 2, gold);
                p.Rect(x - 0.5f, y - 20.5f, 1, 2.5f, gold);
                p.Rect(x + 2, y - 20, 1, 2, gold);
            }
            p.Dot(x + 1, y - 14, C("#222222"));
            int wx = x + 5;
            if (cls == Data.Warrior || cls == Data.Lord)
            {
                p.Line(wx, y - 6, wx + (swing ? 6 : 1), y - (swing ? 10 : 15), C("#e0e0e0"));
                if (cls == Data.Warrior) p.Rect(x - 8, y - 10, 4, 6, C("#8a6a3a"));
            }
            else if (cls == Data.Rogue) p.Line(wx, y - 6, wx + (swing ? 5 : 2), y - 9, C("#e0e0e0"));
            else if (cls == Data.Archer)
            {
                var bow = C("#8a5a2b");
                for (int a = -6; a <= 6; a++)
                {
                    float ang = a * 0.2f;
                    p.Dot(Mathf.RoundToInt(wx - 2 + Mathf.Cos(ang) * 5), Mathf.RoundToInt(y - 9 + Mathf.Sin(ang) * 5), bow);
                }
                if (swing) p.Line(wx - 2, y - 9, wx + 6, y - 9, C("#e0e0e0"));
            }
            else
            {
                p.Line(wx, y - 1, wx, y - 17, C("#8a5a2b"));
                p.Circle(wx, y - 18, swing ? 2.8f : 2, C(cls == Data.Mage ? (swing ? "#ff9de6" : "#9fd3ff") : "#ffe9a8"));
            }
            return p.ToSprite(new Vector2(0.5f, 2f / 26f));
        });

        // ── 魔物 ──
        static readonly string[] monColor = { "#6aa63f", "#8a6a3f", "#7a7f88", "#7c4fa0", "#b23a3a", "#4a2a6a" };

        /// <summary>佔位魔物：依強度換顏色、長角；首領比較大。腳底在底部中央</summary>
        public static Sprite MonsterBlob(int rank, bool boss, bool squash) => Cached($"mon:{Mathf.Min(monColor.Length - 1, (rank - 1) / 3)}:{boss}:{squash}", () =>
        {
            int tier = Mathf.Min(monColor.Length - 1, (rank - 1) / 3);
            float k = boss ? 1.7f : 1;
            int size = boss ? 40 : 24;
            var p = new Pix(size, size);
            float x = size / 2f, y = size - 2;
            float wob = squash ? 0.6f : -0.6f;
            p.Ellipse(x, y + 1, 7 * k, 2.4f * k, new Color32(0, 0, 0, 70));
            p.Ellipse(x, y - 6 * k + wob, 7 * k, (6.5f - wob * 0.5f) * k, C(monColor[tier]));
            p.Ellipse(x - 2 * k, y - 9 * k, 3 * k, 2 * k, new Color32(255, 255, 255, 38));
            if (tier >= 1 || boss)
            {
                var horn = C("#e8e0c8");
                p.Line(x - 5 * k, y - 10 * k, x - 3.5f * k, y - 16 * k, horn);
                p.Line(x + 5 * k, y - 10 * k, x + 3.5f * k, y - 16 * k, horn);
            }
            p.Rect(x - 4 * k, y - 8 * k, 3 * k, 3 * k, C("#ffffff"));
            p.Rect(x + 1 * k, y - 8 * k, 3 * k, 3 * k, C("#ffffff"));
            var eye = tier >= 3 || boss ? C("#ff3b3b") : C("#111111");
            p.Rect(x - 3 * k, y - 7 * k, 1.5f * k, 1.5f * k, eye);
            p.Rect(x + 2 * k, y - 7 * k, 1.5f * k, 1.5f * k, eye);
            if (boss) p.Rect(x - 4, y - 19 * k * 0.9f, 8, 2, C("#ffd76a"));
            return p.ToSprite(new Vector2(0.5f, 2f / size));
        });
    }
}
