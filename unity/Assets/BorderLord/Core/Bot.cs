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
        public int Day, Cleared, Deaths, LordLv;
    }

    public static class Bot
    {
        static readonly string[] BuildOrder = { Data.Tavern, Data.House, Data.House, Data.Weapon, Data.Armor, Data.Inn, Data.House, Data.Apothecary, Data.Training, Data.House, Data.Temple, Data.House };
        const int Reserve = 120;

        /// <summary>早上做完決定，然後讓城鎮即時跑完一天</summary>
        public static void PlayDay(Game g, Live live)
        {
            // 事件：有閒錢就選第一個能選的，否則選最後一個（通常是拒絕）
            if (g.Event != null)
            {
                int n = Events.Defs[g.Event.Id].Choices.Length;
                var order = Enumerable.Range(0, n).ToList();
                if (g.Gold <= 400) order.Reverse();
                foreach (int i in order)
                    if (Events.WhyNotChoose(g, i) == null)
                    {
                        Events.Choose(g, i);
                        break;
                    }
            }
            // 委託：有空位就接，能交就交
            foreach (var q in g.Quests.ToList()) if (!q.Accepted && Quests.WhyNotAccept(g, q.Id) == null && q.Kind != Quests.CraftKind) Quests.Accept(g, q.Id);
            foreach (var q in g.Quests.ToList()) if (q.Accepted && Quests.WhyNotDeliver(g, q.Id) == null) Quests.Deliver(g, q.Id);
            // 建造：依序蓋，錢夠才蓋，保留薪水
            foreach (var id in BuildOrder)
            {
                int have = g.Buildings.Count(b => b.Id == id);
                int want = BuildOrder.Count(x => x == id);
                if (have >= want) continue;
                if (Actions.WhyNotAfford(g, id) != null) continue;
                if (g.Gold - Data.BuildCost(id, 1).Gold < Reserve) break;
                var spot = FindSpot(g, id);
                if (spot.HasValue) Actions.Build(g, id, spot.Value.X, spot.Value.Y);
                break;
            }
            // 升級：公會先，其次商店
            if (g.Gold > 600)
            {
                var order = new[] { Data.Guild, Data.Weapon, Data.Armor, Data.Tavern, Data.Apothecary, Data.Inn, Data.Training, Data.Temple, Data.House };
                foreach (var id in order)
                {
                    var b = g.Buildings.FirstOrDefault(x => x.Id == id && Actions.WhyNotUpgrade(g, x.Uid) == null);
                    if (b != null)
                    {
                        Actions.Upgrade(g, b.Uid);
                        break;
                    }
                }
            }
            // 招募
            foreach (var v in g.Visitors.OrderByDescending(x => x.Lv).ToList())
            {
                if (G.HiredCount(g) >= G.Capacity(g)) break;
                if (Actions.WhyNotRecruit(g, v.Id) == null && g.Gold - v.Fee > Reserve) Actions.Recruit(g, v.Id);
            }
            // 出征：只要有人手就派
            var busy = G.BusyIds(g);
            var ready = g.Members
                .Where(m => !busy.Contains(m.Id) && m.Hp >= G.MaxHp(m) * 0.7 && (m.Id != G.LordId || G.LordAvailable(g)))
                .OrderByDescending(m => m.Lv)
                .ToList();
            if (ready.Count >= Math.Min(3, g.Members.Count - busy.Count))
            {
                var party = ready.Take(Actions.MaxParty).ToList();
                double avg = party.Count == 0 ? 0 : party.Average(m => m.Lv);
                int target = 0;
                for (int d = 0; d <= Math.Min(g.Cleared, Data.Dungeons.Length - 1); d++) if (avg >= Data.Dungeons[d].Rank) target = d;
                var ids = party.Select(m => m.Id).ToList();
                if (Actions.WhyNotSend(g, target, ids) == null) Actions.Send(g, target, ids);
            }
            Actions.SetLordAction(g, g.Buildings.Any(b => b.Building > 0) ? "oversee" : g.Visitors.Count == 0 && G.HiredCount(g) < G.Capacity(g) ? "recruit" : "patrol");
            Sim.RunDay(g, live);
        }

        public static BotSummary Play(int seed)
        {
            var g = G.NewGame(seed);
            var live = Sim.MakeLive(g);
            while (g.Over == null) PlayDay(g, live);
            return new BotSummary { Won = g.Over.Won, Day = g.Over.Day, Cleared = g.Cleared, Deaths = g.Dead.Count, LordLv = G.Lord(g).Lv };
        }

        /// <summary>找一個能蓋的位置：優先門口在路上、離公會近的地方</summary>
        public static Tile? FindSpot(Game g, string id)
        {
            var guild = g.Buildings.First(b => b.Id == Data.Guild);
            var gd = World.DoorOf(guild);
            var roads = new HashSet<int>(g.Roads);
            Tile? best = null;
            int bestScore = int.MaxValue;
            for (int y = World.Y0; y <= World.Y1; y++)
                for (int x = World.X0; x <= World.X1; x++)
                {
                    if (Actions.WhyNotBuild(g, id, x, y) != null) continue;
                    var (cells, door) = World.PlacedCells(id, x, y);
                    bool onRoad = roads.Contains(World.TileIndex(door.X, door.Y));
                    int eatsRoad = cells.Count(c => roads.Contains(World.TileIndex(c.X, c.Y)));
                    int score = Math.Abs(door.X - gd.X) + Math.Abs(door.Y - gd.Y) + (onRoad ? 0 : 6) + eatsRoad * 4;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = new Tile(x, y);
                    }
                }
            return best;
        }
    }
}
