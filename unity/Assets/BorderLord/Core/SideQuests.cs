// 支線：由城裡的人提出（城裡的人頭上出現「！」，在「公會長 → 目標」裡也看得到），接受後有幾個步驟，完成拿獎勵。
// 對話用劇情系統播放（Story.Play），故事見 docs/guild-story.md 第五節。新增支線只要在 Defs 加一筆。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class SideStep
    {
        public Func<Game, string> Text;
        public Func<Game, bool> Done;
    }

    public sealed class SideDef
    {
        public string Id, Title, Giver;
        /// <summary>什麼時候會提出</summary>
        public Func<Game, bool> When;
        /// <summary>做不下去了（例如關鍵人物陣亡）</summary>
        public Func<Game, bool> Fail = g => false;
        public StoryLine[] Offer, Finish;
        public SideStep[] Steps;
        public Action<Game> OnAccept = g => { };
        public Action<Game> Reward;
        /// <summary>獎勵說明（給介面）</summary>
        public string RewardText;
    }

    public static class SideQuests
    {
        public const string Offered = "offered", Active = "active", Done = "done", Failed = "failed";

        public static string Status(Game g, string id) => g.Side.TryGetValue(id, out var s) ? s : null;

        static StoryLine N(string t) => new StoryLine(Story.Narrator, t);
        static StoryLine Y(string t) => new StoryLine(Story.You, t);
        static StoryLine K(string t) => new StoryLine(Story.Kai, t);
        static StoryLine R(string t) => new StoryLine(Story.Rock, t);
        static StoryLine Gd(string t) => new StoryLine(Story.Gerda, t);
        static StoryLine L(string t) => new StoryLine(Story.Lord, t);
        static StoryLine B(string t) => new StoryLine(Story.Byron, t);
        static StoryLine Kp(string t) => new StoryLine(Story.Keeper, t);

        static Adventurer Kai(Game g) => g.Members.FirstOrDefault(m => m.Name == "提歐" && !m.Soldier);
        static Adventurer Rock(Game g) => g.Members.FirstOrDefault(m => m.Name == "格倫" && m.Soldier);
        static Merchant Gerda(Game g) => g.Merchants.FirstOrDefault(m => m.Name == "瑪格");
        static int Count(Game g, string key) => g.SideCount.TryGetValue(key, out var n) ? n : 0;
        static bool Seen(Game g, string scene) => g.Story.Seen.Contains(scene);

        /// <summary>領主的日記：前任領主的日記散落在這三個地城（迷霧森林、廢棄礦坑、亡者墓穴）</summary>
        public static readonly int[] DiaryDungeons = { 1, 2, 3 };
        /// <summary>灰袍旅人的請求：在西側荒地每打倒幾隻魔物找到一塊石碑碎片、一共要幾塊</summary>
        public const int TabletKillsEach = 6, TabletPieces = 3;
        static int Tablets(Game g) => Math.Min(TabletPieces, Count(g, "tablet_kills") / TabletKillsEach);
        static int SoldierCount(Game g) => g.Members.Count(m => m.Soldier);
        /// <summary>守兵與傭兵：接下之後要再守住幾次突襲、公會兵要有幾位</summary>
        public const int DrillSoldiers = 3;

        public static readonly SideDef[] Defs =
        {
            new SideDef
            {
                Id = "kai_first", Title = "菜鳥的第一步", Giver = "提歐",
                When = g => g.Story.Chapter >= 1 && Kai(g) != null,
                Fail = g => Kai(g) == null,
                Offer = new[]
                {
                    K("公會長……可以聊一下嗎？"),
                    K("上次打哥布林，我的劍都捲刃了，盔甲也破了一個洞。我想變得更強，強到能保護大家。"),
                    K("你可以幫我準備一套像樣的裝備嗎？我也會努力練功的！"),
                    N("讓提歐的武器與防具都到 +2、升到 5 級。可以調低武器店與防具店的價格，或開放貸款，讓他買得起。"),
                },
                Steps = new[]
                {
                    new SideStep { Text = g => $"提歐的武器 +2、防具 +2（現在 +{Kai(g)?.Weapon ?? 0}、+{Kai(g)?.Armor ?? 0}）", Done = g => Kai(g) != null && Kai(g).Weapon >= 2 && Kai(g).Armor >= 2 },
                    new SideStep { Text = g => $"提歐升到 5 級（現在 {Kai(g)?.Lv ?? 0} 級）", Done = g => Kai(g) != null && Kai(g).Lv >= 5 },
                },
                Finish = new[]
                {
                    K("看！新的劍、新的盔甲！我現在可是正牌的冒險者了！"),
                    K("謝謝你，公會長。「破曉之刃」會成為邊境最強的團隊，你等著看！"),
                },
                RewardText = "破曉之刃的信譽 +20、聲望 +5、4,000 艾格爾",
                Reward = g =>
                {
                    var t = g.Teams.FirstOrDefault(x => x.Name == "破曉之刃");
                    if (t != null) t.Rep = Math.Min(100, t.Rep + 20);
                    g.Fame += 5;
                    g.Gold += 100 * Data.K;
                },
            },
            new SideDef
            {
                Id = "rock_last", Title = "老兵的最後一戰", Giver = "格倫",
                When = g => g.Story.Chapter >= 3 && g.Discovered >= 4,
                Fail = g => Status(g, "rock_last") == Active && Rock(g) == null,
                Offer = new[]
                {
                    R("你就是這裡的公會長？我叫格倫，年輕時在這一帶闖蕩過。"),
                    R("二十年前，我和三個同伴進了亡者墓穴，只有我活著出來。他們的遺物還留在裡面。"),
                    R("我老了，沒有團隊願意帶我。……讓我當你的公會兵吧，不用付我太多錢。我只想再進去一次。"),
                    N("接受後，格倫會成為公會兵（不用雇用費）。帶著他的公會長遠征隊攻破亡者墓穴。"),
                },
                OnAccept = g =>
                {
                    if (Rock(g) != null) return;
                    var a = G.MakeAdventurer(g, Data.Warrior, Math.Max(8, G.Master(g).Lv));
                    a.Name = "格倫";
                    a.Soldier = true;
                    a.Weapon = Math.Max(a.Weapon, 3);
                    a.Armor = Math.Max(a.Armor, 3);
                    a.Hp = G.MaxHp(a);
                    g.Members.Add(a);
                    G.AddLog(g, "🛡️ 老冒險者格倫成為公會兵。");
                },
                Steps = new[]
                {
                    new SideStep { Text = g => "公會長帶著格倫攻破亡者墓穴", Done = g => Count(g, "rock_tomb") > 0 },
                },
                Finish = new[]
                {
                    R("……找到了。這是我同伴的護符。"),
                    R("謝了，公會長。我這把老骨頭，就留在公會幫忙吧。"),
                },
                RewardText = "聲望 +8、8,000 艾格爾；所有公會兵的防具 +1",
                Reward = g =>
                {
                    g.Fame += 8;
                    g.Gold += 200 * Data.K;
                    foreach (var m in g.Members.Where(x => x.Soldier)) m.Armor = Math.Min(Data.GearMax, m.Armor + 1);
                },
            },
            new SideDef
            {
                Id = "gerda_hammer", Title = "鐵匠的傳家錘", Giver = "瑪格",
                When = g => Gerda(g) != null && g.Fame >= Data.Fields[Data.Forest].Fame,
                Fail = g => Status(g, "gerda_hammer") == Active && Gerda(g) == null,
                Offer = new[]
                {
                    Gd("公會長，我有件事想拜託你……"),
                    Gd("我家傳的鐵錘，在來霜溪鎮的路上被東邊森林的盜匪搶走了。那把錘子比我的命還重要。"),
                    Gd("你們公會的人常去森林打怪吧？幫我把那群傢伙清一清，錘子應該就在他們身上。"),
                    N("在東邊森林打倒 15 隻魔物（公會的任何人都算）。"),
                },
                Steps = new[]
                {
                    new SideStep { Text = g => $"在東邊森林打倒魔物（{Math.Min(15, Count(g, "forest_kills"))}／15）", Done = g => Count(g, "forest_kills") >= 15 },
                },
                Finish = new[]
                {
                    Gd("就是它！……謝謝你，真的謝謝。"),
                    Gd("錘子回來了，手感也回來了。我爺爺說過，這把錘子打得出能傳下去的好東西。"),
                    Gd("以後公會的冒險者來我的店，我都打折。這是我的一點心意。"),
                },
                RewardText = "和瑪格的關係 +30、她的店價格 ×0.9、打得出好品質的裝備（傳奇「霜溪之牙」只在她的店出現）、聲望 +5",
                Reward = g =>
                {
                    var m = Gerda(g);
                    if (m != null)
                    {
                        m.Rel = Math.Min(100, m.Rel + 30);
                        m.PriceMul = Math.Round(m.PriceMul * 0.9, 2);
                    }
                    g.Fame += 5;
                },
            },
            new SideDef
            {
                Id = "lord_diary", Title = "領主的日記", Giver = Town.LordName,
                When = g => Seen(g, "talk_done"),
                Offer = new[]
                {
                    L("公會長，有件私事……想拜託你。"),
                    L("我父親生前有寫日記的習慣。他戰死之後，我只找到一本被撕掉好幾頁的本子。"),
                    L("他最後那一年常常一個人出城，去森林、去舊礦坑，最後是墓穴。缺的那幾頁，也許就掉在那些地方。"),
                    Y("冒險者進地城時，我讓他們留意。"),
                    L("……謝謝。這件事，別讓其他人知道。"),
                    N("接下之後，攻破迷霧森林、廢棄礦坑、亡者墓穴各一次（冒險團隊或公會長都算），就能找回散落的日記。"),
                },
                Steps = DiaryDungeons.Select(d => new SideStep
                {
                    Text = g => $"在{Data.Dungeons[d].Name}找回日記（攻破一次）",
                    Done = g => Count(g, "diary_" + d) > 0,
                }).ToArray(),
                Finish = new[]
                {
                    L("這是父親的字……沒錯。"),
                    L("「礦坑的晶石和北方用的是同一種。不能再讓人挖了。」「墓穴裡的東西是被引來的，不是本來就在那裡。」"),
                    L("最後一頁只寫了一句：「封印在變弱，必須有人去。」"),
                    L("他一直想告訴大家，卻沒有人聽。……我也沒有。"),
                    Y("現在有人聽了。"),
                    L("……嗯。公會長，以後有什麼需要，直接來找我。"),
                },
                RewardText = "信任度 +15、聲望 +5",
                Reward = g =>
                {
                    Town.AddTrust(g, 15);
                    g.Fame += 5;
                },
            },
            new SideDef
            {
                Id = "byron_drill", Title = "守兵與傭兵", Giver = "哈爾德",
                When = g => g.Story.Flags.Contains("pact"),
                Offer = new[]
                {
                    B("公會長，昨晚酒館的事你聽說了吧？我的守兵和你的公會兵打起來了。"),
                    B("守兵說公會兵是拿錢辦事的，公會兵說守兵只會躲在城牆後面。……兩邊都沒說錯。"),
                    B("這樣下去，下次突襲誰也不會掩護誰。我想讓他們一起演習，一起守一次城。"),
                    Y("好。公會兵我來安排，你負責管好你的人。"),
                    B("哼，這句話該我說。"),
                    N("讓公會兵增加到 3 位，並在接下這個支線之後再守住一次突襲。"),
                },
                OnAccept = g => g.SideCount["drill_base"] = g.RaidsDefended,
                Steps = new[]
                {
                    new SideStep { Text = g => $"公會兵增加到 {DrillSoldiers} 位（現在 {SoldierCount(g)} 位）", Done = g => SoldierCount(g) >= DrillSoldiers },
                    new SideStep { Text = g => "和守兵一起再守住一次突襲", Done = g => g.RaidsDefended > Count(g, "drill_base") },
                },
                Finish = new[]
                {
                    B("……昨晚，我的人被魔物圍住，是你的公會兵衝進來把他們拉出去的。"),
                    B("今天早上，兩邊坐在同一張桌子喝酒。我當了三十年兵，第一次看到這種事。"),
                    B("公會長，我收回當初那句話。冒險者不全是會逃跑的傭兵。"),
                    Y("守兵也不全是只會躲在城牆後面的人。"),
                    B("哈！……下次突襲，守兵會打得更狠。"),
                    B("以後訓練場，守兵和你的人一起操練。我親自帶。"),
                },
                RewardText = "城防協議變強（守兵戰力 ×1.6 → ×2）、訓練場經驗 ×1.5、受訓後的經驗加成 30% → 45%、信任度 +5、聲望 +5",
                Reward = g =>
                {
                    g.Story.Flags.Add("drill");
                    Town.AddTrust(g, 5);
                    g.Fame += 5;
                },
            },
            new SideDef
            {
                Id = "keeper_tablet", Title = "灰袍旅人的請求", Giver = "灰袍旅人",
                When = g => g.Story.Chapter >= 3 && g.Fame >= Data.Fields[Data.Wastes].Fame,
                Offer = new[]
                {
                    N("偵察兵從西側荒地回來，帶著一塊刻滿紋路的石頭碎片。"),
                    N("「是一個穿灰袍的旅人要我交給公會長的。」偵察兵說，「他說，剩下的還在荒地裡。」"),
                    Kp("……你收到了。很好。"),
                    Kp("那是一塊石碑。很久以前，守護北方的人把路刻在上面，後來石碑碎了，散在荒地。"),
                    Kp("把它拼回來吧。總有一天，你會需要知道路怎麼走。"),
                    N("在西側荒地打倒魔物，每打倒 6 隻找到一塊碎片，一共要 3 塊（公會的任何人都算）。"),
                },
                Steps = new[]
                {
                    new SideStep { Text = g => $"在西側荒地找回石碑碎片（{Tablets(g)}／{TabletPieces}）", Done = g => Tablets(g) >= TabletPieces },
                },
                Finish = new[]
                {
                    N("碎片拼起來，是一幅地圖：西側荒地的盡頭、飛龍盤據的斷崖，再往北，畫著一道門。"),
                    Kp("……拼好了。上面畫的，是通往封印的路。"),
                    Kp("這顆晶石也給你。戰爭爆發那天，有一整車這樣的晶石沒能送到。"),
                    Y("這條路……跟北方的封印有關？"),
                    Kp("你很快就會知道。"),
                    N("灰袍旅人把一顆魔晶放在桌上，轉身走進風沙裡。"),
                },
                RewardText = "魔晶 +1、聲望 +6",
                Reward = g =>
                {
                    G.Give(g.Items, Data.Crystal, 1);
                    g.Fame += 6;
                },
            },
            new SideDef
            {
                Id = "old_ledger", Title = "舊帳", Giver = "白帆商會",
                When = g => Commerce.Founded(g) && g.Story.Flags.Contains("blueanchor_wary"),
                Offer = new[]
                {
                    N("從瑟瓦港回來的商隊帶回一個消息：藍錨商會開始打聽白帆商會的事。"),
                    N("碼頭上一位老船工私下說：「白帆？我記得。當年白帆在王都接了一筆大單，最後被藍錨和金秤聯手壓價搶走了。」"),
                    N("「藍錨的帳房還留著那幾年的舊帳。王都那邊，金秤也有一本。」"),
                    Y("……這些年，我一直以為是自己沒本事。"),
                    Y("如果有人在背後動手腳，我要知道是誰、怎麼做的。"),
                    N("派商隊到瑟瓦港和王都各跑一趟（接下這個支線之後出發的商隊才算）。"),
                },
                OnAccept = g => g.SideCount["ledger_from"] = g.Day,
                Steps = new[]
                {
                    new SideStep { Text = g => "派商隊到瑟瓦港，找藍錨的舊帳", Done = g => Count(g, "ledger_serva") > 0 },
                    new SideStep { Text = g => "派商隊到王都 索拉，找金秤的舊帳", Done = g => Count(g, "ledger_sola") > 0 },
                },
                Finish = new[]
                {
                    N("兩本帳對起來了。"),
                    N("藍錨用低價把海外貨賣給金秤，金秤再拿這批貨在王都削價，一家一家搶走白帆的客人。白帆倒下的那個月，兩家一起分了白帆留下的訂單。"),
                    Y("……原來是這樣。"),
                    N("藍錨的帳本最後一頁，夾著一張出貨單：一批布料送往梅瑞亞港區。收貨人的簽名，是白帆夥伴的筆跡。"),
                    Y("這個簽名……是他們的字？他們去了梅瑞亞？"),
                    N("出貨單上的日期，是白帆倒下之後的事。"),
                },
                RewardText = "可以選擇怎麼處理舊帳（公開或拿來談判）；得到夥伴下落的線索；聲望 +5",
                Reward = g =>
                {
                    g.Fame += 5;
                    if (!g.Story.Flags.Contains("partner_clue")) g.Story.Flags.Add("partner_clue");
                },
            },
        };

        public static SideDef Def(string id) => Defs.FirstOrDefault(d => d.Id == id);

        /// <summary>支線的對話場景（給劇情系統播放）</summary>
        public static IEnumerable<StoryScene> Scenes => Defs.SelectMany(d => new[]
        {
            new StoryScene { Id = "side_offer:" + d.Id, When = g => false, Lines = d.Offer },
            new StoryScene { Id = "side_done:" + d.Id, When = g => false, Lines = d.Finish },
        });

        /// <summary>每次 Story.Check 時檢查：新的支線提出來、進行中的有沒有完成或失敗</summary>
        public static void Check(Game g)
        {
            // 舊帳：接下之後出發的商隊抵達瑟瓦港／王都，就算找到那邊的帳
            if (Status(g, "old_ledger") == Active && g.Commerce != null)
                foreach (var c in g.Commerce.Caravans)
                    if (c.Phase == "back" && c.Departed >= Count(g, "ledger_from") && (c.Town == "serva" || c.Town == "sola"))
                        g.SideCount["ledger_" + c.Town] = 1;
            foreach (var d in Defs)
            {
                var st = Status(g, d.Id);
                if (st == null)
                {
                    if (d.When(g) && !d.Fail(g))
                    {
                        g.Side[d.Id] = Offered;
                        G.AddLog(g, $"❗ {d.Giver}有事想拜託你：支線「{d.Title}」（公會長 → 目標）。");
                    }
                }
                else if (st == Offered && d.Fail(g)) g.Side.Remove(d.Id);
                else if (st == Active)
                {
                    if (d.Fail(g))
                    {
                        g.Side[d.Id] = Failed;
                        G.AddLog(g, $"支線「{d.Title}」沒辦法再進行了。");
                    }
                    else if (d.Steps.All(s => s.Done(g)))
                    {
                        g.Side[d.Id] = Done;
                        d.Reward(g);
                        G.AddLog(g, $"✔ 支線完成：「{d.Title}」（{d.RewardText}）。");
                        Story.Play(g, "side_done:" + d.Id);
                    }
                }
            }
        }

        public static string WhyNotAccept(Game g, string id)
        {
            if (Status(g, id) != Offered) return "沒有這個支線";
            if (g.Side.Count(kv => kv.Value == Active) >= 3) return "同時最多進行 3 個支線";
            return null;
        }

        public static void Accept(Game g, string id)
        {
            if (WhyNotAccept(g, id) != null) return;
            var d = Def(id);
            g.Side[id] = Active;
            d.OnAccept(g);
            G.AddLog(g, $"接下了支線「{d.Title}」。");
            Story.Play(g, "side_offer:" + id);
        }

        /// <summary>有人提出、還沒接受的支線（介面在人物頭上標「！」）</summary>
        public static bool HasOffer(Game g, string giver) => Defs.Any(d => d.Giver == giver && Status(g, d.Id) == Offered);

        // ── 進度（由即時模擬呼叫） ──
        public static void OnFieldKill(Game g, string field)
        {
            if (field == Data.Forest && Status(g, "gerda_hammer") == Active) Bump(g, "forest_kills");
            if (field == Data.Wastes && Status(g, "keeper_tablet") == Active) Bump(g, "tablet_kills");
        }

        public static void OnDungeonClear(Game g, int d, IList<int> party)
        {
            if (Status(g, "lord_diary") == Active && DiaryDungeons.Contains(d)) Bump(g, "diary_" + d);
            if (d == 3 && Status(g, "rock_last") == Active && party.Contains(G.MasterId) && Rock(g) != null && party.Contains(Rock(g).Id)) Bump(g, "rock_tomb");
        }

        static void Bump(Game g, string key) => g.SideCount[key] = Count(g, key) + 1;
    }
}
