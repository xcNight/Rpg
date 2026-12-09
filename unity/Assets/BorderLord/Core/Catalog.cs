// 物件目錄：讀進 Resources/Data/items.json 之後放在這裡，給生產、販賣、裝備用。
// Unity 啟動時由 GameMain 讀檔呼叫 Load；測試與機器人在測試的 SetUpFixture 裡讀。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    /// <summary>一件實際的裝備：基本型＋品質＋稱號，素質在做出來時就算好</summary>
    public sealed class Gear
    {
        public int Uid;
        public string Item, Title;
        /// <summary>0 一般、1 優良、2 上級、3 傳奇</summary>
        public int Q;
        public double Atk, Def, Spd, Hp, Mag;
        /// <summary>經驗加成、掉落加成（0.1 代表 +10%）</summary>
        public double Xp, Drop;
        public List<string> Skills = new List<string>();
        /// <summary>建議售價（艾格爾，還沒乘上商店的價格倍率）</summary>
        public int Price;
        /// <summary>在哪間店（建築代號）</summary>
        public string Shop;
    }

    public static class Catalog
    {
        public static ItemData Data { get; private set; }
        static Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();
        static Dictionary<string, RecipeDef> recipes = new Dictionary<string, RecipeDef>();
        static Dictionary<string, MaterialDef> mats = new Dictionary<string, MaterialDef>();
        static Dictionary<string, TitleDef> titles = new Dictionary<string, TitleDef>();

        public static bool Loaded => Data != null;

        /// <summary>讀入物件資料；資料有錯時丟出例外（列出所有問題）</summary>
        public static void Load(string json)
        {
            var d = ItemData.Parse(json);
            var err = d.Validate();
            if (err.Count > 0) throw new FormatException("物件資料有錯：\n" + string.Join("\n", err));
            Data = d;
            items = d.Items.ToDictionary(x => x.Id);
            recipes = d.Recipes.GroupBy(x => x.Item).ToDictionary(x => x.Key, x => x.First());
            mats = d.Materials.ToDictionary(x => x.Id);
            titles = d.Titles.ToDictionary(x => x.Id);
            // 道具（上級藥水、乾糧……）登記到以數量計的商品表；藥水照舊配方
            foreach (var it in d.Items.Where(i => i.Kind == "consumable" && i.Id != BorderLord.Core.Data.Potion))
            {
                var r = recipes.TryGetValue(it.Id, out var rr) ? rr : null;
                if (r == null || !BorderLord.Core.Data.Buildings.ContainsKey(it.Shop ?? "")) continue;
                BorderLord.Core.Data.Recipes[it.Id] = new Recipe { Name = it.Name, Icon = it.Icon, Shop = it.Shop, Lv = it.ShopLv, Cost = r.Mats, Time = r.Hours };
                if (!BorderLord.Core.Data.ItemList.Contains(it.Id)) BorderLord.Core.Data.ItemList.Add(it.Id);
            }
            // 目錄裡的新素材也登記到舊的素材表，倉庫、委託、商人收購才認得
            foreach (var m in d.Materials)
                if (!BorderLord.Core.Data.Mats.ContainsKey(m.Id))
                    BorderLord.Core.Data.Mats[m.Id] = new MatInfo { Name = m.Name, Icon = m.Icon, Value = m.Price };
        }

        public static ItemDef Item(string id) => items.TryGetValue(id ?? "", out var v) ? v : null;
        public static RecipeDef Recipe(string item) => recipes.TryGetValue(item ?? "", out var v) ? v : null;
        public static MaterialDef Material(string id) => mats.TryGetValue(id ?? "", out var v) ? v : null;
        public static TitleDef Title(string id) => titles.TryGetValue(id ?? "", out var v) ? v : null;
        public static QualityDef Quality(int q) => Data.Qualities.First(x => x.Id == q);
        public static SkillDef Skill(string id) => Data?.Skills.FirstOrDefault(s => s.Id == id);

        /// <summary>某間店（建築代號）能做的裝備（武器、防具、飾品）</summary>
        public static IEnumerable<ItemDef> GearOf(string shop, int shopLv) =>
            Data.Items.Where(i => i.Shop == shop && ItemData.GearKinds.Contains(i.Kind) && i.ShopLv <= shopLv);

        /// <summary>這個職業能不能用（classes 空的代表全部職業都能用；公會長什麼都能用）</summary>
        public static bool CanUse(ItemDef it, string cls) => it != null && (it.Classes.Count == 0 || cls == BorderLord.Core.Data.Master || it.Classes.Contains(cls));

        /// <summary>素材的價格：目錄裡有就用目錄，沒有就用舊的資料（舊的五種素材）</summary>
        public static int MatPrice(string id) => Material(id)?.Price ?? (BorderLord.Core.Data.Mats.TryGetValue(id, out var m) ? m.Value : 0);

        /// <summary>成本：素材 ＋ 工時 × 每小時 60 艾格爾（一件的份）</summary>
        public static double CostOf(string item)
        {
            var r = Recipe(item);
            if (r == null) return 0;
            double mat = r.Mats.Sum(kv => MatPrice(kv.Key) * kv.Value) / Math.Max(1.0, r.Yield);
            return mat + r.Hours * 60 / Math.Max(1.0, r.Yield);
        }

        /// <summary>產品沒填 price 時，售價＝成本 × 這個倍率</summary>
        public const double PriceMarkup = 2.0;

        /// <summary>稱號的稀有加價：同品質裡權重占比越低越貴（最多 1.3 倍）</summary>
        static double Rare(TitleDef t)
        {
            if (t == null) return 1;
            double total = Data.Titles.Where(x => x.Quality == t.Quality).Sum(x => x.Weight);
            return 1 + 0.3 * (1 - t.Weight / Math.Max(0.001, total));
        }

        /// <summary>
        /// 建議售價 × 品質的價格倍率 × 稱號的稀有加價。
        /// 產品有 price：price 就是一般品質、最常見稱號（平凡的）的售價，其他稱號照稀有程度往上加；
        /// 沒有 price：成本 × 2 × 稀有加價（舊公式，平衡照舊）
        /// </summary>
        public static int SuggestedPrice(string item, int q, string title)
        {
            var it = Item(item);
            var t = Title(title);
            double price;
            if (it != null && it.Price > 0)
            {
                var common = Data.Titles.Where(x => x.Quality == 0 && (x.Kinds.Count == 0 || x.Kinds.Contains(it.Kind))).OrderByDescending(x => x.Weight).FirstOrDefault();
                price = it.Price * Rare(t) / Rare(common);
            }
            else price = CostOf(item) * PriceMarkup * Rare(t);
            return Math.Max(10, (int)Math.Round(price * Quality(q).PriceMul / 10) * 10);
        }

        /// <summary>
        /// 品質的機率：分數＝商店等級 ×0.6＋工匠能力 ×0.8＋技能等級 ×0.3＋素材平均等級 ×0.5－產品難度 ×0.35。
        /// 優良的機率約 6%＋分數×7%（上限 60%）；上級是優良的 22%。
        /// 傳奇（需求 I-10）另外算，兩個條件滿足一個就有機會：
        /// ① 配方裡有任一種稀有（等級 3）素材：0.4% ＋ 技能等級 × 0.06%；
        /// ② 工匠會這個配方要的技能（本行、第二專長或讀書學到的）：(技能等級 − 1) × 0.09%（10 級約 0.8%）
        /// </summary>
        public static int RollQuality(Game g, string item, int shopLv, int craftsman, int skillLv, int legendLv = -1)
        {
            var it = Item(item);
            var r = Recipe(item);
            double grade = r.Mats.Count == 0 ? 1 : r.Mats.Sum(kv => (Material(kv.Key)?.Grade ?? 1) * kv.Value) / (double)r.Mats.Values.Sum();
            double score = shopLv * 0.6 + craftsman * 0.8 + skillLv * 0.3 + grade * 0.5 - it.Difficulty * 0.35;
            double p1 = Math.Max(0.02, Math.Min(0.6, 0.06 + 0.07 * score));
            double p2 = p1 * 0.22;
            double p3 = LegendChance(item, legendLv < 0 ? skillLv : legendLv);
            double x = G.Rand(g);
            return x < p3 ? 3 : x < p3 + p2 ? 2 : x < p3 + p1 ? 1 : 0;
        }

        public const double LegendRareBase = 0.004, LegendRarePerLv = 0.0006, LegendSkillPerLv = 0.0009;

        /// <summary>做出傳奇的機率（見 RollQuality 的說明）；skillLv 是工匠對這個配方技能的等級（不會的是 0）</summary>
        public static double LegendChance(string item, int skillLv)
        {
            var r = Recipe(item);
            if (r == null) return 0;
            bool rare = r.Mats.Keys.Any(k => (Material(k)?.Grade ?? 1) >= 3);
            double a = rare ? LegendRareBase + LegendRarePerLv * Math.Max(0, skillLv) : 0;
            double b = skillLv >= 1 ? LegendSkillPerLv * (skillLv - 1) : 0;
            return Math.Max(a, b);
        }

        /// <summary>稱號的出現條件都達成了沒（maker：做的人是哪位商人，公會自己的店是 null）</summary>
        public static bool Met(Game g, TitleDef t, string maker = null)
        {
            foreach (var r in t.Requires)
            {
                int i = r.IndexOf(':');
                string k = r.Substring(0, i), v = r.Substring(i + 1);
                bool ok = k switch
                {
                    "side" => SideQuests.Status(g, v) == SideQuests.Done,
                    "dungeon" => int.TryParse(v, out var d) && g.Cleared > d,
                    "scene" => g.Story.Seen.Contains(v),
                    "flag" => g.Story.Flags.Contains(v),
                    "maker" => maker == v,
                    _ => false,
                };
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>依權重抽一個適用（條件也達成）的稱號；全都不適用時退回同品質不看條件的第一個</summary>
        public static TitleDef RollTitle(Game g, string kind, int q, string maker = null)
        {
            var all = Data.Titles.Where(t => t.Quality == q && (t.Kinds.Count == 0 || t.Kinds.Contains(kind))).ToList();
            var pool = all.Where(t => Met(g, t, maker)).ToList();
            if (pool.Count == 0) return all.FirstOrDefault(t => t.Requires.Count == 0) ?? all.First();
            double r = G.Rand(g) * pool.Sum(t => t.Weight);
            foreach (var t in pool)
            {
                r -= t.Weight;
                if (r <= 0) return t;
            }
            return pool.Last();
        }

        /// <summary>做出一件裝備：抽品質、稱號，算好素質與建議售價</summary>
        public static Gear Forge(Game g, string item, string shop, int shopLv, int craftsman = 0, int skillLv = 0, int? quality = null, string maker = null, int legendLv = -1)
        {
            var it = Item(item);
            int q = quality ?? RollQuality(g, item, shopLv, craftsman, skillLv, legendLv);
            // 條件沒達成、這個品質沒有可用的稱號時，品質降一級（例如傳奇稱號全都綁劇情）
            while (q > 0 && !Data.Titles.Any(t => t.Quality == q && (t.Kinds.Count == 0 || t.Kinds.Contains(it.Kind)) && Met(g, t, maker))) q--;
            var t = RollTitle(g, it.Kind, q, maker);
            var qd = Quality(q);
            double Stat0(string k) => (it.Stats.TryGetValue(k, out var v) ? v : 0) * qd.StatMul * (t.Bias.TryGetValue(k, out var b) ? b : 1);
            double Stat(string k) => Math.Round((it.Stats.TryGetValue(k, out var v) ? v : 0) * qd.StatMul * (t.Bias.TryGetValue(k, out var b) ? b : 1), 1);
            var gear = new Gear { Uid = g.NextId++, Item = item, Title = t.Id, Q = q, Shop = shop, Atk = Stat("atk"), Def = Stat("def"), Spd = Stat("spd"), Hp = Stat("hp"), Mag = Stat("mag"), Xp = Math.Round(Stat0("xp"), 3), Drop = Math.Round(Stat0("drop"), 3) };
            gear.Skills.AddRange(t.Skills);
            // 品質規定的技能數量：稱號帶的不夠，就從戰鬥技能裡隨機補
            var combat = Data.Skills.Where(s => s.Kind == "combat" && !gear.Skills.Contains(s.Id)).ToList();
            int want = qd.SkillsMin + (int)(G.Rand(g) * (qd.SkillsMax - qd.SkillsMin + 1));
            while (gear.Skills.Count < want && combat.Count > 0)
            {
                var s = combat[(int)(G.Rand(g) * combat.Count)];
                combat.Remove(s);
                gear.Skills.Add(s.Id);
            }
            gear.Price = SuggestedPrice(item, q, t.Id);
            return gear;
        }

        /// <summary>顯示名稱：「銳利的精鋼劍」</summary>
        public static string NameOf(Gear x) => (Title(x.Title)?.Name ?? "") + (Item(x.Item)?.Name ?? x.Item);

        /// <summary>裝備的「強度」：比較要不要換用（攻擊、防禦、魔力、速度、生命加權）</summary>
        public static double Power(Gear x) => x == null ? 0 : x.Atk + x.Def + x.Mag + x.Spd * 4 + x.Hp / 5 + (x.Xp + x.Drop) * 20;
    }
}
