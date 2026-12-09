// 把模擬狀態畫成 Unity 物件：地面、道路、建築、人物、魔物、血條、擺放預覽、日夜。只讀狀態，不改任何東西。
// 每個場景放在世界座標的不同位置（城鎮、三個練怪區、每支遠征隊的地城），切換場景只是移動鏡頭。
// 座標：模擬用像素（一格 16、y 往下）；Unity 用「格」（一格 1 單位、y 往上）。
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using UnityEngine;

namespace BorderLord.App
{
    /// <summary>名字、飄字這類要疊在畫面上的文字（由介面層畫，字的大小不隨縮放改變）</summary>
    public struct WorldLabel
    {
        public Vector3 Pos;
        public string Text;
        public Color Color;
        public int Size;
        public float Alpha;
    }

    public sealed class WorldView
    {
        const float TS = World.TileSize;
        const int OrderGround = 0, OrderRoad = 1, OrderObject = 10, OrderNight = 25, OrderGhost = 26, OrderBar = 30;

        readonly Transform root;
        readonly Dictionary<string, GameObject> grounds = new Dictionary<string, GameObject>();
        readonly Dictionary<string, SpriteRenderer> nights = new Dictionary<string, SpriteRenderer>();
        readonly Dictionary<int, SpriteRenderer> buildingViews = new Dictionary<int, SpriteRenderer>();
        readonly Dictionary<int, UnitView> unitViews = new Dictionary<int, UnitView>();
        readonly Dictionary<int, UnitView> monsterViews = new Dictionary<int, UnitView>();
        readonly List<SpriteRenderer> roadPool = new List<SpriteRenderer>();
        readonly List<SpriteRenderer> ghostPool = new List<SpriteRenderer>();
        string roadSig = "";
        public readonly List<WorldLabel> Labels = new List<WorldLabel>();

        sealed class UnitView
        {
            public GameObject Go;
            public SpriteRenderer Body, BarBg, BarFill;
            public float LastX, LastY;
            public int Face = 1;
        }

        public WorldView()
        {
            root = new GameObject("World").transform;
            Ground(Sim.Town);
            // 城鎮出口的路牌
            foreach (var at in SignTiles().Values)
            {
                var sr = NewSprite("sign", root, ArtLib.Sign(), OrderObject);
                sr.transform.position = new Vector3(at.X + 0.5f, -(at.Y + 0.75f), 0);
            }
        }

        // ── 座標 ──
        public static Vector2 Offset(string scene)
        {
            if (scene == Sim.Town) return Vector2.zero;
            if (Sim.IsField(scene)) return new Vector2(60 + 60 * System.Array.IndexOf(Data.FieldList, Sim.FieldOf(scene)), 0);
            int id = int.Parse(scene.Substring(8));
            return new Vector2(300 + id % 40 * 30, 0);
        }
        public static Vector3 ToWorld(string scene, double x, double y)
        {
            var o = Offset(scene);
            return new Vector3(o.x + (float)(x / TS), o.y - (float)(y / TS), 0);
        }
        /// <summary>世界座標 → 場景裡的格子</summary>
        public static Tile ToTile(string scene, Vector3 w)
        {
            var o = Offset(scene);
            return new Tile(Mathf.FloorToInt(w.x - o.x), Mathf.FloorToInt(o.y - w.y));
        }
        /// <summary>世界座標 → 模擬的像素座標</summary>
        public static Vector2 ToCore(string scene, Vector3 w)
        {
            var o = Offset(scene);
            return new Vector2((w.x - o.x) * TS, (o.y - w.y) * TS);
        }
        /// <summary>場景的範圍（世界座標）：左上角與大小</summary>
        public static Rect Bounds(string scene)
        {
            var (w, h) = Sim.SceneSize(scene);
            var o = Offset(scene);
            return new Rect(o.x, o.y - h, w, h);
        }

        /// <summary>城鎮出口路牌所在的格子（給點擊判斷用）</summary>
        public static Dictionary<string, Tile> SignTiles() => new Dictionary<string, Tile>
        {
            // 放在地圖最外圈，城牆擴建之後也不會被圍進城裡
            ["gate"] = new Tile(16, 21),
            ["east"] = new Tile(28, 10),
            ["north"] = new Tile(12, 0),
            ["south"] = new Tile(7, 21),
            ["west"] = new Tile(1, 11),
        };

        // ── 物件工具 ──
        static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        void Ground(string scene)
        {
            if (grounds.ContainsKey(scene)) return;
            Sprite sp;
            if (scene == Sim.Town) sp = ArtLib.TownGround(townExpand);
            else if (Sim.IsField(scene)) sp = ArtLib.FieldGround(Sim.FieldOf(scene));
            else return;
            AddGround(scene, sp);
        }

        void AddGround(string scene, Sprite sp)
        {
            var sr = NewSprite("ground " + scene, root, sp, OrderGround);
            var o = Offset(scene);
            sr.transform.position = new Vector3(o.x, o.y, 0);
            grounds[scene] = sr.gameObject;
            // 夜晚的色調（地城沒有日夜）
            if (!Sim.IsDungeon(scene))
            {
                var night = NewSprite("night " + scene, sr.transform, ArtLib.White, OrderNight);
                var (w, h) = Sim.SceneSize(scene);
                night.transform.localPosition = new Vector3(0, -h, 0);
                night.transform.localScale = new Vector3(w, h, 1);
                night.color = new Color(0, 0, 0, 0);
                nights[scene] = night;
            }
        }

        /// <summary>日夜：0 是白天，0.45 是深夜。一天從早上 6 點開始（1 秒 = 1 小時）：18～21 點漸暗、5～7 點漸亮</summary>
        public static float Darkness(double time)
        {
            double h = (Guild.DayStartHour + time * 24 / Sim.DaySeconds) % 24;
            const float max = 0.45f;
            if (h >= 21 || h < 5) return max;
            if (h >= 18) return (float)(max * (h - 18) / 3);
            if (h < 7) return (float)(max * (7 - h) / 2);
            return 0;
        }

        // ── 每一格畫面 ──
        public sealed class Opts
        {
            /// <summary>主畫面的場景（名字標籤只畫這個場景）</summary>
            public string Scene;
            public int Selected = -1;
            public int SelectedBuilding = -1;
            public string GhostId;
            public Tile Ghost;
            public bool GhostOk;
            public bool RoadMode;
            public Tile? Hover;
        }

        /// <summary>目前畫的城鎮地面是擴建幾次的版本</summary>
        int townExpand;

        public void Render(Game g, Live live, Opts o)
        {
            Labels.Clear();
            // 城牆擴建了：換一張地面
            if (g.Expand != townExpand)
            {
                townExpand = g.Expand;
                if (grounds.TryGetValue(Sim.Town, out var old))
                {
                    Object.Destroy(old);
                    grounds.Remove(Sim.Town);
                }
                Ground(Sim.Town);
            }
            float t = (float)live.Clock;

            // 地面：練怪區（開放的）與正在打的地城
            foreach (var f in Data.FieldList) if (g.Fame >= Data.Fields[f].Fame || live.Units.Any(u => u.Scene == Sim.FieldScene(f))) Ground(Sim.FieldScene(f));
            var fighting = new HashSet<string>(g.Expeditions.Where(e => e.Phase == Phase.Fight).Select(e => Sim.DungeonScene(e)));
            foreach (var e in g.Expeditions.Where(x => x.Phase == Phase.Fight))
            {
                var key = Sim.DungeonScene(e);
                if (!grounds.ContainsKey(key)) AddGround(key, ArtLib.DungeonGround(e.Dungeon));
            }
            foreach (var key in grounds.Keys.Where(k => Sim.IsDungeon(k) && !fighting.Contains(k)).ToList())
            {
                Object.Destroy(grounds[key]);
                grounds.Remove(key);
            }
            float dark = Darkness(g.Time);
            foreach (var n in nights.Values) n.color = new Color(12 / 255f, 18 / 255f, 48 / 255f, dark);

            RenderRoads(g);
            RenderBuildings(g, o);
            RenderUnits(g, live, o, t);
            RenderMonsters(live, o, t);
            RenderGhost(g, o);

            // 路牌與入口的文字
            if (o.Scene == Sim.Town)
            {
                if (g.Talk != null) Labels.Add(new WorldLabel { Pos = new Vector3(g.Talk.X + 1, -(g.Talk.Y + 1.5f), 0), Text = "市集用地（談判中）", Color = new Color(0.9f, 0.8f, 1), Size = 20, Alpha = 1 });
                foreach (var a in g.Applications)
                {
                    if (a.Uid != 0) continue;
                    var sh = World.ShapeOf(a.Building);
                    Labels.Add(new WorldLabel { Pos = new Vector3(a.X + sh.W / 2f, -(a.Y + sh.H / 2f) + 0.2f, 0), Text = (a.Status == Town.Conditional ? "待你決定：" : "申請中：") + Data.Buildings[a.Building].Name, Color = new Color(1, 0.9f, 0.6f), Size = 20, Alpha = 1 });
                }
                foreach (var kv in SignTiles())
                {
                    string text = kv.Key == "gate" ? "往地城" : SignText(g, kv.Key);
                    Labels.Add(new WorldLabel { Pos = new Vector3(kv.Value.X + 0.5f, -(kv.Value.Y - 0.2f), 0), Text = text, Color = new Color(1, 0.95f, 0.8f), Size = 22, Alpha = 1 });
                }
            }
            else if (Sim.IsField(o.Scene))
            {
                var ent = World.FieldEntrance(Sim.FieldOf(o.Scene));
                Labels.Add(new WorldLabel { Pos = ToWorld(o.Scene, ent.X * TS + 8, ent.Y * TS - 6), Text = "回城鎮", Color = new Color(1, 0.95f, 0.8f), Size = 22, Alpha = 1 });
            }

            // 飄字
            foreach (var f in live.Fx)
            {
                if (f.Scene != o.Scene) continue;
                ColorUtility.TryParseHtmlString(f.Color, out var c);
                Labels.Add(new WorldLabel { Pos = ToWorld(f.Scene, f.X, f.Y - f.T * 14), Text = Txt.Clean(f.Text), Color = c, Size = 26, Alpha = Mathf.Max(0, 1 - (float)f.T / 1.2f) });
            }
        }

        static string SignText(Game g, string exit)
        {
            foreach (var f in Data.FieldList)
                if (Data.Fields[f].Exit == exit) return Data.Fields[f].Name + (g.Fame < Data.Fields[f].Fame ? $"（聲望 {Data.Fields[f].Fame}）" : "");
            return "";
        }

        void RenderRoads(Game g)
        {
            string sig = string.Join(",", g.Roads);
            if (sig == roadSig) return;
            roadSig = sig;
            int i = 0;
            foreach (int r in g.Roads)
            {
                if (i >= roadPool.Count) roadPool.Add(NewSprite("road", root, null, OrderRoad));
                var sr = roadPool[i++];
                int x = r % World.TownW, y = r / World.TownW;
                sr.sprite = ArtLib.Road((int)(Pix.Hash(r, 3) * 97));
                sr.transform.position = new Vector3(x, -y, 0);
                sr.gameObject.SetActive(true);
            }
            for (; i < roadPool.Count; i++) roadPool[i].gameObject.SetActive(false);
        }

        void RenderBuildings(Game g, Opts o)
        {
            var alive = new HashSet<int>();
            foreach (var b in g.Buildings)
            {
                alive.Add(b.Uid);
                if (!buildingViews.TryGetValue(b.Uid, out var sr))
                {
                    sr = NewSprite("building " + b.Id, root, null, OrderObject);
                    buildingViews[b.Uid] = sr;
                }
                var s = World.ShapeOf(b.Id);
                var bottomLeft = new Vector3(b.X, -(b.Y + s.H), 0);
                bool fresh = b.Building > 0 && b.Lv == 1;
                var shared = fresh && !ArtLib.HasUser($"buildings/{b.Id}_build") ? ArtLib.SharedConstruction() : null;
                if (shared != null)
                {
                    sr.sprite = shared;
                    var size = shared.bounds.size;
                    sr.transform.localScale = new Vector3(s.W / size.x, s.H / size.y, 1);
                }
                else
                {
                    sr.sprite = ArtLib.Building(b);
                    sr.transform.localScale = Vector3.one;
                }
                sr.transform.position = bottomLeft;
                sr.color = b.Uid == o.SelectedBuilding ? new Color(1, 0.95f, 0.75f) : Color.white;

                if (o.Scene != Sim.Town) continue;
                if (b.Id == Data.Guild)
                {
                    int queue = g.Jobs.Count;
                    string text = !Guild.IsOpen(g) ? "打烊中" : queue > 0 ? $"櫃台排隊 {queue}" : null;
                    // 哈爾德、灰袍旅人不是城裡的單位：有支線可接時標在公會門口
                    var visitors = new[] { "哈爾德", "灰袍旅人" }.Where(n => SideQuests.HasOffer(g, n)).ToList();
                    if (visitors.Count > 0) text = $"！{string.Join("、", visitors)}在門口等你" + (text != null ? "・" + text : "");
                    if (text != null) Labels.Add(new WorldLabel { Pos = new Vector3(b.X + s.W / 2f, -b.Y + 1.2f, 0), Text = text, Color = new Color(1, 0.93f, 0.75f), Size = 20, Alpha = 1 });
                }
                var owner = Merchants.Of(g, b.Owner);
                if (owner != null) Labels.Add(new WorldLabel { Pos = new Vector3(b.X + s.W / 2f, -b.Y + 0.9f, 0), Text = (SideQuests.HasOffer(g, owner.Name) ? "！" : "") + $"{owner.Name}的{Data.Buildings[b.Id].Name}", Color = new Color(0.86f, 0.8f, 1), Size = 18, Alpha = 1 });
                if (b.Id == Data.Manor) Labels.Add(new WorldLabel { Pos = new Vector3(b.X + s.W / 2f, -b.Y + 1.6f, 0), Text = (SideQuests.HasOffer(g, Town.LordName) ? "！" : "") + "領主宅邸", Color = new Color(0.86f, 0.78f, 1), Size = 20, Alpha = 1 });
                // 施工天數、等級、商店狀態
                var top = new Vector3(b.X + s.W / 2f, -b.Y + 0.4f, 0);
                if (b.Building > 0) Labels.Add(new WorldLabel { Pos = new Vector3(b.X + s.W / 2f, -(b.Y + s.H) - 0.1f, 0), Text = $"施工 {b.Building} 天", Color = new Color(1, 0.97f, 0.84f), Size = 20, Alpha = 1 });
                if (b.Id == Data.Weapon || b.Id == Data.Armor || b.Id == Data.Apothecary)
                {
                    if (fresh) continue;
                    if (g.Crafting.TryGetValue(b.Id, out var c)) Labels.Add(new WorldLabel { Pos = top, Text = "生產中：" + Economy.ItemName(c.Item), Color = new Color(0.85f, 0.94f, 1), Size = 20, Alpha = 1 });
                    else if (b.Id == Data.Apothecary ? Data.ItemList.All(i => Data.Recipes[i].Shop != b.Id || Economy.StockOf(g, i) == 0) : !g.Goods.Any(x => x.Shop == b.Id)) Labels.Add(new WorldLabel { Pos = top, Text = "缺貨", Color = new Color(1, 0.62f, 0.54f), Size = 20, Alpha = 1 });
                }
            }
            foreach (var uid in buildingViews.Keys.Where(k => !alive.Contains(k)).ToList())
            {
                Object.Destroy(buildingViews[uid].gameObject);
                buildingViews.Remove(uid);
            }
        }

        UnitView NewUnitView(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var v = new UnitView { Go = go };
            v.Body = go.AddComponent<SpriteRenderer>();
            v.Body.sortingOrder = OrderObject;
            v.BarBg = NewSprite("bar", go.transform, ArtLib.White, OrderBar);
            v.BarFill = NewSprite("fill", go.transform, ArtLib.White, OrderBar + 1);
            v.BarBg.color = new Color(0, 0, 0, 0.65f);
            return v;
        }

        static void SetBar(UnitView v, float ratio, Color color, float width, float yOffset, bool show)
        {
            v.BarBg.gameObject.SetActive(show);
            v.BarFill.gameObject.SetActive(show);
            if (!show) return;
            ratio = Mathf.Clamp01(ratio);
            v.BarBg.transform.localPosition = new Vector3(-width / 2 - 0.03f, yOffset - 0.03f, 0);
            v.BarBg.transform.localScale = new Vector3(width + 0.06f, 0.18f, 1);
            v.BarFill.transform.localPosition = new Vector3(-width / 2, yOffset, 0);
            v.BarFill.transform.localScale = new Vector3(width * ratio, 0.12f, 1);
            v.BarFill.color = ratio < 0.35f ? new Color(0.9f, 0.33f, 0.24f) : color;
        }

        /// <summary>冒險者的自製圖：有變化版（warrior-2_idle……）就依 id 分配</summary>
        static string UnitArtBase(string cls, int id)
        {
            var bases = new List<string>();
            if (ArtLib.HasUser($"units/{cls}_idle")) bases.Add(cls);
            for (int i = 2; i < 10; i++)
            {
                if (!ArtLib.HasUser($"units/{cls}-{i}_idle")) break;
                bases.Add($"{cls}-{i}");
            }
            return bases.Count == 0 ? null : bases[id % bases.Count];
        }

        /// <summary>自製動畫：依狀態挑動作與畫面；沒有圖就回傳 null</summary>
        static Sprite AnimFrame(string prefix, float t, int seed, bool moving, float swingAge, bool downed, out bool lying)
        {
            lying = false;
            var idle = ArtLib.UserFrames(prefix + "_idle");
            if (idle == null) return null;
            if (downed)
            {
                var down = ArtLib.UserFrames(prefix + "_down");
                if (down != null) return down[0];
                lying = true;
                return idle[0];
            }
            var attack = ArtLib.UserFrames(prefix + "_attack");
            if (attack != null && swingAge < 0.3f) return attack[Mathf.Min(attack.Length - 1, (int)(swingAge / 0.3f * attack.Length))];
            var walk = ArtLib.UserFrames(prefix + "_walk");
            if (walk != null && moving) return walk[(int)(t * 8 + seed) % walk.Length];
            return idle[(int)(t * 2 + seed) % idle.Length];
        }

        void RenderUnits(Game g, Live live, Opts o, float t)
        {
            var alive = new HashSet<int>();
            foreach (var u in live.Units)
            {
                if (u.Goal.Type == Goal.Inside) continue;
                alive.Add(u.Id);
                if (!unitViews.TryGetValue(u.Id, out var v)) unitViews[u.Id] = v = NewUnitView("unit " + u.Id);
                v.Go.SetActive(true);
                var pos = ToWorld(u.Scene, u.X, u.Y);
                v.Go.transform.position = pos;
                bool inDungeon = Sim.IsDungeon(u.Scene);
                bool downed = inDungeon && u.Downed;
                float swingAge = t - (float)u.Swing;
                bool moving = u.Path.Count > 0 || ((u.Goal.Type == Goal.HuntT || u.Goal.Type == Goal.FightT) && swingAge > 0.3f);
                var artBase = UnitArtBase(u.Cls, u.Id);
                Sprite sp = null;
                bool lying = false;
                if (artBase != null) sp = AnimFrame("units/" + artBase, t, u.Id, moving, swingAge, downed, out lying);
                if (sp == null)
                {
                    var pose = downed ? Pose.Down : swingAge < 0.18f ? Pose.Swing : moving && (int)(t * 8 + u.Id) % 2 == 1 ? Pose.Step : Pose.Idle;
                    sp = ArtLib.Person(u.Cls, u.Id, pose);
                }
                v.Body.sprite = sp;
                v.Body.flipX = u.Face < 0;
                v.Body.transform.localRotation = lying ? Quaternion.Euler(0, 0, 90) : Quaternion.identity;
                v.Body.color = u.Visitor ? new Color(1, 1, 1, 0.85f) : u.Id == o.Selected ? new Color(1, 0.95f, 0.7f) : Color.white;

                Adventurer a = u.Visitor ? g.Visitors.FirstOrDefault(x => x.Id == u.Id) : G.Member(g, u.Id);
                bool showBar = a != null && (a.Hp < G.MaxHp(a) || u.Scene != Sim.Town);
                SetBar(v, a == null ? 0 : (float)(a.Hp / G.MaxHp(a)), new Color(0.37f, 0.82f, 0.44f), 0.9f, -0.25f, showBar);
                if (a != null && u.Scene == o.Scene)
                {
                    string name = a.Id == G.MasterId ? "公會長" : a.Name;
                    string text = u.Visitor ? "？" + name : u.Downed && !inDungeon ? "（倒下）" + name : name;
                    if (!u.Visitor && SideQuests.HasOffer(g, a.Name)) text = "！" + text;
                    var color = u.Visitor ? new Color(1, 0.84f, 0.42f) : a.Id == G.MasterId ? new Color(1, 0.88f, 0.54f) : Color.white;
                    Labels.Add(new WorldLabel { Pos = pos + new Vector3(0, 1.55f, 0), Text = text, Color = color, Size = 22, Alpha = 1 });
                }
            }
            foreach (var id in unitViews.Keys.Where(k => !alive.Contains(k)).ToList())
            {
                Object.Destroy(unitViews[id].Go);
                unitViews.Remove(id);
            }
        }

        void RenderMonsters(Live live, Opts o, float t)
        {
            var alive = new HashSet<int>();
            foreach (var m in live.Monsters)
            {
                alive.Add(m.Id);
                if (!monsterViews.TryGetValue(m.Id, out var v))
                {
                    monsterViews[m.Id] = v = NewUnitView("monster " + m.Name);
                    v.LastX = (float)m.X;
                    v.LastY = (float)m.Y;
                    v.Face = -1;
                }
                var pos = ToWorld(m.Scene, m.X, m.Y);
                float dx = (float)m.X - v.LastX;
                bool moving = Mathf.Abs(dx) + Mathf.Abs((float)m.Y - v.LastY) > 0.05f;
                if (Mathf.Abs(dx) > 0.05f) v.Face = dx > 0 ? 1 : -1;
                v.LastX = (float)m.X;
                v.LastY = (float)m.Y;
                float swingAge = t - (float)m.Swing;
                // 攻擊時往前撲一下
                float lunge = swingAge < 0.15f ? 0.12f : 0;
                v.Go.transform.position = pos + new Vector3(0, lunge, 0);
                Sprite sp = null;
                string slug = null;
                if (Data.MonsterSlug.TryGetValue(m.Name, out slug)) sp = AnimFrame("monsters/" + slug, t, m.Id, moving, swingAge, false, out _);
                if (sp == null) sp = ArtLib.Monster(slug, m.Rank, m.Boss, (int)(t * 3 + m.Id) % 2);
                v.Body.sprite = sp;
                v.Body.flipX = v.Face < 0;
                SetBar(v, (float)(m.Hp / m.MaxHp), new Color(0.9f, 0.64f, 0.24f), m.Boss ? 1.4f : 0.9f, -0.25f, true);
                if (m.Scene == o.Scene)
                    Labels.Add(new WorldLabel { Pos = pos + new Vector3(0, m.Boss ? 2.6f : 1.4f, 0), Text = m.Name, Color = m.Boss ? new Color(1, 0.62f, 0.54f) : new Color(1, 0.79f, 0.74f), Size = 20, Alpha = 1 });
            }
            foreach (var id in monsterViews.Keys.Where(k => !alive.Contains(k)).ToList())
            {
                Object.Destroy(monsterViews[id].Go);
                monsterViews.Remove(id);
            }
        }

        void RenderGhost(Game g, Opts o)
        {
            var quads = new List<(Tile t, Color c, float size)>();
            if (o.GhostId != null)
            {
                var (cells, door) = World.PlacedCells(o.GhostId, o.Ghost.X, o.Ghost.Y);
                var c = o.GhostOk ? new Color(0.35f, 0.86f, 0.47f, 0.5f) : new Color(0.94f, 0.31f, 0.27f, 0.5f);
                foreach (var cell in cells) quads.Add((cell, c, 0.94f));
                quads.Add((door, new Color(1, 1, 1, 0.75f), 0.4f));
            }
            if (o.RoadMode && o.Hover.HasValue) quads.Add((o.Hover.Value, new Color(1, 0.84f, 0.42f, 0.5f), 0.94f));
            // 市集用地：談判中是紫色，公會的是綠色
            if (g.Talk != null)
                for (int y = 0; y < g.Talk.H; y++)
                    for (int x = 0; x < g.Talk.W; x++) quads.Add((new Tile(g.Talk.X + x, g.Talk.Y + y), new Color(0.7f, 0.45f, 1, 0.3f), 0.9f));
            if (g.Plots.Count > 0)
            {
                var occ = World.Occupancy(g.Buildings);
                foreach (var p in g.Plots)
                    for (int y = 0; y < 3; y++)
                        for (int x = 0; x < 2; x++)
                        {
                            var tile = new Tile(p.X + x, p.Y + y);
                            if (occ[World.TileIndex(tile.X, tile.Y)] == 0) quads.Add((tile, new Color(0.45f, 0.9f, 0.5f, 0.22f), 0.9f));
                        }
            }
            // 申請中的新建築：先用黃色標出位置
            foreach (var a in g.Applications)
            {
                if (a.Uid != 0) continue;
                var (cells, _) = World.PlacedCells(a.Building, a.X, a.Y);
                foreach (var cell in cells) quads.Add((cell, new Color(1, 0.82f, 0.35f, 0.35f), 0.9f));
            }
            for (int i = 0; i < quads.Count; i++)
            {
                if (i >= ghostPool.Count) ghostPool.Add(NewSprite("ghost", root, ArtLib.White, OrderGhost));
                var sr = ghostPool[i];
                var (tile, color, size) = quads[i];
                float pad = (1 - size) / 2;
                sr.transform.position = new Vector3(tile.X + pad, -(tile.Y + 1) + pad, 0);
                sr.transform.localScale = new Vector3(size, size, 1);
                sr.color = color;
                sr.gameObject.SetActive(true);
            }
            for (int i = quads.Count; i < ghostPool.Count; i++) ghostPool[i].gameObject.SetActive(false);
        }
    }
}
