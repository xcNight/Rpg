// 平衡用的機器人：照一套樸素的策略玩完一局。不是最佳解，只是「普通玩家」的參考下限。
// 由網頁版 bot.ts 移植；也提供 FindSpot（找能蓋的位置）給介面用。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class BotSummary
    {
        public bool Won;
        public int Day, Cleared, Deaths, MasterLv;
        /// <summary>破產次數、前 30 天裡虧錢的天數、前 30 天金庫最低點、第 30 天的金庫</summary>
        public int Bankruptcies, LossDays30, MinGold30, Gold30, Gold60;
        /// <summary>商會：成立的日子（0 是沒成立）、等級、跑了幾趟、累計利潤</summary>
        public int CommerceDay, CommerceLv, Trips, TradeProfit;
        /// <summary>前 30 天各分類的收支合計（找錢從哪裡來）</summary>
        public Dictionary<string, int> In30 = new Dictionary<string, int>(), Out30 = new Dictionary<string, int>();
        /// <summary>這一局結束時達成的成就</summary>
        public List<string> Achievements = new List<string>();
    }

    public static class Bot
    {
        static readonly string[] BuildOrder = { Data.Tavern, Data.Weapon, Data.Armor, Data.Inn, Data.Apothecary, Data.Temple };
        const int Reserve = 120 * Data.K;

        /// <summary>早上做完決定，然後讓城鎮即時跑完一天</summary>
        public static void PlayDay(Game g, Live live)
        {
            // 書：買得起就向商人買入門書，所有人有書就讀
            foreach (var mer in g.Merchants.Where(x => Merchants.ShopsOf(g, x).Count > 0))
                foreach (var b in Reading.MerchantBooks(g, mer).Where(b => b.Tier == 1 && G.Get(g.Shelf, b.Id) == 0))
                    if (g.Gold > Reading.MerchantPrice(b, mer) * 4) Reading.Buy(g, mer.Id, b.Id);
            Reading.AutoAssign(g);
            Commerce.BotPlay(g);
            // 劇情：直接看完
            Story.Check(g);
            while (g.Story.Showing != null) Story.Finish(g);
            // 談判：出價 100；關係不錯就先和對手協調
            if (g.Talk != null)
            {
                if (Merchants.WhyNotPrivate(g, "deal") == null && (Merchants.ById(g, g.Talk.Merchant)?.Rel ?? 0) >= 10) Merchants.Private(g, "deal");
                if (g.Gold > 300 * Data.K) Merchants.SetOffer(g, 100 * Data.K);
            }
            // 城防協議：可以就簽
            if (Raids.WhyNotPact(g) == null) Raids.SignPact(g);
            // 合夥：可以就合
            foreach (var mer in g.Merchants.ToList()) if (Merchants.WhyNotPartner(g, mer.Id) == null && g.Gold - Merchants.PartnerCost > Reserve) Merchants.Partner(g, mer.Id);
            // 附條件通過的申請：付得起就接受
            foreach (var a in g.Applications.ToList())
                if (a.Status == Town.Conditional && Town.WhyNotAccept(g, a.Id) == null && g.Gold - a.Extra > Reserve) Town.Accept(g, a.Id);
            // 事件：有閒錢就選第一個能選的，否則選最後一個（通常是拒絕）
            if (g.Event != null)
            {
                int n = Events.Defs[g.Event.Id].Choices.Length;
                var order = Enumerable.Range(0, n).ToList();
                if (g.Gold <= 400 * Data.K) order.Reverse();
                foreach (int i in order)
                    if (Events.WhyNotChoose(g, i) == null)
                    {
                        Events.Choose(g, i);
                        break;
                    }
            }
            // 委託：有空位就受理（領主的優先），能交就交；招標交給自動決標
            foreach (var q in g.Quests.OrderByDescending(x => x.From == Quests.LordClient).ToList())
                if (!q.Accepted && Quests.WhyNotAccept(g, q.Id) == null && q.Kind != Quests.CraftKind) Quests.Accept(g, q.Id);
            foreach (var q in g.Quests.ToList()) if (q.Accepted && Quests.WhyNotDeliver(g, q.Id) == null) Quests.Deliver(g, q.Id);
            // 工人：每個崗位至少一人
            foreach (var c in g.WorkerCands.OrderByDescending(x => x.Skill).ToList())
                if (g.Workers.Count < Math.Min(3, Guild.MaxWorkers(g)) && Guild.WhyNotHire(g, c.Id) == null && g.Gold - c.Fee > Reserve) Guild.Hire(g, c.Id);
            // 商店人員：武器店、防具店有了就雇工匠，再雇店長
            foreach (var shop in new[] { Data.Weapon, Data.Armor })
                foreach (var c in g.HandCands.OrderByDescending(x => x.Skill).ToList())
                    if (Hands.WhyNotHire(g, c.Id, shop) == null && g.Gold - c.Fee > Reserve * 2) Hands.Hire(g, c.Id, shop);
            // 值夜：突襲開放後，工人有 3 個以上就讓能力最低的人值夜
            if (Features.On(g, Features.Raids) && g.Workers.Count >= 3 && !Guild.NightWatch(g))
                Guild.Assign(g, g.Workers.OrderBy(w => w.Skill).First().Id, Guild.PostNight);
            // 建造：依序申請，信任度夠、錢夠才申請，保留薪水
            foreach (var id in BuildOrder)
            {
                int have = g.Buildings.Count(b => b.Id == id) + g.Applications.Count(a => a.Building == id && a.Uid == 0);
                int want = BuildOrder.Count(x => x == id);
                if (have >= want) continue;
                if (Town.WhyNotApplyAny(g, id) != null || g.Trust < Data.TrustFor(id, 1)) continue;
                if (g.Gold - Data.BuildCost(id, 1).Gold < Reserve) break;
                var spot = FindSpot(g, id);
                if (spot.HasValue) Town.Apply(g, id, spot.Value.X, spot.Value.Y);
                break;
            }
            // 升級：公會先，其次商店
            if (g.Gold > 600 * Data.K)
            {
                var order = new[] { Data.Guild, Data.Weapon, Data.Armor, Data.Tavern, Data.Apothecary, Data.Inn, Data.Training, Data.Temple };
                foreach (var id in order)
                {
                    var b = g.Buildings.FirstOrDefault(x => x.Id == id && Town.WhyNotApplyUpgrade(g, x.Uid) == null && g.Trust >= Data.TrustFor(id, x.Lv + 1));
                    if (b != null)
                    {
                        Town.ApplyUpgrade(g, b.Uid);
                        break;
                    }
                }
            }
            // 偵察兵：雇一位，閒著就派去下一個地城所在的區域（找到之後輪流探查）
            foreach (var c in g.ScoutCands.ToList())
                if (g.Scouts.Count < 1 && Staff.WhyNotHireScout(g, c.Id) == null && g.Gold - c.Fee > Reserve) Staff.HireScout(g, c.Id);
            foreach (var sc in g.Scouts.Where(x => x.Region == null && x.HurtUntil < g.Day).ToList())
            {
                string region = g.Discovered < Data.Dungeons.Length ? Staff.DungeonRegion[g.Discovered] : Data.FieldList[g.Day % Data.FieldList.Length];
                Staff.SendScout(g, sc.Id, region);
            }
            // 公會兵：錢夠就招到上限
            foreach (var c in g.SoldierCands.OrderByDescending(x => x.Lv).ToList())
                if (Staff.WhyNotHireSoldier(g, c.Id) == null && g.Gold - c.Fee > Reserve) Staff.HireSoldier(g, c.Id);
            // 公會長的遠征：公會長帶著公會兵，夠強就去打最難的地城
            var busy = G.BusyIds(g);
            var ready = g.Members
                .Where(m => (m.Soldier || m.Id == G.MasterId) && !busy.Contains(m.Id) && m.Hp >= G.MaxHp(m) * 0.7 && (m.Id != G.MasterId || G.MasterAvailable(g)))
                .OrderByDescending(m => m.Lv)
                .ToList();
            if (ready.Count >= 3 || (ready.Count >= 2 && ready.Count == Staff.SoldierCount(g) + 1))
            {
                var party = ready.Take(Actions.MaxParty).ToList();
                double avg = party.Average(m => m.Lv);
                int target = -1;
                for (int d = 0; d <= Math.Min(Math.Min(g.Cleared, g.Discovered - 1), Data.Dungeons.Length - 1); d++) if (avg >= Data.Dungeons[d].Rank) target = d;
                var ids = party.Select(m => m.Id).ToList();
                if (target >= 0 && Actions.WhyNotSend(g, target, ids) == null) Actions.Send(g, target, ids);
            }
            Actions.SetMasterAction(g, g.Buildings.Any(b => b.Building > 0) ? "oversee" : g.Visitors.Count == 0 && G.HiredCount(g) < G.Capacity(g) ? "recruit" : "patrol");
            Sim.RunDay(g, live);
        }

        /// <summary>bigMap：模擬電腦版（城鎮長大時地圖會擴建）</summary>
        public static BotSummary Play(int seed, int maxDays = 0, bool bigMap = false)
        {
            if (maxDays <= 0) maxDays = Data.YearDays;
            var g = G.NewGame(seed);
            g.BigMap = bigMap;
            var live = Sim.MakeLive(g);
            // 主線完成（打倒深淵之主、看完結局）或一年過去就結束
            while (!g.Story.Flags.Contains("main_done") && g.Day <= maxDays) PlayDay(g, live);
            bool won = g.Story.Flags.Contains("main_done");
            return new BotSummary
            {
                In30 = g.Books.Where(b => b.Day <= 30).SelectMany(b => b.In).GroupBy(kv => kv.Key).ToDictionary(x => x.Key, x => x.Sum(kv => kv.Value)),
                Out30 = g.Books.Where(b => b.Day <= 30).SelectMany(b => b.Out).GroupBy(kv => kv.Key).ToDictionary(x => x.Key, x => x.Sum(kv => kv.Value)),
                Bankruptcies = g.Bankruptcies,
                CommerceDay = g.Commerce?.Founded ?? 0, CommerceLv = g.Commerce?.Lv ?? 0, Trips = g.Commerce?.Trips ?? 0, TradeProfit = g.Commerce?.Profit ?? 0,
                LossDays30 = g.Books.Where(b => b.Day <= 30).Count(b => b.Net < 0),
                MinGold30 = g.Books.Where(b => b.Day <= 30).Select(b => b.GoldEnd).DefaultIfEmpty(0).Min(),
                Gold30 = g.Books.FirstOrDefault(b => b.Day == 30)?.GoldEnd ?? 0,
                Gold60 = g.Books.FirstOrDefault(b => b.Day == 60)?.GoldEnd ?? 0,
                Won = won, Day = won ? g.Day : maxDays, Cleared = g.Cleared, Deaths = g.Dead.Count, MasterLv = G.Master(g).Lv,
                Achievements = Core.Achievements.Check(g, new HashSet<string>()).Select(d => d.Id).ToList(),
            };
        }

        /// <summary>找一個能蓋的位置：優先門口在路上、離公會近的地方（不佔用申請中的位置）</summary>
        public static Tile? FindSpot(Game g, string id) => Town.FindSpot(g, id);
    }
}
