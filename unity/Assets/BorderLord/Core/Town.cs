// 城鎮與領主：信任度、建設申請與審核、繳稅、領主自己蓋民宅。
// 土地屬於領主，公會想蓋或升級建築都要先申請；領主依信任度在隔天早上給答覆（設計見 docs/guild-design.md 第九節）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Town
    {
        public const string LordName = "艾莉諾";
        public const double StartTrust = 20;
        public const string Pending = "pending", Conditional = "conditional";
        /// <summary>同時最多幾件申請</summary>
        public const int MaxApplications = 2;
        /// <summary>被駁回後幾天內不能再申請同一種建築</summary>
        public const int RejectCooldown = 2;
        /// <summary>附條件通過後，幾天內沒決定就自動撤回</summary>
        public const int ConditionDays = 3;
        /// <summary>附條件通過時要多付的比例（以艾格爾費用計）</summary>
        public const double ExtraRate = 0.25;

        // ── 信任度 ──
        public static int TrustInt(Game g) => (int)Math.Floor(g.Trust);

        public static string TrustLabel(double trust) =>
            trust >= 80 ? "倚重" : trust >= 60 ? "信賴" : trust >= 40 ? "認可" : trust >= 20 ? "觀望" : "戒備";

        /// <summary>第一次攻破地城時領主給的賞金</summary>
        public static int ClearBounty(int dungeon) => 60 * (dungeon + 1) * Data.K;

        public static void AddTrust(Game g, double n) => g.Trust = Math.Max(0, Math.Min(100, g.Trust + n));

        /// <summary>營業稅率：平常 8%；領主很信任你（80 以上）6%，不太信任（30 以下）10%</summary>
        public static double TaxRate(Game g) => g.Trust >= 80 ? 0.06 : g.Trust < 30 ? 0.10 : 0.08;
        /// <summary>公會每天的規費（不論有沒有收入）</summary>
        public const int GuildDues = 300;
        /// <summary>每天繳給領主的稅：公會規費，加上當天收入的營業稅</summary>
        public static int GuildTax(Game g, int income) => GuildDues + (int)Math.Floor(Math.Max(0, income) * TaxRate(g));

        // ── 申請中的建築先佔住位置 ──
        /// <summary>現有建築加上申請中的新建築（擺放檢查用：申請中的位置別人不能用）</summary>
        public static List<Placed> Reserved(Game g)
        {
            var list = new List<Placed>(g.Buildings);
            foreach (var a in g.Applications)
                if (a.Uid == 0) list.Add(new Placed { Uid = -a.Id, Id = a.Building, X = a.X, Y = a.Y, Lv = 1 });
            return list;
        }

        // ── 申請 ──
        /// <summary>申請新建：檢查數量、錢與礦石、位置、冷卻、同時申請的件數</summary>
        public static string WhyNotApply(Game g, string id, int x, int y)
        {
            var why = WhyNotApplyAny(g, id);
            if (why != null) return why;
            return World.WhyNotPlace(Reserved(g), id, x, y, g.Expand);
        }

        /// <summary>不看位置的檢查（給建築清單用）</summary>
        public static string WhyNotApplyAny(Game g, string id)
        {
            if (g.Over != null) return "這一局已經結束";
            if (!Data.IsGuildBuilding(id)) return "這是領主的建築";
            var info = Data.Buildings[id];
            int count = G.BuildingsOf(g, id).Count(b => b.Owner == Data.OwnerGuild) + g.Applications.Count(a => a.Building == id && a.Uid == 0);
            if (count >= info.Limit) return info.Limit == 1 ? "只能蓋一棟" : $"最多 {info.Limit} 棟";
            if (g.Applications.Count >= MaxApplications) return $"同時最多 {MaxApplications} 件申請";
            if (g.ApplyBlock.TryGetValue(id, out int until) && until >= g.Day) return $"剛被駁回，第 {until + 1} 天才能再申請";
            var c = Data.BuildCost(id, 1);
            if (g.Gold < c.Gold) return "艾格爾不足";
            if (G.Get(g.Items, Data.Ore) < c.Mats) return "礦石不足";
            return null;
        }

        public static Permit Apply(Game g, string id, int x, int y)
        {
            if (WhyNotApply(g, id, x, y) != null) return null;
            return AddApplication(g, id, x, y, 0, 1);
        }

        public static string WhyNotApplyUpgrade(Game g, int uid)
        {
            var b = g.Buildings.FirstOrDefault(x => x.Uid == uid);
            if (g.Over != null) return "這一局已經結束";
            if (b == null) return "沒有這棟建築";
            if (b.Owner != Data.OwnerGuild) return "這是領主的建築";
            if (b.Building > 0) return "施工中";
            if (b.Lv >= Data.MaxBuildingLevel) return "已經是最高等級";
            if (g.Applications.Any(a => a.Uid == uid)) return "已經在申請中";
            if (g.Applications.Count >= MaxApplications) return $"同時最多 {MaxApplications} 件申請";
            if (g.ApplyBlock.TryGetValue(b.Id, out int until) && until >= g.Day) return $"剛被駁回，第 {until + 1} 天才能再申請";
            var c = Data.BuildCost(b.Id, b.Lv + 1);
            if (g.Gold < c.Gold) return "艾格爾不足";
            if (G.Get(g.Items, Data.Ore) < c.Mats) return "礦石不足";
            return null;
        }

        public static Permit ApplyUpgrade(Game g, int uid)
        {
            if (WhyNotApplyUpgrade(g, uid) != null) return null;
            var b = g.Buildings.First(x => x.Uid == uid);
            return AddApplication(g, b.Id, b.X, b.Y, uid, b.Lv + 1);
        }

        static Permit AddApplication(Game g, string id, int x, int y, int uid, int lv)
        {
            var c = Data.BuildCost(id, lv);
            g.Gold -= c.Gold;
            Books.Out(g, Books.Build, c.Gold);
            g.Items[Data.Ore] = G.Get(g.Items, Data.Ore) - c.Mats;
            var a = new Permit { Id = g.NextId++, Building = id, X = x, Y = y, Uid = uid, Lv = lv, Day = g.Day, Gold = c.Gold, Mats = c.Mats };
            g.Applications.Add(a);
            string what = uid == 0 ? $"興建{Data.Buildings[id].Name}" : $"把{Data.Buildings[id].Name}升到 {lv} 級";
            G.AddLog(g, $"📜 向領主{LordName}申請{what}（費用先交給領主保管，駁回會退還），明天早上會有答覆。");
            return a;
        }

        /// <summary>撤回申請，退還費用</summary>
        public static void Withdraw(Game g, int appId)
        {
            var a = g.Applications.FirstOrDefault(x => x.Id == appId);
            if (a == null) return;
            Refund(g, a);
            g.Applications.Remove(a);
            G.AddLog(g, $"撤回了{Data.Buildings[a.Building].Name}的申請，費用已退還。");
        }

        public static string WhyNotAccept(Game g, int appId)
        {
            var a = g.Applications.FirstOrDefault(x => x.Id == appId);
            if (a == null) return "沒有這件申請";
            if (a.Status != Conditional) return "還在審核中";
            if (g.Gold < a.Extra) return "艾格爾不足";
            if (a.Uid == 0 && World.WhyNotPlace(g.Buildings, a.Building, a.X, a.Y, g.Expand) != null) return "這塊地已經被用掉了";
            return null;
        }

        /// <summary>接受附條件通過：多付一筆錢，馬上開工</summary>
        public static void Accept(Game g, int appId)
        {
            if (WhyNotAccept(g, appId) != null) return;
            var a = g.Applications.First(x => x.Id == appId);
            g.Gold -= a.Extra;
            Start(g, a);
        }

        static void Refund(Game g, Permit a)
        {
            g.Gold += a.Gold;
            G.Give(g.Items, Data.Ore, a.Mats);
        }

        /// <summary>通過：開工（費用在申請時已經付過）</summary>
        static void Start(Game g, Permit a)
        {
            g.Applications.Remove(a);
            var c = Data.BuildCost(a.Building, a.Lv);
            if (a.Uid == 0)
            {
                Actions.Place(g, a.Building, a.X, a.Y, c.Days, Data.OwnerGuild);
                G.AddLog(g, $"🔨 開始興建{Data.Buildings[a.Building].Name}（{c.Days} 天後完工）。");
            }
            else
            {
                var b = g.Buildings.FirstOrDefault(x => x.Uid == a.Uid);
                if (b == null)
                {
                    Refund(g, a);
                    return;
                }
                b.Lv = a.Lv;
                b.Building = c.Days;
                G.AddLog(g, $"🔨 開始把{Data.Buildings[b.Id].Name}升到 {b.Lv} 級（{c.Days} 天，期間照常營業）。");
            }
        }

        /// <summary>
        /// 審核：信任度比需求高 10 以上一定通過；差一點時看運氣，不通過就附條件（多付一筆錢）；不夠就駁回。
        /// 序章的第一件申請一定通過（領主答應過要給公會一塊地）。
        /// </summary>
        public static void Review(Game g, List<string> log)
        {
            foreach (var a in g.Applications.ToList())
            {
                string name = Data.Buildings[a.Building].Name;
                if (a.Status == Conditional)
                {
                    if (g.Day - a.Day > ConditionDays)
                    {
                        Refund(g, a);
                        g.Applications.Remove(a);
                        log.Add($"📜 {name}的附加條件放太久，申請自動撤回，費用已退還。");
                    }
                    continue;
                }
                if (a.Day >= g.Day) continue;
                // 位置在審核期間被佔走（例如領主自己蓋了民宅）就退件
                if (a.Uid == 0 && World.WhyNotPlace(g.Buildings, a.Building, a.X, a.Y, g.Expand) != null)
                {
                    Refund(g, a);
                    g.Applications.Remove(a);
                    log.Add($"📜 {name}預定的位置已經不能用了，申請退回，費用已退還。");
                    continue;
                }
                bool first = !g.Story.Flags.Contains("granted") || (a.Uid == 0 && Merchants.InGuildPlot(g, a.Building, a.X, a.Y));
                double margin = g.Trust - Data.TrustFor(a.Building, a.Lv);
                if (first || margin >= 10 || (margin >= 0 && G.Rand(g) < 0.4 + margin * 0.06))
                {
                    g.Story.Flags.Add("granted");
                    Start(g, a);
                    log.Add($"✅ 領主{LordName}批准了{name}的申請。");
                }
                else if (margin >= 0)
                {
                    a.Status = Conditional;
                    a.Day = g.Day;
                    a.Extra = Math.Max(10, (int)Math.Round(a.Gold * ExtraRate));
                    log.Add($"📜 領主{LordName}對{name}的申請有些猶豫：多付 {G.Money(a.Extra)}就同意。");
                }
                else
                {
                    Refund(g, a);
                    g.Applications.Remove(a);
                    g.ApplyBlock[a.Building] = g.Day + RejectCooldown - 1;
                    log.Add($"❌ 領主{LordName}駁回了{name}的申請（信任度不足，希望至少 {Data.TrustFor(a.Building, a.Lv)}），費用已退還。");
                }
            }
        }

        // ── 每天的結算（Day.EndDay 呼叫） ──
        /// <summary>繳稅、依聲望的變化調整信任度。income 是今天商店與狩獵的收入；回傳繳了多少稅</summary>
        public static int PayTax(Game g, int income, List<string> log)
        {
            // 稅＝規費＋營業稅＋買下的土地的地產稅；繳不出的部分記成欠款
            int tax = GuildTax(g, income) + Finance.PropertyTaxToday(g);
            int paid = Finance.Pay(g, tax, Books.Tax);
            g.LastTax = tax;
            if (paid >= tax) AddTrust(g, 0.5);
            else
            {
                AddTrust(g, -3);
                log.Add($"⚠️ 公會繳不出今天的稅（還差 {G.Money(tax - paid)}，記成欠款），領主{LordName}的信任度下降了。");
            }
            // 聲望上升代表公會有用，領主比較放心；名聲受損（委託失敗等）則扣得更多
            int delta = g.Fame - g.FameSeen;
            if (delta > 0) AddTrust(g, delta * 0.5);
            else if (delta < 0) AddTrust(g, delta);
            g.FameSeen = g.Fame;
            return tax;
        }

        public const int HouseLimit = 12;

        /// <summary>
        /// 居民的消費：領主蓋的每間民宅（蓋好的），每天到公會的店花 80 艾格爾，公會的酒館每級再多 40 艾格爾。
        /// 公會沒有自己的店時沒有這筆收入。
        /// </summary>
        public static int ResidentSpending(Game g)
        {
            bool shop = g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Building == 0 || b.Lv > 1));
            if (!shop) return 0;
            int houses = g.Buildings.Count(b => b.Id == Data.House && b.Building == 0);
            return (int)Math.Round(houses * (2 + G.LevelOf(g, Data.Tavern)) * Data.K * Builders.ResidentMul(g));
        }

        /// <summary>領主自己蓋民宅：鎮上越有名氣，領主越願意建設（每 3 天考慮一次）</summary>
        public static void LordBuilds(Game g, List<string> log)
        {
            if (g.Day % 3 != 0) return;
            int houses = G.BuildingsOf(g, Data.House).Count();
            if (houses >= Growth.HouseLimit(g) || g.Fame < 4 * houses) return;
            // 民宅也用建設資金蓋（民宅的稅會再回到建設資金）
            int cost = Builders.ProjectCost(Data.House);
            if (g.LordFund < cost) return;
            var spot = FindSpot(g, Data.House, edge: true);
            if (spot == null) return;
            g.LordFund -= cost;
            Actions.Place(g, Data.House, spot.Value.X, spot.Value.Y, Data.BuildCost(Data.House, 1).Days, Data.OwnerLord);
            log.Add($"🏠 領主{LordName}在鎮上蓋了一間新民宅。");
        }

        static bool InPlot(Game g, Tile c)
        {
            foreach (var p in g.Plots)
                if (c.X >= p.X && c.X < p.X + 2 && c.Y >= p.Y && c.Y < p.Y + 3) return true;
            var t = g.Talk;
            return t != null && c.X >= t.X && c.X < t.X + t.W && c.Y >= t.Y && c.Y < t.Y + t.H;
        }

        /// <summary>
        /// 找能蓋的位置（不佔用申請中的位置）。公會的建築優先門口在路上、離公會近；
        /// edge 為 true 時（領主的民宅）優先靠城鎮邊緣，把中間留給公會與商店。
        /// </summary>
        public static Tile? FindSpot(Game g, string id, bool edge = false)
        {
            var guild = g.Buildings.First(b => b.Id == Data.Guild);
            var gd = World.DoorOf(guild);
            var roads = new HashSet<int>(g.Roads);
            var reserved = Reserved(g);
            Tile? best = null;
            int bestScore = int.MaxValue;
            var (bx0, by0, bx1, by1) = World.Bounds(g.Expand);
            for (int y = by0; y <= by1; y++)
                for (int x = bx0; x <= bx1; x++)
                {
                    if (World.WhyNotPlace(reserved, id, x, y, g.Expand) != null) continue;
                    var (cells, door) = World.PlacedCells(id, x, y);
                    // 領主與商人不佔用公會的用地與談判中的用地
                    if (edge && cells.Any(c => InPlot(g, c))) continue;
                    bool onRoad = roads.Contains(World.TileIndex(door.X, door.Y));
                    int eatsRoad = cells.Count(c => roads.Contains(World.TileIndex(c.X, c.Y)));
                    int dist = Math.Abs(door.X - gd.X) + Math.Abs(door.Y - gd.Y);
                    int score = (edge ? 40 - dist : dist) + (onRoad ? 0 : 6) + eatsRoad * 8;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = new Tile(x, y);
                    }
                }
            return best;
        }
    }
}
