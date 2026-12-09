// 帳本與報表：每天的收入、支出（依分類）、各店的銷售額與客人數，保留最近 120 天，給「報表」畫面看趨勢、找問題。
// 沒有特別分類的金錢變動（事件、獎勵等）會在結帳時算進「其他」，所以每天的收支加總一定等於金庫的變化。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class DayBook
    {
        public int Day;
        /// <summary>一天開始、結束時的金庫</summary>
        public int GoldStart, GoldEnd;
        public Dictionary<string, int> In = new Dictionary<string, int>();
        public Dictionary<string, int> Out = new Dictionary<string, int>();
        /// <summary>各店（建築代號）的銷售額、客人數</summary>
        public Dictionary<string, int> Sales = new Dictionary<string, int>();
        public Dictionary<string, int> Customers = new Dictionary<string, int>();

        public int TotalIn => In.Values.Sum();
        public int TotalOut => Out.Values.Sum();
        public int Net => TotalIn - TotalOut;
    }

    public static class Books
    {
        public const int Keep = 120;

        // 收入分類
        public const string Shop = "商店", Residents = "居民消費", Hunt = "狩獵抽成", Desk = "櫃台", Repaid = "貸款收回", CaravanSales = "跑商販售", BranchSales = "分會營收", Other = "其他";
        // 支出分類
        public const string Wages = "薪水", Upkeep = "維護", Rent = "租金", Tax = "稅金", Buy = "收購素材", Lent = "貸款借出", Build = "建設", Land = "買地", Hire = "雇用費", ArrearsPaid = "還欠款", Donation = "捐款", BookBuy = "買書", Caravan = "商隊費用", CaravanBuy = "跑商採購", Branch = "分會開銷";

        public static readonly string[] InOrder = { Shop, Residents, Hunt, Desk, Repaid, Other };
        public static readonly string[] OutOrder = { Wages, Upkeep, Rent, Tax, ArrearsPaid, Buy, Lent, Build, Land, Hire, Donation, Other };

        static void Add(Dictionary<string, int> d, string k, int n)
        {
            if (n == 0) return;
            d[k] = (d.TryGetValue(k, out var v) ? v : 0) + n;
        }

        public static void In(Game g, string cat, int n) => Add(g.Today.In, cat, n);
        public static void Out(Game g, string cat, int n) => Add(g.Today.Out, cat, n);

        /// <summary>某間店賣出東西（收入另外在結算時算進「商店」）</summary>
        public static void Sale(Game g, string shop, int n) => Add(g.Today.Sales, shop, n);
        public static void Customer(Game g, string shop) => Add(g.Today.Customers, shop, 1);

        /// <summary>每天結算後（換日之前）結帳：沒有分類的差額算進「其他」，收進歷史，開新的一天</summary>
        public static void Close(Game g)
        {
            var t = g.Today;
            int change = g.Gold - t.GoldStart;
            int diff = change - t.Net;
            if (diff > 0) Add(t.In, Other, diff);
            else if (diff < 0) Add(t.Out, Other, -diff);
            t.GoldEnd = g.Gold;
            g.Books.Add(t);
            if (g.Books.Count > Keep) g.Books.RemoveRange(0, g.Books.Count - Keep);
            g.Today = new DayBook { Day = g.Day + 1, GoldStart = g.Gold };
        }

        /// <summary>最近幾天（舊到新）</summary>
        public static List<DayBook> Last(Game g, int days) => g.Books.Skip(Math.Max(0, g.Books.Count - days)).ToList();
    }
}
