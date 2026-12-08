// 土地與欠款：公會的店蓋在領主的土地上，預設每天付租金；也可以把地買下來，之後只付地產稅。
// 付不出的帳（租金、地產稅、維護費、稅金）會變成欠款；欠款拖太久或太多就破產：
// 「一般」難度破產後重整（店被查封、員工離開、信任大降），「嚴格」難度這一局就結束。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Finance
    {
        /// <summary>霜溪鎮一格土地的基本地價（開局最沒落時）</summary>
        public const int TileBase = 8000;
        /// <summary>租地：每天付地價的 0.5%</summary>
        public const double RentRate = 0.005;
        /// <summary>買下的地：每季付地價的 1% 地產稅（每天分攤）</summary>
        public const double PropertyRate = 0.01;
        /// <summary>欠款連續幾天就破產</summary>
        public const int ArrearsDaysMax = 7;

        /// <summary>欠款超過多少就直接破產：基本 3 萬，公會越大越高</summary>
        public static int ArrearsLimit(Game g) => 30000 + 10000 * Growth.RankIndex(g);

        // ── 地價 ──
        /// <summary>
        /// 一格土地的價值：城鎮越繁榮越貴（村 ×1、鎮 ×1.5、城 ×2），越靠近鎮中心越貴（邊緣約 ×0.8、中心約 ×1.5）
        /// </summary>
        public static int LandValue(Game g, int x, int y)
        {
            double cx = World.TownW / 2.0, cy = World.TownH / 2.0;
            double dist = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            double loc = Math.Max(0.8, 1.5 - dist / 12);
            return (int)Math.Round(TileBase * (1 + 0.5 * g.Stage) * loc / 100) * 100;
        }

        public static int PlotValue(Game g, Placed b) => World.PlacedCells(b.Id, b.X, b.Y).cells.Sum(c => LandValue(g, c.X, c.Y));

        /// <summary>要付租金的建築：公會自己的店（公會本身是領主借的舊倉庫，不收租），地還沒買下來</summary>
        public static bool Rented(Placed b) => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && !b.OwnLand;

        public static int RentPerDay(Game g, Placed b) => Rented(b) ? (int)Math.Round(PlotValue(g, b) * RentRate) : 0;
        public static int PropertyTaxPerDay(Game g, Placed b) =>
            b.Owner == Data.OwnerGuild && b.OwnLand ? (int)Math.Round(PlotValue(g, b) * PropertyRate / Data.DaysPerSeason) : 0;

        public static int RentToday(Game g) => g.Buildings.Sum(b => RentPerDay(g, b));
        public static int PropertyTaxToday(Game g) => g.Buildings.Sum(b => PropertyTaxPerDay(g, b));

        public static string WhyNotBuyLand(Game g, int uid)
        {
            var b = g.Buildings.FirstOrDefault(x => x.Uid == uid);
            if (b == null || b.Owner != Data.OwnerGuild || b.Id == Data.Guild) return "這不是公會的店";
            if (b.OwnLand) return "這塊地已經是公會的了";
            if (g.Gold < PlotValue(g, b)) return "艾格爾不足";
            return null;
        }

        public static void BuyLand(Game g, int uid)
        {
            if (WhyNotBuyLand(g, uid) != null) return;
            var b = g.Buildings.First(x => x.Uid == uid);
            int price = PlotValue(g, b);
            g.Gold -= price;
            Books.Out(g, Books.Land, price);
            b.OwnLand = true;
            G.AddLog(g, $"📜 向領主買下了{Data.Buildings[b.Id].Name}的土地（{G.Money(price)}），之後不用再付租金，只付地產稅。");
        }

        // ── 付帳與欠款 ──
        /// <summary>付一筆帳：錢不夠的部分記成欠款。回傳實際付了多少</summary>
        public static int Pay(Game g, int amount, string cat)
        {
            if (amount <= 0) return 0;
            int paid = Math.Min(Math.Max(0, g.Gold), amount);
            g.Gold -= paid;
            Books.Out(g, cat, paid);
            g.Arrears += amount - paid;
            return paid;
        }

        /// <summary>每天結算時先還舊的欠款</summary>
        public static void PayArrears(Game g)
        {
            if (g.Arrears <= 0) return;
            int paid = Math.Min(g.Gold, g.Arrears);
            g.Gold -= paid;
            g.Arrears -= paid;
            Books.Out(g, Books.ArrearsPaid, paid);
        }

        /// <summary>結算完：檢查欠款，太久或太多就破產</summary>
        public static void CheckBankruptcy(Game g, List<string> log)
        {
            if (g.Arrears <= 0)
            {
                g.ArrearsDays = 0;
                return;
            }
            g.ArrearsDays++;
            if (g.ArrearsDays >= ArrearsDaysMax || g.Arrears > ArrearsLimit(g))
            {
                Bankrupt(g, log);
                return;
            }
            log.Add($"⚠️ 公會欠款 {G.Money(g.Arrears)}（第 {g.ArrearsDays}／{ArrearsDaysMax} 天，或超過 {G.Money(ArrearsLimit(g))}）：還不出來就會破產。");
        }

        public static void Bankrupt(Game g, List<string> log)
        {
            g.Bankruptcies++;
            if (g.Hard)
            {
                log.Add($"💼 公會欠款 {G.Money(g.Arrears)} 還不出來，宣告破產。（嚴格模式：這一局結束）");
                g.Over = new Over { Won = false, Day = g.Day, Bankrupt = true };
                return;
            }
            // 一般模式：破產重整
            var shops = g.Buildings.Where(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild).ToList();
            foreach (var b in shops) g.Buildings.Remove(b);
            g.Applications.Clear();
            int workers = g.Workers.Count, scouts = g.Scouts.Count;
            g.Workers.Clear();
            g.Scouts.Clear();
            g.Crafting.Clear();
            g.Stock.Clear();
            int debt = g.Arrears;
            g.Arrears = 0;
            g.ArrearsDays = 0;
            g.Gold = Math.Max(g.Gold, 100 * Data.K);
            Town.AddTrust(g, -30);
            g.Fame = g.Fame * 4 / 5;
            log.Add($"💼 破產重整：公會欠下的 {G.Money(debt)} 由領主{Town.LordName}接手。代價是公會的 {shops.Count} 間店被查封、{workers + scouts} 位員工離開，領主的信任大降。只剩公會本身，從頭再來。");
        }
    }
}
