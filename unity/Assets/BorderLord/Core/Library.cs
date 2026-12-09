// 第二版第五階段（5d）：王都的圖書館。派冒險者或店裡的人到王都住幾天，付費讀圖書館的書（found 有 library），不用把書買下來。
// - 要商會能到王都（商會 3 級）。路程照 regions.json 的王都（單程 4 天），在王都每天讀一次、每天付閱覽費。
// - 出門期間：冒險者不在鎮上（不能出征、不能護衛）；店裡的人不在店裡（工匠、店長的效果暫停）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    /// <summary>一趟去王都圖書館的讀書之旅</summary>
    public sealed class LibraryTrip
    {
        /// <summary>冒險者或店裡的人的 Id</summary>
        public int Who;
        public bool Hand;
        public string Name, Book;
        /// <summary>出發、抵達王都、離開王都、回到霜溪鎮的日子</summary>
        public int Departed, Arrive, Leave, Return;
        public int Paid, Reads;
    }

    public static class Library
    {
        public const string Town = "sola";
        /// <summary>每天的閱覽費、路上每天的盤纏</summary>
        public const int DayFee = 5 * Data.K, TravelDayCost = 2 * Data.K;
        public const int MinStay = 3, MaxStay = 10;

        public static IEnumerable<ItemDef> LibraryBooks() => Reading.BooksFrom("library");
        public static List<LibraryTrip> Trips(Game g) => g.Commerce?.Library ?? new List<LibraryTrip>();

        /// <summary>出門讀書的冒險者（不在鎮上）</summary>
        public static IEnumerable<int> AwayAdventurers(Game g) => Trips(g).Where(t => !t.Hand).Select(t => t.Who);

        public static bool Away(Game g, ShopHand h) => Trips(g).Any(t => t.Hand && t.Who == h.Id);

        static Learning LearningOf(Game g, int who, bool hand) => hand ? g.Hands.FirstOrDefault(h => h.Id == who)?.Study : G.Member(g, who)?.Study;

        /// <summary>這一趟的花費：來回盤纏＋閱覽費</summary>
        public static int Cost(int stay)
        {
            var t = Commerce.Town(Town);
            return TravelDayCost * 2 * (t?.Days ?? 4) + DayFee * stay;
        }

        public static string WhyNotSend(Game g, int who, bool hand, string bookId, int stay)
        {
            var t = Commerce.Town(Town);
            if (g.Commerce == null || t == null || !Commerce.CanVisit(g, t)) return "商會要 3 級才能去王都";
            var b = Catalog.Item(bookId);
            if (b == null || !b.Found.Contains("library")) return "圖書館沒有這本書";
            if (stay < MinStay || stay > MaxStay) return $"在王都待 {MinStay}～{MaxStay} 天";
            if (Trips(g).Any(x => x.Who == who && x.Hand == hand)) return "已經在讀書的路上了";
            var l = LearningOf(g, who, hand);
            if (l == null) return "沒有這個人";
            if (!hand && (who == G.MasterId || G.BusyIds(g).Contains(who))) return who == G.MasterId ? "公會長走不開" : "這個人有任務在身";
            var why = Reading.WhyNotRead(l, b, !hand);
            if (why != null) return why;
            if (g.Gold < Cost(stay)) return $"艾格爾不足（要 {G.Money(Cost(stay))}）";
            return null;
        }

        public static LibraryTrip Send(Game g, int who, bool hand, string bookId, int stay)
        {
            if (WhyNotSend(g, who, hand, bookId, stay) != null) return null;
            var t = Commerce.Town(Town);
            int travel = TravelDayCost * 2 * t.Days;
            g.Gold -= travel;
            BorderLord.Core.Books.Out(g, BorderLord.Core.Books.Other, travel);
            string name = hand ? g.Hands.First(h => h.Id == who).Name : G.Member(g, who).Name;
            var trip = new LibraryTrip
            {
                Who = who, Hand = hand, Name = name, Book = bookId, Departed = g.Day,
                Arrive = g.Day + t.Days, Leave = g.Day + t.Days + stay, Return = g.Day + 2 * t.Days + stay, Paid = travel,
            };
            g.Commerce.Library.Add(trip);
            G.AddLog(g, $"📚 {name}出發到王都的圖書館讀《{Catalog.Item(bookId).Name}》（{t.Days} 天後抵達，待 {stay} 天）。");
            return trip;
        }

        /// <summary>每天結帳時：在王都的人讀一次（付當天的閱覽費，付不出來就提早回來）；回到霜溪鎮的結束這一趟</summary>
        public static void Daily(Game g, List<string> log)
        {
            foreach (var trip in Trips(g).ToList())
            {
                var l = LearningOf(g, trip.Who, trip.Hand);
                var b = Catalog.Item(trip.Book);
                if (l == null || b == null) { g.Commerce.Library.Remove(trip); continue; }
                if (g.Day >= trip.Arrive && g.Day < trip.Leave)
                {
                    if (g.Gold < DayFee || Reading.WhyNotRead(l, b, !trip.Hand) != null)
                    {
                        // 付不出閱覽費，或這本書已經教不了更多：提早回來
                        int left = trip.Leave - g.Day;
                        trip.Leave -= left;
                        trip.Return -= left;
                    }
                    else
                    {
                        g.Gold -= DayFee;
                        BorderLord.Core.Books.Out(g, BorderLord.Core.Books.Other, DayFee);
                        trip.Paid += DayFee;
                        trip.Reads++;
                        var line = Reading.ReadOnce(g, l, b, trip.Name);
                        if (line != null) log.Add(line.Replace("讀完了", "在王都的圖書館讀完了"));
                    }
                }
                if (g.Day >= trip.Return)
                {
                    g.Commerce.Library.Remove(trip);
                    log.Add($"📚 {trip.Name}從王都的圖書館回來了（讀了 {trip.Reads} 次，花了 {G.Money(trip.Paid)}）。");
                }
            }
        }
    }
}
