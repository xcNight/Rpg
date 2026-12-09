// 即時模擬：城鎮、城外練怪區、地城戰場三種場景同時運作，以固定時間步長推進（Step）。
// 一天 DaySeconds 秒，時間到就呼叫 Day.EndDay。
// 位置、魔物、飄字等「畫面上的東西」放在 Live 裡，不存檔；會影響結果的（金錢、經驗、血量、遠征進度）直接寫進 Game。
// 座標單位和網頁版一樣：一格 World.TileSize（16）。由網頁版 sim.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class Goal
    {
        public const string Idle = "idle", Wander = "wander", Visit = "visit", Inside = "inside", ToField = "toField", ToTown = "toTown",
            HuntT = "hunt", GatherT = "gather", DepartT = "depart", Leave = "leave", FightT = "fight";
        public string Type = Idle;
        public int Uid;
        public double T;
        public Tile Door;
        public string Field;
        public int Mon;
        public int Exp;

        public static Goal Of(string type) => new Goal { Type = type };
    }

    public sealed class Unit
    {
        public int Id;
        public string Cls;
        public bool Visitor;
        /// <summary>town、field:meadow、dungeon:12……</summary>
        public string Scene;
        public double X, Y;
        public List<Tile> Path = new List<Tile>();
        public Goal Goal = Goal.Of(Goal.Idle);
        /// <summary>發呆的剩餘秒數</summary>
        public double Wait;
        public double Cd;
        /// <summary>倒下：城外會慢慢走回鎮上；地城裡躺著直到這層結束</summary>
        public bool Downed;
        /// <summary>最近一次攻擊的時間，用來畫揮擊動作</summary>
        public double Swing = -9;
        public int Face = 1;
        /// <summary>這趟在城外打倒幾隻，打夠了就回鎮上花錢</summary>
        public int Kills;
    }

    public sealed class Monster
    {
        public int Id;
        public string Scene;
        public string Name;
        public int Rank;
        public bool Boss;
        public double X, Y;
        public double Hp, MaxHp, Atk, Def;
        public int Xp, Gold;
        public double Cd;
        public double Tx, Ty;
        public List<int> HitBy = new List<int>();
        public double Swing = -9;
    }

    public sealed class Fx
    {
        public string Scene;
        public double X, Y;
        public string Text;
        /// <summary>#rrggbb</summary>
        public string Color;
        public double T;
    }

    public sealed class Banner
    {
        public string Text;
        public double T;
    }

    public sealed class Live
    {
        public List<Unit> Units = new List<Unit>();
        public List<Monster> Monsters = new List<Monster>();
        public List<Fx> Fx = new List<Fx>();
        public int NextMon = 1;
        public Dictionary<string, double> SpawnT = new Dictionary<string, double> { [Data.Meadow] = 1, [Data.Forest] = 1, [Data.Wastes] = 1 };
        public double Clock;
        /// <summary>上一步時已離開城鎮的遠征隊員：回來時從南門走進來</summary>
        public HashSet<int> WasAway = new HashSet<int>();
        /// <summary>地城裡兩層之間的休息倒數（不存檔，讀檔後就直接開打下一層）</summary>
        public Dictionary<int, double> Pause = new Dictionary<int, double>();
        /// <summary>地城戰場上方的標語，例如「第 2 層」</summary>
        public Dictionary<int, Banner> Banner = new Dictionary<int, Banner>();
        internal string TownKey;
        internal WalkGrid TownGrid;
    }

    public static class Sim
    {
        /// <summary>
        /// 一天有幾秒（1× 速度時的現實秒數）：6 分鐘。人物走路、戰鬥、等待都用現實秒數；
        /// 路程、生產、營業時間、偵察等「要花幾小時」的事用遊戲裡的小時（Guild.Hours）換算。
        /// </summary>
        public const double DaySeconds = 360;
        public const double Step = 0.1;
        /// <summary>機器人與測試跑整天時的步長（大一點比較快，結果差不多）</summary>
        public const double FastStep = 0.25;
        /// <summary>遊戲裡的 h 小時是幾秒</summary>
        public static double HoursToSeconds(double h) => h * DaySeconds / 24;
        /// <summary>現在的遊戲時間（日，含小數）</summary>
        public static double Now(Game g) => g.Day + g.Time / DaySeconds;

        /// <summary>公會抽成：地城戰利品艾格爾有多少交給公會，其餘由存活的隊員平分</summary>
        public const double GuildCut = 0.5;
        /// <summary>地城裡倒下的人在該層結束時的死亡率</summary>
        public const double DownDeath = 0.25;
        /// <summary>全滅時，沒人能把倒下的人拖回來</summary>
        public const double WipeDeath = 0.55;
        public const int MasterKoDays = 3;

        const double Walk = 56; // 單位／秒（路上）
        const double MonWalk = 16;
        const double MonChase = 34;
        const double Melee = 13;
        const double FloorPause = 2.5;
        const double FloorTimeout = 90;
        /// <summary>即時戰鬥的地城魔物倍率（依機器人模擬調整）</summary>
        public const double DungeonHp = 1.36, DungeonAtk = 1.14;
        /// <summary>城外野怪比地城弱</summary>
        const double FieldMul = 0.8;
        const int TS = World.TileSize;

        public const string Town = "town";
        public static string FieldScene(string f) => "field:" + f;
        public static string DungeonScene(Expedition e) => "dungeon:" + e.Id;
        public static string DungeonScene(int id) => "dungeon:" + id;
        public static bool IsField(string s) => s.StartsWith("field:");
        public static bool IsDungeon(string s) => s.StartsWith("dungeon:");
        public static string FieldOf(string s) => s.Substring(6);

        public static Live MakeLive(Game g) => new Live { WasAway = G.AwayIds(g) };

        // ── 小工具 ──
        struct P
        {
            public double X, Y;
            public P(double x, double y)
            {
                X = x;
                Y = y;
            }
        }
        static P Center(Tile t) => new P(t.X * TS + TS / 2.0, t.Y * TS + TS / 2.0);
        static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        static double Dist(Unit a, P b) => Dist(a.X, a.Y, b.X, b.Y);
        static double Dist(Unit a, Monster b) => Dist(a.X, a.Y, b.X, b.Y);
        static double Dist(Unit a, Unit b) => Dist(a.X, a.Y, b.X, b.Y);
        static double Dist(Monster a, Monster b) => Dist(a.X, a.Y, b.X, b.Y);

        public static (int w, int h) SceneSize(string s) =>
            s == Town ? (World.TownW, World.TownH) : IsField(s) ? (World.FieldW, World.FieldH) : (World.ArenaW, World.ArenaH);

        static Tile TileOf(string s, double x, double y)
        {
            var (w, h) = SceneSize(s);
            return new Tile(Math.Max(0, Math.Min(w - 1, (int)Math.Floor(x / TS))), Math.Max(0, Math.Min(h - 1, (int)Math.Floor(y / TS))));
        }
        static string Label(Adventurer m) => m.Id == G.MasterId ? "公會長" : m.Name;
        static Expedition ExpOf(Game g, string s) => IsDungeon(s) ? g.Expeditions.FirstOrDefault(e => DungeonScene(e) == s) : null;

        static void AddFx(Live live, string scene, double x, double y, string text, string color)
        {
            live.Fx.Add(new Fx { Scene = scene, X = x, Y = y, Text = text, Color = color });
            if (live.Fx.Count > 60) live.Fx.RemoveAt(0);
        }

        public static WalkGrid TownWalkGrid(Game g, Live live)
        {
            int h = 0;
            unchecked
            {
                foreach (var b in g.Buildings) h = h * 31 + b.Uid * 7 + b.X * 131 + b.Y * 17;
                foreach (var r in g.Roads) h = h * 31 + r;
            }
            string sig = $"{g.Buildings.Count}:{g.Roads.Count}:{h}:{g.Expand}";
            if (live.TownGrid == null || live.TownKey != sig)
            {
                live.TownKey = sig;
                live.TownGrid = World.TownGrid(g.Buildings, g.Roads, g.Expand);
            }
            return live.TownGrid;
        }
        static WalkGrid GridOf(Game g, Live live, string s)
        {
            if (s == Town) return TownWalkGrid(g, live);
            var (w, h) = SceneSize(s);
            return World.OpenGrid(w, h);
        }

        static bool WalkTo(Game g, Live live, Unit u, Tile to)
        {
            var here = TileOf(u.Scene, u.X, u.Y);
            if (here.X == to.X && here.Y == to.Y)
            {
                u.Path = new List<Tile>();
                return true;
            }
            u.Path = World.FindPath(GridOf(g, live, u.Scene), here, to);
            return u.Path.Count > 0;
        }

        static void FollowPath(Game g, Live live, Unit u, double dt, double mul = 1)
        {
            double budget = Walk * dt * mul;
            var grid = u.Scene == Town ? TownWalkGrid(g, live) : null;
            while (budget > 0 && u.Path.Count > 0)
            {
                var next = u.Path[0];
                var c = Center(next);
                // 草地走得比較慢
                double cost = grid != null ? (grid.Cost[next.Y * grid.W + next.X] != 0 ? grid.Cost[next.Y * grid.W + next.X] : World.GrassCostWalk) : 1;
                double speed = 1 / cost;
                double d = Dist(u, c);
                if (d <= budget * speed)
                {
                    u.X = c.X;
                    u.Y = c.Y;
                    budget -= d / speed;
                    u.Path.RemoveAt(0);
                }
                else
                {
                    u.Face = c.X > u.X + 0.1 ? 1 : c.X < u.X - 0.1 ? -1 : u.Face;
                    u.X += (c.X - u.X) / d * budget * speed;
                    u.Y += (c.Y - u.Y) / d * budget * speed;
                    budget = 0;
                }
            }
        }

        static void MoveToward(ref double ox, ref double oy, double tx, double ty, double step, string scene)
        {
            double d = Dist(ox, oy, tx, ty);
            if (d < 0.01) return;
            double k = Math.Min(1, step / d);
            var (w, h) = SceneSize(scene);
            ox = Math.Max(4, Math.Min(w * TS - 4, ox + (tx - ox) * k));
            oy = Math.Max(8, Math.Min(h * TS - 2, oy + (ty - oy) * k));
        }

        // ── 建築 ──
        static int Usable(Placed b) => b.Building > 0 ? b.Lv - 1 : b.Lv;
        static Placed FindBuilding(Game g, string id) => g.Buildings.FirstOrDefault(b => b.Id == id && Usable(b) > 0);
        static Placed GuildOf(Game g) => g.Buildings.First(b => b.Id == Data.Guild);

        // ── 誰該在哪裡 ──
        /// <summary>這個成員現在應該在城鎮裡（沒出征，或正要走出城門）</summary>
        public static bool BelongsInTown(Game g, int id)
        {
            if (Commerce.GuardIds(g).Contains(id)) return false; // 商隊護衛：不在鎮上
            foreach (var e in g.Expeditions)
            {
                if (!e.Party.Contains(id)) continue;
                if (e.Phase == Phase.Gather) return true;
                if (e.Phase == Phase.Depart) return !e.Left.Contains(id);
                return false;
            }
            return true;
        }

        static Unit Spawn(Live live, int id, string cls, bool visitor, string scene, P at)
        {
            var u = new Unit { Id = id, Cls = cls, Visitor = visitor, Scene = scene, X = at.X, Y = at.Y, Wait = 0.4 };
            live.Units.Add(u);
            return u;
        }

        static void Sync(Game g, Live live)
        {
            var away = G.AwayIds(g);
            var known = new HashSet<int>();
            foreach (var m in g.Members)
            {
                known.Add(m.Id);
                var u = live.Units.FirstOrDefault(x => x.Id == m.Id);
                if (u != null) u.Visitor = false;
                if (BelongsInTown(g, m.Id))
                {
                    if (u == null) Spawn(live, m.Id, m.Cls, false, Town, Center(live.WasAway.Contains(m.Id) ? World.Exits["gate"].Edge : World.DoorOf(GuildOf(g))));
                    else if (IsDungeon(u.Scene)) live.Units.Remove(u);
                }
                else
                {
                    var e = g.Expeditions.FirstOrDefault(x => x.Party.Contains(m.Id));
                    bool inFight = e != null && e.Phase == Phase.Fight;
                    if (u != null && (!inFight || u.Scene != DungeonScene(e))) live.Units.Remove(u);
                }
            }
            foreach (var v in g.Visitors)
            {
                known.Add(v.Id);
                if (!live.Units.Any(x => x.Id == v.Id)) Spawn(live, v.Id, v.Cls, true, Town, Center(World.Exits["gate"].Edge));
            }
            foreach (var u in live.Units.ToList())
            {
                if (known.Contains(u.Id)) continue;
                if (u.Scene != Town) live.Units.Remove(u);
                else if (u.Goal.Type != Goal.Leave)
                {
                    u.Goal = Goal.Of(Goal.Leave);
                    WalkTo(g, live, u, World.Exits["gate"].Edge);
                }
            }
            live.WasAway = away;
        }

        // ── 城鎮裡的決定 ──
        static string BestField(Game g, Adventurer m)
        {
            // 預警過的突襲當天，大家留在鎮上準備
            if (Raids.Bracing(g)) return null;
            // 團隊接了委託：討伐去指定的練怪區、收集去會掉那種素材的地方；地城委託就留在鎮上準備
            var q = Quests.OfTeam(g, m.Team);
            if (q != null)
            {
                if (q.Kind == Quests.Hunt && g.Fame >= Data.Fields[q.Target].Fame) return q.Target;
                if (q.Kind == Quests.DungeonKind) return null;
                if (q.Kind == Quests.Collect)
                {
                    var src = Data.FieldList.FirstOrDefault(f => g.Fame >= Data.Fields[f].Fame && Data.Fields[f].Drops.Contains(q.Target));
                    if (src != null) return src;
                }
            }
            string best = null;
            foreach (var f in Data.FieldList)
            {
                if (g.Fame < Data.Fields[f].Fame) continue;
                if (Data.FieldRank(f, g.Day) <= m.Lv + 1) best = f;
            }
            return best;
        }

        static void DecideTown(Game g, Live live, Unit u)
        {
            var m = G.Member(g, u.Id);
            if (m == null)
            {
                // 來訪者：在酒館或公會附近閒晃
                var anchor = World.DoorOf(FindBuilding(g, Data.Tavern) ?? GuildOf(g));
                WalkTo(g, live, u, new Tile(anchor.X + (int)Math.Floor(G.Rand(g) * 5) - 2, anchor.Y + (int)Math.Floor(G.Rand(g) * 2)));
                u.Goal = Goal.Of(Goal.Wander);
                u.Wait = 1 + G.Rand(g) * 2;
                return;
            }
            // 遠征隊員：集合或出發
            var e = g.Expeditions.FirstOrDefault(x => x.Party.Contains(m.Id));
            if (e != null && e.Phase == Phase.Gather)
            {
                var d = World.DoorOf(GuildOf(g));
                int i = e.Party.IndexOf(m.Id);
                WalkTo(g, live, u, new Tile(d.X - 1 + i % 3, d.Y + i / 3));
                u.Goal = new Goal { Type = Goal.GatherT, Exp = e.Id };
                return;
            }
            if (e != null && e.Phase == Phase.Depart)
            {
                WalkTo(g, live, u, World.Exits["gate"].Edge);
                u.Goal = new Goal { Type = Goal.DepartT, Exp = e.Id };
                return;
            }
            bool GoTo(Placed b)
            {
                if (b == null) return false;
                u.Goal = new Goal { Type = Goal.Visit, Uid = b.Uid };
                return WalkTo(g, live, u, World.DoorOf(b));
            }
            bool Go(string id) => GoTo(id == Data.Guild ? GuildOf(g) : PickShop(g, u, id));
            bool ToFieldFn()
            {
                var f = BestField(g, m);
                if (f == null) return false;
                u.Goal = new Goal { Type = Goal.ToField, Field = f };
                u.Kills = 0;
                return WalkTo(g, live, u, World.Exits[Data.Fields[f].Exit].Edge);
            }
            double hpRatio = m.Hp / G.MaxHp(m);
            if (u.Downed || hpRatio < 0.45)
            {
                // 旅店太貴的話，有些人寧可回公會休息
                bool inn = G.Rand(g) < Math.Min(1, Economy.Appeal(g, Data.Inn));
                if ((inn && Go(Data.Inn)) || Go(Data.Guild)) return;
            }
            if (m.Id == G.MasterId)
            {
                DecideMaster(g, live, u, ToFieldFn, Go);
                return;
            }
            // 身上有素材：比較公會與商人的收購價，賣給出價高的（商人當場收，公會要排隊）
            if (m.Bag.Values.Sum() > 0)
            {
                var bag = m.Bag.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
                int guildPays = bag.Sum(kv => Guild.PriceOf(g, kv.Key) * kv.Value);
                var buyer = g.Merchants.Where(x => Merchants.ShopsOf(g, x).Count > 0 && x.Gold > 0).OrderByDescending(x => Merchants.Offer(x, bag)).FirstOrDefault();
                if (buyer != null && Merchants.Offer(buyer, bag) > guildPays && GoTo(Merchants.ShopsOf(g, buyer).OrderBy(b => Math.Abs(World.DoorOf(b).X - u.X / TS) + Math.Abs(World.DoorOf(b).Y - u.Y / TS)).First())) return;
                if (!g.Jobs.Any(j => j.Kind == Guild.PostBuy && j.Who == m.Id) && Guild.IsOpen(g) && Go(Data.Guild)) return;
            }
            // 錢夠就去買裝備：公會的店（貨架上的實際裝備）與商人的店（一般品質的貨）都看，挑提升最多的
            foreach (var shopId in m.Weapon <= m.Armor ? new[] { Data.Weapon, Data.Armor } : new[] { Data.Armor, Data.Weapon })
            {
                var offers = GearOffers(g, m, shopId);
                if (offers.Count == 0) continue;
                var can = offers.Where(o => o.cost <= m.Gold).OrderByDescending(o => o.gain).FirstOrDefault();
                if (can.shop != null && GoTo(can.shop)) return;
                // 錢不夠：向公會借（排隊到貸款櫃台）
                var cheap = offers.OrderBy(o => o.cost).First();
                if (Guild.WantLoan(g, m, cheap.cost) && Go(Data.Guild)) return;
            }
            var options = new List<(Func<bool> fn, double w)>
            {
                (ToFieldFn, hpRatio > 0.65 ? 4 : 0),
                (() => Go(Data.Tavern), m.Gold > 0 ? 2 * Economy.Appeal(g, Data.Tavern) : 0),
                (() => Go(Data.Training), m.Gold >= Economy.TrainingCost(g, Math.Max(1, G.LevelOf(g, Data.Training))) && TrainingFree(g, live) && m.TrainedUntil <= Now(g) ? 2 : 0),
                (() => Go(Data.Temple), hpRatio < 0.9 ? 1 : 0),
                (() => Wander(g, live, u), 1),
            };
            PickWeighted(g, options);
            if (u.Goal.Type == Goal.Idle) u.Wait = 1;
        }

        /// <summary>訓練場開放給公會、而且守兵用剩的名額還有空</summary>
        static bool TrainingFree(Game g, Live live)
        {
            if (!Builders.TrainingOpen(g)) return false;
            var t = g.Buildings.FirstOrDefault(b => b.Id == Data.Training);
            if (t == null) return false;
            int inside = live.Units.Count(u => u.Goal.Uid == t.Uid && (u.Goal.Type == Goal.Inside || u.Goal.Type == Goal.Visit));
            return inside < Builders.TrainingSlots(g);
        }

        /// <summary>某種店（公會的與商人的）挑一間：便宜的、近的比較常去</summary>
        static Placed PickShop(Game g, Unit u, string id)
        {
            var list = g.Buildings.Where(b => b.Id == id && Usable(b) > 0 && (b.Owner != Data.OwnerLord || b.Id == Data.Training)).ToList();
            if (list.Count <= 1) return list.FirstOrDefault();
            var here = TileOf(Town, u.X, u.Y);
            var w = list.Select(b =>
            {
                var d = World.DoorOf(b);
                return Merchants.Appeal(g, b) / (1 + (Math.Abs(d.X - here.X) + Math.Abs(d.Y - here.Y)) / 15.0);
            }).ToList();
            double r = G.Rand(g) * w.Sum();
            for (int i = 0; i < list.Count; i++)
            {
                r -= w[i];
                if (r <= 0) return list[i];
            }
            return list[list.Count - 1];
        }

        /// <summary>這種店（武器店或防具店）裡，對這位冒險者有提升的貨：公會的店看貨架，商人的店看能進的一般品質貨</summary>
        static List<(Placed shop, int cost, double gain)> GearOffers(Game g, Adventurer m, string shopId)
        {
            var o = new List<(Placed, int, double)>();
            foreach (var b in g.Buildings.Where(x => x.Id == shopId && Usable(x) > 0))
            {
                var mer = Merchants.Of(g, b.Owner);
                if (mer != null)
                {
                    var (it, price) = Economy.MerchantOffer(m, shopId, Usable(b), mer.PriceMul);
                    if (it != null) o.Add((b, price, 1));
                }
                else if (b.Owner == Data.OwnerGuild)
                {
                    var (gear, price) = Economy.BestGoods(g, m, shopId, -1);
                    if (gear != null) o.Add((b, price, Catalog.Power(gear) - Economy.SlotPower(m, Catalog.Item(gear.Item).Kind)));
                }
            }
            return o;
        }

        static void PickWeighted(Game g, List<(Func<bool> fn, double w)> options)
        {
            double total = options.Sum(o => o.w);
            while (total > 0)
            {
                double r = G.Rand(g) * total;
                for (int i = 0; i < options.Count; i++)
                {
                    if (options[i].w == 0) continue;
                    r -= options[i].w;
                    if (r <= 0)
                    {
                        if (options[i].fn()) return;
                        total -= options[i].w;
                        options[i] = (options[i].fn, 0);
                        break;
                    }
                }
            }
        }

        static void DecideMaster(Game g, Live live, Unit u, Func<bool> toField, Func<string, bool> go)
        {
            string act = G.MasterAvailable(g) ? g.MasterAction : "rest";
            bool Stand(Placed b, double wait)
            {
                if (b == null) return false;
                WalkTo(g, live, u, World.DoorOf(b));
                u.Goal = Goal.Of(Goal.Wander);
                u.Wait = wait;
                return true;
            }
            if (act == "train" && toField()) return;
            if (act == "oversee" && Stand(g.Buildings.FirstOrDefault(b => b.Building > 0), 3)) return;
            if (act == "patrol")
            {
                var shops = g.Buildings.Where(b => b.Id == Data.Tavern || b.Id == Data.Inn || b.Id == Data.Weapon || b.Id == Data.Armor || b.Id == Data.Apothecary).ToList();
                if (shops.Count > 0 && Stand(shops[(int)Math.Floor(G.Rand(g) * shops.Count)], 2)) return;
            }
            if (act == "recruit" && Stand(FindBuilding(g, Data.Tavern), 4)) return;
            if (go(Data.Guild)) return;
            Wander(g, live, u);
        }

        static bool Wander(Game g, Live live, Unit u)
        {
            for (int i = 0; i < 6; i++)
            {
                var (bx0, by0, bx1, by1) = World.Bounds(g.Expand);
                var t = new Tile(bx0 + (int)Math.Floor(G.Rand(g) * (bx1 - bx0 + 1)), by0 + (int)Math.Floor(G.Rand(g) * (by1 - by0 + 1)));
                var grid = TownWalkGrid(g, live);
                if (!World.InTown(t.X, t.Y, g.Expand) || grid.Cost[t.Y * grid.W + t.X] == 0) continue;
                if (WalkTo(g, live, u, t))
                {
                    u.Goal = Goal.Of(Goal.Wander);
                    u.Wait = 0.5 + G.Rand(g) * 1.5;
                    return true;
                }
            }
            return false;
        }

        // ── 進入建築：真正花錢、補血、練功的地方 ──
        static readonly Dictionary<string, double> InsideTime = new Dictionary<string, double>
        {
            [Data.Tavern] = 3, [Data.Inn] = 5, [Data.Weapon] = 2, [Data.Armor] = 2, [Data.Training] = 6, [Data.Temple] = 4, [Data.Guild] = 4,
        };

        static void Enter(Game g, Live live, Unit u, Adventurer m, Placed b)
        {
            int lv = Usable(b);
            var door = World.DoorOf(b);
            if (lv <= 0)
            {
                u.Goal = Goal.Of(Goal.Idle);
                return;
            }
            // 訓練場一待就是半天（受訓），其他建築照 InsideTime
            double stay = b.Id == Data.Training ? HoursToSeconds(Builders.TrainHours) : InsideTime.TryGetValue(b.Id, out var it) ? it : 3;
            u.Goal = new Goal { Type = Goal.Inside, Uid = b.Uid, T = stay, Door = door };
            var at = Center(door);
            double patrol = G.MasterAvailable(g) && g.MasterAction == "patrol" ? 1.5 : 1;
            if (b.Owner == Data.OwnerGuild && b.Id != Data.Guild && m.Id != G.MasterId) Books.Customer(g, b.Id);
            void Income(int amount)
            {
                g.Gold += amount;
                g.Ledger.Shop += amount;
                Books.Sale(g, b.Id, amount);
                g.Stats.Income += amount;
                AddFx(live, Town, at.X, at.Y - 18, $"+{amount}💰", "#f0c674");
            }
            void Spend(int amount)
            {
                int pay = Math.Min(m.Gold, amount);
                if (pay <= 0) return;
                m.Gold -= pay;
                Income(M.Round(pay * patrol));
            }
            if (m.Id == G.MasterId)
            {
                if (b.Id == Data.Guild) m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * 0.05);
                return;
            }
            var mer = Merchants.Of(g, b.Owner);
            if (mer != null)
            {
                EnterMerchant(g, live, m, b, mer, lv, at);
                return;
            }
            switch (b.Id)
            {
                case Data.Tavern:
                    Spend(Economy.TavernCost(g, lv));
                    break;
                case Data.Inn:
                    m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * (0.15 + 0.1 * lv));
                    Spend(Economy.InnCost(g, lv));
                    break;
                case Data.Weapon:
                case Data.Armor:
                {
                    var (gear, price) = Economy.BestGoods(g, m, b.Id, m.Gold);
                    if (gear != null)
                    {
                        g.Goods.Remove(gear);
                        m.Gold -= price;
                        m.Equip(gear);
                        Income(price);
                        G.AddLog(g, $"🛒 {m.Name}買了{(gear.Q > 0 ? Catalog.Quality(gear.Q).Name + "品質的" : "")}「{Catalog.NameOf(gear)}」（{G.Money(price)}）。");
                    }
                    break;
                }
                case Data.Training:
                {
                    // 領主的訓練場：訓練費交給領主（付不起就白跑一趟）
                    int fee = Economy.TrainingCost(g, lv);
                    if (m.Gold < fee || !Builders.TrainingOpen(g)) break;
                    m.Gold -= fee;
                    // 受訓半天：拿一點經驗；受訓結束後一天半，打怪的經驗 +30%
                    GiveXp(g, live, Town, m, 4 * lv * Builders.TrainingMul(g), at.X, at.Y);
                    m.TrainedUntil = Now(g) + Builders.TrainHours / 24 + Builders.TrainedDays;
                    break;
                }
                case Data.Guild:
                    m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * 0.05);
                    Guild.QueueSell(g, m);
                    break;
            }
        }

        /// <summary>商人的店：錢進商人口袋；也收購素材</summary>
        static void EnterMerchant(Game g, Live live, Adventurer m, Placed b, Merchant mer, int lv, P at)
        {
            void Pay(int amount)
            {
                int pay = Math.Min(m.Gold, amount);
                if (pay <= 0) return;
                m.Gold -= pay;
                Merchants.Earn(g, mer, pay);
                AddFx(live, Town, at.X, at.Y - 18, $"-{pay}", "#c8b8ff");
            }
            // 賣素材
            if (m.Bag.Values.Sum() > 0)
            {
                var bag = m.Bag.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
                int offer = Math.Min(Merchants.Offer(mer, bag), Math.Max(0, mer.Gold));
                if (offer > 0)
                {
                    mer.Gold -= offer;
                    m.Gold += offer;
                    m.Bag.Clear();
                }
            }
            switch (b.Id)
            {
                case Data.Tavern:
                    Pay((int)Math.Round(2 * lv * Data.K * mer.PriceMul));
                    break;
                case Data.Inn:
                    m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * (0.15 + 0.1 * lv));
                    Pay((int)Math.Round(3 * lv * Data.K * mer.PriceMul));
                    break;
                case Data.Weapon:
                case Data.Armor:
                {
                    var (it, p) = Economy.MerchantOffer(m, b.Id, lv, mer.PriceMul);
                    if (it != null && m.Gold >= p)
                    {
                        Pay(p);
                        // 瑪格的傳家錘找回來之後，她的店也打得出好東西（工匠能力 4），傳奇稱號「霜溪之牙」只在這裡出現
                        bool master = mer.Name == "瑪格" && SideQuests.Status(g, "gerda_hammer") == SideQuests.Done;
                        var gear = master ? Catalog.Forge(g, it.Id, b.Id, lv, craftsman: 4, maker: mer.Name) : Catalog.Forge(g, it.Id, b.Id, lv, quality: 0, maker: mer.Name);
                        m.Equip(gear);
                        G.AddLog(g, $"🛒 {m.Name}在{mer.Name}的店買了「{Catalog.NameOf(gear)}」。");
                    }
                    break;
                }
                case Data.Apothecary:
                    break;
            }
        }

        /// <summary>經驗倍率：裝備的經驗技能，加上訓練場受訓期間 +30%</summary>
        public static double XpMul(Game g, Adventurer m) => (1 + m.SkillSum("xp")) * (m.TrainedUntil > Now(g) ? 1 + Builders.TrainedBonus(g) : 1);

        static void GiveXp(Game g, Live live, string scene, Adventurer m, double amount, double x, double y)
        {
            int ups = G.GainXp(m, amount * XpMul(g, m));
            if (ups > 0)
            {
                AddFx(live, scene, x, y - 24, "LEVEL UP!", "#8fd3ff");
                G.AddLog(g, $"⬆️ {Label(m)}升到 {m.Lv} 級。");
            }
        }

        static bool StepTownUnit(Game g, Live live, Unit u, double dt)
        {
            var m = G.Member(g, u.Id);
            if (u.Goal.Type == Goal.Inside)
            {
                u.Goal.T -= dt;
                if (u.Goal.T <= 0)
                {
                    var c = Center(u.Goal.Door);
                    u.X = c.X;
                    u.Y = c.Y;
                    u.Goal = Goal.Of(Goal.Idle);
                    u.Wait = 0.3;
                    if (m != null && m.Hp >= G.MaxHp(m) * 0.6) u.Downed = false;
                }
                return true;
            }
            // 突襲：在鎮上的成員（冒險者、公會兵、公會長）迎戰
            if (m != null && !u.Downed && Raids.Fights(g, m) && m.Hp > G.MaxHp(m) * 0.3 && u.Goal.Type != Goal.GatherT && u.Goal.Type != Goal.DepartT
                && live.Monsters.Any(x => x.Scene == Town))
            {
                u.Path = new List<Tile>();
                if (u.Goal.Type != Goal.HuntT || !live.Monsters.Any(x => x.Id == u.Goal.Mon))
                {
                    var foe = live.Monsters.Where(x => x.Scene == Town).OrderBy(x => Dist(u, x)).First();
                    u.Goal = new Goal { Type = Goal.HuntT, Mon = foe.Id };
                }
                Fight(g, live, u, m, dt);
                return true;
            }
            if (u.Goal.Type == Goal.HuntT && u.Scene == Town) u.Goal = Goal.Of(Goal.Idle);
            // 編進遠征隊的人，手上的事立刻放下
            if (m != null && G.BusyIds(g).Contains(m.Id) && u.Goal.Type != Goal.GatherT && u.Goal.Type != Goal.DepartT)
            {
                u.Goal = Goal.Of(Goal.Idle);
                u.Path = new List<Tile>();
                u.Wait = 0;
            }
            if (u.Path.Count > 0)
            {
                FollowPath(g, live, u, dt, u.Downed ? 0.5 : 1);
                return true;
            }
            var here = TileOf(Town, u.X, u.Y);
            bool At(Tile t) => here.X == t.X && here.Y == t.Y;
            switch (u.Goal.Type)
            {
                case Goal.Leave:
                    if (!At(World.Exits["gate"].Edge))
                    {
                        WalkTo(g, live, u, World.Exits["gate"].Edge);
                        return true;
                    }
                    return false;
                case Goal.DepartT:
                {
                    int expId = u.Goal.Exp;
                    var e = g.Expeditions.FirstOrDefault(x => x.Id == expId);
                    if (e != null && At(World.Exits["gate"].Edge))
                    {
                        if (!e.Left.Contains(u.Id)) e.Left.Add(u.Id);
                        return false;
                    }
                    u.Goal = Goal.Of(Goal.Idle);
                    return true;
                }
                case Goal.ToField:
                {
                    string f = u.Goal.Field;
                    if (At(World.Exits[Data.Fields[f].Exit].Edge))
                    {
                        var c = Center(World.FieldEntrance(f));
                        u.Scene = FieldScene(f);
                        u.X = c.X;
                        u.Y = c.Y;
                        u.Goal = Goal.Of(Goal.Idle);
                        u.Wait = 0.2;
                    }
                    else u.Goal = Goal.Of(Goal.Idle);
                    return true;
                }
                case Goal.Visit:
                {
                    int uid = u.Goal.Uid;
                    var b = g.Buildings.FirstOrDefault(x => x.Uid == uid);
                    if (m != null && b != null && At(World.DoorOf(b))) Enter(g, live, u, m, b);
                    else u.Goal = Goal.Of(Goal.Idle);
                    return true;
                }
                case Goal.GatherT:
                    return true; // 在門口等，由 StepExpedition 決定何時出發
            }
            if (u.Wait > 0)
            {
                u.Wait -= dt;
                return true;
            }
            DecideTown(g, live, u);
            return true;
        }

        // ── 練怪區 ──
        public static int MaxFieldMonsters(int day) => Math.Min(7, 3 + day / 30);

        static void SpawnFieldMonster(Game g, Live live, string f)
        {
            int rank = Data.FieldRank(f, g.Day);
            int d = 0;
            for (int i = 0; i < Data.Dungeons.Length; i++) if (Data.Dungeons[i].Rank <= rank) d = i;
            var names = Data.Dungeons[d].Monsters;
            string name = names[(int)Math.Floor(G.Rand(g) * names.Length)];
            // 離入口遠一點的地方
            var ent = Center(World.FieldEntrance(f));
            double x = 0, y = 0;
            for (int i = 0; i < 8; i++)
            {
                x = (2 + G.Rand(g) * (World.FieldW - 4)) * TS;
                y = (2 + G.Rand(g) * (World.FieldH - 4)) * TS;
                if (Dist(x, y, ent.X, ent.Y) > 120) break;
            }
            live.Monsters.Add(MakeMonster(live, FieldScene(f), name, rank, false, x, y, FieldMul, FieldMul, true));
        }

        static Monster MakeMonster(Live live, string scene, string name, int rank, bool boss, double x, double y, double hpMul, double atkMul, bool field)
        {
            var s = Data.Monster(rank, name, boss);
            return new Monster
            {
                Id = live.NextMon++,
                Scene = scene,
                Name = name,
                Rank = rank,
                Boss = boss,
                X = x,
                Y = y,
                Hp = M.Round(s.Hp * hpMul),
                MaxHp = M.Round(s.Hp * hpMul),
                Atk = s.Atk * atkMul,
                Def = s.Def,
                Xp = M.Round(s.Xp * (field ? 0.7 : 1)),
                Gold = M.Round(s.Gold * (field ? 0.6 : 1)),
                Cd = 1,
                Tx = x,
                Ty = y,
            };
        }

        static bool StepFieldUnit(Game g, Live live, Unit u, double dt)
        {
            var m = G.Member(g, u.Id);
            if (m == null) return false;
            string f = FieldOf(u.Scene);
            var ent = World.FieldEntrance(f);
            void GoHome()
            {
                if (u.Goal.Type == Goal.ToTown) return;
                u.Goal = Goal.Of(Goal.ToTown);
                WalkTo(g, live, u, ent);
            }
            if (u.Goal.Type == Goal.ToTown)
            {
                if (u.Path.Count > 0)
                {
                    FollowPath(g, live, u, dt, u.Downed ? 0.5 : 1);
                    return true;
                }
                var c = Center(World.Exits[Data.Fields[f].Exit].Edge);
                u.Scene = Town;
                u.X = c.X;
                u.Y = c.Y;
                u.Goal = Goal.Of(Goal.Idle);
                u.Wait = 0.2;
                return true;
            }
            if (u.Downed || G.BusyIds(g).Contains(m.Id) || m.Hp < G.MaxHp(m) * 0.35 || u.Kills >= 4)
            {
                GoHome();
                return true;
            }
            var mons = live.Monsters.Where(x => x.Scene == u.Scene).ToList();
            if (mons.Count == 0)
            {
                // 沒怪就晃一晃，等太久就回去
                if (u.Path.Count > 0) FollowPath(g, live, u, dt);
                else if (u.Wait > 0) u.Wait -= dt;
                else if (G.Rand(g) < 0.25) GoHome();
                else
                {
                    WalkTo(g, live, u, new Tile(2 + (int)Math.Floor(G.Rand(g) * (World.FieldW - 4)), 2 + (int)Math.Floor(G.Rand(g) * (World.FieldH - 4))));
                    u.Wait = 1.5;
                }
                return true;
            }
            if (u.Goal.Type != Goal.HuntT || !mons.Any(x => x.Id == u.Goal.Mon))
            {
                var target = mons.OrderBy(x => Dist(u, x)).First();
                u.Goal = new Goal { Type = Goal.HuntT, Mon = target.Id };
            }
            u.Path = new List<Tile>();
            Fight(g, live, u, m, dt);
            return true;
        }

        // ── 共用的即時戰鬥 ──
        static double Range(string cls) => cls == Data.Archer ? 50 : cls == Data.Mage ? 38 : cls == Data.Priest ? 32 : Melee;

        /// <summary>一位冒險者這一步的戰鬥：追目標、出手、補血、喝藥</summary>
        static void Fight(Game g, Live live, Unit u, Adventurer m, double dt)
        {
            u.Cd -= dt;
            var foes = live.Monsters.Where(x => x.Scene == u.Scene).ToList();
            if (foes.Count == 0) return;
            Monster target = u.Goal.Type == Goal.HuntT ? foes.FirstOrDefault(x => x.Id == u.Goal.Mon) : null;
            if (target == null) target = foes.Aggregate((a, b) => Dist(u, a) <= Dist(u, b) ? a : b);
            var e = ExpOf(g, u.Scene);
            // 地城裡危急時喝藥水
            if (e != null && m.Hp < G.MaxHp(m) * 0.3 && PotionCount(e, m.Id) > 0 && u.Cd <= 0)
            {
                // 上級藥水先喝
                bool hi = e.HiPotions.TryGetValue(m.Id, out var hn) && hn > 0;
                if (hi) e.HiPotions[m.Id]--;
                else e.Potions[m.Id]--;
                string item = hi ? Data.HiPotion : Data.Potion;
                m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * Economy.HealFrac(item));
                AddFx(live, u.Scene, u.X, u.Y - 22, hi ? "喝上級藥水" : "喝藥水", "#7fd99a");
                u.Cd = 0.8;
                return;
            }
            // 牧師：附近有人傷重就先補
            if (m.Cls == Data.Priest && u.Cd <= 0)
            {
                Unit worstU = null;
                Adventurer worstA = null;
                foreach (var o in live.Units)
                {
                    if (o.Scene != u.Scene || o.Downed) continue;
                    var a = G.Member(g, o.Id);
                    if (a == null || a.Hp >= G.MaxHp(a) * 0.6 || Dist(o, u) > 70) continue;
                    if (worstA == null || a.Hp / G.MaxHp(a) < worstA.Hp / G.MaxHp(worstA))
                    {
                        worstU = o;
                        worstA = a;
                    }
                }
                if (worstA != null)
                {
                    int heal = M.Round(12 + G.Atk(m) * 1.6);
                    worstA.Hp = Math.Min(G.MaxHp(worstA), worstA.Hp + heal);
                    AddFx(live, u.Scene, worstU.X, worstU.Y - 16, $"+{heal}", "#7fd99a");
                    u.Cd = Cooldown(m);
                    u.Swing = live.Clock;
                    return;
                }
            }
            u.Face = target.X >= u.X ? 1 : -1;
            double d = Dist(u, target);
            if (d > Range(m.Cls))
            {
                MoveToward(ref u.X, ref u.Y, target.X, target.Y, Walk * dt, u.Scene);
                return;
            }
            if (u.Cd > 0) return;
            u.Cd = Cooldown(m);
            u.Swing = live.Clock;
            bool lordNear = m.Id != G.MasterId && live.Units.Any(x => x.Id == G.MasterId && x.Scene == u.Scene && !x.Downed && Dist(x, u) < 90);
            double power = G.Atk(m) * (lordNear || m.Id == G.MasterId ? 1.1 : 1);
            var targets = m.Cls == Data.Mage ? foes.Where(x => Dist(x, target) < 28).ToList() : new List<Monster> { target };
            foreach (var t in targets)
            {
                int dmg = Damage(power, t.Def, m.Cls == Data.Mage ? 0.6 : 1, G.Rand(g));
                t.Hp -= dmg;
                if (!t.HitBy.Contains(m.Id)) t.HitBy.Add(m.Id);
                AddFx(live, u.Scene, t.X + (G.Rand(g) - 0.5) * 6, t.Y - 12, dmg.ToString(), "#ffffff");
                if (t.Hp <= 0) KillMonster(g, live, t, u, m);
            }
        }

        static int PotionCount(Expedition e, int id) => (e.Potions.TryGetValue(id, out var v) ? v : 0) + (e.HiPotions != null && e.HiPotions.TryGetValue(id, out var h) ? h : 0);

        static double Cooldown(Adventurer m) => Math.Max(0.5, 1.25 - (Data.Classes[m.Cls].Spd + m.Gears().Sum(x => x.Spd) + m.SkillSum("spd")) * 0.05);

        static int Damage(double attack, double defense, double mul, double r) => Math.Max(1, M.Round(attack * mul * (0.85 + r * 0.3) - defense * 0.5));

        static void KillMonster(Game g, Live live, Monster mon, Unit killer, Adventurer km)
        {
            live.Monsters.Remove(mon);
            g.Stats.Kills++;
            var e = ExpOf(g, mon.Scene);
            if (e != null)
            {
                // 地城：艾格爾進隊伍的戰利品，經驗全隊都有
                bool rogue = e.Party.Any(id => G.Member(g, id)?.Cls == Data.Rogue && !e.Dead.Contains(id));
                e.Gold += mon.Gold * (rogue ? 1.25 : 1);
                e.Kills++;
                foreach (int id in e.Party)
                {
                    var a = G.Member(g, id);
                    var uu = live.Units.FirstOrDefault(x => x.Id == id && x.Scene == mon.Scene);
                    if (a != null && uu != null) GiveXp(g, live, mon.Scene, a, mon.Xp, uu.X, uu.Y);
                }
                if (mon.Boss) e.Lines.Add($"{Label(km)}給了{mon.Name}最後一擊！");
                AddFx(live, mon.Scene, mon.X, mon.Y - 12, $"+{M.Round(mon.Gold)}💰", "#f0c674");
                // 素材：一般魔物有機率掉，首領多掉兩份
                var table = Data.Dungeons[e.Dungeon].Drops;
                var got = new Dictionary<string, int>();
                var drop = Economy.RollDrop(g, table, mon.Boss ? 1 : Economy.DungeonDrop * (1 + (km?.SkillSum("drop") ?? 0)));
                if (drop != null) G.Give(got, drop, 1);
                if (mon.Boss)
                {
                    G.Give(got, table[(int)Math.Floor(G.Rand(g) * table.Length)], 1);
                    // 第三個地城起，首領必掉魔晶
                    if (e.Dungeon >= 2) G.Give(got, Data.Crystal, 1);
                    else G.Give(got, table[(int)Math.Floor(G.Rand(g) * table.Length)], 1);
                }
                // 魔物素材（物件目錄標了這個地城的）：另外擲，不會擠掉基本素材；首領一定掉一份首領素材
                var monMat = Economy.RollMonsterMat(g, e.Dungeon, mon.Boss, mon.Boss ? 1 : Economy.MonsterMatDrop * (1 + (km?.SkillSum("drop") ?? 0)));
                if (monMat != null) G.Give(got, monMat, 1);
                G.Give(e.Items, got);
                if (got.Count > 0) AddFx(live, mon.Scene, mon.X, mon.Y - 24, Economy.BagText(got), "#d8f0ff");
                return;
            }
            if (mon.Scene == Town)
            {
                // 突襲：艾格爾與素材歸出手的人，擊倒數算進團隊的貢獻
                var r = g.Raid;
                if (r != null)
                {
                    r.Killed++;
                    int key = km != null && !km.Soldier && km.Id != G.MasterId ? km.Team : 0;
                    r.Contrib[key] = (r.Contrib.TryGetValue(key, out var c0) ? c0 : 0) + 1;
                }
                if (km != null) km.Gold += mon.Gold;
                foreach (var x in mon.HitBy.Select(id => G.Member(g, id)).Where(x => x != null)) GiveXp(g, live, Town, x, mon.Xp, mon.X, mon.Y);
                var table = Data.Dungeons[Math.Min(Data.Dungeons.Length - 1, Math.Max(0, (mon.Rank - 1) / 3))].Drops;
                var td = Economy.RollDrop(g, table, Economy.FieldDrop);
                if (td != null)
                {
                    if (km == null || km.Id == G.MasterId || km.Soldier) G.Give(g.Items, td, 1);
                    else G.Give(km.Bag, td, 1);
                }
                AddFx(live, Town, mon.X, mon.Y - 12, $"+{mon.Gold}💰", "#f0c674");
                return;
            }
            // 城外：一半歸公會，一半由出手的人平分
            killer.Kills++;
            var helpers = mon.HitBy.Select(id => G.Member(g, id)).Where(x => x != null).ToList();
            var share = helpers.Where(x => x.Id != G.MasterId).ToList();
            int cut = M.Round(mon.Gold * (share.Count > 0 ? 0.5 : 1));
            g.Gold += cut;
            g.Ledger.Hunt += cut;
            g.Stats.Income += cut;
            int each = share.Count > 0 ? (mon.Gold - cut) / share.Count : 0;
            foreach (var x in share) x.Gold += each;
            foreach (var x in helpers) GiveXp(g, live, mon.Scene, x, mon.Xp, mon.X, mon.Y);
            AddFx(live, mon.Scene, mon.X, mon.Y - 12, $"+{cut}💰", "#f0c674");
            string f = FieldOf(mon.Scene);
            // 素材是出手的人的，帶回鎮上賣給公會（公會長打到的直接進倉庫）
            var fd = Economy.RollDrop(g, Data.Fields[f].Drops, Economy.FieldDrop * (1 + (km?.SkillSum("drop") ?? 0)));
            if (fd != null)
            {
                if (km == null || km.Id == G.MasterId || km.Soldier) G.Give(g.Items, fd, 1);
                else G.Give(km.Bag, fd, 1);
                AddFx(live, mon.Scene, mon.X, mon.Y - 24, "+" + Data.Mats[fd].Icon, "#d8f0ff");
            }
            Quests.OnFieldKill(g, f, km);
            SideQuests.OnFieldKill(g, f);
        }

        static void StepMonsters(Game g, Live live, double dt)
        {
            foreach (var f in Data.FieldList)
            {
                live.SpawnT[f] -= dt;
                if (live.SpawnT[f] <= 0)
                {
                    // 大約每 0.6～1.2 小時（遊戲時間）冒出一隻
                    live.SpawnT[f] = HoursToSeconds(0.6 + G.Rand(g) * 0.6);
                    if (live.Monsters.Count(x => x.Scene == FieldScene(f)) < MaxFieldMonsters(g.Day)) SpawnFieldMonster(g, live, f);
                }
            }
            foreach (var mon in live.Monsters.ToList())
            {
                mon.Cd -= dt;
                bool inDungeon = IsDungeon(mon.Scene);
                bool inTown = mon.Scene == Town;
                // 找目標：地城裡全場都看得到，戰士與公會長比較會被盯上；城外只追附近的
                Unit target = null;
                double best = inDungeon ? double.PositiveInfinity : inTown ? 70 : 60;
                foreach (var u in live.Units)
                {
                    if (u.Scene != mon.Scene || u.Downed || u.Goal.Type == Goal.ToTown) continue;
                    double d = Dist(u, mon);
                    if (inDungeon && (u.Cls == Data.Warrior || u.Cls == Data.Master)) d *= 0.6;
                    if (d < best)
                    {
                        best = d;
                        target = u;
                    }
                }
                if (target == null && inTown)
                {
                    // 衝向公會：到了門口就搶錢逃走
                    var door = Center(World.DoorOf(GuildOf(g)));
                    if (Dist(mon.X, mon.Y, door.X, door.Y) < TS)
                    {
                        live.Monsters.Remove(mon);
                        int steal = Math.Min(g.Gold, 10 * mon.Rank * Data.K / (g.Buildings.Any(x => x.Id == Data.Depot && x.Building == 0) ? 2 : 1));
                        g.Gold -= steal;
                        if (g.Raid != null) g.Raid.Reached++;
                        AddFx(live, Town, mon.X, mon.Y - 20, $"-{steal}💰", "#ff8a80");
                        G.AddLog(g, $"💥 {mon.Name}衝進公會，搶走了 {G.Money(steal)}！");
                    }
                    else MoveToward(ref mon.X, ref mon.Y, door.X, door.Y, MonWalk * 1.4 * dt, mon.Scene);
                    continue;
                }
                if (target == null)
                {
                    if (inDungeon) continue;
                    if (Dist(mon.X, mon.Y, mon.Tx, mon.Ty) < 2)
                    {
                        if (G.Rand(g) < dt * 0.4)
                        {
                            mon.Tx = Math.Max(TS, Math.Min((World.FieldW - 1) * TS, mon.X + (G.Rand(g) - 0.5) * 120));
                            mon.Ty = Math.Max(TS, Math.Min((World.FieldH - 1) * TS, mon.Y + (G.Rand(g) - 0.5) * 80));
                        }
                    }
                    else MoveToward(ref mon.X, ref mon.Y, mon.Tx, mon.Ty, MonWalk * dt, mon.Scene);
                    continue;
                }
                if (Dist(target, mon) > Melee)
                {
                    MoveToward(ref mon.X, ref mon.Y, target.X, target.Y, MonChase * dt, mon.Scene);
                    continue;
                }
                if (mon.Cd > 0) continue;
                mon.Cd = mon.Boss ? 1.5 : 1.3;
                mon.Swing = live.Clock;
                var m = G.Member(g, target.Id);
                if (m == null) continue;
                if (m.Cls == Data.Rogue && G.Rand(g) < 0.25)
                {
                    AddFx(live, mon.Scene, target.X, target.Y - 14, "閃避", "#ffffff");
                    continue;
                }
                int dmg = Damage(mon.Atk, G.Def(m), 1, G.Rand(g));
                m.Hp -= dmg;
                AddFx(live, mon.Scene, target.X, target.Y - 14, $"-{dmg}", "#ff8a80");
                if (m.Hp > 0) continue;
                target.Downed = true;
                target.Path = new List<Tile>();
                if (inDungeon)
                {
                    m.Hp = 0;
                    var e = ExpOf(g, mon.Scene);
                    if (e != null && !e.Ko.Contains(m.Id)) e.Ko.Add(m.Id);
                    e?.Lines.Add($"{mon.Name}擊倒了{Label(m)}！");
                    AddFx(live, mon.Scene, target.X, target.Y - 24, "倒下！", "#ff8a80");
                }
                else
                {
                    m.Hp = 1;
                    target.Goal = Goal.Of(Goal.Idle);
                    AddFx(live, mon.Scene, target.X, target.Y - 24, "倒下了！", "#ff8a80");
                    G.AddLog(g, inTown ? $"💫 {Label(m)}在鎮上被{mon.Name}打倒，退下來養傷。" : $"💫 {Label(m)}在{Data.Fields[FieldOf(mon.Scene)].Name}被{mon.Name}打倒，撤回鎮上養傷。");
                }
            }
        }

        /// <summary>同一個場景裡互相推開一點，不要疊在一起（城鎮裡不推，免得被擠出路外）</summary>
        static void Separate(Live live)
        {
            // 每個身體：場景、是否固定、讀寫位置的方法
            var bodies = new List<(string scene, bool fixd, Unit u, Monster m)>();
            foreach (var u in live.Units) if (u.Scene != Town && u.Goal.Type != Goal.ToTown) bodies.Add((u.Scene, u.Downed, u, null));
            foreach (var m in live.Monsters) bodies.Add((m.Scene, false, null, m));
            double X(int i) => bodies[i].u != null ? bodies[i].u.X : bodies[i].m.X;
            double Y(int i) => bodies[i].u != null ? bodies[i].u.Y : bodies[i].m.Y;
            void Move(int i, double dx, double dy)
            {
                if (bodies[i].u != null)
                {
                    bodies[i].u.X += dx;
                    bodies[i].u.Y += dy;
                }
                else
                {
                    bodies[i].m.X += dx;
                    bodies[i].m.Y += dy;
                }
            }
            for (int i = 0; i < bodies.Count; i++)
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    if (bodies[i].scene != bodies[j].scene) continue;
                    double d = Dist(X(i), Y(i), X(j), Y(j));
                    if (d >= 9 || d == 0) continue;
                    double push = (9 - d) / 2;
                    double nx = (X(j) - X(i)) / d, ny = (Y(j) - Y(i)) / d;
                    if (!bodies[i].fixd) Move(i, -nx * push, -ny * push);
                    if (!bodies[j].fixd) Move(j, nx * push, ny * push);
                }
        }

        // ── 遠征 ──
        /// <summary>單程的路程：Travel 是遊戲裡的小時</summary>
        public static double TravelSeconds(Expedition e) => HoursToSeconds(Data.Dungeons[e.Dungeon].Travel);

        static void StepExpedition(Game g, Live live, Expedition e, double dt)
        {
            e.T += dt;
            // 名冊上已經不在的人（解雇、陣亡）從隊伍拿掉
            e.Party = e.Party.Where(id => G.Member(g, id) != null).ToList();
            if (e.Party.Count == 0 && e.Phase != Phase.Back)
            {
                g.Expeditions.Remove(e);
                return;
            }
            string scene = DungeonScene(e);
            var d = Data.Dungeons[e.Dungeon];
            switch (e.Phase)
            {
                case Phase.Gather:
                {
                    var door = Center(World.DoorOf(GuildOf(g)));
                    bool ready = e.Party.All(id =>
                    {
                        var u = live.Units.FirstOrDefault(x => x.Id == id);
                        return u != null && u.Scene == Town && u.Goal.Type == Goal.GatherT && u.Path.Count == 0 && Dist(u, door) < 40;
                    });
                    if (ready && e.T > 1)
                    {
                        Actions.Provision(g, e);
                        e.Phase = Phase.Depart;
                        e.T = 0;
                        e.Lines.Add($"隊伍（{string.Join("、", e.Party.Select(id => Label(G.Member(g, id))))}）從公會出發，前往{d.Name}。");
                        G.AddLog(g, $"⚔️ 隊伍從公會出發，前往{d.Name}。");
                        foreach (var u in live.Units) if (e.Party.Contains(u.Id)) u.Goal = Goal.Of(Goal.Idle);
                    }
                    return;
                }
                case Phase.Depart:
                    if (e.Party.All(id => e.Left.Contains(id)) || e.T > 60)
                    {
                        e.Phase = Phase.Out;
                        e.T = 0;
                    }
                    return;
                case Phase.Out:
                    if (e.T >= TravelSeconds(e))
                    {
                        e.Phase = Phase.Fight;
                        e.T = 0;
                        e.Floor = 1;
                        StartFloor(g, live, e);
                    }
                    return;
                case Phase.Back:
                    if (e.T >= TravelSeconds(e)) Finish(g, live, e);
                    return;
            }

            // ── 戰鬥中 ──
            if (live.Pause.TryGetValue(e.Id, out var p))
            {
                if (p - dt > 0) live.Pause[e.Id] = p - dt;
                else
                {
                    live.Pause.Remove(e.Id);
                    StartFloor(g, live, e);
                }
                return;
            }
            // 讀檔後戰場不見了：重開這一層
            if (!live.Units.Any(u => u.Scene == scene))
            {
                StartFloor(g, live, e);
                return;
            }
            var party = live.Units.Where(u => u.Scene == scene).ToList();
            foreach (var u in party)
            {
                var m = G.Member(g, u.Id);
                if (m != null && !u.Downed) Fight(g, live, u, m, dt);
            }
            bool foesLeft = live.Monsters.Any(m => m.Scene == scene);
            if (!foesLeft) EndFloor(g, live, e, false);
            else if (party.All(u => u.Downed)) EndFloor(g, live, e, true);
            else if (e.T > FloorTimeout)
            {
                e.Lines.Add("戰鬥陷入僵局，隊伍撤退了。");
                e.Result = "retreat";
                ToBack(g, live, e);
            }
        }

        static void StartFloor(Game g, Live live, Expedition e)
        {
            string scene = DungeonScene(e);
            var d = Data.Dungeons[e.Dungeon];
            live.Monsters.RemoveAll(m => m.Scene == scene);
            e.T = 0;
            // 隊員就位（倒下後撐過來的人站起來，帶一點血）；帶了乾糧的人，每層開打前吃一點回血
            int fed = 0;
            for (int i = 0; i < e.Party.Count; i++)
            {
                int id = e.Party[i];
                var m = G.Member(g, id);
                if (m == null) continue;
                if (m.Hp <= 0) m.Hp = Math.Max(1, M.Round(G.MaxHp(m) * 0.15));
                if (e.Rations != null && e.Rations.Contains(id) && m.Hp < G.MaxHp(m))
                {
                    m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * Economy.HealFrac(Data.Ration));
                    fed++;
                }
                var u = live.Units.FirstOrDefault(x => x.Id == id);
                if (u != null && u.Scene != scene)
                {
                    live.Units.Remove(u);
                    u = null;
                }
                var pos = new P((2 + i % 2) * TS, (3 + i * 1.3) * TS);
                if (u == null) u = Spawn(live, id, m.Cls, false, scene, pos);
                u.X = pos.X;
                u.Y = pos.Y;
                u.Downed = false;
                u.Goal = Goal.Of(Goal.FightT);
                u.Path = new List<Tile>();
                u.Cd = 0.5 + i * 0.1;
            }
            if (fed > 0) e.Lines.Add($"🍞 {fed} 人吃了乾糧，恢復了一點體力。");
            bool boss = e.Floor == d.Floors;
            var names = new List<(string name, bool boss)>();
            if (boss)
            {
                names.Add((d.Boss, true));
                int n = 1 + (int)Math.Floor(G.Rand(g) * 2);
                for (int i = 0; i < n; i++) names.Add((d.Monsters[(int)Math.Floor(G.Rand(g) * d.Monsters.Length)], false));
            }
            else
            {
                int n = 2 + (int)Math.Floor(G.Rand(g) * 3);
                for (int i = 0; i < n; i++) names.Add((d.Monsters[(int)Math.Floor(G.Rand(g) * d.Monsters.Length)], false));
            }
            for (int i = 0; i < names.Count; i++)
            {
                double x = (World.ArenaW - 3 - i % 2 - (names[i].boss ? 0.5 : 0)) * TS;
                double y = (2.5 + i * 1.6) * TS;
                live.Monsters.Add(MakeMonster(live, scene, names[i].name, d.Rank, names[i].boss, x, y, DungeonHp, DungeonAtk, false));
            }
            // 依出現順序統計數量（和網頁版的 Map 一樣保留順序）
            var order = new List<string>();
            var count = new Dictionary<string, int>();
            foreach (var n in names)
            {
                if (!count.ContainsKey(n.name)) order.Add(n.name);
                count[n.name] = G.Get(count, n.name) + 1;
            }
            e.Lines.Add($"── 第 {e.Floor} 層：{string.Join("、", order.Select(n => count[n] > 1 ? $"{n} ×{count[n]}" : n))}");
            live.Banner[e.Id] = new Banner { Text = boss ? $"第 {e.Floor} 層・首領 {d.Boss}" : $"第 {e.Floor} 層" };
        }

        static void EndFloor(Game g, Live live, Expedition e, bool wiped)
        {
            string scene = DungeonScene(e);
            var d = Data.Dungeons[e.Dungeon];
            int temple = G.LevelOf(g, Data.Temple);
            double DeathChance(double b) => Math.Max(0.05, b - 0.07 * temple);
            var units = live.Units.Where(u => u.Scene == scene).ToList();
            void Kill(Adventurer m, string text)
            {
                e.Dead.Add(m.Id);
                e.Lines.Add(text);
                g.Dead.Add(new DeadRecord { Name = m.Name, Cls = m.Cls, Lv = m.Lv, Day = g.Day, Where = d.Name });
                g.Members.Remove(m);
                Guild.LeaveTeam(g, m.Id);
                Guild.WriteOff(g, m);
                live.Units.RemoveAll(x => x.Id == m.Id);
                G.AddLog(g, $"💀 {m.Name}在{d.Name}陣亡了。");
            }
            if (wiped)
            {
                e.Lines.Add("全隊倒下了！");
                foreach (var u in units)
                {
                    var m = G.Member(g, u.Id);
                    if (m == null) continue;
                    if (m.Id != G.MasterId && G.Rand(g) < DeathChance(WipeDeath)) Kill(m, $"💀 {m.Name}沒能回來。");
                    else m.Hp = 1;
                }
                e.Lines.Add("倖存者扛著同伴狼狽撤回，丟下了一半的戰利品。");
                e.Gold /= 2;
                e.Result = "wiped";
                ToBack(g, live, e);
                return;
            }
            e.Lines.Add($"勝利（{M.Round(e.T)} 秒）。");
            e.FloorsCleared = e.Floor;
            // 每打完一層撿到一份素材，有盜賊時兩份
            bool rogue = e.Party.Any(id => G.Member(g, id)?.Cls == Data.Rogue);
            for (int i = 0; i < (rogue ? 2 : 1); i++)
            {
                var drop = Economy.RollDrop(g, Data.Dungeons[e.Dungeon].Drops, 1);
                if (drop != null) G.Give(e.Items, drop, 1);
            }
            bool priestUp = units.Any(u => u.Cls == Data.Priest && !u.Downed);
            foreach (var u in units)
            {
                if (!u.Downed) continue;
                var m = G.Member(g, u.Id);
                if (m == null) continue;
                if (m.Id != G.MasterId && G.Rand(g) < DeathChance(DownDeath - (priestUp ? 0.15 : 0))) Kill(m, $"💀 {m.Name}倒下後再也沒有起來。");
                else
                {
                    m.Hp = 1;
                    e.Lines.Add($"{Label(m)}重傷，勉強撐住。");
                }
            }
            if (e.Floor == d.Floors)
            {
                e.Lines.Add($"🏆 打倒了{d.Boss}，攻破{d.Name}！");
                e.Result = "cleared";
                ToBack(g, live, e);
                return;
            }
            // 撤退判斷：有人重傷（又沒藥）或全隊血量不到四成
            var alive = e.Party.Select(id => G.Member(g, id)).Where(x => x != null).ToList();
            double ratio = alive.Count == 0 ? 0 : alive.Sum(x => Math.Max(0, x.Hp)) / alive.Sum(x => (double)G.MaxHp(x));
            bool critical = alive.Any(x => x.Hp / G.MaxHp(x) < 0.2 && PotionCount(e, x.Id) == 0);
            if (alive.Count == 0 || ratio < 0.4 || critical)
            {
                e.Lines.Add("隊伍判斷無法再深入，帶著戰利品撤退。");
                e.Result = "retreat";
                ToBack(g, live, e);
                return;
            }
            e.Floor++;
            live.Pause[e.Id] = FloorPause;
            live.Banner[e.Id] = new Banner { Text = "前進下一層……" };
        }

        static void ToBack(Game g, Live live, Expedition e)
        {
            string scene = DungeonScene(e);
            live.Units.RemoveAll(u => u.Scene == scene);
            live.Monsters.RemoveAll(m => m.Scene == scene);
            live.Pause.Remove(e.Id);
            live.Banner.Remove(e.Id);
            e.Phase = Phase.Back;
            e.T = 0;
        }

        /// <summary>回到城門：分戰利品、聲望、戰報</summary>
        static void Finish(Game g, Live live, Expedition e)
        {
            var d = Data.Dungeons[e.Dungeon];
            g.Expeditions.Remove(e);
            foreach (int id in e.Party) live.WasAway.Add(id);
            int gold = M.Round(e.Gold);
            int lordGold = M.Round(gold * GuildCut);
            var survivors = e.Party.Select(id => G.Member(g, id)).Where(x => x != null && x.Id != G.MasterId).ToList();
            int each = survivors.Count > 0 ? (gold - lordGold) / survivors.Count : 0;
            foreach (var x in survivors) x.Gold += each;
            g.Gold += lordGold;
            G.Give(g.Items, e.Items);
            g.Stats.Income += lordGold;
            string bag = Economy.BagText(e.Items);
            var extra = new List<string> { $"戰利品：{G.Money(gold)}（公會抽成 {lordGold}）{(bag.Length > 0 ? $"、素材 {bag}" : "")}。" };
            if (e.Party.Contains(G.MasterId) && e.Ko.Contains(G.MasterId))
            {
                g.MasterOutUntil = g.Day + MasterKoDays - 1;
                extra.Add($"公會長在地城中倒下，需要休養 {MasterKoDays} 天。");
            }
            int fame = 0;
            if (e.Result == "cleared")
            {
                Quests.OnDungeonClear(g, e.Dungeon, e.Party);
                Reading.OnDungeonClear(g, e.Dungeon, extra);
                SideQuests.OnDungeonClear(g, e.Dungeon, e.Party);
                fame = e.Dungeon == g.Cleared ? Data.FirstClearFame(e.Dungeon) : 2 + e.Dungeon;
                if (e.Dungeon == g.Cleared)
                {
                    g.Cleared++;
                    if (e.Dungeon + 1 < Data.Dungeons.Length) extra.Add($"🗺️ 新的地城開放了：{Data.Dungeons[e.Dungeon + 1].Name}。");
                }
            }
            else if (e.FloorsCleared > 0) fame = 1;
            if (e.Result != "cleared") Quests.OnDungeonFail(g, e.Dungeon, e.Party);
            g.Fame += fame;
            if (fame > 0) extra.Add($"聲望 +{fame}。");
            int deaths = e.Dead.Count;
            string title = e.Result == "cleared" ? $"攻破{d.Name}" : e.Result == "wiped" ? $"{d.Name}：全隊潰敗" : $"{d.Name}：中途撤退";
            g.Reports.Insert(0, new Report { Day = g.Day, Title = title, Lines = e.Lines.Concat(extra).ToList(), Good = e.Result == "cleared" && deaths == 0 });
            if (g.Reports.Count > 30) g.Reports.RemoveRange(30, g.Reports.Count - 30);
            g.Unread++;
            string how = e.Result == "cleared" ? "攻破！" : e.Result == "wiped" ? "全隊潰敗。" : $"打到第 {e.FloorsCleared} 層。";
            G.AddLog(g, $"⚔️ 遠征隊從{d.Name}回來了：{how}{(deaths > 0 ? $"陣亡 {deaths} 人。" : "")}");
            if (e.Result == "cleared" && e.Dungeon == Data.AbyssIndex && !g.Story.Flags.Contains("abyss"))
            {
                g.Story.Flags.Add("abyss");
                G.AddLog(g, "🎉 深淵之主倒下了，邊境迎來了和平！");
            }
        }

        // ── 主迴圈 ──
        /// <summary>推進 dt 秒（應傳入 Step）。回傳這一步是否換了一天</summary>
        public static bool Tick(Game g, Live live, double dt)
        {
            if (g.Over != null) return false;
            live.Clock += dt;
            Sync(g, live);

            // 鎮上的被動回血：基本＋神殿；公會長休息時更多
            int temple = G.LevelOf(g, Data.Temple);
            bool rest = G.MasterAvailable(g) && g.MasterAction == "rest";
            foreach (var m in g.Members)
            {
                if (!BelongsInTown(g, m.Id)) continue;
                var u = live.Units.FirstOrDefault(x => x.Id == m.Id);
                if (u != null && u.Scene != Town) continue;
                double perDay = Day.BaseHeal + 0.1 * temple + (m.Id == G.MasterId && rest ? 0.3 : 0);
                m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * perDay * dt / DaySeconds);
            }

            StepMonsters(g, live, dt);
            Economy.StepCraft(g, dt);
            Guild.Step(g, dt);
            Staff.Step(g, dt);
            StepRaid(g, live, dt);
            TeamDepartures(g, live);
            foreach (var e in g.Expeditions.ToList()) StepExpedition(g, live, e, dt);
            var keep = new List<Unit>();
            foreach (var u in live.Units.ToList())
            {
                bool stay = u.Scene == Town ? StepTownUnit(g, live, u, dt) : IsField(u.Scene) ? StepFieldUnit(g, live, u, dt) : true; // 地城裡的人由 StepExpedition 處理
                if (stay) keep.Add(u);
            }
            live.Units = keep;
            Separate(live);
            foreach (var f in live.Fx) f.T += dt;
            live.Fx.RemoveAll(f => f.T >= 1.2);
            foreach (var b in live.Banner.Values) b.T += dt;

            g.Time += dt;
            if (g.Time >= DaySeconds - 1e-9)
            {
                g.Time = 0;
                Day.EndDay(g);
                return true;
            }
            return false;
        }

        // ── 突襲 ──
        static readonly string[] raidExits = { "gate", "east", "north", "west" };

        static void StepRaid(Game g, Live live, double dt)
        {
            var r = g.Raid;
            if (r == null) return;
            if (!r.Active)
            {
                if (g.Day > r.Day || (g.Day == r.Day && Guild.Hour(g) >= r.Hour)) Raids.Begin(g);
                return;
            }
            double h = Guild.Hours(dt);
            r.T += h;
            Raids.StepPost(g);
            // 每半小時從城鎮的出口冒出一隻
            if (r.Spawned < r.Count && r.T >= r.Spawned * 0.5)
            {
                string exit = raidExits[r.Spawned % raidExits.Length];
                var at = Center(World.Exits[exit].Edge);
                int d = Math.Min(Data.Dungeons.Length - 1, Math.Max(0, (r.Rank - 1) / 3));
                var names = r.Mercs ? new[] { "森林盜匪" } : Data.Dungeons[d].Monsters;
                string name = names[(int)Math.Floor(G.Rand(g) * names.Length)];
                double atk = r.Warned ? 1 : 1.15;
                live.Monsters.Add(MakeMonster(live, Town, name, r.Rank, false, at.X, at.Y, 1, atk, false));
                r.Spawned++;
            }
            // 守兵在城牆上放箭：每小時對隨機一隻造成傷害
            var foes = live.Monsters.Where(x => x.Scene == Town).ToList();
            if (foes.Count > 0 && G.Rand(g) < h * 2)
            {
                var t = foes[(int)Math.Floor(G.Rand(g) * foes.Count)];
                int dmg = Raids.GuardPower(g);
                t.Hp -= dmg;
                AddFx(live, Town, t.X, t.Y - 12, dmg.ToString(), "#bfe0ff");
                if (t.Hp <= 0)
                {
                    live.Monsters.Remove(t);
                    g.Stats.Kills++;
                    r.Killed++;
                }
            }
            bool over = (r.Spawned >= r.Count && !live.Monsters.Any(x => x.Scene == Town)) || r.T >= Raids.MaxHours;
            if (!over) return;
            live.Monsters.RemoveAll(x => x.Scene == Town);
            var lines = new List<string>();
            Raids.Resolve(g, lines);
            foreach (var line in lines) G.AddLog(g, line);
        }

        /// <summary>接了地城委託的團隊：全員在鎮上、血量夠了，就自己集合出發</summary>
        static void TeamDepartures(Game g, Live live)
        {
            if (Raids.Bracing(g)) return;
            var busy = G.BusyIds(g);
            foreach (var q in g.Quests.Where(x => x.Status == Quests.Assigned && x.Kind == Quests.DungeonKind && x.Team != 0).ToList())
            {
                var t = G.TeamOf(g, q.Team);
                if (t == null || t.Members.Count == 0) continue;
                bool ready = true;
                foreach (int id in t.Members)
                {
                    var m = G.Member(g, id);
                    var u = live.Units.FirstOrDefault(x => x.Id == id);
                    if (m == null || busy.Contains(id) || u == null || u.Scene != Town || u.Downed || m.Hp < G.MaxHp(m) * 0.7) ready = false;
                }
                if (!ready) continue;
                int d = int.Parse(q.Target);
                if (Actions.WhyNotSend(g, d, t.Members, true) == null)
                {
                    Actions.Send(g, d, t.Members, true);
                    G.AddLog(g, $"⚔️ 「{t.Name}」為了委託出發前往{Data.Dungeons[d].Name}。");
                }
            }
        }

        /// <summary>測試與機器人用：直接跑完今天剩下的時間</summary>
        public static void RunDay(Game g, Live live)
        {
            int day = g.Day;
            while (g.Over == null && g.Day == day) Tick(g, live, FastStep);
        }
    }
}
