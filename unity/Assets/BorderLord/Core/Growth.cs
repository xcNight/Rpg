// 長期成長（設計見 docs/guild-design.md 第二、十一節）：
// 公會等級（E→S）：完成的委託、聲望與守住的突襲累積點數；等級越高，能同時受理的委託越多、委託的報酬越好。
// 繁榮度與城鎮規模（村→鎮→城）：依民宅、店家、聲望計算；規模越大，領主蓋越多民宅、來登記的冒險者越多，也會有新的商人進駐。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Growth
    {
        // ── 公會等級 ──
        public static readonly string[] Ranks = { "E", "D", "C", "B", "A", "S" };
        static readonly int[] rankPoints = { 0, 40, 100, 200, 350, 550 };

        public static int Points(Game g) => g.Stats.QuestsDone * 4 + g.Fame + g.RaidsDefended * 10 + g.Cleared * 10;

        public static int RankIndex(Game g)
        {
            int p = Points(g), r = 0;
            for (int i = 0; i < rankPoints.Length; i++) if (p >= rankPoints[i]) r = i;
            return r;
        }

        public static string Rank(Game g) => Ranks[RankIndex(g)];

        /// <summary>升到下一級還要多少點（已經是 S 時回傳 0）</summary>
        public static int ToNext(Game g)
        {
            int r = RankIndex(g);
            return r + 1 < rankPoints.Length ? rankPoints[r + 1] - Points(g) : 0;
        }

        /// <summary>同時能受理幾個委託：E、D 是 3，之後每兩級多 1</summary>
        public static int ActiveMax(Game g) => 3 + RankIndex(g) / 2;

        /// <summary>委託報酬倍率：每級 +8%</summary>
        public static double RewardMul(Game g) => 1 + 0.08 * RankIndex(g);

        // ── 繁榮度與城鎮規模 ──
        public static int Prosperity(Game g)
        {
            int houses = g.Buildings.Count(b => b.Id == Data.House && b.Building == 0);
            int guild = g.Buildings.Count(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Building == 0 || b.Lv > 1));
            int merchant = g.Buildings.Count(b => Merchants.IsMerchant(b.Owner));
            return houses * 5 + guild * 8 + merchant * 6 + g.Fame / 2 + g.RaidsDefended * 3 + Builders.Prosperity(g);
        }

        public static readonly string[] Stages = { "村", "鎮", "城" };
        public static int Stage(Game g)
        {
            int p = Prosperity(g);
            return p >= 150 ? 2 : p >= 60 ? 1 : 0;
        }

        /// <summary>領主最多蓋幾間民宅：村 6、鎮 10、城 14</summary>
        public static int HouseLimit(Game g) => 6 + 4 * Stage(g);

        /// <summary>冒險者來訪的機率加成</summary>
        public static double VisitorBonus(Game g) => 0.1 * Stage(g) + (g.Buildings.Any(b => b.Id == Data.Park && b.Building == 0) ? 0.05 : 0);

        static readonly (string name, string title, string shop, double price, double buy)[] wanderers =
        {
            ("艾德溫", "香料商", Data.Tavern, 1.05, 0.45),
            ("露娜", "藥草商", Data.Apothecary, 0.95, 0.55),
            ("布魯諾", "旅店老闆", Data.Inn, 1.0, 0.4),
            ("茉兒", "裁縫", Data.Armor, 1.1, 0.5),
        };

        /// <summary>每天：城鎮規模變大時，有新的商人來開店（第二章之後）；規模變化寫進日誌</summary>
        /// <summary>電腦版：城鎮規模變大時，領主把城牆往外推，能蓋的範圍變大</summary>
        public static void Expand(Game g, List<string> log)
        {
            if (!g.BigMap) return;
            int want = Math.Min(World.MaxExpand, g.Stage);
            if (want <= g.Expand) return;
            g.Expand = want;
            log.Add($"🧱 領主{Town.LordName}下令把城牆往外推，霜溪鎮擴建了！可以蓋建築與鋪路的範圍變大。");
        }

        public static void Daily(Game g, List<string> log)
        {
            int stage = Stage(g);
            if (stage > g.Stage)
            {
                log.Add($"🏘️ 霜溪鎮的規模成長了：從「{Stages[g.Stage]}」變成「{Stages[stage]}」！領主會蓋更多民宅，也會有更多人來。");
                g.Stage = stage;
            }
            Expand(g, log);
            if (g.Story.Chapter < 3) return;
            int want = stage; // 鎮一位、城兩位
            int have = g.Merchants.Count(m => wanderers.Any(w => w.name == m.Name));
            if (have >= want || g.Day % 5 != 0) return;
            var pick = wanderers.FirstOrDefault(w => !g.Merchants.Any(m => m.Name == w.name) && !g.Story.Flags.Contains("left:" + w.name));
            if (pick.name == null) return;
            var mer = new Merchant { Id = g.NextId++, Name = pick.name, Title = pick.title, Rel = 10, Gold = 400 * Data.K, PriceMul = pick.price, BuyRate = pick.buy };
            g.Merchants.Add(mer);
            if (Merchants.OpenShop(g, mer, pick.shop) == null)
            {
                g.Merchants.Remove(mer);
                return;
            }
            log.Add($"🛒 {pick.title}{pick.name}看霜溪鎮越來越熱鬧，來開了一間{Data.Buildings[pick.shop].Name}。");
        }
    }
}
