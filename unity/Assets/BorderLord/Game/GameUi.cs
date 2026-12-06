// 遊戲介面（uGUI，全部由程式建立）：左上資源、右上速度、場景標籤、提示列、跑馬燈、底部導覽與六個面板、
// 對話框（建築、人物、事件、結算）、戰鬥小視窗、地圖上的名字與飄字。內容移植自網頁版 main.ts。
// 版面以直式手機 1080×1920 為準。
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BorderLord.App
{
    public sealed class GameUi
    {
        readonly GameMain m;
        Game g => m.G0;

        readonly RectTransform safe, labelLayer;
        readonly List<Text> labelPool = new List<Text>();
        readonly Text hudDate, hudRes, ticker, paused, banner, dungeonBanner;
        readonly RectTransform hudClock;
        readonly Button[] speedBtns = new Button[4];
        readonly RectTransform chipRow;
        string chipSig;
        readonly GameObject bannerBox;
        readonly Button bannerOk, bannerCancel;
        readonly GameObject panelBox, modalBox;
        readonly Text panelTitle;
        readonly ListView panelList, modalList;
        readonly Dictionary<string, Button> navBtns = new Dictionary<string, Button>();
        readonly Dictionary<string, Text> navBadges = new Dictionary<string, Text>();
        readonly GameObject pipBox, pipRawGo;
        readonly Text pipTitle, pipTravel;
        readonly Button pipMinBtn;
        float refreshT;
        bool panelDirty = true, modalDirty = true;

        static readonly (string id, string name)[] Nav = { ("build", "建設"), ("quest", "地城"), ("board", "委託"), ("guild", "冒險者"), ("store", "倉庫"), ("lord", "領主") };
        static readonly Dictionary<string, string> PanelTitles = new Dictionary<string, string>
        {
            ["build"] = "建設", ["quest"] = "地城與出征", ["board"] = "委託告示板", ["guild"] = "冒險者公會", ["store"] = "倉庫與生產", ["lord"] = "領主",
        };
        const float NavH = 150;

        public GameUi(GameMain main)
        {
            m = main;
            var canvasGo = new GameObject("UI");
            Object.DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            safe = UiKit.Rt(UiKit.Node("safe", canvasGo.transform));
            UiKit.Anchor(safe, 0, 0, 1, 1);

            // 地圖上的文字（最底層，不擋點擊）
            labelLayer = UiKit.Rt(UiKit.Node("labels", safe));
            UiKit.Anchor(labelLayer, 0, 0, 1, 1);

            // 左上：日期、資源、一天的進度
            var hud = UiKit.Box(safe, Theme.Overlay, "hud");
            UiKit.Anchor(hud.rectTransform, 0, 1, 0, 1);
            hud.rectTransform.pivot = new Vector2(0, 1);
            hud.rectTransform.anchoredPosition = new Vector2(20, -20);
            hud.rectTransform.sizeDelta = new Vector2(600, 170);
            hud.raycastTarget = false;
            hudDate = UiKit.Label(hud.transform, "", 34, Theme.Fg);
            UiKit.Anchor(hudDate.rectTransform, 0, 1, 1, 1, 22, 0, 16, 12).sizeDelta = new Vector2(-38, 56);
            hudDate.rectTransform.anchoredPosition = new Vector2(3, -40);
            hudRes = UiKit.Label(hud.transform, "", 34, Theme.Fg);
            UiKit.Anchor(hudRes.rectTransform, 0, 1, 1, 1, 22, 0, 16, 0).sizeDelta = new Vector2(-38, 56);
            hudRes.rectTransform.anchoredPosition = new Vector2(3, -96);
            var clockBg = UiKit.Box(hud.transform, new Color(1, 1, 1, 0.18f), "clock");
            UiKit.Anchor(clockBg.rectTransform, 0, 0, 1, 0, 22, 18, 22, 0).sizeDelta = new Vector2(-44, 10);
            clockBg.rectTransform.anchoredPosition = new Vector2(0, 23);
            hudClock = UiKit.Box(clockBg.transform, Theme.Gold, "fill").rectTransform;
            UiKit.Anchor(hudClock, 0, 0, 0, 1);

            // 右上：速度
            var speed = UiKit.Box(safe, Theme.Overlay, "speed");
            UiKit.Anchor(speed.rectTransform, 1, 1, 1, 1);
            speed.rectTransform.pivot = new Vector2(1, 1);
            speed.rectTransform.anchoredPosition = new Vector2(-20, -20);
            speed.rectTransform.sizeDelta = new Vector2(4 * 104 + 22, 112);
            var sh = UiKit.HLayout(speed.gameObject, 10, 6);
            sh.childForceExpandWidth = true;
            int[] speeds = { 0, 1, 2, 4 };
            for (int i = 0; i < 4; i++)
            {
                int s = speeds[i];
                speedBtns[i] = UiKit.Button(speed.transform, s == 0 ? "暫停" : s + "×", () => m.Speed = s, 30);
            }

            // 場景標籤（可左右捲）
            var chips = UiKit.Node("scenes", safe);
            var chipsRt = UiKit.Rt(chips);
            UiKit.Anchor(chipsRt, 0, 1, 1, 1);
            chipsRt.pivot = new Vector2(0, 1);
            chipsRt.anchoredPosition = new Vector2(20, -205);
            chipsRt.sizeDelta = new Vector2(-40, 90);
            var chipScroll = chips.AddComponent<ScrollRect>();
            chipScroll.vertical = false;
            chipScroll.movementType = ScrollRect.MovementType.Clamped;
            var chipView = UiKit.Node("viewport", chips.transform);
            UiKit.Anchor(UiKit.Rt(chipView), 0, 0, 1, 1);
            chipView.AddComponent<RectMask2D>();
            var cr = UiKit.Node("content", chipView.transform);
            chipRow = UiKit.Rt(cr);
            chipRow.anchorMin = new Vector2(0, 0);
            chipRow.anchorMax = new Vector2(0, 1);
            chipRow.pivot = new Vector2(0, 0.5f);
            UiKit.HLayout(cr, 0, 12);
            cr.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            chipScroll.viewport = UiKit.Rt(chipView);
            chipScroll.content = chipRow;

            // 擺放／鋪路的提示列
            var bb = UiKit.Box(safe, Theme.Overlay, "banner");
            bannerBox = bb.gameObject;
            UiKit.Anchor(bb.rectTransform, 0.5f, 1, 0.5f, 1);
            bb.rectTransform.pivot = new Vector2(0.5f, 1);
            bb.rectTransform.anchoredPosition = new Vector2(0, -310);
            bb.rectTransform.sizeDelta = new Vector2(1000, 220);
            banner = UiKit.Label(bb.transform, "", 32, Theme.Fg, TextAnchor.MiddleCenter);
            UiKit.Anchor(banner.rectTransform, 0, 0.45f, 1, 1, 20, 0, 20, 10);
            var bbRow = UiKit.Node("row", bb.transform);
            UiKit.Anchor(UiKit.Rt(bbRow), 0, 0, 1, 0.45f, 30, 16, 30, 0);
            var bbh = UiKit.HLayout(bbRow, 0, 20);
            bbh.childForceExpandWidth = true;
            bannerOk = UiKit.Button(bbRow.transform, "確定", () =>
            {
                if (m.PlacingId != null) m.ConfirmPlace();
                else m.RoadMode = false;
            }, 32, true);
            bannerCancel = UiKit.Button(bbRow.transform, "取消", () =>
            {
                m.CancelPlace();
                m.RoadMode = false;
            }, 32);

            paused = UiKit.Label(safe, "暫停中", 44, Theme.Fg, TextAnchor.MiddleCenter, true);
            UiKit.Anchor(paused.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f).sizeDelta = new Vector2(400, 100);

            dungeonBanner = UiKit.Label(safe, "", 52, Theme.Gold, TextAnchor.MiddleCenter, true);
            UiKit.Anchor(dungeonBanner.rectTransform, 0, 0.72f, 1, 0.72f).sizeDelta = new Vector2(0, 100);

            // 左下：最近的訊息
            ticker = UiKit.Label(safe, "", 28, Theme.Fg, TextAnchor.LowerLeft, true);
            UiKit.Anchor(ticker.rectTransform, 0, 0, 0.56f, 0, 24, 0, 0, 0);
            ticker.rectTransform.pivot = new Vector2(0, 0);
            ticker.rectTransform.anchoredPosition = new Vector2(24, NavH + 20);
            ticker.rectTransform.sizeDelta = new Vector2(-24, 200);

            // 右下：戰鬥小視窗
            var pip = UiKit.Box(safe, Theme.Overlay, "pip");
            pipBox = pip.gameObject;
            UiKit.Anchor(pip.rectTransform, 1, 0, 1, 0);
            pip.rectTransform.pivot = new Vector2(1, 0);
            pip.rectTransform.anchoredPosition = new Vector2(-20, NavH + 20);
            pip.rectTransform.sizeDelta = new Vector2(480, 380);
            var pipHead = UiKit.Node("head", pip.transform);
            UiKit.Anchor(UiKit.Rt(pipHead), 0, 1, 1, 1).sizeDelta = new Vector2(0, 72);
            UiKit.Rt(pipHead).anchoredPosition = new Vector2(0, -36);
            var ph = UiKit.HLayout(pipHead, 6, 6);
            pipTitle = UiKit.Label(pipHead.transform, "", 26, Theme.Fg);
            UiKit.Layout(pipTitle.gameObject, flexW: 1);
            UiKit.Layout(UiKit.Button(pipHead.transform, "‹", () => CyclePip(-1), 30).gameObject, prefW: 64);
            UiKit.Layout(UiKit.Button(pipHead.transform, "›", () => CyclePip(1), 30).gameObject, prefW: 64);
            pipMinBtn = UiKit.Button(pipHead.transform, "－", () => m.PipMin = !m.PipMin, 30);
            UiKit.Layout(pipMinBtn.gameObject, prefW: 64);
            UiKit.Layout(UiKit.Button(pipHead.transform, "✕", () => m.SetPip(false), 30).gameObject, prefW: 64);
            pipRawGo = UiKit.Node("view", pip.transform);
            UiKit.Anchor(UiKit.Rt(pipRawGo), 0, 0, 1, 1, 8, 8, 8, 76);
            var raw = pipRawGo.AddComponent<RawImage>();
            raw.texture = m.PipTex;
            pipRawGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                var e = m.PipTarget();
                if (e != null && e.Phase == Phase.Fight) m.SetScene(Sim.DungeonScene(e));
            });
            pipTravel = UiKit.Label(pip.transform, "", 30, Theme.Fg, TextAnchor.MiddleCenter);
            UiKit.Anchor(pipTravel.rectTransform, 0, 0, 1, 1, 16, 16, 16, 80);

            // 面板（從下方滑出）
            var panel = UiKit.Box(safe, Theme.Bg, "panel");
            panelBox = panel.gameObject;
            UiKit.Anchor(panel.rectTransform, 0, 0, 1, 0.6f, 0, NavH, 0, 0);
            var head = UiKit.Node("head", panel.transform);
            UiKit.Anchor(UiKit.Rt(head), 0, 1, 1, 1).sizeDelta = new Vector2(0, 110);
            UiKit.Rt(head).anchoredPosition = new Vector2(0, -55);
            var hh = UiKit.HLayout(head, 20, 10);
            panelTitle = UiKit.Label(head.transform, "", 42, Theme.Gold);
            panelTitle.fontStyle = FontStyle.Bold;
            UiKit.Layout(panelTitle.gameObject, flexW: 1);
            UiKit.Layout(UiKit.Button(head.transform, "關閉", () => m.ClosePanel(), 32).gameObject, prefW: 160);
            panelList = new ListView(panel.transform);
            UiKit.Anchor(panelList.Root, 0, 0, 1, 1, 0, 0, 0, 110);

            // 底部導覽
            var nav = UiKit.Box(safe, new Color32(27, 29, 37, 255), "nav");
            UiKit.Anchor(nav.rectTransform, 0, 0, 1, 0).sizeDelta = new Vector2(0, NavH);
            nav.rectTransform.pivot = new Vector2(0.5f, 0);
            nav.rectTransform.anchoredPosition = Vector2.zero;
            var nh = UiKit.HLayout(nav.gameObject, 0, 0);
            nh.childForceExpandWidth = true;
            foreach (var (id, name) in Nav)
            {
                var b = UiKit.Button(nav.transform, name, () => m.TogglePanel(id), 36);
                b.GetComponent<Image>().color = new Color(0, 0, 0, 0);
                navBtns[id] = b;
                var badge = UiKit.Label(b.transform, "", 26, Color.white, TextAnchor.MiddleCenter);
                var badgeBg = badge.gameObject.AddComponent<Outline>();
                badgeBg.effectColor = new Color(0.9f, 0.33f, 0.24f);
                badgeBg.effectDistance = new Vector2(3, -3);
                UiKit.Anchor(badge.rectTransform, 0.62f, 0.62f, 0.62f, 0.62f).sizeDelta = new Vector2(60, 40);
                navBadges[id] = badge;
            }

            // 對話框（最上層）
            var modal = UiKit.Box(safe, new Color(0.04f, 0.05f, 0.07f, 0.6f), "modal");
            modalBox = modal.gameObject;
            UiKit.Anchor(modal.rectTransform, 0, 0, 1, 1);
            modal.gameObject.AddComponent<Button>().onClick.AddListener(() => m.CloseModal());
            var sheet = UiKit.Box(modal.transform, Theme.Bg, "sheet");
            UiKit.Anchor(sheet.rectTransform, 0, 0, 1, 0.72f);
            sheet.gameObject.AddComponent<Button>(); // 點在框內不要關掉
            modalList = new ListView(sheet.transform);
            UiKit.Anchor(modalList.Root, 0, 0, 1, 1, 0, 10, 0, 10);
        }

        public void PanelChanged()
        {
            panelDirty = true;
            panelList.ScrollTop();
        }

        public void ModalChanged()
        {
            modalDirty = true;
            modalList.ScrollTop();
        }

        void CyclePip(int dir)
        {
            var list = g.Expeditions.Where(e => e.Phase != Phase.Gather).ToList();
            var cur = m.PipTarget();
            if (cur == null || list.Count < 2) return;
            int i = list.IndexOf(cur);
            m.PipExp = list[(i + dir + list.Count) % list.Count].Id;
        }

        // ── 每一格畫面 ──
        public void Refresh(List<WorldLabel> labels)
        {
            // 安全區域（瀏海、圓角）
            var sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);

            int hour = (int)(6 + g.Time / Sim.DaySeconds * 18);
            int remain = Mathf.Max(0, Data.YearDays - g.Day + 1);
            hudDate.text = $"{Data.DateLabel(Mathf.Min(g.Day, Data.YearDays))}  {hour}:00  <color=#a9a79f>剩 {remain} 天</color>";
            hudRes.text = $"<color=#f0c674>金幣 {g.Gold}</color>　礦石 {Core.G.Get(g.Items, Data.Ore)}　聲望 {g.Fame}";
            hudClock.anchorMax = new Vector2((float)(g.Time / Sim.DaySeconds), 1);
            int[] speeds = { 0, 1, 2, 4 };
            for (int i = 0; i < 4; i++) speedBtns[i].GetComponent<Image>().color = speeds[i] == m.Speed ? Theme.BtnPrimary : Theme.Btn;
            for (int i = 0; i < 4; i++) speedBtns[i].GetComponentInChildren<Text>().color = speeds[i] == m.Speed ? new Color32(30, 28, 22, 255) : Theme.Fg;
            paused.gameObject.SetActive(m.Speed == 0 && g.Over == null);
            ticker.text = string.Join("\n", g.Log.Skip(Mathf.Max(0, g.Log.Count - 3)).Reverse().Select(Txt.Clean));
            RefreshChips();
            RefreshNav();
            RefreshBanner();
            RefreshPip();
            RefreshDungeonBanner();
            RefreshLabels(labels);

            // 面板與對話框：手指按著時不重建（以免打斷點擊）
            bool pressing = Input.GetMouseButton(0) || Input.touchCount > 0;
            refreshT += Time.unscaledDeltaTime;
            panelBox.SetActive(m.Panel != null);
            modalBox.SetActive(m.Modal != null);
            if (!pressing && (panelDirty || modalDirty || refreshT > 0.4f))
            {
                refreshT = 0;
                if (m.Panel != null)
                {
                    panelTitle.text = PanelTitles[m.Panel];
                    panelList.Render(PanelItems(), panelDirty);
                }
                if (m.Modal != null) modalList.Render(ModalItems(), modalDirty);
                panelDirty = modalDirty = false;
            }
        }

        void RefreshChips()
        {
            var chips = new List<(string label, string scene, bool enabled)> { ("城鎮", Sim.Town, true) };
            foreach (var f in Data.FieldList)
            {
                var info = Data.Fields[f];
                bool locked = g.Fame < info.Fame;
                string s = Sim.FieldScene(f);
                int n = m.Live.Units.Count(u => u.Scene == s);
                chips.Add((locked ? $"{info.Name}（聲望 {info.Fame}）" : $"{info.Name} {Data.FieldRank(f, g.Day)} 級・{n} 人", s, !locked));
            }
            foreach (var e in g.Expeditions.Where(x => x.Phase == Phase.Fight)) chips.Add(($"{Data.Dungeons[e.Dungeon].Name} 第 {e.Floor} 層", Sim.DungeonScene(e), true));
            string sig = string.Join("|", chips.Select(c => c.label + c.enabled + (c.scene == m.Scene)));
            if (sig == chipSig) return;
            chipSig = sig;
            for (int i = chipRow.childCount - 1; i >= 0; i--) Object.Destroy(chipRow.GetChild(i).gameObject);
            foreach (var (label, scene, enabled) in chips)
            {
                var sc = scene;
                var b = UiKit.Button(chipRow, label, () => m.SetScene(sc), 28, sc == m.Scene);
                b.interactable = enabled;
                var t = b.GetComponentInChildren<Text>();
                UiKit.Layout(b.gameObject, prefW: t.preferredWidth + 48);
            }
        }

        void RefreshNav()
        {
            foreach (var (id, _) in Nav)
            {
                var t = navBtns[id].GetComponentInChildren<Text>();
                t.color = m.Panel == id ? Theme.Gold : Theme.Muted;
                int n = id == "quest" ? g.Unread : id == "board" ? g.Quests.Count(q => !q.Accepted) : 0;
                navBadges[id].text = n > 0 ? n.ToString() : "";
            }
        }

        void RefreshBanner()
        {
            bool placing = m.PlacingId != null && m.Scene == Sim.Town;
            bool road = m.RoadMode && m.Scene == Sim.Town;
            bannerBox.SetActive(placing || road);
            if (placing)
            {
                var info = Data.Buildings[m.PlacingId];
                var s = World.ShapeOf(m.PlacingId);
                var why = Actions.WhyNotBuild(g, m.PlacingId, m.PlacingAt.X, m.PlacingAt.Y);
                banner.text = $"放置 {info.Name}（{s.W}×{s.H}）：" + (why != null ? $"<color=#ff9e8a>{why}</color>" : "<color=#9ce0a8>可以蓋在這裡</color>") + "\n<size=26><color=#a9a79f>點地圖選位置，再點一次或按「確定」蓋下去</color></size>";
                bannerOk.interactable = why == null;
                UiKit.SetButtonText(bannerOk, "確定");
                bannerCancel.gameObject.SetActive(true);
            }
            else if (road)
            {
                banner.text = $"鋪路：點或拖曳格子鋪路／拆路（每格 {Data.RoadCost} 金幣）\n<size=26><color=#a9a79f>雙指可以移動地圖</color></size>";
                bannerOk.interactable = true;
                UiKit.SetButtonText(bannerOk, "完成");
                bannerCancel.gameObject.SetActive(false);
            }
        }

        void RefreshPip()
        {
            bool show = m.PipVisible();
            pipBox.SetActive(show);
            if (!show) return;
            var e = m.PipTarget();
            int n = g.Expeditions.Count(x => x.Phase != Phase.Gather);
            pipTitle.text = $"{Data.Dungeons[e.Dungeon].Name}・{PhaseText(e)}";
            UiKit.SetButtonText(pipMinBtn, m.PipMin ? "＋" : "－");
            var rt = pipBox.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(480, m.PipMin ? 76 : 380);
            bool fight = e.Phase == Phase.Fight;
            pipRawGo.SetActive(!m.PipMin && fight);
            pipTravel.gameObject.SetActive(!m.PipMin && !fight);
            if (!fight)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt((float)(Sim.TravelSeconds(e) - e.T)));
                var names = string.Join("、", e.Party.Select(id => Core.G.Member(g, id)).Where(x => x != null).Select(x => x.Id == Core.G.LordId ? "領主" : x.Name));
                pipTravel.text = e.Phase == Phase.Back ? $"凱旋回城中……\n還要 {left} 秒\n\n<size=24>{names}</size>" : e.Phase == Phase.Out ? $"行軍前往{Data.Dungeons[e.Dungeon].Name}……\n還要 {left} 秒\n\n<size=24>{names}</size>" : "隊伍正從南門出發……";
            }
        }

        void RefreshDungeonBanner()
        {
            string text = "";
            if (Sim.IsDungeon(m.Scene))
            {
                var e = g.Expeditions.FirstOrDefault(x => Sim.DungeonScene(x) == m.Scene);
                if (e != null && m.Live.Banner.TryGetValue(e.Id, out var b) && b.T < 2.2) text = b.Text;
            }
            dungeonBanner.text = text;
        }

        void RefreshLabels(List<WorldLabel> labels)
        {
            var cam = m.Rig.Cam;
            int used = 0;
            // 地圖縮得太小時不顯示名字
            bool names = cam.orthographicSize < 14;
            foreach (var l in labels)
            {
                if (!names && l.Alpha >= 1) continue;
                var sp = cam.WorldToScreenPoint(l.Pos);
                if (sp.x < -100 || sp.y < -50 || sp.x > Screen.width + 100 || sp.y > Screen.height + 50) continue;
                if (used >= labelPool.Count)
                {
                    var t = UiKit.Label(labelLayer, "", 22, Color.white, TextAnchor.LowerCenter, true);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    t.rectTransform.sizeDelta = new Vector2(400, 60);
                    t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero;
                    t.rectTransform.pivot = new Vector2(0.5f, 0);
                    labelPool.Add(t);
                }
                var lab = labelPool[used++];
                lab.gameObject.SetActive(true);
                lab.text = l.Text;
                lab.fontSize = l.Size;
                lab.color = new Color(l.Color.r, l.Color.g, l.Color.b, l.Alpha);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(labelLayer, sp, null, out var local);
                lab.rectTransform.anchoredPosition = local + labelLayer.rect.size * labelLayer.pivot;
            }
            for (int i = used; i < labelPool.Count; i++) labelPool[i].gameObject.SetActive(false);
        }

        // ── 共用片段 ──
        static string PhaseText(Expedition e)
        {
            int left = Mathf.Max(0, Mathf.CeilToInt((float)(Sim.TravelSeconds(e) - e.T)));
            switch (e.Phase)
            {
                case Phase.Gather: return "在公會門口集合中";
                case Phase.Depart: return "從南門出發中";
                case Phase.Out: return $"行軍中（還要 {left} 秒）";
                case Phase.Fight: return $"第 {e.Floor}／{Data.Dungeons[e.Dungeon].Floors} 層戰鬥中";
                default: return $"回程中（還要 {left} 秒）";
            }
        }

        string Status(Adventurer a)
        {
            var e = g.Expeditions.FirstOrDefault(x => x.Party.Contains(a.Id));
            if (e != null) return $"{Data.Dungeons[e.Dungeon].Name}：{PhaseText(e)}";
            if (a.Id == Core.G.LordId && !Core.G.LordAvailable(g)) return $"<color=#ff8a80>昏迷休養中（到第 {g.LordOutUntil} 天）</color>";
            var u = m.Live.Units.FirstOrDefault(x => x.Id == a.Id);
            if (u != null && u.Downed) return "<color=#ff8a80>在城外倒下，正在撤回</color>";
            if (u != null && Sim.IsField(u.Scene))
            {
                var f = Data.Fields[Sim.FieldOf(u.Scene)];
                return u.Goal.Type == Goal.ToTown ? $"從{f.Name}回來中" : $"在{f.Name}打怪";
            }
            if (u != null && u.Goal.Type == Goal.ToField) return $"前往{Data.Fields[u.Goal.Field].Name}";
            if (a.Hp < Core.G.MaxHp(a) * 0.5) return "<color=#ff8a80>在鎮上養傷</color>";
            if (u != null && u.Goal.Type == Goal.Inside)
            {
                var b = g.Buildings.FirstOrDefault(x => x.Uid == u.Goal.Uid);
                if (b != null) return $"在{Data.Buildings[b.Id].Name}裡";
            }
            return "在鎮上";
        }

        Item AdvCard(Adventurer a, string extra = null)
        {
            var c = Data.Classes[a.Cls];
            int max = Core.G.MaxHp(a);
            string sub = $"血量 {Mathf.RoundToInt((float)a.Hp)}/{max}・攻 {Core.G.Atk(a)}・防 {Core.G.Def(a)}・武器 +{a.Weapon}・防具 +{a.Armor}" + (a.Id == Core.G.LordId ? "" : $"・錢 {a.Gold}");
            if (extra != null) sub += "\n" + extra;
            return new Item
            {
                Kind = Item.Card,
                Title = $"{Txt.Who(a)}",
                Right = $"{c.Name} {a.Lv} 級・戰力 {Core.G.Power(a)}",
                Sub = sub,
                Bars = new List<(float, Color)> { ((float)(a.Hp / max), a.Hp < max * 0.4 ? Theme.Warn : Theme.Hp), ((float)a.Xp / Data.XpToNext(a.Lv), Theme.Xp) },
            };
        }

        string Confirm(string key, string normal, string ask) => m.Confirming == key ? ask : normal;
        System.Action Twice(string key, System.Action act) => () =>
        {
            if (m.Confirming == key)
            {
                m.Confirming = "";
                act();
            }
            else m.Confirming = key;
            panelDirty = modalDirty = true;
        };
        System.Action Do(System.Action act) => () =>
        {
            m.Confirming = "";
            act();
            m.SaveNow();
            panelDirty = modalDirty = true;
        };

        // ── 面板 ──
        List<Item> PanelItems()
        {
            switch (m.Panel)
            {
                case "build": return BuildItems();
                case "quest": return QuestItems();
                case "board": return BoardItems();
                case "guild": return GuildItems();
                case "store": return StoreItems();
                default: return LordItems();
            }
        }

        List<Item> BuildItems()
        {
            var items = new List<Item>
            {
                Item.N("選一棟建築後，在地圖上點位置（綠色可以蓋、紅色不行，白色小方塊是門口），再按「確定」。點地圖上的建築可以升級或拆除。"),
                new Item
                {
                    Kind = Item.Card, Title = "鋪路",
                    Sub = $"冒險者走在石板路上比草地快。點或拖曳格子鋪路，再點一次拆掉（每格 {Data.RoadCost} 金幣，拆路不退費）。",
                    Btns = new List<Btn> { new Btn(m.RoadMode ? "鋪路中" : "開始鋪路", () => m.StartRoads()) },
                },
            };
            foreach (var id in Data.BuildingList)
            {
                if (id == Data.Guild) continue;
                var info = Data.Buildings[id];
                var c = Data.BuildCost(id, 1);
                var why = Actions.WhyNotAfford(g, id);
                var s = World.ShapeOf(id);
                string shape = $"{s.W}×{s.H}" + (s.Cells.Count < s.W * s.H ? "（異形）" : "");
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = info.Name,
                    Right = shape,
                    Sub = $"{Txt.Clean(info.Desc(1))}\n{c.Gold} 金幣" + (c.Mats > 0 ? $"・礦石 {c.Mats}" : "") + $"・{c.Days} 天・維護 {info.Upkeep}／天" + (why != null ? $"\n<color=#ff8a80>{why}</color>" : ""),
                    Btns = new List<Btn> { new Btn("放置", () => m.StartPlacing(id), why == null) },
                });
            }
            return items;
        }

        List<Item> QuestItems()
        {
            var items = new List<Item>();
            var busy = Core.G.BusyIds(g);
            if (g.Expeditions.Count > 0)
            {
                items.Add(Item.H("出征中的隊伍"));
                foreach (var e in g.Expeditions)
                {
                    var d = Data.Dungeons[e.Dungeon];
                    float progress = e.Phase == Phase.Out || e.Phase == Phase.Back ? Mathf.Min(1, (float)(e.T / Sim.TravelSeconds(e))) : e.Phase == Phase.Fight ? (e.Floor - 1f) / d.Floors : 0;
                    var names = string.Join("、", e.Party.Select(id => Core.G.Member(g, id)).Where(x => x != null).Select(Txt.Who));
                    var lines = string.Join("\n", e.Lines.Skip(Mathf.Max(0, e.Lines.Count - 2)).Select(l => Txt.Clean(l.Replace("── ", ""))));
                    var btns = new List<Btn>();
                    int eid = e.Id;
                    if (e.Phase == Phase.Fight) btns.Add(new Btn("在主畫面觀看", () => { m.SetScene(Sim.DungeonScene(eid)); m.ClosePanel(); }));
                    if (e.Phase != Phase.Gather) btns.Add(new Btn("小視窗", () => { m.SetPip(true); m.PipExp = eid; m.PipMin = false; }));
                    else btns.Add(new Btn("取消", Do(() => Actions.CancelGather(g, eid))) { Danger = true });
                    items.Add(new Item { Kind = Item.Card, Title = d.Name, Right = PhaseText(e), Sub = names + (lines.Length > 0 ? "\n" + lines : ""), Bars = new List<(float, Color)> { (progress, Theme.Xp) }, Btns = btns });
                }
            }
            items.Add(Item.Row(new Btn($"出征時自動跳出戰鬥小視窗：{(m.PipOn ? "開" : "關")}", Do(() => m.SetPip(!m.PipOn)))));
            items.Add(Item.H("地城"));
            for (int i = 0; i < Data.Dungeons.Length; i++)
            {
                var d = Data.Dungeons[i];
                if (i > g.Cleared)
                {
                    items.Add(new Item { Kind = Item.Card, Title = "？？？", Sub = "攻破前一個地城後開放", Dim = true });
                    continue;
                }
                int di = i;
                bool done = i < g.Cleared;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = (done ? "（已攻破）" : "") + d.Name,
                    Right = $"建議 {d.Rank} 級・{d.Floors} 層",
                    Sub = $"{string.Join("、", d.Monsters)}・首領：{d.Boss}\n單程行軍 {d.Travel} 秒",
                    Selected = i == m.QuestDungeon,
                    OnClick = Do(() => m.QuestDungeon = di),
                });
            }
            m.Party.RemoveAll(id => Core.G.Member(g, id) == null || busy.Contains(id));
            items.Add(Item.H($"編隊（最多 {Actions.MaxParty} 人，已選 {m.Party.Count}）"));
            items.Add(Item.N("按下出發後，隊員會先走回公會門口集合，到齊後一起從南門出發。"));
            foreach (var a in g.Members.Where(x => !busy.Contains(x.Id)))
            {
                var card = AdvCard(a, Status(a));
                int id = a.Id;
                card.Selected = m.Party.Contains(a.Id);
                bool ko = a.Id == Core.G.LordId && g.LordOutUntil >= g.Day;
                card.Dim = ko;
                if (!ko)
                    card.OnClick = Do(() =>
                    {
                        if (m.Party.Contains(id)) m.Party.Remove(id);
                        else if (m.Party.Count < Actions.MaxParty) m.Party.Add(id);
                    });
                items.Add(card);
            }
            var why = Actions.WhyNotSend(g, m.QuestDungeon, m.Party);
            var dd = Data.Dungeons[m.QuestDungeon];
            var sel = m.Party.Select(id => Core.G.Member(g, id)).ToList();
            var hints = new List<string>();
            if (sel.Count > 0)
            {
                double avg = sel.Average(x => x.Lv);
                if (avg < dd.Rank) hints.Add($"<color=#ff8a80>平均 {avg:F1} 級，低於建議的 {dd.Rank} 級，很可能有人回不來。</color>");
                var hurt = sel.Where(x => x.Hp < Core.G.MaxHp(x) * 0.6).ToList();
                if (hurt.Count > 0) hints.Add($"<color=#ff8a80>{string.Join("、", hurt.Select(Txt.Who))}還帶著傷。</color>");
                if (!sel.Any(x => x.Cls == Data.Priest)) hints.Add("沒有牧師：倒下的人比較容易死。");
            }
            if (hints.Count > 0) items.Add(Item.N(string.Join("\n", hints)));
            items.Add(Item.Row(new Btn(why ?? $"集合出發：{dd.Name}", Do(() =>
            {
                Actions.Send(g, m.QuestDungeon, m.Party);
                m.Party.Clear();
            }), why == null) { Primary = true }));

            items.Add(Item.H("戰報"));
            if (g.Reports.Count == 0) items.Add(Item.N("還沒有隊伍回來。"));
            for (int i = 0; i < g.Reports.Count; i++)
            {
                var r = g.Reports[i];
                int ri = i;
                bool open = m.OpenReport == i;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = Txt.Clean(r.Title),
                    Right = Data.DateLabel(r.Day),
                    Sub = open ? string.Join("\n", r.Lines.Select(l => l.StartsWith("──") ? $"<color=#f0c674>{Txt.Clean(l.Substring(2))}</color>" : Txt.Clean(l))) : "點一下展開",
                    SubColor = open ? Theme.Fg : (Color?)null,
                    OnClick = Do(() => m.OpenReport = m.OpenReport == ri ? -1 : ri),
                });
            }
            if (g.Dead.Count > 0)
            {
                items.Add(Item.H("陣亡名單"));
                foreach (var d in g.Dead) items.Add(new Item { Kind = Item.Card, Title = d.Name, Right = $"{Data.Classes[d.Cls].Name} {d.Lv} 級", Sub = $"{Data.DateLabel(d.Day)}，{d.Where}", Dim = true });
            }
            return items;
        }

        string QuestProgress(Quest q)
        {
            if (q.Kind == Quests.Hunt) return $"{q.Progress}／{q.Count}";
            if (q.Kind == Quests.Collect) return $"倉庫有 {Core.G.Get(g.Items, q.Target)}／{q.Count}";
            if (q.Kind == Quests.CraftKind) return $"庫存 {Economy.StockOf(g, q.Target)}／{q.Count}";
            return "攻破即完成";
        }

        Item QuestCard(Quest q)
        {
            int left = q.Deadline - g.Day + 1;
            string reward = $"金幣 {q.Gold}・聲望 {q.Fame}" + (q.Reward.Count > 0 ? "・" + Txt.Bag(q.Reward) : "");
            var btns = new List<Btn>();
            int qid = q.Id;
            if (q.Accepted)
            {
                if (q.Kind == Quests.Collect || q.Kind == Quests.CraftKind)
                    btns.Add(new Btn("交付", Do(() => Quests.Deliver(g, qid)), Quests.WhyNotDeliver(g, q.Id) == null) { Primary = true });
                string key = "abandon:" + q.Id;
                btns.Add(new Btn(Confirm(key, "放棄", $"確定放棄？（聲望 −{Quests.FailFame}）"), Twice(key, () => { Quests.Abandon(g, qid); m.SaveNow(); })) { Danger = true });
            }
            else
            {
                var why = Quests.WhyNotAccept(g, q.Id);
                btns.Add(new Btn(why ?? "接受", Do(() => Quests.Accept(g, qid)), why == null));
            }
            return new Item
            {
                Kind = Item.Card,
                Title = Txt.Clean(Quests.Title(q)),
                Sub = $"委託人：{Quests.Client(q)}・報酬 {reward}・" + (left <= 2 ? $"<color=#ff8a80>剩 {left} 天</color>" : $"剩 {left} 天") + (q.Accepted ? $"\n進度：{QuestProgress(q)}" : ""),
                Btns = btns,
            };
        }

        List<Item> BoardItems()
        {
            var mine = g.Quests.Where(q => q.Accepted).ToList();
            var board = g.Quests.Where(q => !q.Accepted).ToList();
            var items = new List<Item> { Item.N($"接受委託後要在期限內完成；收集與製作委託要從倉庫交付，討伐與地城委託完成時自動領獎。接了沒做完會扣聲望 {Quests.FailFame}。") };
            items.Add(Item.H($"進行中（{mine.Count}／{Quests.ActiveMax}）"));
            if (mine.Count == 0) items.Add(Item.N("還沒接任何委託。"));
            items.AddRange(mine.Select(QuestCard));
            items.Add(Item.H("告示板"));
            if (board.Count == 0) items.Add(Item.N("告示板上暫時沒有新委託，過幾天再來看看。"));
            items.AddRange(board.Select(QuestCard));
            return items;
        }

        List<Item> GuildItems()
        {
            var items = new List<Item> { Item.H($"成員 {Core.G.HiredCount(g)}/{Core.G.Capacity(g)}") };
            var busy = Core.G.BusyIds(g);
            foreach (var a in g.Members)
            {
                var card = AdvCard(a, Status(a) + (a.Id == Core.G.LordId ? "" : $"・薪水 {Day.Salary(a)}／天"));
                int id = a.Id;
                card.Btns = new List<Btn> { new Btn("在地圖上找", () => m.FindUnit(id)) };
                if (a.Id != Core.G.LordId && !busy.Contains(a.Id))
                {
                    string key = "dismiss:" + a.Id;
                    card.Btns.Add(new Btn(Confirm(key, "解雇", "確定解雇？"), Twice(key, () => { Actions.Dismiss(g, id); m.SaveNow(); })) { Danger = true });
                }
                items.Add(card);
            }
            items.Add(Item.H("來訪的冒險者"));
            if (g.Visitors.Count == 0) items.Add(Item.N("目前沒有冒險者來訪。蓋酒館、提高聲望，或讓領主張貼招募。地圖上名字前有「？」的就是來訪者。"));
            items.AddRange(VisitorCards());
            return items;
        }

        IEnumerable<Item> VisitorCards(int only = -1)
        {
            foreach (var v in g.Visitors.Where(x => only < 0 || x.Id == only))
            {
                var why = Actions.WhyNotRecruit(g, v.Id);
                var card = AdvCard(v, $"{Data.Classes[v.Cls].Desc}\n待到第 {v.Until} 天" + (why != null ? $"\n<color=#ff8a80>{why}</color>" : ""));
                int vid = v.Id;
                card.Btns = new List<Btn>
                {
                    new Btn($"招募（{v.Fee} 金幣）", Do(() =>
                    {
                        Actions.Recruit(g, vid);
                        if (m.Modal == "unit") m.CloseModal();
                    }), why == null) { Primary = true },
                };
                yield return card;
            }
        }

        List<Item> StoreItems()
        {
            var items = new List<Item>
            {
                Item.N("冒險者打倒魔物會帶回素材。商店會自動用素材生產商品，冒險者只能買有庫存的東西；出征的藥水也從藥鋪庫存拿。礦石同時是蓋建築的材料，不夠時可以暫停武器店的生產。"),
                Item.H("素材"),
                new Item { Kind = Item.Card, Sub = string.Join("\n", Data.MatList.Select(k => $"{Data.Mats[k].Name}：{Core.G.Get(g.Items, k)}")), SubColor = Theme.Fg },
                Item.H("商店與庫存"),
            };
            foreach (var sh in Data.ShopList)
            {
                int lv = Core.G.LevelOf(g, sh);
                var info = Data.Buildings[sh];
                if (lv == 0)
                {
                    items.Add(new Item { Kind = Item.Card, Title = info.Name, Sub = "還沒蓋（或還在施工）。", Dim = true });
                    continue;
                }
                bool off = g.CraftOff.Contains(sh);
                g.Crafting.TryGetValue(sh, out var c);
                string status = off ? "暫停生產" : c != null ? $"正在做{Data.Recipes[c.Item].Name}（{Mathf.RoundToInt((float)(c.T / Economy.CraftTime(c.Item, lv) * 100))}%）" : Economy.NextCraft(g, sh) != null ? "準備開工" : "缺少素材或庫存已滿";
                var lines = Data.ItemList.Where(i => Data.Recipes[i].Shop == sh).Select(i =>
                {
                    var r = Data.Recipes[i];
                    return $"{r.Name}：" + (r.Lv > lv ? $"需要 {r.Lv} 級商店" : $"庫存 {Economy.StockOf(g, i)}／{Data.StockCap(i, lv)}") + $"・材料 {Txt.Bag(r.Cost)}" + (i == Data.Potion && lv > 1 ? $"（一次做 {Data.CraftYield(i, lv)} 瓶）" : "");
                });
                string shop = sh;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"{info.Name}（{lv} 級）",
                    Right = status,
                    Sub = string.Join("\n", lines),
                    Bars = c != null ? new List<(float, Color)> { ((float)(c.T / Economy.CraftTime(c.Item, lv)), Theme.Gold) } : null,
                    Btns = new List<Btn> { new Btn(off ? "恢復生產" : "暫停生產", Do(() => Economy.ToggleCraft(g, shop))) },
                });
            }
            return items;
        }

        List<Item> LordItems()
        {
            var l = Core.G.Lord(g);
            bool can = Core.G.LordAvailable(g);
            var items = new List<Item> { AdvCard(l, Status(l) + "\n" + Data.Classes[Data.Lord].Desc) };
            items.Add(Item.H("領主要做什麼？"));
            items.Add(Item.N(can ? "效果持續到你改變為止。「練劍」時你也會出城打怪。" : "領主現在無法行動。"));
            foreach (var kv in Actions.LordActions)
            {
                string a = kv.Key;
                items.Add(new Item { Kind = Item.Card, Title = kv.Value.Name, Sub = kv.Value.Desc, Selected = g.LordAction == a, Dim = !can, OnClick = can ? Do(() => Actions.SetLordAction(g, a)) : null });
            }
            items.Add(Item.H("領主的裝備"));
            items.Add(Item.N("由金庫出錢、從商店庫存拿；商店等級越高能打造越好的。"));
            var gear = new List<Btn>();
            foreach (var k in new[] { Data.Weapon, Data.Armor })
            {
                var why = Actions.WhyNotLordGear(g, k);
                int cur = l.GearOf(k);
                string kind = k;
                gear.Add(new Btn(why ?? $"打造 +{cur + 1} {(k == Data.Weapon ? "武器" : "防具")}（{Data.GearPrice(cur + 1)} 金幣）", Do(() => Actions.LordGear(g, kind)), why == null));
            }
            items.Add(new Item { Kind = Item.Buttons, Btns = gear });
            items.Add(Item.H("最近發生的事"));
            items.Add(new Item { Kind = Item.Card, Sub = string.Join("\n", g.Log.Skip(Mathf.Max(0, g.Log.Count - 20)).Reverse().Select(Txt.Clean)), SubColor = Theme.Fg });
            items.Add(Item.H("怎麼玩？"));
            items.Add(Item.N("・目標：一年（120 天）內攻破最深處的「深淵之門」，打倒深淵之主。\n" +
                             "・地圖：單指拖曳移動、雙指縮放（電腦用滑鼠拖曳與滾輪）。上方的標籤可以切換到練怪區或正在打的地城。\n" +
                             "・建設：建築有不同的大小與形狀，可以擺在城鎮裡任何空地。冒險者在石板路上走得比較快。\n" +
                             "・冒險者會自己逛酒館、旅店、商店，也會到城外的練怪區打怪，在城外倒下不會死。\n" +
                             "・出征：編好隊伍後，隊員先在公會集合，再一起出發。地城裡的陣亡是永久的；領主不會死，但會昏迷休養。\n" +
                             "・素材與生產：商店用冒險者帶回的素材生產商品，冒險者只能買有庫存的東西。\n" +
                             "・進度會自動存檔。"));
            items.Add(Item.H("其他"));
            items.Add(Item.Row(new Btn(Confirm("newGame", "重新開始一局", "確定放棄這一局、重新開始？"), Twice("newGame", () => m.NewGame())) { Danger = true }));
            return items;
        }

        // ── 對話框 ──
        List<Item> ModalItems()
        {
            switch (m.Modal)
            {
                case "building": return BuildingModal();
                case "unit": return UnitModal();
                case "event": return EventModal();
                default: return OverModal();
            }
        }

        static Btn CloseBtn(GameMain m) => new Btn("關閉", () => m.CloseModal());

        List<Item> BuildingModal()
        {
            var b = g.Buildings.FirstOrDefault(x => x.Uid == m.ModalId);
            if (b == null) return new List<Item> { Item.N("這棟建築已經不在了。"), Item.Row(CloseBtn(m)) };
            var info = Data.Buildings[b.Id];
            var why = Actions.WhyNotUpgrade(g, b.Uid);
            bool hasNext = b.Lv < Data.MaxBuildingLevel;
            var items = new List<Item>
            {
                Item.H($"{info.Name}（{b.Lv} 級）"),
                Item.N((b.Building > 0 ? $"施工中，還要 {b.Building} 天。" : "") + Txt.Clean(info.Desc(b.Building > 0 && b.Lv > 1 ? b.Lv - 1 : b.Lv)) + $"\n維護費 {info.Upkeep * b.Lv}／天", Theme.Fg),
            };
            if (b.Id == Data.Weapon || b.Id == Data.Armor || b.Id == Data.Apothecary)
                items.Add(Item.N(string.Join("・", Data.ItemList.Where(i => Data.Recipes[i].Shop == b.Id).Select(i => $"{Data.Recipes[i].Name} 庫存 {Economy.StockOf(g, i)}")) + "\n生產與庫存詳見「倉庫」。"));
            if (hasNext)
            {
                var next = Data.BuildCost(b.Id, b.Lv + 1);
                items.Add(Item.N($"升到 {b.Lv + 1} 級：{Txt.Clean(info.Desc(b.Lv + 1))}\n{next.Gold} 金幣" + (next.Mats > 0 ? $"・礦石 {next.Mats}" : "") + $"・{next.Days} 天" + (why != null ? $"\n<color=#ff8a80>{why}</color>" : "")));
            }
            else items.Add(Item.N("已經是最高等級。"));
            var btns = new List<Btn>();
            int uid = b.Uid;
            if (hasNext) btns.Add(new Btn("升級", Do(() => Actions.Upgrade(g, uid)), why == null) { Primary = true });
            if (Actions.WhyNotDemolish(g, b.Uid) == null)
            {
                string key = "demolish:" + b.Uid;
                btns.Add(new Btn(Confirm(key, "拆除", "確定拆除？（不退費）"), Twice(key, () =>
                {
                    Actions.Demolish(g, uid);
                    m.SaveNow();
                    m.CloseModal();
                })) { Danger = true });
            }
            btns.Add(CloseBtn(m));
            items.Add(new Item { Kind = Item.Buttons, Btns = btns });
            return items;
        }

        List<Item> UnitModal()
        {
            var v = g.Visitors.FirstOrDefault(x => x.Id == m.ModalId);
            if (v != null)
            {
                var list = new List<Item> { Item.H("想加入公會的冒險者") };
                list.AddRange(VisitorCards(v.Id));
                list.Add(Item.Row(CloseBtn(m)));
                return list;
            }
            var a = Core.G.Member(g, m.ModalId);
            if (a == null) return new List<Item> { Item.N("這個人已經不在了。"), Item.Row(CloseBtn(m)) };
            var items = new List<Item> { Item.H(Txt.Who(a)), AdvCard(a, Status(a)), Item.N(Data.Classes[a.Cls].Desc) };
            var btns = new List<Btn>();
            int id = a.Id;
            if (!Core.G.BusyIds(g).Contains(a.Id))
                btns.Add(new Btn("編入出征隊伍", () =>
                {
                    if (!m.Party.Contains(id) && m.Party.Count < Actions.MaxParty) m.Party.Add(id);
                    m.CloseModal();
                    m.OpenPanel("quest");
                }));
            btns.Add(CloseBtn(m));
            items.Add(new Item { Kind = Item.Buttons, Btns = btns });
            return items;
        }

        List<Item> EventModal()
        {
            if (m.EventResultTitle != null)
                return new List<Item>
                {
                    Item.H(Txt.Clean(m.EventResultTitle)),
                    Item.N(m.EventResultText, Theme.Fg),
                    Item.Row(new Btn("繼續", () =>
                    {
                        m.EventResultTitle = m.EventResultText = null;
                        m.Modal = null;
                        ModalChanged();
                    }) { Primary = true }),
                };
            if (g.Event == null)
            {
                m.Modal = null;
                return new List<Item>();
            }
            var def = Events.Defs[g.Event.Id];
            var items = new List<Item>
            {
                Item.H(Txt.Clean(def.Title)),
                Item.N(def.Text(g, g.Event), Theme.Fg),
                Item.N($"金幣 {g.Gold}・" + (g.Items.Any(kv => kv.Value > 0) ? Txt.Bag(g.Items) : "倉庫是空的")),
            };
            for (int i = 0; i < def.Choices.Length; i++)
            {
                int ci = i;
                var why = Events.WhyNotChoose(g, i);
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = Txt.Clean(def.Choices[i].Label),
                    Sub = why,
                    SubColor = Theme.Warn,
                    Dim = why != null,
                    OnClick = why != null ? null : (System.Action)(() =>
                    {
                        string title = def.Title;
                        var text = Events.Choose(g, ci);
                        if (text != null)
                        {
                            m.EventResultTitle = title;
                            m.EventResultText = text;
                        }
                        m.SaveNow();
                        ModalChanged();
                    }),
                });
            }
            return items;
        }

        List<Item> OverModal()
        {
            if (g.Over == null) return new List<Item> { Item.Row(CloseBtn(m)) };
            var l = Core.G.Lord(g);
            return new List<Item>
            {
                Item.H(g.Over.Won ? "邊境迎來和平" : "一年過去了"),
                Item.N(g.Over.Won ? $"你在第 {g.Over.Day} 天打倒了深淵之主。" : $"你攻破了 {g.Cleared}／{Data.Dungeons.Length} 個地城。深淵之門依舊敞開……", Theme.Fg),
                new Item
                {
                    Kind = Item.Card,
                    Sub = $"領主 {l.Lv} 級・聲望 {g.Fame}・金幣 {g.Gold}\n出征 {g.Stats.Expeditions} 次・擊倒魔物 {g.Stats.Kills}・累計收入 {g.Stats.Income}\n公會成員 {Core.G.HiredCount(g)} 人・陣亡 {g.Dead.Count} 人",
                    SubColor = Theme.Fg,
                },
                Item.Row(new Btn("留下來看看", () => { m.OverSeen = true; m.Modal = null; ModalChanged(); }), new Btn("開始新的一局", () => m.NewGame()) { Primary = true }),
            };
        }
    }
}
