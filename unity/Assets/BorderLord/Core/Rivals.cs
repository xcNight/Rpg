// 第二版第五階段（5c）：電腦控制的商會（需求 R-8）。用規則寫的行為，個性照 guild-story.md 第八節第 3 點。
// - 金秤商會（王都）：積極擴張、殺價；第二章帳冊的選擇決定一開始的關係。
// - 藍錨商會（梅瑞亞港區）：保守、高價，只在港口與大城開店；白帆商會做大（3 級）後開始提防你。
// - 灰石商會（卡爾德）：穩健、公道、偏友善，跟著礦場和商路走；你和金秤走太近會不高興。
// 關係 −100～100：會影響外地據點的客人、跑商的賣價，關係很差時會被挖角；關係好（50 以上）時互不搶客。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class RivalGuild
    {
        public string Id, Name, Home;
        /// <summary>和白帆商會的關係 −100～100</summary>
        public int Rel;
        /// <summary>有據點的城鎮</summary>
        public List<string> Towns = new List<string>();
        /// <summary>上次送禮的日子（10 天一次）</summary>
        public int GiftDay = -99;
        /// <summary>上次搞小動作的日子</summary>
        public int SabotageDay = -99;
    }

    public static class Rivals
    {
        public const string Goldscale = "goldscale", Blueanchor = "blueanchor", Greystone = "greystone";
        public const int GiftCost = 500 * Data.K, GiftRel = 10, GiftEvery = 10;
        /// <summary>關係到這個值以上：互不搶客；這個值以下：會搞小動作</summary>
        public const int Friendly = 50, Hostile = -50;

        public static RivalGuild Of(Game g, string id) => g.Rivals?.FirstOrDefault(r => r.Id == id);
        public static int Rel(Game g, string id) => Of(g, id)?.Rel ?? 0;

        /// <summary>個性說明（介面用）</summary>
        public static string Style(string id) =>
            id == Goldscale ? "積極擴張、殺價搶客；什麼都賣" :
            id == Blueanchor ? "保守、走高價；只在港口和大城開店，主力是海外貨" :
            "穩健、價格公道；跟著礦場和商路走，主力是礦石與金屬";

        /// <summary>商會成立時建立三個電腦商會；一開始的關係看第二章帳冊的選擇</summary>
        public static void Init(Game g)
        {
            if (g.Rivals != null) return;
            var f = g.Story.Flags;
            int gold = f.Contains("exposed") ? -40 : f.Contains("secret_deal") ? 30 : f.Contains("bought_marco") ? -15 : -10;
            g.Rivals = new List<RivalGuild>
            {
                new RivalGuild { Id = Goldscale, Name = "金秤商會", Home = "sola", Rel = gold, Towns = { "sola", "moran", "serva" } },
                new RivalGuild { Id = Blueanchor, Name = "藍錨商會", Home = "meria", Rel = 0, Towns = { "meria", "serva" } },
                new RivalGuild { Id = Greystone, Name = "灰石商會", Home = "kald", Rel = 15, Towns = { "kald", "hamlets" } },
            };
        }

        public static void AddRel(Game g, string id, int n, string why = null)
        {
            var r = Of(g, id);
            if (r == null || n == 0) return;
            int before = r.Rel;
            r.Rel = Math.Max(-100, Math.Min(100, r.Rel + n));
            if (why != null && r.Rel != before) G.AddLog(g, $"{(n > 0 ? "🤝" : "⚠️")} {r.Name}：{why}（關係 {(n > 0 ? "+" : "")}{n}）");
        }

        /// <summary>這座城鎮有哪些電腦商會</summary>
        public static IEnumerable<RivalGuild> In(Game g, string town) => g.Rivals?.Where(r => r.Towns.Contains(town)) ?? Enumerable.Empty<RivalGuild>();

        /// <summary>外地據點的客人倍率：同城的電腦商會會搶客（關係好就不搶）</summary>
        public static double CustomerMul(Game g, string town)
        {
            double mul = 1;
            foreach (var r in In(g, town))
            {
                if (r.Rel >= Friendly) continue;
                mul *= r.Id == Goldscale ? (r.Rel <= Hostile ? 0.65 : 0.75) : 0.9;
            }
            return mul;
        }

        /// <summary>跑商的賣價倍率：金秤在的城鎮、關係不好時會壓價</summary>
        public static double SellMul(Game g, string town)
        {
            var r = Of(g, Goldscale);
            return r != null && r.Rel < 0 && r.Towns.Contains(town) ? (r.Rel <= Hostile ? 0.9 : 0.95) : 1;
        }

        // ── 玩家的行為 ──
        /// <summary>白帆商會在某座城鎮擺攤或開分會</summary>
        public static void OnOutpost(Game g, string town)
        {
            foreach (var r in In(g, town).ToList())
                AddRel(g, r.Id, r.Id == Goldscale ? -8 : -4, $"白帆商會到{Commerce.Town(town)?.Name}搶生意");
        }

        /// <summary>商隊在某座城鎮交易：向對方主力商品採購會變友好；在金秤的地盤大量賣貨會被記恨</summary>
        public static void OnTrade(Game g, string town, Dictionary<string, int> bought, int sold)
        {
            foreach (var r in In(g, town).ToList())
            {
                int n = bought.Where(kv => Catalog.Material(kv.Key) is MaterialDef m && Deals(r.Id, m)).Sum(kv => kv.Value);
                if (n >= 5) AddRel(g, r.Id, 2, $"白帆商會在{Commerce.Town(town)?.Name}向我們進貨");
            }
            if (sold >= 20000 && Of(g, Goldscale)?.Towns.Contains(town) == true) AddRel(g, Goldscale, -2, $"白帆商會在{Commerce.Town(town)?.Name}大量賣貨");
        }

        /// <summary>這個商會的主力商品</summary>
        public static bool Deals(string id, MaterialDef m) =>
            id == Greystone ? m.Category == "礦石" || m.Category == "寶石" :
            id == Blueanchor ? m.Regions.Contains("潮痕海岸") || m.Regions.Contains("梅瑞亞自由聯邦") :
            true;

        public static string WhyNotGift(Game g, string id)
        {
            var r = Of(g, id);
            if (r == null) return "還沒有往來";
            if (g.Day - r.GiftDay < GiftEvery) return $"{GiftEvery} 天只能送一次";
            if (r.Rel >= 100) return "關係已經最好了";
            if (g.Gold < GiftCost) return "艾格爾不足";
            return null;
        }

        public static void Gift(Game g, string id)
        {
            if (WhyNotGift(g, id) != null) return;
            var r = Of(g, id);
            g.Gold -= GiftCost;
            Books.Out(g, Books.Other, GiftCost);
            r.GiftDay = g.Day;
            AddRel(g, id, GiftRel, "收下了白帆商會的禮物");
            // 灰石和金秤不對盤：你和金秤走太近，灰石會不高興
            if (id == Goldscale && r.Rel >= Friendly) AddRel(g, Greystone, -3, "看不慣白帆商會和金秤走得太近");
        }

        // ── 每天：擴張、關係回穩、小動作 ──
        public static void Daily(Game g, List<string> log)
        {
            if (g.Commerce == null) return;
            Init(g);
            var c = g.Commerce;
            // 藍錨：白帆商會做大（3 級）之後才注意到你，開始提防
            if (c.Lv >= 3 && !g.Story.Flags.Contains("blueanchor_wary"))
            {
                g.Story.Flags.Add("blueanchor_wary");
                AddRel(g, Blueanchor, -20, "知道白帆商會重新站起來了，開始提防你");
            }
            foreach (var r in g.Rivals)
            {
                // 關係慢慢回到原點（每 5 天往 0 靠 1 點）
                if (g.Day % 5 == 0 && r.Rel != 0) r.Rel += r.Rel > 0 ? -1 : 1;
                // 每 6 天考慮擴張一次
                if (g.Day % 6 == 0) Expand(g, r, log);
                // 關係很差：金秤挖角你店裡的人（每 12 天最多一次）
                if (r.Id == Goldscale && r.Rel <= Hostile && g.Day - r.SabotageDay >= 12 && G.Rand(g) < 0.4) Poach(g, r, log);
            }
        }

        static void Expand(Game g, RivalGuild r, List<string> log)
        {
            var mine = new HashSet<string>(g.Commerce.Outposts.Select(o => o.Town));
            var options = Commerce.Abroad().Where(t => !r.Towns.Contains(t.Id)).Where(t =>
                r.Id == Goldscale ? t.CommerceLv <= 4 :
                r.Id == Blueanchor ? t.Prosperity >= 4 :
                t.Wants.Contains("礦石") || t.Region == "刺寒山原").ToList();
            if (options.Count == 0) return;
            double chance = r.Id == Goldscale ? 0.35 : r.Id == Blueanchor ? 0.08 : 0.15;
            if (G.Rand(g) >= chance) return;
            // 金秤專挑白帆有據點、又不友好的地方
            var pick = r.Id == Goldscale && r.Rel < Friendly && options.Any(t => mine.Contains(t.Id))
                ? options.First(t => mine.Contains(t.Id))
                : options[(int)(G.Rand(g) * options.Count)];
            r.Towns.Add(pick.Id);
            if (mine.Contains(pick.Id) && r.Rel < Friendly) log.Add($"🏪 {r.Name}在{pick.Name}開了店，要來搶你的客人了。");
        }

        static void Poach(Game g, RivalGuild r, List<string> log)
        {
            r.SabotageDay = g.Day;
            var h = g.Hands.OrderByDescending(x => x.Skill).FirstOrDefault();
            if (h == null) return;
            g.Hands.Remove(h);
            log.Add($"😠 {r.Name}開高薪挖走了{Data.Buildings[h.Shop].Name}的{Hands.RoleName(h.Role)}{h.Name}。");
        }

        /// <summary>給介面：這個商會現在對你的影響</summary>
        public static string Effects(Game g, RivalGuild r)
        {
            var mine = g.Commerce?.Outposts.Select(o => o.Town).Where(t => r.Towns.Contains(t)).Select(t => Commerce.Town(t)?.Name).ToList() ?? new List<string>();
            var parts = new List<string>();
            if (r.Rel >= Friendly) parts.Add("關係良好：互不搶客");
            else if (mine.Count > 0) parts.Add($"在{string.Join("、", mine)}和你搶客（客人 × {(r.Id == Goldscale ? (r.Rel <= Hostile ? 0.65 : 0.75) : 0.9):0.00}）");
            if (r.Id == Goldscale && r.Rel < 0) parts.Add($"在它的城鎮壓低你的賣價（× {(r.Rel <= Hostile ? 0.9 : 0.95):0.00}）");
            if (r.Id == Goldscale && r.Rel <= Hostile) parts.Add("可能挖走你店裡的人");
            return parts.Count == 0 ? "目前沒有影響" : string.Join("；", parts);
        }
    }
}
