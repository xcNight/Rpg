// 外來商人（設計見 docs/guild-design.md 第九節，故事見 docs/guild-story.md 第二章）：
// 進駐開店、跟公會搶客人與素材；市集用地的三方談判（談判前可以私下勾結領主、和對手協調、派公會兵搗亂）；
// 合作分紅與收購。商人的店：建築的 Owner 是 "m:{商人 Id}"，有自己的價格，不用素材生產（貨從外地運來）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class Merchant
    {
        public int Id;
        public string Name, Title;
        /// <summary>和公會長的關係 −100～100</summary>
        public int Rel;
        /// <summary>商人的資金</summary>
        public int Gold;
        /// <summary>店的價格倍率</summary>
        public double PriceMul = 1;
        /// <summary>收購素材的價格（素材價值的比例）</summary>
        public double BuyRate = 0.5;
        /// <summary>競爭對手（會搶地）</summary>
        public bool Rival;
        /// <summary>和公會合夥：每天分公會一部分營收</summary>
        public bool Partner;
        /// <summary>今天的營收（每天結算後歸零）</summary>
        public int Sales;
        /// <summary>連續虧損的天數（經營不善時收購比較便宜）</summary>
        public int BadDays;
    }

    /// <summary>市集用地的談判</summary>
    public sealed class Talk
    {
        public int Merchant;
        /// <summary>用地（左上角與大小）</summary>
        public int X, Y, W, H;
        /// <summary>第幾天早上決定</summary>
        public int Day;
        /// <summary>私下送給領主的禮（艾格爾）</summary>
        public int Bribe;
        /// <summary>和對手談妥了（對手退出）</summary>
        public bool Deal;
        /// <summary>派人搗亂成功（對手的條件變差）</summary>
        public bool Sabotaged;
        /// <summary>已經嘗試過的私下行動（每種一次）</summary>
        public List<string> Tried = new List<string>();
        /// <summary>談判時公會的出價（贏了付給領主）</summary>
        public int Offer = 50 * Data.K;
    }

    public static class Merchants
    {
        public const string Prefix = "m:";
        public static bool IsMerchant(string owner) => owner != null && owner.StartsWith(Prefix);
        public static string OwnerOf(Merchant m) => Prefix + m.Id;
        public static Merchant ById(Game g, int id) => g.Merchants.FirstOrDefault(x => x.Id == id);
        public static Merchant Of(Game g, string owner) => IsMerchant(owner) && int.TryParse(owner.Substring(Prefix.Length), out int id) ? ById(g, id) : null;
        public static List<Placed> ShopsOf(Game g, Merchant m) => g.Buildings.Where(b => b.Owner == OwnerOf(m)).ToList();
        public static string OwnerName(Game g, string owner) => owner == Data.OwnerGuild ? "公會" : owner == Data.OwnerLord ? "領主" : owner == Data.OwnerResidents ? "居民" : Of(g, owner)?.Name ?? "商人";

        /// <summary>合夥時公會分到的營收比例</summary>
        public const double PartnerShare = 0.25;
        public const int PartnerCost = 150 * Data.K;
        /// <summary>每間店每級每天的開銷</summary>
        public const int ShopUpkeep = 3 * Data.K;
        /// <summary>談判前私下送禮、和對手協調的花費</summary>
        public const int BribeCost = 80 * Data.K, DealCost = 60 * Data.K;

        // ── 進駐 ──
        /// <summary>第二章開始時：流浪鐵匠瑪格與金秤商會的奧斯瓦德進駐</summary>
        public static void StoryArrivals(Game g)
        {
            if (g.Merchants.Count > 0) return;
            var gerda = new Merchant { Id = g.NextId++, Name = "瑪格", Title = "流浪鐵匠", Rel = 20, Gold = 300 * Data.K, PriceMul = 1.0, BuyRate = 0.5 };
            var marco = new Merchant { Id = g.NextId++, Name = "奧斯瓦德", Title = "金秤商會", Rel = -10, Gold = 900 * Data.K, PriceMul = 0.85, BuyRate = 0.6, Rival = true };
            g.Merchants.Add(gerda);
            g.Merchants.Add(marco);
            OpenShop(g, gerda, Data.Weapon);
            OpenShop(g, marco, Data.Armor);
            OpenShop(g, marco, Data.Tavern);
            G.AddLog(g, "🛒 流浪鐵匠瑪格與金秤商會的奧斯瓦德來到霜溪鎮開店。");
        }

        /// <summary>商人開店（領主直接批准；位置靠城鎮邊緣）</summary>
        public static Placed OpenShop(Game g, Merchant m, string id, Tile? at = null)
        {
            var spot = at ?? Town.FindSpot(g, id, edge: true);
            if (spot == null) return null;
            var p = Actions.Place(g, id, spot.Value.X, spot.Value.Y, 0, OwnerOf(m));
            return p;
        }

        // ── 給即時模擬：冒險者挑店 ──
        /// <summary>某種店的價格倍率（公會的店照公會的設定，商人的店照商人的）</summary>
        public static double PriceMul(Game g, Placed b)
        {
            var m = Of(g, b.Owner);
            return m != null ? m.PriceMul : Economy.PriceMul(g, b.Id);
        }

        /// <summary>這棟店對冒險者的吸引力：越便宜越好，商人的店也一樣</summary>
        public static double Appeal(Game g, Placed b)
        {
            double k = 1 / PriceMul(g, b);
            return Math.Max(0.15, Math.Min(2.5, k * k));
        }

        /// <summary>商人收購一袋素材願意付多少</summary>
        public static int Offer(Merchant m, Dictionary<string, int> bag) => bag.Sum(kv => (int)Math.Floor(Data.Mats[kv.Key].Value * m.BuyRate) * kv.Value);

        /// <summary>冒險者在商人的店裡花錢</summary>
        public static void Earn(Game g, Merchant m, int amount)
        {
            m.Gold += amount;
            m.Sales += amount;
        }

        // ── 每天 ──
        public static void Daily(Game g, List<string> log)
        {
            foreach (var m in g.Merchants.ToList())
            {
                var shops = ShopsOf(g, m);
                int cost = shops.Sum(b => ShopUpkeep * b.Lv);
                m.Gold -= cost;
                if (m.Partner && m.Sales > 0)
                {
                    int share = (int)Math.Round(m.Sales * PartnerShare);
                    m.Gold -= share;
                    g.Gold += share;
                    g.Stats.Income += share;
                    log.Add($"🤝 和{m.Name}合夥的分紅：{G.Money(share)}。");
                }
                m.BadDays = m.Sales < cost ? m.BadDays + 1 : 0;
                m.Sales = 0;
                // 錢用光就收店離開
                if (m.Gold < -200 * Data.K || (shops.Count == 0 && !m.Rival))
                {
                    Leave(g, m, $"{m.Title}{m.Name}經營不下去，收店離開了霜溪鎮。");
                    continue;
                }
            }
            // 有對手商人時，領主每 15 天開放一塊市集用地
            if (g.Talk == null && g.Merchants.Any(m => m.Rival) && g.Day % 15 == 0) StartTalk(g, g.Merchants.First(m => m.Rival), log);
            ResolveTalk(g, log);
        }

        public static void Leave(Game g, Merchant m, string text)
        {
            g.Buildings.RemoveAll(b => b.Owner == OwnerOf(m));
            g.Merchants.Remove(m);
            g.Story.Flags.Add("left:" + m.Name);
            if (g.Talk != null && g.Talk.Merchant == m.Id) g.Talk = null;
            G.AddLog(g, "🛒 " + text);
        }

        // ── 合作與收購 ──
        public static string WhyNotPartner(Game g, int id)
        {
            var m = ById(g, id);
            if (m == null) return "沒有這位商人";
            if (m.Partner) return "已經合夥了";
            if (m.Rel < 30) return "關係還不夠好（需要 30）";
            if (g.Gold < PartnerCost) return "艾格爾不足";
            return null;
        }

        /// <summary>合夥：出資 PartnerCost 艾格爾，之後每天分到商人營收的 25%</summary>
        public static void Partner(Game g, int id)
        {
            if (WhyNotPartner(g, id) != null) return;
            var m = ById(g, id);
            g.Gold -= PartnerCost;
            m.Gold += PartnerCost;
            m.Partner = true;
            m.Rel = Math.Min(100, m.Rel + 10);
            G.AddLog(g, $"🤝 和{m.Title}{m.Name}合夥了，之後每天分到營收的 {PartnerShare:P0}。");
        }

        /// <summary>收購價：建築的造價，關係好、對方經營不善時比較便宜</summary>
        public static int BuyoutPrice(Game g, Placed b)
        {
            var m = Of(g, b.Owner);
            int value = Enumerable.Range(1, b.Lv).Sum(lv => Data.BuildCost(b.Id, lv).Gold);
            double k = 1.4 - (m?.Rel ?? 0) / 200.0 - (m != null && m.BadDays >= 3 ? 0.4 : 0);
            return (int)Math.Round(value * Math.Max(0.5, k));
        }

        public static string WhyNotBuyout(Game g, int uid)
        {
            var b = g.Buildings.FirstOrDefault(x => x.Uid == uid);
            if (b == null || !IsMerchant(b.Owner)) return "不是商人的店";
            if (G.BuildingsOf(g, b.Id).Count(x => x.Owner == Data.OwnerGuild) >= Data.Buildings[b.Id].Limit) return "公會已經有這種店了";
            var m = Of(g, b.Owner);
            if (m != null && m.Rival && m.Rel < 0 && m.BadDays < 3) return "對方不肯賣";
            if (g.Gold < BuyoutPrice(g, b)) return "艾格爾不足";
            return null;
        }

        public static void Buyout(Game g, int uid)
        {
            if (WhyNotBuyout(g, uid) != null) return;
            var b = g.Buildings.First(x => x.Uid == uid);
            var m = Of(g, b.Owner);
            int price = BuyoutPrice(g, b);
            g.Gold -= price;
            if (m != null) m.Gold += price;
            b.Owner = Data.OwnerGuild;
            g.Story.Flags.Add("acquired");
            G.AddLog(g, $"🏪 用 {G.Money(price)}收購了{m?.Name}的{Data.Buildings[b.Id].Name}。");
        }

        // ── 市集用地的三方談判 ──
        public const int TalkDays = 2;
        public static readonly int[] OfferSteps = { 0, 50 * Data.K, 100 * Data.K, 200 * Data.K, 300 * Data.K };

        public static void StartTalk(Game g, Merchant rival, List<string> log)
        {
            // 用地：公會附近、能放 2×2 店的 3×3 空地
            Tile? spot = null;
            var (bx0, by0, bx1, by1) = World.Bounds(g.Expand);
            for (int y = by0; y <= by1 - 2 && spot == null; y++)
                for (int x = bx0; x <= bx1 - 2 && spot == null; x++)
                {
                    var t = new Tile(x, y);
                    if (PlotFree(g, t, 3, 3)) spot = t;
                }
            var near = Town.FindSpot(g, Data.Weapon);
            if (near != null && PlotFree(g, near.Value, 2, 3)) spot = near;
            if (spot == null) return;
            g.Talk = new Talk { Merchant = rival.Id, X = spot.Value.X, Y = spot.Value.Y, W = 2, H = 3, Day = g.Day + TalkDays };
            log.Add($"📜 領主{Town.LordName}開放了一塊市集用地，{rival.Name}也想要。第 {g.Talk.Day} 天早上三方談判。");
        }

        static bool PlotFree(Game g, Tile t, int w, int h)
        {
            var occ = World.Occupancy(Town.Reserved(g));
            for (int y = t.Y; y < t.Y + h; y++)
                for (int x = t.X; x < t.X + w; x++)
                    if (!World.InTown(x, y, g.Expand) || World.IsExitPath(x, y) || occ[World.TileIndex(x, y)] != 0) return false;
            return true;
        }

        public static string WhyNotPrivate(Game g, string action)
        {
            var t = g.Talk;
            if (t == null) return "現在沒有談判";
            if (t.Deal) return "已經和對手談妥了";
            if (t.Tried.Contains(action)) return "這件事已經做過了";
            var m = ById(g, t.Merchant);
            switch (action)
            {
                case "bribe": return g.Gold < BribeCost ? $"艾格爾不足（要 {G.Money(BribeCost)}）" : null;
                case "deal": return g.Gold < DealCost ? $"艾格爾不足（要 {G.Money(DealCost)}）" : null;
                case "sabotage":
                    if (!g.Members.Any(x => x.Soldier && !G.BusyIds(g).Contains(x.Id))) return "需要一位在鎮上的公會兵";
                    return null;
            }
            return "不能這樣做";
        }

        /// <summary>私下行動：bribe 送禮給領主、deal 和對手協調、sabotage 派公會兵搗亂。回傳結果文字</summary>
        public static string Private(Game g, string action)
        {
            if (WhyNotPrivate(g, action) != null) return null;
            var t = g.Talk;
            var m = ById(g, t.Merchant);
            t.Tried.Add(action);
            switch (action)
            {
                case "bribe":
                    g.Gold -= BribeCost;
                    t.Bribe += BribeCost;
                    return $"你私下送了 {G.Money(BribeCost)}的禮給領主。談判時會比較有利……如果沒被發現的話。";
                case "deal":
                    if (m.Rel >= 10 || G.Rand(g) < 0.3)
                    {
                        g.Gold -= DealCost;
                        m.Gold += DealCost;
                        m.Rel = Math.Min(100, m.Rel + 10);
                        t.Deal = true;
                        return $"你付了 {G.Money(DealCost)}，{m.Name}答應退出這塊地的爭奪。";
                    }
                    m.Rel = Math.Max(-100, m.Rel - 5);
                    return $"{m.Name}笑著拒絕了：「這塊地，我要定了。」";
                default:
                {
                    int soldiers = g.Members.Count(x => x.Soldier && !G.BusyIds(g).Contains(x.Id));
                    if (G.Rand(g) < 0.45 + 0.1 * soldiers)
                    {
                        t.Sabotaged = true;
                        m.Gold = Math.Max(0, m.Gold - 80 * Data.K);
                        m.Rel = Math.Max(-100, m.Rel - 25);
                        if (G.Rand(g) < 0.3)
                        {
                            Town.AddTrust(g, -10);
                            g.Fame = Math.Max(0, g.Fame - 5);
                            return $"公會兵弄壞了{m.Name}的貨車，但被守兵看到了！領主的信任與公會的聲望都下降了。";
                        }
                        return $"公會兵趁夜弄壞了{m.Name}的貨車，對方的籌碼變少了。";
                    }
                    m.Rel = Math.Max(-100, m.Rel - 15);
                    return $"公會兵沒能得手，{m.Name}的人提高了警覺。";
                }
            }
        }

        public static void SetOffer(Game g, int offer)
        {
            if (g.Talk == null || !OfferSteps.Contains(offer)) return;
            g.Talk.Offer = offer;
        }

        /// <summary>雙方的籌碼（給介面看大概）</summary>
        public static double GuildScore(Game g, Talk t) => t.Offer / (50.0 * Data.K) + g.Trust / 25.0 + t.Bribe / (40.0 * Data.K);
        public static double RivalScore(Game g, Talk t)
        {
            var m = ById(g, t.Merchant);
            if (m == null) return 0;
            return Math.Min(4, Math.Max(0, m.Gold) / (200.0 * Data.K)) + 1.5 - (t.Sabotaged ? 2 : 0);
        }

        /// <summary>談判當天早上：決定用地給誰</summary>
        static void ResolveTalk(Game g, List<string> log)
        {
            var t = g.Talk;
            if (t == null || g.Day < t.Day) return;
            g.Talk = null;
            var m = ById(g, t.Merchant);
            g.Story.Flags.Add("market_done");
            // 送禮被發現
            if (t.Bribe > 0 && G.Rand(g) < 0.2)
            {
                Town.AddTrust(g, -15);
                g.Fame = Math.Max(0, g.Fame - 4);
                t.Bribe = 0;
                log.Add($"⚠️ 你私下送禮的事被人說了出去，領主{Town.LordName}很不高興。");
            }
            bool win = m == null || t.Deal || GuildScore(g, t) + G.Rand(g) > RivalScore(g, t) + G.Rand(g);
            if (win)
            {
                int pay = Math.Min(t.Offer, g.Gold);
                g.Gold -= pay;
                g.Plots.Add(new Tile(t.X, t.Y));
                g.Story.Flags.Add("market_won");
                log.Add($"📜 三方談判：市集用地交給公會（付給領主 {G.Money(pay)}）。在這塊地上申請的建築會直接通過。");
                if (m != null && !t.Deal) m.Rel = Math.Max(-100, m.Rel - 10);
            }
            else
            {
                var shop = new[] { Data.Apothecary, Data.Inn, Data.Weapon, Data.Tavern, Data.Armor }.FirstOrDefault(id => !ShopsOf(g, m).Any(b => b.Id == id)) ?? Data.Apothecary;
                if (World.WhyNotPlace(g.Buildings, shop, t.X, t.Y, g.Expand) == null) OpenShop(g, m, shop, new Tile(t.X, t.Y));
                log.Add($"📜 三方談判：領主把市集用地給了{m.Name}，他在那裡開了一間{Data.Buildings[shop].Name}。");
            }
        }

        /// <summary>公會贏來的用地（左上角，2×3）：申請蓋在這裡的建築直接通過</summary>
        public static bool InGuildPlot(Game g, string id, int x, int y)
        {
            var cells = World.PlacedCells(id, x, y).cells;
            foreach (var p in g.Plots)
                if (cells.All(c => c.X >= p.X && c.X < p.X + 2 && c.Y >= p.Y && c.Y < p.Y + 3)) return true;
            return false;
        }
    }
}
