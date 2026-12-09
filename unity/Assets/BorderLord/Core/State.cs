// 一局的狀態與基本操作。純資料、不依賴 Unity，所有亂數都由存在狀態裡的種子推進，同一個種子結果完全相同。
// 由網頁版 src/lord/game/state.ts 移植。
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BorderLord.Core
{
    public class Adventurer
    {
        public int Id;
        public string Name;
        public string Cls;
        public int Lv;
        public int Xp;
        public double Hp;
        /// <summary>個人的錢，會花在鎮上的商店</summary>
        public int Gold;
        public int Weapon;
        public int Armor;
        /// <summary>登記進公會的日子</summary>
        public int Joined;
        /// <summary>所屬的冒險團隊（0 是沒有，例如公會長）</summary>
        public int Team;
        /// <summary>身上帶著、還沒賣給公會的素材</summary>
        public Dictionary<string, int> Bag = new Dictionary<string, int>();
        /// <summary>欠公會的錢（含利息），每天從身上的錢還一半</summary>
        public int Debt;
        /// <summary>公會兵：公會付薪水、跟公會長出征，不屬於冒險團隊</summary>
        public bool Soldier;

        /// <summary>實際裝備的物品（武器、防具、飾品）；Weapon／Armor 是相容用的等級（+0～+6），換裝時跟著更新</summary>
        public Gear WeaponGear, ArmorGear, Trinket;
        public Gear Slot(string kind) => kind == "weapon" ? WeaponGear : kind == "armor" ? ArmorGear : kind == "accessory" ? Trinket : null;
        /// <summary>穿上一件裝備（取代同一格的舊裝備），相容等級跟著更新</summary>
        public void Equip(Gear x)
        {
            var kind = Catalog.Item(x.Item)?.Kind;
            if (kind == "weapon")
            {
                WeaponGear = x;
                Weapon = Math.Max(Weapon, Math.Min(Data.GearMax, (int)Math.Round(x.Atk / Data.WeaponAtk)));
            }
            else if (kind == "armor")
            {
                ArmorGear = x;
                Armor = Math.Max(Armor, Math.Min(Data.GearMax, (int)Math.Round(x.Def / Data.ArmorDef)));
            }
            else if (kind == "accessory") Trinket = x;
        }
        public IEnumerable<Gear> Gears() => new[] { WeaponGear, ArmorGear, Trinket }.Where(x => x != null);
        /// <summary>在訓練場受訓後，經驗加成到什麼時候（遊戲日，含小數：12.5 是第 12 天的一半）</summary>
        public double TrainedUntil;
        /// <summary>讀書學到的技能與閱讀進度</summary>
        public Learning Study = new Learning();
        /// <summary>身上裝備的技能效果加總（例如 "xp"、"drop"、"atk"）</summary>
        public double SkillSum(string stat) => Gears().SelectMany(x => x.Skills).Sum(id => Catalog.Loaded && Catalog.Skill(id) is SkillDef s && s.Effect.TryGetValue(stat, out var v) ? v : 0)
            + (stat == "xp" ? Gears().Sum(x => x.Xp) : stat == "drop" ? Gears().Sum(x => x.Drop) : 0)
            + (Study == null || !Catalog.Loaded ? 0 : Study.Lv.Sum(kv => Catalog.Skill(kv.Key) is SkillDef s && s.Effect.TryGetValue(stat, out var v) ? v * Reading.LvMul(kv.Value) : 0));
        public int GearOf(string kind) => kind == Data.Weapon ? Weapon : Armor;
        public void AddGear(string kind)
        {
            if (kind == Data.Weapon) Weapon++;
            else Armor++;
        }
    }

    public sealed class Visitor : Adventurer
    {
        /// <summary>會待到第幾天（含）</summary>
        public int Until;
        /// <summary>登記費（冒險者付給公會）</summary>
        public int Fee;
        /// <summary>一起來的冒險團隊名稱（null 是獨自來的）</summary>
        public string TeamName;
    }

    /// <summary>登記在公會的冒險團隊（2～4 人，自己挑委託投標）</summary>
    public sealed class Team
    {
        public int Id;
        public string Name;
        public List<int> Members = new List<int>();
        /// <summary>信譽 0～100：完成委託上升、失敗下降</summary>
        public int Rep = 50;
    }

    /// <summary>公會的工人：分配到櫃台的崗位處理業務</summary>
    public sealed class Worker
    {
        public int Id;
        public string Name;
        /// <summary>能力 1～3：越高每小時處理越多件</summary>
        public int Skill;
        /// <summary>崗位（Guild.Posts 之一；null 是還沒分配）</summary>
        public string Post;
        /// <summary>每天的薪水（不含加班費）</summary>
        public int Wage;
        /// <summary>雇用費（應徵者才有）</summary>
        public int Fee;
    }

    /// <summary>櫃台排隊中的業務</summary>
    public sealed class CounterJob
    {
        public int Id;
        /// <summary>buy 收購、tender 招標、register 登記</summary>
        public string Kind;
        /// <summary>收購：賣素材的冒險者；登記：來登記的冒險者</summary>
        public int Who;
        /// <summary>招標：委託的 Id</summary>
        public int Quest;
        /// <summary>已經等了幾小時</summary>
        public double Wait;
    }

    public sealed class Bid
    {
        public int Team;
        /// <summary>團隊開的價（完成後公會付給團隊）</summary>
        public int Price;
    }

    /// <summary>
    /// 遠征的階段：
    /// gather 在公會門口集合 → depart 一起走出南門 → out 行軍 → fight 逐層即時戰鬥 → back 回程，從南門走回來
    /// </summary>
    public static class Phase
    {
        public const string Gather = "gather", Depart = "depart", Out = "out", Fight = "fight", Back = "back";
    }

    public sealed class Expedition
    {
        public int Id;
        public int Dungeon;
        public List<int> Party = new List<int>();
        public string Phase;
        /// <summary>這個階段已經過了幾秒</summary>
        public double T;
        /// <summary>正在打第幾層（從 1 起算，0 是還沒開打）</summary>
        public int Floor;
        /// <summary>出發階段已經走出城門的人</summary>
        public List<int> Left = new List<int>();
        /// <summary>每人身上的藥水</summary>
        public Dictionary<int, int> Potions = new Dictionary<int, int>();
        /// <summary>每人身上的上級藥水</summary>
        public Dictionary<int, int> HiPotions = new Dictionary<int, int>();
        /// <summary>帶了乾糧的人（每人一份，整趟都有效）</summary>
        public List<int> Rations = new List<int>();
        public double Gold;
        /// <summary>帶回來的素材</summary>
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        public int Kills;
        /// <summary>這趟陣亡的人（已經從名冊移除）</summary>
        public List<int> Dead = new List<int>();
        /// <summary>這趟曾經倒下的人（公會長倒下要昏迷休養）</summary>
        public List<int> Ko = new List<int>();
        /// <summary>打完的層數</summary>
        public int FloorsCleared;
        public List<string> Lines = new List<string>();
        /// <summary>null、cleared、retreat、wiped</summary>
        public string Result;
        public int DepartedDay;
    }

    public sealed class Quest
    {
        public int Id;
        /// <summary>hunt、collect、craft、dungeon</summary>
        public string Kind;
        /// <summary>練怪區、素材、商品或地城（索引的字串）</summary>
        public string Target;
        public int Count;
        public int Progress;
        public int Gold;
        public int Fame;
        /// <summary>額外的素材獎勵</summary>
        public Dictionary<string, int> Reward = new Dictionary<string, int>();
        /// <summary>最後一天（含）</summary>
        public int Deadline;
        /// <summary>board 告示板上、queued 等櫃台處理招標、bidding 招標中、assigned 已交給團隊（或公會自己處理）</summary>
        public string Status = Quests.Board;
        /// <summary>接下的團隊（0 是公會自己處理，例如製作委託）</summary>
        public int Team;
        /// <summary>完成後付給團隊的錢</summary>
        public int Pay;
        public List<Bid> Bids = new List<Bid>();
        /// <summary>招標開始後過了幾小時</summary>
        public double BidT;
        /// <summary>委託人（null 用預設的名單）</summary>
        public string From;

        /// <summary>公會已經受理（不在告示板上了）</summary>
        [JsonIgnore]
        public bool Accepted => Status != Quests.Board;
    }

    public sealed class GameEvent
    {
        public string Id;
        public int Day;
        /// <summary>跟這個事件有關的人（例如爭吵的兩位）</summary>
        public List<int> Who = new List<int>();
    }

    public sealed class Report
    {
        public int Day;
        public string Title;
        public List<string> Lines = new List<string>();
        public bool Good;
    }

    public sealed class Ledger
    {
        public int Shop;
        public int Hunt;
        /// <summary>今天收購素材花的錢</summary>
        public int Buy;
        /// <summary>今天的登記費與委託抽成</summary>
        public int Desk;
        /// <summary>今天借出去的錢與收回來的錢</summary>
        public int Lent, Repaid;
    }

    public sealed class Craft
    {
        public string Item;
        public double T;
    }

    public sealed class DeadRecord
    {
        public string Name, Cls, Where;
        public int Lv, Day;
    }

    public sealed class Stats
    {
        public int Expeditions, Kills, Income;
        /// <summary>收購過幾批素材</summary>
        public int Bought;
        /// <summary>收不回來的貸款</summary>
        public int BadDebt;
        /// <summary>完成的委託數</summary>
        public int QuestsDone;
    }

    /// <summary>向領主提出的建設申請（新建或升級）</summary>
    public sealed class Permit
    {
        public int Id;
        /// <summary>建築種類</summary>
        public string Building;
        /// <summary>新建的位置（左上角）；升級時是原建築的位置</summary>
        public int X, Y;
        /// <summary>升級的對象（0 代表新建）</summary>
        public int Uid;
        /// <summary>申請蓋到幾級</summary>
        public int Lv;
        public int Day;
        /// <summary>pending 審核中、conditional 附條件通過（等玩家決定要不要多付）</summary>
        public string Status = Town.Pending;
        /// <summary>送出時先付的艾格爾與礦石（駁回或撤回時退還）</summary>
        public int Gold, Mats;
        /// <summary>附條件通過時要多付的艾格爾</summary>
        public int Extra;
    }

    public sealed class Over
    {
        public bool Won;
        public int Day;
        /// <summary>因為破產結束（嚴格模式）</summary>
        public bool Bankrupt;
    }

    public sealed class Game
    {
        public const int Version = 11;
        public int V = Version;
        public int Seed;
        public int Rng;
        public int Day;
        /// <summary>今天已經過了幾秒（一天 Sim.DaySeconds 秒）</summary>
        public double Time;
        /// <summary>今天到目前為止的收入，結束一天時結算進日誌</summary>
        public Ledger Ledger = new Ledger();
        public int Gold;
        public int Fame;
        /// <summary>領主對公會長的信任度（0～100）</summary>
        public double Trust;
        /// <summary>上次結算時的聲望（聲望的增減會影響信任度）</summary>
        public int FameSeen;
        /// <summary>還沒結案的建設申請</summary>
        public List<Permit> Applications = new List<Permit>();
        /// <summary>被駁回的建築種類 → 到第幾天（含）之前不能再申請</summary>
        public Dictionary<string, int> ApplyBlock = new Dictionary<string, int>();
        /// <summary>昨天繳給領主的稅（給介面顯示）</summary>
        public int LastTax;
        /// <summary>嚴格模式：破產就結束這一局（一般模式是破產重整）</summary>
        public bool Hard;
        /// <summary>付不出來的帳累積成欠款，連續欠了幾天</summary>
        public int Arrears, ArrearsDays;
        public int Bankruptcies;
        /// <summary>領主的建設資金、玩家提案先蓋的項目、今天捐款加了多少信任</summary>
        public int LordFund;
        public string LordProject;
        public double DonatedTrustToday;
        /// <summary>今天的帳（即時累積）與最近 120 天的帳本</summary>
        public DayBook Today = new DayBook();
        public List<DayBook> Books = new List<DayBook>();
        /// <summary>劇情進度</summary>
        public StoryState Story = new StoryState();
        // ── 公會的櫃台 ──
        public List<Team> Teams = new List<Team>();
        public List<Worker> Workers = new List<Worker>();
        /// <summary>來應徵的工人</summary>
        public List<Worker> WorkerCands = new List<Worker>();
        public List<CounterJob> Jobs = new List<CounterJob>();
        /// <summary>營業時間（幾點開門、幾點打烊）</summary>
        public int OpenHour = 8, CloseHour = 20;
        /// <summary>每種素材的收購價</summary>
        public Dictionary<string, int> BuyPrice = new Dictionary<string, int>();
        /// <summary>公會書架上的書（書的代號 → 本數）</summary>
        public Dictionary<string, int> Shelf = new Dictionary<string, int>();
        /// <summary>白帆商會（還沒成立是 null）</summary>
        public CommerceState Commerce;
        /// <summary>電腦控制的商會（金秤、藍錨、灰石）；白帆商會成立時建立</summary>
        public List<RivalGuild> Rivals;
        /// <summary>每個崗位累積的工作量（滿 1 處理一件）</summary>
        public Dictionary<string, double> PostWork = new Dictionary<string, double>();
        /// <summary>招標滿 Guild.BidHours 小時後自動決標</summary>
        public bool AutoAward = true;
        /// <summary>公會的店的價格倍率（建築代號 → 0.6～1.6）</summary>
        public Dictionary<string, double> Prices = new Dictionary<string, double>();
        // ── 偵察兵與公會兵 ──
        public List<Scout> Scouts = new List<Scout>();
        public List<Scout> ScoutCands = new List<Scout>();
        public List<Visitor> SoldierCands = new List<Visitor>();
        /// <summary>偵察報告（新的在前）</summary>
        public List<string> ScoutReports = new List<string>();
        /// <summary>已經發現的地城數量（0 號哥布林洞窟一開始就知道）</summary>
        public int Discovered = 1;
        /// <summary>支線的狀態（支線代號 → offered／active／done／failed）與計數</summary>
        public Dictionary<string, string> Side = new Dictionary<string, string>();
        public Dictionary<string, int> SideCount = new Dictionary<string, int>();
        /// <summary>今天各種獎勵用了幾次（見 Boosts）</summary>
        public Dictionary<string, int> BoostsToday = new Dictionary<string, int>();
        /// <summary>城鎮規模（0 村、1 鎮、2 城），見 Growth</summary>
        public int Stage;
        /// <summary>地圖擴建了幾次（0～World.MaxExpand）</summary>
        public int Expand;
        /// <summary>這一局可以擴建地圖（電腦版；手機版畫面小，不擴建）</summary>
        public bool BigMap;
        // ── 突襲 ──
        /// <summary>安排好或進行中的突襲（null 是沒有）</summary>
        public Raid Raid;
        public int NextRaidDay;
        public int RaidsDefended;
        // ── 外來商人 ──
        public List<Merchant> Merchants = new List<Merchant>();
        /// <summary>進行中的市集用地談判（null 是沒有）</summary>
        public Talk Talk;
        /// <summary>公會談判贏來的用地（左上角，2×3）</summary>
        public List<Tile> Plots = new List<Tile>();
        /// <summary>貸款：開放與否、利率、單筆上限</summary>
        public bool LoansOn = true;
        public double LoanRate = 0.1;
        public int LoanMax = 100 * Data.K;
        /// <summary>倉庫裡的素材</summary>
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        /// <summary>商店做好、等著賣的商品</summary>
        public Dictionary<string, int> Stock = new Dictionary<string, int>();
        /// <summary>公會的店做出來、還沒賣掉的裝備</summary>
        public List<Gear> Goods = new List<Gear>();
        /// <summary>商店的工匠與店長、應徵中的人</summary>
        public List<ShopHand> Hands = new List<ShopHand>();
        public List<ShopHand> HandCands = new List<ShopHand>();
        /// <summary>每間商店正在做的東西</summary>
        public Dictionary<string, Craft> Crafting = new Dictionary<string, Craft>();
        /// <summary>暫停生產的商店</summary>
        public List<string> CraftOff = new List<string>();
        public List<Quest> Quests = new List<Quest>();
        /// <summary>正在等玩家選擇的事件</summary>
        public GameEvent Event;
        public int NextId;
        public int NextUid;
        /// <summary>城鎮裡的建築（自由擺放）</summary>
        public List<Placed> Buildings = new List<Placed>();
        /// <summary>道路格子（World.TileIndex）</summary>
        public List<int> Roads = new List<int>();
        public List<Adventurer> Members = new List<Adventurer>();
        public List<Visitor> Visitors = new List<Visitor>();
        public List<Expedition> Expeditions = new List<Expedition>();
        /// <summary>已經攻破的地城數量；下一個可挑戰的是 Cleared</summary>
        public int Cleared;
        /// <summary>rest、patrol、oversee、recruit、train</summary>
        public string MasterAction = "rest";
        /// <summary>公會長昏迷到第幾天（含）</summary>
        public int MasterOutUntil;
        /// <summary>最近發生的事（舊的在前）</summary>
        public List<string> Log = new List<string>();
        public List<Report> Reports = new List<Report>();
        public int Unread;
        public List<DeadRecord> Dead = new List<DeadRecord>();
        public Stats Stats = new Stats();
        public Over Over;
    }

    public static class G
    {
        public const int MasterId = 0;
        public const int LogMax = 60;
        public const int StartGold = 600 * Data.K;

        /// <summary>金額的寫法：1 萬以下寫「2,400 艾格爾」，1 萬以上寫「1.2 萬艾格爾」（整數萬就不寫小數）</summary>
        public static string Money(long n)
        {
            string sign = n < 0 ? "-" : "";
            long a = Math.Abs(n);
            if (a < 10000) return $"{sign}{a:#,0} 艾格爾";
            double w = a / 10000.0;
            string num = w >= 100 ? $"{Math.Round(w):#,0}" : (Math.Abs(w - Math.Round(w)) < 0.05 ? $"{Math.Round(w):0}" : $"{w:0.#}");
            return $"{sign}{num} 萬艾格爾";
        }

        public static void AddLog(Game g, string line)
        {
            g.Log.Add(line);
            if (g.Log.Count > LogMax) g.Log.RemoveRange(0, g.Log.Count - LogMax);
        }

        // ── 亂數：mulberry32，狀態存在 g.Rng（和網頁版同一套演算法） ──
        public static double Rand(Game g)
        {
            unchecked
            {
                g.Rng = g.Rng + 0x6d2b79f5;
                int t = g.Rng;
                t = (t ^ (int)((uint)t >> 15)) * (t | 1);
                t ^= t + (t ^ (int)((uint)t >> 7)) * (t | 61);
                return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
            }
        }
        public static int RandInt(Game g, int lo, int hi) => lo + (int)Math.Floor(Rand(g) * (hi - lo + 1));
        public static T Pick<T>(Game g, IList<T> arr) => arr[(int)Math.Floor(Rand(g) * arr.Count)];

        // ── 冒險者數值 ──
        public static int MaxHp(Adventurer a) => MaxHp(a.Cls, a.Lv) + M.Round(a.Gears().Sum(x => x.Hp) + a.SkillSum("hp"));
        public static int MaxHp(string cls, int lv)
        {
            var c = Data.Classes[cls];
            return M.Round(c.Hp + c.GHp * (lv - 1));
        }
        public static int Atk(Adventurer a)
        {
            var c = Data.Classes[a.Cls];
            return M.Round(c.Atk + c.GAtk * (a.Lv - 1) + Math.Max(Data.WeaponAtk * a.Weapon, a.WeaponGear?.Atk ?? 0) + (a.Trinket?.Atk ?? 0) + (a.ArmorGear?.Atk ?? 0) + a.SkillSum("atk"));
        }
        public static int Def(Adventurer a)
        {
            var c = Data.Classes[a.Cls];
            return M.Round(c.Def + c.GDef * (a.Lv - 1) + Math.Max(Data.ArmorDef * a.Armor, a.ArmorGear?.Def ?? 0) + (a.Trinket?.Def ?? 0) + (a.WeaponGear?.Def ?? 0) + a.SkillSum("def"));
        }
        /// <summary>魔力：法師的法術傷害、牧師的治療量看這個（其他職業目前沒有作用）</summary>
        public static int Mag(Adventurer a)
        {
            var c = Data.Classes[a.Cls];
            return M.Round(c.Mag + c.GMag * (a.Lv - 1) + a.Gears().Sum(x => x.Mag) + a.SkillSum("mag"));
        }
        /// <summary>出手的威力：法師用魔力，其他職業用攻擊</summary>
        public static int Offense(Adventurer a) => a.Cls == Data.Mage ? Mag(a) : Atk(a);
        /// <summary>粗略的戰力，給介面與機器人參考（牧師的魔力算一半）</summary>
        public static int Power(Adventurer a) => M.Round((MaxHp(a) / 4.0 + Offense(a) * 2 + Def(a) * 1.5 + (a.Cls == Data.Priest ? Mag(a) : 0)) * (a.Cls == Data.Master ? 1.1 : 1));

        /// <summary>加經驗並處理升級，回傳升了幾級</summary>
        public static int GainXp(Adventurer a, double xp)
        {
            if (a.Lv >= Data.MaxLevel) return 0;
            a.Xp += M.Round(xp);
            int ups = 0;
            while (a.Lv < Data.MaxLevel && a.Xp >= Data.XpToNext(a.Lv))
            {
                a.Xp -= Data.XpToNext(a.Lv);
                int before = MaxHp(a);
                a.Lv++;
                a.Hp += MaxHp(a) - before;
                ups++;
            }
            if (a.Lv >= Data.MaxLevel) a.Xp = 0;
            return ups;
        }

        public static Adventurer MakeAdventurer(Game g, string cls, int lv)
        {
            var used = new HashSet<string>(g.Members.Select(m => m.Name).Concat(g.Visitors.Select(v => v.Name)));
            var free = Data.Names.Where(n => !used.Contains(n)).ToList();
            string name = free.Count > 0 ? Pick(g, free) : Pick(g, Data.Names) + "二世";
            var a = new Adventurer { Id = g.NextId++, Name = name, Cls = cls, Lv = lv, Gold = (20 + 10 * lv) * Data.K, Joined = g.Day };
            a.Hp = MaxHp(a);
            // 高等級的冒險者自帶一點裝備
            a.Weapon = Math.Min(3, (lv - 1) / 4);
            a.Armor = Math.Min(3, (lv - 1) / 5);
            return a;
        }

        public static Visitor ToVisitor(Adventurer a, int until, int fee, string teamName = null) => new Visitor
        {
            Id = a.Id, Name = a.Name, Cls = a.Cls, Lv = a.Lv, Xp = a.Xp, Hp = a.Hp, Gold = a.Gold,
            Weapon = a.Weapon, Armor = a.Armor, Joined = a.Joined, Until = until, Fee = fee, TeamName = teamName,
        };

        public static Game NewGame(int seed, bool hard = false)
        {
            var g = new Game
            {
                Seed = seed,
                Rng = seed,
                Day = 1,
                Gold = StartGold,
                Hard = hard,
                LordFund = 16000,
                Today = new DayBook { Day = 1, GoldStart = StartGold },
                NextId = 1,
                NextUid = 2,
                // 公會在城鎮中央，門口對著大街（領主把一棟空置的舊倉庫借給公會）；領主宅邸在北邊
                Buildings = new List<Placed>
                {
                    new Placed { Uid = 1, Id = Data.Guild, X = 12, Y = 8, Lv = 1, Building = 0 },
                    new Placed { Uid = 2, Id = Data.Manor, X = 17, Y = 3, Lv = 1, Building = 0, Owner = Data.OwnerLord },
                },
                Roads = World.StartingRoads(),
                Trust = Town.StartTrust,
            };
            g.NextUid = 3;
            var lordA = new Adventurer { Id = MasterId, Name = "賽恩", Cls = Data.Master, Lv = 1, Joined = 1 };
            lordA.Hp = MaxHp(lordA);
            g.Members.Add(lordA);
            // 開局兩位：一位戰士（提歐）與一位隨機職業，組成第一支冒險團隊「破曉之刃」
            var kai = MakeAdventurer(g, Data.Warrior, 1);
            kai.Name = "提歐";
            g.Members.Add(kai);
            g.Members.Add(MakeAdventurer(g, Pick(g, Data.HireClasses.Where(c => c != Data.Warrior).ToList()), 1));
            var team = new Team { Id = g.NextId++, Name = "破曉之刃", Members = new List<int> { g.Members[1].Id, g.Members[2].Id } };
            g.Teams.Add(team);
            foreach (var m in g.Members.Skip(1)) m.Team = team.Id;
            foreach (var k in Data.MatList) g.BuyPrice[k] = Guild.DefaultPrice(k);
            Guild.RefreshCandidates(g);
            Hands.RefreshCands(g);
            Staff.RefreshScoutCands(g);
            Staff.RefreshSoldierCands(g);
            // 領主的第一件委託：清除哥布林
            var log = new List<string>();
            Quests.LordQuest(g, log);
            foreach (var line in log) AddLog(g, line);
            AddLog(g, "你在霜溪鎮成立了冒險者公會。公會裡只有兩位冒險者，先從哥布林洞窟開始吧。");
            return g;
        }

        // ── 查詢 ──
        public static IEnumerable<Placed> BuildingsOf(Game g, string id) => g.Buildings.Where(b => b.Id == id);

        /// <summary>公會（與領主）的建築中，已經可以使用的最高等級（蓋好的）；升級中的建築仍以原等級運作。商人的店不算</summary>
        public static int LevelOf(Game g, string id)
        {
            int best = 0;
            foreach (var b in BuildingsOf(g, id))
                if (!Core.Merchants.IsMerchant(b.Owner)) best = Math.Max(best, b.Building > 0 ? b.Lv - 1 : b.Lv);
            return best;
        }
        /// <summary>已經編進遠征隊的人（含還在集合中的）</summary>
        /// <summary>有任務在身的人：遠征隊員、商隊護衛</summary>
        public static HashSet<int> BusyIds(Game g) => new HashSet<int>(g.Expeditions.SelectMany(e => e.Party).Concat(Commerce.GuardIds(g)));
        /// <summary>已經離開城鎮的遠征隊員（集合中的人還在鎮上）</summary>
        public static HashSet<int> AwayIds(Game g) => new HashSet<int>(g.Expeditions.Where(e => e.Phase != Phase.Gather).SelectMany(e => e.Party).Concat(Commerce.GuardIds(g)));
        public static Adventurer Master(Game g) => g.Members.First(m => m.Id == MasterId);
        public static Adventurer Member(Game g, int id) => g.Members.FirstOrDefault(m => m.Id == id);
        public static bool MasterAvailable(Game g) => !BusyIds(g).Contains(MasterId) && g.MasterOutUntil < g.Day;
        public static Team TeamOf(Game g, int teamId) => g.Teams.FirstOrDefault(t => t.Id == teamId);
        /// <summary>公會成員（不含公會長）人數</summary>
        public static int HiredCount(Game g) => g.Members.Count(m => m.Id != MasterId && !m.Soldier);
        public static int Capacity(Game g) => Data.GuildCapacity(Math.Max(1, LevelOf(g, Data.Guild)));

        // ── 素材（袋子是「素材 → 數量」） ──
        public static int Get(Dictionary<string, int> bag, string k) => bag.TryGetValue(k, out var n) ? n : 0;
        public static bool Have(Game g, Dictionary<string, int> bag) => bag.All(kv => Get(g.Items, kv.Key) >= kv.Value);
        public static void Take(Game g, Dictionary<string, int> bag)
        {
            foreach (var kv in bag) g.Items[kv.Key] = Get(g.Items, kv.Key) - kv.Value;
        }
        public static void Give(Dictionary<string, int> target, Dictionary<string, int> bag)
        {
            foreach (var kv in bag) target[kv.Key] = Get(target, kv.Key) + kv.Value;
        }
        public static void Give(Dictionary<string, int> target, string k, int n) => target[k] = Get(target, k) + n;
    }
}
