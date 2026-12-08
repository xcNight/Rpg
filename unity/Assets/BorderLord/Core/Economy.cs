// 素材與生產：魔物掉素材進倉庫，商店用素材自動做出商品，冒險者只能買有庫存的東西。
// 由網頁版 economy.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Economy
    {
        public static int StockOf(Game g, string item) => G.Get(g.Stock, item);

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

        /// <summary>有沒有 +n 的裝備可以賣（商店等級也要夠）。kind 是 weapon 或 armor</summary>
        public static bool CanSellGear(Game g, string kind, int n)
        {
            int shop = G.LevelOf(g, kind);
            return shop >= Data.GearTier(n) && StockOf(g, Data.GearItem(kind, n)) > 0;
        }

        public static bool TakeStock(Game g, string item, int n = 1)
        {
            if (StockOf(g, item) < n) return false;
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
        /// <summary>有多少人等著買這一階的裝備（下一件要升的裝備剛好是這一階）</summary>
        static int Demand(Game g, string item)
        {
            if (item == Data.Potion) return 2;
            string kind = item.StartsWith(Data.Weapon) ? Data.Weapon : Data.Armor;
            int tier = item[item.Length - 1] - '0';
            int n = 0;
            foreach (var m in g.Members)
            {
                if (m.Id == G.MasterId) continue;
                int cur = m.GearOf(kind);
                if (Data.GearTier(cur + 1) == tier && cur < 6) n++;
            }
            return n;
        }

        /// <summary>這間店接下來要做什麼：需求高的先做，同樣需求先做高階的</summary>
        public static string NextCraft(Game g, string shop)
        {
            int lv = G.LevelOf(g, shop);
            if (lv == 0 || g.CraftOff.Contains(shop)) return null;
            var options = Data.ItemList
                .Where(i => Data.Recipes[i].Shop == shop && Data.Recipes[i].Lv <= lv && StockOf(g, i) < Data.StockCap(i, lv) && G.Have(g, Data.Recipes[i].Cost) && !SealReserve(g, Data.Recipes[i].Cost))
                .ToList();
            if (options.Count == 0) return null;
            // OrderBy 是穩定排序，和網頁版的 Array.sort 一致
            return options.OrderByDescending(i => Demand(g, i) - StockOf(g, i)).ThenByDescending(i => Data.Recipes[i].Lv).First();
        }

        /// <summary>第四章要留 5 顆魔晶修補封印：準備好之前，生產不動用最後 5 顆</summary>
        public const int SealCrystals = 5;
        public static bool SealReserve(Game g, Dictionary<string, int> cost) =>
            g.Story.Chapter >= 4 && !g.Story.Flags.Contains("seal_ready") && G.Get(cost, Data.Crystal) > 0 && G.Get(g.Items, Data.Crystal) - G.Get(cost, Data.Crystal) < SealCrystals;

        public static double CraftTime(string item, int shopLv) => Data.Recipes[item].Time / (1 + 0.25 * (shopLv - 1));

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
                    G.Take(g, Data.Recipes[item].Cost);
                    c = g.Crafting[shop] = new Craft { Item = item, T = 0 };
                }
                c.T += Guild.Hours(dt); // 生產時間（配方的 Time）是遊戲裡的小時
                if (c.T >= CraftTime(c.Item, lv))
                {
                    g.Stock[c.Item] = StockOf(g, c.Item) + Data.CraftYield(c.Item, lv);
                    g.Crafting.Remove(shop);
                }
            }
        }

        public static void ToggleCraft(Game g, string shop)
        {
            if (g.CraftOff.Contains(shop)) g.CraftOff.Remove(shop);
            else g.CraftOff.Add(shop);
        }

        public static string BagText(Dictionary<string, int> bag) =>
            string.Join(" ", bag.Where(kv => kv.Value > 0).Select(kv => $"{Data.Mats[kv.Key].Icon}{kv.Value}"));
    }
}
