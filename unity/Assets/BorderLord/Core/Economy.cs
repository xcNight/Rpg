// 素材與生產：魔物掉素材進倉庫，商店用素材自動做出商品，冒險者只能買有庫存的東西。
// 由網頁版 economy.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Economy
    {
        /// <summary>庫存：裝備數公會的貨架上有幾件，其他（藥水）看數量</summary>
        public static int StockOf(Game g, string item) => IsGearItem(item) ? g.Goods.Count(x => x.Item == item) : G.Get(g.Stock, item);

        // ── 價格：公會的店可以調整倍率 ──
        public const double PriceMin = 0.6, PriceMax = 1.6;
        /// <summary>可以調整價格的店</summary>
        public static readonly string[] PricedShops = { Data.Tavern, Data.Inn, Data.Weapon, Data.Armor, Data.Apothecary };

        public static double PriceMul(Game g, string shop) => g.Prices.TryGetValue(shop, out var v) ? v : 1;

        public static void SetPrice(Game g, string shop, double mul)
        {
            if (!PricedShops.Contains(shop)) return;
            g.Prices[shop] = Math.Round(Math.Max(PriceMin, Math.Min(PriceMax, mul)), 2);
        }

        public static int Priced(Game g, string shop, double basePrice) => Math.Max(1, (int)Math.Round(basePrice * PriceMul(g, shop)));
        public static int GearCost(Game g, string kind, int n) => Priced(g, kind, Data.GearPrice(n));
        public static int PotionCost(Game g) => Priced(g, Data.Apothecary, Data.PotionPrice);
        public static int HiPotionCost(Game g) => Priced(g, Data.Apothecary, Data.HiPotionPrice);
        public static int RationCost(Game g) => Priced(g, Data.Tavern, Data.RationPrice);
        /// <summary>道具回復量（物件目錄的 heal）；藥水 30 → 最大血量的 50%，照比例換算</summary>
        public static double HealFrac(string item) => (Catalog.Item(item)?.Stats.TryGetValue("heal", out var h) == true ? h : 30) / 60.0;
        public static int TavernCost(Game g, int lv) => Priced(g, Data.Tavern, 2 * lv * Data.K * Builders.FoodMul(g));
        public static int InnCost(Game g, int lv) => Priced(g, Data.Inn, 3 * lv * Data.K * Builders.FoodMul(g));
        /// <summary>訓練場是領主的：費用照領主的價（簽了城防協議打 7 折），錢交給領主</summary>
        public static int TrainingCost(Game g, int lv) => (int)Math.Round(1 * lv * Data.K * Builders.TrainingDiscount(g));

        /// <summary>價格對來客的吸引力：便宜的店客人多、貴的店客人少（倍率 1 時是 1）</summary>
        public static double Appeal(Game g, string shop)
        {
            double k = 1 / PriceMul(g, shop);
            return Math.Max(0.15, Math.Min(2.5, k * k));
        }

        /// <summary>這間店賣哪些種類的裝備：武器店賣武器，防具店賣防具與飾品</summary>
        public static string[] KindsOf(string shop) => shop == Data.Weapon ? new[] { "weapon" } : shop == Data.Armor ? new[] { "armor", "accessory" } : new string[0];

        /// <summary>冒險者這一格目前的強度（相容等級和實際裝備取高的）</summary>
        public static double SlotPower(Adventurer a, string kind) =>
            kind == "weapon" ? Math.Max(a.Weapon * Data.WeaponAtk, Catalog.Power(a.WeaponGear))
            : kind == "armor" ? Math.Max(a.Armor * Data.ArmorDef, Catalog.Power(a.ArmorGear))
            : Catalog.Power(a.Trinket);

        public static int GearSellPrice(Game g, Gear x) => Priced(g, x.Shop, x.Price * Hands.PriceBonus(g, x.Shop));

        /// <summary>公會的這間店裡，對這位冒險者最值得買的一件（買得起、比身上的好）；budget 小於 0 代表不看錢</summary>
        public static (Gear gear, int price) BestGoods(Game g, Adventurer a, string shop, int budget)
        {
            var kinds = KindsOf(shop);
            Gear best = null;
            int bestPrice = 0;
            double bestGain = 0.5;
            foreach (var x in g.Goods.Where(x => x.Shop == shop))
            {
                var def = Catalog.Item(x.Item);
                var kind = def?.Kind;
                if (!kinds.Contains(kind) || !Catalog.CanUse(def, a.Cls)) continue;
                double gain = Catalog.Power(x) - SlotPower(a, kind);
                int price = GearSellPrice(g, x);
                if (budget >= 0 && price > budget) continue;
                if (gain > bestGain) { best = x; bestPrice = price; bestGain = gain; }
            }
            return (best, bestPrice);
        }

        /// <summary>商人的店：貨從外地來，只有一般品質；挑商店等級內最好、比身上好的基本型</summary>
        public static (ItemDef item, int price) MerchantOffer(Adventurer a, string shop, int shopLv, double priceMul)
        {
            ItemDef best = null;
            double bestGain = 0.5;
            foreach (var it in Catalog.GearOf(shop, shopLv))
            {
                if (!Catalog.CanUse(it, a.Cls)) continue;
                double p = (it.Stats.TryGetValue("atk", out var at) ? at : 0) + (it.Stats.TryGetValue("def", out var df) ? df : 0) + (it.Stats.TryGetValue("mag", out var mg) ? mg : 0) + (it.Stats.TryGetValue("spd", out var sp) ? sp : 0) * 4 + (it.Stats.TryGetValue("hp", out var hp) ? hp : 0) / 5;
                double gain = p - SlotPower(a, it.Kind);
                if (gain > bestGain) { best = it; bestGain = gain; }
            }
            return best == null ? (null, 0) : (best, (int)Math.Round(Catalog.SuggestedPrice(best.Id, 0, "plain") * priceMul));
        }

        /// <summary>每間店最多囤幾件裝備</summary>
        public static int GoodsCap(int shopLv) => 2 + 2 * shopLv;

        public static bool IsGearItem(string item) { var it = Catalog.Loaded ? Catalog.Item(item) : null; return it != null && ItemData.GearKinds.Contains(it.Kind); }

        /// <summary>一般魔物掉魔物素材的機率（舊規則，分級擲之後只留給相容用）</summary>
        public const double MonsterMatDrop = 0.3;

        // ── 分級掉落（需求 I-8）：每隻魔物依素材等級各擲一次，可以同時掉好幾種 ──
        /// <summary>地城：基本素材 55%（1～2 個）、魔晶 15%（1 個，只在掉落表有魔晶的地城）</summary>
        public const double TierBase = 0.55, TierCrystal = 0.15;
        /// <summary>練怪區：基本素材 35%（1～2 個）、魔晶 10%（1 個，只在掉落表有魔晶的練怪區）</summary>
        public const double FieldTierBase = 0.35, FieldTierCrystal = 0.10;
        /// <summary>魔物素材：普通 30%（1～2 個）、精良 15%（1～2 個）、稀有 8%（1 個）</summary>
        public static readonly double[] TierMonster = { 0.30, 0.15, 0.08 };

        /// <summary>
        /// 一隻一般魔物的掉落。table 是地城或練怪區的基本掉落表；dungeon 是地城索引（練怪區是 -1，沒有魔物素材）；
        /// bonus 是掉落加成（1 + 技能的 drop），乘在每一擲的機率上
        /// </summary>
        public static Dictionary<string, int> RollTiered(Game g, string[] table, int dungeon, double bonus)
        {
            var got = new Dictionary<string, int>();
            bool field = dungeon < 0;
            var basic = table.Where(x => x != Data.Crystal).ToArray();
            if (basic.Length > 0 && G.Rand(g) < (field ? FieldTierBase : TierBase) * bonus)
                G.Give(got, basic[(int)(G.Rand(g) * basic.Length)], 1 + (int)(G.Rand(g) * 2));
            if (table.Contains(Data.Crystal) && G.Rand(g) < (field ? FieldTierCrystal : TierCrystal) * bonus)
                G.Give(got, Data.Crystal, 1);
            if (!field && Catalog.Loaded)
            {
                var mats = Catalog.Data.Materials.Where(m => m.Dungeon == dungeon && !m.Boss).ToList();
                for (int grade = 1; grade <= 3; grade++)
                {
                    var pool = mats.Where(m => m.Grade == grade).ToList();
                    if (pool.Count == 0 || G.Rand(g) >= TierMonster[grade - 1] * bonus) continue;
                    G.Give(got, pool[(int)(G.Rand(g) * pool.Count)].Id, grade == 3 ? 1 : 1 + (int)(G.Rand(g) * 2));
                }
            }
            return got;
        }

        /// <summary>這個地城的魔物素材（物件目錄裡標了 dungeon 的）；首領優先掉 boss 標記的</summary>
        public static string[] MonsterMats(int dungeon, bool boss)
        {
            if (!Catalog.Loaded) return new string[0];
            var all = Catalog.Data.Materials.Where(m => m.Dungeon == dungeon).ToList();
            var pick = boss && all.Any(m => m.Boss) ? all.Where(m => m.Boss) : all.Where(m => !m.Boss);
            return pick.Select(m => m.Id).ToArray();
        }

        public static string RollMonsterMat(Game g, int dungeon, bool boss, double chance)
        {
            var t = MonsterMats(dungeon, boss);
            return t.Length == 0 ? null : RollDrop(g, t, chance);
        }

        public static string ItemName(string item) => IsGearItem(item) ? Catalog.Item(item).Name : Data.Recipes.TryGetValue(item, out var r) ? r.Name : item;
        public static string ItemIcon(string item) => IsGearItem(item) ? Catalog.Item(item).Icon : Data.Recipes.TryGetValue(item, out var r) ? r.Icon : "";
        public static Dictionary<string, int> ItemMats(string item) => IsGearItem(item) ? Catalog.Recipe(item).Mats : Data.Recipes[item].Cost;

        public static bool TakeStock(Game g, string item, int n = 1)
        {
            if (StockOf(g, item) < n) return false;
            if (IsGearItem(item))
            {
                // 交委託用掉品質最差的
                foreach (var x in g.Goods.Where(x => x.Item == item).OrderBy(x => x.Q).Take(n).ToList()) g.Goods.Remove(x);
                return true;
            }
            g.Stock[item] = StockOf(g, item) - n;
            return true;
        }

        // ── 掉落 ──
        /// <summary>練怪區的魔物掉落（機率較低）</summary>
        public const double FieldDrop = 0.35;
        /// <summary>地城的魔物掉落</summary>
        public const double DungeonDrop = 0.55;

        public static string RollDrop(Game g, string[] table, double chance)
        {
            if (G.Rand(g) >= chance) return null;
            return table[(int)(G.Rand(g) * table.Length)];
        }

        // ── 生產 ──
        /// <summary>
        /// 這間店接下來要做什麼。藥鋪照舊配方做藥水；武器店、防具店從物件目錄挑：素材夠、貨架沒滿，
        /// 貨架上最少的先做，一樣少就先做高階的
        /// </summary>
        public static string NextCraft(Game g, string shop)
        {
            int lv = G.LevelOf(g, shop);
            if (lv == 0 || g.CraftOff.Contains(shop)) return null;
            if (KindsOf(shop).Length > 0)
            {
                if (g.Goods.Count(x => x.Shop == shop) >= GoodsCap(lv)) return null;
                var gear = Catalog.GearOf(shop, lv).Where(it => G.Have(g, Catalog.Recipe(it.Id).Mats) && !SealReserve(g, Catalog.Recipe(it.Id).Mats)).ToList();
                if (gear.Count == 0) return null;
                return gear.OrderBy(it => g.Goods.Count(x => x.Item == it.Id)).ThenByDescending(it => it.ShopLv).First().Id;
            }
            var options = Data.ItemList
                .Where(i => Data.Recipes[i].Shop == shop && Data.Recipes[i].Lv <= lv && StockOf(g, i) < Data.StockCap(i, lv) && G.Have(g, Data.Recipes[i].Cost) && !SealReserve(g, Data.Recipes[i].Cost))
                .ToList();
            return options.OrderByDescending(i => Data.Recipes[i].Lv).FirstOrDefault();
        }

        /// <summary>第四章要留 5 顆魔晶修補封印：準備好之前，生產不動用最後 5 顆</summary>
        public const int SealCrystals = 5;
        public static bool SealReserve(Game g, Dictionary<string, int> cost) =>
            g.Story.Chapter >= 4 && !g.Story.Flags.Contains("seal_ready") && G.Get(cost, Data.Crystal) > 0 && G.Get(g.Items, Data.Crystal) - G.Get(cost, Data.Crystal) < SealCrystals;

        public static double CraftTime(string item, int shopLv) => (IsGearItem(item) ? Catalog.Recipe(item).Hours : Data.Recipes[item].Time) / (1 + 0.25 * (shopLv - 1));
        /// <summary>這間店做這件東西要幾小時（工匠會加快）</summary>
        public static double CraftTime(Game g, string shop, string item, int shopLv) => CraftTime(item, shopLv) / Hands.CraftSpeed(g, shop);

        /// <summary>每一步推進生產。開工時就扣素材</summary>
        public static void StepCraft(Game g, double dt)
        {
            foreach (var shop in Data.ShopList)
            {
                int lv = G.LevelOf(g, shop);
                if (lv == 0)
                {
                    g.Crafting.Remove(shop);
                    continue;
                }
                if (!g.Crafting.TryGetValue(shop, out var c))
                {
                    var item = NextCraft(g, shop);
                    if (item == null) continue;
                    G.Take(g, ItemMats(item));
                    c = g.Crafting[shop] = new Craft { Item = item, T = 0 };
                }
                c.T += Guild.Hours(dt); // 生產時間（配方的 Time）是遊戲裡的小時
                if (c.T >= CraftTime(g, shop, c.Item, lv))
                {
                    if (IsGearItem(c.Item))
                    {
                        var (craftsman, skill) = Craftsman(g, shop, Catalog.Recipe(c.Item).Skill);
                        for (int i = 0; i < Math.Max(1, Catalog.Recipe(c.Item).Yield); i++)
                        {
                            var x = Catalog.Forge(g, c.Item, shop, lv, craftsman, skill, legendLv: Hands.TrueSkill(g, shop, Catalog.Recipe(c.Item).Skill));
                            g.Goods.Add(x);
                            if (x.Q >= 2) G.AddLog(g, $"✨ {Data.Buildings[shop].Name}做出了{Catalog.Quality(x.Q).Name}品質的「{Catalog.NameOf(x)}」！");
                        }
                    }
                    else g.Stock[c.Item] = StockOf(g, c.Item) + Data.CraftYield(c.Item, lv);
                    g.Crafting.Remove(shop);
                }
            }
        }

        /// <summary>這間店的工匠（能力 0～3、技能等級）；還沒有工匠時是 0（第三階段之後由工匠系統提供）</summary>
        public static (int craftsman, int skill) Craftsman(Game g, string shop, string skill) => Hands.Crafter(g, shop, skill);

        public static void ToggleCraft(Game g, string shop)
        {
            if (g.CraftOff.Contains(shop)) g.CraftOff.Remove(shop);
            else g.CraftOff.Add(shop);
        }

        public static string BagText(Dictionary<string, int> bag) =>
            string.Join(" ", bag.Where(kv => kv.Value > 0).Select(kv => $"{Data.Mats[kv.Key].Icon}{kv.Value}"));
    }
}
