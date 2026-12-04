// 委託告示板：討伐（在練怪區打倒 N 隻）、收集（交付素材）、製作（交付商品）、地城（攻破指定地城）。
// 告示板每天可能出現新委託；接受後要在期限內完成，失敗會扣聲望。由網頁版 quests.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Quests
    {
        public const int BoardMax = 3;
        public const int ActiveMax = 3;
        public const int FailFame = 3;
        public const string Hunt = "hunt", Collect = "collect", CraftKind = "craft", DungeonKind = "dungeon";

        public static string Title(Quest q)
        {
            switch (q.Kind)
            {
                case Hunt: return $"討伐：在{Data.Fields[q.Target].Name}打倒 {q.Count} 隻魔物";
                case Collect: return $"收集：交付 {Data.Mats[q.Target].Icon}{Data.Mats[q.Target].Name} ×{q.Count}";
                case CraftKind: return $"製作：交付 {Data.Recipes[q.Target].Icon}{Data.Recipes[q.Target].Name} ×{q.Count}";
                default: return $"討伐首領：攻破{Data.Dungeons[int.Parse(q.Target)].Name}";
            }
        }

        static readonly Dictionary<string, string[]> clients = new Dictionary<string, string[]>
        {
            [Hunt] = new[] { "村長", "牧場主人", "巡邏隊長" },
            [Collect] = new[] { "鐵匠學徒", "皮革商", "老藥師", "王都的學者" },
            [CraftKind] = new[] { "邊境哨所", "商隊領隊", "修道院" },
            [DungeonKind] = new[] { "王都騎士團", "冒險者協會本部" },
        };
        public static string Client(Quest q)
        {
            var list = clients[q.Kind];
            return list[q.Id % list.Length];
        }

        static int MatsValue(Dictionary<string, int> cost) => cost.Sum(kv => Data.Mats[kv.Key].Value * kv.Value);

        /// <summary>隨機產生一個委託；沒有合適的就回傳 null</summary>
        public static Quest Make(Game g)
        {
            var kinds = new List<string> { Hunt, Collect, Collect };
            if (G.LevelOf(g, Data.Apothecary) > 0 || G.LevelOf(g, Data.Weapon) > 0 || G.LevelOf(g, Data.Armor) > 0) kinds.Add(CraftKind);
            if (g.Cleared > 0) kinds.Add(DungeonKind);
            string kind = kinds[(int)(G.Rand(g) * kinds.Count)];
            int deadline = g.Day + G.RandInt(g, 6, 10);
            var q = new Quest { Id = g.NextUid++, Kind = kind, Deadline = deadline };
            switch (kind)
            {
                case Hunt:
                {
                    var open = Data.FieldList.Where(f => g.Fame >= Data.Fields[f].Fame).ToList();
                    string f = open[(int)(G.Rand(g) * open.Count)];
                    int count = G.RandInt(g, 5, 10);
                    int rank = Data.FieldRank(f, g.Day);
                    q.Target = f;
                    q.Count = count;
                    q.Gold = M.Round(count * (6 + 4 * rank));
                    q.Fame = 2;
                    return q;
                }
                case Collect:
                {
                    // 越後期越可能要稀有素材
                    string[] pool = g.Cleared >= 3 ? Data.MatList : g.Cleared >= 1 ? new[] { Data.Ore, Data.Hide, Data.Herb, Data.Bone } : new[] { Data.Ore, Data.Hide, Data.Herb };
                    string m = pool[(int)(G.Rand(g) * pool.Length)];
                    int count = m == Data.Crystal ? G.RandInt(g, 1, 3) : G.RandInt(g, 3, 8);
                    q.Target = m;
                    q.Count = count;
                    q.Gold = M.Round(count * Data.Mats[m].Value * 1.8);
                    q.Fame = 2;
                    return q;
                }
                case CraftKind:
                {
                    var items = new[] { Data.Potion, "weapon1", "armor1", "weapon2", "armor2" }.Where(i => G.LevelOf(g, Data.Recipes[i].Shop) >= Data.Recipes[i].Lv).ToList();
                    if (items.Count == 0) return null;
                    string item = items[(int)(G.Rand(g) * items.Count)];
                    int count = item == Data.Potion ? G.RandInt(g, 3, 6) : G.RandInt(g, 1, 2);
                    q.Target = item;
                    q.Count = count;
                    q.Gold = M.Round(count * MatsValue(Data.Recipes[item].Cost) * 2.4 + 20);
                    q.Fame = 3;
                    return q;
                }
                default:
                {
                    int d = G.RandInt(g, 0, Math.Min(g.Cleared, Data.Dungeons.Length - 1));
                    q.Reward = d >= 2 ? new Dictionary<string, int> { [Data.Crystal] = 1 + d / 2 } : new Dictionary<string, int> { [Data.Ore] = 3 };
                    q.Target = d.ToString();
                    q.Count = 1;
                    q.Gold = 80 + 70 * Data.Dungeons[d].Rank;
                    q.Fame = 4 + d;
                    q.Deadline = g.Day + G.RandInt(g, 8, 12);
                    return q;
                }
            }
        }

        /// <summary>每天早上：過期的委託處理掉，告示板補新的</summary>
        public static void Daily(Game g, List<string> log)
        {
            foreach (var q in g.Quests.Where(x => x.Deadline < g.Day).ToList())
            {
                if (!q.Accepted) continue;
                g.Fame = Math.Max(0, g.Fame - FailFame);
                log.Add($"📋 委託失敗：「{Title(q)}」過期了，聲望 −{FailFame}。");
            }
            g.Quests.RemoveAll(x => x.Deadline < g.Day);
            int board = g.Quests.Count(q => !q.Accepted);
            if (board < BoardMax && (board == 0 || G.Rand(g) < 0.55))
            {
                var q = Make(g);
                if (q != null)
                {
                    g.Quests.Add(q);
                    log.Add($"📋 告示板上有新委託：「{Title(q)}」。");
                }
            }
        }

        public static string WhyNotAccept(Game g, int id)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == id);
            if (q == null || q.Accepted) return "沒有這個委託";
            if (g.Quests.Count(x => x.Accepted) >= ActiveMax) return $"最多同時接 {ActiveMax} 個委託";
            return null;
        }
        public static void Accept(Game g, int id)
        {
            if (WhyNotAccept(g, id) != null) return;
            g.Quests.First(x => x.Id == id).Accepted = true;
        }
        public static void Abandon(Game g, int id)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == id && x.Accepted);
            if (q == null) return;
            g.Quests.Remove(q);
            g.Fame = Math.Max(0, g.Fame - FailFame);
            G.AddLog(g, $"📋 放棄了委託「{Title(q)}」，聲望 −{FailFame}。");
        }

        /// <summary>收集與製作委託要手動交付（素材和商品也可能要留著用）</summary>
        public static string WhyNotDeliver(Game g, int id)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == id && x.Accepted);
            if (q == null) return "沒有這個委託";
            if (q.Kind == Collect) return G.Get(g.Items, q.Target) >= q.Count ? null : $"{Data.Mats[q.Target].Name}不夠";
            if (q.Kind == CraftKind) return Economy.StockOf(g, q.Target) >= q.Count ? null : $"{Data.Recipes[q.Target].Name}庫存不夠";
            return "這個委託會自動完成";
        }
        public static void Deliver(Game g, int id)
        {
            if (WhyNotDeliver(g, id) != null) return;
            var q = g.Quests.First(x => x.Id == id);
            if (q.Kind == Collect) G.Take(g, new Dictionary<string, int> { [q.Target] = q.Count });
            else Economy.TakeStock(g, q.Target, q.Count);
            Complete(g, q);
        }

        static void Complete(Game g, Quest q)
        {
            g.Quests.Remove(q);
            g.Gold += q.Gold;
            g.Fame += q.Fame;
            g.Stats.Income += q.Gold;
            G.Give(g.Items, q.Reward);
            string extra = Economy.BagText(q.Reward);
            G.AddLog(g, $"📋 委託完成：「{Title(q)}」，金幣 +{q.Gold}、聲望 +{q.Fame}{(extra.Length > 0 ? $"、{extra}" : "")}。");
        }

        // ── 進度（由即時模擬呼叫） ──
        public static void OnFieldKill(Game g, string f)
        {
            foreach (var q in g.Quests.Where(x => x.Accepted && x.Kind == Hunt && x.Target == f).ToList())
            {
                q.Progress++;
                if (q.Progress >= q.Count) Complete(g, q);
            }
        }
        public static void OnDungeonClear(Game g, int d)
        {
            foreach (var q in g.Quests.Where(x => x.Accepted && x.Kind == DungeonKind && x.Target == d.ToString()).ToList())
            {
                q.Progress = 1;
                Complete(g, q);
            }
        }
    }
}
