// 魔物突襲（設計見 docs/guild-design.md 第十節）：
// 第三章起，魔物會在晚上攻進城鎮。偵察兵可能提前發現（預警）；突襲時鎮上的冒險者、公會兵、公會長與守兵一起防守。
// 緊急委託：領主出一筆獎金，參戰的團隊依貢獻（擊倒數）分配，公會留兩成；戰利品各自拿。守兵不分獎金。
// 衝到公會門口的魔物會搶走艾格爾，領主的信任也會下降。城鎮裡的戰鬥在 Sim 裡進行。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class Raid
    {
        /// <summary>第幾天、幾點攻來</summary>
        public int Day, Hour = 20;
        public int Count, Rank;
        /// <summary>有沒有被偵察兵提前發現</summary>
        public bool Warned;
        /// <summary>被趕走的奧斯瓦德帶來的傭兵（第四章）</summary>
        public bool Mercs;
        public bool Active;
        /// <summary>已經出現的魔物數量</summary>
        public int Spawned;
        /// <summary>開始後過了幾小時</summary>
        public double T;
        public int Killed, Reached;
        /// <summary>每個團隊擊倒的數量（0 是公會長與公會兵）</summary>
        public Dictionary<int, int> Contrib = new Dictionary<int, int>();
        /// <summary>領主出的獎金</summary>
        public int Pool;
        /// <summary>打烊時沒人值夜：緊急委託還沒發布（冒險者不會出來迎戰），等到 T 到 PostAt 才發布</summary>
        public bool Waiting;
        public double PostAt;
    }

    public static class Raids
    {
        /// <summary>突襲最多打幾小時，時間到剩下的魔物會撤退</summary>
        public const double MaxHours = 8;
        public const double GuildCut = 0.2;
        public const int PactCost = 150 * Data.K;

        public static bool On(Game g) => g.Story.Chapter >= 3;

        /// <summary>安排一次突襲</summary>
        public static void Schedule(Game g, int day, bool warned, bool mercs = false)
        {
            int frontier = Math.Min(g.Cleared, Data.Dungeons.Length - 1);
            int rank = Math.Max(1, Data.Dungeons[frontier].Rank - 1);
            int count = 5 + g.Cleared + g.Day / 25;
            g.Raid = new Raid { Day = day, Count = count, Rank = rank, Warned = warned, Mercs = mercs, Pool = count * (15 + 5 * rank) * Data.K };
            if (warned) G.AddLog(g, $"⚠️ 突襲預警：大約 {count} 隻{(mercs ? "傭兵" : "魔物")}會在第 {day} 天晚上 {g.Raid.Hour} 點攻來。");
        }

        /// <summary>每天早上：第三章起，每 12～18 天來一次（沒預警）</summary>
        public static void Daily(Game g)
        {
            if (!On(g) || g.Raid != null) return;
            if (g.NextRaidDay == 0) g.NextRaidDay = g.Day + 12;
            if (g.Day >= g.NextRaidDay) Schedule(g, g.Day + 3, false);
        }

        /// <summary>偵察兵回來時，可能發現即將到來的突襲</summary>
        public static string Scout(Game g, Scout s)
        {
            var r = g.Raid;
            if (r == null || r.Warned || r.Active || r.Day - g.Day > 3) return null;
            if (G.Rand(g) >= 0.4 + 0.15 * s.Skill) return null;
            r.Warned = true;
            return $"發現大約 {r.Count} 隻魔物正往霜溪鎮移動，第 {r.Day} 天晚上 {r.Hour} 點會攻來！";
        }

        /// <summary>今天會有預警過的突襲：冒險者留在鎮上準備</summary>
        /// <summary>沒人值夜時，緊急委託延後幾小時發布（要先把公會長叫醒）</summary>
        public const double WakeHours = 2;

        /// <summary>突襲開始：營業中或有人值夜就馬上發布緊急委託，否則要等公會長被叫醒</summary>
        public static void Begin(Game g)
        {
            var r = g.Raid;
            r.Active = true;
            string who = r.Mercs ? "奧斯瓦德帶著傭兵攻進霜溪鎮！" : "魔物攻進霜溪鎮！";
            if (Guild.IsOpen(g) || Guild.NightWatch(g))
            {
                G.AddLog(g, $"⚔️ {who}" + (Guild.IsOpen(g) ? "" : "值夜的工人立刻敲鐘，") + "公會發布緊急委託，鎮上的人一起迎戰！");
                return;
            }
            r.Waiting = true;
            r.PostAt = WakeHours;
            G.AddLog(g, $"⚔️ {who}公會已經打烊、沒人值夜，緊急委託要等公會長被叫醒才能發布（約 {WakeHours:0} 小時）。現在只有守兵和公會兵在擋。");
        }

        /// <summary>每一步：時間到了就發布緊急委託</summary>
        public static void StepPost(Game g)
        {
            var r = g.Raid;
            if (r == null || !r.Waiting || r.T < r.PostAt) return;
            r.Waiting = false;
            G.AddLog(g, "📢 公會長被叫醒了，緊急委託發布，冒險者們衝出來迎戰！");
        }

        /// <summary>突襲中這個人會不會出來打：緊急委託還沒發布時，只有公會兵會出手</summary>
        public static bool Fights(Game g, Adventurer m) => g.Raid != null && g.Raid.Active && (!g.Raid.Waiting || m.Soldier);

        public static bool Bracing(Game g) => g.Raid != null && g.Raid.Warned && (g.Raid.Day == g.Day || g.Raid.Active);

        /// <summary>守兵放箭的傷害：簽了城防協議 ×1.6；完成支線「守兵與傭兵」（旗標 drill）後 ×2</summary>
        public static int GuardPower(Game g) => (int)Math.Round((6 + 2 * g.Raid.Rank) * (!Pact(g) ? 1 : g.Story.Flags.Contains("drill") ? 2 : 1.6) * Builders.GuardMul(g));
        public static bool Pact(Game g) => g.Story.Flags.Contains("pact");

        public static string WhyNotPact(Game g)
        {
            if (Pact(g)) return "已經簽了";
            if (g.RaidsDefended < 1) return "先一起守住一次突襲";
            if (g.Trust < 40 && g.Gold < PactCost) return $"信任度不到 40，要付 {G.Money(PactCost)}的守兵裝備費";
            return null;
        }

        /// <summary>城防協議：信任度不到 40 時要付守兵的裝備費。簽了之後守兵更強</summary>
        public static void SignPact(Game g)
        {
            if (WhyNotPact(g) != null) return;
            if (g.Trust < 40) g.Gold -= PactCost;
            g.Story.Flags.Add("pact");
            G.AddLog(g, "🛡️ 和守兵隊長哈爾德簽訂了城防協議：突襲時守兵聽公會長指揮，戰力提高。");
        }

        /// <summary>突襲結束：發獎金、算信任與聲望</summary>
        public static void Resolve(Game g, List<string> lines)
        {
            var r = g.Raid;
            g.Raid = null;
            g.NextRaidDay = g.Day + G.RandInt(g, 12, 18);
            bool held = r.Reached < Math.Max(1, r.Count / 3);
            int pool = held ? r.Pool : r.Pool / 2;
            int total = r.Contrib.Values.Sum();
            int paid = 0;
            foreach (var kv in r.Contrib)
            {
                var t = G.TeamOf(g, kv.Key);
                if (t == null || total == 0) continue;
                int share = (int)Math.Floor(pool * (1 - GuildCut) * kv.Value / total);
                var ms = Guild.TeamMembers(g, t);
                if (ms.Count == 0) continue;
                foreach (var m in ms) m.Gold += share / ms.Count;
                paid += share;
                t.Rep = Math.Min(100, t.Rep + 3);
            }
            int keep = pool - paid;
            g.Gold += keep;
            g.Stats.Income += keep;
            if (held)
            {
                g.RaidsDefended++;
                Town.AddTrust(g, 4);
                g.Fame += 3;
            }
            Town.AddTrust(g, -2 * r.Reached);
            string who = string.Join("、", r.Contrib.Where(kv => G.TeamOf(g, kv.Key) != null).OrderByDescending(kv => kv.Value).Select(kv => $"{G.TeamOf(g, kv.Key).Name} {kv.Value}"));
            lines.Add((held ? "🛡️ 守住了突襲！" : "💥 突襲造成了損失。") + $"擊倒 {r.Killed} 隻，{r.Reached} 隻衝到公會門口。領主的獎金 {G.Money(pool)}：" + (who.Length > 0 ? $"依貢獻分給 {who}，" : "") + $"公會留下 {keep}。");
        }
    }
}
