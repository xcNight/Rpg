// 結束一天：施工、繳稅與薪水、領主審核申請、冒險者來訪、委託與事件。鎮上生活與遠征都在即時模擬裡（Sim）。
// 由網頁版 day.ts 移植。
using System;
using System.Collections.Generic;

namespace BorderLord.Core
{
    public static class Day
    {
        /// <summary>鎮上每天的基本回血比例</summary>
        public const double BaseHeal = 0.12;
        public const int VisitorStay = 3;
        public const int MaxVisitors = 3;

        /// <summary>每天的薪水：等級越高越貴</summary>
        public static int Salary(Adventurer a) => a.Lv + 1;

        public static void EndDay(Game g)
        {
            if (g.Over != null) return;
            var log = new List<string>();
            string act = G.MasterAvailable(g) ? g.MasterAction : "rest";

            // ── 施工 ──
            foreach (var b in g.Buildings)
            {
                if (b.Building == 0) continue;
                b.Building = Math.Max(0, b.Building - (act == "oversee" ? 2 : 1));
                if (b.Building == 0) log.Add($"🔨 {Data.Buildings[b.Id].Name}{(b.Lv > 1 ? $"升到 {b.Lv} 級" : "完工")}了。");
            }

            // 鎮上的回血、消費與訓練都在即時模擬裡發生，這裡只結算今天的帳
            int tavern = G.LevelOf(g, Data.Tavern);
            int residents = Town.ResidentSpending(g);
            g.Gold += residents;
            g.Stats.Income += residents;
            int shopIncome = g.Ledger.Shop + residents;
            int huntIncome = g.Ledger.Hunt;
            g.Ledger = new Ledger();

            // ── 公會長自己的行動 ──
            if (act == "train") GainLog(G.Master(g), 12 + 4 * G.Master(g).Lv, log);

            // ── 繳稅給領主（民宅的稅歸領主，公會依當天收入繳稅） ──
            int income = shopIncome + huntIncome;
            int tax = Town.PayTax(g, income, log);

            // ── 維護費與薪水 ──
            int upkeep = 0;
            foreach (var b in g.Buildings) if (b.Owner == Data.OwnerGuild) upkeep += Data.Buildings[b.Id].Upkeep * b.Lv;
            g.Gold = Math.Max(0, g.Gold - upkeep);
            var unpaid = new List<Adventurer>();
            int paid = 0;
            foreach (var m in g.Members)
            {
                if (m.Id == G.MasterId) continue;
                int s = Salary(m);
                if (g.Gold >= s)
                {
                    g.Gold -= s;
                    m.Gold += s;
                    paid += s;
                }
                else unpaid.Add(m);
            }
            var away = G.AwayIds(g);
            foreach (var m in unpaid)
            {
                if (away.Contains(m.Id) || G.Rand(g) >= 0.4)
                {
                    log.Add($"⚠️ 付不出{m.Name}的薪水，{m.Name}很不滿。");
                    continue;
                }
                g.Members.Remove(m);
                log.Add($"💸 {m.Name}領不到薪水，離開了公會。");
            }
            log.Insert(0, $"💰 {Data.DateLabel(g.Day)}結算：收入 {income}（商店 {shopIncome}、狩獵 {huntIncome}），支出 {upkeep + paid + tax}（維護 {upkeep}、薪水 {paid}、繳稅 {tax}）。");

            bool poster = act == "recruit" && g.Gold >= Actions.RecruitPoster;
            if (poster) g.Gold -= Actions.RecruitPoster;

            // ── 進入新的一天 ──
            g.Day++;

            // ── 領主：審核申請、自己蓋民宅 ──
            Town.Review(g, log);
            Town.LordBuilds(g, log);

            // ── 冒險者來訪 ──
            g.Visitors.RemoveAll(v => v.Until < g.Day);
            double chance = Math.Min(0.9, 0.2 + 0.2 * tavern + g.Fame / 300.0);
            if (g.Visitors.Count < MaxVisitors && (poster || G.Rand(g) < chance))
            {
                int baseLv = 1 + g.Fame / 25;
                int lv = Math.Max(1, Math.Min(20, baseLv + G.RandInt(g, -1, 1)));
                var a = G.MakeAdventurer(g, G.Pick(g, Data.HireClasses), lv);
                g.Visitors.Add(G.ToVisitor(a, g.Day + VisitorStay - 1, 25 * lv + 15));
                log.Add($"🍺 {a.Name}（{Data.Classes[a.Cls].Name} {lv} 級）來到鎮上，想加入公會。");
            }

            // ── 委託與事件 ──
            Quests.Daily(g, log);
            var ev = Events.Roll(g);
            if (ev != null) log.Add($"❗ {Events.Defs[ev.Id].Title}：需要你決定怎麼處理。");

            if (g.Over == null && g.Day > Data.YearDays)
            {
                g.Over = new Over { Won = false, Day = Data.YearDays };
                log.Add("一年過去了，王都派來的使者到了……");
            }
            foreach (var line in log) G.AddLog(g, line);
            Story.Check(g);
        }

        static void GainLog(Adventurer m, double xp, List<string> log)
        {
            int ups = G.GainXp(m, xp);
            if (ups > 0) log.Add($"⬆️ {(m.Id == G.MasterId ? "公會長" : m.Name)}升到 {m.Lv} 級。");
        }
    }
}
