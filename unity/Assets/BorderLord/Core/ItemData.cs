// 物件資料（第二版第三階段）：素材、品質、稱號、產品、配方、技能，從 JSON 讀進來，不寫死在程式裡。
// 檔案：unity/Assets/BorderLord/Resources/Data/items.json；格式說明：docs/物件資料格式.md。
// 內容由「物件與數值」工作區維護；程式只負責讀取、檢查與規則。
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BorderLord.Core
{
    public sealed class MaterialDef
    {
        public string Id, Name, Icon, Category;
        /// <summary>素材等級：1 普通、2 精良、3 稀有</summary>
        public int Grade = 1;
        /// <summary>基本價格（艾格爾）</summary>
        public int Price;
        /// <summary>產地（地區名稱），空的代表各地都有</summary>
        public List<string> Regions = new List<string>();
        /// <summary>來源：狩獵、農畜、採集、特產、收購</summary>
        public List<string> Sources = new List<string>();
        /// <summary>哪個地城的魔物會掉（Data.Dungeons 的索引，0 起算）；-1 代表不在地城掉</summary>
        public int Dungeon = -1;
        /// <summary>只有首領會掉</summary>
        public bool Boss;
        public string Desc;
    }

    public sealed class QualityDef
    {
        /// <summary>0 一般、1 優良、2 上級、3 傳奇</summary>
        public int Id;
        public string Name;
        /// <summary>素質倍率、價格倍率</summary>
        public double StatMul = 1, PriceMul = 1;
        /// <summary>帶幾個技能（最少～最多）</summary>
        public int SkillsMin, SkillsMax;
    }

    public sealed class TitleDef
    {
        public string Id, Name;
        /// <summary>適用的品質（0～3）</summary>
        public int Quality;
        /// <summary>適用的產品種類：weapon、armor、accessory、consumable；空的代表全部</summary>
        public List<string> Kinds = new List<string>();
        /// <summary>素質偏向：在品質倍率之外再乘上的倍率，例如 {"atk": 1.2, "spd": 0.9}</summary>
        public Dictionary<string, double> Bias = new Dictionary<string, double>();
        /// <summary>一定會帶的技能（技能代號）</summary>
        public List<string> Skills = new List<string>();
        /// <summary>出現權重（同品質裡越大越常見）</summary>
        public double Weight = 1;
        /// <summary>傳奇稱號的由來（可以空白）</summary>
        public string Lore;
        /// <summary>
        /// 出現條件（全部達成才擲得出來）：side:支線代號（支線完成）、dungeon:索引（攻破那個地城）、
        /// scene:場景代號（看過）、flag:旗標、maker:商人名字（只有那位商人的店打得出來）
        /// </summary>
        public List<string> Requires = new List<string>();
    }

    public sealed class ItemDef
    {
        public string Id, Name, Icon;
        /// <summary>weapon、armor、accessory、consumable、book</summary>
        public string Kind;
        /// <summary>在哪種店生產與販賣（建築代號：weapon、armor、apothecary……）</summary>
        public string Shop;
        /// <summary>需要的商店等級</summary>
        public int ShopLv = 1;
        /// <summary>基本素質：atk 攻擊、def 防禦、spd 速度、hp 生命、mag 魔力、heal 回復量（道具）</summary>
        public Dictionary<string, double> Stats = new Dictionary<string, double>();
        /// <summary>製作難度 1～10：越高越難做出好品質</summary>
        public int Difficulty = 1;
        /// <summary>基本售價（一般品質、平凡稱號）；0 代表用配方成本推算</summary>
        public int Price;
        /// <summary>能用的職業（Data.Classes 的代號）；空的代表所有職業</summary>
        public List<string> Classes = new List<string>();
        /// <summary>書籍：讀了學會的技能代號</summary>
        public string Teaches;
        /// <summary>書籍：讀完之後，每次重讀給的技能經驗基準（越讀越少）</summary>
        public int BookXp;
        /// <summary>書籍：等級 1 入門、2 進階、3 專精</summary>
        public int Tier;
        /// <summary>書籍：要先讀完哪本書（書的代號，可以空白）</summary>
        public string Prereq;
        /// <summary>書籍：讀完要的總進度（每讀一次加 15～35）</summary>
        public int ReadCost;
        /// <summary>書籍：最多能把技能練到幾級；0 代表到技能的最高等級</summary>
        public int SkillCap;
        /// <summary>書籍：取得方式：bookstore、library、merchant、event、dungeon:索引</summary>
        public List<string> Found = new List<string>();
        public string Desc;
    }

    public sealed class RecipeDef
    {
        public string Item;
        /// <summary>需要的素材（代號 → 數量）</summary>
        public Dictionary<string, int> Mats = new Dictionary<string, int>();
        /// <summary>工時（遊戲裡的小時）</summary>
        public double Hours = 8;
        /// <summary>需要的工匠技能（技能代號，可以空白）</summary>
        public string Skill;
        /// <summary>一次做出幾個</summary>
        public int Yield = 1;
    }

    public sealed class SkillDef
    {
        public string Id, Name;
        /// <summary>combat 戰鬥、craft 生產、trade 經營</summary>
        public string Kind;
        /// <summary>效果：例如 {"xp": 0.1} 經驗 +10%、{"drop": 0.1} 掉落 +10%、{"atk": 3}</summary>
        public Dictionary<string, double> Effect = new Dictionary<string, double>();
        public int MaxLv = 5;
        /// <summary>取得方式：書籍、導師、裝備、天生</summary>
        public List<string> From = new List<string>();
        public string Desc;
    }

    public sealed class ItemData
    {
        public List<MaterialDef> Materials = new List<MaterialDef>();
        public List<QualityDef> Qualities = new List<QualityDef>();
        public List<TitleDef> Titles = new List<TitleDef>();
        public List<ItemDef> Items = new List<ItemDef>();
        public List<RecipeDef> Recipes = new List<RecipeDef>();
        public List<SkillDef> Skills = new List<SkillDef>();

        public static readonly string[] Kinds = { "weapon", "armor", "accessory", "consumable", "book" };
        /// <summary>裝備類（會穿在身上）</summary>
        public static readonly string[] GearKinds = { "weapon", "armor", "accessory" };
        public static readonly string[] ReqKinds = { "side", "dungeon", "scene", "flag", "maker" };
        public static readonly string[] StatKeys = { "atk", "def", "spd", "hp", "mag", "heal", "xp", "drop" };

        public static ItemData Parse(string json) => JsonConvert.DeserializeObject<ItemData>(json, new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver { NamingStrategy = new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy() },
        });

        /// <summary>檢查資料：回傳所有問題（空的代表沒問題）</summary>
        public List<string> Validate()
        {
            var err = new List<string>();
            void Dup<T>(IEnumerable<T> list, Func<T, string> id, string what)
            {
                foreach (var d in list.GroupBy(id).Where(x => x.Count() > 1)) err.Add($"{what}代號重複：{d.Key}");
                foreach (var x in list) if (string.IsNullOrWhiteSpace(id(x))) err.Add($"{what}少了代號");
            }
            Dup(Materials, m => m.Id, "素材");
            Dup(Titles, t => t.Id, "稱號");
            Dup(Items, i => i.Id, "產品");
            Dup(Skills, s => s.Id, "技能");
            var mats = new HashSet<string>(Materials.Select(m => m.Id));
            var items = new HashSet<string>(Items.Select(i => i.Id));
            var skills = new HashSet<string>(Skills.Select(s => s.Id));
            foreach (var m in Materials)
            {
                if (m.Grade < 1 || m.Grade > 3) err.Add($"素材 {m.Id} 的等級要在 1～3");
                if (m.Price <= 0) err.Add($"素材 {m.Id} 的價格要大於 0");
                if (m.Dungeon < -1 || m.Dungeon >= Data.Dungeons.Length) err.Add($"素材 {m.Id} 的地城索引要在 0～{Data.Dungeons.Length - 1}（-1 代表不在地城掉）");
                if (m.Boss && m.Dungeon < 0) err.Add($"素材 {m.Id} 標了 boss 卻沒有指定地城");
            }
            for (int q = 0; q < 4; q++) if (!Qualities.Any(x => x.Id == q)) err.Add($"缺少品質 {q}");
            foreach (var q in Qualities)
            {
                if (q.Id < 0 || q.Id > 3) err.Add($"品質代號 {q.Id} 要在 0～3");
                if (q.SkillsMin > q.SkillsMax) err.Add($"品質 {q.Name} 的技能數量最少比最多大");
            }
            foreach (var t in Titles)
            {
                if (t.Quality < 0 || t.Quality > 3) err.Add($"稱號 {t.Id} 的品質要在 0～3");
                foreach (var k in t.Kinds) if (!Kinds.Contains(k)) err.Add($"稱號 {t.Id} 的種類 {k} 不認得");
                foreach (var k in t.Bias.Keys) if (!StatKeys.Contains(k)) err.Add($"稱號 {t.Id} 的素質 {k} 不認得");
                foreach (var s in t.Skills) if (!skills.Contains(s)) err.Add($"稱號 {t.Id} 用到不存在的技能 {s}");
                if (t.Weight <= 0) err.Add($"稱號 {t.Id} 的權重要大於 0");
                foreach (var r in t.Requires)
                {
                    var parts = (r ?? "").Split(':');
                    if (parts.Length != 2 || !ReqKinds.Contains(parts[0]) || parts[1] == "") err.Add($"稱號 {t.Id} 的條件「{r}」看不懂（例如 side:gerda_hammer、dungeon:4）");
                    else if (parts[0] == "dungeon" && !(int.TryParse(parts[1], out var di) && di >= 0 && di < Data.Dungeons.Length)) err.Add($"稱號 {t.Id} 的條件 {r}：地城索引要在 0～{Data.Dungeons.Length - 1}");
                }
            }
            foreach (var kind in GearKinds)
                for (int q = 0; q < 4; q++)
                    if (!Titles.Any(t => t.Quality == q && (t.Kinds.Count == 0 || t.Kinds.Contains(kind)))) err.Add($"{kind} 在品質 {q} 沒有任何稱號");
            foreach (var i in Items)
            {
                if (!Kinds.Contains(i.Kind)) err.Add($"產品 {i.Id} 的種類 {i.Kind} 不認得");
                if (i.Kind != "book" && !Data.Buildings.ContainsKey(i.Shop ?? "")) err.Add($"產品 {i.Id} 的商店 {i.Shop} 不存在");
                foreach (var k in i.Stats.Keys) if (!StatKeys.Contains(k)) err.Add($"產品 {i.Id} 的素質 {k} 不認得");
                if (i.Difficulty < 1 || i.Difficulty > 10) err.Add($"產品 {i.Id} 的難度要在 1～10");
                if (i.Kind != "book" && !Recipes.Any(r => r.Item == i.Id)) err.Add($"產品 {i.Id} 沒有配方");
                if (i.Price < 0) err.Add($"產品 {i.Id} 的價格不能是負的");
                foreach (var c in i.Classes) if (!Data.Classes.ContainsKey(c)) err.Add($"產品 {i.Id} 的職業 {c} 不認得");
                if (i.Kind == "book")
                {
                    if (i.Teaches == null || !skills.Contains(i.Teaches)) err.Add($"書籍 {i.Id} 要教一個存在的技能（teaches）");
                    if (i.BookXp <= 0) err.Add($"書籍 {i.Id} 的 bookXp 要大於 0");
                    if (i.Tier < 1 || i.Tier > 3) err.Add($"書籍 {i.Id} 的 tier 要在 1～3");
                    if (i.ReadCost <= 0) err.Add($"書籍 {i.Id} 的 readCost 要大於 0");
                    if (i.SkillCap < 0) err.Add($"書籍 {i.Id} 的 skillCap 不能是負的");
                    if (i.Price <= 0) err.Add($"書籍 {i.Id} 要有 price");
                    if (i.Found.Count == 0) err.Add($"書籍 {i.Id} 要寫取得方式（found）");
                    foreach (var f in i.Found)
                    {
                        var fp = (f ?? "").Split(':');
                        bool ok = fp.Length == 1 ? new[] { "bookstore", "library", "merchant", "event" }.Contains(fp[0])
                            : fp.Length == 2 && fp[0] == "dungeon" && int.TryParse(fp[1], out var fd) && fd >= 0 && fd < Data.Dungeons.Length;
                        if (!ok) err.Add($"書籍 {i.Id} 的取得方式「{f}」看不懂（bookstore、library、merchant、event、dungeon:索引）");
                    }
                    if (!string.IsNullOrEmpty(i.Prereq))
                    {
                        var pre = Items.FirstOrDefault(x => x.Id == i.Prereq);
                        if (pre == null || pre.Kind != "book") err.Add($"書籍 {i.Id} 的 prereq {i.Prereq} 不是書");
                        else if (pre.Teaches != i.Teaches || pre.Tier >= i.Tier) err.Add($"書籍 {i.Id} 的 prereq 要是同一個技能、等級比較低的書");
                    }
                }
                else if (i.Teaches != null || i.BookXp != 0 || i.Tier != 0 || i.ReadCost != 0 || i.Prereq != null || i.Found.Count > 0) err.Add($"產品 {i.Id} 不是書籍，不能有書籍的欄位");
            }
            foreach (var r in Recipes)
            {
                if (!items.Contains(r.Item)) err.Add($"配方用到不存在的產品 {r.Item}");
                foreach (var m in r.Mats.Keys) if (!mats.Contains(m)) err.Add($"{r.Item} 的配方用到不存在的素材 {m}");
                if (r.Mats.Values.Any(n => n <= 0)) err.Add($"{r.Item} 的配方素材數量要大於 0");
                if (r.Hours <= 0) err.Add($"{r.Item} 的工時要大於 0");
                if (r.Skill != null && !skills.Contains(r.Skill)) err.Add($"{r.Item} 的配方用到不存在的技能 {r.Skill}");
            }
            foreach (var s in Skills)
            {
                if (!new[] { "combat", "craft", "trade" }.Contains(s.Kind)) err.Add($"技能 {s.Id} 的分類 {s.Kind} 不認得");
                foreach (var k in s.Effect.Keys) if (!StatKeys.Contains(k) && k != "craft" && k != "sell" && k != "speed") err.Add($"技能 {s.Id} 的效果 {k} 不認得");
            }
            return err;
        }
    }
}
