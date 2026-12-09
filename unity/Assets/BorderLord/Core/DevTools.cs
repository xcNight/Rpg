// 測試工具：讓測試的人不用從頭玩，就能跳到某一章、立刻觸發突襲等。
// 只在 Unity 編輯器與開發版（Development Build）的介面上出現，正式版看不到。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public static class DevTools
    {
        public static void AddGold(Game g, int n) => g.Gold += n;

        public static void AddMats(Game g, int n)
        {
            foreach (var k in Data.MatList) G.Give(g.Items, k, n);
        }

        public static void AddTrust(Game g, double n) => Town.AddTrust(g, n);
        public static void AddFame(Game g, int n) => g.Fame += n;

        /// <summary>所有成員（公會長、冒險者、公會兵）升級並補滿血</summary>
        public static void Strengthen(Game g, int xp = 1500)
        {
            foreach (var m in g.Members)
            {
                G.GainXp(m, xp);
                m.Hp = G.MaxHp(m);
            }
        }

        /// <summary>發現下一個地城</summary>
        public static void Discover(Game g)
        {
            if (g.Discovered < Data.Dungeons.Length) g.Discovered++;
            var log = new List<string>();
            Quests.LordQuest(g, log);
            foreach (var l in log) G.AddLog(g, l);
        }

        /// <summary>直接算作攻破下一個地城（會觸發劇情條件）</summary>
        public static void ClearNext(Game g)
        {
            if (g.Cleared >= Data.Dungeons.Length) return;
            if (g.Discovered <= g.Cleared) g.Discovered = g.Cleared + 1;
            int d = g.Cleared;
            Quests.OnDungeonClear(g, d);
            g.Cleared++;
            g.Fame += Data.FirstClearFame(d);
            if (d == Data.AbyssIndex) g.Story.Flags.Add("abyss");
            G.AddLog(g, $"（測試）直接攻破了{Data.Dungeons[d].Name}。");
        }

        /// <summary>一小時後觸發有預警的突襲（第三章以前也可以）</summary>
        public static void RaidNow(Game g)
        {
            Raids.Schedule(g, g.Day, true);
            g.Raid.Hour = (Guild.Hour(g) + 1) % 24;
            if (g.Raid.Hour < Guild.Hour(g)) g.Raid.Day = g.Day + 1;
        }

        public static void ScoutsBack(Game g)
        {
            foreach (var s in g.Scouts) if (s.Region != null) s.Left = 0.01;
        }

        /// <summary>
        /// 跳到第 chapter 章開頭（1～4）：之前的劇情算看過，地城的發現與攻破數照劇情設好，
        /// 成員升級、給錢給素材，方便直接測試那一章。
        /// </summary>
        public static void JumpTo(Game g, int chapter)
        {
            chapter = Math.Max(1, Math.Min(4, chapter));
            string start = "ch" + chapter + "_start";
            int idx = Array.FindIndex(Story.Scenes, s => s.Id == start);
            g.Story.Showing = null;
            foreach (var s in Story.Scenes.Take(idx))
                if (!g.Story.Seen.Contains(s.Id)) g.Story.Seen.Add(s.Id);
            foreach (var f in new[] { "prologue", "granted" }) if (!g.Story.Flags.Contains(f)) g.Story.Flags.Add(f);
            if (chapter >= 3 && !g.Story.Flags.Contains("market_done")) g.Story.Flags.Add("market_done");
            // 第二章結尾之後的執照場景（license）會被當成看過，旗標要補上
            if (chapter >= 3 && !g.Story.Flags.Contains("commerce_license")) g.Story.Flags.Add("commerce_license");
            g.Story.Chapter = chapter;
            g.Cleared = Math.Max(g.Cleared, chapter);
            g.Discovered = Math.Max(g.Discovered, chapter);
            if (chapter >= 3) Merchants.StoryArrivals(g);
            if (chapter >= 3 && g.RaidsDefended == 0) g.RaidsDefended = chapter >= 4 ? 1 : 0;
            g.Gold = Math.Max(g.Gold, (1500 + 500 * chapter) * Data.K);
            g.Trust = Math.Max(g.Trust, 20 + 12 * chapter);
            g.Fame = Math.Max(g.Fame, 30 * chapter);
            AddMats(g, 10);
            Strengthen(g, 800 * chapter * chapter);
            // 之前章節的目標都算完成
            string firstGoal = chapter == 1 ? "o_shop2" : chapter == 2 ? "o_talk" : chapter == 3 ? "o_raid1" : "o_cliff";
            int gi = Array.FindIndex(Story.Objectives, o => o.Id == firstGoal);
            foreach (var o in Story.Objectives.Take(gi))
                if (!g.Story.Done.Contains(o.Id)) g.Story.Done.Add(o.Id);
            var log = new List<string>();
            Quests.LordQuest(g, log);
            foreach (var l in log) G.AddLog(g, l);
            G.AddLog(g, $"（測試）跳到第 {chapter} 章開頭。");
            Story.Check(g);
        }
    }
}
