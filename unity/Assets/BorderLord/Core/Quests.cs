// 委託：討伐（在練怪區打倒 N 隻）、收集（交付素材）、製作（交付商品）、地城（攻破指定地城）。
// 流程：告示板 → 公會受理 → 櫃台開標 → 冒險團隊投標 → 決標（或直接指名）→ 團隊執行 → 委託人付錢，公會付團隊的標價、留下差額。
// 製作委託由公會自己交貨，不招標。期限內沒完成會扣聲望。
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
        public const string Board = "board", Queued = "queued", Bidding = "bidding", Assigned = "assigned";
        /// <summary>招標開始後幾小時自動決標（有開啟自動決標時）</summary>
        public const double BidHours = 4;
        /// <summary>指名委託：付給團隊的比例比較高</summary>
        public const double NamedRate = 0.85;

        public static string Title(Quest q)
        {
            switch (q.Kind)
            {
                case Hunt: return $"討伐：在{Data.Fields[q.Target].Name}打倒 {q.Count} 隻魔物";
                case Collect: return $"收集：交付 {Data.Mats[q.Target].Icon}{Data.Mats[q.Target].Name} ×{q.Count}";
                case CraftKind: return $"製作：交付 {Economy.ItemIcon(q.Target)}{Economy.ItemName(q.Target)} ×{q.Count}";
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
            if (q.From != null) return q.From;
            var list = clients[q.Kind];
            return list[q.Id % list.Length];
        }

        static int MatsValue(Dictionary<string, int> cost) => cost.Sum(kv => Data.Mats[kv.Key].Value * kv.Value);

        /// <summary>隨機產生一個委託（報酬依公會等級提高）；沒有合適的就回傳 null</summary>
        public static Quest Make(Game g)
        {
            var q = MakeRaw(g);
            if (q != null) q.Gold = M.Round(q.Gold * Growth.RewardMul(g));
            return q;
        }

        static Quest MakeRaw(Game g)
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
                    q.Gold = M.Round(count * (6 + 4 * rank) * Data.K);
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
                    var items = new[] { Data.Potion }.Where(i => G.LevelOf(g, Data.Recipes[i].Shop) >= Data.Recipes[i].Lv).Concat(Data.ShopList.SelectMany(sh => Catalog.Loaded ? Catalog.GearOf(sh, G.LevelOf(g, sh)).Where(it => it.ShopLv <= 2 && Catalog.Recipe(it.Id).Mats.Keys.All(k => Data.MatList.Contains(k))).Select(it => it.Id) : Enumerable.Empty<string>())).ToList();
                    if (items.Count == 0) return null;
                    string item = items[(int)(G.Rand(g) * items.Count)];
                    int count = item == Data.Potion ? G.RandInt(g, 3, 6) : G.RandInt(g, 1, 2);
                    q.Target = item;
                    q.Count = count;
                    q.Gold = M.Round(count * MatsValue(Economy.ItemMats(item)) * 2.4 + 20 * Data.K);
                    q.Fame = 3;
                    return q;
                }
                default:
                {
                    int d = G.RandInt(g, 0, Math.Min(Math.Min(g.Cleared, g.Discovered - 1), Data.Dungeons.Length - 1));
                    q.Reward = d >= 2 ? new Dictionary<string, int> { [Data.Crystal] = 1 + d / 2 } : new Dictionary<string, int> { [Data.Ore] = 3 };
                    q.Target = d.ToString();
                    q.Count = 1;
                    q.Gold = (80 + 70 * Data.Dungeons[d].Rank) * Data.K;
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
                var t = G.TeamOf(g, q.Team);
                if (t != null) t.Rep = Math.Max(0, t.Rep - 10);
                log.Add($"📋 委託失敗：「{Title(q)}」過期了，聲望 −{FailFame}。");
            }
            g.Quests.RemoveAll(x => x.Deadline < g.Day);
            g.Jobs.RemoveAll(j => j.Kind == Guild.PostTender && !g.Quests.Any(q => q.Id == j.Quest));
            LordQuest(g, log);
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

        /// <summary>領主一直掛著「攻破下一個地城」的委託（主線的推進）</summary>
        public static string LordClient => "領主 " + Town.LordName;
        public static void LordQuest(Game g, List<string> log)
        {
            if (g.Cleared >= Data.Dungeons.Length || !Staff.Known(g, g.Cleared)) return;
            string target = g.Cleared.ToString();
            if (g.Quests.Any(q => q.Kind == DungeonKind && q.Target == target && q.From == LordClient)) return;
            var d = Data.Dungeons[g.Cleared];
            var q2 = new Quest
            {
                Id = g.NextUid++, Kind = DungeonKind, Target = target, Count = 1, From = LordClient,
                Gold = (120 + 90 * d.Rank) * Data.K, Fame = 4 + g.Cleared, Deadline = g.Day + (g.Cleared == 0 ? Story.GoblinDeadline - g.Day + 3 : 16),
            };
            if (q2.Deadline <= g.Day) q2.Deadline = g.Day + 5;
            g.Quests.Add(q2);
            log.Add($"📋 領主{Town.LordName}的委託：「{Title(q2)}」。");
        }

        public static string WhyNotAccept(Game g, int id)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == id);
            if (q == null || q.Accepted) return "沒有這個委託";
            if (g.Quests.Count(x => x.Accepted) >= Growth.ActiveMax(g)) return $"最多同時受理 {Growth.ActiveMax(g)} 個委託（公會等級越高越多）";
            return null;
        }

        /// <summary>受理：製作委託由公會自己交貨；其他的交給櫃台招標</summary>
        public static void Accept(Game g, int id)
        {
            if (WhyNotAccept(g, id) != null) return;
            var q = g.Quests.First(x => x.Id == id);
            if (q.Kind == CraftKind)
            {
                q.Status = Assigned;
                q.Team = 0;
                return;
            }
            q.Status = Queued;
            g.Jobs.Add(new CounterJob { Id = g.NextId++, Kind = Guild.PostTender, Quest = q.Id });
        }

        public static void Abandon(Game g, int id)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == id && x.Accepted);
            if (q == null) return;
            g.Quests.Remove(q);
            g.Jobs.RemoveAll(j => j.Kind == Guild.PostTender && j.Quest == id);
            g.Fame = Math.Max(0, g.Fame - FailFame);
            G.AddLog(g, $"📋 放棄了委託「{Title(q)}」，聲望 −{FailFame}。");
        }

        // ── 招標 ──
        /// <summary>委託的難度（對應冒險者等級）</summary>
        public static double Difficulty(Quest q)
        {
            switch (q.Kind)
            {
                case Hunt: return Data.Fields[q.Target].Min + 1;
                case Collect: return q.Target == Data.Crystal ? 9 : q.Target == Data.Bone ? 5 : 2;
                case DungeonKind: return Data.Dungeons[int.Parse(q.Target)].Rank + 0.5;
                default: return 1;
            }
        }

        /// <summary>團隊完成委託的機會（0.05～0.95）：看平均等級、人數</summary>
        public static double Chance(Game g, Team t, Quest q)
        {
            var ms = Guild.TeamMembers(g, t);
            if (ms.Count == 0) return 0;
            double avg = ms.Average(m => m.Lv);
            double c = 0.6 + 0.12 * (avg - Difficulty(q)) + 0.06 * (ms.Count - 2) + (t.Rep - 50) * 0.002;
            // 地城很危險：人少、裝備差的團隊沒什麼把握
            if (q.Kind == DungeonKind)
            {
                double gear = ms.Average(m => m.Weapon + m.Armor);
                c = 0.42 + 0.1 * (avg - Difficulty(q)) + 0.08 * (ms.Count - 3) + 0.03 * gear + (t.Rep - 50) * 0.002;
            }
            return Math.Max(0.05, Math.Min(0.95, c));
        }

        /// <summary>團隊開的價：越有把握的團隊開價越高</summary>
        public static int Ask(Game g, Team t, Quest q) => M.Round(q.Gold * (0.45 + 0.35 * Chance(g, t, q)));

        /// <summary>沒在做委託、有人在鎮上的團隊可以投標</summary>
        public static bool TeamFree(Game g, Team t) => t.Members.Count > 0 && Guild.QuestOf(g, t) == null;

        public static void OpenTender(Game g, int questId)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == questId && x.Status == Queued);
            if (q == null) return;
            q.Status = Bidding;
            q.BidT = 0;
            q.Bids.Clear();
            CollectBids(g, q);
            G.AddLog(g, $"📢 委託「{Title(q)}」開始招標。");
        }

        static void CollectBids(Game g, Quest q)
        {
            q.Bids.RemoveAll(b => G.TeamOf(g, b.Team) == null || !TeamFree(g, G.TeamOf(g, b.Team)));
            foreach (var t in g.Teams)
            {
                if (!TeamFree(g, t) || q.Bids.Any(b => b.Team == t.Id)) continue;
                // 太沒把握的團隊不投標（地城要更有把握）
                if (Chance(g, t, q) < (q.Kind == DungeonKind ? 0.5 : 0.25)) continue;
                q.Bids.Add(new Bid { Team = t.Id, Price = Ask(g, t, q) });
            }
        }

        /// <summary>招標中的委託：更新投標，時間到就自動決標</summary>
        public static void StepTenders(Game g)
        {
            foreach (var q in g.Quests.Where(x => x.Status == Bidding).ToList())
            {
                CollectBids(g, q);
                if (g.AutoAward && q.BidT >= BidHours && q.Bids.Count > 0)
                {
                    var best = q.Bids.OrderByDescending(b => Chance(g, G.TeamOf(g, b.Team), q) * (q.Gold - b.Price) - (1 - Chance(g, G.TeamOf(g, b.Team), q)) * q.Gold * 0.3).First();
                    Award(g, q.Id, best.Team);
                }
            }
        }

        public static string WhyNotAward(Game g, int questId, int teamId)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == questId);
            var t = G.TeamOf(g, teamId);
            if (q == null || q.Status != Bidding) return "沒有在招標";
            if (t == null || !q.Bids.Any(b => b.Team == teamId)) return "這個團隊沒有投標";
            if (!TeamFree(g, t)) return "這個團隊已經有委託";
            return null;
        }

        /// <summary>決標：交給投標的團隊，完成後付它開的價</summary>
        public static void Award(Game g, int questId, int teamId)
        {
            if (WhyNotAward(g, questId, teamId) != null) return;
            var q = g.Quests.First(x => x.Id == questId);
            var t = G.TeamOf(g, teamId);
            q.Status = Assigned;
            q.Team = teamId;
            q.Pay = q.Bids.First(b => b.Team == teamId).Price;
            q.Bids.Clear();
            G.AddLog(g, $"🤝 「{t.Name}」得標：「{Title(q)}」（完成後付 {G.Money(q.Pay)}）。");
        }

        public static string WhyNotName(Game g, int questId, int teamId)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == questId);
            var t = G.TeamOf(g, teamId);
            if (q == null || q.Kind == CraftKind) return "沒有這個委託";
            if (q.Status == Assigned) return "已經交給團隊了";
            if (!q.Accepted && g.Quests.Count(x => x.Accepted) >= Growth.ActiveMax(g)) return $"最多同時受理 {Growth.ActiveMax(g)} 個委託";
            if (t == null) return "沒有這個團隊";
            if (!TeamFree(g, t)) return "這個團隊已經有委託";
            return null;
        }

        public static int NamedPay(Quest q) => M.Round(q.Gold * NamedRate);

        /// <summary>指名委託：不經過櫃台招標，直接交給指定的團隊，付比較高的價</summary>
        public static void Name(Game g, int questId, int teamId)
        {
            if (WhyNotName(g, questId, teamId) != null) return;
            var q = g.Quests.First(x => x.Id == questId);
            g.Jobs.RemoveAll(j => j.Kind == Guild.PostTender && j.Quest == questId);
            q.Status = Assigned;
            q.Team = teamId;
            q.Pay = NamedPay(q);
            q.Bids.Clear();
            G.AddLog(g, $"🤝 指名「{G.TeamOf(g, teamId).Name}」接下「{Title(q)}」（完成後付 {G.Money(q.Pay)}）。");
        }

        /// <summary>團隊解散時，手上的委託退回招標</summary>
        public static void Reopen(Game g, Quest q)
        {
            q.Status = Bidding;
            q.Team = 0;
            q.Pay = 0;
            q.BidT = 0;
            q.Bids.Clear();
        }

        /// <summary>團隊出征地城失敗（撤退或潰敗）：放棄這件委託，退回招標</summary>
        public static void OnDungeonFail(Game g, int d, IList<int> party)
        {
            foreach (var q in g.Quests.Where(x => x.Status == Assigned && x.Kind == DungeonKind && x.Target == d.ToString() && x.Team != 0).ToList())
            {
                if (!party.Any(id => G.Member(g, id)?.Team == q.Team) && G.TeamOf(g, q.Team) != null) continue;
                var t = G.TeamOf(g, q.Team);
                if (t != null)
                {
                    t.Rep = Math.Max(0, t.Rep - 5);
                    G.AddLog(g, $"📋 「{t.Name}」沒能完成「{Title(q)}」，委託退回重新招標。");
                }
                Reopen(g, q);
            }
        }

        /// <summary>團隊在做的委託（介面與即時模擬用）</summary>
        public static Quest OfTeam(Game g, int teamId) => teamId == 0 ? null : g.Quests.FirstOrDefault(q => q.Status == Assigned && q.Team == teamId);

        /// <summary>公會也可以直接用倉庫的素材與商品交付收集、製作委託（團隊就不必做了）</summary>
        public static string WhyNotDeliver(Game g, int id)
        {
            var q = g.Quests.FirstOrDefault(x => x.Id == id && x.Accepted);
            if (q == null) return "沒有這個委託";
            if (q.Kind == Collect) return G.Get(g.Items, q.Target) >= q.Count - q.Progress ? null : $"{Data.Mats[q.Target].Name}不夠";
            if (q.Kind == CraftKind) return Economy.StockOf(g, q.Target) >= q.Count ? null : $"{Economy.ItemName(q.Target)}庫存不夠";
            return "這個委託會自動完成";
        }
        public static void Deliver(Game g, int id)
        {
            if (WhyNotDeliver(g, id) != null) return;
            var q = g.Quests.First(x => x.Id == id);
            if (q.Kind == Collect) G.Take(g, new Dictionary<string, int> { [q.Target] = q.Count - q.Progress });
            else Economy.TakeStock(g, q.Target, q.Count);
            Complete(g, q);
        }

        /// <summary>完成：委託人付錢給公會，公會付團隊的標價（由還在的隊員平分）</summary>
        static void Complete(Game g, Quest q, bool teamDidIt = false)
        {
            g.Quests.Remove(q);
            g.Stats.QuestsDone++;
            g.Gold += q.Gold;
            g.Fame += q.Fame;
            g.Stats.Income += q.Gold;
            G.Give(g.Items, q.Reward);
            string extra = Economy.BagText(q.Reward);
            var t = G.TeamOf(g, q.Team);
            string paid = "";
            if (t != null && teamDidIt)
            {
                var ms = Guild.TeamMembers(g, t);
                int pay = Math.Min(q.Pay, g.Gold);
                g.Gold -= pay;
                if (ms.Count > 0) foreach (var m in ms) m.Gold += pay / ms.Count;
                g.Ledger.Desk += q.Gold - pay;
                t.Rep = Math.Min(100, t.Rep + 5);
                paid = $"，付給「{t.Name}」{pay}";
            }
            else g.Ledger.Desk += q.Gold;
            G.AddLog(g, $"📋 委託完成：「{Title(q)}」，委託金 +{q.Gold}{paid}、聲望 +{q.Fame}{(extra.Length > 0 ? $"、{extra}" : "")}。");
        }

        // ── 進度（由即時模擬呼叫） ──
        /// <summary>在練怪區打倒魔物：只算接了這個討伐委託的團隊</summary>
        public static void OnFieldKill(Game g, string f, Adventurer killer)
        {
            if (killer == null) return;
            foreach (var q in g.Quests.Where(x => x.Status == Assigned && x.Kind == Hunt && x.Target == f && x.Team != 0 && x.Team == killer.Team).ToList())
            {
                q.Progress++;
                if (q.Progress >= q.Count) Complete(g, q, true);
            }
        }

        /// <summary>冒險者到櫃台時，把收集委託要的素材交進去</summary>
        public static void DeliverFromBag(Game g, Adventurer m)
        {
            foreach (var q in g.Quests.Where(x => x.Status == Assigned && x.Kind == Collect && x.Team != 0 && x.Team == m.Team).ToList())
            {
                int have = G.Get(m.Bag, q.Target);
                int give = Math.Min(have, q.Count - q.Progress);
                if (give <= 0) continue;
                m.Bag[q.Target] = have - give;
                q.Progress += give;
                if (q.Progress >= q.Count) Complete(g, q, true);
            }
        }

        /// <summary>攻破地城：受理中的同一個地城委託都完成；隊伍裡有得標團隊的人才付團隊的錢</summary>
        public static void OnDungeonClear(Game g, int d, IList<int> party = null)
        {
            foreach (var q in g.Quests.Where(x => x.Accepted && x.Kind == DungeonKind && x.Target == d.ToString()).ToList())
            {
                q.Progress = 1;
                bool team = party != null && q.Team != 0 && party.Any(id => G.Member(g, id)?.Team == q.Team);
                Complete(g, q, team);
            }
        }
    }
}
