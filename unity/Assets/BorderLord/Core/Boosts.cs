// 獎勵（手機免費版看廣告換的好處；買了「去除廣告」的人直接領）。每種每天有次數上限，避免破壞平衡。
// 核心只管規則與次數；看不看廣告由 Unity 那邊（Ads）決定。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Boosts
    {
        public const string Gold = "gold", Heal = "heal", Scout = "scout", Build = "build";
        public static readonly string[] All = { Gold, Heal, Scout, Build };

        public static int Limit(string id) => id == Gold || id == Scout ? 2 : 1;
        public static int Used(Game g, string id) => g.BoostsToday.TryGetValue(id, out var n) ? n : 0;
        public static int Left(Game g, string id) => Math.Max(0, Limit(id) - Used(g, id));

        /// <summary>艾格爾獎勵：越後期越多（上限 400 × K）</summary>
        public static int GoldAmount(Game g) => Math.Min(400, 60 + 4 * g.Day) * Data.K;

        public static string Name(Game g, string id)
        {
            switch (id)
            {
                case Gold: return $"+{G.Money(GoldAmount(g))}";
                case Heal: return "鎮上受傷的人恢復一半血量";
                case Scout: return "偵察兵立刻回來";
                default: return "施工快一天";
            }
        }

        /// <summary>target：施工快一天的建築 uid、偵察兵 id（0 代表自動挑）</summary>
        public static string WhyNot(Game g, string id, int target = 0)
        {
            if (g.Over != null) return "這一局已經結束";
            if (Left(g, id) <= 0) return "今天的次數用完了";
            switch (id)
            {
                case Heal:
                    var away = G.AwayIds(g);
                    return g.Members.Any(m => !away.Contains(m.Id) && m.Hp < G.MaxHp(m) * 0.9) ? null : "鎮上沒有受傷的人";
                case Scout:
                    return g.Scouts.Any(s => s.Region != null && (target == 0 || s.Id == target)) ? null : "沒有在外面探查的偵察兵";
                case Build:
                    return g.Buildings.Any(b => b.Building > 0 && b.Owner == Data.OwnerGuild && (target == 0 || b.Uid == target)) ? null : "沒有施工中的建築";
            }
            return null;
        }

        public static void Apply(Game g, string id, int target = 0)
        {
            if (WhyNot(g, id, target) != null) return;
            g.BoostsToday[id] = Used(g, id) + 1;
            switch (id)
            {
                case Gold:
                {
                    int n = GoldAmount(g);
                    g.Gold += n;
                    G.AddLog(g, $"🎁 獎勵：+{G.Money(n)}。");
                    break;
                }
                case Heal:
                {
                    var away = G.AwayIds(g);
                    foreach (var m in g.Members.Where(m => !away.Contains(m.Id))) m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * 0.5);
                    G.AddLog(g, "🎁 獎勵：鎮上受傷的人恢復了。");
                    break;
                }
                case Scout:
                {
                    var s = g.Scouts.First(x => x.Region != null && (target == 0 || x.Id == target));
                    s.Left = 0.01;
                    G.AddLog(g, $"🎁 獎勵：偵察兵{s.Name}馬上就回來。");
                    break;
                }
                default:
                {
                    var b = g.Buildings.First(x => x.Building > 0 && x.Owner == Data.OwnerGuild && (target == 0 || x.Uid == target));
                    b.Building--;
                    G.AddLog(g, $"🎁 獎勵：{Data.Buildings[b.Id].Name}的施工快了一天" + (b.Building == 0 ? "，已經完工！" : "。"));
                    break;
                }
            }
        }

        /// <summary>每天早上重置次數</summary>
        public static void Daily(Game g) => g.BoostsToday.Clear();
    }
}
