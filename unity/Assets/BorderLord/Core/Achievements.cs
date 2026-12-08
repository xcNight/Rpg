// 成就：跟著玩家（不是跟著存檔），三個存檔欄位共用。
// 核心只定義成就和達成條件；記錄哪些已經解鎖、通知 Steam 等平台，由 Unity 那邊（Game/AchievementKit）處理。
// 新增成就只要在 Defs 加一筆；Id 上架後就不要再改（Steam 後台用同一個 Id）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class AchDef
    {
        public string Id, Name, Desc;
        /// <summary>隱藏成就：達成前只顯示「？？？」</summary>
        public bool Hidden;
        public Func<Game, bool> Done;
    }

    public static class Achievements
    {
        static AchDef A(string id, string name, string desc, Func<Game, bool> done, bool hidden = false) =>
            new AchDef { Id = id, Name = name, Desc = desc, Done = done, Hidden = hidden };

        static bool Flag(Game g, string f) => g.Story.Flags.Contains(f);
        static int SidesDone(Game g) => g.Side.Count(kv => kv.Value == SideQuests.Done);

        public static readonly AchDef[] Defs =
        {
            // ── 起步 ──
            A("first_build", "第一塊磚", "公會的第一間店完工", g => g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && b.Building == 0)),
            A("first_quest", "開張大吉", "完成第一件委託", g => g.Stats.QuestsDone >= 1),
            A("first_worker", "櫃台有人了", "雇用第一位工人", g => g.Workers.Count >= 1),
            A("two_teams", "結伴同行", "公會裡有兩個冒險團隊", g => g.Teams.Count(t => t.Members.Count > 0) >= 2),
            A("first_clear", "地城初體驗", "第一次攻破地城", g => g.Cleared >= 1),

            // ── 主線 ──
            A("chapter1", "邊境的公會", "完成序章", g => g.Story.Chapter >= 1),
            A("chapter2", "市場之爭", "進入第二章", g => g.Story.Chapter >= 2),
            A("chapter3", "邊境的威脅", "進入第三章", g => g.Story.Chapter >= 3),
            A("chapter4", "深淵之門", "進入第四章", g => g.Story.Chapter >= 4),
            A("main_done", "封印恢復", "完成主線", g => Flag(g, "main_done")),
            A("no_death", "一個都不能少", "沒有任何人陣亡就完成主線", g => Flag(g, "main_done") && g.Dead.Count == 0, true),
            A("rift", "深淵的盡頭", "攻破深淵裂隙", g => g.Cleared >= 7, true),

            // ── 公會與城鎮 ──
            A("rank_c", "小有名氣", "公會等級到 C", g => Growth.RankIndex(g) >= 2),
            A("rank_a", "遠近馳名", "公會等級到 A", g => Growth.RankIndex(g) >= 4),
            A("rank_s", "傳說中的公會", "公會等級到 S", g => Growth.RankIndex(g) >= 5),
            A("town", "村變成鎮", "霜溪鎮的規模成長為「鎮」", g => Growth.Stage(g) >= 1),
            A("city", "邊境之城", "霜溪鎮的規模成長為「城」", g => Growth.Stage(g) >= 2),
            A("trust100", "領主的心腹", "領主的信任度到 100", g => g.Trust >= 99.999),
            A("rich", "金庫滿滿", "同時擁有 200 萬艾格爾", g => g.Gold >= 2000000),
            A("year2", "第二個春天", "經營到第二年", g => g.Day > Data.YearDays),

            // ── 戰鬥 ──
            A("raid1", "守住了！", "第一次守住突襲", g => g.RaidsDefended >= 1),
            A("raid10", "霜溪鎮的城牆", "守住 10 次突襲", g => g.RaidsDefended >= 10),
            A("pact", "並肩作戰", "和守兵隊長簽訂城防協議", g => Flag(g, "pact")),
            A("kills1000", "魔物剋星", "公會總共打倒 1000 隻魔物", g => g.Stats.Kills >= 1000),
            A("master20", "公會長親自出馬", "公會長升到 20 級", g => G.Master(g).Lv >= 20),
            A("full_gear", "全副武裝", "有人的武器和防具都到最高等級", g => g.Members.Any(m => m.Weapon >= Data.GearMax && m.Armor >= Data.GearMax)),

            // ── 商人與支線 ──
            A("partner", "生意夥伴", "和外來商人合夥", g => g.Merchants.Any(m => m.Partner)),
            A("acquire", "併購", "收購一間外來商人的店", g => Flag(g, "acquired")),
            A("side1", "熱心的公會長", "完成一條支線", g => SidesDone(g) >= 1),
            A("side_all", "有求必應", "完成所有支線", g => SidesDone(g) >= SideQuests.Defs.Length),
            A("cat", "公會的貓", "收養流浪貓", g => Flag(g, "cat"), true),
        };

        public static AchDef Def(string id) => Defs.FirstOrDefault(d => d.Id == id);

        /// <summary>檢查有沒有新達成的成就（已經解鎖的跳過）；回傳這次新達成的</summary>
        public static List<AchDef> Check(Game g, ICollection<string> unlocked)
        {
            var got = new List<AchDef>();
            foreach (var d in Defs)
            {
                if (unlocked.Contains(d.Id)) continue;
                bool ok;
                try
                {
                    ok = d.Done(g);
                }
                catch (Exception)
                {
                    ok = false;
                }
                if (ok) got.Add(d);
            }
            return got;
        }
    }
}
