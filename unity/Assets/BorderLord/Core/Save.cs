// 存檔：序列化與讀回時的驗證。只處理字串，不碰檔案系統（由 Unity 端負責寫到手機），方便測試。
// 任何不對勁都回傳 null，讓呼叫端開新局。
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace BorderLord.Core
{
    public static class Save
    {
        static readonly JsonSerializerSettings settings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Include,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            FloatFormatHandling = FloatFormatHandling.String,
        };

        public static string Serialize(Game g) => JsonConvert.SerializeObject(g, settings);

        /// <summary>存檔代碼的開頭（之後格式變了可以換成 BG2）</summary>
        public const string CodePrefix = "BG1:";

        /// <summary>把存檔壓縮成一行文字（換手機、備份、回報問題時用）</summary>
        public static string ExportCode(Game g)
        {
            var raw = System.Text.Encoding.UTF8.GetBytes(Serialize(g));
            using (var ms = new System.IO.MemoryStream())
            {
                using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionMode.Compress)) gz.Write(raw, 0, raw.Length);
                return CodePrefix + Convert.ToBase64String(ms.ToArray());
            }
        }

        /// <summary>讀回存檔代碼；格式不對或內容不合法時回傳 null（前後的空白、換行會忽略）</summary>
        public static Game ImportCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            code = new string(code.Where(c => !char.IsWhiteSpace(c)).ToArray());
            if (!code.StartsWith(CodePrefix)) return null;
            try
            {
                var bytes = Convert.FromBase64String(code.Substring(CodePrefix.Length));
                using (var ms = new System.IO.MemoryStream(bytes))
                using (var gz = new System.IO.Compression.GZipStream(ms, System.IO.Compression.CompressionMode.Decompress))
                using (var rd = new System.IO.StreamReader(gz, System.Text.Encoding.UTF8))
                    return Deserialize(rd.ReadToEnd());
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>人名、地名定稿前的存檔：把舊名字換成新名字（支線用名字找人，不換的話進行中的支線會失敗）</summary>
        static void RenameOld(Game g)
        {
            if (g.Members != null)
                foreach (var m in g.Members)
                {
                    if (m == null) continue;
                    if (m.Id == G.MasterId && m.Name == "諾亞") m.Name = "賽恩";
                    else if (m.Name == "凱" && !m.Soldier) m.Name = "提歐";
                    // 隨機名字表裡也有「洛克」：只換支線「老兵的最後一戰」加入的那位公會兵
                    else if (m.Name == "洛克" && m.Soldier && g.Side != null && g.Side.ContainsKey("rock_last")) m.Name = "格倫";
                }
            var merchants = new Dictionary<string, string> { ["葛妲"] = "瑪格", ["馬爾科"] = "奧斯瓦德", ["薇拉"] = "茉兒" };
            if (g.Merchants != null)
                foreach (var m in g.Merchants)
                    if (m != null && m.Name != null && merchants.TryGetValue(m.Name, out var nn)) m.Name = nn;
            if (g.Story?.Flags != null)
                for (int i = 0; i < g.Story.Flags.Count; i++)
                    foreach (var kv in merchants)
                        if (g.Story.Flags[i] == "left:" + kv.Key) g.Story.Flags[i] = "left:" + kv.Value;
        }

        public static Game Deserialize(string text)
        {
            Game g;
            try
            {
                g = JsonConvert.DeserializeObject<Game>(text, settings);
            }
            catch (Exception)
            {
                return null;
            }
            try
            {
                if (g != null) RenameOld(g);
                return Valid(g) ? g : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        static bool ValidBag(Dictionary<string, int> b, IEnumerable<string> keys) => b != null && b.All(kv => keys.Contains(kv.Key) && kv.Value >= 0);

        static bool ValidAdv(Adventurer a) =>
            a != null && a.Name != null && a.Name.Length <= 20 && a.Cls != null && Data.Classes.ContainsKey(a.Cls) &&
            a.Lv >= 1 && a.Lv <= Data.MaxLevel && a.Xp >= 0 && Finite(a.Hp) && a.Hp >= 0 && a.Gold >= 0 &&
            a.Weapon >= 0 && a.Weapon <= Data.GearMax && a.Armor >= 0 && a.Armor <= Data.GearMax;

        static readonly string[] phases = { Phase.Gather, Phase.Depart, Phase.Out, Phase.Fight, Phase.Back };
        static readonly string[] results = { null, "cleared", "retreat", "wiped" };
        static readonly string[] questKinds = { Quests.Hunt, Quests.Collect, Quests.CraftKind, Quests.DungeonKind };
        static readonly string[] questStatus = { Quests.Board, Quests.Queued, Quests.Bidding, Quests.Assigned };

        static bool Valid(Game g)
        {
            if (g == null || g.V != Game.Version) return false;
            if (g.Expand < 0 || g.Expand > World.MaxExpand) return false;
            if (g.Arrears < 0 || g.ArrearsDays < 0) return false;
            bool GearOk(Gear x) => x == null || (x.Item != null && (!Catalog.Loaded || Catalog.Item(x.Item) != null) && Finite(x.Atk) && Finite(x.Def) && Finite(x.Spd) && Finite(x.Hp) && x.Q >= 0 && x.Q <= 3 && x.Skills != null);
            if (g.Hands == null || g.HandCands == null || !g.Hands.Concat(g.HandCands).All(h => h != null && h.Name != null && (h.Role == Hands.Craft || h.Role == Hands.Manage) && h.Skill >= 1 && h.Skill <= 3)) return false;
            if (g.Goods == null || !g.Goods.All(x => x != null && GearOk(x) && Data.ShopList.Contains(x.Shop))) return false;
            if (!g.Members.All(m => GearOk(m.WeaponGear) && GearOk(m.ArmorGear) && GearOk(m.Trinket))) return false;
            if (g.Today == null || g.Books == null || g.Books.Count > Books.Keep || !g.Books.Prepend(g.Today).All(b => b != null && b.In != null && b.Out != null && b.Sales != null && b.Customers != null)) return false;
            if (g.Day < 1 || !Finite(g.Time) || g.Time < 0 || g.Gold < 0 || g.Fame < 0) return false;
            if (g.Cleared < 0 || g.Cleared > Data.Dungeons.Length) return false;
            if (g.Ledger == null || g.Stats == null || g.Log == null || g.Reports == null || g.Dead == null) return false;
            if (!ValidBag(g.Items, Data.Mats.Keys) || !ValidBag(g.Stock, Data.ItemList)) return false;
            if (g.Crafting == null || !g.Crafting.All(kv => Data.ShopList.Contains(kv.Key) && kv.Value != null && (Data.ItemList.Contains(kv.Value.Item) || Economy.IsGearItem(kv.Value.Item)) && Finite(kv.Value.T))) return false;
            if (g.CraftOff == null || !g.CraftOff.All(s => Data.ShopList.Contains(s))) return false;
            if (!Actions.MasterActions.ContainsKey(g.MasterAction ?? "")) return false;

            // 建築：種類正確、在城鎮裡、不重疊、只有一間公會
            if (g.Buildings == null || g.Roads == null) return false;
            var uids = new HashSet<int>();
            foreach (var b in g.Buildings)
            {
                if (b == null || b.Id == null || !Data.Buildings.ContainsKey(b.Id) || !uids.Add(b.Uid)) return false;
                if (b.Lv < 1 || b.Lv > Data.MaxBuildingLevel || b.Building < 0) return false;
                if (World.PlacedCells(b.Id, b.X, b.Y).cells.Any(c => !World.InTown(c.X, c.Y, g.Expand))) return false;
            }
            int cellCount = g.Buildings.Sum(b => World.PlacedCells(b.Id, b.X, b.Y).cells.Count);
            if (World.Occupancy(g.Buildings).Count(v => v != 0) != cellCount) return false;
            if (g.Buildings.Count(b => b.Id == Data.Guild) != 1 || g.Buildings.Count(b => b.Id == Data.Manor) != 1) return false;
            if (g.Merchants == null || g.Plots == null || g.Merchants.Any(m => m == null || m.Name == null || m.Title == null || !Finite(m.PriceMul) || !Finite(m.BuyRate))) return false;
            if (g.Buildings.Any(b => b.Owner != Data.OwnerGuild && b.Owner != Data.OwnerLord && b.Owner != Data.OwnerResidents && Merchants.Of(g, b.Owner) == null)) return false;
            if (g.Side == null || g.SideCount == null || g.Story.Queue == null) return false;
            if (!g.Side.All(kv => SideQuests.Def(kv.Key) != null) || !g.Story.Queue.All(id => Story.SceneOf(id) != null)) return false;
            if (g.BoostsToday == null || !g.BoostsToday.All(kv => Boosts.All.Contains(kv.Key) && kv.Value >= 0)) return false;
            if (g.Raid != null && (g.Raid.Contrib == null || g.Raid.Count < 0 || !Finite(g.Raid.T))) return false;
            if (g.Talk != null && (g.Talk.Tried == null || Merchants.ById(g, g.Talk.Merchant) == null)) return false;

            // 領主、申請與劇情
            if (!Finite(g.Trust) || g.Trust < 0 || g.Trust > 100) return false;
            if (g.Applications == null || g.ApplyBlock == null || g.Story == null) return false;
            foreach (var a in g.Applications)
            {
                if (a == null || a.Building == null || !Data.Buildings.ContainsKey(a.Building) || !Data.IsGuildBuilding(a.Building)) return false;
                if ((a.Status != Town.Pending && a.Status != Town.Conditional) || a.Gold < 0 || a.Mats < 0 || a.Extra < 0) return false;
                if (a.Lv < 1 || a.Lv > Data.MaxBuildingLevel) return false;
            }
            if (!g.ApplyBlock.Keys.All(k => Data.Buildings.ContainsKey(k))) return false;
            var st = g.Story;
            if (st.Seen == null || st.Flags == null || st.Done == null) return false;
            if (st.Showing != null && Story.SceneOf(st.Showing) == null) return false;
            if (!g.Roads.All(r => r >= 0 && r < World.TownW * World.TownH)) return false;

            // 冒險者：資料合理、ID 不重複、一定有公會長
            if (g.Members == null || g.Visitors == null || !g.Members.All(ValidAdv) || !g.Visitors.All(ValidAdv)) return false;
            var ids = new HashSet<int>(g.Members.Select(m => m.Id));
            if (ids.Count != g.Members.Count || !ids.Contains(G.MasterId)) return false;

            // 遠征
            if (g.Expeditions == null) return false;
            foreach (var e in g.Expeditions)
            {
                if (e == null || e.Dungeon < 0 || e.Dungeon >= Data.Dungeons.Length || !phases.Contains(e.Phase) || !results.Contains(e.Result)) return false;
                if (e.Party == null || e.Left == null || e.Dead == null || e.Ko == null || e.Potions == null || e.Lines == null) return false;
                if (!Finite(e.T) || !Finite(e.Gold) || !ValidBag(e.Items, Data.Mats.Keys)) return false;
            }
            // 委託與事件
            if (g.Quests == null || !g.Quests.All(q => q != null && questKinds.Contains(q.Kind) && q.Target != null && q.Count >= 1 && ValidBag(q.Reward, Data.Mats.Keys))) return false;
            if (!g.Quests.All(q => questStatus.Contains(q.Status) && q.Bids != null && Finite(q.BidT) && q.Bids.All(b => b != null))) return false;

            // 櫃台、團隊、工人
            if (g.Teams == null || g.Workers == null || g.WorkerCands == null || g.Jobs == null || g.BuyPrice == null || g.PostWork == null) return false;
            if (g.OpenHour < 0 || g.OpenHour > 23 || g.CloseHour < 0 || g.CloseHour > 23) return false;
            if (!g.Teams.All(t => t != null && t.Name != null && t.Members != null)) return false;
            if (!g.Workers.Concat(g.WorkerCands).All(w => w != null && w.Name != null && w.Skill >= 1 && w.Skill <= 3 && (w.Post == null || Guild.AllPosts.Contains(w.Post)))) return false;
            if (!g.Jobs.All(j => j != null && Guild.Posts.Contains(j.Kind) && Finite(j.Wait))) return false;
            if (!ValidBag(g.BuyPrice, Data.Mats.Keys) || !g.PostWork.All(kv => Guild.Posts.Contains(kv.Key) && Finite(kv.Value))) return false;
            if (!g.Members.All(m => ValidBag(m.Bag, Data.Mats.Keys) && m.Debt >= 0)) return false;
            if (g.Shelf == null || g.Shelf.Any(kv => Catalog.Loaded && Catalog.Item(kv.Key)?.Kind != "book" || kv.Value < 0)) return false;
            foreach (var m in g.Members) m.Study ??= new Learning();
            foreach (var h in g.Hands) h.Study ??= new Learning();
            if (g.Prices == null || !g.Prices.All(kv => Economy.PricedShops.Contains(kv.Key) && Finite(kv.Value) && kv.Value >= Economy.PriceMin - 1e-9 && kv.Value <= Economy.PriceMax + 1e-9)) return false;
            if (g.Scouts == null || g.ScoutCands == null || g.SoldierCands == null || g.ScoutReports == null) return false;
            if (!g.Scouts.Concat(g.ScoutCands).All(x => x != null && x.Name != null && x.Skill >= 1 && x.Skill <= 3 && Finite(x.Left) && (x.Region == null || Data.FieldList.Contains(x.Region)))) return false;
            if (!g.SoldierCands.All(ValidAdv) || g.Discovered < 1 || g.Discovered > Data.Dungeons.Length || g.Discovered < g.Cleared) return false;
            if (!Finite(g.LoanRate) || g.LoanRate < 0 || g.LoanRate > Guild.LoanRateMax || g.LoanMax < 0) return false;
            if (g.Event != null && (g.Event.Id == null || !Events.Defs.ContainsKey(g.Event.Id) || g.Event.Who == null)) return false;
            if (g.Event?.Id == "quarrel" && g.Event.Who.Count < 2) return false;
            return true;
        }
    }
}
