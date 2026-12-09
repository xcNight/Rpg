// 核心邏輯的單元測試（NUnit）。在 Unity 的 Test Runner 裡可以跑，也可以在 tools/CoreTests 用 dotnet test 跑。
// 內容對應網頁版的 lord.test.ts、sim.test.ts、economy.test.ts。
using System;
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using NUnit.Framework;

namespace BorderLord.Tests
{
    static class T
    {
        public static void SkipDays(Game g, int n)
        {
            for (int i = 0; i < n; i++) Day.EndDay(g);
        }
        public static Tile Spot(Game g, string id) => Bot.FindSpot(g, id).Value;
        public static Placed GuildOf(Game g) => g.Buildings.First(b => b.Id == Data.Guild);
        /// <summary>測試裡的時間以「一天 24 單位」計（舊的一天 24 秒）；實際跑的秒數依現在一天的長度換算</summary>
        public static double Scale => Sim.DaySeconds / 24;
        public static Live Run(Game g, double units, Live live = null)
        {
            live = live ?? Sim.MakeLive(g);
            int n = (int)Math.Round(units * Scale / Sim.FastStep);
            for (int i = 0; i < n; i++) Sim.Tick(g, live, Sim.FastStep);
            return live;
        }
        public static bool Until(Game g, Live live, Func<bool> cond, double limit = 600)
        {
            for (double t = 0; t < limit * Scale && !cond(); t += Sim.FastStep) Sim.Tick(g, live, Sim.FastStep);
            return cond();
        }
        public static void Strong(Game g, int xp = 3000)
        {
            foreach (var m in g.Members)
            {
                G.GainXp(m, xp);
                m.Hp = G.MaxHp(m);
                m.Weapon = 3;
                m.Armor = 3;
            }
        }
        /// <summary>直接蓋好一間建築</summary>
        public static Placed Shop(Game g, string id, int lv = 1)
        {
            g.Fame = 200;
            g.Gold += 5000;
            var items = new Dictionary<string, int>(g.Items);
            g.Items[Data.Ore] = 100;
            var s = Spot(g, id);
            var b = Actions.Build(g, id, s.X, s.Y);
            g.Items = items;
            b.Building = 0;
            b.Lv = lv;
            return b;
        }
    }

    public class 數值與亂數
    {
        [Test]
        public void 亂數和網頁版一致()
        {
            var g = new Game { Rng = 42 };
            Assert.That(G.Rand(g), Is.EqualTo(0.60110375192016363).Within(1e-15));
            Assert.That(G.Rand(g), Is.EqualTo(0.44829055899754167).Within(1e-15));
            Assert.That(G.Rand(g), Is.EqualTo(0.85246579349040985).Within(1e-15));
            var h = new Game { Rng = -123456789 };
            Assert.That(G.Rand(h), Is.EqualTo(0.93357118917629123).Within(1e-15));
        }

        [Test]
        public void 四捨五入和網頁版一致()
        {
            Assert.That(M.Round(2.5), Is.EqualTo(3));
            Assert.That(M.Round(-2.5), Is.EqualTo(-2));
            Assert.That(Data.XpToNext(7), Is.EqualTo(546)); // 第二版升級變難（22 × 7^1.65）
        }

        [Test]
        public void 一次可以升好幾級_血量上限跟著提高()
        {
            var g = G.NewGame(1);
            var a = g.Members[1];
            Assert.That(G.GainXp(a, Data.XpToNext(1) + Data.XpToNext(2) + 1), Is.EqualTo(2));
            Assert.That(a.Lv, Is.EqualTo(3));
            Assert.That(a.Hp, Is.EqualTo(G.MaxHp(a)));
        }
    }

    public class 開局與建造
    {
        [Test]
        public void 有領主_兩位冒險者_公會與十字大街()
        {
            var g = G.NewGame(1);
            Assert.That(g.Members.Count, Is.EqualTo(3));
            Assert.That(g.Members[0].Id, Is.EqualTo(G.MasterId));
            Assert.That(g.Buildings.Select(b => b.Id), Is.EqualTo(new[] { Data.Guild, Data.Manor }));
            Assert.That(g.Buildings[1].Owner, Is.EqualTo(Data.OwnerLord));
            Assert.That(g.Trust, Is.EqualTo(Town.StartTrust));
            Assert.That(G.Capacity(g), Is.EqualTo(Data.GuildCapacity(1)));
            var d = World.DoorOf(T.GuildOf(g));
            Assert.That(g.Roads, Does.Contain(World.TileIndex(d.X, d.Y)));
        }

        [Test]
        public void 同一個種子產生同一局() => Assert.That(Save.Serialize(G.NewGame(42)), Is.EqualTo(Save.Serialize(G.NewGame(42))));

        [Test]
        public void 扣錢_施工數天後才生效()
        {
            var g = G.NewGame(1);
            var s = T.Spot(g, Data.Tavern);
            Assert.That(Actions.Build(g, Data.Tavern, s.X, s.Y), Is.Not.Null);
            Assert.That(g.Gold, Is.EqualTo(G.StartGold - Data.BuildCost(Data.Tavern, 1).Gold));
            Assert.That(G.LevelOf(g, Data.Tavern), Is.EqualTo(0));
            T.SkipDays(g, Data.BuildCost(Data.Tavern, 1).Days);
            Assert.That(G.LevelOf(g, Data.Tavern), Is.EqualTo(1));
        }

        [Test]
        public void 不能重疊_不能出界_不能擋住門口()
        {
            var g = G.NewGame(1);
            var gd = T.GuildOf(g);
            Assert.That(Actions.WhyNotBuild(g, Data.House, gd.X, gd.Y), Is.EqualTo("和其他建築重疊"));
            Assert.That(Actions.WhyNotBuild(g, Data.House, World.X1 + 1, World.Y0), Is.EqualTo("超出城鎮範圍"));
            var door = World.DoorOf(gd);
            Assert.That(Actions.WhyNotBuild(g, Data.House, door.X, door.Y), Is.EqualTo("會擋住其他建築的門口"));
        }

        [Test]
        public void 地圖擴建_城鎮長大才擴建_只有電腦版()
        {
            var g = G.NewGame(1);
            g.Gold = 99999 * Data.K;
            var log = new List<string>();
            // 手機版（BigMap 是 false）不擴建
            g.Stage = 2;
            Growth.Expand(g, log);
            Assert.That(g.Expand, Is.EqualTo(0));
            Assert.That(Actions.WhyNotBuild(g, Data.House, World.X1 + 1, World.Y0), Is.EqualTo("超出城鎮範圍"));
            // 電腦版：鎮擴建一次、城擴建兩次
            g.BigMap = true;
            g.Stage = 1;
            Growth.Expand(g, log);
            Assert.That(g.Expand, Is.EqualTo(1));
            g.Stage = 2;
            Growth.Expand(g, log);
            Assert.That(g.Expand, Is.EqualTo(2));
            Assert.That(log.Count, Is.EqualTo(2));
            var (x0, y0, x1, y1) = World.Bounds(g.Expand);
            Assert.That(x1 - x0 + 1, Is.EqualTo(24));
            Assert.That(y1 - y0 + 1, Is.EqualTo(20));
            // 新的範圍可以蓋、可以鋪路；還是不能超出新的城牆
            Assert.That(Actions.WhyNotBuild(g, Data.House, x0, y0), Is.Null);
            Assert.That(Actions.WhyNotRoad(g, x1, y1), Is.Null);
            Assert.That(Actions.WhyNotBuild(g, Data.House, x1 + 1, y0), Is.EqualTo("超出城鎮範圍"));
            // 出入城的小路有一段被圍進城裡，不能蓋在上面
            var west = World.Exits["west"].Path.First(t => World.InTown(t.X, t.Y, g.Expand));
            Assert.That(Actions.WhyNotBuild(g, Data.House, west.X, west.Y), Is.EqualTo("會擋住出入城的路"));
            // 蓋在新範圍的建築，存檔讀得回來；城外的人走得進來
            Actions.Build(g, Data.House, x0, y0);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Expand, Is.EqualTo(2));
            var grid = World.TownGrid(g.Buildings, g.Roads, g.Expand);
            var path = World.FindPath(grid, World.Exits["west"].Edge, World.DoorOf(T.GuildOf(g)));
            Assert.That(path, Is.Not.Empty);
            // 擴建後機器人照常玩幾天
            var live = Sim.MakeLive(g);
            for (int d = 0; d < 5; d++) Bot.PlayDay(g, live);
            Assert.That(g.Over, Is.Null);
        }

        [Test]
        public void 不同建築有不同形狀()
        {
            Assert.That(World.PlacedCells(Data.House, 0, 0).cells.Count, Is.EqualTo(1));
            Assert.That(World.PlacedCells(Data.Inn, 0, 0).cells.Count, Is.EqualTo(6));
            Assert.That(World.PlacedCells(Data.Training, 0, 0).cells.Count, Is.EqualTo(5));
            Assert.That(World.PlacedCells(Data.Temple, 0, 0).cells.Count, Is.EqualTo(7));
        }

        [Test]
        public void 蓋在路上會把那幾格的路拆掉()
        {
            var g = G.NewGame(1);
            int before = g.Roads.Count;
            Assert.That(Actions.Build(g, Data.House, 7, 11), Is.Not.Null);
            Assert.That(g.Roads.Count, Is.EqualTo(before - 1));
        }

        [Test]
        public void 升級期間以原等級運作()
        {
            var g = G.NewGame(1);
            g.Gold = 5000 * Data.K;
            g.Items[Data.Ore] = 100;
            int uid = T.GuildOf(g).Uid;
            Actions.Upgrade(g, uid);
            Assert.That(Actions.WhyNotUpgrade(g, uid), Is.EqualTo("施工中"));
            Assert.That(G.Capacity(g), Is.EqualTo(Data.GuildCapacity(1)));
            T.SkipDays(g, Data.BuildCost(Data.Guild, 2).Days);
            Assert.That(G.Capacity(g), Is.EqualTo(Data.GuildCapacity(2)));
        }

        [Test]
        public void 民宅的稅歸領主_公會每天繳稅()
        {
            var g = G.NewGame(1);
            g.Members = new List<Adventurer> { g.Members[0] };
            var s = T.Spot(g, Data.House);
            Actions.Build(g, Data.House, s.X, s.Y);
            Assert.That(g.Buildings.Last().Owner, Is.EqualTo(Data.OwnerLord));
            Day.EndDay(g);
            int before = g.Gold;
            double trust = g.Trust;
            Day.EndDay(g);
            Assert.That(before - g.Gold, Is.EqualTo(Town.GuildTax(g, 0)));
            Assert.That(g.Trust, Is.GreaterThan(trust));
        }

        [Test]
        public void 鋪路要錢_拆路不退費()
        {
            var g = G.NewGame(1);
            Assert.That(Actions.ToggleRoad(g, 7, 15), Is.True);
            Assert.That(g.Gold, Is.EqualTo(G.StartGold - Data.RoadCost));
            Assert.That(Actions.ToggleRoad(g, 7, 15), Is.False);
            Assert.That(g.Gold, Is.EqualTo(G.StartGold - Data.RoadCost));
            Assert.That(Actions.WhyNotRoad(g, 0, 0), Is.EqualTo("只能鋪在城鎮裡"));
        }
    }

    public class 公會與領主
    {
        [Test]
        public void 登記收登記費_編進團隊_公會滿了不能登記()
        {
            var g = G.NewGame(1);
            var v = G.ToVisitor(G.MakeAdventurer(g, Data.Mage, 3), g.Day + 2, 20);
            g.Visitors.Add(v);
            Guild.Register(g, v.Id);
            var m = g.Members.Single(x => x.Id == v.Id);
            Assert.That(g.Gold, Is.EqualTo(G.StartGold + 20));
            Assert.That(m.Team, Is.Not.EqualTo(0));
            Assert.That(G.TeamOf(g, m.Team).Members, Does.Contain(m.Id));
            while (G.HiredCount(g) < G.Capacity(g)) g.Members.Add(G.MakeAdventurer(g, Data.Rogue, 1));
            var v2 = G.ToVisitor(G.MakeAdventurer(g, Data.Mage, 1), g.Day + 2, 10);
            g.Visitors.Add(v2);
            Assert.That(Guild.WhyNotRegister(g, v2.Id), Does.Contain("公會已滿"));
        }

        [Test]
        public void 冒險者沒有薪水_工人有薪水_付不出可能會走()
        {
            var g = G.NewGame(1);
            var a = g.Members[1];
            int before = a.Gold;
            Day.EndDay(g);
            Assert.That(a.Gold, Is.EqualTo(before));
            int left = 0;
            for (int s = 1; s <= 30; s++)
            {
                var h = G.NewGame(s);
                h.Gold = 1000 * Data.K;
                Guild.Hire(h, h.WorkerCands[0].Id);
                h.Gold = 0;
                Day.EndDay(h);
                left += 1 - h.Workers.Count;
            }
            Assert.That(left, Is.GreaterThan(5));
        }

        [Test]
        public void 張貼招募一定有人來_督工讓施工快一天()
        {
            var g = G.NewGame(1);
            Actions.SetMasterAction(g, "recruit");
            Day.EndDay(g);
            Assert.That(g.Visitors.Count, Is.GreaterThanOrEqualTo(1));
            var h = G.NewGame(1);
            var s = T.Spot(h, Data.Tavern);
            Actions.Build(h, Data.Tavern, s.X, s.Y);
            Actions.SetMasterAction(h, "oversee");
            Day.EndDay(h);
            Assert.That(G.LevelOf(h, Data.Tavern), Is.EqualTo(1));
        }

        [Test]
        public void 一年後可以繼續玩_日期跨年()
        {
            var g = G.NewGame(1);
            g.Members = new List<Adventurer> { g.Members[0] };
            T.SkipDays(g, Data.YearDays);
            Assert.That(g.Over, Is.Null);
            Assert.That(Data.DateLabel(Data.YearDays + 1), Does.StartWith("第 2 年"));
        }
    }

    public class 即時模擬
    {
        [Test]
        public void 尋路會繞過建築_四個出口都走得到()
        {
            var g = G.NewGame(1);
            var grid = World.TownGrid(g.Buildings, g.Roads);
            var occ = World.Occupancy(g.Buildings);
            var gd = T.GuildOf(g);
            var path = World.FindPath(grid, new Tile(gd.X - 1, gd.Y), new Tile(gd.X + 3, gd.Y));
            Assert.That(path.Count, Is.GreaterThan(4));
            Assert.That(path.All(t => occ[World.TileIndex(t.X, t.Y)] == 0), Is.True);
            foreach (var e in World.Exits.Values) Assert.That(World.FindPath(grid, World.DoorOf(gd), e.Edge).Count, Is.GreaterThan(0));
        }

        [Test]
        public void 一天過完就自動結算()
        {
            var g = G.NewGame(1);
            var live = Sim.MakeLive(g);
            Sim.RunDay(g, live);
            Assert.That(g.Day, Is.EqualTo(2));
            Assert.That(g.Time, Is.EqualTo(0));
        }

        [Test]
        public void 同一個種子跑出同樣的結果()
        {
            var a = G.NewGame(3);
            var b = G.NewGame(3);
            T.Run(a, 24 * 3);
            T.Run(b, 24 * 3);
            Assert.That(Save.Serialize(a), Is.EqualTo(Save.Serialize(b)));
        }

        [Test]
        public void 有酒館時冒險者會進去花錢()
        {
            var g = G.NewGame(2);
            foreach (var m in g.Members) m.Gold = 500 * Data.K;
            T.Shop(g, Data.Tavern);
            var live = Sim.MakeLive(g);
            int shop = 0;
            for (int d = 0; d < 3; d++)
            {
                T.Run(g, (Sim.DaySeconds - 0.5) / T.Scale, live);
                shop += g.Ledger.Shop;
                T.Run(g, 0.5, live);
            }
            Assert.That(shop, Is.GreaterThan(0));
        }

        [Test]
        public void 冒險者到草原打怪_但不會在城外死掉()
        {
            var g = G.NewGame(4);
            T.Strong(g, 300);
            var live = Sim.MakeLive(g);
            Assert.That(T.Until(g, live, () => live.Units.Any(u => u.Scene == Sim.FieldScene(Data.Meadow)), 120), Is.True);
            for (int d = 0; d < 6; d++) Sim.RunDay(g, live);
            Assert.That(g.Stats.Kills, Is.GreaterThan(3));
            Assert.That(g.Dead, Is.Empty);
            Assert.That(g.Members.All(m => m.Hp >= 1), Is.True);
        }

        [Test]
        public void 遠征_集合出發_逐層戰鬥_回來()
        {
            var g = G.NewGame(1);
            T.Strong(g);
            var live = Sim.MakeLive(g);
            var ids = g.Members.Select(m => m.Id).ToList();
            var e = Actions.Send(g, 0, ids, true);
            Assert.That(e.Phase, Is.EqualTo(Phase.Gather));
            Assert.That(T.Until(g, live, () => e.Phase == Phase.Depart, 60), Is.True);
            Assert.That(T.Until(g, live, () => e.Phase == Phase.Out, 90), Is.True);
            Assert.That(live.Units.Any(u => ids.Contains(u.Id)), Is.False);
            Assert.That(T.Until(g, live, () => e.Phase == Phase.Fight, Data.Dungeons[0].Travel + 1), Is.True);
            Assert.That(live.Units.Count(u => u.Scene == Sim.DungeonScene(e)), Is.EqualTo(3));
            Assert.That(T.Until(g, live, () => g.Expeditions.Count == 0, 400), Is.True);
            Assert.That(e.Result, Is.EqualTo("cleared"));
            Assert.That(g.Cleared, Is.EqualTo(1));
            Assert.That(g.Reports.Count, Is.EqualTo(1));
            Assert.That(g.Reports[0].Lines.Any(l => l.StartsWith("── 第 3 層")), Is.True);
            T.Run(g, 0.2 / T.Scale, live);
            var lordUnit = live.Units.First(u => u.Id == G.MasterId);
            Assert.That(lordUnit.Scene, Is.EqualTo(Sim.Town));
            Assert.That(lordUnit.Y, Is.GreaterThan((World.Exits["gate"].Edge.Y - 3) * World.TileSize));
        }

        [Test]
        public void 太弱的隊伍會有人陣亡_但領主不會死()
        {
            int deaths = 0;
            for (int s = 0; s < 8 && deaths == 0; s++)
            {
                var g = G.NewGame(100 + s);
                g.Cleared = 2;
                g.Discovered = 3;
                var live = Sim.MakeLive(g);
                Actions.Send(g, 2, g.Members.Select(m => m.Id).ToList(), true);
                T.Until(g, live, () => g.Expeditions.Count == 0, 600);
                deaths = g.Dead.Count;
                Assert.That(g.Members.Any(m => m.Id == G.MasterId), Is.True);
            }
            Assert.That(deaths, Is.GreaterThan(0));
        }

        /// <summary>暫時把目錄裡的書換成三本測試用的書（劍術入門 → 進階、鍛造入門），跑完還原</summary>
        internal static void WithBooks(Action run)
        {
            var text = System.IO.File.ReadAllText(讀入物件目錄.DataPath);
            var d = ItemData.Parse(text);
            d.Items.RemoveAll(i => i.Kind == "book"); // 只留測試書，結果才固定
            d.Items.Add(new ItemDef { Id = "t_sword1", Name = "劍術基礎", Kind = "book", Price = 2400, Teaches = "power_strike", Tier = 1, ReadCost = 100, SkillCap = 3, BookXp = 20, Found = new List<string> { "merchant", "dungeon:0", "event" } });
            d.Items.Add(new ItemDef { Id = "t_sword2", Name = "劍術進階", Kind = "book", Price = 7200, Teaches = "power_strike", Tier = 2, ReadCost = 180, SkillCap = 5, BookXp = 35, Prereq = "t_sword1", Found = new List<string> { "bookstore" } });
            d.Items.Add(new ItemDef { Id = "t_smith1", Name = "鍛造入門", Kind = "book", Price = 2400, Teaches = "smithing", Tier = 1, ReadCost = 100, SkillCap = 3, BookXp = 20, Found = new List<string> { "library" } });
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(d, new Newtonsoft.Json.JsonSerializerSettings
            {
                ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver { NamingStrategy = new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy() },
            });
            Catalog.Load(json);
            try { run(); }
            finally { Catalog.Load(text); }
        }

        [Test]
        public void 讀書_進度讀完才學會_重讀遞減_有上限() => WithBooks(() =>
        {
            var g = G.NewGame(1);
            var a = G.MakeAdventurer(g, Data.Warrior, 3);
            var b1 = Catalog.Item("t_sword1");
            var b2 = Catalog.Item("t_sword2");
            int atk = G.Atk(a);
            Assert.That(Reading.WhyNotAssign(g, a.Study, b1.Id, true), Does.Contain("書架"));
            G.Give(g.Shelf, b1.Id, 1);
            G.Give(g.Shelf, b2.Id, 1);
            Assert.That(Reading.WhyNotAssign(g, a.Study, b2.Id, true), Does.Contain("先讀完"));
            Assert.That(Reading.WhyNotAssign(g, a.Study, "t_smith1", true), Does.Contain("書架").Or.Contain("店裡"));
            Reading.Assign(g, a.Study, b1.Id, true);
            int reads = 0;
            while (!Reading.Finished(a.Study, b1)) { Reading.ReadOnce(g, a.Study, b1, a.Name); reads++; }
            Assert.That(reads, Is.InRange(3, 7), "100 進度、每次 15～35");
            Assert.That(a.Study.LevelOf("power_strike"), Is.GreaterThanOrEqualTo(1));
            Assert.That(G.Atk(a), Is.GreaterThan(atk), "學會重擊，攻擊變高");
            Assert.That(Reading.RereadXp(b1, 0), Is.EqualTo(20));
            Assert.That(Reading.RereadXp(b1, 1), Is.EqualTo(16));
            Assert.That(Reading.RereadXp(b1, 50), Is.EqualTo(4), "最少剩兩成");
            for (int i = 0; i < 200 && a.Study.Reading != null; i++) Reading.ReadOnce(g, a.Study, b1, a.Name);
            Assert.That(a.Study.LevelOf("power_strike"), Is.EqualTo(3), "入門書最多練到 3 級");
            Assert.That(a.Study.Reading, Is.Null, "到上限就不讀了");
            Assert.That(Reading.WhyNotRead(a.Study, b1, true), Does.Contain("教不了"));
            Assert.That(Reading.WhyNotRead(a.Study, b2, true), Is.Null, "可以讀進階的書了");
            // 存檔讀檔
            g.Members.Add(a);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Members.First(x => x.Id == a.Id).Study.LevelOf("power_strike"), Is.EqualTo(3));
            Assert.That(G.Get(back.Shelf, b1.Id), Is.EqualTo(1));
        });

        [Test]
        public void 讀書_店裡的人讀生產書_每天結帳讀一次_商人與事件帶書() => WithBooks(() =>
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Weapon);
            var h = new ShopHand { Id = 9100, Name = "測試工匠", Role = Hands.Craft, Shop = Data.Weapon, Skill = 1, SkillLv = 0, Wage = 10 };
            g.Hands.Add(h);
            G.Give(g.Shelf, "t_smith1", 1);
            Assert.That(Reading.WhyNotAssign(g, h.Study, "t_smith1", false), Is.Null);
            Assert.That(Reading.WhyNotAssign(g, h.Study, "t_sword1", false), Does.Contain("書架").Or.Contain("冒險者"));
            Reading.Assign(g, h.Study, "t_smith1", false);
            int day = g.Day;
            Day.EndDay(g);
            Assert.That(h.Study.Prog["t_smith1"], Is.InRange(Reading.ProgMin, Reading.ProgMax), "結帳時讀了一次");
            for (int i = 0; i < 10; i++) Day.EndDay(g);
            Assert.That(h.Study.LevelOf("smithing"), Is.GreaterThanOrEqualTo(1));
            Assert.That(Hands.Crafter(g, Data.Weapon, "smithing").skillLv, Is.GreaterThanOrEqualTo(1), "讀書學到的鍛造算進工匠等級");
            // 外地商人的書：每週固定、只賣 merchant 標記的書
            var mer = new Merchant { Id = 777, Name = "測試商人", PriceMul = 1 };
            Assert.That(Reading.MerchantBooks(g, mer).Select(b => b.Id), Is.EquivalentTo(new[] { "t_sword1" }));
            Assert.That(Reading.MerchantPrice(Catalog.Item("t_sword1"), mer), Is.EqualTo(2880));
            // 事件：旅行學者帶 event 標記的書
            Assert.That(Reading.EventBook(new GameEvent { Day = 5 }).Id, Is.EqualTo("t_sword1"));
            // 地城：dungeon:0 的書，攻破時有機會找到
            int found = 0;
            for (int i = 0; i < 200; i++)
            {
                var gg = G.NewGame(i);
                Reading.OnDungeonClear(gg, 0, new List<string>());
                if (G.Get(gg.Shelf, "t_sword1") > 0) found++;
            }
            Assert.That(found, Is.InRange(40, 110), "約 35%");
        });

        [Test]
        public void 書籍資料檢查()
        {
            var d = ItemData.Parse(System.IO.File.ReadAllText(讀入物件目錄.DataPath));
            d.Items.Add(new ItemDef { Id = "bad1", Name = "x", Kind = "book", Teaches = "power_strike", Tier = 4, BookXp = 10, ReadCost = 0, Found = new List<string> { "moon" } });
            d.Items.Add(new ItemDef { Id = "bad2", Name = "y", Kind = "book", Teaches = "smithing", Tier = 2, BookXp = 10, ReadCost = 100, Price = 10, Prereq = "bad1", Found = new List<string> { "dungeon:2" } });
            var err = string.Join("\n", d.Validate());
            Assert.That(err, Does.Contain("bad1 的 tier").And.Contain("bad1 的 readCost").And.Contain("moon").And.Contain("bad1 要有 price"));
            Assert.That(err, Does.Contain("bad2 的 prereq 要是同一個技能"));
            Assert.That(err, Does.Not.Contain("bad2 的商店"), "書籍不用填商店");
        }

        [Test]
        public void 新素材_存檔讀檔與收購價()
        {
            var g = G.NewGame(1);
            Assert.That(Catalog.Material("bat_wing"), Is.Not.Null);
            g.Items["bat_wing"] = 3;
            var m = G.MakeAdventurer(g, Data.Warrior, 2);
            m.Bag["wolf_pelt"] = 2;
            Assert.That(Guild.PriceOf(g, "bat_wing"), Is.EqualTo(Guild.DefaultPrice("bat_wing")).And.GreaterThan(0));
            Assert.That(Guild.PricedMats(g), Does.Contain("bat_wing"));
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null, "倉庫有新素材的存檔要讀得回來");
            Assert.That(G.Get(back.Items, "bat_wing"), Is.EqualTo(3));
        }

        [Test]
        public void 遠征途中存檔再讀回_可以接著打完()
        {
            var g = G.NewGame(1);
            T.Strong(g);
            var live = Sim.MakeLive(g);
            var e = Actions.Send(g, 0, g.Members.Select(m => m.Id).ToList(), true);
            T.Until(g, live, () => e.Phase == Phase.Fight, 200);
            T.Run(g, 1, live);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            live = Sim.MakeLive(back);
            Assert.That(T.Until(back, live, () => back.Expeditions.Count == 0, 400), Is.True);
            Assert.That(back.Cleared, Is.EqualTo(1));
        }
    }

    public class 經濟委託事件
    {
        static void RunCraft(Game g, double seconds)
        {
            for (double t = 0; t < seconds; t += 0.1) Economy.StepCraft(g, 0.1 * T.Scale);
        }

        [Test]
        public void 有素材才會做_做好放上貨架()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Weapon);
            g.Items.Clear();
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.Null);
            g.Items[Data.Ore] = 4;
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.EqualTo("iron_sword"));
            RunCraft(g, Economy.CraftTime("iron_sword", 1) + 0.2);
            Assert.That(Economy.StockOf(g, "iron_sword"), Is.EqualTo(1));
            Assert.That(g.Goods.Single().Shop, Is.EqualTo(Data.Weapon));
            Assert.That(G.Get(g.Items, Data.Ore), Is.EqualTo(1));
        }

        [Test]
        public void 貨架上最少的先做_一樣少就先做高階的()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Weapon, 3);
            g.Items = new Dictionary<string, int> { [Data.Ore] = 20, [Data.Crystal] = 5, [Data.Bone] = 5 };
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.EqualTo("crystal_blade"));
            g.Goods.Add(Catalog.Forge(g, "crystal_blade", Data.Weapon, 3, quality: 0));
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.EqualTo("steel_sword"));
            // 貨架滿了就不做
            while (g.Goods.Count < Economy.GoodsCap(3)) g.Goods.Add(Catalog.Forge(g, "iron_sword", Data.Weapon, 3, quality: 0));
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.Null);
        }

        [Test]
        public void 庫存滿了或暫停就不做()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Apothecary);
            g.Items[Data.Herb] = 50;
            Economy.ToggleCraft(g, Data.Apothecary);
            Assert.That(Economy.NextCraft(g, Data.Apothecary), Is.Null);
            Economy.ToggleCraft(g, Data.Apothecary);
            RunCraft(g, 200);
            Assert.That(Economy.StockOf(g, Data.Potion), Is.EqualTo(Data.StockCap(Data.Potion, 1)));
        }

        [Test]
        public void 出征的藥水從庫存拿_不夠就少帶()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Apothecary, 2);
            g.Stock[Data.Potion] = 3;
            foreach (var m in g.Members) m.Gold = 500 * Data.K;
            var e = Actions.Send(g, 0, g.Members.Select(m => m.Id).ToList(), true);
            Actions.Provision(g, e);
            Assert.That(e.Potions.Values.Sum(), Is.EqualTo(3));
            Assert.That(Economy.StockOf(g, Data.Potion), Is.EqualTo(0));
        }

        [Test]
        public void 道具_酒館做乾糧_出征帶上級藥水與乾糧_農地畜牧賣小麥和肉()
        {
            var g = G.NewGame(1);
            Assert.That(Data.ItemList, Does.Contain(Data.HiPotion).And.Contain(Data.Ration), "道具從物件目錄登記進來");
            T.Shop(g, Data.Tavern);
            T.Shop(g, Data.Apothecary, 2);
            // 酒館用小麥、肉做乾糧
            g.Items["wheat"] = 4;
            g.Items["meat"] = 2;
            Assert.That(Economy.NextCraft(g, Data.Tavern), Is.EqualTo(Data.Ration));
            RunCraft(g, 400);
            Assert.That(Economy.StockOf(g, Data.Ration), Is.GreaterThanOrEqualTo(4));
            // 上級藥水要菌菇：沒有就做不出來
            g.Items[Data.Herb] = 10;
            Assert.That(Economy.NextCraft(g, Data.Apothecary), Is.EqualTo(Data.Potion));
            g.Items["mushroom"] = 2;
            g.Stock[Data.Potion] = Data.StockCap(Data.Potion, 2);
            Assert.That(Economy.NextCraft(g, Data.Apothecary), Is.EqualTo(Data.HiPotion));
            // 出征：上級藥水先拿，每人一份乾糧
            g.Stock[Data.HiPotion] = 1;
            g.Stock[Data.Ration] = 10;
            foreach (var m in g.Members) m.Gold = 500 * Data.K;
            var e = Actions.Send(g, 0, g.Members.Select(m => m.Id).ToList(), true);
            Actions.Provision(g, e);
            Assert.That(e.HiPotions.Values.Sum(), Is.EqualTo(1));
            Assert.That(e.Rations.Count, Is.EqualTo(e.Party.Count));
            Assert.That(Economy.HealFrac(Data.Potion), Is.EqualTo(0.5).Within(1e-9));
            Assert.That(Economy.HealFrac(Data.HiPotion), Is.GreaterThan(1));
            // 存檔讀檔
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        [Test]
        public void 公會長從自家貨架拿裝備()
        {
            var g = G.NewGame(1);
            Assert.That(Actions.WhyNotMasterGear(g, Data.Weapon), Is.EqualTo("需要武器店"));
            T.Shop(g, Data.Weapon);
            Assert.That(Actions.WhyNotMasterGear(g, Data.Weapon), Does.Contain("沒有"));
            g.Goods.Add(Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 1));
            int atk = G.Atk(G.Master(g));
            Actions.MasterGear(g, Data.Weapon);
            Assert.That(G.Master(g).WeaponGear, Is.Not.Null);
            Assert.That(G.Atk(G.Master(g)), Is.GreaterThan(atk));
            Assert.That(g.Goods, Is.Empty);
        }

        [Test]
        public void 傳奇稱號要達成條件才擲得出來()
        {
            var g = G.NewGame(1);
            HashSet<string> Titles(string maker = null)
            {
                var set = new HashSet<string>();
                for (int i = 0; i < 400; i++) set.Add(Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 3, maker: maker).Title);
                return set;
            }
            var t0 = Titles();
            Assert.That(t0, Does.Not.Contain("red_wrath").And.Not.Contain("frostfang").And.Not.Contain("grey_vigil"));
            Assert.That(t0, Does.Contain("wildheart"));
            g.Cleared = 5; // 攻破飛龍斷崖（索引 4）
            Assert.That(Titles(), Does.Contain("red_wrath"));
            g.Side["gerda_hammer"] = SideQuests.Done;
            Assert.That(Titles(), Does.Not.Contain("frostfang"), "霜溪之牙只有瑪格的店打得出來");
            Assert.That(Titles("瑪格"), Does.Contain("frostfang"));
        }

        [Test]
        public void 物件資料的新欄位_價格職業書籍地城掉落()
        {
            // 價格欄位：有填就用它當一般品質的基本售價
            var it = Catalog.Item("iron_sword");
            int old = it.Price;
            try
            {
                it.Price = 3000;
                Assert.That(Catalog.SuggestedPrice("iron_sword", 0, "plain"), Is.EqualTo(3000));
                Assert.That(Catalog.SuggestedPrice("iron_sword", 1, "plain"), Is.GreaterThan(3000));
            }
            finally { it.Price = old; }
            // 職業限制
            var staff = new ItemDef { Id = "x", Kind = "weapon", Classes = new List<string> { Data.Mage } };
            Assert.That(Catalog.CanUse(staff, Data.Mage), Is.True);
            Assert.That(Catalog.CanUse(staff, Data.Warrior), Is.False);
            Assert.That(Catalog.CanUse(it, Data.Warrior), Is.True);
            // 檢查：書籍要教存在的技能、boss 素材要指定地城、條件格式
            var d = ItemData.Parse(System.IO.File.ReadAllText(讀入物件目錄.DataPath));
            d.Items.Add(new ItemDef { Id = "book_x", Name = "書", Kind = "book", Shop = Data.Weapon, Teaches = "nope", BookXp = 0 });
            d.Materials.Add(new MaterialDef { Id = "mat_x", Name = "x", Price = 10, Boss = true });
            d.Titles.Add(new TitleDef { Id = "t_x", Name = "x", Quality = 1, Requires = new List<string> { "dungeon:99", "what" } });
            var err = string.Join("\n", d.Validate());
            Assert.That(err, Does.Contain("book_x").And.Contain("mat_x").And.Contain("dungeon:99").And.Contain("what"));
            // 地城掉落表：基本素材一定在
            Assert.That(Economy.MonsterMats(0, false), Is.Not.Null);
            // 裝備的經驗、掉落加成
            var a = G.Master(G.NewGame(1));
            a.Equip(new Gear { Item = "iron_sword", Title = "plain", Xp = 0.1, Drop = 0.2 });
            Assert.That(a.SkillSum("xp"), Is.EqualTo(0.1).Within(1e-9));
            Assert.That(a.SkillSum("drop"), Is.EqualTo(0.2).Within(1e-9));
        }

        [Test]
        public void 工匠讓生產變快品質變好_店長讓客人多付()
        {
            var g = G.NewGame(2);
            T.Shop(g, Data.Weapon, 2);
            g.Gold = 100000;
            double t0 = Economy.CraftTime(g, Data.Weapon, "steel_sword", 2);
            g.HandCands.Clear();
            g.HandCands.Add(new ShopHand { Id = 9001, Name = "測試工匠", Role = Hands.Craft, Skill = 3, SkillLv = 3, Wage = 1000, Fee = 100 });
            g.HandCands.Add(new ShopHand { Id = 9002, Name = "測試店長", Role = Hands.Manage, Skill = 3, SkillLv = 0, Wage = 1000, Fee = 100 });
            Assert.That(Hands.WhyNotHire(g, 9001, Data.Apothecary), Does.Contain("還沒蓋"));
            Hands.Hire(g, 9001, Data.Weapon);
            Hands.Hire(g, 9002, Data.Weapon);
            Assert.That(Hands.Of(g, Data.Weapon, Hands.Craft).Name, Is.EqualTo("測試工匠"));
            Assert.That(Economy.CraftTime(g, Data.Weapon, "steel_sword", 2), Is.LessThan(t0));
            var (skill, lv) = Hands.Crafter(g, Data.Weapon, "smithing");
            Assert.That(lv, Is.EqualTo(3));
            Assert.That(Hands.Crafter(g, Data.Weapon, "woodworking").skillLv, Is.EqualTo(1), "不是本行：一半");
            Hands.Of(g, Data.Weapon, Hands.Craft).Extra = "woodworking";
            Hands.Of(g, Data.Weapon, Hands.Craft).ExtraLv = 2;
            Assert.That(Hands.Crafter(g, Data.Weapon, "woodworking").skillLv, Is.EqualTo(2), "第二專長");
            int good0 = 0, good3 = 0;
            for (int i = 0; i < 3000; i++)
            {
                if (Catalog.Forge(g, "steel_sword", Data.Weapon, 2).Q > 0) good0++;
                if (Catalog.Forge(g, "steel_sword", Data.Weapon, 2, skill, lv).Q > 0) good3++;
            }
            Assert.That(good3, Is.GreaterThan(good0 * 1.5));
            var x = Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 0);
            Assert.That(Economy.GearSellPrice(g, x), Is.GreaterThan(x.Price));
            // 每天發薪水
            int gold = g.Gold;
            Day.EndDay(g);
            Assert.That(g.Books.Last().Out[Books.Wages], Is.GreaterThanOrEqualTo(2000));
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        [Test]
        public void 經驗加成_訓練場受訓與裝備技能()
        {
            var g = G.NewGame(1);
            var a = G.MakeAdventurer(g, Data.Warrior, 2);
            Assert.That(Sim.XpMul(g, a), Is.EqualTo(1).Within(1e-9));
            a.TrainedUntil = g.Day + 1;
            Assert.That(Sim.XpMul(g, a), Is.EqualTo(1.3).Within(1e-9));
            g.Story.Flags.Add("drill"); // 支線「守兵與傭兵」完成：訓練效果提高
            Assert.That(Sim.XpMul(g, a), Is.EqualTo(1.45).Within(1e-9));
            Assert.That(Builders.TrainingMul(g), Is.EqualTo(1.5));
            g.Story.Flags.Remove("drill");
            var x = Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 1);
            x.Skills.Clear();
            x.Skills.Add("xp_up");
            x.Skills.Add("frost_strike");
            int atk = G.Atk(a);
            a.Equip(x);
            Assert.That(Sim.XpMul(g, a), Is.EqualTo(1.3 * 1.1).Within(1e-9));
            Assert.That(G.Atk(a), Is.GreaterThanOrEqualTo(atk + 4), "霜擊 +4 攻擊");
            g.Day += 5;
            Assert.That(Sim.XpMul(g, a), Is.EqualTo(1.1).Within(1e-9), "受訓的加成會過期");
        }

        [Test]
        public void 魔力_法師用魔力出手_牧師治療看魔力_裝備與技能加魔力()
        {
            var g = G.NewGame(1);
            var mage = G.MakeAdventurer(g, Data.Mage, 5);
            var war = G.MakeAdventurer(g, Data.Warrior, 5);
            Assert.That(G.Offense(mage), Is.EqualTo(G.Mag(mage)));
            Assert.That(G.Offense(war), Is.EqualTo(G.Atk(war)));
            Assert.That(G.Mag(mage), Is.GreaterThan(G.Atk(mage)), "法師的魔力比攻擊高");
            int m0 = G.Mag(mage);
            mage.Equip(new Gear { Item = "iron_sword", Title = "plain", Mag = 6 });
            Assert.That(G.Mag(mage), Is.EqualTo(m0 + 6));
            Assert.That(Catalog.Power(new Gear { Mag = 5 }), Is.EqualTo(5));
            Assert.That(ItemData.StatKeys, Does.Contain("mag"));
        }

        [Test]
        public void 冒險者買下貨架上的裝備立刻換上_商人賣一般品質()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Weapon);
            var a = G.MakeAdventurer(g, Data.Warrior, 3);
            a.Weapon = 0;
            a.Gold = 100000;
            var sword = Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 1);
            g.Goods.Add(sword);
            var (best, price) = Economy.BestGoods(g, a, Data.Weapon, a.Gold);
            Assert.That(best, Is.SameAs(sword));
            Assert.That(price, Is.EqualTo(Economy.GearSellPrice(g, sword)));
            int atk = G.Atk(a);
            a.Equip(sword);
            Assert.That(G.Atk(a), Is.GreaterThan(atk));
            Assert.That(a.Weapon, Is.GreaterThanOrEqualTo(2), "相容等級跟著更新");
            // 已經有更好的就不買
            g.Goods.Add(Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 0));
            Assert.That(Economy.BestGoods(g, a, Data.Weapon, a.Gold).gear, Is.Null);
            // 商人：只有一般品質，挑比身上好的
            var b = G.MakeAdventurer(g, Data.Warrior, 3);
            b.Weapon = 0;
            var (it, p) = Economy.MerchantOffer(b, Data.Weapon, 2, 1.0);
            Assert.That(it.Id, Is.EqualTo("steel_sword"));
            Assert.That(p, Is.EqualTo(Catalog.SuggestedPrice("steel_sword", 0, "plain")));
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
        }

        [Test]
        public void 討伐委託_招標得標_團隊完成後公會留下差額()
        {
            var g = G.NewGame(1);
            var q = Quests.Make(g);
            for (int i = 0; i < 30 && q.Kind != Quests.Hunt; i++) q = Quests.Make(g);
            g.Quests.Add(q);
            var team = g.Teams[0];
            foreach (var m in Guild.TeamMembers(g, team)) G.GainXp(m, 2000);
            Quests.Accept(g, q.Id);
            Assert.That(q.Status, Is.EqualTo(Quests.Queued));
            Assert.That(Guild.Queue(g, Guild.PostTender), Is.EqualTo(1));
            Quests.OpenTender(g, q.Id);
            Assert.That(q.Status, Is.EqualTo(Quests.Bidding));
            Assert.That(q.Bids.Count, Is.EqualTo(1));
            int price = q.Bids[0].Price;
            Assert.That(price, Is.LessThan(q.Gold));
            Quests.Award(g, q.Id, team.Id);
            Assert.That(Guild.QuestOf(g, team), Is.SameAs(q));
            int gold = g.Gold;
            var killer = Guild.TeamMembers(g, team)[0];
            int pocket = killer.Gold;
            // 別的團隊打的不算
            Quests.OnFieldKill(g, q.Target, G.Master(g));
            Assert.That(q.Progress, Is.EqualTo(0));
            for (int i = 0; i < q.Count; i++) Quests.OnFieldKill(g, q.Target, killer);
            Assert.That(g.Quests.Contains(q), Is.False);
            Assert.That(g.Gold, Is.EqualTo(gold + q.Gold - price));
            Assert.That(killer.Gold, Is.GreaterThan(pocket));
        }

        [Test]
        public void 指名委託_跳過招標_付比較高的價()
        {
            var g = G.NewGame(1);
            var q = new Quest { Id = 77, Kind = Quests.Hunt, Target = Data.Meadow, Count = 2, Gold = 100, Fame = 1, Deadline = 9 };
            g.Quests.Add(q);
            Quests.Name(g, 77, g.Teams[0].Id);
            Assert.That(q.Status, Is.EqualTo(Quests.Assigned));
            Assert.That(q.Pay, Is.EqualTo(Quests.NamedPay(q)));
        }

        [Test]
        public void 收集委託_公會可以用倉庫的素材交付()
        {
            var g = G.NewGame(1);
            g.Quests.Add(new Quest { Id = 99, Kind = Quests.Collect, Target = Data.Hide, Count = 3, Gold = 50, Fame = 2, Reward = new Dictionary<string, int> { [Data.Crystal] = 1 }, Deadline = 10, Status = Quests.Assigned });
            Assert.That(Quests.WhyNotDeliver(g, 99), Does.Contain("不夠"));
            g.Items[Data.Hide] = 5;
            Quests.Deliver(g, 99);
            Assert.That(G.Get(g.Items, Data.Hide), Is.EqualTo(2));
            Assert.That(G.Get(g.Items, Data.Crystal), Is.EqualTo(1));
        }

        [Test]
        public void 接了沒完成會扣聲望()
        {
            var g = G.NewGame(1);
            g.Quests.Clear();
            g.Fame = 10;
            for (int i = 0; i < 4; i++) g.Quests.Add(new Quest { Id = i + 1, Kind = Quests.Collect, Target = Data.Ore, Count = 1, Gold = 1, Fame = 1, Deadline = 1, Status = i < 3 ? Quests.Assigned : Quests.Board });
            Assert.That(Quests.WhyNotAccept(g, 4), Does.Contain("最多"));
            g.Day = 2;
            Quests.Daily(g, new List<string>());
            Assert.That(g.Fame, Is.EqualTo(10 - 3 * Quests.FailFame));
        }

        [Test]
        public void 事件的每個選項都能執行() => 即時模擬.WithBooks(() =>
        {
            foreach (var id in Events.List)
            {
                for (int i = 0; i < Events.Defs[id].Choices.Length; i++)
                {
                    var g = G.NewGame(3);
                    g.Gold = 1000 * Data.K;
                    g.Items = new Dictionary<string, int> { [Data.Bone] = 5, [Data.Herb] = 5, [Data.Ore] = 5 };
                    g.Trust = 50;
                    for (int k = 0; k < 3; k++) g.Members.Add(G.MakeAdventurer(g, Data.Warrior, 1));
                    g.Event = new GameEvent { Id = id, Day = 3, Who = new List<int> { g.Members[1].Id, g.Members[2].Id } };
                    // 收人的事件要有空的名額
                    if (id == "recruit") g.Members.RemoveAll(m => m.Id != G.MasterId && !g.Event.Who.Contains(m.Id));
                    Assert.That(Events.WhyNotChoose(g, i), Is.Null, $"{id} 第 {i} 個選項");
                    Assert.That(Events.Choose(g, i), Is.Not.Null);
                    Assert.That(g.Event, Is.Null);
                    Assert.That(g.Members.Any(m => m.Id == G.MasterId), Is.True);
                }
            }
        });

        [Test]
        public void 事件_三十種以上且各時期都有得抽()
        {
            Assert.That(Events.List.Length, Is.GreaterThanOrEqualTo(30));
            Assert.That(Events.List.Distinct().Count(), Is.EqualTo(Events.List.Length));
            Assert.That(Events.List.All(id => Events.Defs.ContainsKey(id)), Is.True);
            Assert.That(Events.Defs.Keys.All(id => Events.List.Contains(id)), Is.True);
            // 開局沒有雇人時也抽得到，且需要人的事件不會被抽到
            var g = G.NewGame(5);
            g.Day = 5;
            var seen = new HashSet<string>();
            for (int i = 0; i < 400; i++)
            {
                g.Event = null;
                var e = Events.Roll(g);
                if (e == null) continue;
                seen.Add(e.Id);
                Assert.That(e.Who.Count, Is.EqualTo(Events.Defs[e.Id].People), e.Id);
            }
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(4));
            // 後期人多時，抽得到的種類更多，牽涉的人都在公會裡
            DevTools.JumpTo(g, 3);
            g.Day = 40;
            for (int k = 0; k < 5; k++) g.Members.Add(G.MakeAdventurer(g, Data.Warrior, 3));
            var late = new HashSet<string>();
            for (int i = 0; i < 2000; i++)
            {
                g.Event = null;
                var e = Events.Roll(g);
                if (e == null) continue;
                late.Add(e.Id);
                Assert.That(e.Who.All(id => G.Member(g, id) != null && id != G.MasterId), Is.True);
            }
            Assert.That(late.Count, Is.GreaterThanOrEqualTo(20));
        }

        [Test]
        public void 事件會發生_沒處理不會再來()
        {
            var g = G.NewGame(1);
            g.Day = 5;
            GameEvent e = null;
            for (int i = 0; i < 50 && e == null; i++) e = Events.Roll(g);
            Assert.That(e, Is.Not.Null);
            Assert.That(Events.Roll(g), Is.Null);
        }
    }

    public class 商會
    {
        static Game Ready()
        {
            var g = G.NewGame(1);
            g.Story.Flags.Add("commerce_license");
            g.Fame = 200; // 公會 C 級以上
            g.Gold = 40 * 10000;
            return g;
        }

        [Test]
        public void 成立條件_執照_C級_30萬()
        {
            var g = G.NewGame(1);
            Assert.That(Commerce.WhyNotFound(g), Does.Contain("執照"));
            g.Story.Flags.Add("commerce_license");
            Assert.That(Commerce.WhyNotFound(g), Does.Contain("C 級"));
            g.Fame = 200;
            g.Gold = 1000;
            Assert.That(Commerce.WhyNotFound(g), Does.Contain("金庫"));
            g.Gold = 40 * 10000;
            Assert.That(Commerce.WhyNotFound(g), Is.Null);
            Commerce.Found(g);
            Assert.That(g.Commerce.Name, Is.EqualTo("白帆商會"));
            Assert.That(g.Gold, Is.EqualTo(40 * 10000 - Commerce.FoundFee));
            Assert.That(g.Story.Flags, Does.Contain("commerce"));
            Assert.That(Commerce.WhyNotFound(g), Does.Contain("已經"));
        }

        [Test]
        public void 行情_當地特產便宜_外地缺貨的高價_買賣會推動價格()
        {
            var g = Ready();
            Commerce.Found(g);
            var hamlets = Commerce.Town("hamlets");
            var moran = Commerce.Town("moran");
            Assert.That(Commerce.BuyPrice(g, "frost_ore", hamlets), Is.EqualTo(480), "寒鐵礦 600 × 0.8");
            Assert.That(Commerce.BuyPrice(g, "wolf_pelt", hamlets), Is.EqualTo(0), "地城的魔物素材不在市場賣");
            Assert.That(Commerce.BuyPrice(g, "wheat", moran), Is.GreaterThan(0));
            Assert.That(Commerce.SellPrice(g, "wolf_pelt", moran), Is.GreaterThan(Catalog.Material("wolf_pelt").Price), "莫蘭缺魔物素材");
            Assert.That(Commerce.SellPrice(g, "wheat", moran), Is.LessThan(Catalog.Material("wheat").Price), "在產地賣很便宜");
            Assert.That(Commerce.CanVisit(g, moran), Is.False, "莫蘭要 2 級商會");
            Commerce.AddXp(g, Commerce.LvXp[1]);
            Assert.That(g.Commerce.Lv, Is.EqualTo(2));
            Assert.That(Commerce.CanVisit(g, moran), Is.True);
            Commerce.AddXp(g, 99999);
            Assert.That(g.Commerce.Lv, Is.EqualTo(4), "沒有邊境特許狀最多 4 級");
        }

        [Test]
        public void 跑商_去賣魔物素材_買回特產_護衛期間不在鎮上()
        {
            var g = Ready();
            Commerce.Found(g);
            g.Items["wolf_pelt"] = 6;
            var a = G.MakeAdventurer(g, Data.Warrior, 8);
            g.Members.Add(a);
            var team = new Team { Id = 7001, Name = "測試護衛隊" };
            team.Members.Add(a.Id);
            g.Teams.Add(team);
            var outGoods = new Dictionary<string, int> { ["wolf_pelt"] = 6 };
            var order = new Dictionary<string, int> { ["frost_ore"] = 5, ["coal"] = 4 };
            Assert.That(Commerce.WhyNotSend(g, "moran", outGoods, order, 0), Does.Contain("2 級"));
            Assert.That(Commerce.WhyNotSend(g, "hamlets", new Dictionary<string, int> { ["wolf_pelt"] = 99 }, order, 0), Does.Contain("最多").Or.Contain("不夠"));
            int gold0 = g.Gold;
            var c = Commerce.Send(g, "hamlets", outGoods, order, team.Id);
            Assert.That(c, Is.Not.Null);
            Assert.That(G.Get(g.Items, "wolf_pelt"), Is.EqualTo(0));
            Assert.That(G.AwayIds(g), Does.Contain(a.Id), "護衛不在鎮上");
            Assert.That(Commerce.WhyNotSend(g, "hamlets", outGoods, order, 0), Does.Contain("同時最多"));
            var log = new List<string>();
            for (int i = 0; i < 3 && g.Commerce.Caravans.Count > 0; i++) { g.Day++; Commerce.Daily(g, log); }
            Assert.That(g.Commerce.Caravans, Is.Empty, "來回兩天就回來了");
            Assert.That(G.AwayIds(g), Does.Not.Contain(a.Id));
            Assert.That(G.Get(g.Items, "frost_ore") + G.Get(g.Items, "coal"), Is.GreaterThanOrEqualTo(6), "最多被搶兩成");
            Assert.That(g.Commerce.Reports, Has.Count.EqualTo(1));
            Assert.That(g.Commerce.Xp, Is.GreaterThan(0));
            Assert.That(a.Gold, Is.GreaterThan(0), "護衛拿到酬勞");
            Assert.That(g.Gold, Is.Not.EqualTo(gold0));
        }

        [Test]
        public void 王都書店的書可以用商隊買回來_存檔讀檔()
        {
            var g = Ready();
            Commerce.Found(g);
            Commerce.AddXp(g, Commerce.LvXp[2]);
            var sola = Commerce.Town("sola");
            var book = Commerce.BookstoreBooks(sola).FirstOrDefault();
            Assert.That(book, Is.Not.Null, "王都書店有書");
            Assert.That(Commerce.OrderPrice(g, book.Id, sola), Is.EqualTo(book.Price));
            Assert.That(Commerce.OrderPrice(g, book.Id, Commerce.Town("hamlets")), Is.EqualTo(0));
            var c = Commerce.Send(g, "sola", new Dictionary<string, int>(), new Dictionary<string, int> { [book.Id] = 1 }, 0);
            Assert.That(c, Is.Not.Null);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Commerce.Caravans, Has.Count.EqualTo(1));
            var log = new List<string>();
            for (int i = 0; i < 10 && g.Commerce.Caravans.Count > 0; i++) { g.Day++; Commerce.Daily(g, log); }
            Assert.That(G.Get(g.Shelf, book.Id), Is.GreaterThanOrEqualTo(0));
            Assert.That(g.Commerce.Trips, Is.EqualTo(1));
        }

        [Test]
        public void 分級掉落_魔晶只在有魔晶的地方_練怪區沒有魔物素材()
        {
            var g = G.NewGame(5);
            int crystal0 = 0, crystal4 = 0, rare4 = 0, monsterField = 0, n = 4000;
            var rare = new HashSet<string>(Catalog.Data.Materials.Where(m => m.Dungeon == 4 && m.Grade == 3 && !m.Boss).Select(m => m.Id));
            var monster = new HashSet<string>(Catalog.Data.Materials.Where(m => m.Dungeon >= 0).Select(m => m.Id));
            for (int i = 0; i < n; i++)
            {
                var a = Economy.RollTiered(g, Data.Dungeons[0].Drops, 0, 1);
                var b = Economy.RollTiered(g, Data.Dungeons[4].Drops, 4, 1);
                var f = Economy.RollTiered(g, Data.Fields[Data.Wastes].Drops, -1, 1);
                crystal0 += G.Get(a, Data.Crystal);
                crystal4 += G.Get(b, Data.Crystal);
                rare4 += b.Where(kv => rare.Contains(kv.Key)).Sum(kv => kv.Value);
                monsterField += f.Where(kv => monster.Contains(kv.Key)).Sum(kv => kv.Value);
            }
            Assert.That(crystal0, Is.EqualTo(0), "哥布林洞窟的掉落表沒有魔晶");
            Assert.That(crystal4 / (double)n, Is.EqualTo(Economy.TierCrystal).Within(0.03));
            if (rare.Count > 0) Assert.That(rare4 / (double)n, Is.EqualTo(Economy.TierMonster[2]).Within(0.03));
            Assert.That(monsterField, Is.EqualTo(0));
        }

        [Test]
        public void 攤位與分會_商隊送貨_每天結算生意與紀錄()
        {
            var g = Ready();
            Commerce.Found(g);
            Assert.That(Branches.WhyNotStall(g, "moran"), Does.Contain("不能到"));
            Assert.That(Branches.WhyNotStall(g, "hamlets"), Is.Null);
            Branches.OpenStall(g, "hamlets");
            var o = Branches.At(g, "hamlets");
            Assert.That(o.Lv, Is.EqualTo(0));
            Assert.That(Branches.WhyNotStall(g, "hamlets"), Does.Contain("已經"));
            // 用商隊送貨：素材與一件裝備
            g.Items["wolf_pelt"] = 10;
            T.Shop(g, Data.Weapon);
            var gear = Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 0);
            g.Goods.Add(gear);
            Assert.That(Commerce.WhyNotSend(g, "moran", new Dictionary<string, int>(), new Dictionary<string, int>(), 0, new List<int> { gear.Uid }, true), Does.Contain("2 級").Or.Contain("沒有攤位"));
            var c = Commerce.Send(g, "hamlets", new Dictionary<string, int> { ["wolf_pelt"] = 10 }, new Dictionary<string, int>(), 0, new List<int> { gear.Uid }, true);
            Assert.That(c, Is.Not.Null);
            Assert.That(g.Goods, Is.Empty, "裝備跟著商隊走了");
            var log = new List<string>();
            g.Day++;
            Commerce.Daily(g, log);
            Assert.That(Branches.Count(o), Is.GreaterThan(0).And.LessThanOrEqualTo(Branches.Cap(o)), "貨上了攤位的貨架");
            // 做幾天生意
            int gold0 = g.Gold;
            for (int i = 0; i < 20; i++) { g.Day++; Branches.Daily(g, log); }
            Assert.That(o.History, Has.Count.EqualTo(20));
            Assert.That(o.TotalSales, Is.GreaterThan(0), "有賣出東西");
            Assert.That(o.TotalCost, Is.EqualTo(20 * Branches.DailyCost(o, Commerce.Town("hamlets"))));
            Assert.That(Branches.Recent(o, 7).sold, Is.GreaterThanOrEqualTo(0));
            // 分會：商會 2 級、知名度
            Assert.That(Branches.WhyNotUpgrade(g, "hamlets"), Does.Contain("2 級").Or.Contain("知名度"));
            Commerce.AddXp(g, Commerce.LvXp[1]);
            o.Fame = 30;
            g.Gold = 100 * 10000;
            Assert.That(Branches.WhyNotUpgrade(g, "hamlets"), Is.Null);
            Branches.Upgrade(g, "hamlets");
            Assert.That(o.Lv, Is.EqualTo(1));
            Assert.That(Branches.Cap(o), Is.EqualTo(40));
            // 存檔讀檔
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(Branches.At(back, "hamlets").Lv, Is.EqualTo(1));
            Branches.Close(g, "hamlets");
            Assert.That(Branches.At(g, "hamlets"), Is.Null);
        }

        [Test]
        public void 電腦商會_帳冊選擇決定金秤的關係_搶地盤變差_送禮變好_關係好不搶客()
        {
            var g = Ready();
            g.Story.Flags.Add("exposed");
            Commerce.Found(g);
            Assert.That(g.Rivals, Has.Count.EqualTo(3));
            Assert.That(Rivals.Rel(g, Rivals.Goldscale), Is.EqualTo(-40), "揭發帳冊：金秤敵對");
            Assert.That(Rivals.Rel(g, Rivals.Greystone), Is.GreaterThan(0), "灰石偏友善");
            // 金秤的地盤、關係不好：壓價
            Assert.That(Rivals.SellMul(g, "moran"), Is.LessThan(1));
            Assert.That(Rivals.SellMul(g, "hamlets"), Is.EqualTo(1));
            // 到灰石在的寒脊礦村擺攤：灰石關係變差、搶客
            int grey = Rivals.Rel(g, Rivals.Greystone);
            Branches.OpenStall(g, "hamlets");
            Assert.That(Rivals.Rel(g, Rivals.Greystone), Is.LessThan(grey));
            Assert.That(Rivals.CustomerMul(g, "hamlets"), Is.LessThan(1));
            // 送禮
            g.Gold = 100 * 10000;
            for (int i = 0; i < 6; i++) { Rivals.Gift(g, Rivals.Greystone); g.Day += Rivals.GiftEvery; }
            Assert.That(Rivals.Rel(g, Rivals.Greystone), Is.GreaterThanOrEqualTo(Rivals.Friendly));
            Assert.That(Rivals.CustomerMul(g, "hamlets"), Is.EqualTo(1), "關係好就不搶客");
            Assert.That(Rivals.WhyNotGift(g, Rivals.Greystone), Is.Null.Or.Contain("最好"));
            Rivals.Gift(g, Rivals.Greystone);
            Assert.That(Rivals.WhyNotGift(g, Rivals.Greystone), Does.Contain("天").Or.Contain("最好"));
            // 白帆做大，藍錨開始提防
            Commerce.AddXp(g, Commerce.LvXp[2]);
            var log = new List<string>();
            int blue = Rivals.Rel(g, Rivals.Blueanchor);
            Commerce.Daily(g, log);
            Assert.That(Rivals.Rel(g, Rivals.Blueanchor), Is.LessThanOrEqualTo(blue - 19));
            // 關係很差的金秤會挖角
            T.Shop(g, Data.Weapon);
            g.Hands.Add(new ShopHand { Id = 9200, Name = "被挖的工匠", Role = Hands.Craft, Shop = Data.Weapon, Skill = 3 });
            Rivals.AddRel(g, Rivals.Goldscale, -100);
            for (int i = 0; i < 200 && g.Hands.Count > 0; i++) { g.Day++; Rivals.Daily(g, log); }
            Assert.That(g.Hands, Is.Empty);
            Assert.That(Save.Deserialize(Save.Serialize(g)).Rivals, Has.Count.EqualTo(3));
        }

        [Test]
        public void 王都圖書館_派人去讀書_不在鎮上_付閱覽費_回來() => 即時模擬.WithBooks(() =>
        {
            var g = Ready();
            Commerce.Found(g);
            var d = ItemData.Parse(System.IO.File.ReadAllText(讀入物件目錄.DataPath));
            var a = G.MakeAdventurer(g, Data.Warrior, 5);
            g.Members.Add(a);
            // WithBooks 的測試書沒有 library，改用一本加上 library 的
            var book = Catalog.Item("t_sword1");
            book.Found.Add("library");
            try
            {
                Assert.That(Library.WhyNotSend(g, a.Id, false, book.Id, 5), Does.Contain("3 級"));
                Commerce.AddXp(g, Commerce.LvXp[2]);
                Assert.That(Library.WhyNotSend(g, a.Id, false, "t_sword2", 5), Does.Contain("圖書館沒有"));
                Assert.That(Library.WhyNotSend(g, a.Id, false, "t_smith1", 5), Does.Contain("店裡"));
                Assert.That(Library.WhyNotSend(g, a.Id, false, book.Id, 99), Does.Contain("待"));
                int gold0 = g.Gold;
                var trip = Library.Send(g, a.Id, false, book.Id, 5);
                Assert.That(trip, Is.Not.Null);
                Assert.That(G.AwayIds(g), Does.Contain(a.Id), "去王都的人不在鎮上");
                var log = new List<string>();
                for (int i = 0; i < 20 && Library.Trips(g).Count > 0; i++) { g.Day++; Library.Daily(g, log); }
                Assert.That(Library.Trips(g), Is.Empty);
                Assert.That(G.AwayIds(g), Does.Not.Contain(a.Id));
                Assert.That(a.Study.Prog[book.Id], Is.GreaterThan(0), "在王都讀了書");
                Assert.That(g.Gold, Is.LessThan(gold0));
            }
            finally { book.Found.Remove("library"); }
        });

        [Test]
        public void 大地圖_城鎮都有位置_路線連到霜溪鎮()
        {
            Assert.That(MapData.Validate(MapData.Data), Is.Empty);
            Assert.That(MapData.On("world"), Is.Not.Empty);
            Assert.That(Commerce.Data.Routes, Is.Not.Empty);
            Assert.That(Commerce.Data.Towns.All(t => t.X > 0 && t.Y > 0));
            // 路線：照道路找走法，中途點照方向接起來
            var path = Commerce.PathTo("serva");
            Assert.That(path, Is.Not.Null);
            Assert.That(path.First(), Is.EqualTo((Commerce.Town("frost").X, Commerce.Town("frost").Y)));
            Assert.That(path.Last(), Is.EqualTo((Commerce.Town("serva").X, Commerce.Town("serva").Y)));
            Assert.That(Commerce.PathTo("meria", kingdom: true), Is.Null, "梅瑞亞不在王國地圖上");
                        var bad = new RegionData { Towns = Commerce.Data.Towns.ToList(), Routes = new List<RouteDef> { new RouteDef { A = "frost", B = "nowhere" } } };
            Assert.That(string.Join("\n", Commerce.Validate(bad)), Does.Contain("nowhere").And.Contain("沒有路"));
        }

        [Test]
        public void 城鎮資料檢查() => Assert.That(Commerce.Validate(Commerce.Data), Is.Empty);
    }

    public class 存檔
    {
        [Test]
        public void 帳本_每天的收支加總等於金庫變化_保留歷史()
        {
            var g = G.NewGame(4);
            T.Shop(g, Data.Tavern);
            var live = Sim.MakeLive(g);
            for (int d = 0; d < 6; d++) Sim.RunDay(g, live);
            Assert.That(g.Books.Count, Is.EqualTo(6));
            for (int i = 0; i < g.Books.Count; i++)
            {
                var b = g.Books[i];
                Assert.That(b.Day, Is.EqualTo(i + 1));
                Assert.That(b.GoldEnd - b.GoldStart, Is.EqualTo(b.Net), $"第 {b.Day} 天");
                if (i > 0) Assert.That(b.GoldStart, Is.EqualTo(g.Books[i - 1].GoldEnd));
            }
            Assert.That(g.Books.Sum(b => b.Out.TryGetValue(Books.Tax, out var t) ? t : 0), Is.GreaterThan(0));
            Assert.That(g.Today.Day, Is.EqualTo(g.Day));
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back.Books.Count, Is.EqualTo(6));
        }

        [Test]
        public void 租地與買地()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Tavern);
            var shop = g.Buildings.First(b => b.Id == Data.Tavern);
            int rent = Finance.RentPerDay(g, shop);
            Assert.That(rent, Is.GreaterThan(0));
            Assert.That(Finance.RentPerDay(g, T.GuildOf(g)), Is.EqualTo(0), "公會本身是領主借的，不收租");
            g.Gold = 0;
            Assert.That(Finance.WhyNotBuyLand(g, shop.Uid), Is.EqualTo("艾格爾不足"));
            g.Gold = 1000000;
            Finance.BuyLand(g, shop.Uid);
            Assert.That(shop.OwnLand, Is.True);
            Assert.That(g.Gold, Is.EqualTo(1000000 - Finance.PlotValue(g, shop)));
            Assert.That(Finance.RentPerDay(g, shop), Is.EqualTo(0));
            Assert.That(Finance.PropertyTaxPerDay(g, shop), Is.GreaterThan(0));
            // 城鎮越繁榮，地越貴
            int v0 = Finance.PlotValue(g, shop);
            g.Stage = 2;
            Assert.That(Finance.PlotValue(g, shop), Is.GreaterThan(v0));
        }

        [Test]
        public void 欠款太久會破產_一般重整_嚴格結束()
        {
            foreach (bool hard in new[] { false, true })
            {
                var g = G.NewGame(1, hard);
                T.Shop(g, Data.Tavern);
                g.Gold = 0;
                for (int d = 0; d < Finance.ArrearsDaysMax + 1 && g.Over == null && g.Bankruptcies == 0; d++)
                {
                    g.Gold = 0;
                    Day.EndDay(g);
                    if (d == 0) Assert.That(g.Arrears, Is.GreaterThan(0));
                }
                Assert.That(g.Bankruptcies, Is.EqualTo(1));
                if (hard)
                {
                    Assert.That(g.Over, Is.Not.Null);
                    Assert.That(g.Over.Bankrupt, Is.True);
                }
                else
                {
                    Assert.That(g.Over, Is.Null);
                    Assert.That(g.Arrears, Is.EqualTo(0));
                    Assert.That(g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild), Is.False);
                    Assert.That(g.Buildings.Any(b => b.Id == Data.Guild), Is.True);
                    Assert.That(g.Gold, Is.GreaterThan(0));
                }
                Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
            }
        }

        [Test]
        public void 還得出來就先還欠款()
        {
            var g = G.NewGame(1);
            g.Arrears = 500;
            g.ArrearsDays = 3;
            g.Gold = 100000;
            Day.EndDay(g);
            Assert.That(g.Arrears, Is.EqualTo(0));
            Assert.That(g.ArrearsDays, Is.EqualTo(0));
            Assert.That(g.Books.Last().Out[Books.ArrearsPaid], Is.EqualTo(500));
        }

        [Test]
        public void 舊存檔的人名換成新名字()
        {
            var g = G.NewGame(1);
            DevTools.JumpTo(g, 3);
            g.Story.Showing = null;
            G.Master(g).Name = "諾亞";
            g.Members.First(m => m.Name == "提歐").Name = "凱";
            var rock = G.MakeAdventurer(g, Data.Warrior, 8);
            rock.Name = "洛克";
            rock.Soldier = true;
            g.Members.Add(rock);
            g.Side["rock_last"] = SideQuests.Active;
            var other = G.MakeAdventurer(g, Data.Archer, 3);
            other.Name = "洛克";
            g.Members.Add(other);
            foreach (var m in g.Merchants)
            {
                if (m.Name == "瑪格") m.Name = "葛妲";
                if (m.Name == "奧斯瓦德") m.Name = "馬爾科";
            }
            g.Story.Flags.Add("left:薇拉");
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(G.Master(back).Name, Is.EqualTo("賽恩"));
            Assert.That(back.Members.Any(m => m.Name == "提歐"), Is.True);
            Assert.That(back.Members.Single(m => m.Id == rock.Id).Name, Is.EqualTo("格倫"));
            // 一般冒險者剛好也叫洛克的，不換
            Assert.That(back.Members.Single(m => m.Id == other.Id).Name, Is.EqualTo("洛克"));
            Assert.That(back.Merchants.Select(m => m.Name), Does.Contain("瑪格").And.Not.Contain("葛妲").And.Not.Contain("馬爾科"));
            Assert.That(back.Story.Flags, Does.Contain("left:茉兒"));
        }

        [Test]
        public void 存檔代碼_匯出再匯入內容相同()
        {
            var g = G.NewGame(9);
            DevTools.JumpTo(g, 2);
            g.Gold = 4321 * Data.K;
            string code = Save.ExportCode(g);
            Assert.That(code, Does.StartWith(Save.CodePrefix));
            Assert.That(code.Length, Is.LessThan(Save.Serialize(g).Length));
            // 中間夾了換行、前後有空白也能讀
            var back = Save.ImportCode("  " + code.Insert(20, "\n") + "\n");
            Assert.That(back, Is.Not.Null);
            Assert.That(Save.Serialize(back), Is.EqualTo(Save.Serialize(g)));
            Assert.That(Save.ImportCode(""), Is.Null);
            Assert.That(Save.ImportCode("hello"), Is.Null);
            Assert.That(Save.ImportCode(Save.CodePrefix + "!!!"), Is.Null);
            Assert.That(Save.ImportCode(Save.CodePrefix + System.Convert.ToBase64String(new byte[] { 1, 2, 3 })), Is.Null);
        }

        [Test]
        public void 存了再讀回一模一樣()
        {
            var g = G.NewGame(9);
            var s = T.Spot(g, Data.Tavern);
            Actions.Build(g, Data.Tavern, s.X, s.Y);
            Actions.ToggleRoad(g, 8, 15);
            Actions.Send(g, 0, new List<int> { G.MasterId, g.Members[1].Id }, true);
            T.SkipDays(g, 3);
            string text = Save.Serialize(g);
            var back = Save.Deserialize(text);
            Assert.That(back, Is.Not.Null);
            Assert.That(Save.Serialize(back), Is.EqualTo(text));
        }

        [Test]
        public void 壞掉或被改過的存檔一律不讀()
        {
            Assert.That(Save.Deserialize("不是 JSON"), Is.Null);
            Assert.That(Save.Deserialize("{}"), Is.Null);
            Game Bad(Action<Game> f)
            {
                var g = G.NewGame(9);
                f(g);
                return Save.Deserialize(Save.Serialize(g));
            }
            Assert.That(Bad(g => g.Gold = -5), Is.Null);
            Assert.That(Bad(g => g.Members[0].Lv = 99), Is.Null);
            Assert.That(Bad(g => g.Members.RemoveAt(0)), Is.Null);
            Assert.That(Bad(g => g.Buildings[0].Id = "castle"), Is.Null);
            Assert.That(Bad(g => g.Buildings.Add(new Placed { Uid = 9, Id = Data.House, X = 12, Y = 8, Lv = 1 })), Is.Null);
            Assert.That(Bad(g => g.MasterAction = "sleep"), Is.Null);
            Assert.That(Bad(g => g.Items["gold"] = 3), Is.Null);
            Assert.That(Bad(g => { }), Is.Not.Null);
        }
    }

    /// <summary>所有測試開始前讀入物件目錄</summary>
    [SetUpFixture]
    public class 讀入物件目錄
    {
        /// <summary>在 tools/CoreTests 執行時從輸出資料夾往上找；在 Unity 的 Test Runner 裡，目前資料夾就是專案根目錄</summary>
        public static string DataPath
        {
            get
            {
                var a = System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../../unity/Assets/BorderLord/Resources/Data/items.json");
                return System.IO.File.Exists(a) ? a : System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Assets/BorderLord/Resources/Data/items.json");
            }
        }

        [OneTimeSetUp]
        public void 讀檔()
        {
            Catalog.Load(System.IO.File.ReadAllText(DataPath));
            Commerce.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(DataPath), "regions.json")));
            MapData.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(DataPath), "map_labels.json")));
        }
    }

    public class 物件資料
    {
        [Test]
        public void 製作裝備_品質越好越少見_素質與價格越高()
        {
            var g = G.NewGame(1);
            var counts = new int[4];
            var atk = new double[4];
            var price = new double[4];
            for (int i = 0; i < 4000; i++)
            {
                var x = Catalog.Forge(g, "steel_sword", Data.Weapon, 3, 3, 3);
                counts[x.Q]++;
                atk[x.Q] += x.Atk;
                price[x.Q] += x.Price;
                Assert.That(Catalog.Title(x.Title).Quality, Is.EqualTo(x.Q));
                Assert.That(x.Skills.Count, Is.InRange(Catalog.Quality(x.Q).SkillsMin, System.Math.Max(Catalog.Quality(x.Q).SkillsMax, Catalog.Title(x.Title).Skills.Count)));
            }
            Assert.That(counts[0], Is.GreaterThan(counts[1]));
            Assert.That(counts[1], Is.GreaterThan(counts[2]));
            Assert.That(counts[1], Is.GreaterThan(0));
            Assert.That(counts[2], Is.GreaterThan(0));
            Assert.That(atk[1] / counts[1], Is.GreaterThan(atk[0] / counts[0]));
            Assert.That(price[2] / counts[2], Is.GreaterThan(price[1] / counts[1]));
            // 差的條件（等級 1、沒有工匠）幾乎做不出好東西
            int good = 0;
            for (int i = 0; i < 2000; i++) if (Catalog.Forge(g, "crystal_blade", Data.Weapon, 1).Q > 0) good++;
            Assert.That(good, Is.LessThan(200));
            var name = Catalog.NameOf(Catalog.Forge(g, "iron_sword", Data.Weapon, 1, quality: 0));
            Assert.That(name, Does.EndWith("鐵劍"));
        }

        [Test]
        public void 物件資料檔格式正確_沒有錯誤()
        {
            var data = ItemData.Parse(System.IO.File.ReadAllText(讀入物件目錄.DataPath));
            var err = data.Validate();
            Assert.That(err, Is.Empty, string.Join("\n", err));
            Assert.That(data.Titles.GroupBy(t => t.Quality).All(x => x.Count() >= 4), Is.True, "每個品質至少 4 種稱號");
        }

        [Test]
        public void 物件資料的檢查會抓到錯誤()
        {
            var data = ItemData.Parse("{\"materials\":[{\"id\":\"a\",\"price\":1},{\"id\":\"a\",\"price\":0}],\"items\":[{\"id\":\"x\",\"kind\":\"weapon\",\"shop\":\"weapon\"}],\"recipes\":[{\"item\":\"x\",\"mats\":{\"nope\":1}}]}");
            var err = data.Validate();
            Assert.That(err, Has.Some.Contains("重複"));
            Assert.That(err, Has.Some.Contains("價格"));
            Assert.That(err, Has.Some.Contains("不存在的素材"));
            Assert.That(err, Has.Some.Contains("缺少品質"));
            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => ItemData.Parse("{\"materials\":[{\"id\":\"a\",\"prise\":1}]}"), "打錯欄位名稱要報錯");
        }
    }

    public class 多語言
    {
        [TearDown]
        public void 回到中文() => Lang.Use(Lang.Default, null);

        [Test]
        public void 整句_樣板_多行_查不到顯示原文()
        {
            Lang.Use("en", new Dictionary<string, string>
            {
                ["倉庫"] = "Storage",
                ["礦石"] = "Ore",
                ["金幣 {0}"] = "Gold {0}",
                ["{0}和{1}吵了起來。"] = "{1} and {0} are fighting.",
                ["身上的素材：{0}"] = "Carrying: {0}",
                ["還沒翻"] = "",
            });
            Assert.That(Lang.T("倉庫"), Is.EqualTo("Storage"));
            Assert.That(Lang.T("金幣 120"), Is.EqualTo("Gold 120"));
            Assert.That(Lang.T("提歐和格倫吵了起來。"), Is.EqualTo("格倫 and 提歐 are fighting."));
            // 佔位裡的字也會翻
            Assert.That(Lang.T("身上的素材：礦石"), Is.EqualTo("Carrying: Ore"));
            Assert.That(Lang.T("倉庫\n金幣 5"), Is.EqualTo("Storage\nGold 5"));
            Assert.That(Lang.T("沒有這句"), Is.EqualTo("沒有這句"));
            Assert.That(Lang.T("還沒翻"), Is.EqualTo("還沒翻"));
            Assert.That(Lang.F("金幣 {0}", 7), Is.EqualTo("Gold 7"));
            Lang.Use(Lang.Default, null);
            Assert.That(Lang.T("倉庫"), Is.EqualTo("倉庫"));
        }

        [Test]
        public void 翻譯表格式正確_佔位和原文一致()
        {
            var dir = System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../../unity/Assets/BorderLord/Resources/Lang");
            var files = System.IO.Directory.GetFiles(dir, "*.json");
            Assert.That(files, Is.Not.Empty);
            foreach (var f in files)
            {
                var table = Lang.Parse(System.IO.File.ReadAllText(f));
                Assert.That(table, Is.Not.Null, f);
                foreach (var kv in table.Where(kv => kv.Value != ""))
                {
                    var a = System.Text.RegularExpressions.Regex.Matches(kv.Key, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x);
                    var b = System.Text.RegularExpressions.Regex.Matches(kv.Value, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x);
                    Assert.That(b, Is.EqualTo(a), $"{System.IO.Path.GetFileName(f)}：「{kv.Key}」的翻譯少了或多了 {{0}} 之類的佔位");
                }
                Lang.Use("x", table);
            }
        }
    }

    public class 平衡
    {
        [Test]
        public void 樸素的機器人有時能贏_有時會輸()
        {
            var rs = Enumerable.Range(0, 16).Select(i => Bot.Play(i * 7919 + 1)).ToList();
            double rate = rs.Count(r => r.Won) / (double)rs.Count;
            TestContext.WriteLine($"勝率 {rate:P0}、平均攻破 {rs.Average(r => r.Cleared):F1} 個地城、平均陣亡 {rs.Average(r => r.Deaths):F1} 人");
            Assert.That(rate, Is.GreaterThan(0.15));
            Assert.That(rate, Is.LessThan(0.9));
            Assert.That(rs.Count(r => r.Cleared >= 3), Is.GreaterThanOrEqualTo(rs.Count * 3 / 4), "大部分的局至少攻破 3 個地城");
        }
    
        /// <summary>40 局的平衡模擬，和網頁版的紀錄比對用（比較久，要手動指定才會跑）</summary>
        [Test, Explicit]
        public void 平衡模擬_40局()
        {
            // 環境變數 BOT_GAMES 可以改局數（局數越多誤差越小，40 局約 ±8%）
            int n = int.TryParse(Environment.GetEnvironmentVariable("BOT_GAMES"), out var k) && k > 0 ? k : 40;
            // 環境變數 BOT_DAYS 可以改最多玩幾天（預設 120 天）
            int days = int.TryParse(Environment.GetEnvironmentVariable("BOT_DAYS"), out var dd) && dd > 0 ? dd : Data.YearDays;
            // 環境變數 BOT_BIGMAP=1 模擬電腦版（地圖會擴建）
            bool big = Environment.GetEnvironmentVariable("BOT_BIGMAP") == "1";
            var rs = Enumerable.Range(0, n).Select(i => Bot.Play(i * 7919 + 1, days, big)).ToList();
            var won = rs.Where(r => r.Won).ToList();
            TestContext.WriteLine($"{n} 局：勝率 {won.Count / (double)n:P1}、獲勝平均第 {(won.Count > 0 ? won.Average(r => r.Day) : 0):F1} 天、" +
                $"攻破地城分布 {string.Join(",", Enumerable.Range(0, Data.Dungeons.Length + 1).Select(c => rs.Count(r => r.Cleared == c)))}、平均陣亡 {rs.Average(r => r.Deaths):F2} 人、領主平均 {rs.Average(r => r.MasterLv):F1} 級");
            var com = rs.Where(r => r.CommerceDay > 0).ToList();
            TestContext.WriteLine($"商會：成立的局 {com.Count / (double)n:P0}" + (com.Count > 0 ? $"、平均第 {com.Average(r => r.CommerceDay):F0} 天成立、平均 {com.Average(r => r.CommerceLv):F1} 級、跑 {com.Average(r => r.Trips):F1} 趟、利潤 {G.Money((int)com.Average(r => r.TradeProfit))}" : ""));
            // 經濟：破產、前 30 天的現金流
            TestContext.WriteLine($"經濟：破產過的局 {rs.Count(r => r.Bankruptcies > 0) / (double)n:P0}、前 30 天虧錢的天數平均 {rs.Average(r => r.LossDays30):F1}、" +
                $"前 30 天金庫最低點中位數 {G.Money(rs.Select(r => r.MinGold30).OrderBy(x => x).ElementAt(n / 2))}、第 30 天金庫中位數 {G.Money(rs.Select(r => r.Gold30).OrderBy(x => x).ElementAt(n / 2))}、第 60 天 {G.Money(rs.Select(r => r.Gold60).OrderBy(x => x).ElementAt(n / 2))}");
            string Avg(Func<BotSummary, Dictionary<string, int>> f) => string.Join("、", rs.SelectMany(r => f(r)).GroupBy(kv => kv.Key).OrderByDescending(x => x.Sum(kv => kv.Value)).Select(x => $"{x.Key} {G.Money(x.Sum(kv => kv.Value) / n / 30)}"));
            TestContext.WriteLine($"前 30 天平均每天：收入 {Avg(r => r.In30)}；支出 {Avg(r => r.Out30)}");
            // 成就的達成率（看看哪些成就太難或太簡單）
            TestContext.WriteLine("成就達成率：" + string.Join("、", Achievements.Defs.Select(d => $"{d.Name} {rs.Count(r => r.Achievements.Contains(d.Id)) / (double)n:P0}")));
        }

        // ── 第一階段：領主、申請與劇情 ──
        static Game Fresh(int seed = 1)
        {
            var g = G.NewGame(seed);
            g.Members = new List<Adventurer> { g.Members[0] };
            g.Gold = 2000 * Data.K;
            return g;
        }

        [Test]
        public void 申請先付費_隔天審核_第一件一定通過()
        {
            var g = Fresh();
            var s = T.Spot(g, Data.Tavern);
            int gold = g.Gold;
            var a = Town.Apply(g, Data.Tavern, s.X, s.Y);
            Assert.That(a, Is.Not.Null);
            Assert.That(g.Gold, Is.EqualTo(gold - Data.BuildCost(Data.Tavern, 1).Gold));
            Assert.That(g.Buildings.Any(b => b.Id == Data.Tavern), Is.False);
            // 申請中的位置不能再用
            Assert.That(Town.WhyNotApply(g, Data.Inn, s.X, s.Y), Is.Not.Null);
            Day.EndDay(g);
            Assert.That(g.Applications, Is.Empty);
            var t = g.Buildings.Single(b => b.Id == Data.Tavern);
            Assert.That(t.Owner, Is.EqualTo(Data.OwnerGuild));
            Assert.That(t.Building, Is.GreaterThan(0));
            Assert.That(g.Story.Flags, Does.Contain("granted"));
        }

        [Test]
        public void 信任度不足會駁回_退費並且暫時不能再申請()
        {
            var g = Fresh();
            g.Story.Flags.Add("granted");
            g.Trust = 5;
            var s = T.Spot(g, Data.Temple);
            g.Items[Data.Ore] = 50;
            int gold = g.Gold;
            Town.Apply(g, Data.Temple, s.X, s.Y);
            Day.EndDay(g);
            Assert.That(g.Applications, Is.Empty);
            Assert.That(g.Buildings.Any(b => b.Id == Data.Temple), Is.False);
            Assert.That(g.Gold, Is.EqualTo(gold - Town.GuildTax(g, 0)));
            Assert.That(Town.WhyNotApplyAny(g, Data.Temple), Does.Contain("駁回"));
            T.SkipDays(g, Town.RejectCooldown);
            Assert.That(Town.WhyNotApplyAny(g, Data.Temple), Is.Null);
        }

        [Test]
        public void 信任度剛好夠時可能附條件_付錢就開工()
        {
            for (int seed = 1; seed < 40; seed++)
            {
                var g = Fresh(seed);
                g.Story.Flags.Add("granted");
                g.Trust = Data.TrustFor(Data.Inn, 1);
                var s = T.Spot(g, Data.Inn);
                Town.Apply(g, Data.Inn, s.X, s.Y);
                Day.EndDay(g);
                var a = g.Applications.FirstOrDefault();
                if (a == null) continue;
                Assert.That(a.Status, Is.EqualTo(Town.Conditional));
                int gold = g.Gold;
                Town.Accept(g, a.Id);
                Assert.That(g.Gold, Is.EqualTo(gold - a.Extra));
                Assert.That(g.Buildings.Any(b => b.Id == Data.Inn), Is.True);
                return;
            }
            Assert.Fail("40 個種子都直接通過，附條件的情況沒有出現");
        }

        [Test]
        public void 撤回申請全額退費()
        {
            var g = Fresh();
            var s = T.Spot(g, Data.Weapon);
            g.Items[Data.Ore] = 5;
            int gold = g.Gold;
            var a = Town.Apply(g, Data.Weapon, s.X, s.Y);
            Town.Withdraw(g, a.Id);
            Assert.That(g.Gold, Is.EqualTo(gold));
            Assert.That(G.Get(g.Items, Data.Ore), Is.EqualTo(5));
            Assert.That(g.Applications, Is.Empty);
        }

        [Test]
        public void 領主的建築不能升級或拆除_民宅不能申請()
        {
            var g = Fresh();
            var manor = g.Buildings.First(b => b.Id == Data.Manor);
            Assert.That(Town.WhyNotApplyUpgrade(g, manor.Uid), Is.Not.Null);
            Assert.That(Actions.WhyNotDemolish(g, manor.Uid), Is.Not.Null);
            Assert.That(Town.WhyNotApplyAny(g, Data.House), Is.Not.Null);
        }

        [Test]
        public void 升級也要申請_通過後才開始施工()
        {
            var g = Fresh();
            g.Story.Flags.Add("granted");
            g.Trust = 90;
            g.Items[Data.Ore] = 50;
            var guild = T.GuildOf(g);
            Town.ApplyUpgrade(g, guild.Uid);
            Assert.That(guild.Lv, Is.EqualTo(1));
            Day.EndDay(g);
            Assert.That(guild.Lv, Is.EqualTo(2));
            Assert.That(guild.Building, Is.GreaterThan(0));
        }

        [Test]
        public void 領主會自己在鎮上蓋民宅()
        {
            var g = Fresh();
            g.Fame = 100;
            T.SkipDays(g, 9);
            var houses = g.Buildings.Where(b => b.Id == Data.House).ToList();
            Assert.That(houses.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(houses.All(h => h.Owner == Data.OwnerLord), Is.True);
        }

        [Test]
        public void 領主用建設資金蓋公共建築_捐款與提案()
        {
            var g = Fresh();
            g.Fame = 200;
            T.SkipDays(g, 6);
            Assert.That(g.Buildings.Any(b => b.Id == Data.Training && b.Owner == Data.OwnerLord), Is.True, "領主會先蓋城防軍的訓練場");
            // 捐款：建設資金增加、信任上升（一天最多 +5）
            int fund = g.LordFund;
            double trust = g.Trust;
            Builders.Donate(g, 500 * Data.K);
            Assert.That(g.LordFund, Is.EqualTo(fund + 500 * Data.K));
            Assert.That(g.Trust, Is.EqualTo(Math.Min(100, trust + 5)).Within(0.01));
            // 提案：信任夠才採納，採納後優先
            for (int i = 0; i < 3; i++) Actions.Place(g, Data.House, Bot.FindSpot(g, Data.House).Value.X, Bot.FindSpot(g, Data.House).Value.Y, 0, Data.OwnerLord);
            g.Trust = 20;
            Assert.That(Builders.WhyNotPropose(g, Data.Well), Does.Contain("信任"));
            g.Trust = 60;
            Assert.That(Builders.WhyNotPropose(g, Data.Well), Is.Null);
            Builders.Propose(g, Data.Well);
            Assert.That(Builders.NextProject(g), Is.EqualTo(Data.Well));
            g.LordFund = 100000;
            T.SkipDays(g, 1);
            Assert.That(g.Buildings.Any(b => b.Id == Data.Well), Is.True);
            Assert.That(g.LordProject, Is.Null);
        }

        [Test]
        public void 居民蓋農地與畜牧場_畜牧場賣獸皮給公會()
        {
            var g = Fresh();
            for (int i = 0; i < 6; i++) { var sp = Bot.FindSpot(g, Data.House).Value; Actions.Place(g, Data.House, sp.X, sp.Y, 0, Data.OwnerLord); }
            T.SkipDays(g, 9);
            Assert.That(g.Buildings.Any(b => b.Id == Data.Farm && b.Owner == Data.OwnerResidents), Is.True);
            Assert.That(g.Buildings.Any(b => b.Id == Data.Ranch && b.Owner == Data.OwnerResidents), Is.True);
            int hides = G.Get(g.Items, Data.Hide);
            T.SkipDays(g, 3);
            Assert.That(G.Get(g.Items, Data.Hide), Is.GreaterThan(hides), "畜牧場會把獸皮賣給公會");
            Assert.That(Builders.FoodRatio(g), Is.GreaterThan(0));
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        [Test]
        public void 訓練場要守兵隊長認可_城防協議打折_塔樓加強守兵()
        {
            var g = Fresh();
            var sp = Bot.FindSpot(g, Data.Training).Value;
            Actions.Place(g, Data.Training, sp.X, sp.Y, 0, Data.OwnerLord);
            Assert.That(Builders.TrainingOpen(g), Is.False);
            g.Story.Seen.Add("ch1_end");
            Assert.That(Builders.TrainingOpen(g), Is.True);
            int fee = Economy.TrainingCost(g, 1);
            g.Story.Flags.Add("pact");
            Assert.That(Economy.TrainingCost(g, 1), Is.LessThan(fee));
            Assert.That(Builders.TrainingSlots(g), Is.GreaterThan(2));
            g.Raid = new Raid { Day = g.Day, Count = 3, Rank = 2 };
            int power = Raids.GuardPower(g);
            var tp = Bot.FindSpot(g, Data.Tower).Value;
            Actions.Place(g, Data.Tower, tp.X, tp.Y, 0, Data.OwnerLord);
            Assert.That(Raids.GuardPower(g), Is.GreaterThan(power));
        }

        [Test]
        public void 劇情_開場_申請_攻破洞窟()
        {
            var g = Fresh();
            Story.Check(g);
            Assert.That(g.Story.Showing, Is.EqualTo("arrive"));
            Story.Finish(g);
            Assert.That(g.Story.Showing, Is.Null);
            Assert.That(Story.Active(g).Select(x => x.o.Id), Does.Contain("o_apply"));
            var s = T.Spot(g, Data.Tavern);
            Town.Apply(g, Data.Tavern, s.X, s.Y);
            Story.Check(g);
            Assert.That(g.Story.Showing, Is.EqualTo("first_apply"));
            Story.Finish(g);
            Day.EndDay(g);
            Assert.That(g.Story.Showing, Is.EqualTo("first_granted"));
            Story.Finish(g);
            Assert.That(g.Story.Done, Does.Contain("o_apply"));
            double trust = g.Trust;
            g.Cleared = 1;
            Story.Check(g);
            Assert.That(g.Story.Showing, Is.EqualTo("goblins_cleared"));
            Story.Finish(g);
            Assert.That(g.Trust, Is.EqualTo(trust + 10).Within(0.001));
            Assert.That(g.Story.Done, Does.Contain("o_goblin"));
        }

        [Test]
        public void 申請與劇情可以存檔讀回()
        {
            var g = Fresh();
            Story.Check(g);
            var s = T.Spot(g, Data.Tavern);
            Town.Apply(g, Data.Tavern, s.X, s.Y);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Applications.Count, Is.EqualTo(1));
            Assert.That(back.Story.Showing, Is.EqualTo("arrive"));
            Assert.That(Save.Serialize(back), Is.EqualTo(Save.Serialize(g)));
        }

        // ── 第二階段：櫃台、工人、收購 ──
        [Test]
        public void 一天從早上六點開始_營業時間外櫃台不處理()
        {
            var g = G.NewGame(1);
            Assert.That(Guild.Hour(g), Is.EqualTo(6));
            Assert.That(Guild.IsOpen(g), Is.False);
            g.Time = Sim.DaySeconds * 2 / 24.0; // 8 點
            Assert.That(Guild.IsOpen(g), Is.True);
            g.Time = Sim.DaySeconds * 14 / 24.0; // 20 點
            Assert.That(Guild.IsOpen(g), Is.False);
            Assert.That(Guild.WhyNotHours(10, 12), Is.Not.Null);
            Guild.SetHours(g, 22, 6);
            Assert.That(Guild.OpenHours(g), Is.EqualTo(8));
            g.Time = 0; // 6 點
            Assert.That(Guild.IsOpen(g), Is.False);
            g.Time = Sim.DaySeconds * 20 / 24.0; // 凌晨 2 點
            Assert.That(Guild.IsOpen(g), Is.True);
        }

        [Test]
        public void 冒險者賣素材_工人處理_公會付錢進倉庫()
        {
            var g = G.NewGame(1);
            g.Gold = 1000 * Data.K;
            Guild.Hire(g, g.WorkerCands[0].Id, Guild.PostBuy);
            var m = g.Members[1];
            m.Bag[Data.Ore] = 3;
            int pocket = m.Gold;
            Guild.QueueSell(g, m);
            Guild.QueueSell(g, m);
            Assert.That(Guild.Queue(g, Guild.PostBuy), Is.EqualTo(1));
            // 還沒開門
            Guild.Step(g, 0.5 * T.Scale);
            Assert.That(Guild.Queue(g, Guild.PostBuy), Is.EqualTo(1));
            g.Time = Sim.DaySeconds * 4 / 24.0;
            for (int i = 0; i < 10; i++) Guild.Step(g, 0.1 * T.Scale);
            Assert.That(Guild.Queue(g, Guild.PostBuy), Is.EqualTo(0));
            Assert.That(G.Get(g.Items, Data.Ore), Is.EqualTo(3));
            Assert.That(m.Gold, Is.EqualTo(pocket + 3 * g.BuyPrice[Data.Ore]));
            Assert.That(G.Get(m.Bag, Data.Ore), Is.EqualTo(0));
        }

        [Test]
        public void 沒有工人時公會長兼著做比較慢()
        {
            var g = G.NewGame(1);
            Assert.That(Guild.PostRate(g, Guild.PostBuy), Is.EqualTo(Guild.MasterRate));
            g.Gold = 1000 * Data.K;
            Guild.Hire(g, g.WorkerCands[0].Id, Guild.PostBuy);
            Assert.That(Guild.PostRate(g, Guild.PostBuy), Is.GreaterThan(Guild.MasterRate));
        }

        [Test]
        public void 營業太久要付加班費()
        {
            var g = G.NewGame(1);
            var w = new Worker { Id = 1, Name = "測試", Skill = 1, Wage = 10 };
            Assert.That(Guild.WageToday(g, w), Is.EqualTo(10));
            Guild.SetHours(g, 6, 22);
            Assert.That(Guild.WageToday(g, w), Is.EqualTo(14));
        }

        [Test]
        public void 值夜_打烊時有人值夜才馬上發布緊急委託()
        {
            var g = G.NewGame(1);
            g.Gold = 1000 * Data.K;
            var w = g.WorkerCands[0];
            Guild.Hire(g, w.Id, Guild.PostBuy);
            Assert.That(Guild.NightWatch(g), Is.False);
            int day = Guild.WageToday(g, w);
            // 打烊時沒人值夜：要等
            g.Time = (22 - Guild.DayStartHour) * Sim.DaySeconds / 24.0;
            Assert.That(Guild.IsOpen(g), Is.False);
            g.Raid = new Raid { Day = g.Day, Count = 3, Rank = 1 };
            Raids.Begin(g);
            Assert.That(g.Raid.Waiting, Is.True);
            var adv = G.MakeAdventurer(g, Data.Warrior, 3);
            var sol = G.MakeAdventurer(g, Data.Warrior, 3);
            sol.Soldier = true;
            Assert.That(Raids.Fights(g, adv), Is.False);
            Assert.That(Raids.Fights(g, sol), Is.True);
            g.Raid.T = Raids.WakeHours;
            Raids.StepPost(g);
            Assert.That(g.Raid.Waiting, Is.False);
            Assert.That(Raids.Fights(g, adv), Is.True);
            // 有人值夜：馬上發布；值夜的薪水比較高、不顧櫃台
            Guild.Assign(g, w.Id, Guild.PostNight);
            Assert.That(Guild.NightWatch(g), Is.True);
            Assert.That(Guild.WageToday(g, w), Is.GreaterThan(day));
            Assert.That(Guild.PostRate(g, Guild.PostBuy), Is.EqualTo(Guild.MasterRate));
            g.Raid = new Raid { Day = g.Day, Count = 3, Rank = 1 };
            Raids.Begin(g);
            Assert.That(g.Raid.Waiting, Is.False);
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        [Test]
        public void 成就_開局沒有_玩下去會解鎖()
        {
            Assert.That(Achievements.Defs.Select(d => d.Id).Distinct().Count(), Is.EqualTo(Achievements.Defs.Length));
            Assert.That(Achievements.Defs.All(d => d.Id.All(c => char.IsLetterOrDigit(c) || c == '_')), Is.True, "Id 只能用英數字與底線（Steam 的規定）");
            var g = G.NewGame(1);
            var none = new HashSet<string>();
            Assert.That(Achievements.Check(g, none), Is.Empty);
            DevTools.JumpTo(g, 3);
            var got = Achievements.Check(g, none).Select(d => d.Id).ToList();
            Assert.That(got, Does.Contain("chapter1").And.Contain("chapter3").And.Not.Contain("main_done"));
            // 已解鎖的不會再回報
            var have = new HashSet<string>(got);
            Assert.That(Achievements.Check(g, have), Is.Empty);
            // 機器人玩一陣子會解鎖基本的成就
            var r = Bot.Play(4, 60);
            Assert.That(r.Achievements, Does.Contain("first_quest").And.Contain("chapter1"));
        }

        [Test]
        public void 收集委託_團隊把素材交到櫃台()
        {
            var g = G.NewGame(1);
            var team = g.Teams[0];
            var q = new Quest { Id = 55, Kind = Quests.Collect, Target = Data.Herb, Count = 2, Gold = 60, Fame = 1, Deadline = 9 };
            g.Quests.Add(q);
            Quests.Name(g, 55, team.Id);
            var m = Guild.TeamMembers(g, team)[0];
            m.Bag[Data.Herb] = 3;
            Quests.DeliverFromBag(g, m);
            Assert.That(g.Quests.Contains(q), Is.False);
            Assert.That(G.Get(m.Bag, Data.Herb), Is.EqualTo(1));
        }

        [Test]
        public void 陣亡或離開的人退出團隊_沒人的團隊解散()
        {
            var g = G.NewGame(1);
            var team = g.Teams[0];
            foreach (var id in team.Members.ToList()) Guild.LeaveTeam(g, id);
            Assert.That(g.Teams, Is.Empty);
        }

        [Test]
        public void 領主一直掛著攻破下一個地城的委託()
        {
            var g = G.NewGame(1);
            Day.EndDay(g);
            Assert.That(g.Quests.Any(q => q.From == Quests.LordClient && q.Target == "0"), Is.True);
        }

        [Test]
        public void 地城委託_團隊自己集合出發()
        {
            var g = G.NewGame(1);
            T.Strong(g);
            var live = Sim.MakeLive(g);
            Day.EndDay(g);
            var q = g.Quests.First(x => x.From == Quests.LordClient);
            Quests.Name(g, q.Id, g.Teams[0].Id);
            T.Run(g, 3, live);
            Assert.That(g.Expeditions.Any(e => e.Party.SequenceEqual(g.Teams[0].Members)), Is.True);
            Assert.That(T.Until(g, live, () => !g.Quests.Contains(q), 300), Is.True);
            Assert.That(g.Cleared, Is.EqualTo(1));
        }

        [Test]
        public void 櫃台與團隊可以存檔讀回()
        {
            var g = G.NewGame(1);
            g.Members[1].Bag[Data.Ore] = 2;
            Guild.QueueSell(g, g.Members[1]);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Teams.Count, Is.EqualTo(1));
            Assert.That(back.Jobs.Count, Is.EqualTo(1));
            Assert.That(Save.Serialize(back), Is.EqualTo(Save.Serialize(g)));
        }

        // ── 第三階段：定價與貸款 ──
        [Test]
        public void 店的價格倍率影響售價與吸引力()
        {
            var g = G.NewGame(1);
            int normal = Economy.GearCost(g, Data.Weapon, 2);
            Economy.SetPrice(g, Data.Weapon, 1.5);
            Assert.That(Economy.GearCost(g, Data.Weapon, 2), Is.EqualTo((int)Math.Round(Data.GearPrice(2) * 1.5)));
            Assert.That(Economy.GearCost(g, Data.Weapon, 2), Is.GreaterThan(normal));
            Assert.That(Economy.Appeal(g, Data.Weapon), Is.LessThan(1));
            Economy.SetPrice(g, Data.Tavern, 0.1);
            Assert.That(Economy.PriceMul(g, Data.Tavern), Is.EqualTo(Economy.PriceMin));
            Assert.That(Economy.Appeal(g, Data.Tavern), Is.GreaterThan(1));
        }

        [Test]
        public void 貸款_櫃台借錢_每天還一半_陣亡收不回來()
        {
            var g = G.NewGame(1);
            // 序章還沒開放貸款
            Assert.That(Guild.WantLoan(g, g.Members[1], 999 * Data.K), Is.False);
            g.Story.Chapter = 1;
            g.Gold = 1000 * Data.K;
            g.Time = Sim.DaySeconds * 4 / 24.0;
            var m = g.Members[1];
            m.Gold = 10 * Data.K;
            Assert.That(Guild.WantLoan(g, m, 60 * Data.K), Is.True);
            Assert.That(Guild.WantLoan(g, m, 60 * Data.K), Is.False);
            for (int i = 0; i < 30; i++) Guild.Step(g, 0.1 * T.Scale);
            Assert.That(m.Gold, Is.EqualTo(60 * Data.K));
            Assert.That(m.Debt, Is.EqualTo((int)Math.Round(50 * Data.K * (1 + g.LoanRate))));
            Assert.That(g.Gold, Is.EqualTo(950 * Data.K));
            int debt = m.Debt;
            int got = Guild.CollectDebts(g);
            Assert.That(got, Is.EqualTo(30 * Data.K));
            Assert.That(m.Debt, Is.EqualTo(debt - 30 * Data.K));
            Guild.WriteOff(g, m);
            Assert.That(g.Stats.BadDebt, Is.EqualTo(debt - 30 * Data.K));
            // 關掉貸款、超過上限都不借
            var a = g.Members[2];
            a.Gold = 0;
            Guild.SetLoan(g, true, 0.1, 20);
            Assert.That(Guild.WantLoan(g, a, 60 * Data.K), Is.False);
            Guild.SetLoan(g, false, 0.1, 500);
            Assert.That(Guild.WantLoan(g, a, 60 * Data.K), Is.False);
        }

        [Test]
        public void 定價與貸款可以存檔讀回()
        {
            var g = G.NewGame(1);
            Economy.SetPrice(g, Data.Inn, 1.3);
            g.Members[1].Debt = 40;
            Guild.SetLoan(g, true, 0.2, 200);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(Economy.PriceMul(back, Data.Inn), Is.EqualTo(1.3));
            Assert.That(back.Members[1].Debt, Is.EqualTo(40));
            Assert.That(back.LoanRate, Is.EqualTo(0.2));
        }

        // ── 第四階段：偵察兵與公會兵 ──
        [Test]
        public void 偵察兵探查_回來時回報_能找到新地城()
        {
            bool found = false;
            for (int seed = 1; seed < 30 && !found; seed++)
            {
                var g = G.NewGame(seed);
                g.Gold = 1000 * Data.K;
                g.ScoutCands[0].Skill = 3;
                Staff.HireScout(g, g.ScoutCands[0].Id);
                var sc = g.Scouts[0];
                g.Cleared = 1;
                Staff.SendScout(g, sc.Id, Data.Forest);
                Assert.That(Staff.WhyNotSendScout(g, sc.Id, Data.Meadow), Does.Contain("探查"));
                for (double t = 0; t < Staff.Hours(Data.Forest) + 1; t += 0.5) Staff.Step(g, 0.5 * T.Scale);
                Assert.That(g.ScoutReports, Is.Not.Empty);
                found = g.Discovered == 2;
            }
            Assert.That(found, Is.True);
        }

        [Test]
        public void 沒發現的地城不能去_公會長的遠征只能帶公會兵()
        {
            var g = G.NewGame(1);
            g.Cleared = 1;
            Assert.That(Actions.WhyNotSend(g, 1, new List<int> { G.MasterId }), Does.Contain("發現"));
            g.Discovered = 2;
            Assert.That(Actions.WhyNotSend(g, 1, new List<int> { G.MasterId }), Is.Null);
            Assert.That(Actions.WhyNotSend(g, 0, new List<int> { G.MasterId, g.Members[1].Id }), Does.Contain("公會兵"));
            Assert.That(Actions.WhyNotSend(g, 0, new List<int> { g.Members[1].Id }, true), Is.Null);
            g.Gold = 1000 * Data.K;
            var c = g.SoldierCands[0];
            Staff.HireSoldier(g, c.Id);
            var soldier = G.Member(g, c.Id);
            Assert.That(soldier.Soldier, Is.True);
            Assert.That(soldier.Team, Is.EqualTo(0));
            Assert.That(Actions.WhyNotSend(g, 0, new List<int> { G.MasterId, soldier.Id }), Is.Null);
        }

        [Test]
        public void 公會兵領薪水_不算冒險者人數()
        {
            var g = G.NewGame(1);
            g.Gold = 1000 * Data.K;
            int hired = G.HiredCount(g);
            var c = g.SoldierCands[0];
            Staff.HireSoldier(g, c.Id);
            Assert.That(G.HiredCount(g), Is.EqualTo(hired));
            var soldier = G.Member(g, c.Id);
            int pocket = soldier.Gold;
            Day.EndDay(g);
            Assert.That(soldier.Gold, Is.EqualTo(pocket + Staff.SoldierWage(soldier)));
        }

        [Test]
        public void 偵察與公會兵可以存檔讀回()
        {
            var g = G.NewGame(1);
            g.Gold = 1000 * Data.K;
            Staff.HireScout(g, g.ScoutCands[0].Id);
            Staff.SendScout(g, g.Scouts[0].Id, Data.Meadow);
            Staff.HireSoldier(g, g.SoldierCands[0].Id);
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Scouts[0].Region, Is.EqualTo(Data.Meadow));
            Assert.That(back.Members.Count(m => m.Soldier), Is.EqualTo(1));
            Assert.That(Save.Serialize(back), Is.EqualTo(Save.Serialize(g)));
        }

        // ── 第五階段：外來商人 ──
        static Game WithMerchants()
        {
            var g = G.NewGame(1);
            g.Gold = 2000 * Data.K;
            g.Items[Data.Ore] = 20;
            Merchants.StoryArrivals(g);
            return g;
        }

        [Test]
        public void 商人進駐開店_店不算公會的等級()
        {
            var g = WithMerchants();
            Assert.That(g.Merchants.Count, Is.EqualTo(2));
            var marco = g.Merchants.Single(m => m.Name == "奧斯瓦德");
            Assert.That(Merchants.ShopsOf(g, marco).Count, Is.EqualTo(2));
            Assert.That(G.LevelOf(g, Data.Armor), Is.EqualTo(0));
            // 公會還是可以申請自己的防具店
            Assert.That(Town.WhyNotApplyAny(g, Data.Armor), Is.Null);
        }

        [Test]
        public void 市集用地談判_協調成功就由公會拿下()
        {
            var g = WithMerchants();
            var marco = g.Merchants.Single(m => m.Name == "奧斯瓦德");
            marco.Rel = 50;
            Merchants.StartTalk(g, marco, new List<string>());
            Assert.That(g.Talk, Is.Not.Null);
            Assert.That(Merchants.Private(g, "deal"), Does.Contain("退出"));
            Assert.That(Merchants.WhyNotPrivate(g, "deal"), Is.Not.Null);
            T.SkipDays(g, Merchants.TalkDays);
            Assert.That(g.Talk, Is.Null);
            Assert.That(g.Plots.Count, Is.EqualTo(1));
            Assert.That(g.Story.Flags, Does.Contain("market_won"));
            // 用地上申請的建築直接通過
            g.Trust = 0;
            g.Story.Flags.Add("granted");
            var p = g.Plots[0];
            Assert.That(Town.Apply(g, Data.Weapon, p.X, p.Y), Is.Not.Null);
            Day.EndDay(g);
            Assert.That(g.Buildings.Any(b => b.Id == Data.Weapon && b.Owner == Data.OwnerGuild), Is.True);
        }

        [Test]
        public void 市集用地談判_對手籌碼多時商人拿下並開店()
        {
            var g = WithMerchants();
            var marco = g.Merchants.Single(m => m.Name == "奧斯瓦德");
            marco.Gold = 5000 * Data.K;
            g.Trust = 0;
            Merchants.StartTalk(g, marco, new List<string>());
            Merchants.SetOffer(g, 0);
            int shops = Merchants.ShopsOf(g, marco).Count;
            T.SkipDays(g, Merchants.TalkDays);
            Assert.That(Merchants.ShopsOf(g, marco).Count, Is.EqualTo(shops + 1));
            Assert.That(g.Plots, Is.Empty);
        }

        [Test]
        public void 合夥每天分紅_收購商人的店()
        {
            var g = WithMerchants();
            var gerda = g.Merchants.Single(m => m.Name == "瑪格");
            Assert.That(Merchants.WhyNotPartner(g, gerda.Id), Does.Contain("關係"));
            gerda.Rel = 40;
            Merchants.Partner(g, gerda.Id);
            Assert.That(gerda.Partner, Is.True);
            Merchants.Earn(g, gerda, 100);
            int gold = g.Gold;
            Merchants.Daily(g, new List<string>());
            Assert.That(g.Gold - gold, Is.EqualTo((int)Math.Round(100 * Merchants.PartnerShare)));
            var shop = Merchants.ShopsOf(g, gerda)[0];
            Assert.That(Merchants.WhyNotBuyout(g, shop.Uid), Is.Null);
            Merchants.Buyout(g, shop.Uid);
            Assert.That(shop.Owner, Is.EqualTo(Data.OwnerGuild));
            Assert.That(G.LevelOf(g, Data.Weapon), Is.EqualTo(1));
        }

        [Test]
        public void 劇情選擇_收購金秤商會()
        {
            var g = WithMerchants();
            g.Story.Seen.AddRange(new[] { "arrive", "ch1_end", "ch2_start", "talk_done", "mine_found" });
            g.Story.Flags.Add("market_done");
            g.Discovered = 3;
            g.Cleared = 3;
            g.Story.Showing = null;
            g.Story.Seen.AddRange(Story.Scenes.Select(x => x.Id).Where(id => id != "ch2_end"));
            Story.Check(g);
            Assert.That(g.Story.Showing, Is.EqualTo("ch2_end"));
            Story.Finish(g, 2);
            Assert.That(g.Merchants.Any(m => m.Name == "奧斯瓦德"), Is.False);
            Assert.That(g.Buildings.Count(b => b.Owner == Data.OwnerGuild && (b.Id == Data.Armor || b.Id == Data.Tavern)), Is.EqualTo(2));
            Assert.That(g.Story.Chapter, Is.EqualTo(3));
        }

        [Test]
        public void 商人與談判可以存檔讀回()
        {
            var g = WithMerchants();
            Merchants.StartTalk(g, g.Merchants[1], new List<string>());
            var back = Save.Deserialize(Save.Serialize(g));
            Assert.That(back, Is.Not.Null);
            Assert.That(back.Merchants.Count, Is.EqualTo(2));
            Assert.That(back.Talk, Is.Not.Null);
            Assert.That(Save.Serialize(back), Is.EqualTo(Save.Serialize(g)));
        }

        // ── 第六階段：突襲 ──
        [Test]
        public void 突襲_魔物攻進城鎮_大家迎戰_依貢獻分獎金()
        {
            var g = G.NewGame(1);
            T.Strong(g);
            g.Story.Chapter = 3;
            var live = Sim.MakeLive(g);
            Raids.Schedule(g, g.Day, true);
            g.Raid.Hour = 7;
            var raid = g.Raid;
            Assert.That(T.Until(g, live, () => raid.Active, 30), Is.True);
            Assert.That(T.Until(g, live, () => live.Monsters.Any(x => x.Scene == Sim.Town), 30), Is.True);
            Assert.That(T.Until(g, live, () => g.Raid == null, 200), Is.True);
            Assert.That(raid.Killed, Is.GreaterThan(0));
            Assert.That(raid.Contrib.Values.Sum(), Is.GreaterThan(0));
            Assert.That(g.RaidsDefended, Is.EqualTo(1));
            Assert.That(g.NextRaidDay, Is.GreaterThan(g.Day));
        }

        [Test]
        public void 沒人防守時魔物衝進公會搶錢()
        {
            var g = G.NewGame(1);
            g.Members = new List<Adventurer> { g.Members[0] };
            g.MasterOutUntil = 99;
            g.Story.Chapter = 3;
            g.Gold = 500 * Data.K;
            var live = Sim.MakeLive(g);
            Raids.Schedule(g, g.Day, true);
            g.Raid.Hour = 7;
            g.Raid.Rank = 12;
            var raid = g.Raid;
            Assert.That(T.Until(g, live, () => g.Raid == null, 300), Is.True);
            Assert.That(raid.Reached, Is.GreaterThan(0));
            Assert.That(g.Gold, Is.LessThan(500 + raid.Pool));
        }

        [Test]
        public void 城防協議_要先守住一次_信任不夠要付裝備費()
        {
            var g = G.NewGame(1);
            Assert.That(Raids.WhyNotPact(g), Does.Contain("守住"));
            g.RaidsDefended = 1;
            g.Trust = 20;
            g.Gold = 500 * Data.K;
            Raids.SignPact(g);
            Assert.That(g.Gold, Is.EqualTo(500 * Data.K - Raids.PactCost));
            Assert.That(Raids.Pact(g), Is.True);
        }

        [Test]
        public void 結局_打倒深淵之主後主線完成但可以繼續玩()
        {
            var g = G.NewGame(1);
            g.Story.Seen.AddRange(Story.Scenes.Select(x => x.Id).Where(id => id != "ending"));
            g.Story.Chapter = 4;
            g.Story.Flags.Add("abyss");
            Story.Check(g);
            Assert.That(g.Story.Showing, Is.EqualTo("ending"));
            Story.Finish(g);
            Assert.That(g.Story.Flags, Does.Contain("main_done"));
            Assert.That(g.Over, Is.Null);
            Assert.That(Story.Active(g).Any(x => x.o.Id == "o_free"), Is.True);
        }

        [Test]
        public void 第四章保留封印用的魔晶()
        {
            var g = G.NewGame(1);
            var cost = new Dictionary<string, int> { [Data.Crystal] = 1 };
            g.Items[Data.Crystal] = 5;
            Assert.That(Economy.SealReserve(g, cost), Is.False);
            g.Story.Chapter = 4;
            Assert.That(Economy.SealReserve(g, cost), Is.True);
            g.Items[Data.Crystal] = 6;
            Assert.That(Economy.SealReserve(g, cost), Is.False);
        }

        // ── 第七階段：成長 ──
        [Test]
        public void 公會等級_點數越多等級越高_可以受理更多委託()
        {
            var g = G.NewGame(1);
            Assert.That(Growth.Rank(g), Is.EqualTo("E"));
            Assert.That(Growth.ActiveMax(g), Is.EqualTo(3));
            g.Stats.QuestsDone = 30;
            g.Fame = 100;
            Assert.That(Growth.RankIndex(g), Is.GreaterThanOrEqualTo(2));
            Assert.That(Growth.ActiveMax(g), Is.GreaterThan(3));
            Assert.That(Growth.RewardMul(g), Is.GreaterThan(1));
        }

        [Test]
        public void 繁榮度與城鎮規模_鎮以上會有新商人進駐()
        {
            var g = G.NewGame(1);
            Assert.That(Growth.Stage(g), Is.EqualTo(0));
            g.Fame = 200;
            Assert.That(Growth.Stage(g), Is.GreaterThanOrEqualTo(1));
            Assert.That(Growth.HouseLimit(g), Is.GreaterThan(6));
            g.Story.Chapter = 3;
            for (int i = 0; i < 10; i++) Day.EndDay(g);
            Assert.That(g.Stage, Is.GreaterThanOrEqualTo(1));
            Assert.That(g.Merchants.Count, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void 深淵裂隙要主線完成才找得到()
        {
            bool found = false;
            for (int seed = 1; seed < 40 && !found; seed++)
            {
                var g = G.NewGame(seed);
                g.Gold = 1000 * Data.K;
                g.ScoutCands[0].Skill = 3;
                Staff.HireScout(g, g.ScoutCands[0].Id);
                g.Discovered = Data.RiftIndex;
                g.Cleared = Data.RiftIndex;
                Staff.SendScout(g, g.Scouts[0].Id, Data.Wastes);
                for (double t = 0; t < 20; t += 0.5) Staff.Step(g, 0.5 * T.Scale);
                Assert.That(g.Discovered, Is.EqualTo(Data.RiftIndex));
                g.Story.Flags.Add("main_done");
                if (g.Scouts.Count == 0) continue;
                g.Scouts[0].HurtUntil = 0;
                Staff.SendScout(g, g.Scouts[0].Id, Data.Wastes);
                for (double t = 0; t < 20; t += 0.5) Staff.Step(g, 0.5 * T.Scale);
                found = g.Discovered == Data.RiftIndex + 1;
            }
            Assert.That(found, Is.True);
        }

        // ── 測試工具 ──
        [Test]
        public void 測試工具_跳到每一章都會播那一章的開頭()
        {
            for (int ch = 1; ch <= 4; ch++)
            {
                var g = G.NewGame(1);
                DevTools.JumpTo(g, ch);
                Assert.That(g.Story.Showing, Is.EqualTo($"ch{ch}_start"), $"第 {ch} 章");
                Story.Finish(g);
                Assert.That(Story.Active(g).Where(x => !x.done).Select(x => x.o.Id), Does.Not.Contain("o_apply"));
                Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
            }
        }

        [Test]
        public void 測試工具_立刻突襲與攻破地城()
        {
            var g = G.NewGame(1);
            var live = Sim.MakeLive(g);
            DevTools.Strengthen(g, 3000);
            DevTools.RaidNow(g);
            Assert.That(T.Until(g, live, () => g.Raid == null, 300), Is.True);
            DevTools.ClearNext(g);
            Assert.That(g.Cleared, Is.EqualTo(1));
        }

        // ── 試玩版 ──
        [Test]
        public void 試玩版_第一章結束後不會進入第二章()
        {
            try
            {
                License.Full = false;
                var g = G.NewGame(1);
                DevTools.JumpTo(g, 2);
                g.Story.Showing = null;
                Story.Check(g);
                Assert.That(g.Story.Showing, Is.Null);
                Assert.That(License.TrialOver(g), Is.True);
                License.Full = true;
                Story.Check(g);
                Assert.That(g.Story.Showing, Is.EqualTo("ch2_start"));
            }
            finally
            {
                License.Full = true;
            }
        }

        // ── 獎勵 ──
        [Test]
        public void 獎勵_每天有次數上限_隔天重置()
        {
            var g = G.NewGame(1);
            int gold = g.Gold;
            Boosts.Apply(g, Boosts.Gold);
            Boosts.Apply(g, Boosts.Gold);
            Assert.That(Boosts.WhyNot(g, Boosts.Gold), Does.Contain("用完"));
            Assert.That(g.Gold, Is.EqualTo(gold + 2 * Boosts.GoldAmount(g)));
            Assert.That(Boosts.WhyNot(g, Boosts.Build), Is.Not.Null);
            var s = T.Spot(g, Data.Tavern);
            var b = Actions.Build(g, Data.Tavern, s.X, s.Y);
            int days = b.Building;
            Boosts.Apply(g, Boosts.Build, b.Uid);
            Assert.That(b.Building, Is.EqualTo(days - 1));
            Day.EndDay(g);
            Assert.That(Boosts.Left(g, Boosts.Gold), Is.EqualTo(Boosts.Limit(Boosts.Gold)));
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        // ── 支線 ──
        [Test]
        public void 支線_提歐的成長_提出接受完成()
        {
            var g = G.NewGame(1);
            Story.Check(g);
            Assert.That(SideQuests.Status(g, "kai_first"), Is.Null);
            g.Story.Showing = null;
            g.Story.Chapter = 1;
            Story.Check(g);
            Assert.That(SideQuests.Status(g, "kai_first"), Is.EqualTo(SideQuests.Offered));
            Assert.That(SideQuests.HasOffer(g, "提歐"), Is.True);
            g.Story.Showing = null;
            SideQuests.Accept(g, "kai_first");
            Assert.That(g.Story.Showing, Is.EqualTo("side_offer:kai_first"));
            Story.Finish(g);
            var kai = g.Members.First(m => m.Name == "提歐");
            kai.Weapon = 2;
            kai.Armor = 2;
            G.GainXp(kai, 2000);
            int gold = g.Gold;
            Story.Check(g);
            Assert.That(SideQuests.Status(g, "kai_first"), Is.EqualTo(SideQuests.Done));
            Assert.That(g.Gold, Is.EqualTo(gold + 100 * Data.K));
            Assert.That(g.Story.Showing == "side_done:kai_first" || g.Story.Queue.Contains("side_done:kai_first"), Is.True);
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        [Test]
        public void 支線_領主的日記_守兵與傭兵_灰袍旅人的請求()
        {
            var g = G.NewGame(1);
            DevTools.JumpTo(g, 3);
            g.Story.Showing = null;
            g.Fame = 200;
            if (!g.Story.Flags.Contains("pact")) g.Story.Flags.Add("pact");
            Story.Check(g);
            foreach (var id in new[] { "lord_diary", "byron_drill", "keeper_tablet" })
            {
                Assert.That(SideQuests.Status(g, id), Is.EqualTo(SideQuests.Offered), id);
                g.Story.Showing = null;
                g.Story.Queue.Clear();
            }
            Assert.That(SideQuests.HasOffer(g, Town.LordName), Is.True);
            // 同時最多 3 條：先把其他提出的支線清掉
            foreach (var k in g.Side.Keys.ToList()) if (k != "lord_diary" && k != "byron_drill" && k != "keeper_tablet") g.Side.Remove(k);
            foreach (var id in new[] { "lord_diary", "byron_drill", "keeper_tablet" }) SideQuests.Accept(g, id);
            Assert.That(g.Side.Count(kv => kv.Value == SideQuests.Active), Is.EqualTo(3));
            // 日記：攻破三個地城
            foreach (int d in new[] { 1, 2, 3 }) SideQuests.OnDungeonClear(g, d, new List<int> { G.MasterId });
            // 演習：公會兵補到 3 位，再守住一次突襲
            while (g.Members.Count(m => m.Soldier) < 3)
            {
                var s = G.MakeAdventurer(g, Data.Warrior, 5);
                s.Soldier = true;
                g.Members.Add(s);
            }
            g.RaidsDefended++;
            // 石碑：在西側荒地打倒 18 隻
            int crystal = G.Get(g.Items, Data.Crystal);
            for (int i = 0; i < 18; i++) SideQuests.OnFieldKill(g, Data.Wastes);
            Story.Check(g);
            foreach (var id in new[] { "lord_diary", "byron_drill", "keeper_tablet" })
                Assert.That(SideQuests.Status(g, id), Is.EqualTo(SideQuests.Done), id);
            Assert.That(G.Get(g.Items, Data.Crystal), Is.EqualTo(crystal + 1));
            // 演習完成後，城防協議的守兵戰力從 ×1.6 變成 ×2
            g.Raid = new Raid { Day = g.Day, Count = 3, Rank = 2 };
            Assert.That(Raids.GuardPower(g), Is.EqualTo(20));
            g.Story.Flags.Remove("drill");
            Assert.That(Raids.GuardPower(g), Is.EqualTo(16));
            Assert.That(Save.Deserialize(Save.Serialize(g)), Is.Not.Null);
        }

        [Test]
        public void 支線_老兵與鐵匠()
        {
            var g = G.NewGame(1);
            DevTools.JumpTo(g, 3);
            g.Story.Showing = null;
            g.Discovered = 4;
            g.Fame = 100;
            Story.Check(g);
            Assert.That(SideQuests.Status(g, "rock_last"), Is.EqualTo(SideQuests.Offered));
            Assert.That(SideQuests.Status(g, "gerda_hammer"), Is.EqualTo(SideQuests.Offered));
            SideQuests.Accept(g, "rock_last");
            var rock = g.Members.Single(m => m.Name == "格倫");
            Assert.That(rock.Soldier, Is.True);
            SideQuests.OnDungeonClear(g, 3, new List<int> { G.MasterId, rock.Id });
            SideQuests.Accept(g, "gerda_hammer");
            for (int i = 0; i < 15; i++) SideQuests.OnFieldKill(g, Data.Forest);
            Story.Check(g);
            Assert.That(SideQuests.Status(g, "rock_last"), Is.EqualTo(SideQuests.Done));
            Assert.That(SideQuests.Status(g, "gerda_hammer"), Is.EqualTo(SideQuests.Done));
            // 對話排隊一個一個播
            int plays = 0;
            while (g.Story.Showing != null && plays < 10)
            {
                Story.Finish(g);
                plays++;
            }
            Assert.That(g.Story.Queue, Is.Empty);
        }
    }
}
