// 偵察兵與公會兵（設計見 docs/guild-design.md 第六、七節）。
// 偵察兵：派到城外的區域探查，回來時回報：新地城、野生魔物群、臨時狀況（遺跡、商隊、受困的旅人）。可能受傷或失蹤。
// 公會兵：公會自己招募、付薪水的戰鬥人員；公會長自己的遠征只能帶公會兵。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class Scout
    {
        public int Id;
        public string Name;
        /// <summary>能力 1～3：越高越容易發現東西、越不容易出事</summary>
        public int Skill;
        public int Wage, Fee;
        /// <summary>正在探查的區域（練怪區代號；null 是在公會待命）</summary>
        public string Region;
        /// <summary>還要幾小時回來</summary>
        public double Left;
        /// <summary>受傷休養到第幾天（含）</summary>
        public int HurtUntil;
    }

    public static class Staff
    {
        static readonly string[] scoutNames = { "羅文", "席拉", "達克", "伊莉", "芬恩", "柯拉", "傑德", "諾娃", "沃克", "黛西" };

        // ── 地城的發現 ──
        /// <summary>每個地城在哪個區域附近（偵察兵要到那裡才找得到）</summary>
        public static readonly string[] DungeonRegion = { Data.Meadow, Data.Forest, Data.Wastes, Data.Forest, Data.Wastes, Data.Wastes, Data.Wastes };
        /// <summary>地城有沒有被發現（第一個哥布林洞窟一開始就知道）</summary>
        public static bool Known(Game g, int d) => d < g.Discovered;

        // ── 偵察兵 ──
        public static int MaxScouts(Game g) => 1 + Math.Max(1, G.LevelOf(g, Data.Guild)) / 2;
        public static double Hours(string region) => region == Data.Meadow ? 10 : region == Data.Forest ? 14 : 18;
        static double Danger(string region) => region == Data.Meadow ? 0.04 : region == Data.Forest ? 0.1 : 0.18;

        public static void RefreshScoutCands(Game g)
        {
            g.ScoutCands.Clear();
            int n = G.Rand(g) < 0.5 ? 1 : 2;
            for (int i = 0; i < n; i++)
            {
                int skill = G.Rand(g) < 0.5 ? 1 : G.Rand(g) < 0.7 ? 2 : 3;
                var used = new HashSet<string>(g.Scouts.Select(s => s.Name).Concat(g.ScoutCands.Select(s => s.Name)));
                var free = scoutNames.Where(x => !used.Contains(x)).ToList();
                string name = free.Count > 0 ? G.Pick(g, free) : G.Pick(g, scoutNames) + "二世";
                g.ScoutCands.Add(new Scout { Id = g.NextId++, Name = name, Skill = skill, Wage = (3 + 2 * skill) * Data.K, Fee = (20 * skill + 10) * Data.K });
            }
        }

        public static string WhyNotHireScout(Game g, int id)
        {
            var c = g.ScoutCands.FirstOrDefault(s => s.Id == id);
            if (g.Over != null) return "這一局已經結束";
            if (c == null) return "這位應徵者已經離開";
            if (g.Scouts.Count >= MaxScouts(g)) return $"最多 {MaxScouts(g)} 位偵察兵（升級公會可以增加）";
            if (g.Gold < c.Fee) return "艾格爾不足";
            return null;
        }

        public static void HireScout(Game g, int id)
        {
            if (WhyNotHireScout(g, id) != null) return;
            var c = g.ScoutCands.First(s => s.Id == id);
            g.ScoutCands.Remove(c);
            g.Gold -= c.Fee;
            Books.Out(g, Books.Hire, c.Fee);
            g.Scouts.Add(c);
            G.AddLog(g, $"🔭 雇用了偵察兵{c.Name}。");
        }

        public static void FireScout(Game g, int id)
        {
            var s = g.Scouts.FirstOrDefault(x => x.Id == id);
            if (s == null || s.Region != null) return;
            g.Scouts.Remove(s);
            G.AddLog(g, $"偵察兵{s.Name}離開了公會。");
        }

        public static string WhyNotSendScout(Game g, int id, string region)
        {
            var s = g.Scouts.FirstOrDefault(x => x.Id == id);
            if (s == null) return "沒有這位偵察兵";
            if (!Data.FieldList.Contains(region)) return "沒有這個區域";
            if (s.Region != null) return "正在外面探查";
            if (s.HurtUntil >= g.Day) return "受傷休養中";
            return null;
        }

        public static void SendScout(Game g, int id, string region)
        {
            if (WhyNotSendScout(g, id, region) != null) return;
            var s = g.Scouts.First(x => x.Id == id);
            s.Region = region;
            s.Left = Hours(region);
            G.AddLog(g, $"🔭 偵察兵{s.Name}出發探查{Data.Fields[region].Name}（約 {Hours(region):0} 小時）。");
        }

        /// <summary>即時模擬每一步：探查中的偵察兵時間到就回來回報</summary>
        public static void Step(Game g, double dt)
        {
            double h = Guild.Hours(dt);
            foreach (var s in g.Scouts.ToList())
            {
                if (s.Region == null) continue;
                s.Left -= h;
                if (s.Left <= 0) Return(g, s);
            }
        }

        static void Report(Game g, string text)
        {
            g.ScoutReports.Insert(0, $"{Data.DateLabel(g.Day)}：{text}");
            if (g.ScoutReports.Count > 20) g.ScoutReports.RemoveRange(20, g.ScoutReports.Count - 20);
            G.AddLog(g, "🔭 " + text);
        }

        static void Return(Game g, Scout s)
        {
            string region = s.Region;
            string where = Data.Fields[region].Name;
            s.Region = null;
            s.Left = 0;
            // 出事：受傷休養，或失蹤
            double risk = Danger(region) * (1.4 - 0.3 * s.Skill);
            if (G.Rand(g) < risk)
            {
                if (G.Rand(g) < 0.25)
                {
                    g.Scouts.Remove(s);
                    Report(g, $"偵察兵{s.Name}在{where}失蹤了……");
                    return;
                }
                s.HurtUntil = g.Day + 2;
                Report(g, $"偵察兵{s.Name}在{where}受了傷，要休養兩天。");
            }
            var found = new List<string>();
            // 新地城
            // 深淵之門要等封印的魔晶準備好，守門人才會指路
            // 深淵裂隙要等主線完成
            bool sealOk = (g.Discovered != Data.AbyssIndex || g.Story.Flags.Contains("seal_ready")) && (g.Discovered != Data.RiftIndex || g.Story.Flags.Contains("main_done"));
            if (sealOk && g.Discovered < Data.Dungeons.Length && DungeonRegion[g.Discovered] == region && G.Rand(g) < 0.35 + 0.2 * s.Skill)
            {
                var d = Data.Dungeons[g.Discovered];
                g.Discovered++;
                found.Add($"在{where}深處發現了新的地城「{d.Name}」！");
                var extra = new List<string>();
                Quests.LordQuest(g, extra);
                foreach (var line in extra) G.AddLog(g, line);
            }
            var warn = Raids.Scout(g, s);
            if (warn != null) found.Add(warn);
            // 野生魔物群：變成討伐委託
            if (G.Rand(g) < 0.35 && g.Quests.Count(q => !q.Accepted) < Quests.BoardMax + 1 && g.Fame >= Data.Fields[region].Fame)
            {
                int rank = Data.FieldRank(region, g.Day);
                int count = G.RandInt(g, 6, 10);
                var q = new Quest
                {
                    Id = g.NextUid++, Kind = Quests.Hunt, Target = region, Count = count, Gold = M.Round(count * (8 + 5 * rank)), Fame = 3,
                    Deadline = g.Day + G.RandInt(g, 4, 6), From = "偵察兵的回報",
                };
                g.Quests.Add(q);
                found.Add($"在{where}發現一群野生魔物，告示板多了討伐委託。");
            }
            // 臨時狀況
            if (G.Rand(g) < 0.3)
            {
                double r = G.Rand(g);
                if (r < 0.4)
                {
                    var drops = Data.Fields[region].Drops;
                    var bag = new Dictionary<string, int>();
                    for (int i = 0; i < 2 + s.Skill; i++) G.Give(bag, drops[(int)(G.Rand(g) * drops.Length)], 1);
                    G.Give(g.Items, bag);
                    found.Add($"在{where}找到一處遺跡，帶回了{Economy.BagText(bag)}。");
                }
                else if (r < 0.7)
                {
                    int gold = G.RandInt(g, 20, 50) * s.Skill;
                    g.Gold += gold;
                    g.Stats.Income += gold;
                    found.Add($"幫路過的商隊帶路，商隊付了 {G.Money(gold)}謝禮。");
                }
                else
                {
                    g.Fame += 2;
                    found.Add($"在{where}救了一位受困的旅人，公會的名聲傳開了（聲望 +2）。");
                }
            }
            if (found.Count == 0) found.Add($"在{where}繞了一圈，沒有特別的發現。");
            Report(g, $"偵察兵{s.Name}回來了：" + string.Join("", found));
        }

        // ── 公會兵 ──
        public static int MaxSoldiers(Game g) => 1 + Math.Max(1, G.LevelOf(g, Data.Guild));
        public static int SoldierCount(Game g) => g.Members.Count(m => m.Soldier);
        public static int SoldierWage(Adventurer a) => 2 + a.Lv;

        public static void RefreshSoldierCands(Game g)
        {
            g.SoldierCands.Clear();
            for (int i = 0; i < 2; i++)
            {
                int lv = Math.Max(1, Math.Min(15, 1 + g.Fame / 30 + G.RandInt(g, -1, 1)));
                var a = G.MakeAdventurer(g, G.Pick(g, Data.HireClasses), lv);
                g.SoldierCands.Add(G.ToVisitor(a, g.Day + 3, 20 + 15 * lv));
            }
        }

        public static string WhyNotHireSoldier(Game g, int id)
        {
            var c = g.SoldierCands.FirstOrDefault(s => s.Id == id);
            if (g.Over != null) return "這一局已經結束";
            if (c == null) return "這位應徵者已經離開";
            if (SoldierCount(g) >= MaxSoldiers(g)) return $"最多 {MaxSoldiers(g)} 位公會兵（升級公會可以增加）";
            if (g.Gold < c.Fee) return "艾格爾不足";
            return null;
        }

        public static void HireSoldier(Game g, int id)
        {
            if (WhyNotHireSoldier(g, id) != null) return;
            var c = g.SoldierCands.First(s => s.Id == id);
            g.SoldierCands.Remove(c);
            g.Gold -= c.Fee;
            Books.Out(g, Books.Hire, c.Fee);
            g.Members.Add(new Adventurer
            {
                Id = c.Id, Name = c.Name, Cls = c.Cls, Lv = c.Lv, Xp = c.Xp, Hp = c.Hp, Gold = c.Gold,
                Weapon = c.Weapon, Armor = c.Armor, Joined = g.Day, Soldier = true,
            });
            G.AddLog(g, $"🛡️ {c.Name}（{Data.Classes[c.Cls].Name} {c.Lv} 級）成為公會兵。");
        }

        /// <summary>每天發偵察兵與公會兵的薪水；發不出來可能會走</summary>
        public static int PayStaff(Game g, List<string> log)
        {
            int paid = 0;
            foreach (var s in g.Scouts.ToList())
            {
                if (g.Gold >= s.Wage)
                {
                    g.Gold -= s.Wage;
                    paid += s.Wage;
                }
                else if (s.Region == null && G.Rand(g) < 0.5)
                {
                    g.Scouts.Remove(s);
                    log.Add($"💸 偵察兵{s.Name}領不到薪水，離開了公會。");
                }
            }
            var away = G.AwayIds(g);
            foreach (var m in g.Members.Where(x => x.Soldier).ToList())
            {
                int w = SoldierWage(m);
                if (g.Gold >= w)
                {
                    g.Gold -= w;
                    m.Gold += w;
                    paid += w;
                }
                else if (!away.Contains(m.Id) && G.Rand(g) < 0.4)
                {
                    g.Members.Remove(m);
                    log.Add($"💸 公會兵{m.Name}領不到薪水，離開了公會。");
                }
            }
            return paid;
        }
    }
}
