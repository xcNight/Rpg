// 玩家可以做的事。每個操作都有對應的 WhyNot* 檢查：回傳 null 代表可以做，否則是不能做的原因（給介面顯示）。
// 由網頁版 actions.ts 移植。
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Actions
    {
        public const int MaxParty = 4;

        // ── 建造 ──
        // 玩家蓋建築要先向領主申請（Town.Apply），審核通過才開工。
        // 這裡的 Build／Upgrade 是「直接開工」，給測試與內部使用，不經過審核。
        /// <summary>能不能在 (x, y) 蓋（x, y 是建築形狀的左上角）</summary>
        public static string WhyNotBuild(Game g, string id, int x, int y) => WhyNotAfford(g, id) ?? World.WhyNotPlace(g.Buildings, id, x, y);

        /// <summary>不看位置，只看錢與數量</summary>
        public static string WhyNotAfford(Game g, string id)
        {
            var b = Data.Buildings[id];
            if (g.Over != null) return "這一局已經結束";
            if (G.BuildingsOf(g, id).Count() >= b.Limit) return b.Limit == 1 ? "只能蓋一棟" : $"最多 {b.Limit} 棟";
            var c = Data.BuildCost(id, 1);
            if (g.Gold < c.Gold) return "金幣不足";
            if (G.Get(g.Items, Data.Ore) < c.Mats) return "礦石不足";
            return null;
        }

        public static Placed Build(Game g, string id, int x, int y)
        {
            if (WhyNotBuild(g, id, x, y) != null) return null;
            var c = Data.BuildCost(id, 1);
            g.Gold -= c.Gold;
            g.Items[Data.Ore] = G.Get(g.Items, Data.Ore) - c.Mats;
            var p = Place(g, id, x, y, c.Days, Data.Buildings[id].Owner);
            G.AddLog(g, $"開始建造{Data.Buildings[id].Name}（{c.Days} 天後完工）。");
            return p;
        }

        /// <summary>把建築放上地圖（不檢查、不收費）：蓋在路上的話，那幾格的路就拆掉</summary>
        public static Placed Place(Game g, string id, int x, int y, int days, string owner)
        {
            var p = new Placed { Uid = g.NextUid++, Id = id, X = x, Y = y, Lv = 1, Building = days, Owner = owner };
            g.Buildings.Add(p);
            var under = new HashSet<int>(World.PlacedCells(id, x, y).cells.Select(t => World.TileIndex(t.X, t.Y)));
            g.Roads = g.Roads.Where(r => !under.Contains(r)).ToList();
            return p;
        }

        static Placed ByUid(Game g, int uid) => g.Buildings.FirstOrDefault(b => b.Uid == uid);

        public static string WhyNotUpgrade(Game g, int uid)
        {
            var b = ByUid(g, uid);
            if (g.Over != null) return "這一局已經結束";
            if (b == null) return "沒有這棟建築";
            if (b.Owner != Data.OwnerGuild) return "這是領主的建築";
            if (b.Building > 0) return "施工中";
            if (b.Lv >= Data.MaxBuildingLevel) return "已經是最高等級";
            var c = Data.BuildCost(b.Id, b.Lv + 1);
            if (g.Gold < c.Gold) return "金幣不足";
            if (G.Get(g.Items, Data.Ore) < c.Mats) return "礦石不足";
            return null;
        }

        public static void Upgrade(Game g, int uid)
        {
            if (WhyNotUpgrade(g, uid) != null) return;
            var b = ByUid(g, uid);
            var c = Data.BuildCost(b.Id, b.Lv + 1);
            g.Gold -= c.Gold;
            g.Items[Data.Ore] = G.Get(g.Items, Data.Ore) - c.Mats;
            b.Lv++;
            b.Building = c.Days;
            G.AddLog(g, $"開始把{Data.Buildings[b.Id].Name}升到 {b.Lv} 級（{c.Days} 天，期間照常營業）。");
        }

        public static string WhyNotDemolish(Game g, int uid)
        {
            var b = ByUid(g, uid);
            if (b == null) return "沒有這棟建築";
            if (b.Owner != Data.OwnerGuild) return "這是領主的建築";
            if (b.Id == Data.Guild) return "公會不能拆";
            if (g.Applications.Any(a => a.Uid == uid)) return "正在申請升級";
            return null;
        }

        /// <summary>拆除不退費</summary>
        public static void Demolish(Game g, int uid)
        {
            if (WhyNotDemolish(g, uid) != null) return;
            G.AddLog(g, $"拆除了{Data.Buildings[ByUid(g, uid).Id].Name}。");
            g.Buildings.RemoveAll(b => b.Uid == uid);
        }

        // ── 道路 ──
        public static string WhyNotRoad(Game g, int x, int y)
        {
            if (!World.InTown(x, y)) return "只能鋪在城鎮裡";
            if (World.Occupancy(g.Buildings)[World.TileIndex(x, y)] != 0) return "這裡有建築";
            if (!g.Roads.Contains(World.TileIndex(x, y)) && g.Gold < Data.RoadCost) return "金幣不足";
            return null;
        }

        /// <summary>鋪路或拆路（拆路不退費）。回傳這格現在是不是路</summary>
        public static bool ToggleRoad(Game g, int x, int y)
        {
            int i = World.TileIndex(x, y);
            if (WhyNotRoad(g, x, y) != null) return g.Roads.Contains(i);
            if (g.Roads.Contains(i))
            {
                g.Roads.Remove(i);
                return false;
            }
            g.Gold -= Data.RoadCost;
            g.Roads.Add(i);
            return true;
        }

        // ── 公會 ──
        public static string WhyNotRecruit(Game g, int visitorId)
        {
            var v = g.Visitors.FirstOrDefault(x => x.Id == visitorId);
            if (g.Over != null) return "這一局已經結束";
            if (v == null) return "這位冒險者已經離開";
            if (G.HiredCount(g) >= G.Capacity(g)) return "公會已滿（升級公會可增加上限）";
            if (g.Gold < v.Fee) return "金幣不足";
            return null;
        }

        public static void Recruit(Game g, int visitorId)
        {
            if (WhyNotRecruit(g, visitorId) != null) return;
            var v = g.Visitors.First(x => x.Id == visitorId);
            g.Visitors.Remove(v);
            g.Gold -= v.Fee;
            g.Members.Add(new Adventurer
            {
                Id = v.Id, Name = v.Name, Cls = v.Cls, Lv = v.Lv, Xp = v.Xp, Hp = v.Hp, Gold = v.Gold,
                Weapon = v.Weapon, Armor = v.Armor, Joined = g.Day,
            });
            G.AddLog(g, $"{v.Name}加入了公會。");
        }

        public static string WhyNotDismiss(Game g, int id)
        {
            if (id == G.MasterId) return "公會長不能解雇自己";
            if (G.BusyIds(g).Contains(id)) return "已經編進出征隊伍";
            if (!g.Members.Any(m => m.Id == id)) return "不是公會成員";
            return null;
        }

        public static void Dismiss(Game g, int id)
        {
            if (WhyNotDismiss(g, id) != null) return;
            var m = G.Member(g, id);
            g.Members.Remove(m);
            G.AddLog(g, $"{m.Name}離開了公會。");
        }

        // ── 出征 ──
        public static string WhyNotSend(Game g, int dungeon, IList<int> ids)
        {
            if (g.Over != null) return "這一局已經結束";
            if (dungeon < 0 || dungeon >= Data.Dungeons.Length) return "沒有這個地城";
            if (dungeon > g.Cleared) return "先攻破前一個地城";
            if (ids.Count == 0) return "至少選一位隊員";
            if (ids.Count > MaxParty) return $"一隊最多 {MaxParty} 人";
            if (new HashSet<int>(ids).Count != ids.Count) return "隊員重複";
            var busy = G.BusyIds(g);
            foreach (int id in ids)
            {
                var m = G.Member(g, id);
                if (m == null) return "有人不是公會成員";
                if (busy.Contains(id)) return $"{(m.Id == G.MasterId ? "公會長" : m.Name)}已經編進別的隊伍";
                if (id == G.MasterId && g.MasterOutUntil >= g.Day) return "公會長昏迷中，需要休養";
            }
            return null;
        }

        /// <summary>編好隊伍：隊員先到公會門口集合，到齊後才一起出發（即時進行，見 Sim）</summary>
        public static Expedition Send(Game g, int dungeon, IList<int> ids)
        {
            if (WhyNotSend(g, dungeon, ids) != null) return null;
            var e = new Expedition { Id = g.NextUid++, Dungeon = dungeon, Party = ids.ToList(), Phase = Phase.Gather, DepartedDay = g.Day };
            g.Expeditions.Add(e);
            G.AddLog(g, $"前往{Data.Dungeons[dungeon].Name}的隊伍在公會門口集合。");
            return e;
        }

        /// <summary>集合完畢、出發的瞬間：從藥鋪的庫存買藥水（每人最多藥鋪等級瓶）。
        /// 公會長的藥水直接拿，其他人自掏腰包（錢流回公會）；庫存不夠就少帶</summary>
        public static void Provision(Game g, Expedition e)
        {
            int max = G.LevelOf(g, Data.Apothecary);
            int earned = 0;
            foreach (int id in e.Party)
            {
                e.Potions[id] = 0;
                var m = G.Member(g, id);
                if (m == null) continue;
                for (int i = 0; i < max && Economy.StockOf(g, Data.Potion) > 0; i++)
                {
                    if (m.Id != G.MasterId)
                    {
                        if (m.Gold < Data.PotionPrice) break;
                        m.Gold -= Data.PotionPrice;
                        earned += Data.PotionPrice;
                    }
                    Economy.TakeStock(g, Data.Potion);
                    e.Potions[id]++;
                }
            }
            g.Gold += earned;
            g.Stats.Income += earned;
            g.Ledger.Shop += earned;
            g.Stats.Expeditions++;
            e.DepartedDay = g.Day;
        }

        /// <summary>取消還在集合中的隊伍</summary>
        public static void CancelGather(Game g, int id) => g.Expeditions.RemoveAll(e => e.Id == id && e.Phase == Phase.Gather);

        // ── 公會長 ──
        public sealed class MasterActionInfo
        {
            public string Name, Desc;
        }
        public static readonly Dictionary<string, MasterActionInfo> MasterActions = new Dictionary<string, MasterActionInfo>
        {
            ["rest"] = new MasterActionInfo { Name = "休息", Desc = "公會長額外回復 30% 血量" },
            ["patrol"] = new MasterActionInfo { Name = "巡視市集", Desc = "今天商店與酒館的收入 +50%" },
            ["oversee"] = new MasterActionInfo { Name = "督工", Desc = "所有施工中的建築多推進 1 天" },
            ["recruit"] = new MasterActionInfo { Name = "張貼招募", Desc = "今天一定會有冒險者來訪（花 20 金幣）" },
            ["train"] = new MasterActionInfo { Name = "練劍", Desc = "公會長得到經驗，也會出城打怪" },
        };
        public const int RecruitPoster = 20;

        public static void SetMasterAction(Game g, string a)
        {
            if (MasterActions.ContainsKey(a)) g.MasterAction = a;
        }

        /// <summary>公會長的裝備由金庫出錢打造，需要對應的商店與庫存。kind 是 weapon 或 armor</summary>
        public static string WhyNotMasterGear(Game g, string kind)
        {
            var l = G.Master(g);
            int shop = G.LevelOf(g, kind);
            int cur = l.GearOf(kind);
            if (shop == 0) return kind == Data.Weapon ? "需要武器店" : "需要防具店";
            if (cur >= Data.GearMax) return "已經是最好的裝備";
            if (cur >= shop * 2) return "升級商店才能打造更好的";
            var item = Data.GearItem(kind, cur + 1);
            if (Economy.StockOf(g, item) == 0) return $"{Data.Recipes[item].Name}缺貨";
            if (g.Gold < Data.GearPrice(cur + 1)) return "金幣不足";
            return null;
        }

        public static void MasterGear(Game g, string kind)
        {
            if (WhyNotMasterGear(g, kind) != null) return;
            var l = G.Master(g);
            int cur = l.GearOf(kind);
            g.Gold -= Data.GearPrice(cur + 1);
            Economy.TakeStock(g, Data.GearItem(kind, cur + 1));
            l.AddGear(kind);
            G.AddLog(g, $"公會長換上了 +{l.GearOf(kind)} 的{(kind == Data.Weapon ? "武器" : "防具")}。");
        }
    }
}
