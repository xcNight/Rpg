// 商店的人員：每間店可以有一位工匠（影響生產速度與品質）和一位店長（客人願意付比較高的價格）。
// 應徵的人每 4 天換一批；能力 1～3 顆星，能力越好薪水越高。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class ShopHand
    {
        public int Id;
        public string Name;
        /// <summary>craft 工匠、manage 店長</summary>
        public string Role;
        /// <summary>在哪間店（建築代號）；應徵中的人是 null</summary>
        public string Shop;
        /// <summary>能力 1～3</summary>
        public int Skill;
        /// <summary>專長技能的等級（工匠：鍛造、縫製、鍊金；店長：議價）</summary>
        public int SkillLv;
        /// <summary>工匠的第二專長（例如木工）與等級；沒有是 null</summary>
        public string Extra;
        public int ExtraLv;
        /// <summary>讀書學到的生產、經營技能</summary>
        public Learning Study = new Learning();
        public int Wage, Fee;
    }

    public static class Hands
    {
        public const string Craft = "craft", Manage = "manage";
        static readonly string[] craftNames = { "老鐵匠巴頓", "布倫", "縫紉師艾達", "鍊金師維克", "學徒湯姆", "鍛工歐文", "製革師萊拉", "雕工杜克" };
        /// <summary>工匠可能帶的第二專長</summary>
        public static readonly string[] CraftSkills = { "smithing", "tailoring", "woodworking", "alchemy" };
        static readonly string[] manageNames = { "精明的蘿絲", "老掌櫃賀伯", "笑臉妮可", "算盤手卡爾", "前商隊員莎拉", "口才好的路易" };

        public static string RoleName(string role) => role == Craft ? "工匠" : "店長";

        public static ShopHand Of(Game g, string shop, string role) => g.Hands.FirstOrDefault(h => h.Shop == shop && h.Role == role);
        /// <summary>在店裡做事的人（去王都圖書館讀書的不算）</summary>
        public static ShopHand Working(Game g, string shop, string role) => Of(g, shop, role) is ShopHand h && !Library.Away(g, h) ? h : null;

        public static void RefreshCands(Game g)
        {
            g.HandCands.Clear();
            for (int i = 0; i < 3; i++)
            {
                string role = i == 2 ? Manage : (G.Rand(g) < 0.75 ? Craft : Manage);
                int skill = G.Rand(g) < 0.55 ? 1 : G.Rand(g) < 0.7 ? 2 : 3;
                var names = role == Craft ? craftNames : manageNames;
                var used = new HashSet<string>(g.Hands.Concat(g.HandCands).Select(h => h.Name));
                var free = names.Where(n => !used.Contains(n)).ToList();
                string name = free.Count > 0 ? G.Pick(g, free) : G.Pick(g, names) + "二世";
                var h = new ShopHand
                {
                    Id = g.NextId++, Name = name, Role = role, Skill = skill, SkillLv = skill - 1 + (int)(G.Rand(g) * 2),
                    Wage = (role == Craft ? 500 : 600) + 250 * (skill - 1), Fee = (20 + 15 * skill) * Data.K,
                };
                // 一半的工匠會第二種手藝（等級比本行低一點）
                if (role == Craft && G.Rand(g) < 0.5)
                {
                    h.Extra = G.Pick(g, CraftSkills.ToList());
                    h.ExtraLv = Math.Max(1, h.SkillLv - 1 + (int)(G.Rand(g) * 2));
                }
                g.HandCands.Add(h);
            }
        }

        public static string WhyNotHire(Game g, int id, string shop)
        {
            var c = g.HandCands.FirstOrDefault(x => x.Id == id);
            if (c == null) return "這個人已經不在了";
            if (!Data.ShopList.Contains(shop) && shop != Data.Tavern && shop != Data.Inn) return "這間店不需要";
            if (G.LevelOf(g, shop) == 0) return "這間店還沒蓋好";
            if (c.Role == Craft && !Data.ShopList.Contains(shop)) return "這間店不生產東西";
            if (Of(g, shop, c.Role) != null) return $"這間店已經有{RoleName(c.Role)}了";
            if (g.Gold < c.Fee) return "艾格爾不足";
            return null;
        }

        public static void Hire(Game g, int id, string shop)
        {
            if (WhyNotHire(g, id, shop) != null) return;
            var c = g.HandCands.First(x => x.Id == id);
            g.HandCands.Remove(c);
            g.Gold -= c.Fee;
            Books.Out(g, Books.Hire, c.Fee);
            c.Shop = shop;
            g.Hands.Add(c);
            G.AddLog(g, $"👷 {c.Name}成為{Data.Buildings[shop].Name}的{RoleName(c.Role)}。");
        }

        public static void Fire(Game g, int id)
        {
            var h = g.Hands.FirstOrDefault(x => x.Id == id);
            if (h == null) return;
            g.Hands.Remove(h);
            G.AddLog(g, $"{h.Name}離開了{Data.Buildings[h.Shop].Name}。");
        }

        /// <summary>每天發薪水；付不出來的人可能會走。回傳付了多少</summary>
        public static int Pay(Game g, List<string> log)
        {
            int paid = 0;
            foreach (var h in g.Hands.ToList())
            {
                if (g.Gold >= h.Wage)
                {
                    g.Gold -= h.Wage;
                    paid += h.Wage;
                }
                else if (G.Rand(g) < 0.5)
                {
                    g.Hands.Remove(h);
                    log.Add($"💸 {h.Name}領不到薪水，離開了{Data.Buildings[h.Shop].Name}。");
                }
            }
            // 店拆掉了，人也走
            g.Hands.RemoveAll(h => G.LevelOf(g, h.Shop) == 0);
            return paid;
        }

        /// <summary>工匠：能力、手藝等級（本行對得上配方的技能算全部；第二專長對得上算第二專長的等級；其他算本行的一半；沒工匠是 0）</summary>
        public static (int skill, int skillLv) Crafter(Game g, string shop, string needSkill)
        {
            var h = Working(g, shop, Craft);
            if (h == null) return (0, 0);
            int book = h.Study?.LevelOf(needSkill ?? ShopSkill(shop)) ?? 0; // 讀書學到的等級
            if (needSkill == null || ShopSkill(shop) == needSkill) return (h.Skill, Math.Max(h.SkillLv, book));
            int lv = h.SkillLv / 2; // 不是本行的手藝：本行等級的一半（手巧的人什麼都會一點）
            if (h.Extra == needSkill) lv = Math.Max(lv, h.ExtraLv);
            return (h.Skill, Math.Max(lv, book));
        }

        /// <summary>工匠真的會這個技能的等級（本行、第二專長、讀書學到的）；只是「手巧會一點」的不算（傳奇用）</summary>
        public static int TrueSkill(Game g, string shop, string needSkill)
        {
            var h = Working(g, shop, Craft);
            if (h == null) return 0;
            string s = needSkill ?? ShopSkill(shop);
            int lv = h.Study?.LevelOf(s) ?? 0;
            if (s == ShopSkill(shop)) lv = Math.Max(lv, h.SkillLv);
            if (h.Extra == s) lv = Math.Max(lv, h.ExtraLv);
            return lv;
        }

        /// <summary>這間店工匠的專長：武器店鍛造、防具店縫製（金屬防具也算鍛造）、藥鋪鍊金</summary>
        public static string ShopSkill(string shop) => shop == Data.Weapon ? "smithing" : shop == Data.Armor ? "tailoring" : shop == Data.Apothecary ? "alchemy" : null;

        /// <summary>工匠讓生產變快：每顆星快 10%</summary>
        public static double CraftSpeed(Game g, string shop) => 1 + 0.1 * (Working(g, shop, Craft)?.Skill ?? 0) + 0.05 * (Working(g, shop, Manage)?.Study?.LevelOf("management") ?? 0);

        /// <summary>店長讓客人願意多付：每顆星 +5%，議價每級再 +2%</summary>
        public static double PriceBonus(Game g, string shop)
        {
            var h = Working(g, shop, Manage);
            return h == null ? 1 : 1 + 0.05 * h.Skill + 0.02 * Math.Max(h.SkillLv, h.Study?.LevelOf("haggling") ?? 0);
        }
    }
}
