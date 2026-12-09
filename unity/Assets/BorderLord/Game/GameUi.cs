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
        readonly Text hudDate, hudGold, hudOre, hudFame, hudTrust, ticker, banner, dungeonBanner;
        readonly GameObject goalBox, raidBox;
        RectTransform speedRt;
        // 教學提示
        GameObject hintBox;
        RectTransform hintFrame, hintBubble;
        Text hintText;
        string hintId;
        readonly Text goalText, raidText;
        // 劇情對話框
        readonly GameObject storyBox, storyPortraitBox, storyNameBox;
        readonly RectTransform storyPortraitRt, storyNameRt;
        readonly Image storyPortrait;
        readonly Text storyName, storyText, storyHint;
        readonly GameObject storyChoices;
        readonly GameObject adBox;
        readonly Text adText;
        readonly List<Button> storyChoiceBtns = new List<Button>();
        string storyScene;
        int storyIdx;
        float storyChars;
        readonly Image hudSky;
        readonly GameObject paused;
        readonly RectTransform hudClock;
        readonly Button[] speedBtns = new Button[4];
        int speedShown = -1;
        readonly RectTransform chipRow;
        string chipSig;
        readonly GameObject bannerBox;
        readonly Button bannerOk, bannerCancel;
        readonly GameObject panelBox, modalBox;
        readonly RectTransform panelRt, sheetRt;
        readonly CanvasGroup panelGroup, modalGroup;
        Vector2 panelBase, sheetBase;
        // 版面：直式（手機）或橫式（電腦的寬視窗）
        readonly CanvasScaler scaler;
        RectTransform storyBoxRt;
        bool? layoutLand;
        bool Land => layoutLand == true;
        float panelAnim = 1, modalAnim = 1;
        bool panelWasOpen, modalWasOpen;
        readonly Text panelTitle;
        readonly RectTransform tabRow;
        string tabSig;
        readonly ListView panelList, modalList;
        readonly Dictionary<string, Text> navLabels = new Dictionary<string, Text>();
        readonly Dictionary<string, GameObject> navGlows = new Dictionary<string, GameObject>();
        readonly Dictionary<string, RectTransform> navIcons = new Dictionary<string, RectTransform>();
        readonly Dictionary<string, GameObject> navBadgeBox = new Dictionary<string, GameObject>();
        readonly Dictionary<string, Text> navBadges = new Dictionary<string, Text>();
        readonly GameObject pipBox, pipRawGo;
        readonly Text pipTitle, pipTravel;
        readonly Image pipMinIcon;
        float refreshT;
        bool panelDirty = true, modalDirty = true;

        static readonly (string id, string name)[] Nav = { ("build", "建設"), ("quest", "地城"), ("board", "委託"), ("guild", "公會"), ("store", "倉庫"), ("master", "公會長") };
        static readonly Dictionary<string, string> PanelTitles = new Dictionary<string, string>
        {
            ["build"] = "建設", ["quest"] = "地城、遠征與偵察", ["board"] = "委託與招標", ["guild"] = "公會與櫃台", ["store"] = "倉庫與生產", ["master"] = "公會長",
        };
        const float NavH = 150;

        /// <summary>貼齊父物件上緣：左右邊距、距離上緣、高度</summary>
        static RectTransform Top(RectTransform rt, float left, float top, float right, float height)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        static Text StatLabel(Transform parent, string icon)
        {
            var cell = UiKit.Node("stat", parent);
            UiKit.HLayout(cell, 0, 8).childAlignment = TextAnchor.MiddleLeft;
            UiKit.Icon(cell.transform, icon, 36);
            var t = UiKit.Label(cell.transform, "", 30, Theme.Light);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Shade(t);
            UiKit.Layout(t.gameObject, prefW: 82);
            return t;
        }

        readonly GameObject canvasRoot, photoRoot, photoBar;
        /// <summary>王國大地圖（第五階段 5d）</summary>
        MapView mapView;
        MapView Map => mapView ?? (mapView = new MapView(safe, () => g, town =>
        {
            draftTown = town;
            draftOrder.Clear();
            m.OpenPanel("guild");
            m.Tabs["guild"] = "商會";
            panelDirty = true;
        }));

        public GameUi(GameMain main)
        {
            m = main;
            var canvasGo = new GameObject("UI");
            canvasRoot = canvasGo;
            Object.DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            safe = UiKit.Rt(UiKit.Node("safe", canvasGo.transform));
            UiKit.Anchor(safe, 0, 0, 1, 1);

            // 拍照模式：整個介面隱藏，只留下面一排小按鈕（截圖時也會藏起來）
            photoRoot = new GameObject("PhotoUI");
            Object.DontDestroyOnLoad(photoRoot);
            var pc = photoRoot.AddComponent<Canvas>();
            pc.renderMode = RenderMode.ScreenSpaceOverlay;
            pc.sortingOrder = 50;
            var ps = photoRoot.AddComponent<CanvasScaler>();
            ps.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2(1080, 1920);
            ps.matchWidthOrHeight = 0.5f;
            photoRoot.AddComponent<GraphicRaycaster>();
            var pb = UiKit.Frame(photoRoot.transform, UiKit.WoodSprite, "photobar");
            photoBar = pb.gameObject;
            UiKit.Anchor(pb.rectTransform, 0.5f, 0, 0.5f, 0, -260, 40, 260, 160);
            var pbl = UiKit.HLayout(photoBar, 14, 16);
            pbl.childForceExpandWidth = true;
            pbl.childControlWidth = true;
            pbl.childControlHeight = true;
            UiKit.StyledButton(photoBar.transform, "拍照", () => m.TakeShot(), 34, UiArt.ButtonStyle.Gold);
            UiKit.StyledButton(photoBar.transform, "結束拍照", () => m.SetPhotoMode(false), 34, UiArt.ButtonStyle.Wood);
            photoRoot.SetActive(false);

            // 地圖上的文字（最底層，不擋點擊）
            labelLayer = UiKit.Rt(UiKit.Node("labels", safe));
            UiKit.Anchor(labelLayer, 0, 0, 1, 1);

            // 左上：日期、資源、一天的進度（木框）
            var hud = UiKit.Frame(safe, UiKit.WoodSprite, "hud");
            UiKit.Anchor(hud.rectTransform, 0, 1, 0, 1);
            hud.rectTransform.pivot = new Vector2(0, 1);
            hud.rectTransform.anchoredPosition = new Vector2(14, -14);
            hud.rectTransform.sizeDelta = new Vector2(612, 182);
            hud.raycastTarget = false;
            var row1 = UiKit.Node("date", hud.transform);
            Top(UiKit.Rt(row1), 26, 18, 22, 52);
            UiKit.HLayout(row1, 0, 10).childAlignment = TextAnchor.MiddleLeft;
            hudSky = UiKit.Icon(row1.transform, "sun", 44);
            hudDate = UiKit.Label(row1.transform, "", 32, Theme.Light);
            hudDate.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Shade(hudDate);
            UiKit.Layout(hudDate.gameObject, flexW: 1);
            var row2 = UiKit.Node("res", hud.transform);
            Top(UiKit.Rt(row2), 26, 74, 22, 50);
            var r2 = UiKit.HLayout(row2, 0, 12);
            r2.childAlignment = TextAnchor.MiddleLeft;
            hudGold = StatLabel(row2.transform, "gold");
            hudOre = StatLabel(row2.transform, "ore");
            hudFame = StatLabel(row2.transform, "fame");
            hudTrust = StatLabel(row2.transform, "trust");
            var clock = UiKit.Node("clock", hud.transform);
            Top(UiKit.Rt(clock), 28, 134, 28, 14);
            UiKit.VLayout(clock);
            hudClock = UiKit.Bar(clock.transform, 0, Theme.GoldLight, 14);

            // 右上：速度
            var speed = UiKit.Frame(safe, UiKit.WoodSprite, "speed");
            UiKit.Anchor(speed.rectTransform, 1, 1, 1, 1);
            speed.rectTransform.pivot = new Vector2(1, 1);
            speed.rectTransform.anchoredPosition = new Vector2(-14, -14);
            speed.rectTransform.sizeDelta = new Vector2(410, 124);
            speedRt = speed.rectTransform;
            var sh = UiKit.HLayout(speed.gameObject, 0, 6);
            sh.padding = new RectOffset(20, 20, 18, 24);
            sh.childForceExpandWidth = true;
            int[] speeds = { 0, 1, 2, 4 };
            for (int i = 0; i < 4; i++)
            {
                int s = speeds[i];
                speedBtns[i] = s == 0
                    ? UiKit.IconButton(speed.transform, "pause", () => m.Speed = 0, UiArt.ButtonStyle.Dark, 40)
                    : UiKit.StyledButton(speed.transform, s + "×", () => m.Speed = s, 32, UiArt.ButtonStyle.Dark);
            }

            // 場景標籤（可左右捲）
            var chips = UiKit.Node("scenes", safe);
            var chipsRt = UiKit.Rt(chips);
            UiKit.Anchor(chipsRt, 0, 1, 1, 1);
            chipsRt.pivot = new Vector2(0, 1);
            chipsRt.anchoredPosition = new Vector2(14, -204);
            chipsRt.sizeDelta = new Vector2(-28, 92);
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
            UiKit.HLayout(cr, 0, 10);
            cr.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            chipScroll.viewport = UiKit.Rt(chipView);
            chipScroll.content = chipRow;

            // 章節目標（點了打開公會長面板）
            var goal = UiKit.Frame(safe, UiKit.PlankSprite, "goal");
            goalBox = goal.gameObject;
            UiKit.Anchor(goal.rectTransform, 0, 1, 0, 1);
            goal.rectTransform.pivot = new Vector2(0, 1);
            goal.rectTransform.anchoredPosition = new Vector2(14, -300);
            goal.rectTransform.sizeDelta = new Vector2(820, 70);
            var gb = goalBox.AddComponent<Button>();
            gb.transition = Selectable.Transition.None;
            gb.onClick.AddListener(() =>
            {
                m.Tabs["master"] = "目標";
                m.OpenPanel("master");
            });
            goalBox.AddComponent<PressFx>().Pressed = 0.97f;
            var gIcon = UiKit.Icon(goal.transform, "board", 40);
            gIcon.rectTransform.anchorMin = gIcon.rectTransform.anchorMax = new Vector2(0, 0.5f);
            gIcon.rectTransform.anchoredPosition = new Vector2(38, 3);
            goalText = UiKit.Label(goal.transform, "", 26, Theme.Light);
            goalText.horizontalOverflow = HorizontalWrapMode.Overflow;
            UiKit.Shade(goalText);
            UiKit.Anchor(goalText.rectTransform, 0, 0, 1, 1, 70, 8, 20, 4);

            // 突襲的提示
            var rb = UiKit.Frame(safe, UiKit.ButtonSprite(UiArt.ButtonStyle.Red), "raid");
            raidBox = rb.gameObject;
            rb.raycastTarget = false;
            UiKit.Anchor(rb.rectTransform, 0, 1, 0, 1);
            rb.rectTransform.pivot = new Vector2(0, 1);
            rb.rectTransform.anchoredPosition = new Vector2(14, -380);
            rb.rectTransform.sizeDelta = new Vector2(820, 72);
            raidText = UiKit.Label(rb.transform, "", 26, Theme.Light, TextAnchor.MiddleCenter);
            UiKit.Shade(raidText);
            UiKit.Anchor(raidText.rectTransform, 0, 0, 1, 1, 16, 10, 16, 2);
            raidBox.SetActive(false);

            // 擺放／鋪路的提示列
            var bb = UiKit.Frame(safe, UiKit.WoodSprite, "banner");
            bannerBox = bb.gameObject;
            UiKit.Anchor(bb.rectTransform, 0.5f, 1, 0.5f, 1);
            bb.rectTransform.pivot = new Vector2(0.5f, 1);
            bb.rectTransform.anchoredPosition = new Vector2(0, -306);
            bb.rectTransform.sizeDelta = new Vector2(1010, 236);
            banner = UiKit.Label(bb.transform, "", 31, Theme.Light, TextAnchor.MiddleCenter);
            UiKit.Shade(banner);
            UiKit.Anchor(banner.rectTransform, 0, 0.47f, 1, 1, 30, 0, 30, 16);
            var bbRow = UiKit.Node("row", bb.transform);
            UiKit.Anchor(UiKit.Rt(bbRow), 0, 0, 1, 0.47f, 36, 24, 36, 2);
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

            var pz = UiKit.Frame(safe, UiKit.PlankSprite, "paused");
            paused = pz.gameObject;
            pz.raycastTarget = false;
            UiKit.Anchor(pz.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f).sizeDelta = new Vector2(300, 100);
            var pzText = UiKit.Label(pz.transform, "暫停中", 40, Theme.GoldLight, TextAnchor.MiddleCenter);
            UiKit.Shade(pzText);
            UiKit.Anchor(pzText.rectTransform, 0, 0, 1, 1, 0, 6, 0, 0);

            dungeonBanner = UiKit.Label(safe, "", 54, Theme.GoldLight, TextAnchor.MiddleCenter, true);
            dungeonBanner.fontStyle = FontStyle.Bold;
            UiKit.Anchor(dungeonBanner.rectTransform, 0, 0.72f, 1, 0.72f).sizeDelta = new Vector2(0, 100);

            // 左下：最近的訊息
            ticker = UiKit.Label(safe, "", 28, Theme.Light, TextAnchor.LowerLeft, true);
            UiKit.Anchor(ticker.rectTransform, 0, 0, 0.54f, 0, 24, 0, 0, 0);
            ticker.rectTransform.pivot = new Vector2(0, 0);
            ticker.rectTransform.anchoredPosition = new Vector2(24, NavH + 24);
            ticker.rectTransform.sizeDelta = new Vector2(-24, 200);

            // 右下：戰鬥小視窗
            var pip = UiKit.Frame(safe, UiKit.WoodSprite, "pip");
            pipBox = pip.gameObject;
            UiKit.Anchor(pip.rectTransform, 1, 0, 1, 0);
            pip.rectTransform.pivot = new Vector2(1, 0);
            pip.rectTransform.anchoredPosition = new Vector2(-14, NavH + 16);
            pip.rectTransform.sizeDelta = new Vector2(500, 400);
            var pipHead = UiKit.Node("head", pip.transform);
            Top(UiKit.Rt(pipHead), 20, 16, 20, 66);
            UiKit.HLayout(pipHead, 0, 6);
            pipTitle = UiKit.Label(pipHead.transform, "", 25, Theme.Light);
            UiKit.Shade(pipTitle);
            UiKit.Layout(pipTitle.gameObject, flexW: 1);
            UiKit.Layout(UiKit.IconButton(pipHead.transform, "left", () => CyclePip(-1), UiArt.ButtonStyle.Wood, 30).gameObject, prefW: 64);
            UiKit.Layout(UiKit.IconButton(pipHead.transform, "right", () => CyclePip(1), UiArt.ButtonStyle.Wood, 30).gameObject, prefW: 64);
            var minBtn = UiKit.IconButton(pipHead.transform, "minus", () => m.PipMin = !m.PipMin, UiArt.ButtonStyle.Wood, 30);
            pipMinIcon = minBtn.transform.Find("icon").GetComponent<Image>();
            UiKit.Layout(minBtn.gameObject, prefW: 64);
            UiKit.Layout(UiKit.IconButton(pipHead.transform, "close", () => m.SetPip(false), UiArt.ButtonStyle.Red, 30).gameObject, prefW: 64);
            pipRawGo = UiKit.Box(pip.transform, new Color32(31, 18, 10, 255), "view").gameObject;
            UiKit.Anchor(UiKit.Rt(pipRawGo), 0, 0, 1, 1, 18, 24, 18, 90);
            var rawGo = UiKit.Node("raw", pipRawGo.transform);
            UiKit.Anchor(UiKit.Rt(rawGo), 0, 0, 1, 1, 4, 4, 4, 4);
            var raw = rawGo.AddComponent<RawImage>();
            raw.texture = m.PipTex;
            pipRawGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                var e = m.PipTarget();
                if (e != null && e.Phase == Phase.Fight) m.SetScene(Sim.DungeonScene(e));
            });
            pipTravel = UiKit.Label(pip.transform, "", 30, Theme.Light, TextAnchor.MiddleCenter);
            UiKit.Shade(pipTravel);
            UiKit.Anchor(pipTravel.rectTransform, 0, 0, 1, 1, 24, 28, 24, 90);

            // 面板（羊皮紙，從下方滑出；標題是一塊凸出上緣的木牌）
            var panel = UiKit.Frame(safe, UiKit.BoardSprite, "panel");
            panelBox = panel.gameObject;
            panelRt = panel.rectTransform;
            panelGroup = panelBox.AddComponent<CanvasGroup>();
            UiKit.Anchor(panelRt, 0, 0, 1, 0.6f, 4, NavH - 24, 4, 0);
            panelBase = panelRt.anchoredPosition;
            panelList = new ListView(panel.transform);
            UiKit.Anchor(panelList.Root, 0, 0, 1, 1, 22, 30, 22, 72);
            tabRow = UiKit.Rt(UiKit.Node("tabs", panel.transform));
            Top(tabRow, 40, 82, 40, 82);
            var tr = UiKit.HLayout(tabRow.gameObject, 0, 10);
            tr.childForceExpandWidth = true;
            var head = UiKit.Frame(panel.transform, UiKit.WoodSprite, "head");
            Top(head.rectTransform, 70, -34, 70, 110);
            var hh = UiKit.HLayout(head.gameObject, 0, 10);
            hh.padding = new RectOffset(36, 22, 18, 24);
            hh.childAlignment = TextAnchor.MiddleLeft;
            panelTitle = UiKit.Label(head.transform, "", 42, Theme.GoldLight);
            panelTitle.fontStyle = FontStyle.Bold;
            UiKit.Shade(panelTitle, 0.85f);
            UiKit.Layout(panelTitle.gameObject, flexW: 1);
            UiKit.Layout(UiKit.IconButton(head.transform, "close", () => m.ClosePanel(), UiArt.ButtonStyle.Red, 36).gameObject, prefW: 80);

            // 底部導覽（木框，下緣與兩側超出畫面）
            var nav = UiKit.Frame(safe, UiKit.WoodSprite, "nav");
            UiKit.Anchor(nav.rectTransform, 0, 0, 1, 0, -14, -34, -14, -(NavH + 0));
            var navRow = UiKit.Node("row", nav.transform);
            UiKit.Anchor(UiKit.Rt(navRow), 0, 0, 1, 1, 30, 34, 30, 10);
            var nh = UiKit.HLayout(navRow, 0, 0);
            nh.childForceExpandWidth = true;
            foreach (var (id, name) in Nav)
            {
                string pid = id;
                var cell = UiKit.Box(navRow.transform, new Color(0, 0, 0, 0), "nav " + id);
                var b = cell.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => AudioKit.Sfx("click"));
                b.onClick.AddListener(() => m.TogglePanel(pid));
                cell.gameObject.AddComponent<PressFx>().Pressed = 0.9f;
                var glow = UiKit.Box(cell.transform, Color.white, "glow");
                glow.sprite = UiKit.GlowSprite;
                glow.raycastTarget = false;
                UiKit.Anchor(glow.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f).sizeDelta = new Vector2(190, 130);
                navGlows[id] = glow.gameObject;
                var icon = UiKit.Icon(cell.transform, id, 60);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 1);
                icon.rectTransform.pivot = new Vector2(0.5f, 1);
                icon.rectTransform.anchoredPosition = new Vector2(0, -6);
                navIcons[id] = icon.rectTransform;
                var label = UiKit.Label(cell.transform, name, 30, Theme.LightMuted, TextAnchor.LowerCenter);
                UiKit.Shade(label);
                UiKit.Anchor(label.rectTransform, 0, 0, 1, 0, 0, 2, 0, 0).sizeDelta = new Vector2(0, 40);
                label.rectTransform.pivot = new Vector2(0.5f, 0);
                label.rectTransform.anchoredPosition = new Vector2(0, 2);
                navLabels[id] = label;
                var badge = UiKit.Box(cell.transform, Color.white, "badge");
                badge.sprite = UiKit.BadgeSprite;
                badge.raycastTarget = false;
                badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(0.5f, 1);
                badge.rectTransform.anchoredPosition = new Vector2(38, -14);
                badge.rectTransform.sizeDelta = new Vector2(44, 44);
                var bt = UiKit.Label(badge.transform, "", 24, Color.white, TextAnchor.MiddleCenter);
                bt.fontStyle = FontStyle.Bold;
                bt.horizontalOverflow = HorizontalWrapMode.Overflow;
                UiKit.Anchor(bt.rectTransform, 0, 0, 1, 1, 0, 2, 0, 0);
                navBadgeBox[id] = badge.gameObject;
                navBadges[id] = bt;
            }

            // 對話框（最上層）
            var modal = UiKit.Box(safe, Theme.Dim, "modal");
            modalBox = modal.gameObject;
            modalGroup = modalBox.AddComponent<CanvasGroup>();
            UiKit.Anchor(modal.rectTransform, 0, 0, 1, 1);
            var mb = modal.gameObject.AddComponent<Button>();
            mb.transition = Selectable.Transition.None;
            mb.onClick.AddListener(() => m.CloseModal());
            var sheet = UiKit.Frame(modal.transform, UiKit.BoardSprite, "sheet");
            sheetRt = sheet.rectTransform;
            UiKit.Anchor(sheetRt, 0, 0, 1, 0.72f, 4, -14, 4, 0);
            sheetBase = sheetRt.anchoredPosition;
            var sb = sheet.gameObject.AddComponent<Button>(); // 點在框內不要關掉
            sb.transition = Selectable.Transition.None;
            modalList = new ListView(sheet.transform);
            UiKit.Anchor(modalList.Root, 0, 0, 1, 1, 22, 40, 22, 30);

            BuildHints();

            // 劇情對話框（最上層）：點任何地方繼續
            var st = UiKit.Box(safe, new Color(0.05f, 0.03f, 0.01f, 0.35f), "story");
            storyBox = st.gameObject;
            UiKit.Anchor(st.rectTransform, 0, 0, 1, 1);
            var stb = storyBox.AddComponent<Button>();
            stb.transition = Selectable.Transition.None;
            stb.onClick.AddListener(() => AudioKit.Sfx("story_next"));
            stb.onClick.AddListener(StoryTap);
            var box = UiKit.Frame(st.transform, UiKit.BoardSprite, "box");
            storyBoxRt = box.rectTransform;
            box.raycastTarget = false;
            UiKit.Anchor(box.rectTransform, 0, 0, 1, 0, 8, 30, 8, -(NavH + 300));
            storyText = UiKit.Label(box.transform, "", 34, Theme.Fg, TextAnchor.UpperLeft);
            UiKit.Anchor(storyText.rectTransform, 0, 0, 1, 1, 48, 100, 48, 64);
            storyHint = UiKit.Label(box.transform, "點一下繼續 ▼", 24, Theme.Muted, TextAnchor.LowerRight);
            UiKit.Anchor(storyHint.rectTransform, 0, 0, 1, 0, 0, 38, 48, 0).sizeDelta = new Vector2(-48, 40);
            var skip = UiKit.StyledButton(box.transform, "跳過", () =>
            {
                if (g.Story.Showing != null) m.FinishStory();
            }, 26, UiArt.ButtonStyle.Dark);
            var skRt = skip.GetComponent<RectTransform>();
            skRt.anchorMin = skRt.anchorMax = new Vector2(0, 0);
            skRt.pivot = new Vector2(0, 0);
            skRt.anchoredPosition = new Vector2(40, 26);
            skRt.sizeDelta = new Vector2(120, 64);
            // 頭像與名牌（貼在對話框上緣）
            var pf = UiKit.Frame(st.transform, UiKit.WoodSprite, "portrait");
            pf.raycastTarget = false;
            storyPortraitBox = pf.gameObject;
            storyPortraitRt = pf.rectTransform;
            storyPortraitRt.anchorMin = storyPortraitRt.anchorMax = new Vector2(0, 0);
            storyPortraitRt.pivot = new Vector2(0, 0);
            storyPortraitRt.sizeDelta = new Vector2(220, 240);
            var pin = UiKit.Box(pf.transform, new Color32(246, 233, 201, 255), "bg");
            pin.raycastTarget = false;
            UiKit.Anchor(pin.rectTransform, 0, 0, 1, 1, 14, 18, 14, 14);
            storyPortrait = UiKit.Box(pin.transform, Color.white, "face");
            storyPortrait.raycastTarget = false;
            storyPortrait.preserveAspect = true;
            UiKit.Anchor(storyPortrait.rectTransform, 0, 0, 1, 1, 6, 0, 6, 6);
            var np = UiKit.Frame(st.transform, UiKit.PlankSprite, "name");
            np.raycastTarget = false;
            storyNameBox = np.gameObject;
            storyNameRt = np.rectTransform;
            storyNameRt.anchorMin = storyNameRt.anchorMax = new Vector2(0, 0);
            storyNameRt.pivot = new Vector2(0, 0);
            storyNameRt.sizeDelta = new Vector2(300, 70);
            storyName = UiKit.Label(np.transform, "", 30, Theme.GoldLight, TextAnchor.MiddleCenter);
            storyName.fontStyle = FontStyle.Bold;
            UiKit.Shade(storyName);
            UiKit.Anchor(storyName.rectTransform, 0, 0, 1, 1, 10, 8, 10, 2);
            // 劇情的選擇（最多 3 個，出現在對話框上方）
            var ch = UiKit.Node("choices", st.transform);
            storyChoices = ch;
            var chRt = UiKit.Rt(ch);
            chRt.anchorMin = new Vector2(0, 0);
            chRt.anchorMax = new Vector2(1, 0);
            chRt.pivot = new Vector2(0.5f, 0);
            chRt.offsetMin = new Vector2(60, NavH + 300 + 60);
            chRt.offsetMax = new Vector2(-60, NavH + 300 + 60 + 3 * 110);
            var cv = UiKit.VLayout(ch, 0, 14);
            cv.childAlignment = TextAnchor.LowerCenter;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var b = UiKit.Button(ch.transform, "", () => m.FinishStory(idx), 30, true);
                UiKit.Layout(b.gameObject, 96);
                storyChoiceBtns.Add(b);
            }
            storyChoices.SetActive(false);
            storyBox.SetActive(false);

            // 測試用的廣告畫面（最上層，擋住所有點擊）
            var ad = UiKit.Box(safe, new Color(0.05f, 0.04f, 0.03f, 0.92f), "ad");
            adBox = ad.gameObject;
            UiKit.Anchor(ad.rectTransform, 0, 0, 1, 1);
            adText = UiKit.Label(ad.transform, "", 40, Theme.Light, TextAnchor.MiddleCenter);
            UiKit.Shade(adText);
            UiKit.Anchor(adText.rectTransform, 0.1f, 0.3f, 0.9f, 0.7f);
            adBox.SetActive(false);
        }

        // ── 教學提示：醒目框圈出要按的地方，旁邊一個說明泡泡；每個提示只出現一次 ──
        sealed class Hint
        {
            public string Id, Text;
            public System.Func<bool> When;
            public System.Func<RectTransform> Target;
        }

        List<Hint> hints;

        RectTransform NavCell(string id) => (RectTransform)navIcons[id].parent;

        void BuildHints()
        {
            hintBox = UiKit.Node("hint", safe);
            UiKit.Anchor(UiKit.Rt(hintBox), 0, 0, 1, 1);
            var frame = UiKit.Frame(hintBox.transform, UiKit.HighlightSprite, "frame");
            frame.raycastTarget = false;
            hintFrame = frame.rectTransform;
            hintFrame.anchorMin = hintFrame.anchorMax = new Vector2(0.5f, 0.5f);
            var bubble = UiKit.Frame(hintBox.transform, UiKit.PlankSprite, "bubble");
            hintBubble = bubble.rectTransform;
            hintBubble.anchorMin = hintBubble.anchorMax = new Vector2(0.5f, 0.5f);
            hintBubble.sizeDelta = new Vector2(680, 170);
            hintText = UiKit.Label(bubble.transform, "", 28, Theme.Light, TextAnchor.UpperLeft);
            UiKit.Shade(hintText);
            UiKit.Anchor(hintText.rectTransform, 0, 0, 1, 1, 28, 70, 28, 20);
            var ok = UiKit.StyledButton(bubble.transform, "知道了", () =>
            {
                if (hintId != null) g.Story.Flags.Add("tip:" + hintId);
                hintId = null;
            }, 26, UiArt.ButtonStyle.Gold);
            var okRt = ok.GetComponent<RectTransform>();
            okRt.anchorMin = okRt.anchorMax = new Vector2(1, 0);
            okRt.pivot = new Vector2(1, 0);
            okRt.anchoredPosition = new Vector2(-20, 16);
            okRt.sizeDelta = new Vector2(150, 62);
            hintBox.SetActive(false);

            bool Seen(string scene) => g.Story.Seen.Contains(scene);
            var lordQ = (System.Func<Quest>)(() => g.Quests.FirstOrDefault(q => q.From == Quests.LordClient));
            hints = new List<Hint>
            {
                new Hint { Id = "build", Text = "點「建設」，向領主申請土地，蓋第一間自己的店（例如酒館）。", Target = () => NavCell("build"),
                    When = () => Seen("arrive") && g.Applications.Count == 0 && !g.Buildings.Any(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild) && m.Panel != "build" && m.PlacingId == null },
                new Hint { Id = "place", Text = "在地圖上點想蓋的位置：綠色可以蓋、紅色不行。選好之後按「送出申請」。", Target = () => (RectTransform)bannerBox.transform,
                    When = () => m.PlacingId != null && bannerBox.activeSelf },
                new Hint { Id = "speed", Text = "時間可以加速（1×、2×、4×），也可以暫停慢慢安排。電腦可以按空白鍵暫停。", Target = () => speedRt,
                    When = () => Seen("first_apply") && m.Panel == null },
                new Hint { Id = "board", Text = "點「委託」，受理領主的委託，交給櫃台招標。", Target = () => NavCell("board"),
                    When = () => Seen("kai") && lordQ() != null && !lordQ().Accepted && m.Panel != "board" },
                new Hint { Id = "award", Text = "冒險團隊已經投標了！打開「委託」，把委託交給一支團隊（也可以等它自動決標）。", Target = () => NavCell("board"),
                    When = () => g.Quests.Any(q => q.Status == Quests.Bidding && q.Bids.Count > 0) && m.Panel != "board" },
                new Hint { Id = "worker", Text = "櫃台只有你一個人，處理得很慢。到「公會」雇用工人。", Target = () => NavCell("guild"),
                    When = () => Features.On(g, Features.Workers) && g.Workers.Count == 0 && g.Day >= 2 && m.Panel != "guild" },
                new Hint { Id = "scout", Text = "到「地城」雇用偵察兵，派他們出城探查，才找得到新的地城。", Target = () => NavCell("quest"),
                    When = () => Features.On(g, Features.Scouts) && g.Scouts.Count == 0 && m.Panel != "quest" },
                new Hint { Id = "soldier", Text = "公會長的遠征只能帶公會兵。到「地城」招募公會兵。", Target = () => NavCell("quest"),
                    When = () => Features.On(g, Features.Soldiers) && !g.Members.Any(x => x.Soldier) && m.Panel != "quest" },
                new Hint { Id = "talk", Text = "市集用地要三方談判了！打開「建設」調整出價，或試試私下行動。", Target = () => NavCell("build"),
                    When = () => g.Talk != null && m.Panel != "build" },
                new Hint { Id = "raid", Text = "突襲要來了！有預警時冒險者會留在鎮上。公會兵和公會長也會一起防守。", Target = () => (RectTransform)raidBox.transform,
                    When = () => g.Raid != null && g.Raid.Warned && raidBox.activeSelf },
            };
        }

        void RefreshHint()
        {
            bool blocked = g.Story.Showing != null || m.Modal != null;
            if (hintId != null)
            {
                var cur = hints.First(h => h.Id == hintId);
                // 玩家已經照做了（條件不成立）：這個提示算看過
                if (!cur.When())
                {
                    g.Story.Flags.Add("tip:" + hintId);
                    hintId = null;
                }
            }
            if (hintId == null && !blocked)
                hintId = hints.FirstOrDefault(h => !g.Story.Flags.Contains("tip:" + h.Id) && h.When())?.Id;
            bool show = hintId != null && !blocked;
            hintBox.SetActive(show);
            if (!show) return;
            var hint = hints.First(h => h.Id == hintId);
            var target = hint.Target();
            hintText.text = Lang.T(hint.Text);
            // 醒目框對準目標（轉成提示層的座標），一閃一閃
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var layer = (RectTransform)hintBox.transform;
            Vector2 a = layer.InverseTransformPoint(corners[0]), b = layer.InverseTransformPoint(corners[2]);
            var center = (a + b) / 2;
            hintFrame.anchoredPosition = center;
            hintFrame.sizeDelta = (b - a) + new Vector2(36, 36);
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5);
            hintFrame.GetComponent<Image>().color = new Color(1, 1, 1, pulse);
            // 泡泡放在目標的上方（目標在畫面上半部時放下方），不超出畫面
            float half = layer.rect.height / 2;
            bool below = center.y > 0;
            float y = below ? a.y - 30 - hintBubble.sizeDelta.y / 2 : b.y + 30 + hintBubble.sizeDelta.y / 2;
            float x = Mathf.Clamp(center.x, -layer.rect.width / 2 + 360, layer.rect.width / 2 - 360);
            hintBubble.anchoredPosition = new Vector2(x, Mathf.Clamp(y, -half + 100, half - 100));
        }

        // ── 劇情對話框 ──
        /// <summary>鍵盤的 Enter：和點一下對話框一樣</summary>
        public void StoryNext() => StoryTap();

        void StoryTap()
        {
            var sc = Story.SceneOf(g.Story.Showing);
            if (sc == null) return;
            string full = Lang.T(sc.Lines[Mathf.Min(storyIdx, sc.Lines.Length - 1)].Text);
            // 字還在一個一個出現時，先把這句顯示完
            if (storyChars < full.Length)
            {
                storyChars = full.Length;
                return;
            }
            // 最後一句有選擇時，要按選項才會結束
            if (storyIdx >= sc.Lines.Length - 1 && sc.Choices != null) return;
            storyIdx++;
            storyChars = 0;
            if (storyIdx >= sc.Lines.Length) m.FinishStory();
        }

        void RefreshStory()
        {
            var sc = Story.SceneOf(g.Story.Showing);
            storyBox.SetActive(sc != null);
            if (sc == null)
            {
                storyScene = null;
                return;
            }
            if (sc.Id != storyScene)
            {
                storyScene = sc.Id;
                storyIdx = 0;
                storyChars = 0;
            }
            var line = sc.Lines[Mathf.Min(storyIdx, sc.Lines.Length - 1)];
            string lineText = Lang.T(line.Text);
            storyChars = Mathf.Min(lineText.Length, storyChars + Time.unscaledDeltaTime * m.TextSpeed);
            storyText.text = lineText.Substring(0, (int)storyChars);
            storyText.fontSize = Mathf.RoundToInt(34 * Mathf.Min(UiKit.TextScale, 1.2f));
            bool narrator = line.Who == Story.Narrator;
            storyText.color = narrator ? Theme.Muted : Theme.Fg;
            bool last = storyIdx >= sc.Lines.Length - 1;
            bool choose = last && sc.Choices != null && storyChars >= lineText.Length;
            storyChoices.SetActive(choose);
            if (choose)
                for (int i = 0; i < storyChoiceBtns.Count; i++)
                {
                    bool has = i < sc.Choices.Length;
                    storyChoiceBtns[i].gameObject.SetActive(has);
                    if (!has) continue;
                    var why = sc.Choices[i].Why(g);
                    UiKit.SetButtonText(storyChoiceBtns[i], sc.Choices[i].Label + (why != null ? $"（{why}）" : ""));
                    storyChoiceBtns[i].interactable = why == null;
                }
            storyHint.text = Lang.T(choose ? "請選擇 ▲" : last ? "點一下結束 ▼" : "點一下繼續 ▼");
            var sp = Story.SpeakerOf(g, line.Who);
            storyPortraitBox.SetActive(sp.Look != null);
            storyNameBox.SetActive(sp.Name != null);
            // 公會長在左邊，其他人在右邊
            bool left = line.Who == Story.You;
            float boxTop = NavH + 300 + 30 - 40;
            // 橫式時對話框置中、寬 1400，頭像跟著對話框的邊緣
            float edge = Land ? Mathf.Max(40, ((RectTransform)storyBox.transform).rect.width / 2 - 700 + 40) : 40;
            if (sp.Look != null)
            {
                storyPortrait.sprite = ArtLib.Portrait(sp.Look);
                storyPortrait.rectTransform.localScale = new Vector3(left ? 1 : -1, 1, 1);
                storyPortraitRt.anchorMin = storyPortraitRt.anchorMax = new Vector2(left ? 0 : 1, 0);
                storyPortraitRt.pivot = new Vector2(left ? 0 : 1, 0);
                storyPortraitRt.anchoredPosition = new Vector2(left ? edge : -edge, boxTop);
            }
            if (sp.Name != null)
            {
                storyName.text = Lang.T(sp.Name);
                storyNameRt.sizeDelta = new Vector2(storyName.preferredWidth + 70, 70);
                storyNameRt.anchorMin = storyNameRt.anchorMax = new Vector2(left ? 0 : 1, 0);
                storyNameRt.pivot = new Vector2(left ? 0 : 1, 0);
                float nx = sp.Look != null ? edge + 230 : edge;
                storyNameRt.anchoredPosition = new Vector2(left ? nx : -nx, boxTop + 6);
            }
        }

        /// <summary>
        /// 切換直式與橫式的版面。直式：面板從下方滑出、對話框在下方。
        /// 橫式：面板停靠在右側（左邊看得到地圖）、對話框置中、戰鬥小視窗移到左下。
        /// </summary>
        void ApplyLayout(bool land)
        {
            layoutLand = land;
            scaler.referenceResolution = land ? new Vector2(1920, 1080) : new Vector2(1080, 1920);
            if (land)
            {
                panelRt.anchorMin = new Vector2(1, 0);
                panelRt.anchorMax = new Vector2(1, 1);
                panelRt.offsetMin = new Vector2(-840, NavH - 24);
                panelRt.offsetMax = new Vector2(-4, -150);
                sheetRt.anchorMin = new Vector2(0.5f, 0);
                sheetRt.anchorMax = new Vector2(0.5f, 1);
                sheetRt.offsetMin = new Vector2(-580, 40);
                sheetRt.offsetMax = new Vector2(580, -120);
                storyBoxRt.anchorMin = storyBoxRt.anchorMax = new Vector2(0.5f, 0);
                storyBoxRt.offsetMin = new Vector2(-700, 30);
                storyBoxRt.offsetMax = new Vector2(700, NavH + 300);
            }
            else
            {
                UiKit.Anchor(panelRt, 0, 0, 1, 0.6f, 4, NavH - 24, 4, 0);
                UiKit.Anchor(sheetRt, 0, 0, 1, 0.72f, 4, -14, 4, 0);
                UiKit.Anchor(storyBoxRt, 0, 0, 1, 0, 8, 30, 8, -(NavH + 300));
            }
            panelBase = panelRt.anchoredPosition;
            sheetBase = sheetRt.anchoredPosition;
            var chRt = (RectTransform)storyChoices.transform;
            if (land)
            {
                chRt.anchorMin = chRt.anchorMax = new Vector2(0.5f, 0);
                chRt.offsetMin = new Vector2(-620, NavH + 360);
                chRt.offsetMax = new Vector2(620, NavH + 360 + 3 * 110);
            }
            else
            {
                chRt.anchorMin = new Vector2(0, 0);
                chRt.anchorMax = new Vector2(1, 0);
                chRt.offsetMin = new Vector2(60, NavH + 300 + 60);
                chRt.offsetMax = new Vector2(-60, NavH + 300 + 60 + 3 * 110);
            }
            var pip = (RectTransform)pipBox.transform;
            pip.anchorMin = pip.anchorMax = pip.pivot = land ? new Vector2(0, 0) : new Vector2(1, 0);
            pip.anchoredPosition = land ? new Vector2(14, NavH + 16) : new Vector2(-14, NavH + 16);
            var tk = ticker.rectTransform;
            if (land)
            {
                UiKit.Anchor(tk, 0, 0, 0.5f, 0, 540, 0, 0, 0);
                tk.pivot = new Vector2(0, 0);
                tk.anchoredPosition = new Vector2(540, NavH + 24);
                tk.sizeDelta = new Vector2(-540, 200);
            }
            else
            {
                UiKit.Anchor(tk, 0, 0, 0.54f, 0, 24, 0, 0, 0);
                tk.pivot = new Vector2(0, 0);
                tk.anchoredPosition = new Vector2(24, NavH + 24);
                tk.sizeDelta = new Vector2(-24, 200);
            }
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
            // 視窗比較寬（電腦）就用橫式版面
            bool land = Screen.width > Screen.height * 1.1f;
            if (layoutLand != land) ApplyLayout(land);
            // 安全區域（瀏海、圓角）
            var sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);

            double hf = Guild.HourF(g);
            int hh = (int)hf, mm = (int)((hf - hh) * 60) / 10 * 10;
            hudDate.text = $"{Data.DateLabel(g.Day)}  {hh:00}:{mm:00}  <size=24><color={(Guild.IsOpen(g) ? Theme.GoodLightHex : Theme.LightMutedHex)}>{(Guild.IsOpen(g) ? "營業中" : "打烊")}</color></size>";
            hudSky.sprite = UiKit.IconSprite(WorldView.Darkness(g.Time) > 0.12f ? "moon" : "sun");
            hudGold.text = $"<color={Theme.GoldLightHex}>{Txt.Short(g.Gold)}</color>";
            hudOre.text = Core.G.Get(g.Items, Data.Ore).ToString();
            hudFame.text = g.Fame.ToString();
            hudTrust.text = Town.TrustInt(g).ToString();
            hudClock.anchorMax = new Vector2(Mathf.Clamp01((float)(g.Time / Sim.DaySeconds)), 1);
            hudClock.GetComponent<Image>().enabled = g.Time > 0.2;
            if (speedShown != m.Speed)
            {
                speedShown = m.Speed;
                int[] speeds = { 0, 1, 2, 4 };
                for (int i = 0; i < 4; i++) UiKit.SetButtonStyle(speedBtns[i], speeds[i] == m.Speed ? UiArt.ButtonStyle.Gold : UiArt.ButtonStyle.Dark);
            }
            paused.SetActive(m.Speed == 0 && g.Over == null && m.Modal == null && g.Story.Showing == null);
            ticker.text = string.Join("\n", g.Log.Skip(Mathf.Max(0, g.Log.Count - 3)).Reverse().Select(l => Lang.T(Txt.Clean(l))));
            RefreshChips();
            RefreshNav();
            RefreshTabs();
            RefreshBanner();
            RefreshPip();
            RefreshDungeonBanner();
            RefreshLabels(labels);
            RefreshStory();
            RefreshGoal();
            RefreshRaid();
            RefreshHint();
            mapView?.Tick();
            adBox.SetActive(m.adLeft > 0);
            if (m.adLeft > 0) adText.text = $"（{m.AdKind}：測試用畫面）\n\n接上廣告平台之後，這裡會播放真正的廣告。\n\n{Mathf.CeilToInt(m.adLeft)}";

            // 面板與對話框：手指按著時不重建（以免打斷點擊）
            bool pressing = Input.GetMouseButton(0) || Input.touchCount > 0;
            refreshT += Time.unscaledDeltaTime;
            Animate();
            if (!pressing && (panelDirty || modalDirty || refreshT > 0.4f))
            {
                refreshT = 0;
                if (m.Panel != null)
                {
                    panelTitle.text = Lang.T(PanelTitles[m.Panel]);
                    panelList.Render(PanelItems(), panelDirty);
                }
                if (m.Modal != null) modalList.Render(ModalItems(), modalDirty);
                panelDirty = modalDirty = false;
            }
        }

        /// <summary>面板從下方滑上來、對話框淡入並放大一點</summary>
        void Animate()
        {
            float dt = Time.unscaledDeltaTime;
            bool panelOpen = m.Panel != null, modalOpen = m.Modal != null;
            if (panelOpen && !panelWasOpen) panelAnim = 0;
            if (modalOpen && !modalWasOpen) modalAnim = 0;
            panelWasOpen = panelOpen;
            modalWasOpen = modalOpen;
            panelBox.SetActive(panelOpen);
            modalBox.SetActive(modalOpen);
            if (panelOpen)
            {
                panelAnim = Mathf.Min(1, panelAnim + dt / 0.22f);
                float e = 1 - Mathf.Pow(1 - panelAnim, 3);
                panelRt.anchoredPosition = panelBase + (Land ? new Vector2((1 - e) * 520, 0) : new Vector2(0, -(1 - e) * 420));
                panelGroup.alpha = 0.4f + 0.6f * e;
            }
            if (modalOpen)
            {
                modalAnim = Mathf.Min(1, modalAnim + dt / 0.2f);
                float e = 1 - Mathf.Pow(1 - modalAnim, 3);
                modalGroup.alpha = e;
                sheetRt.anchoredPosition = sheetBase + new Vector2(0, -(1 - e) * 160);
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
                var b = UiKit.StyledButton(chipRow, label, () => m.SetScene(sc), 28, sc == m.Scene ? UiArt.ButtonStyle.Gold : enabled ? UiArt.ButtonStyle.Wood : UiArt.ButtonStyle.Dark);
                b.interactable = enabled;
                var t = b.GetComponentInChildren<Text>();
                UiKit.Layout(b.gameObject, prefW: t.preferredWidth + 56);
            }
        }

        /// <summary>拍照模式：藏起整個介面，只留拍照按鈕</summary>
        public void SetPhotoMode(bool on)
        {
            canvasRoot.SetActive(!on);
            photoRoot.SetActive(on);
            photoBar.SetActive(true);
        }

        /// <summary>截圖的那一格把拍照按鈕也藏起來</summary>
        public void ShowPhotoBar(bool on) => photoBar.SetActive(on);

        void RefreshRaid()
        {
            // 發生錯誤時提示一下（內容寫在錯誤記錄檔）
            if (Time.unscaledTime - m.ErrorAt < 4)
            {
                raidBox.SetActive(true);
                raidText.text = "發生錯誤，已寫進錯誤記錄檔（公會長 → 設定可以看到位置）";
                return;
            }
            // 一般的提示訊息（截圖存好了、匯出完成等）
            if (Time.unscaledTime - m.NoticeAt < 4)
            {
                raidBox.SetActive(true);
                raidText.text = Lang.T(m.NoticeText);
                return;
            }
            var r = g.Raid;
            bool show = r != null && (r.Warned || r.Active) && !bannerBox.activeSelf && g.Story.Showing == null;
            raidBox.SetActive(show);
            if (!show) return;
            raidText.text = Lang.T(r.Active && r.Waiting
                ? $"突襲中！沒人值夜，緊急委託約 {System.Math.Max(0.5, r.PostAt - r.T):0.#} 小時後發布・已擊倒 {r.Killed}／{r.Count}"
                : r.Active
                ? $"突襲中！已擊倒 {r.Killed}／{r.Count}・緊急委託：參戰的團隊依貢獻分 {G.Money(r.Pool)}"
                : $"突襲預警：第 {r.Day} 天晚上 {r.Hour} 點，大約 {r.Count} 隻{(r.Mercs ? "傭兵" : "魔物")}");
        }

        void RefreshGoal()
        {
            var first = Story.Active(g).FirstOrDefault(x => !x.done);
            bool show = first.o != null && !bannerBox.activeSelf && g.Story.Showing == null;
            goalBox.SetActive(show);
            if (show) goalText.text = Lang.T("目標：") + Lang.T(first.o.Text(g));
        }

        static string NavName(string id) => Nav.First(x => x.id == id).name;

        void RefreshNav()
        {
            // 新開放的系統：記進日誌，導覽上標「!」直到打開那個面板
            foreach (var f in Features.All)
            {
                if (!Features.On(g, f) || g.Story.Flags.Contains("unlocked:" + f)) continue;
                g.Story.Flags.Add("unlocked:" + f);
                Core.G.AddLog(g, $"🆕 新功能開放：{Features.Name(f)}（在「{NavName(Features.Panel(f))}」面板）");
            }
            if (m.Panel != null) Features.MarkSeen(g, m.Panel);
            foreach (var (id, _) in Nav)
            {
                bool on = m.Panel == id;
                navLabels[id].color = on ? Theme.GoldLight : Theme.LightMuted;
                navGlows[id].SetActive(on);
                navIcons[id].localScale = on ? new Vector3(1.12f, 1.12f, 1) : Vector3.one;
                int n = id == "quest" ? g.Unread : id == "board" ? g.Quests.Count(q => !q.Accepted) : 0;
                bool fresh = Features.All.Any(f => Features.Panel(f) == id && Features.Fresh(g, f)) || (id == "master" && g.Side.ContainsValue(SideQuests.Offered));
                navBadgeBox[id].SetActive(n > 0 || fresh);
                navBadges[id].text = n > 9 ? "9+" : n > 0 ? n.ToString() : "!";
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
                var why = Town.WhyNotApply(g, m.PlacingId, m.PlacingAt.X, m.PlacingAt.Y);
                banner.text = $"申請興建 {info.Name}（{s.W}×{s.H}）：" + (why != null ? $"<color={Theme.WarnLightHex}>{why}</color>" : $"<color={Theme.GoodLightHex}>可以申請這塊地</color>") + $"\n<size=26><color={Theme.LightMutedHex}>點地圖選位置，再點一次或按「送出申請」；領主明天早上答覆</color></size>";
                bannerOk.interactable = why == null;
                UiKit.SetButtonText(bannerOk, "送出申請");
                bannerCancel.gameObject.SetActive(true);
            }
            else if (road)
            {
                banner.text = $"鋪路：點或拖曳格子鋪路／拆路（每格 {G.Money(Data.RoadCost)}）\n<size=26><color={Theme.LightMutedHex}>雙指可以移動地圖</color></size>";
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
            pipMinIcon.sprite = UiKit.IconSprite(m.PipMin ? "plus" : "minus");
            var rt = pipBox.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(500, m.PipMin ? 110 : 400);
            bool fight = e.Phase == Phase.Fight;
            pipRawGo.SetActive(!m.PipMin && fight);
            pipTravel.gameObject.SetActive(!m.PipMin && !fight);
            if (!fight)
            {
                int left = Mathf.Max(0, Mathf.CeilToInt((float)(Sim.TravelSeconds(e) - e.T)));
                var names = string.Join("、", e.Party.Select(id => Core.G.Member(g, id)).Where(x => x != null).Select(x => x.Id == Core.G.MasterId ? "公會長" : x.Name));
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
            dungeonBanner.text = Lang.T(text);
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
                lab.text = Lang.T(l.Text);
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
            if (a.Id == Core.G.MasterId && !Core.G.MasterAvailable(g)) return $"<color=#b3322a>昏迷休養中（到第 {g.MasterOutUntil} 天）</color>";
            var u = m.Live.Units.FirstOrDefault(x => x.Id == a.Id);
            if (u != null && u.Downed) return "<color=#b3322a>在城外倒下，正在撤回</color>";
            if (u != null && Sim.IsField(u.Scene))
            {
                var f = Data.Fields[Sim.FieldOf(u.Scene)];
                return u.Goal.Type == Goal.ToTown ? $"從{f.Name}回來中" : $"在{f.Name}打怪";
            }
            if (u != null && u.Goal.Type == Goal.ToField) return $"前往{Data.Fields[u.Goal.Field].Name}";
            if (a.Hp < Core.G.MaxHp(a) * 0.5) return "<color=#b3322a>在鎮上養傷</color>";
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
            var gearSkills = a.Gears().SelectMany(x => x.Skills).Select(id => Catalog.Skill(id)?.Name).Where(n => n != null).ToList();
            string gearText = (a.Gears().Any() ? "\n裝備：" + string.Join("、", a.Gears().Select(x => (x.Q > 0 ? "【" + Catalog.Quality(x.Q).Name + "】" : "") + Catalog.NameOf(x))) : "")
                + (gearSkills.Count > 0 ? "\n技能：" + string.Join("、", gearSkills) : "")
                + StudyText(a.Study)
                + (a.TrainedUntil > Sim.Now(g) ? $"\n受訓加成：經驗 +{Core.M.Round(Builders.TrainedBonus(g) * 100)}%（到第 {(int)a.TrainedUntil} 天 {(int)((a.TrainedUntil % 1) * 24 + Guild.DayStartHour) % 24} 點）" : "");
            string sub = $"血量 {Mathf.RoundToInt((float)a.Hp)}/{max}・攻 {Core.G.Atk(a)}・防 {Core.G.Def(a)}・魔 {Core.G.Mag(a)}・武器 +{a.Weapon}・防具 +{a.Armor}" + (a.Id == Core.G.MasterId ? "" : $"・{G.Money(a.Gold)}") + gearText;
            var team = Core.G.TeamOf(g, a.Team);
            if (team != null) sub += $"\n團隊：{team.Name}";
            if (a.Debt > 0) sub += $"・<color={Theme.GoldHex}>欠公會 {a.Debt}</color>";
            if (a.Bag.Values.Sum() > 0) sub += (team != null ? "・" : "\n") + "身上的素材：" + Txt.Bag(a.Bag.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value));
            if (extra != null) sub += "\n" + extra;
            return new Item
            {
                Kind = Item.Card,
                Title = $"{Txt.Who(a)}",
                Right = $"{c.Name} {a.Lv} 級・戰力 {Core.G.Power(a)}" + (a.Soldier ? "・公會兵" : ""),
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
            string tab = CurrentTab(m.Panel);
            switch (m.Panel)
            {
                case "build": return BuildItems();
                case "quest": return QuestItems(tab);
                case "board": return BoardItems();
                case "guild": return GuildItems(tab);
                case "store": return StoreItems(tab);
                default: return MasterItems(tab);
            }
        }

        /// <summary>面板的分頁（沒有分頁的面板回傳 null）；還沒開放的系統不顯示分頁</summary>
        List<string> TabsOf(string panel)
        {
            var t = new List<string>();
            switch (panel)
            {
                case "quest":
                    t.Add("遠征");
                    if (Features.On(g, Features.Soldiers)) t.Add("公會兵");
                    if (Features.On(g, Features.Scouts)) t.Add("偵察兵");
                    t.Add("戰報");
                    return t;
                case "guild":
                    t.Add("櫃台");
                    if (Features.On(g, Features.Workers)) t.Add("工人");
                    t.Add("團隊");
                    if (Commerce.Founded(g) || Commerce.Licensed(g)) t.Add("商會");
                    return t;
                case "store":
                    t.Add("素材");
                    t.Add("生產");
                    t.Add("書架");
                    if (Features.On(g, Features.Pricing)) t.Add("價格");
                    return t;
                case "master":
                    t.Add("目標");
                    t.Add("公會長");
                    t.Add("報表");
                    t.Add("成就");
                    t.Add("設定");
                    return t;
                default:
                    return null;
            }
        }

        string CurrentTab(string panel)
        {
            var tabs = TabsOf(panel);
            if (tabs == null) return null;
            return m.Tabs.TryGetValue(panel, out var t) && tabs.Contains(t) ? t : tabs[0];
        }

        void SelectTab(string tab)
        {
            m.Tabs[m.Panel] = tab;
            PanelChanged();
        }

        /// <summary>分頁列：面板或分頁改變時重建</summary>
        void RefreshTabs()
        {
            var tabs = m.Panel != null ? TabsOf(m.Panel) : null;
            string cur = m.Panel != null ? CurrentTab(m.Panel) : null;
            string sig = m.Panel + "|" + (tabs == null ? "" : string.Join(",", tabs)) + "|" + cur;
            if (sig == tabSig) return;
            tabSig = sig;
            for (int i = tabRow.childCount - 1; i >= 0; i--) Object.Destroy(tabRow.GetChild(i).gameObject);
            tabRow.gameObject.SetActive(tabs != null);
            UiKit.Anchor(panelList.Root, 0, 0, 1, 1, 22, 30, 22, tabs != null ? 168 : 72);
            if (tabs == null) return;
            foreach (var t in tabs)
            {
                string tt = t;
                var b = UiKit.StyledButton(tabRow, t, () => SelectTab(tt), 28, t == cur ? UiArt.ButtonStyle.Gold : UiArt.ButtonStyle.Wood);
                UiKit.Layout(b.gameObject, flexW: 1);
            }
        }

        /// <summary>一件申請的卡片（建設面板與領主宅邸都會用到）</summary>
        Item PermitCard(Permit a)
        {
            var info = Data.Buildings[a.Building];
            string what = a.Uid == 0 ? $"興建{info.Name}" : $"{info.Name}升到 {a.Lv} 級";
            int aid = a.Id;
            var btns = new List<Btn>();
            string sub;
            if (a.Status == Town.Conditional)
            {
                var why = Town.WhyNotAccept(g, a.Id);
                sub = $"領主有些猶豫：多付 {G.Money(a.Extra)}就同意（{Town.ConditionDays} 天內沒決定會自動撤回）。" + (why != null ? $"\n<color={Theme.WarnHex}>{why}</color>" : "");
                btns.Add(new Btn($"接受（{G.Money(a.Extra)}）", Do(() => Town.Accept(g, aid)), why == null) { Primary = true });
            }
            else sub = $"審核中，明天早上有答覆。已先付 {G.Money(a.Gold)}" + (a.Mats > 0 ? $"、礦石 {a.Mats}" : "") + "（駁回或撤回會退還）。";
            string key = "withdraw:" + a.Id;
            btns.Add(new Btn(Confirm(key, "撤回", "確定撤回？"), Twice(key, () => { Town.Withdraw(g, aid); m.SaveNow(); })) { Danger = true });
            int need = Data.TrustFor(a.Building, a.Lv);
            return new Item { Kind = Item.Card, Title = what, Right = $"需要信任 {need}", Sub = sub, Btns = btns, Selected = a.Status == Town.Conditional };
        }

        List<Item> TalkItems()
        {
            var t = g.Talk;
            var mer = Merchants.ById(g, t.Merchant);
            var items = new List<Item> { Item.H("市集用地的三方談判") };
            double mine = Merchants.GuildScore(g, t), theirs = Merchants.RivalScore(g, t);
            string odds = t.Deal ? $"<color={Theme.GoodHex}>已經和{mer?.Name}談妥，對方退出</color>" : mine > theirs + 0.5 ? $"<color={Theme.GoodHex}>公會佔優勢</color>" : mine > theirs - 0.5 ? $"<color={Theme.GoldHex}>勢均力敵</color>" : $"<color={Theme.WarnHex}>對手佔優勢</color>";
            items.Add(new Item
            {
                Kind = Item.Card,
                Title = $"對手：{mer?.Title}{mer?.Name}",
                Right = $"第 {t.Day} 天早上決定",
                Sub = $"領主會看雙方的出價、對公會的信任度與私下的動作決定。贏了的話，用地上申請的建築直接通過。\n目前：{odds}・公會出價 {G.Money(t.Offer)}（贏了才付，用下面的按鈕調整）" + (m.TalkMsg != null ? $"\n{m.TalkMsg}" : ""),
                Btns = Merchants.OfferSteps.Select(o => new Btn(o.ToString(), Do(() => Merchants.SetOffer(g, o))) { Primary = o == t.Offer }).ToList(),
                Selected = true,
            });
            var acts = new (string id, string label)[] { ("bribe", "私下送禮給領主（80）"), ("deal", $"和{mer?.Name}協調（60）"), ("sabotage", "派公會兵搗亂") };
            var btns = new List<Btn>();
            foreach (var (id, label) in acts)
            {
                string a = id;
                var why = Merchants.WhyNotPrivate(g, a);
                btns.Add(new Btn(why == null ? label : $"{label.Split('（')[0]}：{why}", Do(() => m.TalkMsg = Merchants.Private(g, a)), why == null) { Danger = a == "sabotage" });
            }
            items.Add(new Item { Kind = Item.Card, Title = "私下行動（每種一次）", Sub = "送禮被發現會大扣信任與聲望；協調要對方願意；搗亂被守兵看到會扣信任與聲望，對方也會記恨。", Btns = btns });
            return items;
        }

        List<Item> MerchantItems()
        {
            var items = new List<Item> { Item.H("外來商人") };
            foreach (var mer in g.Merchants)
            {
                int mid = mer.Id;
                var shops = Merchants.ShopsOf(g, mer);
                var why = Merchants.WhyNotPartner(g, mer.Id);
                var btns = new List<Btn>();
                if (!mer.Partner) btns.Add(new Btn(why == null ? $"合夥（出資 {Merchants.PartnerCost}）" : $"合夥：{why}", Do(() => Merchants.Partner(g, mid)), why == null));
                foreach (var b in shops.Take(2))
                {
                    int uid = b.Uid;
                    var w2 = Merchants.WhyNotBuyout(g, b.Uid);
                    btns.Add(new Btn(w2 == null ? $"收購{Data.Buildings[b.Id].Name}（{Merchants.BuyoutPrice(g, b)}）" : $"{Data.Buildings[b.Id].Name}：{w2}", Do(() => Merchants.Buyout(g, uid)), w2 == null));
                }
                string rel = mer.Rel >= 30 ? "友好" : mer.Rel >= 0 ? "普通" : mer.Rel >= -30 ? "冷淡" : "敵對";
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"{mer.Title} {mer.Name}" + (mer.Partner ? "（合夥中）" : ""),
                    Right = $"關係 {mer.Rel}（{rel}）",
                    Sub = $"店：{(shops.Count > 0 ? string.Join("、", shops.Select(b => Data.Buildings[b.Id].Name)) : "沒有")}・價格 ×{mer.PriceMul:0.00}・收購素材出價為價值的 {mer.BuyRate:P0}" + (mer.BadDays >= 3 ? $"\n<color={Theme.GoldHex}>最近經營不善，收購比較便宜</color>" : ""),
                    Btns = btns,
                });
            }
            return items;
        }

        List<Item> BuildItems()
        {
            int trust = Town.TrustInt(g);
            var items = new List<Item>
            {
                Item.N($"土地屬於領主{Town.LordName}。選一棟建築、在地圖上點位置後送出申請：費用先交給領主保管，隔天早上答覆；被駁回或撤回都會退還。目前的信任度是 {trust}（{Town.TrustLabel(g.Trust)}）。"),
            };
            if (g.Applications.Count > 0)
            {
                items.Add(Item.H($"申請中（{g.Applications.Count}／{Town.MaxApplications}）"));
                foreach (var a in g.Applications) items.Add(PermitCard(a));
            }
            if (g.Talk != null) items.AddRange(TalkItems());
            if (g.Merchants.Count > 0) items.AddRange(MerchantItems());
            items.Add(Item.H("可以申請的建築"));
            foreach (var id in Data.GuildBuildList)
            {
                var info = Data.Buildings[id];
                var c = Data.BuildCost(id, 1);
                var why = Town.WhyNotApplyAny(g, id);
                var s = World.ShapeOf(id);
                int need = Data.TrustFor(id, 1);
                string shape = $"{s.W}×{s.H}" + (s.Cells.Count < s.W * s.H ? "（異形）" : "");
                string odds = trust >= need + 10 ? $"<color={Theme.GoodHex}>領主應該會同意</color>" : trust >= need ? $"<color={Theme.GoldHex}>領主可能會要求多付一筆錢</color>" : $"<color={Theme.WarnHex}>信任度不足，很可能被駁回</color>";
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = info.Name,
                    Right = $"{shape}・需要信任 {need}",
                    Sub = $"{Txt.Clean(info.Desc(1))}\n{G.Money(c.Gold)}" + (c.Mats > 0 ? $"・礦石 {c.Mats}" : "") + $"・{c.Days} 天・維護 {info.Upkeep}／天\n" + (why != null ? $"<color={Theme.WarnHex}>{why}</color>" : odds),
                    Btns = new List<Btn> { new Btn("選位置申請", () => m.StartPlacing(id), why == null) },
                });
            }
            items.Add(new Item
            {
                Kind = Item.Card, Title = "鋪路",
                Sub = $"冒險者走在石板路上比草地快。點或拖曳格子鋪路，再點一次拆掉（每格 {G.Money(Data.RoadCost)}，拆路不退費；鋪路不用申請）。",
                Btns = new List<Btn> { new Btn(m.RoadMode ? "鋪路中" : "開始鋪路", () => m.StartRoads()) },
            });
            items.Add(Item.N("民宅由領主自己興建，民宅的居民會到公會的店消費。"));
            return items;
        }

        List<Item> QuestItems(string tab)
        {
            var list = new List<Item>();
            if (tab == "公會兵") SoldierItems(list, Core.G.BusyIds(g));
            else if (tab == "偵察兵") ScoutItems(list);
            else if (tab == "戰報") ReportItems(list);
            else return ExpeditionItems();
            return list;
        }

        List<Item> ExpeditionItems()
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
                if (i == Data.RiftIndex && !g.Story.Flags.Contains("main_done")) break;
                if (!Staff.Known(g, i))
                {
                    items.Add(new Item { Kind = Item.Card, Title = "？？？", Sub = $"還沒發現。派偵察兵到{Data.Fields[Staff.DungeonRegion[i]].Name}一帶探查。", Dim = true });
                    if (i > g.Discovered) break;
                    continue;
                }
                if (i > g.Cleared)
                {
                    items.Add(new Item { Kind = Item.Card, Title = d.Name, Right = "已發現", Sub = "攻破前一個地城後才能挑戰", Dim = true });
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
            items.Add(Item.H($"公會長的遠征隊（最多 {Actions.MaxParty} 人，已選 {m.Party.Count}）"));
            items.Add(Item.N("公會長的遠征只能帶公會兵；冒險團隊透過委託自己出征。按下出發後，隊員先在公會門口集合，到齊後一起從南門出發。"));
            foreach (var a in g.Members.Where(x => !busy.Contains(x.Id) && (x.Id == Core.G.MasterId || x.Soldier)))
            {
                var card = AdvCard(a, Status(a));
                int id = a.Id;
                card.Selected = m.Party.Contains(a.Id);
                bool ko = a.Id == Core.G.MasterId && g.MasterOutUntil >= g.Day;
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
                if (avg < dd.Rank) hints.Add($"<color=#b3322a>平均 {avg:F1} 級，低於建議的 {dd.Rank} 級，很可能有人回不來。</color>");
                var hurt = sel.Where(x => x.Hp < Core.G.MaxHp(x) * 0.6).ToList();
                if (hurt.Count > 0) hints.Add($"<color=#b3322a>{string.Join("、", hurt.Select(Txt.Who))}還帶著傷。</color>");
                if (!sel.Any(x => x.Cls == Data.Priest)) hints.Add("沒有牧師：倒下的人比較容易死。");
            }
            if (hints.Count > 0) items.Add(Item.N(string.Join("\n", hints)));
            items.Add(Item.Row(new Btn(why ?? $"集合出發：{dd.Name}", Do(() =>
            {
                Actions.Send(g, m.QuestDungeon, m.Party);
                m.Party.Clear();
            }), why == null) { Primary = true }));

            return items;
        }

        void SoldierItems(List<Item> items, HashSet<int> busy)
        {
            items.Add(Item.H($"公會兵 {Staff.SoldierCount(g)}／{Staff.MaxSoldiers(g)}"));
            items.Add(Item.N("公會兵是公會自己的戰力：公會付薪水，平常在鎮上練功，跟公會長一起出征。在城外打到的素材直接進倉庫。"));
            foreach (var a in g.Members.Where(x => x.Soldier))
            {
                var card = AdvCard(a, Status(a) + $"・薪水 {Staff.SoldierWage(a)}／天");
                int id = a.Id;
                card.Btns = new List<Btn> { new Btn("在地圖上找", () => m.FindUnit(id)) };
                if (!busy.Contains(a.Id))
                {
                    string key = "dismiss:" + a.Id;
                    card.Btns.Add(new Btn(Confirm(key, "解雇", "確定解雇？"), Twice(key, () => { Actions.Dismiss(g, id); m.SaveNow(); })) { Danger = true });
                }
                items.Add(card);
            }
            foreach (var c in g.SoldierCands)
            {
                var why2 = Staff.WhyNotHireSoldier(g, c.Id);
                var card = AdvCard(c, $"想當公會兵・薪水 {Staff.SoldierWage(c)}／天" + (why2 != null ? $"\n<color={Theme.WarnHex}>{why2}</color>" : ""));
                int cid = c.Id;
                card.Btns = new List<Btn> { new Btn($"招募（{G.Money(c.Fee)}）", Do(() => Staff.HireSoldier(g, cid)), why2 == null) { Primary = true } };
                items.Add(card);
            }

        }

        void ScoutItems(List<Item> items)
        {
            items.Add(Item.H($"偵察兵 {g.Scouts.Count}／{Staff.MaxScouts(g)}"));
            items.Add(Item.N("派偵察兵到城外探查：可能發現新的地城、野生魔物群（變成討伐委託）、遺跡或路過的商隊。越遠的地方越危險，可能受傷或失蹤。"));
            foreach (var sc in g.Scouts)
            {
                int sid = sc.Id;
                string state = sc.Region != null ? $"探查{Data.Fields[sc.Region].Name}中，還要 {Mathf.CeilToInt((float)sc.Left)} 小時" : sc.HurtUntil >= g.Day ? $"受傷休養到第 {sc.HurtUntil} 天" : "在公會待命";
                var btns = new List<Btn>();
                if (Ads.BoostsOn && sc.Region != null) btns.Add(BoostBtn(Boosts.Scout, sc.Id));
                if (Staff.WhyNotSendScout(g, sc.Id, Data.Meadow) == null)
                    foreach (var f in Data.FieldList)
                    {
                        string region = f;
                        btns.Add(new Btn($"去{Data.Fields[f].Name}", Do(() => Staff.SendScout(g, sid, region))));
                    }
                items.Add(new Item { Kind = Item.Card, Title = sc.Name, Right = $"能力 {new string('★', sc.Skill)}{new string('☆', 3 - sc.Skill)}", Sub = $"{state}・薪水 {sc.Wage}／天", Btns = btns });
            }
            foreach (var c in g.ScoutCands)
            {
                int cid = c.Id;
                var why3 = Staff.WhyNotHireScout(g, c.Id);
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"{c.Name}（應徵偵察兵）",
                    Right = $"能力 {new string('★', c.Skill)}{new string('☆', 3 - c.Skill)}",
                    Sub = $"薪水 {c.Wage}／天" + (why3 != null ? $"\n<color={Theme.WarnHex}>{why3}</color>" : ""),
                    Btns = new List<Btn> { new Btn($"雇用（{G.Money(c.Fee)}）", Do(() => Staff.HireScout(g, cid)), why3 == null) { Primary = true } },
                });
            }
            if (g.ScoutReports.Count > 0)
            {
                items.Add(Item.H("偵察報告"));
                items.Add(new Item { Kind = Item.Card, Sub = string.Join("\n", g.ScoutReports.Take(8).Select(Txt.Clean)), SubColor = Theme.Fg });
            }
        }

        void ReportItems(List<Item> items)
        {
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
                    Sub = open ? string.Join("\n", r.Lines.Select(l => l.StartsWith("──") ? $"<color=#a35a0c>{Txt.Clean(l.Substring(2))}</color>" : Txt.Clean(l))) : "點一下展開",
                    SubColor = open ? Theme.Fg : (Color?)null,
                    OnClick = Do(() => m.OpenReport = m.OpenReport == ri ? -1 : ri),
                });
            }
            if (g.Dead.Count > 0)
            {
                items.Add(Item.H("陣亡名單"));
                foreach (var d in g.Dead) items.Add(new Item { Kind = Item.Card, Title = d.Name, Right = $"{Data.Classes[d.Cls].Name} {d.Lv} 級", Sub = $"{Data.DateLabel(d.Day)}，{d.Where}", Dim = true });
            }
        }

        string QuestProgress(Quest q)
        {
            if (q.Kind == Quests.Hunt) return $"{q.Progress}／{q.Count}";
            if (q.Kind == Quests.Collect) return $"已交 {q.Progress}／{q.Count}（倉庫有 {Core.G.Get(g.Items, q.Target)}）";
            if (q.Kind == Quests.CraftKind) return $"庫存 {Economy.StockOf(g, q.Target)}／{q.Count}";
            return "攻破即完成";
        }

        Item QuestCard(Quest q)
        {
            int left = q.Deadline - g.Day + 1;
            string reward = $"委託金 {q.Gold}・聲望 {q.Fame}" + (q.Reward.Count > 0 ? "・" + Txt.Bag(q.Reward) : "");
            string sub = $"委託人：{Quests.Client(q)}・{reward}・" + (left <= 2 ? $"<color={Theme.WarnHex}>剩 {left} 天</color>" : $"剩 {left} 天");
            var btns = new List<Btn>();
            int qid = q.Id;
            string right = null;
            var free = g.Teams.Where(t => Quests.TeamFree(g, t)).OrderByDescending(t => Quests.Chance(g, t, q)).ToList();
            switch (q.Status)
            {
                case Quests.Board:
                {
                    var why = Quests.WhyNotAccept(g, q.Id);
                    btns.Add(new Btn(why ?? (q.Kind == Quests.CraftKind ? "受理（公會自己交貨）" : "受理並招標"), Do(() => Quests.Accept(g, qid)), why == null) { Primary = true });
                    if (q.Kind != Quests.CraftKind && free.Count > 0 && why == null)
                    {
                        var t = free[0];
                        int tid = t.Id;
                        btns.Add(new Btn($"指名「{t.Name}」（{Quests.NamedPay(q)}）", Do(() => Quests.Name(g, qid, tid))));
                    }
                    if (q.Kind != Quests.CraftKind) sub += $"\n難度約 {Mathf.RoundToInt((float)Quests.Difficulty(q))} 級。受理後交給櫃台招標；指名可以跳過招標，但要付委託金的 {Mathf.RoundToInt((float)(Quests.NamedRate * 100))}%。";
                    break;
                }
                case Quests.Queued:
                    right = "等櫃台開標";
                    sub += $"\n櫃台排隊中（招標崗位每小時處理 {Guild.PostRate(g, Guild.PostTender):0.#} 件{(Guild.IsOpen(g) ? "" : "，現在打烊")}）。";
                    break;
                case Quests.Bidding:
                {
                    right = $"招標中（{Mathf.FloorToInt((float)q.BidT)} 小時）";
                    if (q.Bids.Count == 0) sub += "\n還沒有團隊投標（團隊空下來、實力夠時會來投標）。";
                    else
                    {
                        sub += "\n投標：" + string.Join("、", q.Bids.Select(b => $"{Core.G.TeamOf(g, b.Team)?.Name} {G.Money(b.Price)}（把握 {Mathf.RoundToInt((float)(Quests.Chance(g, Core.G.TeamOf(g, b.Team), q) * 100))}%）"));
                        if (g.AutoAward) sub += $"\n開標 {Quests.BidHours:0} 小時後自動交給最划算的團隊，也可以自己決定。";
                        foreach (var b in q.Bids.Take(3))
                        {
                            int tid = b.Team;
                            btns.Add(new Btn($"交給「{Core.G.TeamOf(g, b.Team)?.Name}」", Do(() => Quests.Award(g, qid, tid)), Quests.WhyNotAward(g, qid, tid) == null) { Primary = true });
                        }
                    }
                    break;
                }
                default:
                {
                    var t = Core.G.TeamOf(g, q.Team);
                    right = t != null ? $"「{t.Name}」執行中" : "公會自己處理";
                    sub += $"\n進度：{QuestProgress(q)}" + (t != null ? $"・完成後付給團隊 {q.Pay}" : "");
                    break;
                }
            }
            if (q.Accepted)
            {
                if ((q.Kind == Quests.Collect || q.Kind == Quests.CraftKind) && Quests.WhyNotDeliver(g, q.Id) == null)
                    btns.Add(new Btn("用倉庫交付", Do(() => Quests.Deliver(g, qid))) { Primary = q.Kind == Quests.CraftKind });
                string key = "abandon:" + q.Id;
                btns.Add(new Btn(Confirm(key, "放棄", $"確定放棄？（聲望 −{Quests.FailFame}）"), Twice(key, () => { Quests.Abandon(g, qid); m.SaveNow(); })) { Danger = true });
            }
            return new Item { Kind = Item.Card, Title = Txt.Clean(Quests.Title(q)), Right = right, Sub = sub, Btns = btns, Selected = q.From == Quests.LordClient && !q.Accepted };
        }

        List<Item> BoardItems()
        {
            var mine = g.Quests.Where(q => q.Accepted).ToList();
            var board = g.Quests.Where(q => !q.Accepted).OrderByDescending(q => q.From == Quests.LordClient).ToList();
            var items = new List<Item> { Item.N($"受理委託後，櫃台會公告招標，冒險團隊依自己的把握開價投標；交給團隊後，委託人付的委託金扣掉團隊的標價，就是公會的收入。接了沒做完會扣聲望 {Quests.FailFame}。") };
            items.Add(Item.Row(new Btn($"招標滿 {Quests.BidHours:0} 小時自動決標：{(g.AutoAward ? "開" : "關")}", Do(() => g.AutoAward = !g.AutoAward))));
            items.Add(Item.H($"受理中（{mine.Count}／{Growth.ActiveMax(g)}）"));
            if (mine.Count == 0) items.Add(Item.N("還沒受理任何委託。"));
            items.AddRange(mine.Select(QuestCard));
            items.Add(Item.H("告示板"));
            if (board.Count == 0) items.Add(Item.N("告示板上暫時沒有新委託，過幾天再來看看。"));
            items.AddRange(board.Select(QuestCard));
            return items;
        }

        List<Item> GuildItems(string tab)
        {
            var list = new List<Item>();
            if (tab == "工人") WorkerItems(list);
            else if (tab == "團隊") TeamItems(list);
            else if (tab == "商會") CommerceItems(list);
            else return CounterItems();
            return list;
        }

        // ── 商會（第五階段 5a）：成立、行情、組商隊、商隊報告 ──
        /// <summary>正在組的商隊（只存在這次遊戲期間，不進存檔）</summary>
        static string draftTown;
        static readonly Dictionary<string, int> draftOut = new Dictionary<string, int>(), draftOrder = new Dictionary<string, int>();
        static int draftEscort;
        static bool draftDeliver;
        static readonly List<int> draftGear = new List<int>();

        static void Bump(Dictionary<string, int> d, string k, int n, int max)
        {
            int v = System.Math.Max(0, System.Math.Min(max, (d.TryGetValue(k, out var x) ? x : 0) + n));
            if (v == 0) d.Remove(k); else d[k] = v;
        }

        void CommerceItems(List<Item> items)
        {
            var c = g.Commerce;
            items.Add(Item.Row(new Btn("🗺 王國大地圖", () => Map.Show())));
            if (c == null)
            {
                items.Add(Item.H("白帆商會"));
                var why = Commerce.WhyNotFound(g);
                items.Add(new Item
                {
                    Kind = Item.Card, Title = "成立商會",
                    Sub = $"條件：領主的商會執照（第二章結尾）、公會 C 級以上（現在 {Growth.Rank(g)} 級）、金庫 {G.Money(Commerce.FoundGold)}（現在 {G.Money(g.Gold)}）。登記費 {G.Money(Commerce.FoundFee)}。"
                        + "\n成立後可以組商隊到其他城鎮買賣：把地城的魔物素材賣到缺貨的地方，買回各地的特產。",
                    Btns = new List<Btn> { new Btn("成立白帆商會", Do(() => Commerce.Found(g)), why == null) },
                });
                if (why != null) items.Add(Item.N(why));
                return;
            }
            int next = c.Lv < Commerce.MaxLv(g) ? Commerce.LvXp[c.Lv] : 0;
            items.Add(new Item
            {
                Kind = Item.Card, Title = $"⛵ {c.Name}（{c.Lv} 級）", Right = next > 0 ? $"經驗 {c.Xp}／{next}" : "最高等級",
                Sub = $"商隊載量 {Commerce.Capacity(g)} 件・同時 {Commerce.MaxCaravans(g)} 支・跑了 {c.Trips} 趟・累計利潤 {G.Money(c.Profit)}"
                    + (c.Lv == 4 && !g.Story.Flags.Contains("charter") ? "\n商會 5 級（國外）要等邊境特許狀。" : ""),
                Bars = next > 0 ? new List<(float, Color)> { ((float)c.Xp / next, Theme.Xp) } : null,
            });
            // 出發中的商隊
            foreach (var cv in c.Caravans)
            {
                var t = Commerce.Town(cv.Town);
                items.Add(new Item
                {
                    Kind = Item.Card, Title = $"商隊 → {t?.Name}", Right = cv.Phase == "going" ? $"第 {cv.Arrive} 天抵達" : $"第 {cv.Return} 天回來",
                    Sub = (cv.Out.Values.Sum() > 0 ? "帶去賣：" + string.Join("、", cv.Out.Where(kv => kv.Value > 0).Select(kv => $"{Commerce.NameOf(kv.Key)} {kv.Value}")) + "\n" : "")
                        + (cv.Order.Count > 0 ? "採購單：" + string.Join("、", cv.Order.Select(kv => $"{Commerce.NameOf(kv.Key)} {kv.Value}")) : "")
                        + (cv.Guards.Count > 0 ? $"\n護衛：{Core.G.TeamOf(g, cv.Escort)?.Name ?? "團隊"}" : "\n沒有護衛"),
                    Bars = new List<(float, Color)> { ((float)(g.Day - cv.Departed) / System.Math.Max(1, cv.Return - cv.Departed), Theme.Bar) },
                });
            }
            // 組商隊
            items.Add(Item.H("組商隊"));
            var open = Commerce.Abroad().ToList();
            items.Add(new Item
            {
                Kind = Item.Card, Title = "目的地",
                Sub = string.Join("\n", open.Select(t => $"{t.Name}（{t.Region}）・單程 {t.Days} 天・" + (Commerce.CanVisit(g, t) ? $"來回花費 {G.Money(Commerce.TripCost(t))}・通行稅 {t.Toll:P0}" : $"商會 {t.CommerceLv} 級開放"))),
                Btns = open.Where(t => Commerce.CanVisit(g, t)).Select(t => { string id = t.Id; return new Btn(t.Name, Do(() => { if (draftTown != id) { draftTown = id; draftOrder.Clear(); } })); }).ToList(),
            });
            var town = Commerce.Town(draftTown);
            if (town == null || !Commerce.CanVisit(g, town))
            {
                items.Add(Item.N("先選一個目的地。"));
            }
            else
            {
                int cap = Commerce.Capacity(g);
                items.Add(Item.N($"{town.Name}：{town.Desc}" + (town.Wants.Count > 0 ? $"\n缺貨、出價高：{string.Join("、", town.Wants)}" : "")));
                // 帶去賣：倉庫裡的素材，照售價排
                var have = g.Items.Where(kv => kv.Value > 0 && Data.Mats.ContainsKey(kv.Key)).Select(kv => kv.Key).OrderByDescending(k => Commerce.SellPrice(g, k, town)).Take(12).ToList();
                foreach (var k in have)
                {
                    string mat = k;
                    int n = draftOut.TryGetValue(k, out var v) ? v : 0;
                    items.Add(new Item
                    {
                        Kind = Item.Card, Title = $"賣 {Commerce.NameOf(k)}：{n}", Right = $"每份約 {G.Money(Commerce.SellPrice(g, k, town))}",
                        Sub = $"倉庫 {Core.G.Get(g.Items, k)}・霜溪鎮的參考價 {G.Money(Data.Mats[k].Value)}",
                        Btns = new List<Btn> { new Btn("+1", Do(() => Bump(draftOut, mat, 1, Core.G.Get(g.Items, mat)))), new Btn("+5", Do(() => Bump(draftOut, mat, 5, Core.G.Get(g.Items, mat)))), new Btn("清空", Do(() => draftOut.Remove(mat))) },
                    });
                }
                // 在當地買
                var buy = Catalog.Data.Materials.Where(mm => Commerce.Sells(mm, town)).Select(mm => mm.Id)
                    .Concat(Commerce.BookstoreBooks(town).Select(b => b.Id)).ToList();
                foreach (var k in buy)
                {
                    string id = k;
                    int n = draftOrder.TryGetValue(k, out var v) ? v : 0;
                    bool isBook = Catalog.Item(k)?.Kind == "book";
                    items.Add(new Item
                    {
                        Kind = Item.Card, Title = $"買 {Commerce.NameOf(k)}：{n}", Right = $"每份 {G.Money(Commerce.OrderPrice(g, k, town))}",
                        Sub = isBook ? $"書：教「{Catalog.Skill(Catalog.Item(k).Teaches)?.Name}」・書架上有 {Core.G.Get(g.Shelf, k)} 本" : $"倉庫 {Core.G.Get(g.Items, k)}・{Catalog.Material(k)?.Category}",
                        Btns = new List<Btn> { new Btn("+1", Do(() => Bump(draftOrder, id, 1, cap))), new Btn("+5", Do(() => Bump(draftOrder, id, 5, cap))), new Btn("清空", Do(() => draftOrder.Remove(id))) },
                    });
                }
                // 交給當地的攤位／分會：素材、道具寄賣，也可以帶霜溪鎮貨架上的裝備去賣
                var post = Branches.At(g, town.Id);
                if (post != null)
                {
                    draftGear.RemoveAll(uid => !g.Goods.Any(x => x.Uid == uid));
                    var shelf = g.Goods.OrderByDescending(x => x.Q).ThenByDescending(x => x.Price).Take(8).ToList();
                    var gb = new List<Btn> { new Btn(draftDeliver ? "✔交給據點賣" : "交給據點賣", Do(() => draftDeliver = !draftDeliver)) };
                    gb.AddRange(shelf.Select(x => { int uid = x.Uid; bool on = draftGear.Contains(uid); return new Btn((on ? "✔" : "") + Catalog.NameOf(x), Do(() => { if (!draftGear.Remove(uid)) draftGear.Add(uid); })); }));
                    items.Add(new Item
                    {
                        Kind = Item.Card, Title = $"交給{town.Name}的{Branches.KindName(post)}", Right = $"貨架 {Branches.Count(post)}／{Branches.Cap(post)}",
                        Sub = (draftDeliver ? "帶去的素材放上當地的貨架慢慢賣（零售價比市場高三成）；放不下的在市場賣掉。" : "帶去的素材直接在市場賣掉。按「交給據點賣」改成寄賣。")
                            + $"\n也可以帶霜溪鎮貨架上的裝備去賣（外地價格 × {1 + 0.05 * town.Days:0.00}）：已選 {draftGear.Count} 件。",
                        Btns = gb,
                    });
                }
                else draftGear.Clear();
                // 護衛
                var busy = Core.G.BusyIds(g);
                var free = g.Teams.Where(t => t.Members.Count > 0 && !t.Members.Any(id => busy.Contains(id))).ToList();
                if (draftEscort != 0 && !free.Any(t => t.Id == draftEscort)) draftEscort = 0;
                var esc = new List<Btn> { new Btn(draftEscort == 0 ? "✔不派護衛" : "不派護衛", Do(() => draftEscort = 0)) };
                esc.AddRange(free.Select(t => { int tid = t.Id; return new Btn((draftEscort == tid ? "✔" : "") + t.Name, Do(() => draftEscort = tid)); }));
                items.Add(new Item
                {
                    Kind = Item.Card, Title = "護衛", Right = draftEscort == 0 ? "沒有護衛" : Core.G.TeamOf(g, draftEscort)?.Name,
                    Sub = $"路上每天約 {Commerce.AmbushPerDay:P0} 會遇到盜匪：沒有護衛被搶四成；有護衛時看戰力，打輸被搶兩成。護衛整趟不在鎮上，每人每天酬勞 {G.Money(Commerce.GuardDayPay)}。",
                    Btns = esc,
                });
                int est = draftOut.Sum(kv => Commerce.SellPrice(g, kv.Key, town) * kv.Value);
                int spend = draftOrder.Sum(kv => Commerce.OrderPrice(g, kv.Key, town) * kv.Value);
                bool deliver = post != null && draftDeliver;
                var gearSel = post != null ? draftGear.ToList() : new List<int>();
                var why = Commerce.WhyNotSend(g, town.Id, draftOut, draftOrder, draftEscort, gearSel, deliver);
                items.Add(new Item
                {
                    Kind = Item.Card, Title = $"出發到{town.Name}",
                    Right = $"去程 {draftOut.Values.Sum() + gearSel.Count}／{cap}・回程 {draftOrder.Values.Sum()}／{cap}",
                    Sub = $"預估：賣出約 {G.Money(est)}、採購約 {G.Money(spend)}、車隊 {G.Money(Commerce.TripCost(town))}（另有通行稅 {town.Toll:P0}）。採購在抵達時付錢，錢不夠就少買。" + (why != null ? $"\n<color=#b3322a>{why}</color>" : ""),
                    Btns = new List<Btn> { new Btn("出發", Do(() => { if (Commerce.Send(g, town.Id, draftOut, draftOrder, draftEscort, gearSel, deliver) != null) { draftOut.Clear(); draftOrder.Clear(); draftEscort = 0; draftGear.Clear(); } }), why == null) },
                });
            }
            // 攤位與分會
            items.Add(Item.H("攤位與分會"));
            items.Add(Item.N($"在外地擺攤（{G.Money(Branches.StallCost)}）可以寄賣素材、道具和裝備，打出知名度後升級成分會（商會 2 級以上）。外地不做即時畫面，每天結帳時結算生意。據點最多 {Branches.MaxOutposts(g)} 個。"));
            foreach (var t in Commerce.Abroad().Where(t => Commerce.CanVisit(g, t)))
            {
                var o = Branches.At(g, t.Id);
                string tid = t.Id;
                if (o == null)
                {
                    var whyS = Branches.WhyNotStall(g, t.Id);
                    items.Add(new Item { Kind = Item.Card, Title = t.Name, Right = "還沒有據點", Dim = true, Btns = new List<Btn> { new Btn($"擺攤（{G.Money(Branches.StallCost)}）", Do(() => Branches.OpenStall(g, tid)), whyS == null) } });
                    continue;
                }
                var (s7, c7, n7) = Branches.Recent(o, 7);
                var last = o.History.Skip(System.Math.Max(0, o.History.Count - 7)).Select(d => G.Money(d.Sales - d.Cost)).ToList();
                var whyU = Branches.WhyNotUpgrade(g, t.Id);
                string key = "closepost:" + t.Id;
                var stock = string.Join("、", o.Stock.Where(kv => kv.Value > 0).Take(6).Select(kv => $"{Commerce.NameOf(kv.Key)} {kv.Value}")) + (o.Gear.Count > 0 ? $"、裝備 {o.Gear.Count} 件" : "");
                items.Add(new Item
                {
                    Kind = Item.Card, Title = $"{t.Name}的{Branches.KindName(o)}", Right = $"知名度 {o.Fame:0}・貨架 {Branches.Count(o)}／{Branches.Cap(o)}",
                    Sub = $"近 7 天：營收 {G.Money(s7)}、開銷 {G.Money(c7)}、賣出 {n7} 件；每天開銷 {G.Money(Branches.DailyCost(o, t))}"
                        + (last.Count > 0 ? $"\n每日盈虧（舊→新）：{string.Join("、", last)}" : "")
                        + $"\n累計：營收 {G.Money(o.TotalSales)}、開銷 {G.Money(o.TotalCost)}"
                        + (stock.Length > 0 ? $"\n貨架：{stock}" : "\n<color=#b3322a>貨架是空的，知名度會慢慢掉。用商隊送貨過來。</color>")
                        + (whyU != null && o.Lv < 3 ? $"\n升級：{whyU}" : ""),
                    Bars = new List<(float, Color)> { ((float)(o.Fame / 100), Theme.Xp) },
                    Btns = new List<Btn>
                    {
                        new Btn(o.Lv == 0 ? $"開分會（{G.Money(Branches.UpgradeCost(o))}）" : $"升級（{G.Money(Branches.UpgradeCost(o))}）", Do(() => Branches.Upgrade(g, tid)), whyU == null && o.Lv < 3),
                        new Btn(Confirm(key, "收掉", "確定收掉？"), Twice(key, () => { Branches.Close(g, tid); m.SaveNow(); })) { Danger = true },
                    },
                });
            }
            // 王都的圖書館：派人去付費讀書（不用買書）
            var solaT = Commerce.Town(Library.Town);
            if (solaT != null && Commerce.CanVisit(g, solaT))
            {
                const int stay = 5;
                items.Add(Item.H("王都的圖書館"));
                items.Add(Item.N($"派冒險者（戰鬥書）或店裡的人（生產、經營書）到王都讀書：單程 {solaT.Days} 天，在王都待 {stay} 天、每天讀一次。花費 {G.Money(Library.Cost(stay))}（盤纏＋每天閱覽費 {G.Money(Library.DayFee)}）。出門期間冒險者不在鎮上，店裡的人的效果暫停。"));
                foreach (var trip in Library.Trips(g))
                    items.Add(new Item { Kind = Item.Card, Title = $"{trip.Name}：讀《{Catalog.Item(trip.Book)?.Name}》", Right = g.Day < trip.Arrive ? $"第 {trip.Arrive} 天到王都" : g.Day < trip.Leave ? $"在王都（讀了 {trip.Reads} 次）" : $"第 {trip.Return} 天回來" });
                var busyL = Core.G.BusyIds(g);
                foreach (var b in Library.LibraryBooks().OrderBy(b => b.Teaches).ThenBy(b => b.Tier))
                {
                    var sk = Catalog.Skill(b.Teaches);
                    bool combat = sk?.Kind == "combat";
                    var who = combat
                        ? g.Members.Where(x => x.Id != Core.G.MasterId && !busyL.Contains(x.Id)).Select(x => (id: x.Id, name: x.Name, hand: false))
                        : g.Hands.Select(x => (id: x.Id, name: x.Name, hand: true));
                    var btns = who.Where(w => Library.WhyNotSend(g, w.id, w.hand, b.Id, stay) == null).Take(5)
                        .Select(w => { int wid = w.id; bool wh = w.hand; string bid = b.Id; return new Btn($"派{w.name}", Do(() => Library.Send(g, wid, wh, bid, stay))); }).ToList();
                    items.Add(new Item
                    {
                        Kind = Item.Card, Title = $"《{b.Name}》", Right = $"{(b.Tier == 1 ? "入門" : b.Tier == 2 ? "進階" : "專精")}・{sk?.Name}",
                        Sub = $"讀完要 {b.ReadCost} 進度，技能最多練到 {Reading.Cap(b)} 級" + (string.IsNullOrEmpty(b.Prereq) ? "" : $"・要先讀完《{Catalog.Item(b.Prereq)?.Name}》") + (btns.Count == 0 ? "\n現在沒有人能去讀這本。" : ""),
                        Btns = btns, Dim = btns.Count == 0,
                    });
                }
            }
            // 其他商會（電腦對手）
            if (g.Rivals != null)
            {
                items.Add(Item.H("其他商會"));
                items.Add(Item.N($"關係 {Rivals.Friendly} 以上互不搶客；{Rivals.Hostile} 以下對方會搞小動作。搶對方的地盤會變差，向對方的主力商品進貨、送禮（{G.Money(Rivals.GiftCost)}，{Rivals.GiftEvery} 天一次）會變好。"));
                foreach (var r in g.Rivals)
                {
                    string rid = r.Id;
                    var whyG = Rivals.WhyNotGift(g, r.Id);
                    items.Add(new Item
                    {
                        Kind = Item.Card, Title = r.Name, Right = $"關係 {r.Rel}",
                        Sub = $"根據地：{Commerce.Town(r.Home)?.Name}・{Rivals.Style(r.Id)}\n據點：{string.Join("、", r.Towns.Select(t => Commerce.Town(t)?.Name))}\n{Rivals.Effects(g, r)}",
                        Bars = new List<(float, Color)> { ((r.Rel + 100) / 200f, r.Rel >= Rivals.Friendly ? Theme.Hp : r.Rel <= Rivals.Hostile ? Theme.Warn : Theme.Bar) },
                        Btns = new List<Btn> { new Btn($"送禮（{G.Money(Rivals.GiftCost)}）", Do(() => Rivals.Gift(g, rid)), whyG == null) },
                    });
                }
            }
            // 報告
            if (c.Reports.Count > 0)
            {
                items.Add(Item.H("商隊報告"));
                foreach (var r in c.Reports.Take(8))
                    items.Add(new Item { Kind = Item.Card, Title = r.Title, Right = Data.DateLabel(r.Day), Sub = string.Join("\n", r.Lines) });
            }
        }

        List<Item> CounterItems()
        {
            var items = new List<Item>();
            bool open = Guild.IsOpen(g);
            items.Add(Item.H("櫃台"));
            items.Add(new Item
            {
                Kind = Item.Card,
                Title = $"營業時間 {g.OpenHour}:00～{g.CloseHour}:00",
                Right = open ? "營業中" : "打烊",
                Sub = $"營業中才會處理收購、招標、登記；打烊時只受理新委託。營業 {Guild.OpenHours(g)} 小時" + (Guild.OpenHours(g) > 12 ? $"<color={Theme.WarnHex}>，超過 12 小時要付加班費</color>" : "") + "。",
                Btns = Edition.Lite ? null : new List<Btn>
                {
                    new Btn("早點開門", Do(() => Guild.SetHours(g, (g.OpenHour + 23) % 24, g.CloseHour)), Guild.WhyNotHours((g.OpenHour + 23) % 24, g.CloseHour) == null),
                    new Btn("晚點開門", Do(() => Guild.SetHours(g, (g.OpenHour + 1) % 24, g.CloseHour)), Guild.WhyNotHours((g.OpenHour + 1) % 24, g.CloseHour) == null),
                    new Btn("早點打烊", Do(() => Guild.SetHours(g, g.OpenHour, (g.CloseHour + 23) % 24)), Guild.WhyNotHours(g.OpenHour, (g.CloseHour + 23) % 24) == null),
                    new Btn("晚點打烊", Do(() => Guild.SetHours(g, g.OpenHour, (g.CloseHour + 1) % 24)), Guild.WhyNotHours(g.OpenHour, (g.CloseHour + 1) % 24) == null),
                },
            });
            foreach (var post in Guild.Posts)
            {
                if (post == Guild.PostLoan && !Features.On(g, Features.Loans)) continue;
                var ws = g.Workers.Where(w => w.Post == post).ToList();
                string who = ws.Count > 0 ? string.Join("、", ws.Select(w => w.Name)) : $"<color={Theme.GoldHex}>沒人負責，公會長在鎮上時兼著做</color>";
                items.Add(new Item { Kind = Item.Card, Title = Guild.PostName(post), Right = $"排隊 {Guild.Queue(g, post)} 件", Sub = $"負責：{who}・每小時處理 {Guild.PostRate(g, post):0.#} 件" });
            }

            if (Features.On(g, Features.Raids))
            {
                var night = g.Workers.Where(w => w.Post == Guild.PostNight).ToList();
                items.Add(new Item
                {
                    Kind = Item.Card, Title = "值夜", Right = night.Count > 0 ? "有人值夜" : "沒人值夜",
                    Sub = (night.Count > 0 ? $"負責：{string.Join("、", night.Select(w => w.Name))}" : $"<color={Theme.WarnHex}>沒人值夜</color>") +
                          $"。打烊時有突襲，有人值夜才能馬上發布緊急委託；沒人值夜要等公會長被叫醒（約 {Raids.WakeHours:0} 小時），這段時間冒險者不會出來迎戰。值夜的工人不顧櫃台，薪水 ×{Guild.NightWageMul}。在「工人」分頁安排。",
                });
            }

            int owed = Guild.Outstanding(g);
            if (Features.On(g, Features.Loans) && !Edition.Lite) items.Add(new Item
            {
                Kind = Item.Card,
                Title = "貸款",
                Right = g.LoansOn ? "開放中" : "暫停",
                Sub = $"冒險者想買裝備但錢不夠時，會到櫃台借差額，之後每天把身上的錢拿一半出來還。利率 {Mathf.RoundToInt((float)(g.LoanRate * 100))}%・單筆上限 {G.Money(g.LoanMax)}\n" +
                      $"借出未還 {G.Money(owed)}・收不回來的累計 {G.Money(g.Stats.BadDebt)}（欠錢的人陣亡或離開就收不回來）",
                Btns = new List<Btn>
                {
                    new Btn(g.LoansOn ? "暫停貸款" : "開放貸款", Do(() => Guild.SetLoan(g, !g.LoansOn, g.LoanRate, g.LoanMax))),
                    new Btn("利率 −5%", Do(() => Guild.SetLoan(g, g.LoansOn, g.LoanRate - 0.05, g.LoanMax)), g.LoanRate > 0.001),
                    new Btn("利率 +5%", Do(() => Guild.SetLoan(g, g.LoansOn, g.LoanRate + 0.05, g.LoanMax)), g.LoanRate < Guild.LoanRateMax - 0.001),
                },
            });
            if (Features.On(g, Features.Loans) && !Edition.Lite)
                items.Add(Item.Row(
                    new Btn("上限 −2,000", Do(() => Guild.SetLoan(g, g.LoansOn, g.LoanRate, g.LoanMax - 50 * Data.K)), g.LoanMax > 0),
                    new Btn("上限 +2,000", Do(() => Guild.SetLoan(g, g.LoansOn, g.LoanRate, g.LoanMax + 50 * Data.K)), g.LoanMax < Guild.LoanMaxCap)));

            return items;
        }

        void WorkerItems(List<Item> items)
        {
            items.Add(Item.H($"工人 {g.Workers.Count}／{Guild.MaxWorkers(g)}"));
            if (g.Workers.Count == 0) items.Add(Item.N("還沒有工人。雇用工人顧櫃台，業務才不會一直排隊。"));
            foreach (var w in g.Workers)
            {
                int wid = w.Id;
                // 依序換崗位（還沒開放的貸款、值夜跳過）
                var posts = Guild.AllPosts.Where(p => (p != Guild.PostLoan || Features.On(g, Features.Loans)) && (p != Guild.PostNight || Features.On(g, Features.Raids))).ToList();
                string next = posts[(posts.IndexOf(w.Post) + 1) % posts.Count];
                string key = "fire:" + w.Id;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = w.Name,
                    Right = $"能力 {new string('★', w.Skill)}{new string('☆', 3 - w.Skill)}",
                    Sub = $"負責{Guild.PostName(w.Post)}・每小時 {Guild.Rate(w):0.#} 件・薪水 {Guild.WageToday(g, w)}／天",
                    Btns = new List<Btn>
                    {
                        new Btn($"改做{Guild.PostName(next)}", Do(() => Guild.Assign(g, wid, next))),
                        new Btn(Confirm(key, "解雇", "確定解雇？"), Twice(key, () => { Guild.Fire(g, wid); m.SaveNow(); })) { Danger = true },
                    },
                });
            }
            if (g.WorkerCands.Count > 0)
            {
                items.Add(Item.H("來應徵的工人"));
                foreach (var c in g.WorkerCands)
                {
                    int cid = c.Id;
                    var why = Guild.WhyNotHire(g, c.Id);
                    items.Add(new Item
                    {
                        Kind = Item.Card,
                        Title = c.Name,
                        Right = $"能力 {new string('★', c.Skill)}{new string('☆', 3 - c.Skill)}",
                        Sub = $"每小時 {Guild.Rate(c):0.#} 件・薪水 {c.Wage}／天" + (why != null ? $"\n<color={Theme.WarnHex}>{why}</color>" : ""),
                        Btns = new List<Btn> { new Btn($"雇用（{G.Money(c.Fee)}）", Do(() => Guild.Hire(g, cid)), why == null) { Primary = true } },
                    });
                }
            }

        }

        void TeamItems(List<Item> items)
        {
            items.Add(Item.H($"冒險團隊（冒險者 {Core.G.HiredCount(g)}/{Core.G.Capacity(g)}）"));
            if (g.Teams.Count == 0) items.Add(Item.N("還沒有冒險團隊。"));
            foreach (var t in g.Teams)
            {
                var q = Guild.QuestOf(g, t);
                var ms = Guild.TeamMembers(g, t);
                bool openT = m.OpenTeam == t.Id;
                int tid = t.Id;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = t.Name,
                    Right = $"{ms.Count} 人・平均 {Guild.TeamLevel(g, t):0.#} 級・信譽 {t.Rep}",
                    Sub = string.Join("、", ms.Select(x => $"{x.Name}（{Data.Classes[x.Cls].Name} {x.Lv}）")) + "\n" + (q != null ? $"正在做：{Txt.Clean(Quests.Title(q))}" : "沒有委託，會去練怪區打怪"),
                    Selected = openT,
                    OnClick = Do(() => m.OpenTeam = openT ? -1 : tid),
                });
                if (!openT) continue;
                foreach (var a in ms)
                {
                    var card = AdvCard(a, Status(a));
                    int id = a.Id;
                    card.Btns = new List<Btn> { new Btn("在地圖上找", () => m.FindUnit(id)) };
                    var other = g.Teams.FirstOrDefault(x => x.Id != t.Id && Guild.WhyNotMove(g, id, x.Id) == null);
                    if (other != null)
                    {
                        int oid = other.Id;
                        card.Btns.Add(new Btn($"換到「{other.Name}」", Do(() => Guild.Move(g, id, oid))));
                    }
                    else if (ms.Count > 1 && Guild.WhyNotMove(g, id, 0) == null) card.Btns.Add(new Btn("自己開一隊", Do(() => Guild.Move(g, id, 0))));
                    if (!Core.G.BusyIds(g).Contains(a.Id))
                    {
                        string key = "dismiss:" + a.Id;
                        card.Btns.Add(new Btn(Confirm(key, "除名", a.Debt > 0 ? $"確定？欠款 {a.Debt} 收不回" : "確定除名？"), Twice(key, () => { Actions.Dismiss(g, id); m.SaveNow(); })) { Danger = true });
                    }
                    items.Add(card);
                }
            }
            items.Add(Item.H("排隊登記的冒險者"));
            if (g.Visitors.Count == 0) items.Add(Item.N("目前沒有冒險者來登記。蓋酒館、提高聲望，或讓公會長張貼招募。地圖上名字前有「？」的就是來登記的人。"));
            items.AddRange(VisitorCards());
        }

        IEnumerable<Item> VisitorCards(int only = -1)
        {
            foreach (var v in g.Visitors.Where(x => only < 0 || x.Id == only))
            {
                var why = Guild.WhyNotRegister(g, v.Id);
                var card = AdvCard(v, $"{Data.Classes[v.Cls].Desc}\n" + (v.TeamName != null ? $"和同伴一起組成「{v.TeamName}」・" : "") + $"登記費 {G.Money(v.Fee)}・待到第 {v.Until} 天" + (why != null ? $"\n<color={Theme.WarnHex}>{why}</color>" : "\n在櫃台排隊，登記崗位會依序處理"));
                int vid = v.Id;
                card.Btns = new List<Btn>
                {
                    new Btn("馬上登記", Do(() =>
                    {
                        Guild.Register(g, vid);
                        if (m.Modal == "unit") m.CloseModal();
                    }), why == null) { Primary = true },
                    new Btn("婉拒", Do(() =>
                    {
                        Guild.Reject(g, vid);
                        if (m.Modal == "unit") m.CloseModal();
                    })) { Danger = true },
                };
                yield return card;
            }
        }

        List<Item> StoreItems(string tab)
        {
            var items = new List<Item>();
            if (tab == "素材") StoreMats(items);
            else if (tab == "生產") StoreShops(items);
            else if (tab == "書架") StoreBooks(items);
            else StorePrices(items);
            return items;
        }

        void StoreMats(List<Item> items)
        {
            items.AddRange(new List<Item>
            {
                Item.N("冒險者在練怪區打到的素材是他們自己的，回鎮上會到櫃台賣給公會；地城遠征帶回的素材直接進倉庫。商店會自動用素材生產商品，冒險者只能買有庫存的東西。礦石同時是蓋建築的材料。"),
                Item.H("素材與收購價"),
            });
            items.Add(Item.N("收購價太低，冒險者賺不到錢、買不起裝備；太高，公會自己划不來。"));
            foreach (var k in Guild.PricedMats(g).ToList())
            {
                string mat = k;
                int price = Guild.PriceOf(g, k);
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"{Data.Mats[k].Name}：倉庫 {Core.G.Get(g.Items, k)}",
                    Right = $"收購價 {price}",
                    Sub = $"參考價值 {Data.Mats[k].Value}・預設收購價 {Guild.DefaultPrice(k)}",
                    Btns = Edition.Lite ? null : new List<Btn>
                    {
                        new Btn("−1", Do(() => Guild.SetPrice(g, mat, price - 1)), price > 0),
                        new Btn("+1", Do(() => Guild.SetPrice(g, mat, price + 1)), price < Data.Mats[mat].Value * 2),
                    },
                });
            }
        }

        void StoreShops(List<Item> items)
        {
            items.Add(Item.H("商店與庫存"));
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
                string status = off ? "暫停生產" : c != null ? $"正在做{Economy.ItemName(c.Item)}（{Mathf.RoundToInt((float)(c.T / Economy.CraftTime(c.Item, lv) * 100))}%）" : Economy.NextCraft(g, sh) != null ? "準備開工" : "缺少素材或庫存已滿";
                var lines = Data.ItemList.Where(i => Data.Recipes[i].Shop == sh).Select(i =>
                {
                    var r = Data.Recipes[i];
                    return $"{r.Name}：" + (r.Lv > lv ? $"需要 {r.Lv} 級商店" : $"庫存 {Economy.StockOf(g, i)}／{Data.StockCap(i, lv)}") + $"・材料 {Txt.Bag(r.Cost)}" + (i == Data.Potion && lv > 1 ? $"（一次做 {Data.CraftYield(i, lv)} 瓶）" : "");
                }).ToList();
                if (Economy.KindsOf(sh).Length > 0 && Catalog.Loaded)
                {
                    // 裝備：能做哪些（材料），貨架上有什麼（品質、稱號、售價）
                    lines.AddRange(Catalog.Data.Items.Where(it => it.Shop == sh && ItemData.GearKinds.Contains(it.Kind)).Select(it =>
                        $"{it.Name}：" + (it.ShopLv > lv ? $"需要 {it.ShopLv} 級商店" : $"材料 {Txt.Bag(Catalog.Recipe(it.Id).Mats)}・{Catalog.Recipe(it.Id).Hours:0} 小時")));
                    var shelf = g.Goods.Where(x => x.Shop == sh).OrderByDescending(x => x.Q).ThenByDescending(x => Catalog.Power(x)).ToList();
                    lines.Add($"貨架 {shelf.Count}／{Economy.GoodsCap(lv)}：" + (shelf.Count == 0 ? "空的" : string.Join("、", shelf.Take(6).Select(x => $"{(x.Q > 0 ? "【" + Catalog.Quality(x.Q).Name + "】" : "")}{Catalog.NameOf(x)} {G.Money(Economy.GearSellPrice(g, x))}")) + (shelf.Count > 6 ? "……" : "")));
                }
                string shop = sh;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"{info.Name}（{lv} 級）",
                    Right = status,
                    Sub = string.Join("\n", lines),
                    Bars = c != null ? new List<(float, Color)> { ((float)(c.T / Economy.CraftTime(c.Item, lv)), Theme.Bar) } : null,
                    Btns = new List<Btn> { new Btn(off ? "恢復生產" : "暫停生產", Do(() => Economy.ToggleCraft(g, shop))) },
                });
                // 這間店的工匠與店長
                foreach (var role in new[] { Hands.Craft, Hands.Manage })
                {
                    var h = Hands.Of(g, sh, role);
                    if (h != null)
                    {
                        int hid = h.Id;
                        string key = "firehand:" + h.Id;
                        items.Add(new Item
                        {
                            Kind = Item.Card, Title = $"{Hands.RoleName(role)}：{h.Name}", Right = $"能力 {new string('★', h.Skill)}{new string('☆', 3 - h.Skill)}",
                            Sub = (role == Hands.Craft ? $"生產快 {h.Skill * 10}%、好品質的機會變高（專長等級 {h.SkillLv}{ExtraStr(h)}）" : $"客人願意多付 {Mathf.RoundToInt((float)((Hands.PriceBonus(g, sh) - 1) * 100))}%") + $"・日薪 {G.Money(h.Wage)}" + StudyText(h.Study),
                            Btns = new List<Btn> { new Btn(Confirm(key, "解雇", "確定解雇？"), Twice(key, () => { Hands.Fire(g, hid); m.SaveNow(); })) { Danger = true } },
                        });
                    }
                    else
                    {
                        var cands = g.HandCands.Where(c => c.Role == role).ToList();
                        items.Add(new Item
                        {
                            Kind = Item.Card, Title = $"{Hands.RoleName(role)}：還沒有", Dim = cands.Count == 0,
                            Sub = cands.Count == 0 ? "目前沒有人應徵（每 4 天換一批）" : string.Join("\n", cands.Select(c => $"{c.Name} {new string('★', c.Skill)}{ExtraStr(c)}・日薪 {G.Money(c.Wage)}・雇用費 {G.Money(c.Fee)}")),
                            Btns = cands.Select(c => { int cid = c.Id; string shop2 = sh; var why = Hands.WhyNotHire(g, c.Id, sh); return new Btn($"雇用{c.Name}", Do(() => Hands.Hire(g, cid, shop2)), why == null); }).ToList(),
                        });
                    }
                }
            }
        }

        /// <summary>工匠的第二專長：「・也會木工 Lv2」</summary>
        static string ExtraStr(ShopHand h) => h.Extra == null ? "" : $"・也會{Catalog.Skill(h.Extra)?.Name ?? h.Extra} Lv{h.ExtraLv}";

        /// <summary>讀書學到的技能與正在讀的書：「\n學會：重擊 2 級\n閱讀《劍術基礎》45/100」</summary>
        static string StudyText(Learning l)
        {
            if (l == null) return "";
            string t = "";
            if (l.Lv.Count > 0) t += "\n學會：" + string.Join("、", l.Lv.Select(kv => $"{Catalog.Skill(kv.Key)?.Name ?? kv.Key} {kv.Value} 級"));
            var b = Catalog.Item(l.Reading);
            if (b != null)
                t += Reading.Finished(l, b) ? $"\n重讀《{b.Name}》中" : $"\n閱讀《{b.Name}》{Mathf.RoundToInt((float)(l.Prog.TryGetValue(b.Id, out var p) ? p : 0))}/{b.ReadCost}";
            return t;
        }

        /// <summary>書架：公會的書、誰在讀、指派閱讀；外地商人帶來的書</summary>
        void StoreBooks(List<Item> items)
        {
            items.Add(Item.N("書放在書架上，鎮上的冒險者（戰鬥技能）和店裡的人（生產、經營技能）每天讀一次。第一次讀完才學會技能，之後重讀可以繼續升級，但越讀收穫越少。"));
            items.Add(Item.H("公會的書架"));
            var shelf = g.Shelf.Where(kv => kv.Value > 0).Select(kv => Catalog.Item(kv.Key)).Where(b => b != null).OrderBy(b => b.Teaches).ThenBy(b => b.Tier).ToList();
            if (shelf.Count == 0) items.Add(Item.N("書架是空的。攻破地城時可能找到書，外地商人與旅行學者也會帶書來。"));
            var away = Core.G.AwayIds(g);
            foreach (var b in shelf)
            {
                var sk = Catalog.Skill(b.Teaches);
                bool combat = sk?.Kind == "combat";
                var readers = combat
                    ? g.Members.Where(x => !away.Contains(x.Id)).Select(x => (name: x.Name, l: x.Study)).ToList()
                    : g.Hands.Select(x => (name: x.Name, l: x.Study)).ToList();
                var now = readers.Where(r => r.l?.Reading == b.Id).Select(r => r.name).ToList();
                string tier = b.Tier == 1 ? "入門" : b.Tier == 2 ? "進階" : "專精";
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"《{b.Name}》×{G.Get(g.Shelf, b.Id)}",
                    Right = $"{tier}・{sk?.Name}",
                    Sub = $"讀完要 {b.ReadCost} 進度，技能最多練到 {Reading.Cap(b)} 級" + (string.IsNullOrEmpty(b.Prereq) ? "" : $"・要先讀完《{Catalog.Item(b.Prereq)?.Name}》")
                        + (now.Count > 0 ? "\n正在讀：" + string.Join("、", now) : ""),
                    Btns = readers.Where(r => r.l != null && r.l.Reading != b.Id && Reading.WhyNotRead(r.l, b, combat) == null).Take(6)
                        .Select(r => { var l = r.l; string id = b.Id; return new Btn($"給{r.name}讀", Do(() => Reading.Assign(g, l, id, combat))); }).ToList(),
                });
            }
            items.Add(Item.H("外地商人帶來的書"));
            int shown = 0;
            foreach (var mer in g.Merchants.Where(x => Merchants.ShopsOf(g, x).Count > 0))
                foreach (var b in Reading.MerchantBooks(g, mer))
                {
                    shown++;
                    int mid = mer.Id;
                    string id = b.Id;
                    var why = Reading.WhyNotBuy(g, mid, id);
                    items.Add(new Item
                    {
                        Kind = Item.Card,
                        Title = $"《{b.Name}》",
                        Right = $"{mer.Name}・{G.Money(Reading.MerchantPrice(b, mer))}",
                        Sub = $"教「{Catalog.Skill(b.Teaches)?.Name}」・書架上已有 {G.Get(g.Shelf, b.Id)} 本（每 7 天換一批）",
                        Btns = new List<Btn> { new Btn("買下", Do(() => Reading.Buy(g, mid, id)), why == null) },
                    });
                }
            if (shown == 0) items.Add(Item.N("現在鎮上沒有帶書來的商人。"));
        }

        void StorePrices(List<Item> items)
        {
            items.Add(Item.H("價格"));
            items.Add(Item.N("調整公會的店的價格（0.6～1.6 倍）。便宜的店客人比較多，但每次賺得少；貴的店客人少，冒險者也要存比較久才買得起裝備。"));
            foreach (var sh in Economy.PricedShops)
            {
                if (Core.G.LevelOf(g, sh) == 0) continue;
                string shop = sh;
                double mul = Economy.PriceMul(g, sh);
                int lv = Core.G.LevelOf(g, sh);
                string example = sh == Data.Tavern ? $"一杯 {G.Money(Economy.TavernCost(g, lv))}" : sh == Data.Inn ? $"住一晚 {G.Money(Economy.InnCost(g, lv))}" : sh == Data.Training ? $"練一次 {G.Money(Economy.TrainingCost(g, lv))}" : sh == Data.Apothecary ? $"藥水一瓶 {G.Money(Economy.PotionCost(g))}" : $"+1 裝備 {G.Money(Economy.GearCost(g, sh, 1))}、+3 裝備 {G.Money(Economy.GearCost(g, sh, 3))}";
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = Data.Buildings[sh].Name,
                    Right = $"價格 ×{mul:0.0}",
                    Sub = $"{example}・來客 ×{Economy.Appeal(g, sh):0.0}",
                    Btns = new List<Btn>
                    {
                        new Btn("降價", Do(() => Economy.SetPrice(g, shop, mul - 0.1)), mul > Economy.PriceMin + 1e-6),
                        new Btn("恢復原價", Do(() => Economy.SetPrice(g, shop, 1)), System.Math.Abs(mul - 1) > 1e-6),
                        new Btn("漲價", Do(() => Economy.SetPrice(g, shop, mul + 0.1)), mul < Economy.PriceMax - 1e-6),
                    },
                });
            }
        }

        string buyMsg, buyMsg2;

        /// <summary>試玩結束與購買完整版</summary>
        List<Item> TrialItems()
        {
            var items = new List<Item>
            {
                Item.H(License.Full ? "已經是完整版" : "試玩到這裡結束"),
                Item.N(License.Full ? "感謝購買！第二章「金秤商會」接著開始。" : "謝謝你玩到這裡！免費版到第一章結束。購買完整版就能繼續第二章到第四章的主線、外來商人、魔物突襲與結局，之後也能一直經營下去" + (Ads.Enabled ? "，而且不再有廣告，每日獎勵直接領取" : "") + "。\n只要購買一次，不會有其他收費；存檔會直接接著玩。", Theme.Fg),
            };
            if (buyMsg != null) items.Add(Item.N(buyMsg, Theme.Warn));
            var btns = new List<Btn>();
            if (!License.Full)
                btns.Add(new Btn($"購買完整版（{Edition.PriceText}）", () =>
                {
                    buyMsg = Edition.Buy() ? null : "購買功能即將開放（上架時接上 Google Play）。";
                    modalDirty = true;
                }) { Primary = true });
            btns.Add(new Btn(License.Full ? "繼續" : "先繼續經營", () => m.CloseModal()));
            items.Add(new Item { Kind = Item.Buttons, Btns = btns });
            return items;
        }

        /// <summary>測試工具：只在編輯器與開發版出現</summary>
        List<Item> DevItems()
        {
            var items = new List<Item> { Item.H("測試工具（正式版不會出現）") };
            items.Add(Item.Row(
                new Btn("艾格爾 +4 萬", Do(() => DevTools.AddGold(g, 1000 * Data.K))),
                new Btn("素材各 +10", Do(() => DevTools.AddMats(g, 10))),
                new Btn("全員升級", Do(() => DevTools.Strengthen(g)))));
            items.Add(Item.Row(new Btn("清除所有成就", Do(() => AchievementKit.ResetAll()))));
            items.Add(Item.Row(
                new Btn("信任 +20", Do(() => DevTools.AddTrust(g, 20))),
                new Btn("聲望 +50", Do(() => DevTools.AddFame(g, 50))),
                new Btn("偵察兵立刻回來", Do(() => DevTools.ScoutsBack(g)))));
            items.Add(Item.Row(
                new Btn("發現下一個地城", Do(() => DevTools.Discover(g))),
                new Btn("攻破下一個地城", Do(() => DevTools.ClearNext(g))),
                new Btn("一小時後突襲", Do(() => DevTools.RaidNow(g)))));
            items.Add(Item.Row(
                new Btn("跳到第一章", Do(() => DevTools.JumpTo(g, 1))),
                new Btn("第二章", Do(() => DevTools.JumpTo(g, 2))),
                new Btn("第三章", Do(() => DevTools.JumpTo(g, 3))),
                new Btn("第四章", Do(() => DevTools.JumpTo(g, 4)))));
            items.Add(Item.N("跳章節會改掉目前這個存檔的進度，建議先換到別的存檔欄位再用。"));
            items.Add(Item.Row(
                new Btn($"模擬手機精簡版：{(PlayerPrefs.GetInt("sim_lite", 0) == 1 ? "開" : "關")}", Do(() => Edition.SetSim("sim_lite", PlayerPrefs.GetInt("sim_lite", 0) != 1))),
                new Btn($"模擬試玩版：{(PlayerPrefs.GetInt("sim_trial", 0) == 1 ? "開" : "關")}", Do(() => Edition.SetSim("sim_trial", PlayerPrefs.GetInt("sim_trial", 0) != 1))),
                new Btn("清除購買紀錄", Do(() => Edition.ResetPurchase()))));
            items.Add(Item.Row(new Btn($"模擬手機廣告：{(PlayerPrefs.GetInt("sim_ads", 0) == 1 ? "開" : "關")}", Do(() => PlayerPrefs.SetInt("sim_ads", PlayerPrefs.GetInt("sim_ads", 0) == 1 ? 0 : 1)))));
            return items;
        }

        /// <summary>領主的信任度與繳稅</summary>
        string TrainingStatus() => !g.Story.Seen.Contains("ch1_end")
            ? $"守兵隊長哈爾德還沒認可公會：冒險者暫時不能使用。"
            : $"冒險者可以付費訓練（每次 {G.Money(Economy.TrainingCost(g, System.Math.Max(1, G.LevelOf(g, Data.Training))))}，錢交給領主），同時最多 {Builders.TrainingSlots(g)} 人" + (g.Story.Flags.Contains("pact") ? "（城防協議：打 7 折、名額變多）。" : "。簽了城防協議會打折、名額變多。");

        /// <summary>領主的建設資金：下一項建設、捐款、提案</summary>
        List<Item> LordFundItems()
        {
            var items = new List<Item>();
            var next = Builders.NextProject(g);
            items.Add(new Item
            {
                Kind = Item.Card, Title = $"領主的建設資金 {G.Money(g.LordFund)}", Right = $"每天 +{G.Money(Builders.FundToday(g))}",
                Sub = (next != null ? $"下一項：{Data.Buildings[next].Name}（{G.Money(Builders.ProjectCost(next))}）—{Data.Buildings[next].Desc(1)}" : "目前沒有要蓋的建設。") +
                      "\n資金來自領主的撥款、民宅的稅與公會繳的稅。捐款可以加快建設，也會讓領主更信任你（每 4,000 艾格爾信任 +1，一天最多 +5）。",
                Btns = Builders.DonateSteps.Select(n => new Btn($"捐 {G.Money(n)}", Do(() => Builders.Donate(g, n)), Builders.WhyNotDonate(g, n) == null)).ToList(),
            });
            var props = Data.LordProjects.Where(id => Builders.WhyNotNeeded(g, id) == null).ToList();
            if (props.Count > 0)
                items.Add(new Item
                {
                    Kind = Item.Card, Title = "向領主提案：先蓋哪一項", Right = g.LordProject != null ? $"已提案：{Data.Buildings[g.LordProject].Name}" : null,
                    Sub = g.Trust < 40 ? $"<color={Theme.WarnHex}>信任度 40 以上，領主才會採納你的提案</color>" : "領主會優先把建設資金用在你提的項目上。",
                    Btns = props.Select(id => { var pid = id; return new Btn(Data.Buildings[id].Name, Do(() => Builders.Propose(g, pid)), Builders.WhyNotPropose(g, id) == null && g.LordProject != id); }).ToList(),
                });
            return items;
        }

        Item LordCard() => new Item
        {
            Kind = Item.Card,
            Title = $"信任度 {Town.TrustInt(g)}",
            Right = Town.TrustLabel(g.Trust),
            Sub = $"昨天繳稅 {G.Money(g.LastTax)}（每天規費 {G.Money(Town.GuildDues)}，加上當天收入的 {Mathf.RoundToInt((float)(Town.TaxRate(g) * 100))}% 營業稅；領主越信任，稅率越低）。\n準時繳稅、完成委託、提高聲望會讓領主更信任你；委託失敗、繳不出稅會讓信任下降。信任度越高，建設申請越容易通過。",
            Bars = new List<(float, Color)> { ((float)(g.Trust / 100), Theme.Bar) },
        };

        List<Item> MasterItems(string tab)
        {
            var items = new List<Item>();
            if (tab == "目標") MasterGoals(items);
            else if (tab == "公會長") MasterSelf(items);
            else if (tab == "成就") AchievementItems(items);
            else if (tab == "報表") ReportBookItems(items);
            else MasterSettings(items);
            return items;
        }

        /// <summary>支線：有人提出的、進行中的、完成的</summary>
        void SideItems(List<Item> items)
        {
            var shown = SideQuests.Defs.Where(d => SideQuests.Status(g, d.Id) != null).ToList();
            if (shown.Count == 0) return;
            items.Add(Item.H("支線"));
            foreach (var d in shown.OrderBy(d => System.Array.IndexOf(new[] { SideQuests.Offered, SideQuests.Active, SideQuests.Done, SideQuests.Failed }, SideQuests.Status(g, d.Id))))
            {
                string st = SideQuests.Status(g, d.Id);
                string id = d.Id;
                var card = new Item { Kind = Item.Card, Title = d.Title, Right = $"{d.Giver}的請求" };
                if (st == SideQuests.Offered)
                {
                    var why = SideQuests.WhyNotAccept(g, d.Id);
                    card.Sub = $"{d.Giver}有事想拜託你。\n獎勵：{d.RewardText}";
                    card.Selected = true;
                    card.Btns = new List<Btn> { new Btn(why ?? "聽聽看（接受）", Do(() => SideQuests.Accept(g, id)), why == null) { Primary = true } };
                }
                else if (st == SideQuests.Active)
                    card.Sub = string.Join("\n", d.Steps.Select(x => (x.Done(g) ? "✔ " : "・") + x.Text(g))) + $"\n獎勵：{d.RewardText}";
                else
                {
                    card.Sub = st == SideQuests.Done ? "已完成" : "沒辦法再進行了";
                    card.Dim = true;
                }
                items.Add(card);
            }
        }

        /// <summary>一個獎勵按鈕（手機免費版看廣告換；買了去除廣告就直接領）</summary>
        Btn BoostBtn(string id, int target = 0)
        {
            var why = Boosts.WhyNot(g, id, target);
            return new Btn(why ?? Ads.RewardLabel(Boosts.Name(g, id)) + $"（剩 {Boosts.Left(g, id)} 次）", () => Ads.Rewarded(() =>
            {
                Boosts.Apply(g, id, target);
                panelDirty = modalDirty = true;
            }), why == null);
        }

        void MasterGoals(List<Item> items)
        {
            if (Ads.BoostsOn)
            {
                items.Add(Item.H(Ads.Removed ? "每日獎勵" : "每日獎勵（看廣告領取）"));
                items.Add(Item.Row(BoostBtn(Boosts.Gold)));
                items.Add(Item.Row(BoostBtn(Boosts.Heal)));
            }
            items.Add(Item.H("目標"));
            var goals = Story.Active(g);
            if (goals.Count == 0) items.Add(Item.N("目前沒有目標。"));
            foreach (var (o, done) in goals) items.Add(new Item { Kind = Item.Card, Title = (done ? "✔ " : "") + o.Text(g), Dim = done, Selected = !done });
            SideItems(items);
            items.Add(Item.H("公會與城鎮"));
            int next = Growth.ToNext(g);
            items.Add(new Item
            {
                Kind = Item.Card,
                Title = $"公會等級 {Growth.Rank(g)}",
                Right = next > 0 ? $"再 {next} 點升級" : "最高等級",
                Sub = $"點數 {Growth.Points(g)}（完成委託 {g.Stats.QuestsDone} 件 ×4、聲望、守住突襲 ×10、攻破地城 ×10）\n同時能受理 {Growth.ActiveMax(g)} 個委託・新委託的報酬 ×{Growth.RewardMul(g):0.00}",
            });
            int stage = Growth.Stage(g);
            items.Add(new Item
            {
                Kind = Item.Card,
                Title = $"霜溪{Growth.Stages[stage]}",
                Right = $"繁榮度 {Growth.Prosperity(g)}",
                Sub = $"民宅、店家、聲望與守住的突襲會讓城鎮繁榮（60 變成鎮、150 變成城）。\n領主最多蓋 {Growth.HouseLimit(g)} 間民宅・冒險者來訪 +{Growth.VisitorBonus(g):P0}" + (stage > 0 ? "・會有新的商人進駐" : ""),
                Bars = new List<(float, Color)> { (Mathf.Clamp01(Growth.Prosperity(g) / 150f), Theme.Good) },
            });
            items.Add(Item.H($"領主 {Town.LordName}"));
            items.Add(LordCard());
            items.AddRange(LordFundItems());
            if (Raids.On(g))
            {
                var whyPact = Raids.WhyNotPact(g);
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = "城防協議",
                    Right = Raids.Pact(g) ? "已簽訂" : "未簽訂",
                    Sub = $"突襲時守兵聽公會長指揮，守兵的戰力 ×1.6。已經守住 {g.RaidsDefended} 次突襲。" + (g.Raid != null && g.Raid.Warned ? $"\n<color={Theme.WarnHex}>下一次突襲：第 {g.Raid.Day} 天晚上 {g.Raid.Hour} 點</color>" : ""),
                    Btns = Raids.Pact(g) ? null : new List<Btn> { new Btn(whyPact ?? "簽訂城防協議", Do(() => Raids.SignPact(g)), whyPact == null) { Primary = true } },
                });
            }
        }

        static string Signed(int n) => (n >= 0 ? "+" : "−") + G.Money(System.Math.Abs(n));

        static string Lines(System.Collections.Generic.Dictionary<string, int> d, string[] order) =>
            string.Join("\n", order.Where(k => d.TryGetValue(k, out var v) && v != 0).Select(k => $"{k}　{G.Money(d[k])}"));

        /// <summary>報表：今天到目前、昨天的帳單、最近 14 天、各店的銷售與客人</summary>
        void ReportBookItems(List<Item> items)
        {
            var t = g.Today;
            if (g.Arrears > 0)
                items.Add(new Item
                {
                    Kind = Item.Card, Title = $"<color={Theme.WarnHex}>欠款 {G.Money(g.Arrears)}</color>", Right = $"第 {g.ArrearsDays}／{Finance.ArrearsDaysMax} 天",
                    Sub = $"付不出來的租金、稅金、維護費記成欠款，每天結算時優先還。連續欠 {Finance.ArrearsDaysMax} 天，或超過 {G.Money(Finance.ArrearsLimit(g))}，公會就會破產" + (g.Hard ? "（嚴格模式：這一局結束）。" : "（一般模式：店被查封、員工離開，從頭再來）。"),
                });
            items.Add(Item.H("今天到目前"));
            items.Add(new Item
            {
                Kind = Item.Card, Title = $"收入 {G.Money(t.TotalIn)}　支出 {G.Money(t.TotalOut)}", Right = Signed(t.Net),
                Sub = "商店、狩獵、櫃台的收入與薪水、稅金在每天結束時結算，這裡先列已經發生的。",
            });
            var last = Books.Last(g, 14);
            if (last.Count == 0)
            {
                items.Add(Item.N("第一天結束後，這裡會出現每天的帳單與趨勢。"));
                return;
            }
            var y = last[last.Count - 1];
            items.Add(Item.H($"昨天（第 {y.Day} 天）的帳單"));
            items.Add(new Item { Kind = Item.Card, Title = $"收入 {G.Money(y.TotalIn)}", Right = Signed(y.Net), Sub = Lines(y.In, Books.InOrder) });
            int tax = y.Out.TryGetValue(Books.Tax, out var tx) ? tx : 0;
            items.Add(new Item
            {
                Kind = Item.Card, Title = $"支出 {G.Money(y.TotalOut)}", Sub = Lines(y.Out, Books.OutOrder) +
                    (tax > 0 ? $"\n<color={Theme.GoldHex}>稅金＝公會規費 {G.Money(Town.GuildDues)}＋營業稅（目前稅率 {Mathf.RoundToInt((float)(Town.TaxRate(g) * 100))}%，領主越信任越低）</color>" : ""),
            });

            // 最近 14 天的淨額
            int max = System.Math.Max(1, last.Max(b => System.Math.Abs(b.Net)));
            items.Add(Item.H($"最近 {last.Count} 天"));
            items.Add(new Item
            {
                Kind = Item.Card, Title = "每天的淨額（收入－支出）", Right = $"合計 {Signed(last.Sum(b => b.Net))}",
                Sub = string.Join("\n", last.Select(b => $"第 {b.Day} 天　{Signed(b.Net)}　金庫 {G.Money(b.GoldEnd)}")),
                Bars = last.Select(b => ((float)System.Math.Abs(b.Net) / max, b.Net >= 0 ? Theme.Good : Theme.Warn)).ToList(),
            });

            // 各店：昨天、近 7 天和再前 7 天比較
            var shops = g.Buildings.Where(b => b.Owner == Data.OwnerGuild && b.Id != Data.Guild && b.Building == 0).Select(b => b.Id).Distinct().ToList();
            if (shops.Count == 0) return;
            items.Add(Item.H("各店的生意"));
            int Sum(System.Collections.Generic.IEnumerable<DayBook> bs, string shop, bool customers) => bs.Sum(b => (customers ? b.Customers : b.Sales).TryGetValue(shop, out var v) ? v : 0);
            var week = Books.Last(g, 7);
            var prev = g.Books.Skip(System.Math.Max(0, g.Books.Count - 14)).Take(System.Math.Max(0, System.Math.Min(7, g.Books.Count - 7))).ToList();
            foreach (var shop in shops)
            {
                int sales = Sum(new[] { y }, shop, false), cust = Sum(new[] { y }, shop, true);
                int w = Sum(week, shop, false), p = Sum(prev, shop, false);
                string trend = prev.Count == 0 ? "" : w > p * 1.1 ? "　比前一週好 ▲" : w < p * 0.9 ? "　比前一週差 ▼" : "　和前一週差不多";
                string hint = cust == 0 ? $"\n<color={Theme.WarnHex}>昨天沒有客人：冒險者太少、價格太高，或沒有貨</color>" : sales < cust * 20 ? $"\n<color={Theme.WarnHex}>客人有來但花得少：可能缺貨或價格太高</color>" : "";
                items.Add(new Item
                {
                    Kind = Item.Card, Title = Data.Buildings[shop].Name, Right = G.Money(sales),
                    Sub = $"昨天客人 {cust} 位・近 7 天銷售 {G.Money(w)}{trend}{hint}",
                });
            }
        }

        void AchievementItems(List<Item> items)
        {
            int have = Achievements.Defs.Count(d => AchievementKit.Has(d.Id));
            items.Add(Item.H($"成就 {have}／{Achievements.Defs.Length}"));
            items.Add(Item.N("成就跟著你，不分存檔欄位；換存檔、開新局都會保留。"));
            // 已達成的排前面
            foreach (var d in Achievements.Defs.OrderBy(d => AchievementKit.Has(d.Id) ? 0 : 1))
            {
                bool got = AchievementKit.Has(d.Id);
                bool hide = d.Hidden && !got;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = (got ? "✔ " : "") + (hide ? "？？？" : d.Name),
                    Sub = hide ? "隱藏成就" : d.Desc,
                    Right = got ? "已達成" : null,
                    Selected = got,
                    Dim = !got,
                });
            }
        }

        void MasterSelf(List<Item> items)
        {
            var l = Core.G.Master(g);
            bool can = Core.G.MasterAvailable(g);
            items.Add(Item.H("公會長"));
            items.Add(AdvCard(l, Status(l) + "\n" + Data.Classes[Data.Master].Desc));
            items.Add(Item.H("公會長要做什麼？"));
            items.Add(Item.N(can ? "效果持續到你改變為止。「練劍」時你也會出城打怪。" : "公會長現在無法行動。"));
            foreach (var kv in Actions.MasterActions)
            {
                string a = kv.Key;
                items.Add(new Item { Kind = Item.Card, Title = kv.Value.Name, Sub = kv.Value.Desc, Selected = g.MasterAction == a, Dim = !can, OnClick = can ? Do(() => Actions.SetMasterAction(g, a)) : null });
            }
            items.Add(Item.H("公會長的裝備"));
            items.Add(Item.N("由金庫出錢、從商店庫存拿；商店等級越高能打造越好的。"));
            var gear = new List<Btn>();
            foreach (var k in new[] { Data.Weapon, Data.Armor })
            {
                var why = Actions.WhyNotMasterGear(g, k);
                int cur = l.GearOf(k);
                string kind = k;
                gear.Add(new Btn(why ?? $"打造 +{cur + 1} {(k == Data.Weapon ? "武器" : "防具")}（{G.Money(Data.GearPrice(cur + 1))}）", Do(() => Actions.MasterGear(g, kind)), why == null));
            }
            items.Add(new Item { Kind = Item.Buttons, Btns = gear });
            items.Add(Item.H("最近發生的事"));
            items.Add(new Item { Kind = Item.Card, Sub = string.Join("\n", g.Log.Skip(Mathf.Max(0, g.Log.Count - 20)).Reverse().Select(Txt.Clean)), SubColor = Theme.Fg });
        }

        void MasterSettings(List<Item> items)
        {
            items.Add(Item.H("怎麼玩？"));
            items.Add(Item.N("・你是霜溪鎮冒險者公會的公會長。土地屬於領主，想蓋或升級建築都要先申請。\n" +
                             "・主線：跟著畫面上方的目標走，追查邊境魔物增加的原因。主線完成後可以一直經營下去。\n" +
                             "・突襲：第三章起魔物會在晚上攻進城鎮；偵察兵可能提前發現。參戰的團隊依貢獻分到領主的獎金。\n" +
                             "・地圖：單指拖曳移動、雙指縮放（電腦用滑鼠拖曳與滾輪）。上方的標籤可以切換到練怪區或正在打的地城。\n" +
                             "・建設：建築有不同的大小與形狀，可以擺在城鎮裡任何空地。冒險者在石板路上走得比較快。\n" +
                             "・冒險者組成團隊登記在公會，沒有薪水：靠委託與賣素材賺錢，再花在鎮上的店。他們會自己逛店、出城打怪，在城外倒下不會死。\n" +
                             "・委託：受理後由櫃台招標，團隊開價投標；也可以指名。委託金扣掉團隊的標價就是公會的收入。\n" +
                             "・櫃台：營業時間內處理收購、招標、登記。雇用工人分配到崗位，處理得比較快。\n" +
                             "・出征：也可以自己編隊派去地城。地城裡的陣亡是永久的；公會長不會死，但會昏迷休養。\n" +
                             "・素材與生產：商店用收購來的素材生產商品，冒險者只能買有庫存的東西。\n" +
                             "・進度會自動存檔。"));
            items.Add(Item.H("其他"));
            items.Add(Item.N($"今天是{Data.DateLabel(g.Day)}（第 {g.Day} 天）。一天的長度（1× 速度時）：{m.DayMinutes} 分鐘"));
            items.Add(Item.Row(new Btn("6 分鐘", Do(() => m.SetDayMinutes(6)), m.DayMinutes != 6), new Btn("7 分鐘", Do(() => m.SetDayMinutes(7)), m.DayMinutes != 7), new Btn("8 分鐘", Do(() => m.SetDayMinutes(8)), m.DayMinutes != 8)));
            items.Add(Item.H("設定"));
            if (!Edition.Purchased && (Edition.Trial || Ads.Enabled))
                items.Add(new Item
                {
                    Kind = Item.Card, Title = "完整版", Right = Edition.PriceText,
                    Sub = "免費版可以玩到第一章結束" + (Ads.Enabled ? "，並且有廣告" : "") + "。一次購買完整版：解鎖第二章之後的全部內容" + (Ads.Enabled ? "，不再出現插頁廣告，每日獎勵直接領取、不用看廣告" : "") + "。",
                    Btns = new List<Btn> { new Btn($"購買（{Edition.PriceText}）", Do(() => buyMsg2 = Edition.Buy() ? "購買完成，謝謝支持！" : "購買功能即將開放（上架時接上 Google Play）。")) { Primary = true } },
                });
            if (buyMsg2 != null) items.Add(Item.N(buyMsg2, Theme.Gold));
            items.Add(new Item
            {
                Kind = Item.Card, Title = "音樂", Right = $"{Mathf.RoundToInt(AudioKit.MusicVolume * 100)}%",
                Btns = new List<Btn> { new Btn("小聲", Do(() => AudioKit.SetMusicVolume(AudioKit.MusicVolume - 0.1f)), AudioKit.MusicVolume > 0.001f), new Btn("大聲", Do(() => AudioKit.SetMusicVolume(AudioKit.MusicVolume + 0.1f)), AudioKit.MusicVolume < 0.999f), new Btn("靜音", Do(() => AudioKit.SetMusicVolume(0))) },
            });
            items.Add(new Item
            {
                Kind = Item.Card, Title = "音效", Right = $"{Mathf.RoundToInt(AudioKit.SfxVolume * 100)}%",
                Btns = new List<Btn> { new Btn("小聲", Do(() => AudioKit.SetSfxVolume(AudioKit.SfxVolume - 0.1f)), AudioKit.SfxVolume > 0.001f), new Btn("大聲", Do(() => AudioKit.SetSfxVolume(AudioKit.SfxVolume + 0.1f)), AudioKit.SfxVolume < 0.999f), new Btn("靜音", Do(() => AudioKit.SetSfxVolume(0))) },
            });
            items.Add(new Item
            {
                Kind = Item.Card, Title = "劇情文字速度", Right = m.TextSpeed <= 20 ? "慢" : m.TextSpeed <= 40 ? "普通" : "快",
                Btns = new List<Btn> { new Btn("慢", Do(() => m.SetTextSpeed(20)), m.TextSpeed != 20), new Btn("普通", Do(() => m.SetTextSpeed(40)), m.TextSpeed != 40), new Btn("快", Do(() => m.SetTextSpeed(90)), m.TextSpeed != 90) },
            });
            var langs = LangKit.Available();
            if (langs.Count > 1)
                items.Add(new Item
                {
                    Kind = Item.Card, Title = "語言 Language", Right = langs.First(l => l.code == Lang.Code).name,
                    Sub = "部分文字要重新開啟遊戲才會換成新的語言。",
                    Btns = langs.Select(l => { var code = l.code; return new Btn(l.name, Do(() => LangKit.Set(code)), code != Lang.Code); }).ToList(),
                });
            items.Add(new Item
            {
                Kind = Item.Card, Title = "文字大小", Sub = "放大清單與劇情對話的文字", Right = UiKit.TextScale >= 1.29f ? "特大" : UiKit.TextScale >= 1.14f ? "大" : "標準",
                Btns = new List<Btn>
                {
                    new Btn("標準", Do(() => m.SetTextScale(1f)), UiKit.TextScale != 1f),
                    new Btn("大", Do(() => m.SetTextScale(1.15f)), UiKit.TextScale != 1.15f),
                    new Btn("特大", Do(() => m.SetTextScale(1.3f)), UiKit.TextScale != 1.3f),
                },
            });
            items.Add(new Item
            {
                Kind = Item.Card, Title = "拍照模式",
                Sub = "隱藏所有介面，可以移動、縮放地圖再拍照。截圖存在：" + GameMain.ShotDir + (Application.isMobilePlatform ? "" : "（電腦版：H 切換拍照模式，F12 隨時截圖）"),
                Btns = new List<Btn> { new Btn("進入拍照模式", () => m.SetPhotoMode(true)) },
            });
            items.Add(Item.H("存檔"));
            items.Add(Item.N("進度會自動存檔（每 5 秒、每天結束、切到背景時）。有三個存檔欄位，換欄位前會先存好目前的進度。"));
            items.Add(new Item
            {
                Kind = Item.Card, Title = "匯出／匯入存檔",
                Sub = "匯出：把目前的存檔變成一串代碼，複製到剪貼簿，也存成檔案（" + GameMain.ExportPath + "）。換手機、備份或回報問題時可以用。\n匯入：讀剪貼簿裡的代碼，蓋掉目前這個存檔欄位（原本的進度會另外備份一份）。",
                Btns = new List<Btn>
                {
                    new Btn("匯出存檔", () => m.ExportSave()),
                    new Btn(Confirm("import", "從剪貼簿匯入", "確定蓋掉目前存檔？"), Twice("import", () => m.ImportSave())) { Danger = true },
                },
            });
            for (int slot = 1; slot <= GameMain.Slots; slot++)
            {
                int sl = slot;
                var info = m.SlotSummary(slot);
                bool cur = slot == m.Slot;
                items.Add(new Item
                {
                    Kind = Item.Card,
                    Title = $"存檔 {slot}" + (cur ? "（目前）" : ""),
                    Sub = info ?? "空的（換過去會開新的一局）",
                    Selected = cur,
                    Btns = cur ? null : new List<Btn> { new Btn(info != null ? "讀取這個存檔" : "在這裡開新局", Do(() => m.SwitchSlot(sl))) },
                });
            }
            if (Application.isEditor || Debug.isDebugBuild) items.AddRange(DevItems());
            if (System.IO.File.Exists(GameMain.ErrorLogPath))
                items.Add(Item.N($"錯誤記錄：{GameMain.ErrorLogPath}\n回報問題時可以附上這個檔案。"));
            items.Add(Item.N("難度：一般＝破產後重整，從頭再來；嚴格＝破產就結束這一局。目前這一局是「" + (g.Hard ? "嚴格" : "一般") + "」。"));
            items.Add(Item.Row(new Btn(Confirm("newGame", "重新開始（一般）", "確定放棄這一局？"), Twice("newGame", () => m.NewGame(false))) { Danger = true }, new Btn(Confirm("newGameHard", "重新開始（嚴格）", "確定放棄這一局？"), Twice("newGameHard", () => m.NewGame(true))) { Danger = true }));
        }

        // ── 對話框 ──
        List<Item> ModalItems()
        {
            switch (m.Modal)
            {
                case "building": return BuildingModal();
                case "unit": return UnitModal();
                case "event": return EventModal();
                case "trial": return TrialItems();
                case "quit": return new List<Item>
                {
                    Item.H("離開遊戲？"),
                    Item.N("進度會自動存檔，下次打開會從這裡繼續。", Theme.Fg),
                    Item.Row(new Btn("離開", () => m.Quit()) { Danger = true }, CloseBtn(m)),
                };
                default: return OverModal();
            }
        }

        static Btn CloseBtn(GameMain m) => new Btn("關閉", () => m.CloseModal());

        List<Item> BuildingModal()
        {
            var b = g.Buildings.FirstOrDefault(x => x.Uid == m.ModalId);
            if (b == null) return new List<Item> { Item.N("這棟建築已經不在了。"), Item.Row(CloseBtn(m)) };
            var info = Data.Buildings[b.Id];
            if (b.Id == Data.Manor)
            {
                var list = new List<Item>
                {
                    Item.H($"{info.Name}"),
                    Item.N($"領主{Town.LordName}住在這裡。鎮上的土地都屬於領地，建設申請在這裡審核。", Theme.Fg),
                    LordCard(),
                };
                list.AddRange(LordFundItems());
                if (g.Applications.Count > 0)
                {
                    list.Add(Item.H("申請中"));
                    foreach (var a in g.Applications) list.Add(PermitCard(a));
                }
                list.Add(Item.Row(CloseBtn(m)));
                return list;
            }
            var bm = Merchants.Of(g, b.Owner);
            if (bm != null)
            {
                int uid0 = b.Uid;
                var w = Merchants.WhyNotBuyout(g, b.Uid);
                return new List<Item>
                {
                    Item.H($"{bm.Name}的{info.Name}（{b.Lv} 級）"),
                    Item.N($"{bm.Title}{bm.Name}的店，價格 ×{bm.PriceMul:0.00}。冒險者在這裡花的錢進商人的口袋" + (bm.Partner ? $"，公會每天分到 {Merchants.PartnerShare:P0}。" : "。"), Theme.Fg),
                    Item.Row(new Btn(w == null ? $"收購（{G.Money(Merchants.BuyoutPrice(g, b))}）" : w, Do(() => Merchants.Buyout(g, uid0)), w == null) { Primary = true }, CloseBtn(m)),
                };
            }
            if (b.Owner != Data.OwnerGuild)
                return new List<Item>
                {
                    Item.H($"{info.Name}（{b.Lv} 級）"),
                    Item.N((b.Building > 0 ? $"施工中，還要 {b.Building} 天。" : "") + Txt.Clean(info.Desc(b.Lv)) + (b.Owner == Data.OwnerResidents ? "\n這是鎮上居民的建築。" : $"\n這是領主{Town.LordName}的建築。") + (b.Id == Data.Training ? "\n" + TrainingStatus() : ""), Theme.Fg),
                    Item.Row(CloseBtn(m)),
                };
            var why = Town.WhyNotApplyUpgrade(g, b.Uid);
            bool hasNext = b.Lv < Data.MaxBuildingLevel;
            var items = new List<Item>
            {
                Item.H($"{info.Name}（{b.Lv} 級）"),
                Item.N((b.Building > 0 ? $"施工中，還要 {b.Building} 天。" : "") + Txt.Clean(info.Desc(b.Building > 0 && b.Lv > 1 ? b.Lv - 1 : b.Lv)) + $"\n維護費 {G.Money(info.Upkeep * b.Lv * Data.K)}／天", Theme.Fg),
            };
            if (b.Id == Data.Weapon || b.Id == Data.Armor || b.Id == Data.Apothecary)
                items.Add(Item.N((b.Id == Data.Apothecary ? string.Join("・", Data.ItemList.Where(i => Data.Recipes[i].Shop == b.Id).Select(i => $"{Data.Recipes[i].Name} 庫存 {Economy.StockOf(g, i)}")) : $"貨架上有 {g.Goods.Count(x => x.Shop == b.Id)} 件裝備") + "\n生產與貨架詳見「倉庫」。"));
            if (b.Owner == Data.OwnerGuild && b.Id != Data.Guild)
            {
                int land = Finance.PlotValue(g, b);
                var whyLand = Finance.WhyNotBuyLand(g, b.Uid);
                int luid = b.Uid;
                items.Add(new Item
                {
                    Kind = Item.Card, Title = b.OwnLand ? "土地：公會所有" : "土地：向領主租用",
                    Right = b.OwnLand ? $"地產稅 {G.Money(Finance.PropertyTaxPerDay(g, b))}／天" : $"租金 {G.Money(Finance.RentPerDay(g, b))}／天",
                    Sub = $"地價 {G.Money(land)}（城鎮越繁榮、越靠近鎮中心越貴）。" + (b.OwnLand ? "" : "買下來之後不用再付租金，改成每季付地價 1% 的地產稅。"),
                    Btns = b.OwnLand ? null : new List<Btn> { new Btn(whyLand == "艾格爾不足" ? $"買下土地（{G.Money(land)}，不足）" : $"買下土地（{G.Money(land)}）", Do(() => Finance.BuyLand(g, luid)), whyLand == null) },
                });
            }
            var pending = g.Applications.FirstOrDefault(a => a.Uid == b.Uid);
            if (pending != null) items.Add(PermitCard(pending));
            else if (hasNext)
            {
                var next = Data.BuildCost(b.Id, b.Lv + 1);
                int need = Data.TrustFor(b.Id, b.Lv + 1);
                items.Add(Item.N($"升到 {b.Lv + 1} 級：{Txt.Clean(info.Desc(b.Lv + 1))}\n{G.Money(next.Gold)}" + (next.Mats > 0 ? $"・礦石 {next.Mats}" : "") + $"・{next.Days} 天・需要信任 {need}（目前 {Town.TrustInt(g)}）" + (why != null ? $"\n<color={Theme.WarnHex}>{why}</color>" : "")));
            }
            else items.Add(Item.N("已經是最高等級。"));
            var btns = new List<Btn>();
            int uid = b.Uid;
            if (Ads.BoostsOn && b.Building > 0) items.Add(Item.Row(BoostBtn(Boosts.Build, b.Uid)));
            if (hasNext && pending == null) btns.Add(new Btn("申請升級", Do(() => Town.ApplyUpgrade(g, uid)), why == null) { Primary = true });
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
                var list = new List<Item> { Item.H("排隊登記的冒險者") };
                list.AddRange(VisitorCards(v.Id));
                list.Add(Item.Row(CloseBtn(m)));
                return list;
            }
            var a = Core.G.Member(g, m.ModalId);
            if (a == null) return new List<Item> { Item.N("這個人已經不在了。"), Item.Row(CloseBtn(m)) };
            var items = new List<Item> { Item.H(Txt.Who(a)), AdvCard(a, Status(a)), Item.N(Data.Classes[a.Cls].Desc) };
            var btns = new List<Btn>();
            int id = a.Id;
            if (!Core.G.BusyIds(g).Contains(a.Id) && (a.Soldier || a.Id == Core.G.MasterId))
                btns.Add(new Btn("編入遠征隊", () =>
                {
                    if (!m.Party.Contains(id) && m.Party.Count < Actions.MaxParty) m.Party.Add(id);
                    m.CloseModal();
                    m.Tabs["quest"] = "遠征";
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
                Item.N($"{G.Money(g.Gold)}・" + (g.Items.Any(kv => kv.Value > 0) ? Txt.Bag(g.Items) : "倉庫是空的")),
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
            var l = Core.G.Master(g);
            return new List<Item>
            {
                Item.H(g.Over.Bankrupt ? "公會破產了" : g.Over.Won ? "邊境迎來和平" : "一年過去了"),
                Item.N(g.Over.Bankrupt ? $"第 {g.Over.Day} 天，公會的欠款再也還不出來。嚴格模式下，這一局到此結束。" : g.Over.Won ? $"你在第 {g.Over.Day} 天打倒了深淵之主。" : $"你攻破了 {g.Cleared}／{Data.Dungeons.Length} 個地城。深淵之門依舊敞開……", Theme.Fg),
                new Item
                {
                    Kind = Item.Card,
                    Sub = $"公會長 {l.Lv} 級・聲望 {g.Fame}・{G.Money(g.Gold)}\n出征 {g.Stats.Expeditions} 次・擊倒魔物 {g.Stats.Kills}・累計收入 {g.Stats.Income}\n公會成員 {Core.G.HiredCount(g)} 人・陣亡 {g.Dead.Count} 人",
                    SubColor = Theme.Fg,
                },
                Item.Row(new Btn("留下來看看", () => { m.OverSeen = true; m.Modal = null; ModalChanged(); }), new Btn("新的一局（一般）", () => m.NewGame(false)) { Primary = true }, new Btn("新的一局（嚴格）", () => m.NewGame(true))),
            };
        }
    }
}
