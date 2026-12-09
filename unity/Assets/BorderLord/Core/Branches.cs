// 第二版第五階段（5b）：在外地擺攤、開分會。
// 外地不做即時模擬：每天結帳時依城鎮的繁榮度、知名度與庫存結算當天的生意，記進每日紀錄（報表、歷史報表用）。
// - 攤位：便宜、貨少、要雇人顧；可以先打知名度。
// - 分會：商會 2 級以上才能開，貨架大、客人多；分會等級 1～3 決定貨架與客流。
// - 貨由商隊送去：組商隊時勾「交給當地的攤位／分會」，帶去的素材、道具和裝備就放上當地的貨架。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    /// <summary>一天的生意紀錄</summary>
    public sealed class OutpostDay
    {
        public int Day, Sales, Cost, Sold, Customers, Stock;
    }

    /// <summary>白帆商會在某座城鎮的據點：攤位或分會</summary>
    public sealed class Outpost
    {
        public string Town;
        /// <summary>0 是攤位，1～3 是分會等級</summary>
        public int Lv;
        public int Opened;
        /// <summary>知名度 0～100：客人多寡</summary>
        public double Fame = 5;
        /// <summary>貨架：素材、道具（數量）</summary>
        public Dictionary<string, int> Stock = new Dictionary<string, int>();
        /// <summary>貨架：裝備（一件件）</summary>
        public List<Gear> Gear = new List<Gear>();
        /// <summary>每日紀錄（最新的在最後，最多 120 天）</summary>
        public List<OutpostDay> History = new List<OutpostDay>();
        public int TotalSales, TotalCost;
    }

    public static class Branches
    {
        public const int StallCost = 100 * Data.K, BranchCost = 1000 * Data.K;
        public const int KeepDays = 120;

        public static string KindName(Outpost o) => o.Lv == 0 ? "攤位" : $"分會（{o.Lv} 級）";
        public static Outpost At(Game g, string town) => g.Commerce?.Outposts.FirstOrDefault(o => o.Town == town);

        /// <summary>貨架上限（件數）</summary>
        public static int Cap(Outpost o) => o.Lv == 0 ? 15 : 40 * o.Lv;
        /// <summary>每天的開銷：攤位是顧攤的人；分會是租金＋店員</summary>
        public static int DailyCost(Outpost o, TownDef t) => o.Lv == 0 ? (10 + 3 * t.Prosperity) * Data.K : (30 + 10 * t.Prosperity) * o.Lv * Data.K;
        /// <summary>同時能有幾個據點（攤位＋分會）</summary>
        public static int MaxOutposts(Game g) => g.Commerce == null ? 0 : g.Commerce.Lv + 1;

        public static int Count(Outpost o) => o.Stock.Values.Sum() + o.Gear.Count;

        // ── 開設、升級、收掉 ──
        public static string WhyNotStall(Game g, string town)
        {
            if (g.Commerce == null) return "還沒成立商會";
            var t = Commerce.Town(town);
            if (t == null || !Commerce.CanVisit(g, t)) return "商會還不能到這座城鎮";
            if (At(g, town) != null) return "這裡已經有據點了";
            if (g.Commerce.Outposts.Count >= MaxOutposts(g)) return $"商會 {g.Commerce.Lv} 級最多 {MaxOutposts(g)} 個據點";
            if (g.Gold < StallCost) return "艾格爾不足";
            return null;
        }

        public static void OpenStall(Game g, string town)
        {
            if (WhyNotStall(g, town) != null) return;
            g.Gold -= StallCost;
            Books.Out(g, Books.Branch, StallCost);
            g.Commerce.Outposts.Add(new Outpost { Town = town, Opened = g.Day });
            Rivals.OnOutpost(g, town);
            G.AddLog(g, $"⛺ 白帆商會在{Commerce.Town(town).Name}擺了攤位（{G.Money(StallCost)}）。用商隊把貨送過去就能開始賣。");
        }

        public static int UpgradeCost(Outpost o) => BranchCost * (o.Lv + 1);

        public static string WhyNotUpgrade(Game g, string town)
        {
            var o = At(g, town);
            if (o == null) return "這裡還沒有據點";
            if (o.Lv >= 3) return "分會已經是最高等級";
            if (g.Commerce.Lv < 2 + o.Lv) return $"商會要 {2 + o.Lv} 級";
            if (o.Fame < 20 + 20 * o.Lv) return $"當地的知名度要 {20 + 20 * o.Lv}（現在 {o.Fame:0}）";
            if (g.Gold < UpgradeCost(o)) return "艾格爾不足";
            return null;
        }

        public static void Upgrade(Game g, string town)
        {
            if (WhyNotUpgrade(g, town) != null) return;
            var o = At(g, town);
            int cost = UpgradeCost(o);
            g.Gold -= cost;
            Books.Out(g, Books.Branch, cost);
            o.Lv++;
            G.AddLog(g, o.Lv == 1 ? $"🏠 白帆商會在{Commerce.Town(town).Name}開了分會！" : $"🏠 {Commerce.Town(town).Name}的分會升到 {o.Lv} 級。");
        }

        /// <summary>收掉據點：貨架上的東西賤價處理（素材照當地收購價的一半）</summary>
        public static void Close(Game g, string town)
        {
            var o = At(g, town);
            if (o == null) return;
            var t = Commerce.Town(town);
            int back = o.Stock.Sum(kv => Commerce.SellPrice(g, kv.Key, t) / 2 * kv.Value) + o.Gear.Sum(x => x.Price / 3);
            g.Gold += back;
            if (back > 0) Books.In(g, Books.BranchSales, back);
            g.Commerce.Outposts.Remove(o);
            G.AddLog(g, $"白帆商會收掉了{t.Name}的{KindName(o)}，貨賤價處理拿回 {G.Money(back)}。");
        }

        // ── 價格與生意 ──
        /// <summary>在外地零售一份素材或道具的價格：比當地收購價高三成（道具照霜溪鎮的價格加路程）</summary>
        public static int RetailPrice(Game g, string id, TownDef t)
        {
            if (id == Data.Potion) return (int)Math.Round(Data.PotionPrice * (1.2 + 0.05 * t.Days));
            if (id == Data.HiPotion) return (int)Math.Round(Data.HiPotionPrice * (1.2 + 0.05 * t.Days));
            if (id == Data.Ration) return (int)Math.Round(Data.RationPrice * (1.2 + 0.05 * t.Days));
            return (int)Math.Round(Commerce.SellPrice(g, id, t) * 1.3);
        }

        /// <summary>在外地賣一件裝備的價格：建議售價 × (1 + 0.05 × 路程) × 繁榮度係數</summary>
        public static int GearPrice(Gear x, TownDef t) => (int)Math.Round(x.Price * (1 + 0.05 * t.Days) * (0.9 + 0.05 * t.Prosperity));

        /// <summary>今天大約會來幾位客人</summary>
        public static double Customers(Outpost o, TownDef t) => (2 + 2 * t.Prosperity) * (o.Lv == 0 ? 0.5 : o.Lv) * (0.4 + o.Fame / 100);

        /// <summary>每天結帳時：各據點做一天生意、付開銷、記一筆紀錄</summary>
        public static void Daily(Game g, List<string> log)
        {
            if (g.Commerce == null) return;
            int totalSales = 0, totalCost = 0;
            foreach (var o in g.Commerce.Outposts)
            {
                var t = Commerce.Town(o.Town);
                if (t == null) continue;
                double expect = Customers(o, t) * Rivals.CustomerMul(g, o.Town);
                int customers = (int)Math.Floor(expect + G.Rand(g));
                int sales = 0, sold = 0;
                for (int i = 0; i < customers && Count(o) > 0; i++)
                {
                    // 七成的客人會買東西；裝備和素材道具照貨架上的件數挑
                    if (G.Rand(g) >= 0.7) continue;
                    int n = Count(o);
                    int pick = (int)(G.Rand(g) * n);
                    if (pick < o.Gear.Count)
                    {
                        var x = o.Gear[pick];
                        o.Gear.RemoveAt(pick);
                        sales += GearPrice(x, t);
                    }
                    else
                    {
                        pick -= o.Gear.Count;
                        string id = null;
                        foreach (var kv in o.Stock.Where(kv => kv.Value > 0))
                        {
                            if (pick < kv.Value) { id = kv.Key; break; }
                            pick -= kv.Value;
                        }
                        if (id == null) continue;
                        o.Stock[id]--;
                        if (o.Stock[id] <= 0) o.Stock.Remove(id);
                        sales += RetailPrice(g, id, t);
                    }
                    sold++;
                    o.Fame = Math.Min(100, o.Fame + 0.6);
                }
                if (Count(o) == 0) o.Fame = Math.Max(0, o.Fame - 1.5); // 沒貨，客人慢慢忘記
                int tax = (int)Math.Round(sales * t.Toll);
                sales -= tax;
                int cost = DailyCost(o, t);
                totalSales += sales;
                totalCost += cost;
                o.TotalSales += sales;
                o.TotalCost += cost;
                o.History.Add(new OutpostDay { Day = g.Day, Sales = sales, Cost = cost, Sold = sold, Customers = customers, Stock = Count(o) });
                if (o.History.Count > KeepDays) o.History.RemoveAt(0);
            }
            if (totalSales > 0)
            {
                g.Gold += totalSales;
                Books.In(g, Books.BranchSales, totalSales);
            }
            if (totalCost > 0) Finance.Pay(g, totalCost, Books.Branch);
            if (totalSales > 0 || totalCost > 0) log.Add($"🏠 外地的攤位與分會：營收 {G.Money(totalSales)}、開銷 {G.Money(totalCost)}。");
        }

        /// <summary>商隊把貨交給當地據點（放不下的照市場價賣掉）。回傳市場賣掉的金額</summary>
        public static void Deliver(Game g, Caravan c, TownDef t)
        {
            var o = At(g, t.Id);
            if (o == null) return;
            foreach (var x in c.GearOut.ToList())
            {
                if (Count(o) >= Cap(o)) break;
                o.Gear.Add(x);
                c.GearOut.Remove(x);
            }
            foreach (var k in c.Out.Keys.ToList())
            {
                int room = Cap(o) - Count(o);
                int n = Math.Min(room, c.Out[k]);
                if (n <= 0) continue;
                G.Give(o.Stock, k, n);
                c.Out[k] -= n;
            }
            c.Lines.Add($"貨交給了{t.Name}的{KindName(o)}（貨架 {Count(o)}／{Cap(o)}）。");
        }

        /// <summary>最近 n 天的合計</summary>
        public static (int sales, int cost, int sold) Recent(Outpost o, int days)
        {
            var h = o.History.Skip(Math.Max(0, o.History.Count - days)).ToList();
            return (h.Sum(d => d.Sales), h.Sum(d => d.Cost), h.Sum(d => d.Sold));
        }
    }
}
