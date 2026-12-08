// 《邊境公會》的靜態資料：職業、建築、地城、素材、配方、練怪區、名字。所有可調整的數值集中在這裡。
// 由網頁版 src/lord/game/data.ts 移植；ID 一律用字串（和網頁版、存檔、美術檔名一致）。
using System;
using System.Collections.Generic;

namespace BorderLord.Core
{
    /// <summary>JavaScript 的 Math.round（.5 一律進位），讓數值和網頁版一致</summary>
    public static class M
    {
        public static int Round(double x) => (int)Math.Floor(x + 0.5);
        public static int Floor(double x) => (int)Math.Floor(x);
        public static int Ceil(double x) => (int)Math.Ceiling(x);
        public static double Clamp(double x, double lo, double hi) => x < lo ? lo : x > hi ? hi : x;
    }

    public sealed class ClassInfo
    {
        public string Name, Icon, Desc;
        /// <summary>一級時的數值</summary>
        public double Hp, Atk, Def, Spd;
        /// <summary>每升一級增加的數值</summary>
        public double GHp, GAtk, GDef;
    }

    public sealed class BuildingInfo
    {
        public string Name, Icon;
        /// <summary>建造（一級）的價格；升到 L 級的價格為 base × L。Mats 是礦石</summary>
        public int Gold, Mats, Days;
        /// <summary>每級每天的維護費</summary>
        public int Upkeep;
        /// <summary>每局最多幾棟（民宅可以很多棟）</summary>
        public int Limit;
        /// <summary>需要領主多少信任度，申請才容易通過（升級每級再加 10）</summary>
        public int Trust;
        /// <summary>誰蓋、誰擁有：guild（玩家的公會）、lord（領主）、residents（當地居民）；外來商人的店另外記</summary>
        public string Owner = Data.OwnerGuild;
        /// <summary>形狀：'#' 是建築佔的格子，'D' 是門口（必須在建築外、可以走）</summary>
        public string[] Shape;
        public Func<int, string> Desc;
    }

    public sealed class DungeonInfo
    {
        public string Name, Boss;
        /// <summary>建議等級，也決定魔物強度</summary>
        public int Rank, Floors;
        /// <summary>單程行軍要幾秒（一天是 24 秒）</summary>
        public double Travel;
        /// <summary>這裡的魔物會掉的素材</summary>
        public string[] Drops;
        public string[] Monsters;
    }

    public sealed class MonsterStats
    {
        public string Name;
        public double Hp, Atk, Def, Spd, Xp, Gold;
        public bool Boss;
    }

    public sealed class FieldInfo
    {
        public string Name, Icon;
        /// <summary>從城鎮哪一側的小路出去：east、north、west</summary>
        public string Exit;
        public int Fame;
        /// <summary>魔物強度：從 Min 開始，隨天數成長到 Max</summary>
        public int Min, Max;
        public string[] Drops;
    }

    public sealed class MatInfo
    {
        public string Name, Icon;
        /// <summary>給商人與委託參考的價值</summary>
        public int Value;
    }

    public sealed class Recipe
    {
        public string Name, Icon, Shop;
        /// <summary>需要的商店等級</summary>
        public int Lv;
        public Dictionary<string, int> Cost;
        /// <summary>做一次要幾秒（商店每升一級快 25%）</summary>
        public double Time;
    }

    public static class Data
    {
        /// <summary>
        /// 貨幣換算：舊版的 1 金幣 = 40 艾格爾。金額寫成「N * K」，方便之後整體調整。
        /// 物價基準：一個麵包 40 艾格爾（見 docs/系統設計-第二版.md 第六節）。
        /// </summary>
        public const int K = 40;

        // ── 職業 ──
        public const string Master = "master", Warrior = "warrior", Archer = "archer", Mage = "mage", Priest = "priest", Rogue = "rogue";

        public static readonly Dictionary<string, ClassInfo> Classes = new Dictionary<string, ClassInfo>
        {
            [Master] = new ClassInfo { Name = "公會長", Icon = "🎒", Hp = 70, Atk = 10, Def = 6, Spd = 5, GHp = 13, GAtk = 2.3, GDef = 1.5, Desc = "附近的隊友攻擊 +10%；倒下不會死，只會昏迷" },
            [Warrior] = new ClassInfo { Name = "戰士", Icon = "🛡️", Hp = 60, Atk = 9, Def = 6, Spd = 4, GHp = 12, GAtk = 2, GDef = 1.5, Desc = "血厚，敵人比較會盯上他" },
            [Archer] = new ClassInfo { Name = "弓手", Icon = "🏹", Hp = 40, Atk = 12, Def = 3, Spd = 7, GHp = 8, GAtk = 2.6, GDef = 0.8, Desc = "射程遠" },
            [Mage] = new ClassInfo { Name = "法師", Icon = "🔮", Hp = 32, Atk = 10, Def = 2, Spd = 5, GHp = 6, GAtk = 2.3, GDef = 0.6, Desc = "法術打中目標附近所有敵人（各 60%）" },
            [Priest] = new ClassInfo { Name = "牧師", Icon = "✨", Hp = 38, Atk = 6, Def = 3, Spd = 5, GHp = 7, GAtk = 1.2, GDef = 1, Desc = "治療隊友；有牧師站著時，倒下的人較不會死" },
            [Rogue] = new ClassInfo { Name = "盜賊", Icon = "🗡️", Hp = 42, Atk = 10, Def = 3, Spd = 9, GHp = 8, GAtk = 2.2, GDef = 0.9, Desc = "25% 閃避；同行時地城戰利品 +25%" },
        };

        public static readonly string[] HireClasses = { Warrior, Archer, Mage, Priest, Rogue };
        public const int MaxLevel = 30;

        /// <summary>從 lv 升到 lv+1 需要的經驗</summary>
        public static int XpToNext(int lv) => M.Round(15 * Math.Pow(lv, 1.6));

        // ── 裝備 ──
        public const int GearMax = 6;
        /// <summary>武器每級攻擊、防具每級防禦</summary>
        public const int WeaponAtk = 3, ArmorDef = 2;
        /// <summary>買第 n 級裝備（n 從 1 起算）的價格</summary>
        public static int GearPrice(int n) => (25 * n * n + 15) * K;
        /// <summary>商店等級 L 最多能賣到第 2L 級</summary>
        public static int GearCap(int shopLevel) => Math.Min(GearMax, shopLevel * 2);

        // ── 建築 ──
        public const string Guild = "guild", Manor = "manor", Tavern = "tavern", Inn = "inn", Weapon = "weapon", Armor = "armor", Apothecary = "apothecary", Training = "training", Temple = "temple", Tower = "tower", Well = "well", Park = "park", Depot = "depot", Treasury = "treasury", Civic = "civic", Farm = "farm", Ranch = "ranch", Store = "store", House = "house";
        public const int MaxBuildingLevel = 3;
        public const int PotionPrice = 12 * K;
        public static int GuildCapacity(int lv) => 3 + 2 * lv;
        public static int HouseTax(int lv) => 4 * lv;
        public const string OwnerGuild = "guild", OwnerLord = "lord", OwnerResidents = "residents";

        public static readonly Dictionary<string, BuildingInfo> Buildings = new Dictionary<string, BuildingInfo>
        {
            [Guild] = new BuildingInfo { Shape = new[] { "###", "###", "###", ".D." }, Name = "冒險者公會", Icon = "🏰", Gold = 300, Mats = 6, Days = 3, Upkeep = 0, Limit = 1, Trust = 0, Desc = l => $"冒險者上限 {GuildCapacity(l)} 人、工人上限 {1 + l} 人" },
            [Tavern] = new BuildingInfo { Shape = new[] { "##", "##", "D." }, Name = "酒館", Icon = "🍺", Gold = 120, Mats = 0, Days = 2, Upkeep = 2, Limit = 1, Trust = 15, Desc = l => $"來訪冒險者變多；冒險者每次進來喝酒花 {G.Money(2 * l * K)}" },
            [House] = new BuildingInfo { Shape = new[] { "#", "D" }, Name = "民宅", Icon = "🏠", Gold = 80, Mats = 0, Days = 1, Upkeep = 0, Limit = 12, Trust = 0, Owner = OwnerLord, Desc = l => $"領主的民宅，每天向領主繳稅 {G.Money(HouseTax(l))}" },
            [Manor] = new BuildingInfo { Shape = new[] { "###", "###", ".D." }, Name = "領主宅邸", Icon = "🏛️", Gold = 0, Mats = 0, Days = 0, Upkeep = 0, Limit = 1, Trust = 0, Owner = OwnerLord, Desc = l => "領主艾莉諾的住處；建設申請在這裡審核" },
            [Inn] = new BuildingInfo { Shape = new[] { "###", "###", ".D." }, Name = "旅店", Icon = "🛏️", Gold = 180, Mats = 0, Days = 2, Upkeep = 3, Limit = 1, Trust = 25, Desc = l => $"受傷的冒險者入住回血 {15 + 10 * l}%，每次付 {G.Money(3 * l * K)}" },
            [Weapon] = new BuildingInfo { Shape = new[] { "##", "##", ".D" }, Name = "武器店", Icon = "⚔️", Gold = 220, Mats = 2, Days = 2, Upkeep = 3, Limit = 1, Trust = 25, Desc = l => $"冒險者自掏腰包買武器，最高 +{GearCap(l)}" },
            [Armor] = new BuildingInfo { Shape = new[] { "##", "##", "D." }, Name = "防具店", Icon = "🥋", Gold = 220, Mats = 2, Days = 2, Upkeep = 3, Limit = 1, Trust = 25, Desc = l => $"冒險者自掏腰包買防具，最高 +{GearCap(l)}" },
            [Apothecary] = new BuildingInfo { Shape = new[] { "#", "#", "D" }, Name = "藥鋪", Icon = "⚗️", Gold = 160, Mats = 1, Days = 2, Upkeep = 2, Limit = 1, Trust = 35, Desc = l => $"出征時每人自動買 {l} 瓶藥水（每瓶 {G.Money(PotionPrice)}）" },
            [Training] = new BuildingInfo { Shape = new[] { "###", "##.", "D.." }, Name = "訓練場", Icon = "🎯", Gold = 150, Mats = 4, Days = 3, Upkeep = 0, Limit = 1, Trust = 0, Owner = OwnerLord, Desc = l => $"城防軍的訓練場。守兵隊長認可之後，冒險者可以付費進來訓練（每次 {4 * l} 點經驗）" },
            [Temple] = new BuildingInfo { Shape = new[] { ".#.", "###", "###", ".D." }, Name = "神殿", Icon = "⛪", Gold = 380, Mats = 8, Days = 4, Upkeep = 5, Limit = 1, Trust = 60, Desc = l => $"鎮上回血 +{10 * l}%／天；地城中倒下的人死亡率 −{7 * l}%" },
            // ── 領主的城鎮建設（領主用建設資金蓋，玩家可以捐款、提案） ──
            [Tower] = new BuildingInfo { Shape = new[] { "#", "D" }, Name = "城防塔樓", Icon = "🗼", Gold = 150, Days = 3, Limit = 3, Owner = OwnerLord, Desc = l => "突襲時守兵的戰力 +30%（每座）" },
            [Well] = new BuildingInfo { Shape = new[] { "#", "D" }, Name = "水井", Icon = "⛲", Gold = 60, Days = 1, Limit = 2, Owner = OwnerLord, Desc = l => "居民生活方便：繁榮度 +5、居民消費 +10%（每座）" },
            [Park] = new BuildingInfo { Shape = new[] { "##", "##", "D." }, Name = "公園", Icon = "🌳", Gold = 120, Days = 2, Limit = 1, Owner = OwnerLord, Desc = l => "繁榮度 +8、冒險者來訪 +5%" },
            [Depot] = new BuildingInfo { Shape = new[] { "##", "##", "D." }, Name = "公共倉庫", Icon = "📦", Gold = 140, Days = 2, Limit = 1, Owner = OwnerLord, Desc = l => "鎮上的物資集中保管：突襲時魔物搶走的錢減半" },
            [Treasury] = new BuildingInfo { Shape = new[] { "##", "##", ".D" }, Name = "財務所", Icon = "🏦", Gold = 200, Days = 3, Limit = 1, Owner = OwnerLord, Desc = l => "收稅更有效率：領主的建設資金 +20%" },
            [Civic] = new BuildingInfo { Shape = new[] { "##", "##", "D." }, Name = "民務所", Icon = "📜", Gold = 180, Days = 3, Limit = 1, Owner = OwnerLord, Desc = l => "治安變好：居民消費 +10%、小偷與鬧事的事件變少" },
            // ── 當地居民（依人口自己蓋） ──
            [Farm] = new BuildingInfo { Shape = new[] { "###", "###", "D.." }, Name = "農地", Icon = "🌾", Gold = 0, Days = 2, Limit = 4, Owner = OwnerResidents, Desc = l => "居民的農地：供應鎮上的糧食（酒館、旅店的生意與居民消費都會變好）" },
            [Ranch] = new BuildingInfo { Shape = new[] { "###", "###", "D.." }, Name = "畜牧場", Icon = "🐑", Gold = 0, Days = 2, Limit = 3, Owner = OwnerResidents, Desc = l => "居民的畜牧場：供應糧食，每天把獸皮賣給公會的櫃台（照公會的收購價）" },
            [Store] = new BuildingInfo { Shape = new[] { "##", "D." }, Name = "雜貨店", Icon = "🧺", Gold = 0, Days = 2, Limit = 2, Owner = OwnerResidents, Desc = l => "居民開的雜貨店：繁榮度 +4，但會分走一部分居民的消費" },
        };

        /// <summary>領主的城鎮建設與居民的建築</summary>
        public static readonly string[] LordProjects = { Training, Well, Tower, Civic, Park, Depot, Treasury };
        public static readonly string[] ResidentBuildings = { Farm, Ranch, Store };

        /// <summary>建築清單（順序和網頁版相同）</summary>
        public static readonly string[] BuildingList = { Guild, Tavern, House, Inn, Weapon, Armor, Apothecary, Training, Temple, Manor, Tower, Well, Park, Depot, Treasury, Civic, Farm, Ranch, Store };
        /// <summary>公會可以申請興建的建築（民宅與宅邸由領主興建）</summary>
        public static readonly string[] GuildBuildList = { Tavern, Inn, Weapon, Armor, Apothecary, Temple };

        public static bool IsGuildBuilding(string id) => Buildings[id].Owner == OwnerGuild;

        /// <summary>申請蓋到 lv 級時，領主希望的信任度</summary>
        public static int TrustFor(string id, int lv) => Buildings[id].Trust + 10 * (lv - 1);

        public struct Cost
        {
            public int Gold, Mats, Days;
        }

        /// <summary>升到 lv 級需要的費用</summary>
        public static Cost BuildCost(string id, int lv)
        {
            var b = Buildings[id];
            return new Cost { Gold = b.Gold * lv * K, Mats = b.Mats * lv, Days = b.Days + (lv - 1) };
        }

        // ── 地城 ──
        public static readonly DungeonInfo[] Dungeons =
        {
            new DungeonInfo { Name = "哥布林洞窟", Rank = 1, Floors = 3, Travel = 8, Drops = new[] { Ore, Ore, Hide }, Monsters = new[] { "哥布林", "洞穴蝙蝠", "大老鼠" }, Boss = "哥布林頭目" },
            new DungeonInfo { Name = "迷霧森林", Rank = 3, Floors = 4, Travel = 12, Drops = new[] { Hide, Herb, Ore }, Monsters = new[] { "野狼", "毒蘑菇人", "森林盜匪" }, Boss = "霧中巨熊" },
            new DungeonInfo { Name = "廢棄礦坑", Rank = 6, Floors = 4, Travel = 16, Drops = new[] { Ore, Ore, Bone }, Monsters = new[] { "礦坑蜘蛛", "石像鬼", "狗頭人" }, Boss = "鐵甲蜈蚣" },
            new DungeonInfo { Name = "亡者墓穴", Rank = 9, Floors = 5, Travel = 20, Drops = new[] { Bone, Herb, Ore }, Monsters = new[] { "骷髏兵", "食屍鬼", "怨靈" }, Boss = "墓穴巫妖" },
            new DungeonInfo { Name = "飛龍斷崖", Rank = 12, Floors = 5, Travel = 26, Drops = new[] { Hide, Ore, Crystal }, Monsters = new[] { "鷹身女妖", "幼龍", "岩石巨人" }, Boss = "赤鱗飛龍" },
            new DungeonInfo { Name = "深淵之門", Rank = 15, Floors = 6, Travel = 32, Drops = new[] { Crystal, Bone, Ore, Hide }, Monsters = new[] { "深淵惡魔", "影之騎士", "虛空觸手" }, Boss = "深淵之主" },
            // 主線完成後才會出現、可以反覆挑戰的高難度地城
            new DungeonInfo { Name = "深淵裂隙", Rank = 18, Floors = 6, Travel = 34, Drops = new[] { Crystal, Crystal, Bone, Ore }, Monsters = new[] { "深淵惡魔", "影之騎士", "虛空觸手" }, Boss = "深淵之主" },
        };

        public static MonsterStats Monster(int rank, string name, bool boss)
        {
            var m = new MonsterStats
            {
                Name = name,
                // 前期溫和、後期加速變強（二次項）
                Hp = 14 + 9 * rank + 0.3 * rank * rank,
                Atk = 4 + 2.2 * rank + 0.05 * rank * rank,
                Def = 1 + 1.2 * rank,
                Spd = 5,
                Xp = 4 + 2 * rank,
                Gold = (5 + 3 * rank) * K * 2 / 5, // 魔物掉的錢壓低：冒險者的錢是商店收入的源頭
                Boss = boss,
            };
            if (boss)
            {
                m.Hp *= 4.5;
                m.Atk *= 1.5;
                m.Def *= 1.3;
                m.Spd = 6;
                m.Xp *= 6;
                m.Gold *= 8;
            }
            return m;
        }

        /// <summary>第一次攻破地城得到的聲望</summary>
        public static int FirstClearFame(int dungeon) => 15 * (dungeon + 1);
        /// <summary>主線最後的地城（深淵之門）與主線後的深淵裂隙</summary>
        public const int AbyssIndex = 5, RiftIndex = 6;

        // ── 一局的長度：一年四季，每季 30 天 ──
        public const int DaysPerSeason = 30;
        public static readonly string[] Seasons = { "春", "夏", "秋", "冬" };
        public static int YearDays => DaysPerSeason * Seasons.Length;

        public static string DateLabel(int day)
        {
            int year = (day - 1) / YearDays + 1;
            int s = ((day - 1) % YearDays) / DaysPerSeason;
            int d = ((day - 1) % DaysPerSeason) + 1;
            return (year > 1 ? $"第 {year} 年 " : "") + $"{Seasons[s]}季 第 {d} 天";
        }

        /// <summary>每格道路的價格</summary>
        public const int RoadCost = 2 * K;

        // ── 城外的練怪區 ──
        public const string Meadow = "meadow", Forest = "forest", Wastes = "wastes";
        public static readonly Dictionary<string, FieldInfo> Fields = new Dictionary<string, FieldInfo>
        {
            [Meadow] = new FieldInfo { Name = "東邊草原", Icon = "🌾", Exit = "east", Fame = 0, Min = 1, Max = 4, Drops = new[] { Herb, Hide, Ore } },
            [Forest] = new FieldInfo { Name = "北方森林", Icon = "🌲", Exit = "north", Fame = 40, Min = 4, Max = 8, Drops = new[] { Herb, Hide, Ore, Bone } },
            [Wastes] = new FieldInfo { Name = "西側荒地", Icon = "🪨", Exit = "west", Fame = 120, Min = 8, Max = 13, Drops = new[] { Ore, Bone, Crystal, Hide } },
        };
        public static readonly string[] FieldList = { Meadow, Forest, Wastes };
        public static int FieldRank(string f, int day)
        {
            var i = Fields[f];
            return Math.Min(i.Max, i.Min + (day - 1) / 15);
        }

        public static readonly string[] Names =
        {
            "亞倫", "貝拉", "卡爾", "黛娜", "艾德", "菲歐娜", "葛雷", "海倫", "伊凡", "茱莉",
            "凱爾", "莉娜", "馬可", "妮娜", "奧斯卡", "佩拉", "昆恩", "羅莎", "塞拉斯", "泰莎",
            "烏爾", "薇拉", "威爾", "珊卓", "雷恩", "艾莉絲", "布蘭", "柯拉", "德瑞克", "伊芙",
            "加文", "海莉", "洛克", "米拉", "諾亞", "歐菲", "派克", "瑞秋", "席恩", "提雅",
        };

        // ── 素材 ──
        public const string Ore = "ore", Hide = "hide", Herb = "herb", Bone = "bone", Crystal = "crystal";
        public static readonly string[] MatList = { Ore, Hide, Herb, Bone, Crystal };
        public static readonly Dictionary<string, MatInfo> Mats = new Dictionary<string, MatInfo>
        {
            [Ore] = new MatInfo { Name = "礦石", Icon = "🪨", Value = 12 * K },
            [Hide] = new MatInfo { Name = "獸皮", Icon = "🐾", Value = 10 * K },
            [Herb] = new MatInfo { Name = "藥草", Icon = "🌿", Value = 8 * K },
            [Bone] = new MatInfo { Name = "骨頭", Icon = "🦴", Value = 16 * K },
            [Crystal] = new MatInfo { Name = "魔晶", Icon = "💎", Value = 45 * K },
        };

        // ── 生產：商店用素材做出商品，冒險者只能買有庫存的 ──
        public static readonly string[] ShopList = { Weapon, Armor, Apothecary };
        public const string Potion = "potion";
        public static readonly string[] ItemList = { "weapon1", "weapon2", "weapon3", "armor1", "armor2", "armor3", Potion };
        public static readonly Dictionary<string, Recipe> Recipes = new Dictionary<string, Recipe>
        {
            ["weapon1"] = new Recipe { Name = "鐵製武器", Icon = "🗡️", Shop = Weapon, Lv = 1, Cost = new Dictionary<string, int> { [Ore] = 2 }, Time = 8 },
            ["weapon2"] = new Recipe { Name = "精鋼武器", Icon = "⚔️", Shop = Weapon, Lv = 2, Cost = new Dictionary<string, int> { [Ore] = 3, [Bone] = 1 }, Time = 14 },
            ["weapon3"] = new Recipe { Name = "魔晶武器", Icon = "🔱", Shop = Weapon, Lv = 3, Cost = new Dictionary<string, int> { [Ore] = 4, [Crystal] = 1 }, Time = 20 },
            ["armor1"] = new Recipe { Name = "皮甲", Icon = "🦺", Shop = Armor, Lv = 1, Cost = new Dictionary<string, int> { [Hide] = 2 }, Time = 8 },
            ["armor2"] = new Recipe { Name = "鎖子甲", Icon = "🛡️", Shop = Armor, Lv = 2, Cost = new Dictionary<string, int> { [Hide] = 2, [Bone] = 1 }, Time = 14 },
            ["armor3"] = new Recipe { Name = "魔紋鎧", Icon = "🥋", Shop = Armor, Lv = 3, Cost = new Dictionary<string, int> { [Hide] = 2, [Crystal] = 1 }, Time = 20 },
            [Potion] = new Recipe { Name = "藥水", Icon = "🧪", Shop = Apothecary, Lv = 1, Cost = new Dictionary<string, int> { [Herb] = 1 }, Time = 5 },
        };
        /// <summary>裝備 +n 用的是第幾階商品（+1、+2 是第 1 階）</summary>
        public static int GearTier(int n) => Math.Min(3, (n + 1) / 2);
        /// <summary>kind 是 weapon 或 armor</summary>
        public static string GearItem(string kind, int n) => kind + GearTier(n);
        /// <summary>每種商品最多囤多少（依商店等級）</summary>
        public static int StockCap(string item, int shopLv) => item == Potion ? 4 + 4 * shopLv : 2 + shopLv;
        /// <summary>藥鋪等級越高，一次做越多瓶</summary>
        public static int CraftYield(string item, int shopLv) => item == Potion ? shopLv : 1;

        /// <summary>魔物的英文代號：美術圖的檔名用這個（見 docs/lord-art.md）</summary>
        public static readonly Dictionary<string, string> MonsterSlug = new Dictionary<string, string>
        {
            ["哥布林"] = "goblin", ["洞穴蝙蝠"] = "bat", ["大老鼠"] = "rat", ["哥布林頭目"] = "goblin_chief",
            ["野狼"] = "wolf", ["毒蘑菇人"] = "mushroom", ["森林盜匪"] = "bandit", ["霧中巨熊"] = "mist_bear",
            ["礦坑蜘蛛"] = "spider", ["石像鬼"] = "gargoyle", ["狗頭人"] = "kobold", ["鐵甲蜈蚣"] = "iron_centipede",
            ["骷髏兵"] = "skeleton", ["食屍鬼"] = "ghoul", ["怨靈"] = "wraith", ["墓穴巫妖"] = "lich",
            ["鷹身女妖"] = "harpy", ["幼龍"] = "drake", ["岩石巨人"] = "rock_golem", ["赤鱗飛龍"] = "red_wyvern",
            ["深淵惡魔"] = "demon", ["影之騎士"] = "shadow_knight", ["虛空觸手"] = "void_tentacle", ["深淵之主"] = "abyss_lord",
        };
    }
}
