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
        public static Live Run(Game g, double seconds, Live live = null)
        {
            live = live ?? Sim.MakeLive(g);
            int n = (int)Math.Round(seconds / Sim.Step);
            for (int i = 0; i < n; i++) Sim.Tick(g, live, Sim.Step);
            return live;
        }
        public static bool Until(Game g, Live live, Func<bool> cond, double limit = 600)
        {
            for (double t = 0; t < limit && !cond(); t += Sim.Step) Sim.Tick(g, live, Sim.Step);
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
            Assert.That(Data.XpToNext(7), Is.EqualTo(337));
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
            Assert.That(g.Members[0].Id, Is.EqualTo(G.LordId));
            Assert.That(g.Buildings.Select(b => b.Id), Is.EqualTo(new[] { Data.Guild }));
            Assert.That(G.Capacity(g), Is.EqualTo(4));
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
            Assert.That(g.Gold, Is.EqualTo(400 - Data.BuildCost(Data.Tavern, 1).Gold));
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
            g.Gold = 5000;
            g.Items[Data.Ore] = 100;
            int uid = T.GuildOf(g).Uid;
            Actions.Upgrade(g, uid);
            Assert.That(Actions.WhyNotUpgrade(g, uid), Is.EqualTo("施工中"));
            Assert.That(G.Capacity(g), Is.EqualTo(4));
            T.SkipDays(g, Data.BuildCost(Data.Guild, 2).Days);
            Assert.That(G.Capacity(g), Is.EqualTo(6));
        }

        [Test]
        public void 民宅收稅()
        {
            var g = G.NewGame(1);
            g.Members = new List<Adventurer> { g.Members[0] };
            var s = T.Spot(g, Data.House);
            Actions.Build(g, Data.House, s.X, s.Y);
            Day.EndDay(g);
            int before = g.Gold;
            Day.EndDay(g);
            Assert.That(g.Gold - before, Is.EqualTo(Data.HouseTax(1)));
        }

        [Test]
        public void 鋪路要錢_拆路不退費()
        {
            var g = G.NewGame(1);
            Assert.That(Actions.ToggleRoad(g, 8, 15), Is.True);
            Assert.That(g.Gold, Is.EqualTo(400 - Data.RoadCost));
            Assert.That(Actions.ToggleRoad(g, 8, 15), Is.False);
            Assert.That(g.Gold, Is.EqualTo(400 - Data.RoadCost));
            Assert.That(Actions.WhyNotRoad(g, 0, 0), Is.EqualTo("只能鋪在城鎮裡"));
        }
    }

    public class 公會與領主
    {
        [Test]
        public void 招募需要空位與費用()
        {
            var g = G.NewGame(1);
            var v = G.ToVisitor(G.MakeAdventurer(g, Data.Mage, 3), g.Day + 2, 90);
            g.Visitors.Add(v);
            Actions.Recruit(g, v.Id);
            Assert.That(g.Members.Any(m => m.Id == v.Id), Is.True);
            Assert.That(g.Gold, Is.EqualTo(310));
            var v2 = G.ToVisitor(G.MakeAdventurer(g, Data.Mage, 1), g.Day + 2, 10);
            g.Visitors.Add(v2);
            g.Members.Add(G.MakeAdventurer(g, Data.Rogue, 1));
            Assert.That(Actions.WhyNotRecruit(g, v2.Id), Does.Contain("公會已滿"));
        }

        [Test]
        public void 薪水與付不出薪水()
        {
            var g = G.NewGame(1);
            var a = g.Members[1];
            int before = a.Gold;
            Day.EndDay(g);
            Assert.That(a.Gold, Is.EqualTo(before + Day.Salary(a)));
            int left = 0;
            for (int s = 1; s <= 30; s++)
            {
                var h = G.NewGame(s);
                h.Gold = 0;
                Day.EndDay(h);
                left += 3 - h.Members.Count;
            }
            Assert.That(left, Is.GreaterThan(5));
        }

        [Test]
        public void 張貼招募一定有人來_督工讓施工快一天()
        {
            var g = G.NewGame(1);
            Actions.SetLordAction(g, "recruit");
            Day.EndDay(g);
            Assert.That(g.Visitors.Count, Is.EqualTo(1));
            var h = G.NewGame(1);
            var s = T.Spot(h, Data.Tavern);
            Actions.Build(h, Data.Tavern, s.X, s.Y);
            Actions.SetLordAction(h, "oversee");
            Day.EndDay(h);
            Assert.That(G.LevelOf(h, Data.Tavern), Is.EqualTo(1));
        }

        [Test]
        public void 一年後結束()
        {
            var g = G.NewGame(1);
            g.Members = new List<Adventurer> { g.Members[0] };
            T.SkipDays(g, Data.YearDays);
            Assert.That(g.Over, Is.Not.Null);
            Assert.That(g.Over.Won, Is.False);
            Assert.That(g.Over.Day, Is.EqualTo(Data.YearDays));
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
            T.Run(a, Sim.DaySeconds * 3);
            T.Run(b, Sim.DaySeconds * 3);
            Assert.That(Save.Serialize(a), Is.EqualTo(Save.Serialize(b)));
        }

        [Test]
        public void 有酒館時冒險者會進去花錢()
        {
            var g = G.NewGame(2);
            foreach (var m in g.Members) m.Gold = 500;
            T.Shop(g, Data.Tavern);
            var live = Sim.MakeLive(g);
            int shop = 0;
            for (int d = 0; d < 3; d++)
            {
                T.Run(g, Sim.DaySeconds - 0.5, live);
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
            var e = Actions.Send(g, 0, ids);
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
            T.Run(g, 0.2, live);
            var lordUnit = live.Units.First(u => u.Id == G.LordId);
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
                var live = Sim.MakeLive(g);
                Actions.Send(g, 2, g.Members.Select(m => m.Id).ToList());
                T.Until(g, live, () => g.Expeditions.Count == 0, 600);
                deaths = g.Dead.Count;
                Assert.That(g.Members.Any(m => m.Id == G.LordId), Is.True);
            }
            Assert.That(deaths, Is.GreaterThan(0));
        }

        [Test]
        public void 遠征途中存檔再讀回_可以接著打完()
        {
            var g = G.NewGame(1);
            T.Strong(g);
            var live = Sim.MakeLive(g);
            var e = Actions.Send(g, 0, g.Members.Select(m => m.Id).ToList());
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
            for (double t = 0; t < seconds; t += 0.1) Economy.StepCraft(g, 0.1);
        }

        [Test]
        public void 有素材才會做_做好放進庫存()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Weapon);
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.Null);
            g.Items[Data.Ore] = 4;
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.EqualTo("weapon1"));
            RunCraft(g, Economy.CraftTime("weapon1", 1) + 0.2);
            Assert.That(Economy.StockOf(g, "weapon1"), Is.EqualTo(1));
        }

        [Test]
        public void 冒險者需要哪一階就先做哪一階()
        {
            var g = G.NewGame(1);
            T.Shop(g, Data.Weapon, 3);
            g.Items = new Dictionary<string, int> { [Data.Ore] = 20, [Data.Crystal] = 5 };
            foreach (var m in g.Members) m.Weapon = 4;
            Assert.That(Economy.NextCraft(g, Data.Weapon), Is.EqualTo("weapon3"));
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
            foreach (var m in g.Members) m.Gold = 500;
            var e = Actions.Send(g, 0, g.Members.Select(m => m.Id).ToList());
            Actions.Provision(g, e);
            Assert.That(e.Potions.Values.Sum(), Is.EqualTo(3));
            Assert.That(Economy.StockOf(g, Data.Potion), Is.EqualTo(0));
        }

        [Test]
        public void 領主打造裝備要商店與庫存()
        {
            var g = G.NewGame(1);
            Assert.That(Actions.WhyNotLordGear(g, Data.Weapon), Is.EqualTo("需要武器店"));
            T.Shop(g, Data.Weapon);
            Assert.That(Actions.WhyNotLordGear(g, Data.Weapon), Does.Contain("缺貨"));
            g.Stock["weapon1"] = 2;
            Actions.LordGear(g, Data.Weapon);
            Actions.LordGear(g, Data.Weapon);
            Assert.That(G.Lord(g).Weapon, Is.EqualTo(2));
            Assert.That(Actions.WhyNotLordGear(g, Data.Weapon), Is.EqualTo("升級商店才能打造更好的"));
        }

        [Test]
        public void 討伐委託_完成領獎()
        {
            var g = G.NewGame(1);
            var q = Quests.Make(g);
            for (int i = 0; i < 30 && q.Kind != Quests.Hunt; i++) q = Quests.Make(g);
            g.Quests.Add(q);
            Quests.Accept(g, q.Id);
            int gold = g.Gold;
            for (int i = 0; i < q.Count; i++) Quests.OnFieldKill(g, q.Target);
            Assert.That(g.Quests, Is.Empty);
            Assert.That(g.Gold, Is.EqualTo(gold + q.Gold));
        }

        [Test]
        public void 收集委託_手動交付()
        {
            var g = G.NewGame(1);
            g.Quests.Add(new Quest { Id = 99, Kind = Quests.Collect, Target = Data.Hide, Count = 3, Gold = 50, Fame = 2, Reward = new Dictionary<string, int> { [Data.Crystal] = 1 }, Deadline = 10, Accepted = true });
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
            g.Fame = 10;
            for (int i = 0; i < 4; i++) g.Quests.Add(new Quest { Id = i + 1, Kind = Quests.Collect, Target = Data.Ore, Count = 1, Gold = 1, Fame = 1, Deadline = 1, Accepted = i < 3 });
            Assert.That(Quests.WhyNotAccept(g, 4), Does.Contain("最多"));
            g.Day = 2;
            Quests.Daily(g, new List<string>());
            Assert.That(g.Fame, Is.EqualTo(10 - 3 * Quests.FailFame));
        }

        [Test]
        public void 事件的每個選項都能執行()
        {
            foreach (var id in Events.List)
            {
                for (int i = 0; i < Events.Defs[id].Choices.Length; i++)
                {
                    var g = G.NewGame(3);
                    g.Gold = 1000;
                    g.Items = new Dictionary<string, int> { [Data.Bone] = 5 };
                    for (int k = 0; k < 3; k++) g.Members.Add(G.MakeAdventurer(g, Data.Warrior, 1));
                    g.Event = new GameEvent { Id = id, Day = 3, Who = new List<int> { g.Members[1].Id, g.Members[2].Id } };
                    Assert.That(Events.WhyNotChoose(g, i), Is.Null, $"{id} 第 {i} 個選項");
                    Assert.That(Events.Choose(g, i), Is.Not.Null);
                    Assert.That(g.Event, Is.Null);
                    Assert.That(g.Members.Any(m => m.Id == G.LordId), Is.True);
                }
            }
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

    public class 存檔
    {
        [Test]
        public void 存了再讀回一模一樣()
        {
            var g = G.NewGame(9);
            var s = T.Spot(g, Data.Tavern);
            Actions.Build(g, Data.Tavern, s.X, s.Y);
            Actions.ToggleRoad(g, 8, 15);
            Actions.Send(g, 0, new List<int> { G.LordId, g.Members[1].Id });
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
            Assert.That(Bad(g => g.LordAction = "sleep"), Is.Null);
            Assert.That(Bad(g => g.Items["gold"] = 3), Is.Null);
            Assert.That(Bad(g => { }), Is.Not.Null);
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
            Assert.That(rs.All(r => r.Cleared >= 3), Is.True);
        }
    
        /// <summary>40 局的平衡模擬，和網頁版的紀錄比對用（比較久，要手動指定才會跑）</summary>
        [Test, Explicit]
        public void 平衡模擬_40局()
        {
            var rs = Enumerable.Range(0, 40).Select(i => Bot.Play(i * 7919 + 1)).ToList();
            var won = rs.Where(r => r.Won).ToList();
            TestContext.WriteLine($"勝率 {won.Count / 40.0:P1}、獲勝平均第 {(won.Count > 0 ? won.Average(r => r.Day) : 0):F1} 天、" +
                $"攻破地城分布 {string.Join(",", Enumerable.Range(0, 7).Select(c => rs.Count(r => r.Cleared == c)))}、平均陣亡 {rs.Average(r => r.Deaths):F2} 人、領主平均 {rs.Average(r => r.LordLv):F1} 級");
        }
    }
}
