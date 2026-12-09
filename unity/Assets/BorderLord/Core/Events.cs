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
        /// <summary>事件牽涉幾位公會成員（0～2，發生時隨機挑）</summary>
        public int People;
    }

    public static class Events
    {
        public const double Chance = 0.3;

        static Func<Game, GameEvent, string> Pay(int n) => (g, e) => g.Gold >= n ? null : "艾格爾不足";
        static string Ok(Game g, GameEvent e) => null;
        static string NameOf(Game g, int id) => G.Member(g, id)?.Name ?? "某人";
        static List<Adventurer> Hired(Game g) => g.Members.Where(m => m.Id != G.MasterId).ToList();
        static string BagStr(Dictionary<string, int> b) => string.Join("、", b.Select(kv => $"{Data.Mats[kv.Key].Icon}{Data.Mats[kv.Key].Name} ×{kv.Value}"));
        static int StormCost(Game g) => Math.Max(30, 15 * g.Buildings.Count) * Data.K;
        static int LevyCost(Game g) => Math.Max(50 * Data.K, Math.Min(300 * Data.K, g.Gold / 10));
        static bool Built(Game g, string id) => G.LevelOf(g, id) > 0;
        static Merchant Rival(Game g) => g.Merchants.FirstOrDefault(m => m.Rival && !m.Partner);
        static Merchant Partner(Game g) => g.Merchants.FirstOrDefault(m => m.Partner);
        static List<Adventurer> InTown(Game g)
        {
            var away = G.AwayIds(g);
            return g.Members.Where(m => !away.Contains(m.Id)).ToList();
        }
        static Adventurer Who(Game g, GameEvent e, int i) => i < e.Who.Count ? G.Member(g, e.Who[i]) : null;

        /// <summary>讓某人離開公會（出征中的人不會走）；回傳離開者名字，沒走成回傳 null</summary>
        static string Leave(Game g, int id)
        {
            var m = G.Member(g, id);
            if (m == null || m.Id == G.MasterId || G.BusyIds(g).Contains(id)) return null;
            Guild.WriteOff(g, m);
            g.Members.RemoveAll(x => x.Id == id);
            Guild.LeaveTeam(g, id);
            return m.Name;
        }

        static Choice No(string label, string result) => new Choice { Label = label, Why = Ok, Run = (g, e) => result };

        static Choice Buy(int cost, Dictionary<string, int> bag) => new Choice
        {
            Label = $"買 {BagStr(bag)}（{G.Money(cost)}）",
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
                    Buy(90 * Data.K, new Dictionary<string, int> { [Data.Ore] = 5 }),
                    Buy(60 * Data.K, new Dictionary<string, int> { [Data.Herb] = 5 }),
                    new Choice
                    {
                        Label = "賣 🦴骨頭 ×3（得 2,400 艾格爾）",
                        Why = (g, e) => G.Get(g.Items, Data.Bone) >= 3 ? null : "骨頭不夠",
                        Run = (g, e) =>
                        {
                            G.Take(g, new Dictionary<string, int> { [Data.Bone] = 3 });
                            g.Gold += 60 * Data.K;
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
                    new Choice { Label = "贊助（2,400 艾格爾，聲望 +6）", Why = Pay(60 * Data.K), Run = (g, e) => { g.Gold -= 60 * Data.K; g.Fame += 6; return "領地的名聲傳開了。"; } },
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
                        Label = "請他講課（3,200 艾格爾，全員經驗 +40）",
                        Why = Pay(80 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 80 * Data.K;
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
                    new Choice { Label = "出資開採（4,800 艾格爾，礦石 +8）", Why = Pay(120 * Data.K), Run = (g, e) => { g.Gold -= 120 * Data.K; G.Give(g.Items, Data.Ore, 8); return "一車車的礦石運進了倉庫。"; } },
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
                Text = (g, e) => $"昨晚一場暴風雨吹壞了不少屋頂。修繕要 {G.Money(StormCost(g))}。",
                Weight = g => g.Buildings.Count >= 3 ? 2 : 0,
                Choices = new[]
                {
                    new Choice { Label = "馬上修繕", Why = (g, e) => g.Gold >= StormCost(g) ? null : "艾格爾不足", Run = (g, e) => { g.Gold -= StormCost(g); return "工匠們連夜修好了屋頂。"; } },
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
                        Label = "舉辦（4,000 艾格爾，全員回滿血、聲望 +4）",
                        Why = Pay(100 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 100 * Data.K;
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
                People = 2,
                Choices = new[]
                {
                    new Choice { Label = "出面調解（1,600 艾格爾）", Why = Pay(40 * Data.K), Run = (g, e) => { g.Gold -= 40 * Data.K; return "兩人握手言和。"; } },
                    new Choice
                    {
                        Label = "讓他們自己解決",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            if (G.Rand(g) < 0.35)
                            {
                                string n = Leave(g, e.Who[(int)(G.Rand(g) * e.Who.Count)]);
                                if (n != null) return $"{n}一氣之下離開了公會。";
                            }
                            return "吵了一陣子，最後不了了之。";
                        },
                    },
                },
            },

            // ── 城鎮與領主 ──
            ["orphan"] = new EventDef
            {
                Title = "🧒 流浪的孤兒",
                Text = (g, e) => "一個孤兒在公會門口徘徊，說想留下來幫忙打雜。",
                Weight = g => 1.5,
                Choices = new[]
                {
                    new Choice { Label = "收留他（2,000 艾格爾，聲望 +3、信任度 +2）", Why = Pay(50 * Data.K), Run = (g, e) => { g.Gold -= 50 * Data.K; g.Fame += 3; Town.AddTrust(g, 2); return "孩子每天都很認真地擦櫃台。"; } },
                    No("送他去神殿", "神殿的修女收留了他。"),
                },
            },
            ["lord_feast"] = new EventDef
            {
                Title = "🍷 領主的宴會",
                Text = (g, e) => "艾莉諾在宅邸舉辦宴會，邀請鎮上的頭面人物，你也收到了請帖。",
                Weight = g => g.Story.Chapter >= 1 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "帶禮物出席（2,400 艾格爾，信任度 +5）", Why = Pay(60 * Data.K), Run = (g, e) => { g.Gold -= 60 * Data.K; Town.AddTrust(g, 5); return "領主很高興你來了。"; } },
                    new Choice { Label = "空手出席（信任度 +1）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, 1); return "你在宴會上認識了幾位地主。"; } },
                    new Choice { Label = "推說公會太忙（信任度 −2）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, -2); return "領主有點失望。"; } },
                },
            },
            ["lord_gift"] = new EventDef
            {
                Title = "🎁 領主的慰勞",
                Text = (g, e) => "領主派人送來一箱艾格爾，慰勞公會這陣子守護城鎮的辛勞。",
                Weight = g => g.Trust >= 50 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "收下（+3,200 艾格爾）", Why = Ok, Run = (g, e) => { g.Gold += 80 * Data.K; return "公會的帳本寬裕了一點。"; } },
                    new Choice { Label = "轉送給城牆修繕（信任度 +4）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, 4); return "領主對你更有好感了。"; } },
                },
            },
            ["levy"] = new EventDef
            {
                Title = "📜 臨時稅",
                Text = (g, e) => $"領主為了加固城牆，要向公會徵收 {G.Money(LevyCost(g))}的臨時稅。",
                Weight = g => g.Story.Chapter >= 2 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "照付（信任度 +6）", Why = (g, e) => g.Gold >= LevyCost(g) ? null : "艾格爾不足", Run = (g, e) => { g.Gold -= LevyCost(g); Town.AddTrust(g, 6); return "城牆又加高了一層。"; } },
                    new Choice
                    {
                        Label = "談判只付一半（信任度 40 以上，信任度 +1）",
                        Why = (g, e) => g.Trust < 40 ? "信任度不足 40" : g.Gold >= LevyCost(g) / 2 ? null : "艾格爾不足",
                        Run = (g, e) => { g.Gold -= LevyCost(g) / 2; Town.AddTrust(g, 1); return "領主勉強同意了。"; },
                    },
                    new Choice { Label = "拒絕（信任度 −6）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, -6); return "領主的臉色很難看。"; } },
                },
            },
            ["refugees"] = new EventDef
            {
                Title = "🏚️ 難民",
                Text = (g, e) => "一群逃離魔物的村民來到城門口，希望在霜溪鎮落腳。",
                Weight = g => g.Day >= 15 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "出錢安置（4,000 艾格爾，聲望 +5、信任度 +3）", Why = Pay(100 * Data.K), Run = (g, e) => { g.Gold -= 100 * Data.K; g.Fame += 5; Town.AddTrust(g, 3); return "難民們在城邊搭起了帳篷。"; } },
                    new Choice { Label = "請他們去別的城鎮（信任度 −3）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, -3); return "鎮民議論紛紛。"; } },
                },
            },
            ["bridge"] = new EventDef
            {
                Title = "🌉 橋被沖斷",
                Text = (g, e) => "連日大雨，東邊的木橋被沖斷了，商隊過不來。",
                Weight = g => g.Day >= 6 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "公會出錢修橋（4,000 艾格爾，信任度 +5、聲望 +2）", Why = Pay(100 * Data.K), Run = (g, e) => { g.Gold -= 100 * Data.K; Town.AddTrust(g, 5); g.Fame += 2; return "新橋比舊的還結實。"; } },
                    No("交給領主處理", "領主花了好幾天才修好。"),
                },
            },
            ["drought"] = new EventDef
            {
                Title = "☀️ 乾旱",
                Text = (g, e) => "好幾個星期沒下雨，田裡的作物快枯死了，農民來找公會求助。",
                Weight = g => g.Day >= 10 ? 1 : 0,
                Choices = new[]
                {
                    new Choice { Label = "捐錢挖水井（3,200 艾格爾，信任度 +4）", Why = Pay(80 * Data.K), Run = (g, e) => { g.Gold -= 80 * Data.K; Town.AddTrust(g, 4); return "新的水井救活了田地。"; } },
                    new Choice { Label = "愛莫能助（聲望 −2）", Why = Ok, Run = (g, e) => { g.Fame = Math.Max(0, g.Fame - 2); return "農民失望地離開了。"; } },
                },
            },
            ["plague"] = new EventDef
            {
                Title = "🤒 傳染病",
                Text = (g, e) => "鎮上流行起咳嗽和高燒，公會裡也有人開始不舒服。",
                Weight = g => g.Day >= 12 ? 1 : 0,
                Choices = new[]
                {
                    new Choice { Label = "向藥師買藥分給大家（3,200 艾格爾）", Why = Pay(80 * Data.K), Run = (g, e) => { g.Gold -= 80 * Data.K; Town.AddTrust(g, 2); return "病很快就控制住了。"; } },
                    new Choice
                    {
                        Label = "用倉庫的藥草熬藥（藥草 ×4）",
                        Why = (g, e) => G.Get(g.Items, Data.Herb) >= 4 ? null : "藥草不夠",
                        Run = (g, e) => { G.Take(g, new Dictionary<string, int> { [Data.Herb] = 4 }); return "苦苦的藥湯很有效。"; },
                    },
                    new Choice
                    {
                        Label = "撐過去就好（鎮上的人血量 −30%）",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            foreach (var m in InTown(g)) m.Hp = Math.Max(1, m.Hp - G.MaxHp(m) * 0.3);
                            return "好幾個人病倒了好幾天。";
                        },
                    },
                },
            },
            ["thief"] = new EventDef
            {
                Title = "🦹 小偷",
                Text = (g, e) => "昨晚有人撬開了倉庫的鎖，幸好巡夜的人發現得早，只被偷走一點。",
                // 雇過人守夜就不會再來（旗標 night_watch）
                Weight = g => g.Items.Values.Sum() >= 10 && !g.Story.Flags.Contains("night_watch") ? (Built(g, Data.Civic) ? 0.6 : 1.5) : 0,
                Choices = new[]
                {
                    new Choice { Label = "雇人守夜（2,000 艾格爾）", Why = Pay(50 * Data.K), Run = (g, e) => { g.Gold -= 50 * Data.K; g.Story.Flags.Add("night_watch"); return "之後再也沒人敢打倉庫的主意。"; } },
                    new Choice
                    {
                        Label = "算了，換個鎖（被偷走一些素材）",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            var have = g.Items.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
                            if (have.Count == 0) return "還好倉庫是空的。";
                            var k = have[(int)(G.Rand(g) * have.Count)];
                            int n = Math.Max(1, G.Get(g.Items, k) / 3);
                            G.Take(g, new Dictionary<string, int> { [k] = n });
                            return $"{Data.Mats[k].Icon}{Data.Mats[k].Name}少了 {n} 個。";
                        },
                    },
                },
            },
            ["scholar"] = new EventDef
            {
                Title = "📚 旅行學者",
                Text = (g, e) => $"一位背著大書箱的學者在公會歇腳，說可以把一本《{Reading.EventBook(e)?.Name}》便宜讓給你（{G.Money(Reading.EventPrice(Reading.EventBook(e)))}）。",
                Weight = g => Reading.BooksFrom("event").Any() ? 0.6 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "買下來",
                        Why = (g, e) => Reading.EventBook(e) == null ? "學者沒有書" : g.Gold >= Reading.EventPrice(Reading.EventBook(e)) ? null : "艾格爾不足",
                        Run = (g, e) =>
                        {
                            var b = Reading.EventBook(e);
                            int p = Reading.EventPrice(b);
                            g.Gold -= p;
                            Books.Out(g, Books.BookBuy, p);
                            Reading.AddToShelf(g, b.Id, null, "");
                            return $"《{b.Name}》放上了公會的書架。";
                        },
                    },
                    new Choice { Label = "請他喝杯酒就好", Why = Ok, Run = (g, e) => "學者道了謝，隔天一早就出發了。" },
                },
            },
            ["spy"] = new EventDef
            {
                Title = "🕵️ 可疑的人",
                Text = (g, e) => "守兵抓到一個在城牆附近畫地圖的人，他說自己只是旅人。",
                Weight = g => g.Story.Chapter >= 3 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "花錢買他的情報（2,000 艾格爾，下次突襲晚 2 天）",
                        Why = Pay(50 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 50 * Data.K;
                            if (g.NextRaidDay > g.Day) g.NextRaidDay += 2;
                            return "他招出魔物的動向，守兵趕緊做了準備。";
                        },
                    },
                    new Choice { Label = "交給哈爾德隊長（信任度 +3）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, 3); return "哈爾德把他關進了地牢。"; } },
                },
            },

            // ── 公會裡的人 ──
            ["recruit"] = new EventDef
            {
                Title = "🙋 自薦的冒險者",
                Text = (g, e) => "一位經驗豐富的冒險者聽說了公會的名聲，想免費加入。",
                Weight = g => g.Fame >= 20 && G.HiredCount(g) < G.Capacity(g) ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "歡迎加入",
                        Why = (g, e) => G.HiredCount(g) < G.Capacity(g) ? null : "公會的冒險者滿了",
                        Run = (g, e) =>
                        {
                            var cls = new[] { Data.Warrior, Data.Archer, Data.Mage, Data.Priest, Data.Rogue };
                            var top = g.Members.Where(m => m.Id != G.MasterId).Select(m => m.Lv).DefaultIfEmpty(1).Max();
                            var a = G.MakeAdventurer(g, cls[(int)(G.Rand(g) * cls.Length)], Math.Max(2, top - 1));
                            a.Joined = g.Day;
                            g.Members.Add(a);
                            return $"{a.Name}（{Data.Classes[a.Cls].Name} {a.Lv} 級）加入了公會，可以在「公會 → 團隊」安排。";
                        },
                    },
                    No("名額不夠，婉拒", "他說下次再來。"),
                },
            },
            ["sick"] = new EventDef
            {
                Title = "🤧 生病",
                Text = (g, e) => $"{NameOf(g, e.Who[0])}發燒躺在床上，看起來很不舒服。",
                Weight = g => Hired(g).Count >= 1 ? 1.5 : 0,
                People = 1,
                Choices = new[]
                {
                    new Choice { Label = "請醫生（1,600 艾格爾）", Why = Pay(40 * Data.K), Run = (g, e) => { g.Gold -= 40 * Data.K; var m = Who(g, e, 0); if (m != null) m.Hp = Math.Max(m.Hp, G.MaxHp(m)); return "吃了藥，隔天就生龍活虎。"; } },
                    new Choice { Label = "讓他多休息（血量減半）", Why = Ok, Run = (g, e) => { var m = Who(g, e, 0); if (m != null) m.Hp = Math.Max(1, m.Hp / 2); return "病好得很慢。"; } },
                },
            },
            ["wedding"] = new EventDef
            {
                Title = "💕 婚禮",
                Text = (g, e) => $"{NameOf(g, e.Who[0])}和{NameOf(g, e.Who[1])}決定結婚了！",
                Weight = g => Hired(g).Count >= 4 ? 0.8 : 0,
                People = 2,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "在公會辦婚禮（2,400 艾格爾，兩人經驗 +60、聲望 +3）",
                        Why = Pay(60 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 60 * Data.K;
                            g.Fame += 3;
                            foreach (var id in e.Who) { var m = G.Member(g, id); if (m != null) G.GainXp(m, 60); }
                            return "整個公會都喝醉了。";
                        },
                    },
                    No("送上祝福", "兩人很開心。"),
                },
            },
            ["debt"] = new EventDef
            {
                Title = "💸 賭債",
                Text = (g, e) => $"{NameOf(g, e.Who[0])}在酒館欠了一大筆賭債，債主找上門來了。",
                Weight = g => Hired(g).Count >= 2 && Built(g, Data.Tavern) ? 1 : 0,
                People = 1,
                Choices = new[]
                {
                    new Choice { Label = "幫他還（2,800 艾格爾）", Why = Pay(70 * Data.K), Run = (g, e) => { g.Gold -= 70 * Data.K; return "他發誓再也不賭了。"; } },
                    new Choice
                    {
                        Label = "讓他自己想辦法",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            if (G.Rand(g) < 0.4)
                            {
                                string n = Leave(g, e.Who[0]);
                                if (n != null) return $"{n}連夜逃出了霜溪鎮。";
                            }
                            var m = Who(g, e, 0);
                            if (m != null) m.Gold = 0;
                            return "他把身上的錢都賠光了。";
                        },
                    },
                },
            },
            ["brawl"] = new EventDef
            {
                Title = "🍺 酒館鬧事",
                Text = (g, e) => $"{NameOf(g, e.Who[0])}喝醉了，在酒館砸壞了好幾張桌子。",
                Weight = g => Hired(g).Count >= 2 && Built(g, Data.Tavern) ? (Built(g, Data.Civic) ? 0.6 : 1.5) : 0,
                People = 1,
                Choices = new[]
                {
                    new Choice { Label = "公會賠償（1,600 艾格爾）", Why = Pay(40 * Data.K), Run = (g, e) => { g.Gold -= 40 * Data.K; return "老闆收下錢，不再追究。"; } },
                    new Choice { Label = "要他自己賠（聲望 −2）", Why = Ok, Run = (g, e) => { var m = Who(g, e, 0); if (m != null) m.Gold = Math.Max(0, m.Gold - 40 * Data.K); g.Fame = Math.Max(0, g.Fame - 2); return "鎮民說公會的人都是酒鬼。"; } },
                },
            },
            ["swordsman"] = new EventDef
            {
                Title = "🗡️ 退役劍士",
                Text = (g, e) => $"一位退役的老劍士路過，看了{NameOf(g, e.Who[0])}練劍，說可以教他幾招。",
                Weight = g => Hired(g).Count >= 1 && g.Day >= 8 ? 1.5 : 0,
                People = 1,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "請他指導（4,000 艾格爾，經驗 +150）",
                        Why = Pay(100 * Data.K),
                        Run = (g, e) => { g.Gold -= 100 * Data.K; var m = Who(g, e, 0); if (m != null) G.GainXp(m, 150); return "練了一整天，進步很多。"; },
                    },
                    new Choice
                    {
                        Label = "請他幫忙打磨武器（2,400 艾格爾，武器 +1）",
                        Why = (g, e) => Who(g, e, 0) == null ? "這個人已經不在了" : Who(g, e, 0).Weapon >= Data.GearMax ? "武器已經是最好的了" : g.Gold >= 60 * Data.K ? null : "艾格爾不足",
                        Run = (g, e) => { g.Gold -= 60 * Data.K; var m = Who(g, e, 0); m.Weapon = Math.Min(Data.GearMax, m.Weapon + 1); return "劍刃閃閃發亮。"; },
                    },
                    No("謝謝，不用了", "老劍士笑了笑，繼續上路。"),
                },
            },
            ["ring"] = new EventDef
            {
                Title = "💍 撿到的戒指",
                Text = (g, e) => $"{NameOf(g, e.Who[0])}在野外撿到一枚刻著家徽的金戒指。",
                Weight = g => Hired(g).Count >= 1 ? 1 : 0,
                People = 1,
                Choices = new[]
                {
                    new Choice { Label = "找回失主（聲望 +3、信任度 +2）", Why = Ok, Run = (g, e) => { g.Fame += 3; Town.AddTrust(g, 2); return "原來是鎮上地主的傳家戒指，他千恩萬謝。"; } },
                    new Choice { Label = "賣掉（+2,800 艾格爾，聲望 −2）", Why = Ok, Run = (g, e) => { g.Gold += 70 * Data.K; g.Fame = Math.Max(0, g.Fame - 2); return "沒多久，鎮上就傳出公會私吞失物的閒話。"; } },
                },
            },
            ["contest"] = new EventDef
            {
                Title = "🏆 比武大會",
                Text = (g, e) => "鎮民提議舉辦比武大會，讓冒險者一較高下。",
                Weight = g => Hired(g).Count >= 3 ? 1 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "舉辦（3,200 艾格爾，聲望 +5，冠軍經驗 +100）",
                        Why = Pay(80 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 80 * Data.K;
                            g.Fame += 5;
                            var champ = InTown(g).Where(m => m.Id != G.MasterId).OrderByDescending(m => m.Lv * 10 + m.Weapon + G.Rand(g) * 15).FirstOrDefault();
                            if (champ == null) return "參賽的人太少，只辦了一場表演賽。";
                            G.GainXp(champ, 100);
                            return $"{champ.Name}拿下了冠軍！";
                        },
                    },
                    No("太危險了", "大家有點掃興。"),
                },
            },
            ["cat"] = new EventDef
            {
                Title = "🐈 公會的貓",
                Text = (g, e) => "一隻流浪貓跑進公會，賴在櫃台上不走了。",
                Weight = g => g.Story.Flags.Contains("cat") ? 0 : 0.8,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "收養牠（鎮上的人回復 20% 血量）",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            foreach (var m in InTown(g)) m.Hp = Math.Min(G.MaxHp(m), m.Hp + G.MaxHp(m) * 0.2);
                            g.Fame += 1;
                            g.Story.Flags.Add("cat");
                            return "大家搶著摸牠，心情都變好了。";
                        },
                    },
                    No("把牠抱出去", "牠回頭看了你一眼。"),
                },
            },

            // ── 野外與素材 ──
            ["wolves"] = new EventDef
            {
                Title = "🐺 狼群",
                Text = (g, e) => "狼群接連咬死了牧場的羊，牧場主人來公會求救。",
                Weight = g => Hired(g).Count >= 2 ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "派鎮上的人去趕（經驗 +30、毛皮 +4，受一點傷）",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            foreach (var m in InTown(g).Where(m => m.Id != G.MasterId))
                            {
                                G.GainXp(m, 30);
                                m.Hp = Math.Max(1, m.Hp - G.MaxHp(m) * 0.15);
                            }
                            G.Give(g.Items, Data.Hide, 4);
                            Town.AddTrust(g, 1);
                            return "狼群被趕回了森林深處。";
                        },
                    },
                    new Choice { Label = "出錢請獵人（2,000 艾格爾，信任度 +2）", Why = Pay(50 * Data.K), Run = (g, e) => { g.Gold -= 50 * Data.K; Town.AddTrust(g, 2); return "獵人們設下陷阱，抓到了狼王。"; } },
                    new Choice { Label = "沒空理（信任度 −3）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, -3); return "牧場主人氣沖沖地去找領主了。"; } },
                },
            },
            ["bloom"] = new EventDef
            {
                Title = "🌼 藥草盛開",
                Text = (g, e) => "城外的山坡上，藥草一夜之間開滿了。",
                Weight = g => g.Day % 30 < 10 ? 2 : 0.5,
                Choices = new[]
                {
                    new Choice { Label = "派人去採（藥草 +6）", Why = Ok, Run = (g, e) => { G.Give(g.Items, Data.Herb, 6); return "倉庫裡飄著藥草香。"; } },
                    new Choice { Label = "把採集權賣給藥商（+2,000 艾格爾）", Why = Ok, Run = (g, e) => { g.Gold += 50 * Data.K; return "藥商帶著工人來採。"; } },
                },
            },
            ["hunter"] = new EventDef
            {
                Title = "🏹 老獵人",
                Text = (g, e) => "一位要回鄉的老獵人，想把存下來的毛皮和骨頭便宜賣掉。",
                Weight = g => 1.5,
                Choices = new[]
                {
                    Buy(70 * Data.K, new Dictionary<string, int> { [Data.Hide] = 5, [Data.Bone] = 3 }),
                    No("不需要", "老獵人背著行囊走了。"),
                },
            },
            ["meteor"] = new EventDef
            {
                Title = "☄️ 流星",
                Text = (g, e) => "昨夜一顆流星落在城外，落地的地方還在發光。",
                Weight = g => g.Day >= 20 ? 0.6 : 0,
                Choices = new[]
                {
                    new Choice { Label = "派人去撿（魔晶 +2）", Why = Ok, Run = (g, e) => { G.Give(g.Items, Data.Crystal, 2); return "隕石裡藏著兩顆魔晶。"; } },
                    new Choice { Label = "許個願（聲望 +1）", Why = Ok, Run = (g, e) => { g.Fame += 1; return "大家都說今年會是好年。"; } },
                },
            },
            ["relic"] = new EventDef
            {
                Title = "🗿 古代遺物",
                Text = (g, e) => "冒險者從地城帶回一尊刻著奇怪文字的石像。",
                Weight = g => g.Discovered >= 3 ? 1 : 0,
                Choices = new[]
                {
                    new Choice { Label = "賣給收藏家（+6,000 艾格爾）", Why = Ok, Run = (g, e) => { g.Gold += 150 * Data.K; return "收藏家開心地把石像運走了。"; } },
                    new Choice { Label = "獻給領主（信任度 +6）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, 6); return "艾莉諾說這跟她父親的研究有關。"; } },
                    new Choice { Label = "擺在公會大廳（聲望 +4）", Why = Ok, Run = (g, e) => { g.Fame += 4; return "來訪的冒險者都會停下來看。"; } },
                },
            },
            ["fortune"] = new EventDef
            {
                Title = "🔮 占卜師",
                Text = (g, e) => "一位占卜師說能看見公會的財運，只收一點占卜費。",
                Weight = g => 1,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "占卜看看（1,200 艾格爾）",
                        Why = Pay(30 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 30 * Data.K;
                            if (G.Rand(g) < 0.5)
                            {
                                g.Gold += 90 * Data.K;
                                return "照她說的方向去找，真的在舊倉庫裡找到一袋錢（+3,600 艾格爾）！";
                            }
                            return "她說了一堆聽不懂的話就走了。";
                        },
                    },
                    No("不信這個", "占卜師搖搖頭。"),
                },
            },
            ["smuggler"] = new EventDef
            {
                Title = "📦 走私商人",
                Text = (g, e) => "一個鬼鬼祟祟的商人說手上有便宜的魔晶，但來路不明。",
                Weight = g => g.Day >= 8 ? 1 : 0,
                Choices = new[]
                {
                    new Choice
                    {
                        Label = "偷偷買下（4,000 艾格爾，魔晶 +2，可能被領主發現）",
                        Why = Pay(100 * Data.K),
                        Run = (g, e) =>
                        {
                            g.Gold -= 100 * Data.K;
                            G.Give(g.Items, Data.Crystal, 2);
                            if (G.Rand(g) < 0.3)
                            {
                                Town.AddTrust(g, -8);
                                return "買到了魔晶，可是消息傳到了領主耳裡（信任度 −8）。";
                            }
                            return "買到了兩顆魔晶，沒人發現。";
                        },
                    },
                    new Choice { Label = "向守兵檢舉（信任度 +4）", Why = Ok, Run = (g, e) => { Town.AddTrust(g, 4); return "走私商人被趕出了霜溪鎮。"; } },
                    No("當作沒看到", "他摸摸鼻子走了。"),
                },
            },

            // ── 商人 ──
            ["rumor"] = new EventDef
            {
                Title = "🗣️ 流言",
                Text = (g, e) => $"{Rival(g)?.Name ?? "競爭的商人"}到處說公會的裝備是便宜貨。",
                Weight = g => Rival(g) != null ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "請吟遊詩人幫忙說好話（2,400 艾格爾，聲望 +3）", Why = Pay(60 * Data.K), Run = (g, e) => { g.Gold -= 60 * Data.K; g.Fame += 3; return "新的歌謠很快蓋過了流言。"; } },
                    new Choice
                    {
                        Label = "當面找他理論",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            var r = Rival(g);
                            if (r != null) r.Rel = Math.Max(-100, r.Rel - 10);
                            return "兩邊吵得更凶了（和對方的關係 −10）。";
                        },
                    },
                    new Choice { Label = "不理他（聲望 −3）", Why = Ok, Run = (g, e) => { g.Fame = Math.Max(0, g.Fame - 3); return "有些冒險者真的信了。"; } },
                },
            },
            ["partner_gift"] = new EventDef
            {
                Title = "🤝 合夥人的心意",
                Text = (g, e) => $"{Partner(g)?.Name ?? "合夥的商人"}的商隊回來了，分了一批貨給公會。",
                Weight = g => Partner(g) != null ? 1.5 : 0,
                Choices = new[]
                {
                    new Choice { Label = "收下（礦石 +4、藥草 +4）", Why = Ok, Run = (g, e) => { G.Give(g.Items, Data.Ore, 4); G.Give(g.Items, Data.Herb, 4); return "倉庫又滿了一點。"; } },
                    new Choice
                    {
                        Label = "請對方留著賣（和對方的關係 +10）",
                        Why = Ok,
                        Run = (g, e) =>
                        {
                            var p = Partner(g);
                            if (p != null) p.Rel = Math.Min(100, p.Rel + 10);
                            return "合作更順利了。";
                        },
                    },
                },
            },
        };

        public static readonly string[] List =
        {
            "merchant", "bard", "scholar", "vein", "traveler", "storm", "festival", "quarrel",
            "orphan", "lord_feast", "lord_gift", "levy", "refugees", "bridge", "drought", "plague", "thief", "spy",
            "recruit", "sick", "wedding", "debt", "brawl", "swordsman", "ring", "contest", "cat",
            "wolves", "bloom", "hunter", "meteor", "relic", "fortune", "smuggler",
            "rumor", "partner_gift",
        };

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
            var hs = Hired(g);
            for (int i = 0; i < Defs[chosen].People && hs.Count > 0; i++)
            {
                var a = hs[(int)(G.Rand(g) * hs.Count)];
                hs.Remove(a);
                who.Add(a.Id);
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
