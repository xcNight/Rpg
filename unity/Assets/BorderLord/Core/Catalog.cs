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
        public double Atk, Def, Spd, Hp;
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
        }

        public static ItemDef Item(string id) => items.TryGetValue(id ?? "", out var v) ? v : null;
        public static RecipeDef Recipe(string item) => recipes.TryGetValue(item ?? "", out var v) ? v : null;
        public static MaterialDef Material(string id) => mats.TryGetValue(id ?? "", out var v) ? v : null;
        public static TitleDef Title(string id) => titles.TryGetValue(id ?? "", out var v) ? v : null;
        public static QualityDef Quality(int q) => Data.Qualities.First(x => x.Id == q);
        public static SkillDef Skill(string id) => Data?.Skills.FirstOrDefault(s => s.Id == id);

        /// <summary>某間店（建築代號）能做的裝備（武器、防具、飾品）</summary>
        public static IEnumerable<ItemDef> GearOf(string shop, int shopLv) =>
            Data.Items.Where(i => i.Shop == shop && i.Kind != "consumable" && i.ShopLv <= shopLv);

        /// <summary>素材的價格：目錄裡有就用目錄，沒有就用舊的資料（舊的五種素材）</summary>
        public static int MatPrice(string id) => Material(id)?.Price ?? (BorderLord.Core.Data.Mats.TryGetValue(id, out var m) ? m.Value : 0);

        /// <summary>
        /// 建議售價：（素材成本 ＋ 工時 × 每小時 60 艾格爾）× 2 × 品質的價格倍率；稱號越稀有（權重越低）再貴一點
        /// </summary>
        public static int SuggestedPrice(string item, int q, string title)
        {
            var r = Recipe(item);
            double mat = r.Mats.Sum(kv => MatPrice(kv.Key) * kv.Value) / Math.Max(1.0, r.Yield);
            double labor = r.Hours * 60 / Math.Max(1.0, r.Yield);
            double rare = 1;
            var t = Title(title);
            if (t != null)
            {
                double total = Data.Titles.Where(x => x.Quality == t.Quality).Sum(x => x.Weight);
                rare = 1 + 0.3 * (1 - t.Weight / Math.Max(0.001, total));
            }
            return Math.Max(10, (int)Math.Round((mat + labor) * 2 * Quality(q).PriceMul * rare / 10) * 10);
        }

        /// <summary>
        /// 品質的機率：分數＝商店等級 ×0.6＋工匠能力 ×0.8＋技能等級 ×0.3＋素材平均等級 ×0.5－產品難度 ×0.35。
        /// 優良的機率約 6%＋分數×7%（上限 60%）；上級是優良的 22%；傳奇是上級的 6%，而且需要稀有素材或分數夠高
        /// </summary>
        public static int RollQuality(Game g, string item, int shopLv, int craftsman, int skillLv)
        {
            var it = Item(item);
            var r = Recipe(item);
            double grade = r.Mats.Count == 0 ? 1 : r.Mats.Sum(kv => (Material(kv.Key)?.Grade ?? 1) * kv.Value) / (double)r.Mats.Values.Sum();
            double score = shopLv * 0.6 + craftsman * 0.8 + skillLv * 0.3 + grade * 0.5 - it.Difficulty * 0.35;
            double p1 = Math.Max(0.02, Math.Min(0.6, 0.06 + 0.07 * score));
            double p2 = p1 * 0.22, p3 = p2 * ((grade >= 2.5 || score >= 5) ? 0.06 : 0.0);
            double x = G.Rand(g);
            return x < p3 ? 3 : x < p2 ? 2 : x < p1 ? 1 : 0;
        }

        /// <summary>依權重抽一個適用的稱號</summary>
        public static TitleDef RollTitle(Game g, string kind, int q)
        {
            var pool = Data.Titles.Where(t => t.Quality == q && (t.Kinds.Count == 0 || t.Kinds.Contains(kind))).ToList();
            double r = G.Rand(g) * pool.Sum(t => t.Weight);
            foreach (var t in pool)
            {
                r -= t.Weight;
                if (r <= 0) return t;
            }
            return pool.Last();
        }

        /// <summary>做出一件裝備：抽品質、稱號，算好素質與建議售價</summary>
        public static Gear Forge(Game g, string item, string shop, int shopLv, int craftsman = 0, int skillLv = 0, int? quality = null)
        {
            var it = Item(item);
            int q = quality ?? RollQuality(g, item, shopLv, craftsman, skillLv);
            var t = RollTitle(g, it.Kind, q);
            var qd = Quality(q);
            double Stat(string k) => Math.Round((it.Stats.TryGetValue(k, out var v) ? v : 0) * qd.StatMul * (t.Bias.TryGetValue(k, out var b) ? b : 1), 1);
            var gear = new Gear { Uid = g.NextId++, Item = item, Title = t.Id, Q = q, Shop = shop, Atk = Stat("atk"), Def = Stat("def"), Spd = Stat("spd"), Hp = Stat("hp") };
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

        /// <summary>裝備的「強度」：比較要不要換用（攻擊、防禦、速度、生命加權）</summary>
        public static double Power(Gear x) => x == null ? 0 : x.Atk + x.Def + x.Spd * 4 + x.Hp / 5;
    }
}
