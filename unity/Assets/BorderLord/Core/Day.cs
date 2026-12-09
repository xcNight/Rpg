// 結束一天：施工、繳稅與工人薪水、領主審核申請、冒險者來訪登記、委託與事件。鎮上生活與遠征都在即時模擬裡（Sim）。
// 由網頁版 day.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Day
    {
        /// <summary>鎮上每天的基本回血比例</summary>
        public const double BaseHeal = 0.12;
        public const int VisitorStay = 3;
        public const int MaxVisitors = 3;

        /// <summary>登記費：冒險者付給公會</summary>
        public static int RegisterFee(int lv) => (5 + 5 * lv) * Data.K;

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
            var ledger = g.Ledger;
            g.Ledger = new Ledger();

            // ── 公會長自己的行動 ──
            if (act == "train") GainLog(G.Master(g), 12 + 4 * G.Master(g).Lv, log);

            // ── 繳稅給領主（民宅的稅歸領主，公會依當天收入繳稅） ──
            int income = shopIncome + huntIncome;
            Finance.PayArrears(g);
            int tax = Town.PayTax(g, income + ledger.Desk, log);

            // ── 維護費與工人薪水（冒險者沒有薪水：靠委託與賣素材賺錢） ──
            int upkeep = 0;
            foreach (var b in g.Buildings) if (b.Owner == Data.OwnerGuild) upkeep += Data.Buildings[b.Id].Upkeep * b.Lv * Data.K;
            Finance.Pay(g, upkeep, Books.Upkeep);
            int rent = Finance.RentToday(g);
            Finance.Pay(g, rent, Books.Rent);
            int paid = Guild.PayWorkers(g, log) + Staff.PayStaff(g, log) + Hands.Pay(g, log);
            int repaid = Guild.CollectDebts(g);
            int bought = ledger.Buy, desk = ledger.Desk, lent = ledger.Lent;
            // 帳本：有分類的收支（其餘的在結帳時算進「其他」）
            Books.In(g, Books.Shop, ledger.Shop);
            Books.In(g, Books.Residents, residents);
            Books.In(g, Books.Hunt, huntIncome);
            Books.In(g, Books.Desk, desk);
            Books.In(g, Books.Repaid, repaid);
            Books.Out(g, Books.Buy, bought);
            Books.Out(g, Books.Lent, lent);
            Books.Out(g, Books.Wages, paid);
            Reading.Daily(g, log);
            Commerce.Daily(g, log);
            Branches.Daily(g, log);
            Finance.CheckBankruptcy(g, log);
            log.Insert(0, $"💰 {Data.DateLabel(g.Day)}結算：收入 {G.Money(income + desk + repaid)}（商店 {G.Money(shopIncome)}、狩獵 {G.Money(huntIncome)}、櫃台 {G.Money(desk)}、還款 {G.Money(repaid)}），支出 {G.Money(upkeep + rent + paid + tax + bought + lent)}（維護 {G.Money(upkeep)}、租金 {G.Money(rent)}、人員薪水 {G.Money(paid)}、收購 {G.Money(bought)}、借出 {G.Money(lent)}、繳稅 {G.Money(tax)}）。");

            bool poster = act == "recruit" && g.Gold >= Actions.RecruitPoster;
            if (poster) g.Gold -= Actions.RecruitPoster;

            // ── 結帳，進入新的一天 ──
            Books.Close(g);
            g.Day++;

            // ── 領主：審核申請、自己蓋民宅 ──
            Town.Review(g, log);
            Town.LordBuilds(g, log);
            Builders.Daily(g, log);
            Merchants.Daily(g, log);
            Raids.Daily(g);
            Growth.Daily(g, log);
            Boosts.Daily(g);

            // ── 冒險者來訪：到櫃台排隊登記（有時候是兩人一起來的團隊） ──
            foreach (var v in g.Visitors.Where(v => v.Until < g.Day).ToList()) g.Jobs.RemoveAll(j => j.Kind == Guild.PostRegister && j.Who == v.Id);
            g.Visitors.RemoveAll(v => v.Until < g.Day);
            double chance = Math.Min(0.9, 0.2 + 0.2 * tavern + g.Fame / 300.0 + Growth.VisitorBonus(g));
            if (g.Visitors.Count < MaxVisitors && (poster || G.Rand(g) < chance))
            {
                int baseLv = 1 + g.Fame / 25;
                bool pair = g.Visitors.Count + 2 <= MaxVisitors + 1 && G.Rand(g) < 0.3;
                string teamName = pair ? Guild.NewTeamName(g) : null;
                for (int i = 0; i < (pair ? 2 : 1); i++)
                {
                    int lv = Math.Max(1, Math.Min(20, baseLv + G.RandInt(g, -1, 1)));
                    var a = G.MakeAdventurer(g, G.Pick(g, Data.HireClasses), lv);
                    var v = G.ToVisitor(a, g.Day + VisitorStay - 1, RegisterFee(lv), teamName);
                    g.Visitors.Add(v);
                    g.Jobs.Add(new CounterJob { Id = g.NextId++, Kind = Guild.PostRegister, Who = v.Id });
                    log.Add($"🍺 {a.Name}（{Data.Classes[a.Cls].Name} {lv} 級）{(teamName != null ? $"和同伴組成「{teamName}」" : "")}來到鎮上，在櫃台排隊登記。");
                }
            }
            if (g.Day % 3 == 0) Guild.RefreshCandidates(g);
            if (g.Day % 4 == 1) Staff.RefreshScoutCands(g);
            if (g.Day % 4 == 2) Hands.RefreshCands(g);
            if (g.Day % 4 == 3) Staff.RefreshSoldierCands(g);

            // ── 委託與事件 ──
            Quests.Daily(g, log);
            var ev = Events.Roll(g);
            if (ev != null) log.Add($"❗ {Events.Defs[ev.Id].Title}：需要你決定怎麼處理。");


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
