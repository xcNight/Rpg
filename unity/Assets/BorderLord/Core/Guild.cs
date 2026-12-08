// 公會的櫃台：營業時間、工人與崗位、排隊的業務（收購素材、委託招標、冒險者登記）、冒險團隊。
// 一天 24 秒 = 24 小時（1 秒 = 1 小時），一天從早上 6 點開始。設計見 docs/guild-design.md 第四到六節。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class Guild
    {
        public const string PostBuy = "buy", PostTender = "tender", PostRegister = "register", PostLoan = "loan";
        public static readonly string[] Posts = { PostBuy, PostTender, PostRegister, PostLoan };
        /// <summary>值夜：不顧櫃台；打烊時有突襲，緊急委託才能馬上發布</summary>
        public const string PostNight = "night";
        /// <summary>工人可以分配的所有崗位（櫃台四個＋值夜）</summary>
        public static readonly string[] AllPosts = { PostBuy, PostTender, PostRegister, PostLoan, PostNight };
        /// <summary>值夜的薪水倍率</summary>
        public const double NightWageMul = 1.3;

        public static string PostName(string post) =>
            post == PostBuy ? "素材收購" : post == PostTender ? "委託招標" : post == PostRegister ? "團隊登記" : post == PostLoan ? "貸款" : post == PostNight ? "值夜" : "未分配";

        /// <summary>有沒有人值夜</summary>
        public static bool NightWatch(Game g) => g.Workers.Any(w => w.Post == PostNight);

        // ── 時間 ──
        /// <summary>一天從幾點開始（Game.Time = 0 的時刻）</summary>
        public const int DayStartHour = 6;
        /// <summary>現在幾點（0～23.99）</summary>
        public static double HourF(Game g) => (DayStartHour + g.Time * 24 / Sim.DaySeconds) % 24;
        public static int Hour(Game g) => (int)Math.Floor(HourF(g));
        /// <summary>模擬的秒數換算成小時</summary>
        public static double Hours(double seconds) => seconds * 24 / Sim.DaySeconds;

        public static bool IsOpenAt(Game g, double hour)
        {
            if (g.OpenHour == g.CloseHour) return true;
            return g.OpenHour < g.CloseHour ? hour >= g.OpenHour && hour < g.CloseHour : hour >= g.OpenHour || hour < g.CloseHour;
        }
        public static bool IsOpen(Game g) => IsOpenAt(g, HourF(g));
        public static int OpenHours(Game g) => g.OpenHour == g.CloseHour ? 24 : (g.CloseHour - g.OpenHour + 24) % 24;

        public static string WhyNotHours(int open, int close)
        {
            if (open < 0 || open > 23 || close < 0 || close > 23) return "時間不對";
            int h = open == close ? 24 : (close - open + 24) % 24;
            if (h < 4) return "一天至少營業 4 小時";
            return null;
        }

        public static void SetHours(Game g, int open, int close)
        {
            if (WhyNotHours(open, close) != null) return;
            g.OpenHour = open;
            g.CloseHour = close;
        }

        // ── 工人 ──
        static readonly string[] workerNames = { "瑪莎", "托比", "艾琳娜", "葛雷", "妮可", "布蘭", "露西", "哈洛", "蘿絲", "伊凡", "梅格", "派克" };

        /// <summary>每小時能處理幾件：能力 1、2、3 分別是 1.5、2.5、3.5 件</summary>
        public static double Rate(Worker w) => 0.5 + w.Skill;
        /// <summary>沒人負責的崗位，公會長在鎮上時兼著做（很慢）</summary>
        public const double MasterRate = 0.5;
        public static int MaxWorkers(Game g) => 1 + Math.Max(1, G.LevelOf(g, Data.Guild));
        /// <summary>營業超過 12 小時，每多 1 小時薪水多 10%</summary>
        /// <summary>今天的薪水：櫃台的人營業超過 12 小時有加班費；值夜的人固定 ×1.3</summary>
        public static int WageToday(Game g, Worker w) => w.Post == PostNight
            ? (int)Math.Round(w.Wage * NightWageMul)
            : (int)Math.Round(w.Wage * (1 + 0.1 * Math.Max(0, OpenHours(g) - 12)));

        public static double PostRate(Game g, string post)
        {
            double r = g.Workers.Where(w => w.Post == post).Sum(Rate);
            if (r > 0) return r;
            return MasterInTown(g) ? MasterRate : 0;
        }

        static bool MasterInTown(Game g) => !G.AwayIds(g).Contains(G.MasterId) && g.MasterOutUntil < g.Day;

        /// <summary>每 3 天換一批應徵的工人（最多 2 位）</summary>
        public static void RefreshCandidates(Game g)
        {
            g.WorkerCands.Clear();
            for (int i = 0; i < 2; i++)
            {
                int skill = G.Rand(g) < 0.55 ? 1 : G.Rand(g) < 0.7 ? 2 : 3;
                var used = new HashSet<string>(g.Workers.Select(w => w.Name).Concat(g.WorkerCands.Select(w => w.Name)));
                var free = workerNames.Where(n => !used.Contains(n)).ToList();
                string name = free.Count > 0 ? G.Pick(g, free) : G.Pick(g, workerNames) + "二世";
                g.WorkerCands.Add(new Worker { Id = g.NextId++, Name = name, Skill = skill, Wage = 300 + 150 * skill, Fee = (15 * skill + 10) * Data.K });
            }
        }

        public static string WhyNotHire(Game g, int id)
        {
            var c = g.WorkerCands.FirstOrDefault(w => w.Id == id);
            if (g.Over != null) return "這一局已經結束";
            if (c == null) return "這位應徵者已經離開";
            if (g.Workers.Count >= MaxWorkers(g)) return $"最多 {MaxWorkers(g)} 位工人（升級公會可以增加）";
            if (g.Gold < c.Fee) return "艾格爾不足";
            return null;
        }

        public static void Hire(Game g, int id, string post = null)
        {
            if (WhyNotHire(g, id) != null) return;
            var c = g.WorkerCands.First(w => w.Id == id);
            g.WorkerCands.Remove(c);
            g.Gold -= c.Fee;
            Books.Out(g, Books.Hire, c.Fee);
            // 沒指定崗位時，放到目前最需要人的崗位
            c.Post = post ?? Posts.OrderBy(p => g.Workers.Count(w => w.Post == p)).ThenBy(p => Array.IndexOf(Posts, p)).First();
            g.Workers.Add(c);
            G.AddLog(g, $"👷 雇用了工人{c.Name}，負責{PostName(c.Post)}。");
        }

        public static void Assign(Game g, int id, string post)
        {
            var w = g.Workers.FirstOrDefault(x => x.Id == id);
            if (w == null || (post != null && !AllPosts.Contains(post))) return;
            w.Post = post;
        }

        public static void Fire(Game g, int id)
        {
            var w = g.Workers.FirstOrDefault(x => x.Id == id);
            if (w == null) return;
            g.Workers.Remove(w);
            G.AddLog(g, $"工人{w.Name}離開了公會。");
        }

        /// <summary>每天發工人薪水；發不出來的人可能會走</summary>
        public static int PayWorkers(Game g, List<string> log)
        {
            int paid = 0;
            foreach (var w in g.Workers.ToList())
            {
                int wage = WageToday(g, w);
                if (g.Gold >= wage)
                {
                    g.Gold -= wage;
                    paid += wage;
                }
                else if (G.Rand(g) < 0.5)
                {
                    g.Workers.Remove(w);
                    log.Add($"💸 工人{w.Name}領不到薪水，離開了公會。");
                }
                else log.Add($"⚠️ 付不出工人{w.Name}的薪水，{w.Name}很不滿。");
            }
            return paid;
        }

        // ── 素材收購 ──
        /// <summary>預設收購價：素材價值的一半</summary>
        public static int DefaultPrice(string mat) => Math.Max(1, Data.Mats[mat].Value / 2);
        /// <summary>公會的收購價：沒設定過的素材（例如地城的新素材）用預設價</summary>
        public static int PriceOf(Game g, string mat) => g.BuyPrice.TryGetValue(mat, out var p) ? p : Data.Mats.ContainsKey(mat) ? DefaultPrice(mat) : 0;
        /// <summary>收購價列表要顯示的素材：基本五種，加上倉庫裡有過的其他素材</summary>
        public static IEnumerable<string> PricedMats(Game g) => Data.MatList.Concat(g.Items.Keys.Concat(g.BuyPrice.Keys).Where(k => Data.Mats.ContainsKey(k) && !Data.MatList.Contains(k)).Distinct().OrderBy(k => k));

        public static void SetPrice(Game g, string mat, int price)
        {
            if (!Data.Mats.ContainsKey(mat)) return;
            g.BuyPrice[mat] = Math.Max(0, Math.Min(Data.Mats[mat].Value * 2, price));
        }

        /// <summary>冒險者走進公會，身上有素材就排隊賣（已經在排的不重複）</summary>
        public static void QueueSell(Game g, Adventurer m)
        {
            if (m.Bag.Values.Sum() <= 0) return;
            if (g.Jobs.Any(j => j.Kind == PostBuy && j.Who == m.Id)) return;
            g.Jobs.Add(new CounterJob { Id = g.NextId++, Kind = PostBuy, Who = m.Id });
        }

        /// <summary>
        /// 處理一件收購：團隊在做收集委託的素材直接交進委託；其他的照收購價買下（錢不夠就買得起的部分）。
        /// 回傳 false 代表公會付不出錢，這件留著等。
        /// </summary>
        static bool ProcessSell(Game g, CounterJob job)
        {
            var m = G.Member(g, job.Who);
            if (m == null || m.Bag.Values.Sum() <= 0) return true;
            Quests.DeliverFromBag(g, m);
            int paid = 0, count = 0;
            foreach (var k in m.Bag.Keys.Where(k => Data.Mats.ContainsKey(k)).ToList())
            {
                int n = G.Get(m.Bag, k);
                int price = PriceOf(g, k);
                while (n > 0 && g.Gold >= price)
                {
                    g.Gold -= price;
                    paid += price;
                    n--;
                    count++;
                    G.Give(g.Items, k, 1);
                }
                m.Bag[k] = n;
            }
            m.Gold += paid;
            g.Ledger.Buy += paid;
            if (count > 0) g.Stats.Bought++;
            return m.Bag.Values.Sum() == 0;
        }

        // ── 登記 ──
        public static string WhyNotRegister(Game g, int visitorId)
        {
            var v = g.Visitors.FirstOrDefault(x => x.Id == visitorId);
            if (g.Over != null) return "這一局已經結束";
            if (v == null) return "這位冒險者已經離開";
            if (G.HiredCount(g) >= G.Capacity(g)) return "公會已滿（升級公會可增加上限）";
            return null;
        }

        /// <summary>登記：冒險者付登記費加入公會，跟同伴編成團隊（獨自來的加入人數最少的隊伍）</summary>
        public static void Register(Game g, int visitorId)
        {
            if (WhyNotRegister(g, visitorId) != null) return;
            var v = g.Visitors.First(x => x.Id == visitorId);
            g.Visitors.Remove(v);
            g.Jobs.RemoveAll(j => j.Kind == PostRegister && j.Who == visitorId);
            int fee = Math.Min(v.Fee, v.Gold);
            v.Gold -= fee;
            g.Gold += fee;
            g.Ledger.Desk += fee;
            g.Stats.Income += fee;
            var m = new Adventurer
            {
                Id = v.Id, Name = v.Name, Cls = v.Cls, Lv = v.Lv, Xp = v.Xp, Hp = v.Hp, Gold = v.Gold,
                Weapon = v.Weapon, Armor = v.Armor, Joined = g.Day,
            };
            g.Members.Add(m);
            JoinTeam(g, m, v.TeamName);
            G.AddLog(g, $"📝 {m.Name}登記加入公會（{G.TeamOf(g, m.Team)?.Name}），付了 {G.Money(fee)}登記費。");
        }

        /// <summary>拒絕登記：冒險者離開</summary>
        public static void Reject(Game g, int visitorId)
        {
            var v = g.Visitors.FirstOrDefault(x => x.Id == visitorId);
            if (v == null) return;
            g.Visitors.Remove(v);
            g.Jobs.RemoveAll(j => j.Kind == PostRegister && j.Who == visitorId);
            G.AddLog(g, $"婉拒了{v.Name}的登記。");
        }

        static readonly string[] teamNames = { "銀狼團", "鐵砧兄弟", "星火小隊", "灰鴉", "霧行者", "霜溪守望", "赤楓", "風語者", "白橡", "黃昏旅團", "北境獵人", "藍燕", "琥珀之心", "荒原之歌" };

        public static string NewTeamName(Game g)
        {
            var used = new HashSet<string>(g.Teams.Select(t => t.Name));
            var free = teamNames.Where(n => !used.Contains(n)).ToList();
            return free.Count > 0 ? G.Pick(g, free) : G.Pick(g, teamNames) + "二隊";
        }

        static void JoinTeam(Game g, Adventurer m, string teamName)
        {
            Team t = teamName != null ? g.Teams.FirstOrDefault(x => x.Name == teamName) : null;
            if (t == null && teamName == null) t = g.Teams.Where(x => x.Members.Count < 3).OrderBy(x => x.Members.Count).FirstOrDefault();
            if (t == null)
            {
                t = new Team { Id = g.NextId++, Name = teamName ?? NewTeamName(g) };
                g.Teams.Add(t);
            }
            t.Members.Add(m.Id);
            m.Team = t.Id;
        }

        /// <summary>成員離開（陣亡、除名）時從團隊移除；團隊沒人就解散，手上的委託退回招標</summary>
        public static void LeaveTeam(Game g, int memberId)
        {
            foreach (var t in g.Teams.ToList())
            {
                if (!t.Members.Remove(memberId)) continue;
                if (t.Members.Count > 0) continue;
                g.Teams.Remove(t);
                foreach (var q in g.Quests.Where(x => x.Team == t.Id && x.Status == Quests.Assigned).ToList()) Quests.Reopen(g, q);
            }
        }

        /// <summary>把成員換到另一個團隊（teamId 為 0 時自己開一隊）</summary>
        public static string WhyNotMove(Game g, int memberId, int teamId)
        {
            var m = G.Member(g, memberId);
            if (m == null || memberId == G.MasterId) return "不能移動";
            if (G.BusyIds(g).Contains(memberId)) return "出征中";
            if (teamId != 0)
            {
                var t = G.TeamOf(g, teamId);
                if (t == null) return "沒有這個團隊";
                if (t.Members.Count >= Actions.MaxParty) return "團隊已滿";
                if (t.Id == m.Team) return "已經在這個團隊";
            }
            return null;
        }

        public static void Move(Game g, int memberId, int teamId)
        {
            if (WhyNotMove(g, memberId, teamId) != null) return;
            var m = G.Member(g, memberId);
            LeaveTeam(g, memberId);
            var t = teamId != 0 ? G.TeamOf(g, teamId) : null;
            if (t == null)
            {
                t = new Team { Id = g.NextId++, Name = NewTeamName(g) };
                g.Teams.Add(t);
            }
            t.Members.Add(memberId);
            m.Team = t.Id;
        }

        public static List<Adventurer> TeamMembers(Game g, Team t) => t.Members.Select(id => G.Member(g, id)).Where(x => x != null).ToList();
        public static double TeamLevel(Game g, Team t)
        {
            var ms = TeamMembers(g, t);
            return ms.Count == 0 ? 0 : ms.Average(x => x.Lv);
        }

        /// <summary>團隊手上正在做的委託</summary>
        public static Quest QuestOf(Game g, Team t) => g.Quests.FirstOrDefault(q => q.Status == Quests.Assigned && q.Team == t.Id);

        // ── 每一步（Sim.Tick 呼叫）：櫃台營業時處理業務 ──
        public static void Step(Game g, double dt)
        {
            double h = Hours(dt);
            foreach (var j in g.Jobs) j.Wait += h;
            // 收購等太久，冒險者放棄（素材留在身上，下次再來）；登記的人等到離開為止
            g.Jobs.RemoveAll(j => j.Kind == PostBuy && j.Wait > 10);
            foreach (var q in g.Quests.Where(x => x.Status == Quests.Bidding)) q.BidT += h;
            if (!IsOpen(g)) return;
            foreach (var post in Posts)
            {
                double work = (g.PostWork.TryGetValue(post, out var w) ? w : 0) + PostRate(g, post) * h;
                var queue = g.Jobs.Where(j => j.Kind == post).ToList();
                foreach (var job in queue)
                {
                    if (work < 1) break;
                    bool done = Process(g, job);
                    if (!done) break;
                    g.Jobs.Remove(job);
                    work -= 1;
                }
                // 沒事做的時候不囤工作量
                g.PostWork[post] = Math.Min(work, 1);
            }
            Quests.StepTenders(g);
        }

        static bool Process(Game g, CounterJob job)
        {
            switch (job.Kind)
            {
                case PostBuy:
                    return ProcessSell(g, job);
                case PostLoan:
                    return ProcessLoan(g, job);
                case PostRegister:
                {
                    var why = WhyNotRegister(g, job.Who);
                    if (why == null) Register(g, job.Who);
                    else if (g.Visitors.Any(v => v.Id == job.Who) && why.StartsWith("公會已滿")) return false;
                    return true;
                }
                default:
                    Quests.OpenTender(g, job.Quest);
                    return true;
            }
        }

        // ── 貸款 ──
        public const double LoanRateMax = 0.5;
        public const int LoanMaxCap = 600 * Data.K;

        public static void SetLoan(Game g, bool on, double rate, int max)
        {
            g.LoansOn = on;
            g.LoanRate = Math.Round(Math.Max(0, Math.Min(LoanRateMax, rate)), 2);
            g.LoanMax = Math.Max(0, Math.Min(LoanMaxCap, max));
        }

        /// <summary>冒險者想買 cost 的東西但錢不夠：符合條件就到櫃台排隊借錢，回傳有沒有排上</summary>
        public static bool WantLoan(Game g, Adventurer m, int cost)
        {
            int lack = cost - m.Gold;
            if (!Features.On(g, Features.Loans) || !g.LoansOn || lack <= 0 || lack > g.LoanMax || m.Debt > 0 || m.Id == G.MasterId) return false;
            if (g.Jobs.Any(j => j.Kind == PostLoan && j.Who == m.Id)) return false;
            g.Jobs.Add(new CounterJob { Id = g.NextId++, Kind = PostLoan, Who = m.Id, Quest = cost });
            return true;
        }

        /// <summary>處理一件貸款：借給他差的錢，欠款加上利息。公會錢不夠就先等</summary>
        static bool ProcessLoan(Game g, CounterJob job)
        {
            var m = G.Member(g, job.Who);
            if (m == null || !g.LoansOn || m.Debt > 0) return true;
            int lack = job.Quest - m.Gold;
            if (lack <= 0 || lack > g.LoanMax) return true;
            if (g.Gold < lack) return false;
            g.Gold -= lack;
            m.Gold += lack;
            m.Debt = (int)Math.Round(lack * (1 + g.LoanRate));
            g.Ledger.Lent += lack;
            G.AddLog(g, $"🏦 借給{m.Name} {G.Money(lack)}（要還 {m.Debt}）。");
            return true;
        }

        /// <summary>每天還款：欠錢的人把身上的錢拿一半出來還</summary>
        public static int CollectDebts(Game g)
        {
            int total = 0;
            foreach (var m in g.Members)
            {
                if (m.Debt <= 0) continue;
                int pay = Math.Min(m.Debt, (m.Gold + 1) / 2);
                if (pay <= 0) continue;
                m.Gold -= pay;
                m.Debt -= pay;
                g.Gold += pay;
                total += pay;
            }
            return total;
        }

        /// <summary>欠錢的人陣亡或離開：收不回來</summary>
        public static void WriteOff(Game g, Adventurer m)
        {
            if (m == null || m.Debt <= 0) return;
            g.Stats.BadDebt += m.Debt;
            G.AddLog(g, $"🏦 {m.Name}欠的 {G.Money(m.Debt)}收不回來了。");
            m.Debt = 0;
        }

        public static int Outstanding(Game g) => g.Members.Sum(m => m.Debt);

        /// <summary>櫃台排隊的件數（給介面）</summary>
        public static int Queue(Game g, string post) => g.Jobs.Count(j => j.Kind == post);
    }
}
