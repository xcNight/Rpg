// 劇情：場景（一段對話，條件成立時播放）與章節目標。故事見 docs/guild-story.md。
// 介面看到 StoryState.Showing 不是 null 就暫停遊戲、顯示對話框，玩家看完呼叫 Story.Finish。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class StoryState
    {
        /// <summary>主線章節：0 是序章</summary>
        public int Chapter;
        /// <summary>播過的場景</summary>
        public List<string> Seen = new List<string>();
        /// <summary>劇情旗標（例如 granted：領主批准過第一件申請）</summary>
        public List<string> Flags = new List<string>();
        /// <summary>完成的目標</summary>
        public List<string> Done = new List<string>();
        /// <summary>等著播放的場景（null 代表沒有）</summary>
        public string Showing;
    }

    public sealed class StoryLine
    {
        /// <summary>說話的人：narrator（旁白）、you（公會長）、lord（領主）……</summary>
        public string Who;
        public string Text;
        public StoryLine(string who, string text)
        {
            Who = who;
            Text = text;
        }
    }

    public sealed class StoryChoice
    {
        public string Label;
        /// <summary>不能選的原因（null 代表可以）</summary>
        public Func<Game, string> Why = g => null;
        public Action<Game> Run;
    }

    public sealed class StoryScene
    {
        public string Id;
        public Func<Game, bool> When;
        public StoryLine[] Lines;
        /// <summary>播完之後的效果</summary>
        public Action<Game> Then;
        /// <summary>最後一句之後要玩家選擇（null 代表沒有選擇）</summary>
        public StoryChoice[] Choices;
    }

    public sealed class Objective
    {
        public string Id;
        public Func<Game, string> Text;
        /// <summary>什麼時候出現在目標清單</summary>
        public Func<Game, bool> Show;
        /// <summary>完成條件（null 代表這個目標不會自己完成）</summary>
        public Func<Game, bool> Done;
    }

    public sealed class Speaker
    {
        public string Name;
        /// <summary>頭像用的外觀（職業代號或 noble）；null 代表沒有頭像</summary>
        public string Look;
    }

    public static class Story
    {
        public const string Narrator = "narrator", You = "you", Lord = "lord", Kai = "kai", Byron = "byron", Gerda = "gerda", Marco = "marco";
        /// <summary>序章哥布林的期限</summary>
        public const int GoblinDeadline = 7;

        public static Speaker SpeakerOf(Game g, string who)
        {
            switch (who)
            {
                case You: return new Speaker { Name = G.Master(g).Name, Look = Data.Master };
                case Lord: return new Speaker { Name = "領主 " + Town.LordName, Look = "noble" };
                case Kai: return new Speaker { Name = "凱（破曉之刃）", Look = Data.Warrior };
                case Byron: return new Speaker { Name = "守兵隊長 拜倫", Look = "knight" };
                case Gerda: return new Speaker { Name = "流浪鐵匠 葛妲", Look = "smith" };
                case Marco: return new Speaker { Name = "金秤商會 馬爾科", Look = "merchant" };
                default: return new Speaker { Name = null, Look = null };
            }
        }

        static StoryLine N(string t) => new StoryLine(Narrator, t);
        static StoryLine Y(string t) => new StoryLine(You, t);
        static StoryLine L(string t) => new StoryLine(Lord, t);
        static StoryLine K(string t) => new StoryLine(Kai, t);
        static StoryLine B(string t) => new StoryLine(Byron, t);
        static StoryLine Gd(string t) => new StoryLine(Gerda, t);
        static StoryLine Mc(string t) => new StoryLine(Marco, t);
        static Merchant MarcoOf(Game g) => g.Merchants.FirstOrDefault(m => m.Name == "馬爾科");
        /// <summary>趁醜聞收購金秤商會所有的店：半價</summary>
        public static int MarcoBuyout(Game g)
        {
            var m = MarcoOf(g);
            return m == null ? 0 : Merchants.ShopsOf(g, m).Sum(b => Merchants.BuyoutPrice(g, b)) / 2;
        }
        static int GuildShops(Game g) => g.Buildings.Count(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Lv > 1 || b.Building == 0));
        static Quest LordGoblinQuest(Game g) => g.Quests.FirstOrDefault(q => q.From == Quests.LordClient && q.Target == "0");

        static bool Has(Game g, string flag) => g.Story.Flags.Contains(flag);
        static bool SeenScene(Game g, string id) => g.Story.Seen.Contains(id);
        static bool OwnShopDone(Game g) => g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Lv > 1 || b.Building == 0));
        static bool OwnShopStarted(Game g) => g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild);

        // ── 場景（依順序檢查，一次播一個） ──
        public static readonly StoryScene[] Scenes =
        {
            new StoryScene
            {
                Id = "arrive",
                When = g => true,
                Lines = new[]
                {
                    N("北方邊境，通往石溪鎮的小路上。"),
                    Y("……總算甩掉那群哥布林了。貨車的輪子也快散了。"),
                    N("石溪鎮比想像中冷清：一半的房子空著，路上看不到幾個人。"),
                    Y("魔物這麼多，卻沒有冒險者落腳的地方……這裡缺的，是一間冒險者公會。"),
                    N("你帶著僅剩的貨物，去見這裡的領主。"),
                    L("行商？石溪鎮沒什麼好買的，你走錯路了。"),
                    Y("我不是來做買賣的。我想在這裡成立冒險者公會。"),
                    L("……公會？前幾年也有人這麼說，收了錢就跑了。"),
                    L("鎮中央有一間空倉庫，先借你用。七天內把鎮外的哥布林解決，我們再談。"),
                    L("還有，這裡每一寸土地都屬於領地。想蓋任何東西，都要先來找我申請。"),
                    N("目標：申請土地蓋一間自己的店，並在 7 天內攻破哥布林洞窟。點底部的「建設」開始。"),
                },
                Then = g => g.Story.Flags.Add("prologue"),
            },
            new StoryScene
            {
                Id = "kai",
                When = g => SeenScene(g, "arrive") && g.Day >= 1 && g.Time >= Sim.DaySeconds * 2 / 24 && g.Teams.Any(t => t.Name == "破曉之刃"),
                Lines = new[]
                {
                    K("你就是新來的公會長？我是凱，我們是冒險團隊「破曉之刃」！"),
                    K("聽說公會要開張了。有工作就交給我們吧，什麼魔物都不怕！"),
                    Y("很好。領主有一件委託：清除鎮外的哥布林。我會在櫃台公告招標。"),
                    N("委託要先「受理」，櫃台開標後，冒險團隊會依自己的把握開價投標。把委託交給團隊後，委託金扣掉團隊的標價，就是公會的收入。"),
                    N("冒險者在城外打到的素材是他們自己的，回鎮上會到櫃台賣給公會。櫃台只在營業時間（預設 8 點到 20 點）處理業務。"),
                    N("目前櫃台只有你一個人，處理得很慢。到「公會」面板雇用工人，業務才不會一直排隊。"),
                },
            },
            new StoryScene
            {
                Id = "first_apply",
                When = g => g.Applications.Count > 0,
                Lines = new[]
                {
                    L("申請書我收到了。明天早上給你答覆。"),
                    N("領主會依照對你的信任度決定要不要批准。準時繳稅、完成委託、打響公會的名聲，都能讓她更信任你。"),
                    N("申請時要先把費用交給領主保管；被駁回或撤回會全額退還。"),
                },
            },
            new StoryScene
            {
                Id = "first_granted",
                When = g => Has(g, "granted"),
                Lines = new[]
                {
                    L("那塊地就交給你了。別讓我後悔。"),
                    Y("謝謝領主大人。等著看吧，石溪鎮會熱鬧起來的。"),
                },
            },
            new StoryScene
            {
                Id = "goblin_late",
                When = g => g.Day > GoblinDeadline && g.Cleared == 0 && SeenScene(g, "arrive"),
                Lines = new[]
                {
                    L("七天過了，哥布林還在鎮外晃。"),
                    L("……我再給你一點時間。但別讓我失望太多次。"),
                },
                Then = g => Town.AddTrust(g, -5),
            },
            new StoryScene
            {
                Id = "goblins_cleared",
                When = g => g.Cleared >= 1 && SeenScene(g, "arrive"),
                Lines = new[]
                {
                    L("哥布林洞窟被攻破了？……看來你們不只是嘴上說說。"),
                    L("公會可以留下。以後鎮上的事，也許還要麻煩你們。"),
                    Y("交給我們吧。"),
                    N("序章完成，領主的信任度上升了。第一章「站穩腳步」會在之後的版本加入。"),
                },
                Then = g =>
                {
                    Town.AddTrust(g, 10);
                    g.Story.Chapter = Math.Max(g.Story.Chapter, 1);
                },
            },
            // ── 第一章：站穩腳步 ──
            new StoryScene
            {
                Id = "ch1_start",
                When = g => g.Story.Chapter >= 1 && SeenScene(g, "goblins_cleared"),
                Lines = new[]
                {
                    N("第一章　站穩腳步"),
                    L("消息傳得真快，這幾天鎮上多了不少冒險者。"),
                    L("不過有件事讓我很頭痛：商隊說北邊森林的路上有巨熊出沒，貨都運不進來了。"),
                    L("你們公會不是很會找東西嗎？派人去查清楚，熊到底躲在哪裡。"),
                    N("在「地城」面板雇用偵察兵，派到北方森林探查。找到地城之後，才能交給冒險團隊或自己出征。"),
                },
            },
            new StoryScene
            {
                Id = "byron",
                When = g => SeenScene(g, "ch1_start") && g.Day >= 2,
                Lines = new[]
                {
                    B("你就是那個公會長？我是拜倫，鎮上守兵的隊長。"),
                    B("冒險者只是拿錢辦事的傭兵，出了事第一個逃跑。我不會把鎮上的安全交給他們。"),
                    Y("那公會就自己養一批靠得住的人。"),
                    B("……說得好聽。我等著看。"),
                    N("公會可以招募自己的公會兵（在「地城」面板）。公會長的遠征只能帶公會兵；冒險團隊則透過委託自己出征。"),
                },
            },
            new StoryScene
            {
                Id = "forest_found",
                When = g => SeenScene(g, "ch1_start") && g.Discovered >= 2,
                Lines = new[]
                {
                    L("迷霧森林……那頭熊就在那裡？"),
                    L("把牠解決掉，商路就能重新暢通。這件事就拜託公會了。"),
                    N("領主的委託出現在告示板上。可以招標交給冒險團隊，也可以由公會長帶著公會兵親自出征。"),
                },
            },
            new StoryScene
            {
                Id = "ch1_end",
                When = g => SeenScene(g, "forest_found") && g.Cleared >= 2,
                Lines = new[]
                {
                    L("巨熊被打倒了，商隊也回來了。……謝謝你們。"),
                    L("市集旁邊的土地，你可以去申請了。我想這座小鎮需要更多像樣的店。"),
                    B("……看來你們不只會逃跑。"),
                    N("第一章完成，領主的信任度大幅上升。第二章「金秤商會」會在之後的版本加入。"),
                },
                Then = g =>
                {
                    Town.AddTrust(g, 15);
                    g.Story.Chapter = Math.Max(g.Story.Chapter, 2);
                },
            },
            // ── 第二章：金秤商會 ──
            new StoryScene
            {
                Id = "ch2_start",
                When = g => g.Story.Chapter >= 2 && SeenScene(g, "ch1_end"),
                Lines = new[]
                {
                    N("第二章　金秤商會"),
                    N("商路暢通之後，石溪鎮來了兩位外地的商人。"),
                    Gd("我是葛妲，打鐵的。這一帶的礦石不錯，我就在這裡落腳了。有好貨記得賣給我。"),
                    Mc("在下馬爾科，金秤商會在邊境的代表。公會長，以後還請多多指教。"),
                    N("外來商人會開店跟公會搶客人，也會向冒險者收購素材。出價比公會高，冒險者就會賣給他們。"),
                    L("市集旁邊那塊地，公會和金秤商會都想要？……那就兩天後，三方一起談。"),
                    N("談判前可以私下行動：送禮給領主、和對手協調，或派公會兵去搗亂。每一種都有風險。到「建設」面板查看談判。"),
                },
                Then = g =>
                {
                    Merchants.StoryArrivals(g);
                    var log = new List<string>();
                    var marco = MarcoOf(g);
                    if (marco != null && g.Talk == null) Merchants.StartTalk(g, marco, log);
                    foreach (var line in log) G.AddLog(g, line);
                },
            },
            new StoryScene
            {
                Id = "talk_done",
                When = g => SeenScene(g, "ch2_start") && Has(g, "market_done"),
                Lines = new[]
                {
                    L("談判的結果就這樣了。……我會記住你們兩邊的表現。"),
                    Gd("公會長，要不要跟我合作？我負責打鐵，你負責找客人，賺的大家分。"),
                    Gd("對了，西邊荒地那個舊礦坑，最近好像有人在挖。半夜都聽得到敲打聲。"),
                    N("和外來商人關係夠好時可以合夥分紅，也可以出錢收購他們的店（在「建設」面板的「外來商人」）。"),
                },
            },
            new StoryScene
            {
                Id = "mine_found",
                When = g => SeenScene(g, "talk_done") && g.Discovered >= 3,
                Lines = new[]
                {
                    N("偵察兵在廢棄礦坑裡發現了新的開採痕跡，還有大量被驚動的魔物。"),
                    L("礦坑是領地的財產，是誰准他們挖的？先把裡面的魔物清掉，看看到底怎麼回事。"),
                },
            },
            new StoryScene
            {
                Id = "ch2_end",
                When = g => SeenScene(g, "mine_found") && g.Cleared >= 3,
                Lines = new[]
                {
                    N("鐵甲蜈蚣倒下後，隊伍在礦坑深處找到一本帳冊。"),
                    N("上面記著金秤商會這幾個月雇人偷挖魔晶的紀錄，還有運往王都的數量。"),
                    Y("……這就是證據了。"),
                    N("要怎麼處理這份證據？"),
                },
                Choices = new[]
                {
                    new StoryChoice
                    {
                        Label = "揭發：把帳冊交給領主",
                        Run = g =>
                        {
                            Town.AddTrust(g, 10);
                            g.Story.Flags.Add("exposed");
                            var m = MarcoOf(g);
                            if (m != null) Merchants.Leave(g, m, "金秤商會偷挖礦坑的事被揭發，馬爾科被趕出了石溪鎮，商會的店被領主查封。");
                        },
                    },
                    new StoryChoice
                    {
                        Label = "私下交易：要馬爾科合作，換取沉默（得到 200 金幣）",
                        Run = g =>
                        {
                            g.Story.Flags.Add("secret_deal");
                            g.Gold += 200;
                            var m = MarcoOf(g);
                            if (m != null)
                            {
                                m.Partner = true;
                                m.Rel = 60;
                            }
                            G.AddLog(g, "🤝 你和馬爾科私下達成了協議。這件事最好別讓領主知道……");
                        },
                    },
                    new StoryChoice
                    {
                        Label = "收購：趁醜聞低價買下商會的店",
                        Why = g => MarcoOf(g) == null ? "金秤商會已經不在了" : g.Gold < MarcoBuyout(g) ? $"金幣不足（要 {MarcoBuyout(g)}）" : null,
                        Run = g =>
                        {
                            var m = MarcoOf(g);
                            int price = MarcoBuyout(g);
                            g.Gold -= price;
                            foreach (var b in Merchants.ShopsOf(g, m)) b.Owner = Data.OwnerGuild;
                            g.Story.Flags.Add("acquired");
                            g.Story.Flags.Add("bought_marco");
                            Merchants.Leave(g, m, $"你用 {price} 金幣買下了金秤商會在石溪鎮的店。馬爾科不甘心地離開了。");
                        },
                    },
                },
                Then = g =>
                {
                    g.Story.Chapter = Math.Max(g.Story.Chapter, 3);
                    G.AddLog(g, "第二章完成。第三章「邊境的威脅」會在之後的版本加入。");
                },
            },
        };

        // ── 目標 ──
        public static readonly Objective[] Objectives =
        {
            new Objective
            {
                Id = "o_apply",
                Text = g => "向領主申請土地，蓋一間自己的店",
                Show = g => Has(g, "prologue"),
                Done = OwnShopStarted,
            },
            new Objective
            {
                Id = "o_build",
                Text = g => "等新的店完工",
                Show = g => Has(g, "prologue") && OwnShopStarted(g),
                Done = OwnShopDone,
            },
            new Objective
            {
                Id = "o_tender",
                Text = g => "到「委託」受理領主的委託，交給櫃台招標",
                Show = g => SeenScene(g, "kai"),
                Done = g => (LordGoblinQuest(g)?.Accepted ?? false) || g.Cleared >= 1,
            },
            new Objective
            {
                Id = "o_award",
                Text = g => "把領主的委託交給一支冒險團隊",
                Show = g => SeenScene(g, "kai"),
                Done = g => LordGoblinQuest(g)?.Status == Quests.Assigned || g.Cleared >= 1,
            },
            new Objective
            {
                Id = "o_worker",
                Text = g => "雇用一位工人顧櫃台",
                Show = g => SeenScene(g, "kai"),
                Done = g => g.Workers.Count > 0,
            },
            new Objective
            {
                Id = "o_buy",
                Text = g => "收購冒險者帶回來的素材",
                Show = g => SeenScene(g, "kai"),
                Done = g => g.Stats.Bought > 0,
            },
            new Objective
            {
                Id = "o_goblin",
                Text = g => g.Day <= GoblinDeadline ? $"攻破哥布林洞窟（期限第 {GoblinDeadline} 天，還剩 {GoblinDeadline - g.Day + 1} 天）" : "攻破哥布林洞窟（已經超過期限）",
                Show = g => Has(g, "prologue"),
                Done = g => g.Cleared >= 1,
            },
            new Objective
            {
                Id = "o_shop2",
                Text = g => "開第二家自己的店",
                Show = g => SeenScene(g, "ch1_start"),
                Done = g => GuildShops(g) >= 2,
            },
            new Objective
            {
                Id = "o_scout",
                Text = g => "雇用偵察兵，在北方森林找到熊的巢穴",
                Show = g => SeenScene(g, "ch1_start"),
                Done = g => g.Discovered >= 2,
            },
            new Objective
            {
                Id = "o_soldier",
                Text = g => "招募一位公會兵",
                Show = g => SeenScene(g, "byron"),
                Done = g => g.Members.Any(m => m.Soldier),
            },
            new Objective
            {
                Id = "o_bear",
                Text = g => "攻破迷霧森林，打倒霧中巨熊",
                Show = g => SeenScene(g, "forest_found"),
                Done = g => g.Cleared >= 2,
            },
            new Objective
            {
                Id = "o_talk",
                Text = g => g.Talk != null ? $"完成市集用地的三方談判（第 {g.Talk.Day} 天早上）" : "完成市集用地的三方談判",
                Show = g => SeenScene(g, "ch2_start"),
                Done = g => Has(g, "market_done"),
            },
            new Objective
            {
                Id = "o_partner",
                Text = g => "和外來商人合夥，或收購一家店",
                Show = g => SeenScene(g, "talk_done"),
                Done = g => g.Merchants.Any(m => m.Partner) || Has(g, "acquired"),
            },
            new Objective
            {
                Id = "o_mine",
                Text = g => "派偵察兵調查西側荒地的舊礦坑",
                Show = g => SeenScene(g, "talk_done"),
                Done = g => g.Discovered >= 3,
            },
            new Objective
            {
                Id = "o_centipede",
                Text = g => "攻破廢棄礦坑，打倒鐵甲蜈蚣",
                Show = g => SeenScene(g, "mine_found"),
                Done = g => g.Cleared >= 3,
            },
            new Objective
            {
                Id = "o_more",
                Text = g => "繼續經營公會（第三章開發中）",
                Show = g => g.Story.Chapter >= 3,
                Done = null,
            },
        };

        public static StoryScene SceneOf(string id) => Scenes.FirstOrDefault(s => s.Id == id);

        /// <summary>目前顯示的目標（完成的排在後面，最多顯示最近完成的兩個）</summary>
        public static List<(Objective o, bool done)> Active(Game g)
        {
            var list = new List<(Objective, bool)>();
            foreach (var o in Objectives)
                if (!g.Story.Done.Contains(o.Id) && o.Show(g)) list.Add((o, false));
            foreach (var id in g.Story.Done.Skip(Math.Max(0, g.Story.Done.Count - 2)).Reverse())
            {
                var o = Objectives.FirstOrDefault(x => x.Id == id);
                if (o != null) list.Add((o, true));
            }
            return list;
        }

        /// <summary>檢查目標有沒有完成、有沒有場景要播（隨時可以呼叫）</summary>
        public static void Check(Game g)
        {
            foreach (var o in Objectives)
                if (o.Done != null && !g.Story.Done.Contains(o.Id) && o.Show(g) && o.Done(g))
                {
                    g.Story.Done.Add(o.Id);
                    G.AddLog(g, $"✔ 目標完成：{o.Text(g)}");
                }
            if (g.Story.Showing != null || g.Over != null) return;
            foreach (var s in Scenes)
                if (!g.Story.Seen.Contains(s.Id) && s.When(g))
                {
                    g.Story.Showing = s.Id;
                    return;
                }
        }

        /// <summary>看完目前的場景：有選擇的話套用選擇（choice 是索引；沒給就選第一個能選的），再套用效果、檢查下一個</summary>
        public static void Finish(Game g, int choice = -1)
        {
            var s = SceneOf(g.Story.Showing);
            if (s == null)
            {
                g.Story.Showing = null;
                return;
            }
            if (s.Choices != null)
            {
                if (choice < 0 || choice >= s.Choices.Length || s.Choices[choice].Why(g) != null)
                    choice = Array.FindIndex(s.Choices, c => c.Why(g) == null);
                if (choice >= 0) s.Choices[choice].Run(g);
            }
            g.Story.Showing = null;
            g.Story.Seen.Add(s.Id);
            s.Then?.Invoke(g);
            Check(g);
        }
    }
}
