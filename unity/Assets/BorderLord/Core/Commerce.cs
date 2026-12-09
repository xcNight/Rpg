// 第二版第五階段（5a）：商會、城鎮行情與跑商。
// 城鎮資料：Resources/Data/regions.json。沒在看的城鎮不做即時模擬，只算行情與每天結算的商隊。
// 規則（見 docs/系統設計-第二版.md 第十七節）：
// - 成立商會：領主核發執照（場景 license，旗標 commerce_license）、公會 C 級以上、金庫 30 萬艾格爾；登記費 5 萬。名字固定「白帆商會」。
// - 商會等級 1～5：決定能去的城鎮、商隊的載量與同時出發的數量。等級 5 要邊境特許狀（charter 旗標）。
// - 跑商：選城鎮、帶貨去賣、開單在當地採購；路上每天有遇襲的風險，可以派公會的團隊護衛（護衛期間不在鎮上）。
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BorderLord.Core
{
    public sealed class TownDef
    {
        public string Id, Name, Region, Desc;
        /// <summary>在王國大地圖上的位置（0～1，左上是 0,0）；正式地圖做好後照圖調整</summary>
        public double X, Y;
        /// <summary>在王國地圖（kingdom.png）上的位置；不在王國地圖上的城鎮省略（null）</summary>
        public double? Kx, Ky;
        /// <summary>從霜溪鎮出發要走幾天（單程）</summary>
        public int Days;
        /// <summary>要幾級商會才能去</summary>
        public int CommerceLv = 1;
        /// <summary>繁榮度 1～5：越繁榮，收購價越好</summary>
        public int Prosperity = 1;
        /// <summary>通行稅：在當地買賣的金額抽幾成</summary>
        public double Toll;
        /// <summary>缺貨、願意出高價的素材分類（礦石、食材……）</summary>
        public List<string> Wants = new List<string>();
    }

    /// <summary>大地圖上兩座城鎮之間的道路（畫路線用）</summary>
    public sealed class RouteDef
    {
        public string A, B;
        /// <summary>世界地圖上，從 A 走到 B 經過的中途點（[x, y]，0～1），讓路線沿著畫好的道路</summary>
        public List<double[]> Via = new List<double[]>();
        /// <summary>王國地圖上的中途點（同上）</summary>
        public List<double[]> KVia = new List<double[]>();
    }

    public sealed class RegionData
    {
        public List<TownDef> Towns = new List<TownDef>();
        public List<RouteDef> Routes = new List<RouteDef>();
    }

    /// <summary>一支商隊</summary>
    public sealed class Caravan
    {
        public int Id;
        public string Town;
        /// <summary>going 去程、back 回程</summary>
        public string Phase = "going";
        /// <summary>出發的日子、抵達目的地的日子、回到霜溪鎮的日子</summary>
        public int Departed, Arrive, Return;
        /// <summary>帶去賣的貨</summary>
        public Dictionary<string, int> Out = new Dictionary<string, int>();
        /// <summary>帶去的裝備（從霜溪鎮的貨架拿）</summary>
        public List<Gear> GearOut = new List<Gear>();
        /// <summary>貨交給當地的攤位／分會（false＝在市場賣掉）</summary>
        public bool Deliver;
        /// <summary>要在當地買的東西（素材或書）</summary>
        public Dictionary<string, int> Order = new Dictionary<string, int>();
        /// <summary>買到、要帶回來的東西</summary>
        public Dictionary<string, int> Cargo = new Dictionary<string, int>();
        /// <summary>護衛的團隊（0 代表沒有護衛）與隊員</summary>
        public int Escort;
        public List<int> Guards = new List<int>();
        public int Sold, Spent, Fees;
        public List<string> Lines = new List<string>();
    }

    public sealed class CommerceState
    {
        public string Name = "白帆商會";
        public int Lv = 1;
        /// <summary>商會經驗：跑商的買賣金額累積</summary>
        public int Xp;
        public int Founded;
        public List<Caravan> Caravans = new List<Caravan>();
        /// <summary>城鎮 → 素材 → 最近的買賣壓力（買了漲、賣了跌，每天回穩）</summary>
        public Dictionary<string, Dictionary<string, double>> Pressure = new Dictionary<string, Dictionary<string, double>>();
        /// <summary>跑完的商隊紀錄（最新的在前面，最多 30 筆）</summary>
        public List<Report> Reports = new List<Report>();
        public int Trips, Profit;
        /// <summary>外地的攤位與分會</summary>
        public List<Outpost> Outposts = new List<Outpost>();
        /// <summary>去王都圖書館讀書的人</summary>
        public List<LibraryTrip> Library = new List<LibraryTrip>();
    }

    public static class Commerce
    {
        public static RegionData Data { get; private set; } = new RegionData();
        static Dictionary<string, TownDef> towns = new Dictionary<string, TownDef>();

        public const string Home = "frost";
        public const int FoundGold = 300000, FoundFee = 50000, FoundRank = 2;
        /// <summary>商會升級要的經驗（升到 2、3、4、5 級）</summary>
        public static readonly int[] LvXp = { 0, 100, 400, 1200, 3000 };
        /// <summary>商隊每天的花費（車伕、馬車、糧食）</summary>
        public const int CaravanDayCost = 10 * BorderLord.Core.Data.K;
        /// <summary>護衛每人每天的酬勞（給冒險者）</summary>
        public const int GuardDayPay = 2 * BorderLord.Core.Data.K;
        /// <summary>每走一天遇襲的機率</summary>
        public const double AmbushPerDay = 0.03;

        public static void Load(string json)
        {
            var d = JsonConvert.DeserializeObject<RegionData>(json, new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
                ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver { NamingStrategy = new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy() },
            });
            var err = Validate(d);
            if (err.Count > 0) throw new FormatException("城鎮資料有錯：\n" + string.Join("\n", err));
            Data = d;
            towns = d.Towns.ToDictionary(t => t.Id);
        }

        public static List<string> Validate(RegionData d)
        {
            var err = new List<string>();
            foreach (var x in d.Towns.GroupBy(t => t.Id).Where(x => x.Count() > 1)) err.Add($"城鎮代號重複：{x.Key}");
            if (!d.Towns.Any(t => t.Id == Home)) err.Add("缺少霜溪鎮（frost）");
            var cats = new HashSet<string>(Catalog.Loaded ? Catalog.Data.Materials.Select(m => m.Category) : Enumerable.Empty<string>());
            foreach (var t in d.Towns)
            {
                if (t.Id != Home && t.Days <= 0) err.Add($"城鎮 {t.Id} 的路程要大於 0");
                if (t.CommerceLv < 1 || t.CommerceLv > 5) err.Add($"城鎮 {t.Id} 的商會等級要在 1～5");
                if (t.Toll < 0 || t.Toll > 0.5) err.Add($"城鎮 {t.Id} 的通行稅要在 0～0.5");
                foreach (var w in t.Wants) if (cats.Count > 0 && !cats.Contains(w)) err.Add($"城鎮 {t.Id} 的需求分類 {w} 不認得");
                if (t.X < 0 || t.X > 1 || t.Y < 0 || t.Y > 1) err.Add($"城鎮 {t.Id} 的地圖位置 x、y 要在 0～1");
                if ((t.Kx == null) != (t.Ky == null)) err.Add($"城鎮 {t.Id} 的王國地圖位置 kx、ky 要一起填");
                if (t.Kx is double kx && t.Ky is double ky && (kx < 0 || kx > 1 || ky < 0 || ky > 1)) err.Add($"城鎮 {t.Id} 的王國地圖位置 kx、ky 要在 0～1");
            }
            var ids = new HashSet<string>(d.Towns.Select(t => t.Id));
            foreach (var r in d.Routes)
            {
                if (!ids.Contains(r.A ?? "") || !ids.Contains(r.B ?? "") || r.A == r.B) err.Add($"路線 {r.A}－{r.B} 的城鎮不對");
                foreach (var v in r.Via.Concat(r.KVia))
                    if (v == null || v.Length != 2 || v[0] < 0 || v[0] > 1 || v[1] < 0 || v[1] > 1) err.Add($"路線 {r.A}－{r.B} 的中途點要寫成 [x, y]，在 0～1");
            }
            // 每座城鎮都要有路連到霜溪鎮
            var reach = new HashSet<string> { Home };
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (var r in d.Routes)
                {
                    if (reach.Contains(r.A ?? "") && reach.Add(r.B ?? "")) grew = true;
                    if (reach.Contains(r.B ?? "") && reach.Add(r.A ?? "")) grew = true;
                }
            }
            if (d.Routes.Count > 0) foreach (var t in d.Towns.Where(t => !reach.Contains(t.Id))) err.Add($"城鎮 {t.Id} 沒有路連到霜溪鎮");
            return err;
        }

        public static TownDef Town(string id) => towns.TryGetValue(id ?? "", out var t) ? t : null;

        /// <summary>
        /// 大地圖上從霜溪鎮到某座城鎮的路線（一串點，0～1）：照 routes 找經過最少城鎮的走法，
        /// 中途點照方向接起來。kingdom＝王國地圖（用 kx、ky 與 kVia；路上有城鎮不在王國地圖上就回傳 null）
        /// </summary>
        public static List<(double x, double y)> PathTo(string town, bool kingdom = false)
        {
            var prev = new Dictionary<string, (string from, RouteDef r)> { [Home] = (null, null) };
            var queue = new Queue<string>();
            queue.Enqueue(Home);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (cur == town) break;
                foreach (var r in Data.Routes)
                {
                    string next = r.A == cur ? r.B : r.B == cur ? r.A : null;
                    if (next == null || prev.ContainsKey(next)) continue;
                    prev[next] = (cur, r);
                    queue.Enqueue(next);
                }
            }
            if (!prev.ContainsKey(town ?? "")) return null;
            var chain = new List<string>();
            for (var x = town; x != null; x = prev[x].from) chain.Add(x);
            chain.Reverse();
            (double, double)? Pos(string id)
            {
                var t = Town(id);
                if (t == null) return null;
                if (!kingdom) return (t.X, t.Y);
                return t.Kx is double kx && t.Ky is double ky ? (kx, ky) : ((double, double)?)null;
            }
            var pts = new List<(double x, double y)>();
            var p0 = Pos(chain[0]);
            if (p0 == null) return null;
            pts.Add(p0.Value);
            for (int i = 1; i < chain.Count; i++)
            {
                var r = prev[chain[i]].r;
                var via = (kingdom ? r.KVia : r.Via).Select(v => (v[0], v[1])).ToList();
                if (r.A != chain[i - 1]) via.Reverse(); // 反方向走：中途點倒過來
                pts.AddRange(via);
                var p = Pos(chain[i]);
                if (p == null) return null;
                pts.Add(p.Value);
            }
            return pts;
        }
        public static IEnumerable<TownDef> Abroad() => Data.Towns.Where(t => t.Id != Home);

        // ── 成立與等級 ──
        public static bool Licensed(Game g) => g.Story.Flags.Contains("commerce_license");
        public static bool Founded(Game g) => g.Commerce != null;

        public static string WhyNotFound(Game g)
        {
            if (Founded(g)) return "已經成立了";
            if (!Licensed(g)) return "領主還沒核發商會執照（第二章結尾之後）";
            if (Growth.RankIndex(g) < FoundRank) return $"公會要 C 級（現在 {Growth.Rank(g)} 級）";
            if (g.Gold < FoundGold) return $"金庫要有 {G.Money(FoundGold)}";
            return null;
        }

        public static void Found(Game g)
        {
            if (WhyNotFound(g) != null) return;
            g.Gold -= FoundFee;
            Books.Out(g, Books.Other, FoundFee);
            g.Commerce = new CommerceState { Founded = g.Day };
            Rivals.Init(g);
            if (!g.Story.Flags.Contains("commerce")) g.Story.Flags.Add("commerce");
            G.AddLog(g, $"⛵ 白帆商會成立了（登記費 {G.Money(FoundFee)}）。霜溪鎮的屋頂上，又掛起了白帆。");
        }

        public static int MaxLv(Game g) => g.Story.Flags.Contains("charter") ? 5 : 4;

        public static void AddXp(Game g, int xp)
        {
            var c = g.Commerce;
            if (c == null || xp <= 0) return;
            c.Xp += xp;
            while (c.Lv < MaxLv(g) && c.Xp >= LvXp[c.Lv])
            {
                c.Lv++;
                var open = Abroad().Where(t => t.CommerceLv == c.Lv).Select(t => t.Name).ToList();
                G.AddLog(g, $"⛵ 白帆商會升到 {c.Lv} 級！" + (open.Count > 0 ? $"可以跑商到{string.Join("、", open)}。" : ""));
            }
        }

        /// <summary>商隊的載量（素材、書的件數）</summary>
        public static int Capacity(Game g) => 20 + 20 * ((g.Commerce?.Lv ?? 1) - 1);
        /// <summary>同時能出發幾支商隊</summary>
        public static int MaxCaravans(Game g) => 1 + ((g.Commerce?.Lv ?? 1) - 1) / 2;

        public static bool CanVisit(Game g, TownDef t) => g.Commerce != null && t.Id != Home && t.CommerceLv <= g.Commerce.Lv;

        // ── 行情 ──
        static double Pressure(Game g, string town, string mat) =>
            g.Commerce != null && g.Commerce.Pressure.TryGetValue(town, out var p) && p.TryGetValue(mat, out var v) ? v : 0;

        static void Push(Game g, string town, string mat, double n)
        {
            if (!g.Commerce.Pressure.TryGetValue(town, out var p)) g.Commerce.Pressure[town] = p = new Dictionary<string, double>();
            p[mat] = (p.TryGetValue(mat, out var v) ? v : 0) + n;
        }

        static bool Local(MaterialDef m, TownDef t) => m.Regions.Count == 0 || m.Regions.Contains(t.Region);

        /// <summary>這座城鎮賣不賣這種素材（當地的產物；地城的魔物素材不賣）</summary>
        public static bool Sells(MaterialDef m, TownDef t) => m != null && t.Id != Home && Local(m, t) && m.Dungeon < 0;

        /// <summary>在這座城鎮買一份的價格（不含通行稅）；不賣回傳 0</summary>
        public static int BuyPrice(Game g, string mat, TownDef t)
        {
            var m = Catalog.Material(mat);
            if (!Sells(m, t)) return 0;
            double p = m.Price * (m.Regions.Count == 0 ? 1.0 : 0.8) * (1 + 0.03 * Math.Max(0, Pressure(g, t.Id, mat)));
            return Math.Max(1, (int)Math.Round(p));
        }

        /// <summary>在這座城鎮賣一份能拿多少（不含通行稅）</summary>
        public static int SellPrice(Game g, string mat, TownDef t)
        {
            var m = Catalog.Material(mat);
            if (m == null || t.Id == Home) return 0;
            double p = Local(m, t) ? m.Price * 0.6
                : m.Price * (1 + 0.05 * t.Days + (t.Wants.Contains(m.Category) ? 0.3 : 0)) * (0.9 + 0.05 * t.Prosperity);
            p *= Math.Max(0.4, 1 - 0.03 * Math.Max(0, -Pressure(g, t.Id, mat)));
            p *= Rivals.SellMul(g, t.Id); // 金秤的地盤、關係不好時會被壓價
            return Math.Max(1, (int)Math.Round(p));
        }

        /// <summary>這座城鎮的書店賣的書（王都的書店：found 有 bookstore 的書）</summary>
        public static IEnumerable<ItemDef> BookstoreBooks(TownDef t) => t.Id == "sola" ? Reading.BooksFrom("bookstore") : Enumerable.Empty<ItemDef>();

        /// <summary>單一東西（素材或書）在這座城鎮的買價</summary>
        public static int OrderPrice(Game g, string id, TownDef t)
        {
            var book = Catalog.Item(id);
            if (book != null && book.Kind == "book") return BookstoreBooks(t).Any(b => b.Id == id) ? book.Price : 0;
            return BuyPrice(g, id, t);
        }

        /// <summary>每天回穩：買賣壓力少掉兩成</summary>
        public static void Calm(Game g)
        {
            if (g.Commerce == null) return;
            foreach (var p in g.Commerce.Pressure.Values)
                foreach (var k in p.Keys.ToList())
                {
                    p[k] *= 0.8;
                    if (Math.Abs(p[k]) < 0.3) p.Remove(k);
                }
        }

        // ── 商隊 ──
        /// <summary>因為商會的事不在鎮上的冒險者：商隊護衛、去王都圖書館讀書的人</summary>
        public static HashSet<int> GuardIds(Game g) => new HashSet<int>((g.Commerce?.Caravans.SelectMany(c => c.Guards) ?? Enumerable.Empty<int>()).Concat(Library.AwayAdventurers(g)));

        /// <summary>出一趟的預估花費：車隊每天的花費 × 來回天數</summary>
        public static int TripCost(TownDef t) => CaravanDayCost * t.Days * 2;

        public static string WhyNotSend(Game g, string town, Dictionary<string, int> outGoods, Dictionary<string, int> order, int escortTeam, List<int> gear = null, bool deliver = false)
        {
            gear = gear ?? new List<int>();
            if (g.Commerce == null) return "還沒成立商會";
            var t = Town(town);
            if (t == null || t.Id == Home) return "沒有這座城鎮";
            if (!CanVisit(g, t)) return $"商會要 {t.CommerceLv} 級才能去{t.Name}";
            if (g.Commerce.Caravans.Count >= MaxCaravans(g)) return $"同時最多 {MaxCaravans(g)} 支商隊";
            int load = outGoods.Values.Sum() + order.Values.Sum() + gear.Count;
            if (load <= 0) return "商隊沒有要賣也沒有要買的東西";
            if (outGoods.Values.Any(n => n < 0) || order.Values.Any(n => n < 0)) return "數量不對";
            if (outGoods.Values.Sum() + gear.Count > Capacity(g) || order.Values.Sum() > Capacity(g)) return $"一趟最多載 {Capacity(g)} 件";
            if (gear.Any(uid => !g.Goods.Any(x => x.Uid == uid))) return "貨架上沒有這件裝備";
            if ((deliver || gear.Count > 0) && Branches.At(g, town) == null) return "當地沒有攤位或分會，裝備和寄賣的貨沒地方放";
            foreach (var kv in outGoods) if (G.Get(g.Items, kv.Key) < kv.Value) return $"倉庫的{BorderLord.Core.Data.Mats[kv.Key].Name}不夠";
            foreach (var kv in order) if (OrderPrice(g, kv.Key, t) <= 0) return $"{t.Name}買不到這個";
            if (g.Gold < TripCost(t)) return $"艾格爾不夠付商隊的花費（{G.Money(TripCost(t))}）";
            if (escortTeam != 0)
            {
                var team = G.TeamOf(g, escortTeam);
                if (team == null) return "沒有這個團隊";
                var busy = G.BusyIds(g);
                if (team.Members.Any(id => busy.Contains(id))) return "這個團隊有人正在出征或護衛";
            }
            return null;
        }

        public static Caravan Send(Game g, string town, Dictionary<string, int> outGoods, Dictionary<string, int> order, int escortTeam, List<int> gear = null, bool deliver = false)
        {
            gear = gear ?? new List<int>();
            if (WhyNotSend(g, town, outGoods, order, escortTeam, gear, deliver) != null) return null;
            var t = Town(town);
            var c = new Caravan
            {
                Id = g.NextId++, Town = town, Departed = g.Day, Arrive = g.Day + t.Days, Return = g.Day + 2 * t.Days,
                Out = outGoods.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value),
                Order = order.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value),
                Escort = escortTeam,
                Deliver = deliver || gear.Count > 0,
            };
            foreach (var uid in gear)
            {
                var x = g.Goods.First(y => y.Uid == uid);
                g.Goods.Remove(x);
                c.GearOut.Add(x);
            }
            if (escortTeam != 0) c.Guards.AddRange(G.TeamOf(g, escortTeam).Members);
            G.Take(g, c.Out);
            int cost = TripCost(t);
            g.Gold -= cost;
            c.Fees += cost;
            Books.Out(g, Books.Caravan, cost);
            g.Commerce.Caravans.Add(c);
            G.AddLog(g, $"⛵ 商隊出發前往{t.Name}（{t.Days} 天後抵達）" + (c.Guards.Count > 0 ? $"，由{G.TeamOf(g, escortTeam).Name}護衛。" : "，沒有護衛。"));
            return c;
        }

        /// <summary>護衛的戰力：隊員戰力加總</summary>
        static double GuardPower(Game g, Caravan c) => c.Guards.Select(id => G.Member(g, id)).Where(m => m != null).Sum(m => (double)G.Power(m));

        /// <summary>走一段路（去程或回程）：每天有機會遇襲；有護衛時看戰力打不打得贏</summary>
        static void Travel(Game g, Caravan c, TownDef t, Dictionary<string, int> goods)
        {
            double chance = 1 - Math.Pow(1 - AmbushPerDay, t.Days);
            if (G.Rand(g) >= chance) return;
            double need = 30 + 25 * t.CommerceLv;
            double power = GuardPower(g, c);
            if (power > 0 && G.Rand(g) < Math.Min(0.95, power / need))
            {
                c.Lines.Add("路上遇到盜匪，被護衛打退了。");
                foreach (var m in c.Guards.Select(id => G.Member(g, id)).Where(m => m != null))
                {
                    m.Hp = Math.Max(1, m.Hp - G.MaxHp(m) * (0.1 + 0.2 * G.Rand(g)));
                    G.GainXp(m, 4 * t.CommerceLv + t.Days);
                }
                return;
            }
            double loss = power > 0 ? 0.2 : 0.4;
            var lost = new List<string>();
            foreach (var k in goods.Keys.ToList())
            {
                int n = (int)Math.Round(goods[k] * loss);
                if (n <= 0) continue;
                goods[k] -= n;
                lost.Add($"{NameOf(k)} {n}");
            }
            c.Lines.Add(power > 0 ? $"遇到盜匪，護衛沒能擋下，被搶走：{(lost.Count > 0 ? string.Join("、", lost) : "一點盤纏")}。" : $"遇到盜匪，沒有護衛，被搶走：{(lost.Count > 0 ? string.Join("、", lost) : "一點盤纏")}。");
        }

        public static string NameOf(string id) => Catalog.Item(id)?.Name ?? (BorderLord.Core.Data.Mats.TryGetValue(id, out var m) ? m.Name : id);

        /// <summary>每天結帳時：商隊抵達、交易、回到霜溪鎮</summary>
        public static void Daily(Game g, List<string> log)
        {
            var c0 = g.Commerce;
            if (c0 == null) return;
            Calm(g);
            Rivals.Daily(g, log);
            Library.Daily(g, log);
            foreach (var c in c0.Caravans.ToList())
            {
                var t = Town(c.Town);
                if (t == null) { c0.Caravans.Remove(c); continue; }
                if (c.Phase == "going" && g.Day >= c.Arrive)
                {
                    Travel(g, c, t, c.Out);
                    if (c.Deliver) Branches.Deliver(g, c, t);
                    Trade(g, c, t);
                    c.Phase = "back";
                    log.Add($"⛵ 商隊到了{t.Name}：賣出 {G.Money(c.Sold)}、買進 {G.Money(c.Spent)}。");
                }
                else if (c.Phase == "back" && g.Day >= c.Return)
                {
                    Travel(g, c, t, c.Cargo);
                    Finish(g, c, t, log);
                }
            }
        }

        static void Trade(Game g, Caravan c, TownDef t)
        {
            // 賣：一份一份賣，越賣越便宜
            foreach (var kv in c.Out.ToList())
            {
                for (int i = 0; i < kv.Value; i++)
                {
                    int p = SellPrice(g, kv.Key, t);
                    int tax = (int)Math.Round(p * t.Toll);
                    c.Sold += p - tax;
                    c.Fees += tax;
                    Push(g, t.Id, kv.Key, -1);
                }
                c.Out[kv.Key] = 0;
            }
            if (c.Sold > 0)
            {
                g.Gold += c.Sold;
                Books.In(g, Books.CaravanSales, c.Sold);
            }
            // 買：照訂單，錢不夠就少買
            foreach (var kv in c.Order)
            {
                int got = 0;
                for (int i = 0; i < kv.Value; i++)
                {
                    int p = OrderPrice(g, kv.Key, t);
                    int cost = p + (int)Math.Round(p * t.Toll);
                    if (p <= 0 || g.Gold < cost) break;
                    g.Gold -= cost;
                    c.Spent += p;
                    c.Fees += cost - p;
                    if (Catalog.Item(kv.Key)?.Kind != "book") Push(g, t.Id, kv.Key, 1);
                    got++;
                }
                if (got > 0) G.Give(c.Cargo, kv.Key, got);
                if (got < kv.Value) c.Lines.Add($"{NameOf(kv.Key)}只買到 {got} 份（錢不夠）。");
            }
            if (c.Spent > 0) Books.Out(g, Books.CaravanBuy, c.Spent);
            Rivals.OnTrade(g, t.Id, c.Cargo, c.Sold);
        }

        static void Finish(Game g, Caravan c, TownDef t, List<string> log)
        {
            g.Commerce.Caravans.Remove(c);
            // 放不下的裝備帶回霜溪鎮的貨架
            foreach (var x in c.GearOut) g.Goods.Add(x);
            c.GearOut.Clear();
            foreach (var kv in c.Cargo.Where(kv => kv.Value > 0))
            {
                if (Catalog.Item(kv.Key)?.Kind == "book") for (int i = 0; i < kv.Value; i++) Reading.AddToShelf(g, kv.Key, null, "");
                else G.Give(g.Items, kv.Key, kv.Value);
            }
            // 護衛的酬勞：每人每天
            int pay = 0;
            foreach (var m in c.Guards.Select(id => G.Member(g, id)).Where(m => m != null))
            {
                int p = GuardDayPay * t.Days * 2;
                if (g.Gold < p) break;
                g.Gold -= p;
                m.Gold += p;
                pay += p;
            }
            if (pay > 0) Books.Out(g, Books.Caravan, pay);
            c.Fees += pay;
            int profit = c.Sold - c.Spent - c.Fees;
            g.Commerce.Trips++;
            g.Commerce.Profit += profit;
            AddXp(g, (c.Sold + c.Spent) / 1000 + 2);
            var r = new Report { Day = g.Day, Title = $"商隊從{t.Name}回來了", Good = c.Lines.All(l => !l.Contains("被搶")) };
            r.Lines.Add($"賣出 {G.Money(c.Sold)}、買進 {G.Money(c.Spent)}、花費 {G.Money(c.Fees)}（車隊、通行稅、護衛）。");
            string got = string.Join("、", c.Cargo.Where(kv => kv.Value > 0).Select(kv => $"{NameOf(kv.Key)} {kv.Value}"));
            if (got.Length > 0) r.Lines.Add("帶回：" + got + "。");
            r.Lines.AddRange(c.Lines);
            g.Commerce.Reports.Insert(0, r);
            if (g.Commerce.Reports.Count > 30) g.Commerce.Reports.RemoveRange(30, g.Commerce.Reports.Count - 30);
            log.Add($"⛵ 商隊從{t.Name}回來了" + (got.Length > 0 ? $"，帶回 {got}" : "") + "。");
        }

        // ── 給機器人 ──
        /// <summary>機器人：條件到了就成立商會；有空的商隊就去最近能去的地方，把魔物素材賣掉、買回當地的特產</summary>
        public static void BotPlay(Game g)
        {
            if (g.Commerce == null)
            {
                if (WhyNotFound(g) == null && g.Gold > FoundGold + 20000) Found(g);
                return;
            }
            if (g.Commerce.Caravans.Count >= MaxCaravans(g)) return;
            var t = Abroad().Where(x => CanVisit(g, x)).OrderByDescending(x => x.CommerceLv).ThenBy(x => x.Days).FirstOrDefault();
            if (t == null || g.Gold < TripCost(t) * 3) return;
            int cap = Capacity(g);
            var outGoods = new Dictionary<string, int>();
            foreach (var m in Catalog.Data.Materials.Where(m => m.Dungeon >= 0).OrderByDescending(m => SellPrice(g, m.Id, t)))
            {
                int n = Math.Min(G.Get(g.Items, m.Id), cap - outGoods.Values.Sum());
                if (n > 0) outGoods[m.Id] = n;
            }
            var order = new Dictionary<string, int>();
            int budget = g.Gold / 4;
            foreach (var m in Catalog.Data.Materials.Where(m => Sells(m, t) && m.Regions.Count > 0))
            {
                int p = BuyPrice(g, m.Id, t);
                int n = Math.Min(5, Math.Min(cap - order.Values.Sum(), budget / Math.Max(1, p)));
                if (n <= 0) continue;
                order[m.Id] = n;
                budget -= n * p;
            }
            if (outGoods.Count == 0 && order.Count == 0) return;
            Send(g, t.Id, outGoods, order, 0);
        }
    }
}
