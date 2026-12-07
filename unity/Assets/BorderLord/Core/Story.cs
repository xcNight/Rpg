// 劇情：場景（一段對話，條件成立時播放）與章節目標。故事見 docs/guild-story.md。
// 介面看到 StoryState.Showing 不是 null 就暫停遊戲、顯示對話框，玩家看完呼叫 Story.Finish。
using System;
using System.Collections.Generic;
using System.Linq;

namespace BorderLord.Core
{
    public sealed class StoryState
    {
        /// <summary>主線章節：0 是序章</summary>
        public int Chapter;
        /// <summary>播過的場景</summary>
        public List<string> Seen = new List<string>();
        /// <summary>劇情旗標（例如 granted：領主批准過第一件申請）</summary>
        public List<string> Flags = new List<string>();
        /// <summary>完成的目標</summary>
        public List<string> Done = new List<string>();
        /// <summary>等著播放的場景（null 代表沒有）</summary>
        public string Showing;
    }

    public sealed class StoryLine
    {
        /// <summary>說話的人：narrator（旁白）、you（公會長）、lord（領主）……</summary>
        public string Who;
        public string Text;
        public StoryLine(string who, string text)
        {
            Who = who;
            Text = text;
        }
    }

    public sealed class StoryScene
    {
        public string Id;
        public Func<Game, bool> When;
        public StoryLine[] Lines;
        /// <summary>播完之後的效果</summary>
        public Action<Game> Then;
    }

    public sealed class Objective
    {
        public string Id;
        public Func<Game, string> Text;
        /// <summary>什麼時候出現在目標清單</summary>
        public Func<Game, bool> Show;
        /// <summary>完成條件（null 代表這個目標不會自己完成）</summary>
        public Func<Game, bool> Done;
    }

    public sealed class Speaker
    {
        public string Name;
        /// <summary>頭像用的外觀（職業代號或 noble）；null 代表沒有頭像</summary>
        public string Look;
    }

    public static class Story
    {
        public const string Narrator = "narrator", You = "you", Lord = "lord";
        /// <summary>序章哥布林的期限</summary>
        public const int GoblinDeadline = 7;

        public static Speaker SpeakerOf(Game g, string who)
        {
            switch (who)
            {
                case You: return new Speaker { Name = G.Master(g).Name, Look = Data.Master };
                case Lord: return new Speaker { Name = "領主 " + Town.LordName, Look = "noble" };
                default: return new Speaker { Name = null, Look = null };
            }
        }

        static StoryLine N(string t) => new StoryLine(Narrator, t);
        static StoryLine Y(string t) => new StoryLine(You, t);
        static StoryLine L(string t) => new StoryLine(Lord, t);

        static bool Has(Game g, string flag) => g.Story.Flags.Contains(flag);
        static bool SeenScene(Game g, string id) => g.Story.Seen.Contains(id);
        static bool OwnShopDone(Game g) => g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && (b.Lv > 1 || b.Building == 0));
        static bool OwnShopStarted(Game g) => g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild);

        // ── 場景（依順序檢查，一次播一個） ──
        public static readonly StoryScene[] Scenes =
        {
            new StoryScene
            {
                Id = "arrive",
                When = g => true,
                Lines = new[]
                {
                    N("北方邊境，通往石溪鎮的小路上。"),
                    Y("……總算甩掉那群哥布林了。貨車的輪子也快散了。"),
                    N("石溪鎮比想像中冷清：一半的房子空著，路上看不到幾個人。"),
                    Y("魔物這麼多，卻沒有冒險者落腳的地方……這裡缺的，是一間冒險者公會。"),
                    N("你帶著僅剩的貨物，去見這裡的領主。"),
                    L("行商？石溪鎮沒什麼好買的，你走錯路了。"),
                    Y("我不是來做買賣的。我想在這裡成立冒險者公會。"),
                    L("……公會？前幾年也有人這麼說，收了錢就跑了。"),
                    L("鎮中央有一間空倉庫，先借你用。七天內把鎮外的哥布林解決，我們再談。"),
                    L("還有，這裡每一寸土地都屬於領地。想蓋任何東西，都要先來找我申請。"),
                    N("目標：申請土地蓋一間自己的店，並在 7 天內攻破哥布林洞窟。點底部的「建設」開始。"),
                },
                Then = g => g.Story.Flags.Add("prologue"),
            },
            new StoryScene
            {
                Id = "first_apply",
                When = g => g.Applications.Count > 0,
                Lines = new[]
                {
                    L("申請書我收到了。明天早上給你答覆。"),
                    N("領主會依照對你的信任度決定要不要批准。準時繳稅、完成委託、打響公會的名聲，都能讓她更信任你。"),
                    N("申請時要先把費用交給領主保管；被駁回或撤回會全額退還。"),
                },
            },
            new StoryScene
            {
                Id = "first_granted",
                When = g => Has(g, "granted"),
                Lines = new[]
                {
                    L("那塊地就交給你了。別讓我後悔。"),
                    Y("謝謝領主大人。等著看吧，石溪鎮會熱鬧起來的。"),
                },
            },
            new StoryScene
            {
                Id = "goblin_late",
                When = g => g.Day > GoblinDeadline && g.Cleared == 0 && SeenScene(g, "arrive"),
                Lines = new[]
                {
                    L("七天過了，哥布林還在鎮外晃。"),
                    L("……我再給你一點時間。但別讓我失望太多次。"),
                },
                Then = g => Town.AddTrust(g, -5),
            },
            new StoryScene
            {
                Id = "goblins_cleared",
                When = g => g.Cleared >= 1 && SeenScene(g, "arrive"),
                Lines = new[]
                {
                    L("哥布林洞窟被攻破了？……看來你們不只是嘴上說說。"),
                    L("公會可以留下。以後鎮上的事，也許還要麻煩你們。"),
                    Y("交給我們吧。"),
                    N("領主的信任度上升了。序章的後半段（登記冒險團隊、委託招標、素材收購）會在下一個版本加入。"),
                },
                Then = g => Town.AddTrust(g, 10),
            },
        };

        // ── 目標 ──
        public static readonly Objective[] Objectives =
        {
            new Objective
            {
                Id = "o_apply",
                Text = g => "向領主申請土地，蓋一間自己的店",
                Show = g => Has(g, "prologue"),
                Done = OwnShopStarted,
            },
            new Objective
            {
                Id = "o_build",
                Text = g => "等新的店完工",
                Show = g => Has(g, "prologue") && OwnShopStarted(g),
                Done = OwnShopDone,
            },
            new Objective
            {
                Id = "o_goblin",
                Text = g => g.Day <= GoblinDeadline ? $"攻破哥布林洞窟（期限第 {GoblinDeadline} 天，還剩 {GoblinDeadline - g.Day + 1} 天）" : "攻破哥布林洞窟（已經超過期限）",
                Show = g => Has(g, "prologue"),
                Done = g => g.Cleared >= 1,
            },
            new Objective
            {
                Id = "o_more",
                Text = g => "繼續經營公會，累積領主的信任（序章後半開發中）",
                Show = g => g.Cleared >= 1 && OwnShopDone(g),
                Done = null,
            },
        };

        public static StoryScene SceneOf(string id) => Scenes.FirstOrDefault(s => s.Id == id);

        /// <summary>目前顯示的目標（完成的排在後面，最多顯示最近完成的兩個）</summary>
        public static List<(Objective o, bool done)> Active(Game g)
        {
            var list = new List<(Objective, bool)>();
            foreach (var o in Objectives)
                if (!g.Story.Done.Contains(o.Id) && o.Show(g)) list.Add((o, false));
            foreach (var id in g.Story.Done.Skip(Math.Max(0, g.Story.Done.Count - 2)).Reverse())
            {
                var o = Objectives.FirstOrDefault(x => x.Id == id);
                if (o != null) list.Add((o, true));
            }
            return list;
        }

        /// <summary>檢查目標有沒有完成、有沒有場景要播（隨時可以呼叫）</summary>
        public static void Check(Game g)
        {
            foreach (var o in Objectives)
                if (o.Done != null && !g.Story.Done.Contains(o.Id) && o.Show(g) && o.Done(g))
                {
                    g.Story.Done.Add(o.Id);
                    G.AddLog(g, $"✔ 目標完成：{o.Text(g)}");
                }
            if (g.Story.Showing != null || g.Over != null) return;
            foreach (var s in Scenes)
                if (!g.Story.Seen.Contains(s.Id) && s.When(g))
                {
                    g.Story.Showing = s.Id;
                    return;
                }
        }

        /// <summary>看完目前的場景：套用效果，再檢查下一個</summary>
        public static void Finish(Game g)
        {
            var s = SceneOf(g.Story.Showing);
            g.Story.Showing = null;
            if (s == null) return;
            g.Story.Seen.Add(s.Id);
            s.Then?.Invoke(g);
            Check(g);
        }
    }
}
