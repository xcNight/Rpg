// 系統隨劇情慢慢開放（避免新玩家一開始就被所有系統淹沒）。
// 規則照常運作，這裡只決定介面要不要顯示、玩家能不能操作；貸款例外：開放前冒險者也不會來借錢。
using System.Linq;

namespace BorderLord.Core
{
    public static class Features
    {
        public const string Workers = "workers", Pricing = "pricing", Loans = "loans", Scouts = "scouts", Soldiers = "soldiers", Merchants = "merchants", Raids = "raids";
        public static readonly string[] All = { Workers, Pricing, Loans, Scouts, Soldiers, Merchants, Raids };

        public static string Name(string f)
        {
            switch (f)
            {
                case Workers: return "工人與櫃台崗位";
                case Pricing: return "店的定價";
                case Loans: return "貸款";
                case Scouts: return "偵察兵";
                case Soldiers: return "公會兵";
                case Merchants: return "外來商人";
                default: return "突襲與城防";
            }
        }

        /// <summary>在哪個面板（底部導覽的代號）</summary>
        public static string Panel(string f)
        {
            switch (f)
            {
                case Workers:
                case Loans: return "guild";
                case Pricing: return "store";
                case Scouts:
                case Soldiers: return "quest";
                case Merchants: return "build";
                default: return "master";
            }
        }

        static bool Seen(Game g, string scene) => g.Story.Seen.Contains(scene);

        public static bool On(Game g, string f)
        {
            int ch = g.Story.Chapter;
            switch (f)
            {
                case Workers: return Seen(g, "kai") || ch >= 1;
                case Pricing: return ch >= 1 || g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Building == 0 || b.Lv > 1));
                case Loans: return ch >= 1;
                case Scouts: return Seen(g, "ch1_start") || ch >= 2;
                case Soldiers: return Seen(g, "byron") || ch >= 2;
                case Merchants: return g.Merchants.Count > 0;
                default: return ch >= 3;
            }
        }

        /// <summary>開放了但玩家還沒去看過（介面在導覽上標「!」）</summary>
        public static bool Fresh(Game g, string f) => On(g, f) && !g.Story.Flags.Contains("seen:" + f);

        public static void MarkSeen(Game g, string panel)
        {
            foreach (var f in All)
                if (Panel(f) == panel && On(g, f) && !g.Story.Flags.Contains("seen:" + f)) g.Story.Flags.Add("seen:" + f);
        }
    }
}
