// 城鎮裡其他人的建設：領主用建設資金蓋公共建築，當地居民依人口自己蓋農地、畜牧場、雜貨店。
// 玩家可以捐款給領主的建設資金，或提案先蓋哪一項（信任度越高，領主越聽你的）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Builders
    {
        /// <summary>領主每天固定撥進建設資金的錢</summary>
        public const int LordBase = 400;

        public static int Count(Game g, string id) => g.Buildings.Count(b => b.Id == id);
        static int Built(Game g, string id) => g.Buildings.Count(b => b.Id == id && b.Building == 0);
        static int Houses(Game g) => Built(g, Data.House);

        /// <summary>領主蓋一項建設要花多少建設資金</summary>
        public static int ProjectCost(string id) => Data.Buildings[id].Gold * Data.K;

        /// <summary>這項建設現在需要嗎（領主會考慮蓋）；回傳 null 代表需要，否則是原因</summary>
        public static string WhyNotNeeded(Game g, string id)
        {
            var info = Data.Buildings[id];
            if (Count(g, id) >= info.Limit) return "已經蓋滿了";
            int houses = Houses(g), n = Count(g, id);
            switch (id)
            {
                case Data.Training: return g.Day >= 2 ? null : "還太早";
                case Data.Well: return houses >= 3 + 5 * n ? null : $"民宅 {3 + 5 * n} 間以上";
                case Data.Tower: return g.RaidsDefended >= 1 || g.Story.Chapter >= 3 ? (n == 0 || g.Stage >= n ? null : "城鎮要再大一點") : "鎮上還沒遇過突襲";
                case Data.Civic: return houses >= 6 ? null : "民宅 6 間以上";
                case Data.Park: return g.Stage >= 1 ? null : "城鎮規模到「鎮」";
                case Data.Depot: return g.Stage >= 1 ? null : "城鎮規模到「鎮」";
                case Data.Treasury: return houses >= 8 || g.Stage >= 1 ? null : "民宅 8 間以上";
            }
            return null;
        }

        /// <summary>每天撥進建設資金：固定撥款＋民宅的稅＋公會繳的稅的一半；有財務所 +20%</summary>
        public static int FundToday(Game g)
        {
            int houseTax = g.Buildings.Where(b => b.Id == Data.House && b.Building == 0).Sum(b => Data.HouseTax(b.Lv)) * Data.K;
            double n = LordBase + houseTax + g.LastTax * 0.5;
            if (Built(g, Data.Treasury) > 0) n *= 1.2;
            return (int)Math.Round(n);
        }

        // ── 玩家：捐款、提案 ──
        public static readonly int[] DonateSteps = { 100 * Data.K, 500 * Data.K };

        public static string WhyNotDonate(Game g, int amount) => g.Gold < amount ? "艾格爾不足" : null;

        /// <summary>捐款給領主的建設資金：每 4,000 艾格爾信任 +1（一天最多 +5）</summary>
        public static void Donate(Game g, int amount)
        {
            if (WhyNotDonate(g, amount) != null) return;
            g.Gold -= amount;
            g.LordFund += amount;
            Books.Out(g, Books.Donation, amount);
            double trust = Math.Min(5 - g.DonatedTrustToday, amount / (100.0 * Data.K));
            if (trust > 0)
            {
                Town.AddTrust(g, trust);
                g.DonatedTrustToday += trust;
            }
            G.AddLog(g, $"🤝 捐了 {G.Money(amount)} 給領主{Town.LordName}的建設資金。");
        }

        /// <summary>向領主提案：先蓋這一項。信任度 40 以上領主才會採納</summary>
        public static string WhyNotPropose(Game g, string id)
        {
            if (!Data.LordProjects.Contains(id)) return "領主不蓋這種建築";
            if (g.Trust < 40) return "信任度不足 40";
            return WhyNotNeeded(g, id);
        }

        public static void Propose(Game g, string id)
        {
            if (WhyNotPropose(g, id) != null) return;
            g.LordProject = id;
            G.AddLog(g, $"📜 向領主{Town.LordName}提案：先蓋{Data.Buildings[id].Name}。領主答應建設資金夠了就動工。");
        }

        /// <summary>領主下一項要蓋的建設（提案優先，其餘照固定順序）</summary>
        public static string NextProject(Game g)
        {
            if (g.LordProject != null && WhyNotNeeded(g, g.LordProject) == null) return g.LordProject;
            return Data.LordProjects.FirstOrDefault(id => WhyNotNeeded(g, id) == null);
        }

        // ── 每天 ──
        public static void Daily(Game g, List<string> log)
        {
            g.DonatedTrustToday = 0;
            g.LordFund += FundToday(g);
            // 領主：一天最多動工一項
            var next = NextProject(g);
            if (next != null && g.LordFund >= ProjectCost(next))
            {
                var spot = Town.FindSpot(g, next, edge: true);
                if (spot != null)
                {
                    g.LordFund -= ProjectCost(next);
                    Actions.Place(g, next, spot.Value.X, spot.Value.Y, Data.Buildings[next].Days, Data.OwnerLord);
                    if (g.LordProject == next) g.LordProject = null;
                    log.Add($"🏗️ 領主{Town.LordName}開始興建{Data.Buildings[next].Name}（{Txt(next)}）。");
                }
            }
            ResidentsBuild(g, log);
            RanchSells(g, log);
            FoodSells(g, log);
        }

        static string Txt(string id) => Data.Buildings[id].Desc(1);

        /// <summary>居民：人口夠了就蓋農地、畜牧場、雜貨店（每 3 天考慮一次，蓋在城鎮邊緣）</summary>
        static void ResidentsBuild(Game g, List<string> log)
        {
            if (g.Day % 3 != 1) return;
            int houses = Houses(g);
            string want = null;
            if (Count(g, Data.Farm) < Math.Min(Data.Buildings[Data.Farm].Limit, 1 + g.Stage) && houses >= 2 + 3 * Count(g, Data.Farm)) want = Data.Farm;
            else if (Count(g, Data.Ranch) < Math.Min(Data.Buildings[Data.Ranch].Limit, 1 + g.Stage) && houses >= 4 + 3 * Count(g, Data.Ranch)) want = Data.Ranch;
            else if (Count(g, Data.Store) < Math.Min(Data.Buildings[Data.Store].Limit, 1 + g.Stage / 2) && houses >= 6) want = Data.Store;
            if (want == null) return;
            var spot = Town.FindSpot(g, want, edge: true);
            if (spot == null) return;
            Actions.Place(g, want, spot.Value.X, spot.Value.Y, Data.Buildings[want].Days, Data.OwnerResidents);
            log.Add($"🏡 鎮上的居民開了一塊{Data.Buildings[want].Name}。");
        }

        /// <summary>畜牧場每天把 1～2 張獸皮賣給公會（公會有收購、付得起才賣）</summary>
        static void RanchSells(Game g, List<string> log)
        {
            int ranches = Built(g, Data.Ranch);
            if (ranches == 0) return;
            int price = Guild.PriceOf(g, Data.Hide);
            if (price <= 0) return;
            int n = ranches * (1 + (int)(G.Rand(g) * 2));
            n = Math.Min(n, g.Gold / Math.Max(1, price));
            if (n <= 0) return;
            g.Gold -= n * price;
            G.Give(g.Items, Data.Hide, n);
            Books.Out(g, Books.Buy, n * price);
            log.Add($"🐑 畜牧場賣了 {n} 張獸皮給公會（{G.Money(n * price)}）。");
        }

        /// <summary>
        /// 酒館要做乾糧時：農地每天賣 1～2 份小麥、畜牧場賣 1 份肉給公會（倉庫各最多囤 12、8 份，公會有收購、付得起才賣）
        /// </summary>
        static void FoodSells(Game g, List<string> log)
        {
            if (G.LevelOf(g, Data.Tavern) == 0 || g.CraftOff.Contains(Data.Tavern)) return;
            var parts = new List<string>();
            void Sell(string mat, int n, int cap)
            {
                if (!Data.Mats.ContainsKey(mat)) return;
                int price = Guild.PriceOf(g, mat);
                if (price <= 0) return;
                n = Math.Min(n, cap - G.Get(g.Items, mat));
                n = Math.Min(n, g.Gold / Math.Max(1, price));
                if (n <= 0) return;
                g.Gold -= n * price;
                G.Give(g.Items, mat, n);
                Books.Out(g, Books.Buy, n * price);
                parts.Add($"{Data.Mats[mat].Name} {n} 份（{G.Money(n * price)}）");
            }
            int farms = Built(g, Data.Farm), ranches = Built(g, Data.Ranch);
            if (farms > 0) Sell("wheat", farms * (1 + (int)(G.Rand(g) * 2)), 12);
            if (ranches > 0) Sell("meat", ranches, 8);
            if (parts.Count > 0) log.Add($"🌾 居民賣給公會：{string.Join("、", parts)}。");
        }

        // ── 效果 ──
        /// <summary>糧食供應比例（0～1.5）：農地、畜牧場供應，對上民宅與酒館、旅店的需求</summary>
        public static double FoodRatio(Game g)
        {
            double supply = 4 * Built(g, Data.Farm) + 2 * Built(g, Data.Ranch);
            double demand = 1 + Houses(g) + 2 * (G.LevelOf(g, Data.Tavern) + G.LevelOf(g, Data.Inn));
            return Math.Min(1.5, supply / demand);
        }

        /// <summary>酒館、旅店的生意倍率：糧食充足時食材便宜、菜色好（0.85～1.15）</summary>
        public static double FoodMul(Game g) => 0.85 + 0.2 * FoodRatio(g);

        /// <summary>居民消費倍率：水井、民務所、糧食供應增加，雜貨店分走一部分</summary>
        public static double ResidentMul(Game g) =>
            (1 + 0.1 * Built(g, Data.Well) + 0.1 * Built(g, Data.Civic)) * (0.8 + 0.3 * Math.Min(1, FoodRatio(g))) * Math.Pow(0.85, Built(g, Data.Store));

        /// <summary>城防塔樓：守兵戰力 +30%／座</summary>
        public static double GuardMul(Game g) => 1 + 0.3 * Built(g, Data.Tower);

        /// <summary>繁榮度加成：水井 +5、公園 +8、雜貨店 +4、其他領主建設 +3、居民的農地畜牧 +2</summary>
        public static int Prosperity(Game g) =>
            5 * Built(g, Data.Well) + 8 * Built(g, Data.Park) + 4 * Built(g, Data.Store)
            + 3 * (Built(g, Data.Tower) + Built(g, Data.Depot) + Built(g, Data.Treasury) + Built(g, Data.Civic) + Built(g, Data.Training))
            + 2 * (Built(g, Data.Farm) + Built(g, Data.Ranch));

        // ── 訓練場（守兵隊長的認可：第一章結尾可以付費使用；簽了城防協議打折、名額變多） ──
        public static bool TrainingOpen(Game g) => g.Story.Seen.Contains("ch1_end") && Built(g, Data.Training) > 0;
        /// <summary>受訓要花幾個遊戲小時（在訓練場裡，不能出去打怪）</summary>
        public const double TrainHours = 12;
        /// <summary>受訓結束後，經驗加成持續幾天</summary>
        public const double TrainedDays = 1.5;
        public static double TrainingDiscount(Game g) => g.Story.Flags.Contains("pact") ? 0.7 : 1;
        /// <summary>訓練效果：完成支線「守兵與傭兵」（旗標 drill）後，守兵一起操練，當場經驗 ×1.5、之後兩天的經驗加成 30% → 45%</summary>
        public static double TrainingMul(Game g) => g.Story.Flags.Contains("drill") ? 1.5 : 1;
        public static double TrainedBonus(Game g) => g.Story.Flags.Contains("drill") ? 0.45 : 0.3;
        /// <summary>同時能在訓練場的冒險者人數（守兵用剩的名額）</summary>
        public static int TrainingSlots(Game g) => g.Story.Flags.Contains("pact") ? 4 : 2;
    }
}
