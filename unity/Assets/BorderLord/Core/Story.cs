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
        /// <summary>排隊等著播的場景（例如支線的對話）</summary>
        public List<string> Queue = new List<string>();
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

    /// <summary>
    /// 試玩版與完整版：試玩版玩到第一章結束（第二章以後要購買完整版）。
    /// 核心只看這個開關；預設是完整版（測試與機器人用），Unity 那邊依購買狀態設定。
    /// </summary>
    public static class License
    {
        public static bool Full = true;
        /// <summary>試玩版最後能玩到的章節</summary>
        public const int TrialChapter = 1;
        /// <summary>試玩已經玩到底了（看完第一章結尾、還沒買完整版）</summary>
        public static bool TrialOver(Game g) => !Full && g.Story.Seen.Contains("ch1_end");
    }

    public static class Story
    {
        public const string Narrator = "narrator", You = "you", Lord = "lord", Kai = "kai", Byron = "byron", Gerda = "gerda", Marco = "marco", Keeper = "keeper", Rock = "rock";
        /// <summary>序章哥布林的期限</summary>
        public const int GoblinDeadline = 7;
        /// <summary>支線「舊帳」選擇談判時，藍錨付的錢</summary>
        public const int LedgerDealGold = 50000;

        public static Speaker SpeakerOf(Game g, string who)
        {
            switch (who)
            {
                case You: return new Speaker { Name = G.Master(g).Name, Look = Data.Master };
                case Lord: return new Speaker { Name = "領主 " + Town.LordName, Look = "noble" };
                case Kai: return new Speaker { Name = "提歐（破曉之刃）", Look = Data.Warrior };
                case Byron: return new Speaker { Name = "守兵隊長 哈爾德", Look = "knight" };
                case Gerda: return new Speaker { Name = "流浪鐵匠 瑪格", Look = "smith" };
                case Marco: return new Speaker { Name = "金秤商會 奧斯瓦德", Look = "merchant" };
                case Keeper: return new Speaker { Name = "灰袍旅人", Look = "keeper" };
                case Rock: return new Speaker { Name = "老冒險者 格倫", Look = "veteran" };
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
        static StoryLine Kp(string t) => new StoryLine(Keeper, t);
        static Merchant MarcoOf(Game g) => g.Merchants.FirstOrDefault(m => m.Name == "奧斯瓦德");
        /// <summary>趁醜聞收購金秤商會所有的店：半價</summary>
        public static int MarcoBuyout(Game g)
        {
            var m = MarcoOf(g);
            return m == null ? 0 : Merchants.ShopsOf(g, m).Sum(b => Merchants.BuyoutPrice(g, b)) / 2;
        }
        static int GuildShops(Game g) => g.Buildings.Count(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Lv > 1 || b.Building == 0));
        static Quest LordGoblinQuest(Game g) => g.Quests.FirstOrDefault(q => q.From == Quests.LordClient && q.Target == "0");

        static bool Has(Game g, string flag) => g.Story.Flags.Contains(flag);
        const string GoblinClock = "goblin_from:";
        /// <summary>哥布林期限的起算日（把領主的委託交給團隊那天）；還沒交出去就是 null</summary>
        public static int? GoblinFrom(Game g)
        {
            var f = g.Story.Flags.FirstOrDefault(x => x.StartsWith(GoblinClock));
            return f != null && int.TryParse(f.Substring(GoblinClock.Length), out int d) ? d : (int?)null;
        }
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
                    N("半個月前，魔物大軍從北方的山裡湧出，一路打到邊境的霜溪鎮。王都的人都說：北境戰爭開打了。"),
                    N("你的白帆商會剛被大商會擠出王都，只剩最後幾車貨。打仗的地方，糧食和藥水最好賣，你決定賭一把，往北走。"),
                    N("……然後在山路上，撞見了魔物的隊伍。"),
                    Y("貨車不要了！大家分開跑！"),
                    N("等你回過神來，貨沒了，身邊的夥伴一個也不剩。"),
                    B("那邊還有一個活的！快，把人拖進來！"),
                    N("你被霜溪鎮的守兵救進鎮裡。城牆塌了一半，房子燒得只剩骨架。"),
                    N("廢墟中央，一位年輕的領主正帶著所剩無幾的鎮民清理瓦礫。她的父親在守城時戰死了。"),
                    L("行商？霜溪鎮已經沒有東西可以賣你了。"),
                    Y("……我也沒有東西可以賣了。不過做生意的本事還在。"),
                    Y("鎮外到處都是魔物，卻沒有冒險者落腳的地方。讓我在這裡成立冒險者公會吧。"),
                    L("……公會？前幾年也有人這麼說，收了錢就跑了。"),
                    L("鎮中央有一間沒被燒掉的倉庫，先借你用。七天內把鎮外的哥布林解決，我們再談。"),
                    L("還有，這裡每一寸土地都屬於領地。想蓋任何東西，都要先來找我申請。"),
                    N("目標：申請土地蓋一間自己的店，並在 7 天內攻破哥布林洞窟。點底部的「建設」開始。"),
                },
                Then = g => g.Story.Flags.Add("prologue"),
            },
            new StoryScene
            {
                Id = "kai",
                // 做到就觸發：領主批准第一塊地之後，櫃台開門（8 點）時提歐上門
                When = g => SeenScene(g, "first_granted") && g.Time >= Sim.DaySeconds * 8 / 24 && g.Teams.Any(t => t.Name == "破曉之刃"),
                Lines = new[]
                {
                    K("你就是新來的公會長？我是提歐，我們是冒險團隊「破曉之刃」！"),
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
                    Y("謝謝領主大人。等著看吧，霜溪鎮會熱鬧起來的。"),
                },
            },
            new StoryScene
            {
                Id = "goblin_late",
                // 期限從「把領主的委託交給團隊」那天起算七天；教學不佔期限
                When = g => GoblinFrom(g) is int d && g.Day >= d + GoblinDeadline && g.Cleared == 0,
                Lines = new[]
                {
                    L("委託交出去七天了，哥布林還在鎮外晃。"),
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
                    N("序章完成，領主的信任度上升了。"),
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
                    L("不過有件事讓我很頭痛：商隊說東邊森林的路上有巨熊出沒，貨都運不進來了。"),
                    L("你們公會不是很會找東西嗎？派人去查清楚，熊到底躲在哪裡。"),
                    N("在「地城」面板雇用偵察兵，派到東邊森林探查。找到地城之後，才能交給冒險團隊或自己出征。"),
                },
            },
            new StoryScene
            {
                Id = "byron",
                // 做到就觸發：第一次派偵察兵出城之後
                When = g => SeenScene(g, "ch1_start") && (g.Scouts.Any(s => s.Region != null) || g.Discovered >= 2),
                Lines = new[]
                {
                    B("聽說你當上公會長了。……那天把你從山路上拖回來的就是我，哈爾德，鎮上守兵的隊長。"),
                    B("救你是我的職責，不代表我信任冒險者。拿錢辦事的傭兵，出了事第一個逃跑。我不會把鎮上的安全交給他們。"),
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
                    B("守兵不用訓練場的時候，你的冒險者可以進來練。費用照付，錢交給領主。"),
                    N("冒險者可以付費使用領主的訓練場，守兵用剩的名額只有 2 個。鎮上還沒有訓練場的話，可以向領主提案或捐款。"),
                    N("第一章完成，領主的信任度大幅上升。"),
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
                When = g => g.Story.Chapter >= 2 && SeenScene(g, "ch1_end") && License.Full,
                Lines = new[]
                {
                    N("第二章　金秤商會"),
                    N("商路暢通之後，霜溪鎮來了兩位外地的商人。"),
                    Gd("我是瑪格，打鐵的。這一帶的礦石不錯，我就在這裡落腳了。有好貨記得賣給我。"),
                    Mc("在下奧斯瓦德，金秤商會在邊境的代表。公會長，以後還請多多指教。"),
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
                            if (m != null) Merchants.Leave(g, m, "金秤商會偷挖礦坑的事被揭發，奧斯瓦德被趕出了霜溪鎮，商會的店被領主查封。");
                        },
                    },
                    new StoryChoice
                    {
                        Label = "私下交易：要奧斯瓦德合作，換取沉默（得到 8,000 艾格爾）",
                        Run = g =>
                        {
                            g.Story.Flags.Add("secret_deal");
                            g.Gold += 200 * Data.K;
                            var m = MarcoOf(g);
                            if (m != null)
                            {
                                m.Partner = true;
                                m.Rel = 60;
                            }
                            G.AddLog(g, "🤝 你和奧斯瓦德私下達成了協議。這件事最好別讓領主知道……");
                        },
                    },
                    new StoryChoice
                    {
                        Label = "收購：趁醜聞低價買下商會的店",
                        Why = g => MarcoOf(g) == null ? "金秤商會已經不在了" : g.Gold < MarcoBuyout(g) ? $"艾格爾不足（要 {MarcoBuyout(g)}）" : null,
                        Run = g =>
                        {
                            var m = MarcoOf(g);
                            int price = MarcoBuyout(g);
                            g.Gold -= price;
                            foreach (var b in Merchants.ShopsOf(g, m)) b.Owner = Data.OwnerGuild;
                            g.Story.Flags.Add("acquired");
                            g.Story.Flags.Add("bought_marco");
                            Merchants.Leave(g, m, $"你用 {G.Money(price)}買下了金秤商會在霜溪鎮的店。奧斯瓦德不甘心地離開了。");
                        },
                    },
                },
                Then = g => g.Story.Chapter = Math.Max(g.Story.Chapter, 3),
            },
            // ── 第二章之後：商會執照（需求 R-6），排在第三章開頭前面 ──
            new StoryScene
            {
                Id = "license",
                When = g => SeenScene(g, "ch2_end"),
                Lines = new[]
                {
                    L("金秤商會的手段，這陣子我看得很清楚了。壓價、搶地、把別人的店一間一間擠走。"),
                    L("邊境需要一個自己人的商會。……我聽說，你以前就是商人？"),
                    Y("在王都有過一間小商會。被大商會擠垮之後，只剩下我一個人。"),
                    L("那就再開一次。等公會到了 C 級、金庫有 30 萬艾格爾，我就核發商會執照給你。"),
                    N("領主答應核發商會執照。公會達到 C 級、金庫有 30 萬艾格爾時，可以在「公會 → 商會」分頁成立商會（登記費 5 萬艾格爾）。"),
                },
                Then = g => { if (!Has(g, "commerce_license")) g.Story.Flags.Add("commerce_license"); },
            },
            // ── 第三章：邊境的威脅 ──
            new StoryScene
            {
                Id = "ch3_start",
                When = g => g.Story.Chapter >= 3 && SeenScene(g, "ch2_end"),
                Lines = new[]
                {
                    N("第三章　邊境的威脅"),
                    N("最近，偵察兵在荒地與森林都看到成群的魔物往南移動。"),
                    B("不對勁。魔物不會無緣無故成群行動……牠們是被什麼東西趕出來的。"),
                    B("偵察兵說，三天後的晚上，牠們會到霜溪鎮。"),
                    N("突襲：魔物會在晚上攻進城鎮。鎮上的冒險者、公會兵、公會長和守兵會一起防守；參戰的團隊依擊倒數分到領主的獎金，戰利品各自拿。"),
                    N("偵察兵出外探查時，可能提前發現下一次突襲。有預警的話，冒險者會留在鎮上準備。"),
                },
                Then = g => Raids.Schedule(g, g.Day + 3, true),
            },
            new StoryScene
            {
                Id = "first_raid_done",
                When = g => SeenScene(g, "ch3_start") && g.RaidsDefended >= 1,
                Lines = new[]
                {
                    B("……守住了。你們的人，比我想的能打。"),
                    B("下次再有突襲，守兵聽你指揮。我們簽個城防協議吧。"),
                    B("簽了協議，訓練場也讓你的人多用一點：費用打七折，可以同時進來 4 個人。"),
                    B("不過如果領主還不夠信任你（信任度不到 40），守兵的裝備費得由公會出（6,000 艾格爾）。"),
                },
                Choices = new[]
                {
                    new StoryChoice { Label = "簽訂城防協議", Why = Raids.WhyNotPact, Run = Raids.SignPact },
                    new StoryChoice { Label = "先不要（之後可以在「公會長」面板簽）", Run = g => { } },
                },
            },
            new StoryScene
            {
                Id = "undead",
                When = g => SeenScene(g, "first_raid_done") && g.Discovered >= 4,
                Lines = new[]
                {
                    N("偵察兵回報：突襲的魔物裡混著骷髏兵，足跡一路通往森林深處的亡者墓穴。"),
                    L("亡者墓穴……我父親戰死之前，最後追查的就是那裡。"),
                    L("拜託你們了。查清楚那裡到底發生了什麼事。"),
                },
            },
            new StoryScene
            {
                Id = "ch3_end",
                When = g => SeenScene(g, "undead") && g.Cleared >= 4,
                Lines = new[]
                {
                    N("墓穴巫妖倒下後，隊伍在墓穴深處找到一輛燒毀的貨車。"),
                    Y("這面白帆……是我們的貨車。"),
                    N("那天在山路上被奪走的貨車，被魔物拖進了墓穴。四周沒有夥伴的遺體，地上留著幾行往外走的腳印。"),
                    Y("……有人活著離開了這裡。"),
                    L("這是我父親留下的日記。他戰死之前，一直在調查魔物從哪裡來：北方的封印要靠魔晶維持，而它正在變弱。"),
                    L("沒有人相信他。……但我現在相信了。"),
                    Y("所以魔物才會越來越多。……我往北走一趟。"),
                },
                Then = g => g.Story.Chapter = Math.Max(g.Story.Chapter, 4),
            },
            // ── 第四章：深淵之門 ──
            new StoryScene
            {
                Id = "ch4_start",
                When = g => g.Story.Chapter >= 4 && SeenScene(g, "ch3_end"),
                Lines = new[]
                {
                    N("第四章　深淵之門"),
                    N("一位穿著灰袍的旅人，在公會門口等你。"),
                    Kp("你就是白帆商會的主人吧。我是守護北方封印的最後一位守門人。"),
                    Kp("封印要靠魔晶維持。戰爭爆發那天，運魔晶的隊伍被魔物攔截，加上礦坑被亂挖，封印已經快撐不住了。"),
                    Kp("先打通飛龍斷崖，再準備五顆魔晶。等你準備好了，我會告訴你的偵察兵，深淵之門在哪裡。"),
                    N("第四章期間，商店不會動用倉庫裡最後 5 顆魔晶。"),
                },
            },
            new StoryScene
            {
                Id = "ch4_mercs",
                When = g => SeenScene(g, "ch4_start") && Has(g, "exposed"),
                Lines = new[]
                {
                    N("另一方面，被趕出霜溪鎮的奧斯瓦德，帶著一群傭兵回來了。"),
                    Mc("公會長，你毀了我在邊境的生意。這筆帳，今天一起算！"),
                    B("傭兵兩天後的晚上會攻過來。準備迎戰！"),
                },
                Then = g => Raids.Schedule(g, g.Day + 2, true, true),
            },
            new StoryScene
            {
                Id = "ch4_deal",
                When = g => SeenScene(g, "ch4_start") && Has(g, "secret_deal"),
                Lines = new[]
                {
                    Mc("公會長，聽說你需要魔晶？這是我們說好的，三顆，不收錢。"),
                    N("倉庫多了 3 顆魔晶。"),
                },
                Then = g =>
                {
                    G.Give(g.Items, Data.Crystal, 3);
                    if (G.Rand(g) < 0.4)
                    {
                        g.Story.Flags.Add("deal_found");
                        Town.AddTrust(g, -20);
                        G.AddLog(g, "⚠️ 領主聽說了你和金秤商會私下交易的事，對公會的信任大幅下降。");
                    }
                },
            },
            new StoryScene
            {
                Id = "ch4_bought",
                When = g => SeenScene(g, "ch4_start") && Has(g, "bought_marco"),
                Lines = new[]
                {
                    Gd("商會的店在你手上經營得不錯嘛。北邊的事我幫不上忙，不過武器管夠。"),
                },
            },
            new StoryScene
            {
                Id = "seal_ready",
                When = g => SeenScene(g, "ch4_start") && g.Cleared >= 5 && G.Get(g.Items, Data.Crystal) >= Economy.SealCrystals,
                Lines = new[]
                {
                    Kp("五顆魔晶都準備好了。……謝謝你，白帆的商人。"),
                    Kp("深淵之門在西側荒地的盡頭。派你的偵察兵去找吧，我會在那裡等你。"),
                    N("交出了 5 顆魔晶。派偵察兵到西側荒地，就能找到深淵之門。"),
                },
                Then = g =>
                {
                    G.Take(g, new Dictionary<string, int> { [Data.Crystal] = Economy.SealCrystals });
                    g.Story.Flags.Add("seal_ready");
                },
            },
            new StoryScene
            {
                Id = "ending",
                When = g => SeenScene(g, "ch4_start") && Has(g, "abyss"),
                Lines = new[]
                {
                    N("深淵之主倒下，守門人用魔晶重新封住了深淵之門。"),
                    Kp("……做得好。對了，這封信是我在山路上救起的人託我轉交的。"),
                    Y("這是……白帆夥伴的字跡！他們還活著，往南方去了……"),
                    L("霜溪鎮欠你一份情。從今天起，公會擁有王國授予的邊境特許狀。"),
                    L("有了特許狀，你的商會可以跨出國境做生意。……往南方去，找你的夥伴吧。"),
                    B("以後鎮上的安全，就交給守兵和公會一起守吧。"),
                    N("主線完成！公會與城鎮會繼續成長，你可以一直經營下去。"),
                },
                Then = g =>
                {
                    g.Story.Flags.Add("main_done");
                    g.Story.Flags.Add("charter"); // 邊境特許狀：開放商會等級 5（需求 R-7）
                    Town.AddTrust(g, 20);
                    g.Fame += 20;
                    g.Story.Chapter = Math.Max(g.Story.Chapter, 5);
                },
            },

            // ── 支線「舊帳」完成後的選擇（放在最後，DevTools.JumpTo 才不會把它當成已看過） ──
            new StoryScene
            {
                Id = "ledger_choice",
                When = g => SideQuests.Status(g, "old_ledger") == SideQuests.Done && Commerce.Founded(g),
                Lines = new[]
                {
                    Y("這本帳，要怎麼用？"),
                    N("公開出去，藍錨和金秤會恨你，但王都的商人會知道白帆是被誰擠垮的。拿來談判，藍錨會讓步，但這件事就永遠不會有人知道。"),
                },
                Choices = new[]
                {
                    new StoryChoice
                    {
                        Label = "公開舊帳：把兩本帳交給王都的商人們（藍錨、金秤關係大降，聲望 +10、信任度 +5）",
                        Run = g =>
                        {
                            g.Story.Flags.Add("ledger_public");
                            Rivals.AddRel(g, Rivals.Blueanchor, -30, "白帆商會公開了當年的舊帳");
                            Rivals.AddRel(g, Rivals.Goldscale, -20, "白帆商會公開了當年的舊帳");
                            g.Fame += 10;
                            Town.AddTrust(g, 5);
                            G.AddLog(g, "📜 舊帳傳遍了王都。商人們終於知道，白帆當年是被誰擠垮的。");
                        },
                    },
                    new StoryChoice
                    {
                        Label = "拿來談判：要藍錨讓步（藍錨關係回到中立，拿到 5 萬艾格爾）",
                        Run = g =>
                        {
                            g.Story.Flags.Add("ledger_deal");
                            int rel = Rivals.Rel(g, Rivals.Blueanchor);
                            if (rel < 0) Rivals.AddRel(g, Rivals.Blueanchor, -rel, "白帆商會手上有藍錨的舊帳");
                            g.Gold += LedgerDealGold;
                            G.AddLog(g, $"🤝 藍錨商會付了 {G.Money(LedgerDealGold)}，換這本帳不再被人看見。");
                        },
                    },
                },
            },
            // ── 成立商會（需求 R-6）：放在最後，DevTools.JumpTo 才不會把它當成已看過 ──
            new StoryScene
            {
                Id = "commerce_founded",
                When = g => Commerce.Founded(g),
                Lines = new[]
                {
                    N("霜溪鎮的屋頂上，掛起了一面白色的帆。"),
                    L("商會的名字，想好了嗎？"),
                    Y("白帆商會。……這是我原本那間商會的名字。"),
                    Y("在王都被擠垮，在山路上丟了貨物和夥伴。我以為這面帆再也掛不起來了。"),
                    L("那就從霜溪鎮重新開始吧。這一次，你不是一個人。"),
                    N("白帆商會成立了！在「公會 → 商會」分頁派出商隊，到其他城鎮買賣各地的特產。商會等級越高，能去的城鎮越遠。"),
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
                Text = g => GoblinFrom(g) is not int d ? "攻破哥布林洞窟（把委託交給團隊後，七天內完成）"
                    : g.Day < d + GoblinDeadline ? $"攻破哥布林洞窟（期限第 {d + GoblinDeadline} 天，還剩 {d + GoblinDeadline - g.Day} 天）" : "攻破哥布林洞窟（已經超過期限）",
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
                Text = g => "雇用偵察兵，在東邊森林找到熊的巢穴",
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
                Id = "o_trial",
                Text = g => "免費版到這裡結束：購買完整版就能繼續第二章（公會長 → 設定）",
                Show = g => License.TrialOver(g),
                Done = g => License.Full,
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
                Id = "o_raid1",
                Text = g => g.Raid != null ? $"守住突襲（第 {g.Raid.Day} 天晚上 {g.Raid.Hour} 點）" : "守住第一次突襲",
                Show = g => SeenScene(g, "ch3_start"),
                Done = g => g.RaidsDefended >= 1,
            },
            new Objective
            {
                Id = "o_pact",
                Text = g => "和哈爾德簽訂城防協議",
                Show = g => SeenScene(g, "first_raid_done"),
                Done = g => Has(g, "pact"),
            },
            new Objective
            {
                Id = "o_tomb_find",
                Text = g => "派偵察兵到東邊森林，追查骷髏兵的來源",
                Show = g => SeenScene(g, "first_raid_done"),
                Done = g => g.Discovered >= 4,
            },
            new Objective
            {
                Id = "o_tomb",
                Text = g => "攻破亡者墓穴，打倒墓穴巫妖",
                Show = g => SeenScene(g, "undead"),
                Done = g => g.Cleared >= 4,
            },
            new Objective
            {
                Id = "o_cliff",
                Text = g => g.Discovered >= 5 ? "攻破飛龍斷崖，打倒赤鱗飛龍" : "派偵察兵到西側荒地找到飛龍斷崖",
                Show = g => SeenScene(g, "ch4_start"),
                Done = g => g.Cleared >= 5,
            },
            new Objective
            {
                Id = "o_crystal",
                Text = g => $"準備 {Economy.SealCrystals} 顆魔晶修補封印（倉庫有 {G.Get(g.Items, Data.Crystal)}）",
                Show = g => SeenScene(g, "ch4_start"),
                Done = g => Has(g, "seal_ready"),
            },
            new Objective
            {
                Id = "o_gate",
                Text = g => g.Discovered >= 6 ? "攻破深淵之門，打倒深淵之主" : "派偵察兵到西側荒地找到深淵之門",
                Show = g => Has(g, "seal_ready"),
                Done = g => Has(g, "abyss"),
            },
            new Objective
            {
                Id = "o_free",
                Text = g => "自由經營：讓公會與霜溪鎮繼續成長",
                Show = g => Has(g, "main_done"),
                Done = null,
            },
            new Objective
            {
                Id = "o_commerce",
                Text = g => $"成立白帆商會（公會 C 級，現在 {Growth.Rank(g)} 級；金庫 {G.Money(Commerce.FoundGold)}）",
                Show = g => SeenScene(g, "license"),
                Done = g => Commerce.Founded(g),
            },
        };

        static List<StoryScene> sideScenes;
        public static StoryScene SceneOf(string id)
        {
            if (id == null) return null;
            var s = Scenes.FirstOrDefault(x => x.Id == id);
            if (s != null) return s;
            sideScenes = sideScenes ?? SideQuests.Scenes.ToList();
            return sideScenes.FirstOrDefault(x => x.Id == id);
        }

        /// <summary>播放一段場景（正在播別的就排隊）</summary>
        public static void Play(Game g, string id)
        {
            if (SceneOf(id) == null) return;
            if (g.Story.Showing == null) g.Story.Showing = id;
            else g.Story.Queue.Add(id);
        }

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
            if (GoblinFrom(g) == null && g.Cleared == 0 && LordGoblinQuest(g)?.Status == Quests.Assigned)
                g.Story.Flags.Add(GoblinClock + g.Day);
            foreach (var o in Objectives)
                if (o.Done != null && !g.Story.Done.Contains(o.Id) && o.Show(g) && o.Done(g))
                {
                    g.Story.Done.Add(o.Id);
                    G.AddLog(g, $"✔ 目標完成：{o.Text(g)}");
                }
            SideQuests.Check(g);
            if (g.Story.Showing != null || g.Over != null) return;
            if (g.Story.Queue.Count > 0)
            {
                g.Story.Showing = g.Story.Queue[0];
                g.Story.Queue.RemoveAt(0);
                return;
            }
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
