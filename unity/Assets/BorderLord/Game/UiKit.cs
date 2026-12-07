// 用程式碼建立 uGUI 介面的小工具：字型、文字、按鈕、卡片、捲動清單。不需要 Prefab 或手動拉場景。
// 清單採「先描述、有變化才重建」：每次把要顯示的內容描述成 Item，和上次相同就不動，避免打斷正在點的按鈕。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BorderLord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BorderLord.App
{
    /// <summary>奇幻風配色：羊皮紙上用深棕色的字，木框上用奶油色的字</summary>
    public static class Theme
    {
        // 羊皮紙（面板、卡片）上
        public static readonly Color Fg = new Color32(58, 36, 18, 255);
        public static readonly Color Muted = new Color32(118, 90, 62, 255);
        public static readonly Color Gold = new Color32(122, 58, 16, 255);
        public static readonly Color Warn = new Color32(186, 52, 40, 255);
        public static readonly Color Good = new Color32(61, 122, 50, 255);
        public const string WarnHex = "#b3322a", GoldHex = "#a35a0c", GoodHex = "#3d7a32";
        // 木框（資源列、導覽列、提示列）上
        public static readonly Color Light = new Color32(251, 239, 210, 255);
        public static readonly Color LightMuted = new Color32(210, 187, 146, 255);
        public static readonly Color GoldLight = new Color32(255, 212, 122, 255);
        public const string LightMutedHex = "#d2bb92", GoldLightHex = "#ffd47a", WarnLightHex = "#ff9e7e", GoodLightHex = "#b4e89a";
        public static readonly Color TextDark = new Color32(59, 36, 16, 255);
        public static readonly Color Dim = new Color(0.06f, 0.03f, 0.01f, 0.62f);
        public static readonly Color Hp = new Color32(92, 184, 74, 255);
        public static readonly Color Xp = new Color32(74, 120, 208, 255);
        public static readonly Color Bar = new Color32(224, 160, 48, 255);
    }

    /// <summary>清單裡的一項：標題、說明、卡片或一排按鈕</summary>
    public sealed class Item
    {
        public const string Header = "h", Note = "note", Card = "card", Buttons = "buttons";
        public string Kind;
        public string Title, Right, Sub;
        public Color? SubColor;
        public List<(float ratio, Color color)> Bars;
        public List<Btn> Btns;
        public bool Selected, Dim;
        /// <summary>整張卡片可以點</summary>
        public Action OnClick;

        public static Item H(string t) => new Item { Kind = Header, Title = t };
        public static Item N(string t, Color? c = null) => new Item { Kind = Note, Sub = t, SubColor = c };
        public static Item Row(params Btn[] b) => new Item { Kind = Buttons, Btns = b.ToList() };

        public string Signature()
        {
            var sb = new StringBuilder();
            sb.Append(Kind).Append('|').Append(Title).Append('|').Append(Right).Append('|').Append(Sub).Append('|').Append(SubColor).Append('|');
            sb.Append(Selected).Append(Dim).Append(OnClick != null);
            if (Bars != null) foreach (var b in Bars) sb.Append(Mathf.RoundToInt(b.ratio * 50)).Append(',');
            if (Btns != null) foreach (var b in Btns) sb.Append(b.Label).Append(b.Enabled).Append(b.Primary).Append(b.Danger).Append(';');
            return sb.ToString();
        }
    }

    public sealed class Btn
    {
        public string Label;
        public bool Enabled = true;
        public bool Primary, Danger;
        public Action Act;
        public Btn(string label, Action act, bool enabled = true)
        {
            Label = label;
            Act = act;
            Enabled = enabled;
        }
    }

    public static class UiKit
    {
        static Font font;

        /// <summary>中文字型：用系統內建的（Android 的 Noto Sans CJK、Windows 的微軟正黑體、Mac 的蘋方……）</summary>
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                var prefer = new List<string> { "Noto Sans CJK TC", "Noto Sans TC", "Microsoft JhengHei UI", "Microsoft JhengHei", "PingFang TC", "Heiti TC", "Noto Sans CJK SC", "Noto Sans CJK JP", "Droid Sans Fallback" };
                var names = prefer.Where(installed.Contains).ToList();
                // 找不到常見的中文字型時，挑名字看起來像中日韓字型的
                foreach (var n in installed)
                    if (!names.Contains(n) && (n.Contains("CJK") || n.Contains("Hei") || n.Contains("Han") || n.Contains("Fallback") || n.Contains("Ming")))
                        names.Add(n);
                names.Add("Arial");
                font = Font.CreateDynamicFontFromOSFont(names.ToArray(), 40);
                return font;
            }
        }

        public static RectTransform Rt(GameObject go) => go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();

        public static GameObject Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>設定錨點（0～1）與邊距（像素，左、下、右、上）</summary>
        public static RectTransform Anchor(RectTransform rt, float x0, float y0, float x1, float y1, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = new Vector2(x0, y0);
            rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        public static Image Box(Transform parent, Color c, string name = "box")
        {
            var go = Node(name, parent);
            var img = go.AddComponent<Image>();
            img.color = c;
            return img;
        }

        // ── 程式畫的介面圖（快取） ──
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        static Sprite Nine(string key, Func<UiArt.Nine> make)
        {
            if (sprites.TryGetValue(key, out var sp)) return sp;
            var n = make();
            sp = n.Pix.ToUiSprite(new Vector4(n.L, n.B, n.R, n.T));
            sprites[key] = sp;
            return sp;
        }

        public static Sprite BoardSprite => Nine("board", UiArt.Board);
        public static Sprite WoodSprite => Nine("wood", UiArt.WoodFrame);
        public static Sprite PlankSprite => Nine("plank", UiArt.Plank);
        public static Sprite CardSprite(bool selected) => Nine("card" + selected, () => UiArt.Card(selected));
        public static Sprite ButtonSprite(UiArt.ButtonStyle s) => Nine("btn" + s, () => UiArt.Button(s));
        public static Sprite TrackSprite => Nine("track", UiArt.Track);
        public static Sprite FillSprite => Nine("fill", UiArt.BarFill);
        public static Sprite DividerSprite => Nine("divider", UiArt.Divider);
        public static Sprite HighlightSprite => Nine("highlight", UiArt.Highlight);

        static Sprite Plain(string key, Func<Pix> make, bool smooth)
        {
            if (sprites.TryGetValue(key, out var sp)) return sp;
            var p = make();
            sp = p.ToUiSprite(Vector4.zero, smooth ? 200 : 100, smooth);
            sprites[key] = sp;
            return sp;
        }

        public static Sprite BadgeSprite => Plain("badge", UiArt.Badge, true);
        public static Sprite GlowSprite => Plain("glow", UiArt.Glow, true);
        public static Sprite IconSprite(string name) => Plain("icon:" + name, () => UiArt.Icon(name), false);

        /// <summary>九宮格的框（木框、羊皮紙、卡片……）</summary>
        public static Image Frame(Transform parent, Sprite sprite, string name = "frame")
        {
            var img = Box(parent, Color.white, name);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>像素小圖示（12×12 放大顯示）</summary>
        public static Image Icon(Transform parent, string name, float size)
        {
            var img = Box(parent, Color.white, "icon");
            img.sprite = IconSprite(name);
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            Layout(img.gameObject, size, size);
            return img;
        }

        /// <summary>淺色字加上淡淡的陰影，放在木框上比較清楚</summary>
        public static void Shade(Text t, float alpha = 0.7f)
        {
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.08f, 0.04f, 0.01f, alpha);
            s.effectDistance = new Vector2(2, -2);
        }

        /// <summary>清單與劇情文字的放大倍率（設定裡的「文字大小」；存在 PlayerPrefs）</summary>
        public static float TextScale = 1;
        /// <summary>依文字大小設定放大的字級（只用在會自動調整高度的地方：清單、劇情對話）</summary>
        public static int Fs(int size) => Mathf.RoundToInt(size * TextScale);

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool outline = false)
        {
            var go = Node("text", parent);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            // 介面上的文字在這裡統一翻譯（中文時直接顯示原文）
            t.text = Lang.T(text);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.lineSpacing = 1.1f;
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = new Color(0.1f, 0.05f, 0.02f, 0.9f);
                o.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        static Color TextColor(UiArt.ButtonStyle s) => s == UiArt.ButtonStyle.Gold ? Theme.TextDark : Theme.Light;

        public static UiArt.ButtonStyle StyleOf(bool primary, bool danger) => primary ? UiArt.ButtonStyle.Gold : danger ? UiArt.ButtonStyle.Red : UiArt.ButtonStyle.Wood;

        /// <summary>按鈕：立體的圓角按鈕，按下會縮一下；文字留出按鈕底部的厚度</summary>
        public static Button Button(Transform parent, string text, Action onClick, int size = 34, bool primary = false, bool danger = false)
            => StyledButton(parent, text, onClick, size, StyleOf(primary, danger));

        public static Button StyledButton(Transform parent, string text, Action onClick, int size, UiArt.ButtonStyle style)
        {
            var img = Frame(parent, ButtonSprite(style), "button");
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.62f, 0.6f, 0.58f, 0.8f);
            colors.fadeDuration = 0.06f;
            b.colors = colors;
            img.gameObject.AddComponent<PressFx>();
            var t = Label(img.transform, text, size, TextColor(style), TextAnchor.MiddleCenter);
            Anchor(t.rectTransform, 0, 0, 1, 1, 14, 9, 14, 3);
            if (style != UiArt.ButtonStyle.Gold) Shade(t, 0.55f);
            b.onClick.AddListener(() => AudioKit.Sfx("click"));
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>只有圖示的方形按鈕</summary>
        public static Button IconButton(Transform parent, string icon, Action onClick, UiArt.ButtonStyle style = UiArt.ButtonStyle.Wood, float iconSize = 36)
        {
            var b = StyledButton(parent, "", onClick, 20, style);
            var ic = Icon(b.transform, icon, iconSize);
            var rt = ic.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0, 3);
            return b;
        }

        /// <summary>切換按鈕的樣式（速度鈕、場景標籤的選中狀態）</summary>
        public static void SetButtonStyle(Button b, UiArt.ButtonStyle style)
        {
            b.GetComponent<Image>().sprite = ButtonSprite(style);
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.color = TextColor(style);
        }

        public static void SetButtonText(Button b, string text) => b.GetComponentInChildren<Text>().text = Lang.T(text);

        public static LayoutElement Layout(GameObject go, float prefH = -1, float prefW = -1, float flexW = -1, float minH = -1)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (prefH >= 0) le.preferredHeight = prefH;
            if (prefW >= 0) le.preferredWidth = prefW;
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (minH >= 0) le.minHeight = minH;
            return le;
        }

        public static VerticalLayoutGroup VLayout(GameObject go, int pad = 0, float spacing = 0)
        {
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.spacing = spacing;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HLayout(GameObject go, int pad = 0, float spacing = 0)
        {
            var h = go.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(pad, pad, pad, pad);
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return h;
        }

        /// <summary>一條圓角進度條（血量、經驗、生產進度）；回傳填色的 RectTransform 方便之後更新</summary>
        public static RectTransform Bar(Transform parent, float ratio, Color color, float height = 14)
        {
            var bg = Frame(parent, TrackSprite, "bar");
            bg.raycastTarget = false;
            Layout(bg.gameObject, height);
            var fill = Frame(bg.transform, FillSprite, "fill");
            fill.raycastTarget = false;
            fill.color = color;
            Anchor(fill.rectTransform, 0, 0, Mathf.Clamp01(ratio), 1);
            fill.enabled = ratio > 0.01f;
            return fill.rectTransform;
        }
    }

    /// <summary>可以捲動的清單：Render 時和上次的內容比對，有變化才重建</summary>
    public sealed class ListView
    {
        public readonly RectTransform Root;
        readonly RectTransform content;
        readonly ScrollRect scroll;
        string lastSig;

        public ListView(Transform parent)
        {
            var go = UiKit.Node("list", parent);
            Root = UiKit.Rt(go);
            scroll = go.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40;
            var viewport = UiKit.Node("viewport", go.transform);
            UiKit.Anchor(UiKit.Rt(viewport), 0, 0, 1, 1);
            viewport.AddComponent<RectMask2D>();
            // 讓空白處也能拖曳捲動
            var hit = viewport.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var c = UiKit.Node("content", viewport.transform);
            content = UiKit.Rt(c);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = new Vector2(0, 0);
            content.offsetMax = new Vector2(0, 0);
            var cv = UiKit.VLayout(c, 22, 14);
            cv.padding = new RectOffset(26, 26, 22, 30);
            c.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = UiKit.Rt(viewport);
            scroll.content = content;
        }

        public void ScrollTop()
        {
            content.anchoredPosition = Vector2.zero;
        }

        public void Render(List<Item> items, bool force = false)
        {
            string sig = string.Join("\n", items.Select(i => i.Signature()));
            if (!force && sig == lastSig) return;
            lastSig = sig;
            var keep = content.anchoredPosition;
            for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(content.GetChild(i).gameObject);
            foreach (var it in items) Build(it);
            content.anchoredPosition = keep;
        }

        void Build(Item it)
        {
            switch (it.Kind)
            {
                case Item.Header:
                {
                    var h = UiKit.Node("header", content);
                    var v = UiKit.VLayout(h, 0, 2);
                    v.padding = new RectOffset(4, 0, 12, 0);
                    var t = UiKit.Label(h.transform, it.Title, UiKit.Fs(38), Theme.Gold);
                    t.fontStyle = FontStyle.Bold;
                    var line = UiKit.Frame(h.transform, UiKit.DividerSprite, "divider");
                    line.raycastTarget = false;
                    UiKit.Layout(line.gameObject, 12);
                    return;
                }
                case Item.Note:
                    UiKit.Label(content, it.Sub, UiKit.Fs(30), it.SubColor ?? Theme.Muted);
                    return;
                case Item.Buttons:
                    ButtonRow(content, it.Btns);
                    return;
            }
            // 卡片
            var card = UiKit.Frame(content, UiKit.CardSprite(it.Selected), "card");
            if (it.Dim) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
            var vl = UiKit.VLayout(card.gameObject, 0, 8);
            vl.padding = new RectOffset(26, 26, 20, 26);
            if (it.OnClick != null)
            {
                var b = card.gameObject.AddComponent<Button>();
                var colors = b.colors;
                colors.pressedColor = new Color(0.9f, 0.88f, 0.84f);
                colors.highlightedColor = Color.white;
                b.colors = colors;
                card.gameObject.AddComponent<PressFx>().Pressed = 0.97f;
                var act = it.OnClick;
                b.onClick.AddListener(() => AudioKit.Sfx("click"));
                b.onClick.AddListener(() => act());
            }
            if (it.Title != null || it.Right != null)
            {
                var row = UiKit.Node("title", card.transform);
                UiKit.HLayout(row, 0, 12);
                var t = UiKit.Label(row.transform, it.Title ?? "", UiKit.Fs(35), Theme.Fg);
                t.fontStyle = FontStyle.Bold;
                UiKit.Layout(t.gameObject, flexW: 1);
                if (it.Right != null)
                {
                    var r = UiKit.Label(row.transform, it.Right, UiKit.Fs(27), Theme.Muted, TextAnchor.MiddleRight);
                    UiKit.Layout(r.gameObject, flexW: 0);
                }
            }
            if (!string.IsNullOrEmpty(it.Sub)) UiKit.Label(card.transform, it.Sub, UiKit.Fs(30), it.SubColor ?? Theme.Muted);
            if (it.Bars != null) foreach (var (ratio, color) in it.Bars) UiKit.Bar(card.transform, ratio, color);
            if (it.Btns != null && it.Btns.Count > 0) ButtonRow(card.transform, it.Btns);
        }

        static void ButtonRow(Transform parent, List<Btn> btns)
        {
            var row = UiKit.Node("buttons", parent);
            var h = UiKit.HLayout(row, 0, 14);
            h.childForceExpandWidth = true;
            UiKit.Layout(row, 96);
            foreach (var b in btns)
            {
                var act = b.Act;
                var button = UiKit.Button(row.transform, b.Label, act == null ? null : (Action)(() => act()), 30, b.Primary, b.Danger);
                button.interactable = b.Enabled;
                UiKit.Layout(button.gameObject, flexW: 1);
            }
        }
    }
}
