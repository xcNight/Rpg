// 隨機事件：從第 3 天起，每天早上有機率發生一件事，玩家選擇怎麼處理（介面會暫停遊戲等玩家選）。
// 由網頁版 events.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class Choice
    {
        public string Label;
        /// <summary>null 代表可以選，否則是不能選的原因</summary>
        public Func<Game, GameEvent, string> Why;
        /// <summary>執行並回傳結果說明</summary>
        public Func<Game, GameEvent, string> Run;
    }

    public sealed class EventDef
    {
        public string Title;
        public Func<Game, GameEvent, string> Text;
        /// <summary>0 代表現在不會發生</summary>
        public Func<Game, double> Weight;
        public Choice[] Choices;
    }

    public static class Events
    {
        public const double Chance = 0.3;

        static Func<Game, GameEvent, string> Pay(int n) => (g, e) => g.Gold >= n ? null : "金幣不足";
        static string Ok(Game g, GameEvent e) => null;
        static string NameOf(Game g, int id) => G.Member(g, id)?.Name ?? "某人";
        static List<Adventurer> Hired(Game g) => g.Members.Where(m => m.Id != G.MasterId).ToList();
        static string BagStr(Dictionary<string, int> b) => string.Join("、", b.Select(kv => $"{Data.Mats[kv.Key].Icon}{Data.Mats[kv.Key].Name} ×{kv.Value}"));
        static int StormCost(Game g) => Math.Max(30, 15 * g.Buildings.Count);

        static Choice Buy(int cost, Dictionary<string, int> bag) => new Choice
        {
            Label = $"買 {BagStr(bag)}（{cost} 金幣）",
            Why = Pay(cost),
            Run = (g, e) =>
            {
                g.Gold -= cost;
                G.Give(g.Items, bag);
                return $"買到了 {BagStr(bag)}。";
            },
        };

        public static readonly Dictionary<string, EventDef> Defs = new Dictionary<string, EventDef>
        {
            ["merchant"] = new EventDef
            {
                Title = "🐫 旅行商人",
                Text = (g, e) => "一支商隊在城門口停下，帶著各地的素材，也願意收購骨頭。",
                Weight = g => 3,
                Choices = new[]
                {
                    Buy(90, new Dictionary<string, int> { [Data.Ore] = 5 }),
                    Buy(60, new Dictionary<string, int> { [Data.Herb] = 5 }),
                    new Choice
                    {
                        Label = "賣 🦴骨頭 ×3（得 60 金幣）",
                        Why = (g, e) => G.Get(g.Items, Data.Bone) >= 3 ? null : "骨頭不夠",
                        Run = (g, e) =>
                        {
                            G.Take(g, new Dictionary<string, int> { [Data.Bone] = 3 });
                            g.Gold += 60;
                            return "商人收下了骨頭。";
                        },
                    },
                    new Choice { Label = "不需要", Why = Ok, Run = (g, e) => "商隊繼續上路了。" },
                },
            },
            ["bard"] = new EventDef
            {
                Title = "🎻 吟遊詩人",
                Text = (g, e) => "一位吟遊詩人想為領地寫一首歌，傳唱到各地。只要一點贊助。",
                Weight = g => 2,
                Choices = new[]
                {
                    new Choice { Label = "贊助（60 金幣，聲望 +6）", Why = Pay(60), Run = (g, e) => { g.Gold -= 60; g.Fame += 6; return "領地的名聲傳開了。"; } },
                    new Choice { Label = "婉拒", Why = Ok, Run = (g, e) => "吟遊詩人聳聳肩，往下一個城鎮去了。" },
                },
            },
            ["scholar"] = new EventDef
            {
                Title = "📚 流浪學者",
                Text = (g, e) => "一位學者願意為公會成員講授魔物的弱點。",
                Weight = g => Hired(g).Count > 0 ? 2 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "請他講課（80 金幣，全員經驗 +40）",
                        Why = Pay(80),
                        Run = (g, e) =>
                        {
                            g.Gold -= 80;
                            foreach (var m in g.Members) G.GainXp(m, 40);
                            return "大家聽得很認真。";
                        },
                    },
                    new Choice { Label = "不用了", Why = Ok, Run = (g, e) => "學者留下一本筆記就離開了。" },
                },
            },
            ["vein"] = new EventDef
            {
                Title = "⛏️ 發現礦脈",
                Text = (g, e) => "城外的礦工發現了一條礦脈，只要出資就能開採。",
                Weight = g => 2,
                Choices = new[]
                {
                    new Choice { Label = "出資開採（120 金幣，礦石 +8）", Why = Pay(120), Run = (g, e) => { g.Gold -= 120; G.Give(g.Items, Data.Ore, 8); return "一車車的礦石運進了倉庫。"; } },
                    new Choice { Label = "不了", Why = Ok, Run = (g, e) => "礦脈被其他人搶先開採了。" },
                },
            },
            ["traveler"] = new EventDef
            {
                Title = "🧙 神秘旅人",
                Text = (g, e) => "一位披著斗篷的旅人在公會過夜，臨走前留下一塊發光的石頭。",
                Weight = g => 1,
                Choices = new[]
                {
                    new Choice { Label = "收下（魔晶 +1）", Why = Ok, Run = (g, e) => { G.Give(g.Items, Data.Crystal, 1); return "魔晶在倉庫裡微微發光。"; } },
                },
            },
            ["storm"] = new EventDef
            {
                Title = "⛈️ 暴風雨",
                Text = (g, e) => $"昨晚一場暴風雨吹壞了不少屋頂。修繕要 {StormCost(g)} 金幣。",
                Weight = g => g.Buildings.Count >= 3 ? 2 : 0,
                Choices = new[]
                {
                    new Choice { Label = "馬上修繕", Why = (g, e) => g.Gold >= StormCost(g) ? null : "金幣不足", Run = (g, e) => { g.Gold -= StormCost(g); return "工匠們連夜修好了屋頂。"; } },
                    new Choice { Label = "先不管（聲望 −4）", Why = Ok, Run = (g, e) => { g.Fame = Math.Max(0, g.Fame - 4); return "鎮民對破舊的街景有些失望。"; } },
                },
            },
            ["festival"] = new EventDef
            {
                Title = "🎉 收穫祭",
                Text = (g, e) => "鎮民希望舉辦一場收穫祭，熱鬧一下。",
                Weight = g => g.Day % 30 > 20 ? 3 : 1,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "舉辦（100 金幣，全員回滿血、聲望 +4）",
                        Why = Pay(100),
                        Run = (g, e) =>
                        {
                            g.Gold -= 100;
                            g.Fame += 4;
                            foreach (var m in g.Members) m.Hp = Math.Max(m.Hp, G.MaxHp(m));
                            return "整晚的歌聲與燈火，大家都恢復了精神。";
                        },
                    },
                    new Choice { Label = "今年就算了", Why = Ok, Run = (g, e) => "鎮民有點失望。" },
                },
            },
            ["quarrel"] = new EventDef
            {
                Title = "💢 冒險者爭吵",
                Text = (g, e) => $"{NameOf(g, e.Who[0])}和{NameOf(g, e.Who[1])}為了戰利品吵了起來。",
                Weight = g => Hired(g).Count >= 3 ? 2 : 0,
                Choices = new[]
                {
                    new Choice { Label = "出面調解（40 金幣）", Why = Pay(40), Run = (g, e) => { g.Gold -= 40; return "兩人握手言和。"; } },
                    new Choice
                    {
                        Label = "讓他們自己解決",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            // 出征中的人不會走
                            var away = G.BusyIds(g);
                            var who = e.Who.Where(id => !away.Contains(id) && g.Members.Any(m => m.Id == id)).ToList();
                            if (who.Count > 0 && G.Rand(g) < 0.35)
                            {
                                int id = who[(int)(G.Rand(g) * who.Count)];
                                string n = NameOf(g, id);
                                Guild.WriteOff(g, G.Member(g, id));
                                g.Members.RemoveAll(m => m.Id == id);
                                Guild.LeaveTeam(g, id);
                                return $"{n}一氣之下離開了公會。";
                            }
                            return "吵了一陣子，最後不了了之。";
                        },
                    },
                },
            },
        };

        public static readonly string[] List = { "merchant", "bard", "scholar", "vein", "traveler", "storm", "festival", "quarrel" };

        /// <summary>每天早上：可能發生一個事件（還有事件沒處理就不會再來）</summary>
        public static GameEvent Roll(Game g)
        {
            if (g.Event != null || g.Day < 3 || G.Rand(g) >= Chance) return null;
            var pool = List.Select(id => (id, w: Defs[id].Weight(g))).Where(p => p.w > 0).ToList();
            double r = G.Rand(g) * pool.Sum(p => p.w);
            string chosen = pool[0].id;
            foreach (var (k, w) in pool)
            {
                r -= w;
                if (r <= 0)
                {
                    chosen = k;
                    break;
                }
            }
            var who = new List<int>();
            if (chosen == "quarrel")
            {
                var hs = Hired(g);
                var a = hs[(int)(G.Rand(g) * hs.Count)];
                var rest = hs.Where(m => m != a).ToList();
                who.Add(a.Id);
                who.Add(rest[(int)(G.Rand(g) * rest.Count)].Id);
            }
            g.Event = new GameEvent { Id = chosen, Day = g.Day, Who = who };
            return g.Event;
        }

        public static string WhyNotChoose(Game g, int i)
        {
            if (g.Event == null) return "沒有事件";
            var cs = Defs[g.Event.Id].Choices;
            if (i < 0 || i >= cs.Length) return "沒有這個選項";
            return cs[i].Why(g, g.Event);
        }

        /// <summary>選擇並執行，回傳結果說明；不能選時回傳 null</summary>
        public static string Choose(Game g, int i)
        {
            if (WhyNotChoose(g, i) != null) return null;
            var e = g.Event;
            var def = Defs[e.Id];
            string result = def.Choices[i].Run(g, e);
            g.Event = null;
            G.AddLog(g, $"{def.Title}：{result}");
            return result;
        }
    }
}
