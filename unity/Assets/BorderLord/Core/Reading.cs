// 讀書學技能（第二版第四階段）：書放在公會的書架上，冒險者或店裡的人每天讀一次。
// 第一次讀：每讀一次進度加 15～35，讀完才學會技能（技能 1 級）。
// 讀完之後可以重讀：每次給的技能經驗照「bookXp × 0.8^重讀次數」遞減（最少兩成），技能等級到這本書的上限就不能再靠它升。
// 戰鬥技能給冒險者讀，生產、經營技能給店裡的工匠與店長讀。
// 取得：地城（found 有 dungeon:索引）、隨機事件「旅行學者」（event）、外地商人（merchant）。
// 王都的書店（bookstore）與圖書館（library）等第五階段世界地圖做好再接上。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    /// <summary>一個人的學習狀況（冒險者、店裡的人都有）</summary>
    public sealed class Learning
    {
        /// <summary>學會的技能 → 等級</summary>
        public Dictionary<string, int> Lv = new Dictionary<string, int>();
        /// <summary>技能 → 累積中的經驗（升級後扣掉）</summary>
        public Dictionary<string, int> Xp = new Dictionary<string, int>();
        /// <summary>書 → 閱讀進度（到 readCost 就算讀完）</summary>
        public Dictionary<string, double> Prog = new Dictionary<string, double>();
        /// <summary>書 → 讀完後重讀了幾次</summary>
        public Dictionary<string, int> Rereads = new Dictionary<string, int>();
        /// <summary>正在讀的書（null 代表沒在讀）</summary>
        public string Reading;

        public int LevelOf(string skill) => Lv.TryGetValue(skill ?? "", out var v) ? v : 0;
    }

    public static class Reading
    {
        public const double ProgMin = 15, ProgMax = 35;
        /// <summary>重讀的經驗每次乘這個倍率（越讀越少），最低剩兩成</summary>
        public const double RereadDecay = 0.8, RereadFloor = 0.2;
        /// <summary>讀完一本書時，另外給的技能經驗 = bookXp × 這個倍數</summary>
        public const double FinishBonus = 2;
        /// <summary>地城攻破時找到書的機率</summary>
        public const double DungeonFind = 0.35;

        public static IEnumerable<ItemDef> AllBooks() => Catalog.Loaded ? Catalog.Data.Items.Where(i => i.Kind == "book") : Enumerable.Empty<ItemDef>();
        public static IEnumerable<ItemDef> BooksFrom(string found) => AllBooks().Where(b => b.Found.Contains(found));

        /// <summary>升到下一級要的技能經驗</summary>
        public static int Need(int lv) => 40 * Math.Max(1, lv);

        /// <summary>學會的技能，效果乘上多少：1 級 1 倍，之後每級 +0.4</summary>
        public static double LvMul(int lv) => lv <= 0 ? 0 : 1 + 0.4 * (lv - 1);

        /// <summary>這本書能把技能練到幾級</summary>
        public static int Cap(ItemDef b)
        {
            int max = Catalog.Skill(b.Teaches)?.MaxLv ?? 5;
            return b.SkillCap <= 0 ? max : Math.Min(max, b.SkillCap);
        }

        public static bool Finished(Learning l, ItemDef b) => l.Prog.TryGetValue(b.Id, out var p) && p >= b.ReadCost;

        /// <summary>讀的人能不能讀這本書（不看書架）；skillKinds：冒險者讀 combat，店裡的人讀 craft、trade</summary>
        public static string WhyNotRead(Learning l, ItemDef b, bool adventurer)
        {
            if (b == null || b.Kind != "book") return "這不是書";
            var sk = Catalog.Skill(b.Teaches);
            if (sk == null) return "書裡教的技能不存在";
            if (adventurer && sk.Kind != "combat") return "這是生產、經營的書，給店裡的人讀";
            if (!adventurer && sk.Kind == "combat") return "這是戰鬥的書，給冒險者讀";
            if (!string.IsNullOrEmpty(b.Prereq) && Catalog.Item(b.Prereq) is ItemDef pre && !Finished(l, pre)) return $"要先讀完《{pre.Name}》";
            if (Finished(l, b) && l.LevelOf(b.Teaches) >= Cap(b)) return "這本書已經教不了更多了";
            return null;
        }

        public static string WhyNotAssign(Game g, Learning l, string bookId, bool adventurer)
        {
            if (G.Get(g.Shelf, bookId) <= 0) return "書架上沒有這本書";
            return WhyNotRead(l, Catalog.Item(bookId), adventurer);
        }

        public static void Assign(Game g, Learning l, string bookId, bool adventurer)
        {
            if (WhyNotAssign(g, l, bookId, adventurer) != null) return;
            l.Reading = bookId;
        }

        /// <summary>讀一次。回傳要記在日誌裡的話（沒事回傳 null）</summary>
        public static string ReadOnce(Game g, Learning l, ItemDef b, string who)
        {
            var sk = Catalog.Skill(b.Teaches);
            if (!Finished(l, b))
            {
                double add = ProgMin + G.Rand(g) * (ProgMax - ProgMin);
                l.Prog[b.Id] = Math.Min(b.ReadCost, (l.Prog.TryGetValue(b.Id, out var p) ? p : 0) + add);
                if (!Finished(l, b)) return null;
                if (l.LevelOf(b.Teaches) == 0) l.Lv[b.Teaches] = 1;
                Gain(l, b, (int)Math.Round(b.BookXp * FinishBonus));
                if (l.LevelOf(b.Teaches) >= Cap(b)) l.Reading = null;
                return $"📖 {who}讀完了《{b.Name}》，學會「{sk?.Name}」（{l.LevelOf(b.Teaches)} 級）。";
            }
            int n = l.Rereads.TryGetValue(b.Id, out var r) ? r : 0;
            l.Rereads[b.Id] = n + 1;
            int before = l.LevelOf(b.Teaches);
            Gain(l, b, RereadXp(b, n));
            int after = l.LevelOf(b.Teaches);
            if (after >= Cap(b)) l.Reading = null;
            return after > before ? $"📖 {who}重讀《{b.Name}》，「{sk?.Name}」升到 {after} 級。" : null;
        }

        /// <summary>第 n 次重讀（0 起算）給的技能經驗</summary>
        public static int RereadXp(ItemDef b, int n) => Math.Max(1, (int)Math.Round(b.BookXp * Math.Max(RereadFloor, Math.Pow(RereadDecay, n))));

        static void Gain(Learning l, ItemDef b, int xp)
        {
            string s = b.Teaches;
            int cap = Cap(b);
            int lv = Math.Max(1, l.LevelOf(s));
            if (lv >= cap) return;
            int x = (l.Xp.TryGetValue(s, out var v) ? v : 0) + xp;
            while (lv < cap && x >= Need(lv))
            {
                x -= Need(lv);
                lv++;
            }
            l.Lv[s] = lv;
            l.Xp[s] = lv >= cap ? 0 : x;
        }

        /// <summary>每天結帳時：在鎮上的冒險者、店裡的人各讀一次手上的書</summary>
        public static void Daily(Game g, List<string> log)
        {
            var away = G.AwayIds(g);
            foreach (var m in g.Members)
            {
                if (m.Study?.Reading == null || away.Contains(m.Id)) continue;
                Step(g, m.Study, true, m.Name, log);
            }
            foreach (var h in g.Hands)
            {
                if (h.Study?.Reading == null || Library.Away(g, h)) continue;
                Step(g, h.Study, false, h.Name, log);
            }
        }

        static void Step(Game g, Learning l, bool adventurer, string who, List<string> log)
        {
            var b = Catalog.Item(l.Reading);
            if (b == null || WhyNotAssign(g, l, l.Reading, adventurer) != null) { l.Reading = null; return; }
            var line = ReadOnce(g, l, b, who);
            if (line != null) log.Add(line);
        }

        /// <summary>放上書架</summary>
        public static void AddToShelf(Game g, string bookId, List<string> log, string from)
        {
            G.Give(g.Shelf, bookId, 1);
            var b = Catalog.Item(bookId);
            log?.Add($"📚 {from}得到一本《{b?.Name ?? bookId}》，放上了公會的書架。");
        }

        /// <summary>攻破地城時，有機會找到這個地城的書</summary>
        public static void OnDungeonClear(Game g, int dungeon, List<string> log)
        {
            var pool = BooksFrom("dungeon:" + dungeon).ToList();
            if (pool.Count == 0 || G.Rand(g) >= DungeonFind) return;
            AddToShelf(g, pool[(int)(G.Rand(g) * pool.Count)].Id, log, $"在{Data.Dungeons[dungeon].Name}深處");
        }

        // ── 外地商人 ──
        /// <summary>這位商人這一週帶來的書（最多 2 本；每 7 天換一批，不用亂數）</summary>
        public static List<ItemDef> MerchantBooks(Game g, Merchant m)
        {
            var pool = BooksFrom("merchant").OrderBy(b => b.Id).ToList();
            if (pool.Count == 0) return pool;
            int week = g.Day / 7;
            var list = new List<ItemDef>();
            for (int i = 0; i < Math.Min(2, pool.Count); i++)
            {
                var b = pool[(int)(((long)(week * 31 + m.Id * 17 + i * 7) % pool.Count + pool.Count) % pool.Count)];
                if (!list.Contains(b)) list.Add(b);
            }
            return list;
        }

        public static int MerchantPrice(ItemDef b, Merchant m) => (int)Math.Round(b.Price * m.PriceMul * 1.2 / 10) * 10;

        public static string WhyNotBuy(Game g, int merchantId, string bookId)
        {
            var m = g.Merchants.FirstOrDefault(x => x.Id == merchantId);
            if (m == null || Merchants.ShopsOf(g, m).Count == 0) return "商人不在鎮上";
            var b = MerchantBooks(g, m).FirstOrDefault(x => x.Id == bookId);
            if (b == null) return "商人這週沒帶這本書";
            if (g.Gold < MerchantPrice(b, m)) return "艾格爾不足";
            return null;
        }

        public static void Buy(Game g, int merchantId, string bookId)
        {
            if (WhyNotBuy(g, merchantId, bookId) != null) return;
            var m = g.Merchants.First(x => x.Id == merchantId);
            var b = Catalog.Item(bookId);
            int price = MerchantPrice(b, m);
            g.Gold -= price;
            m.Gold += price;
            Books.Out(g, Books.BookBuy, price);
            AddToShelf(g, bookId, null, "");
            G.AddLog(g, $"📚 向{m.Name}買了《{b.Name}》（{G.Money(price)}），放上了公會的書架。");
        }

        // ── 隨機事件「旅行學者」 ──
        /// <summary>學者帶來的書（看事件發生的日子決定）</summary>
        public static ItemDef EventBook(GameEvent e)
        {
            var pool = BooksFrom("event").OrderBy(b => b.Id).ToList();
            return pool.Count == 0 ? null : pool[(e.Day * 13 % pool.Count + pool.Count) % pool.Count];
        }

        public static int EventPrice(ItemDef b) => (int)Math.Round(b.Price * 0.7 / 10) * 10;

        /// <summary>給機器人：替還沒在讀書的人挑一本能讀的</summary>
        public static void AutoAssign(Game g)
        {
            foreach (var m in g.Members.Where(x => x.Study != null && x.Study.Reading == null))
            {
                var b = g.Shelf.Where(kv => kv.Value > 0).Select(kv => Catalog.Item(kv.Key)).FirstOrDefault(x => x != null && WhyNotRead(m.Study, x, true) == null);
                if (b != null) m.Study.Reading = b.Id;
            }
            foreach (var h in g.Hands.Where(x => x.Study != null && x.Study.Reading == null))
            {
                var b = g.Shelf.Where(kv => kv.Value > 0).Select(kv => Catalog.Item(kv.Key)).FirstOrDefault(x => x != null && WhyNotRead(h.Study, x, false) == null);
                if (b != null) h.Study.Reading = b.Id;
            }
        }
    }
}
