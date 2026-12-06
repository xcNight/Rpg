// 用程式碼建立 uGUI 介面的小工具：字型、文字、按鈕、卡片、捲動清單。不需要 Prefab 或手動拉場景。
// 清單採「先描述、有變化才重建」：每次把要顯示的內容描述成 Item，和上次相同就不動，避免打斷正在點的按鈕。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace BorderLord.App
{
    public static class Theme
    {
        public static readonly Color Bg = new Color32(25, 27, 34, 255);
        public static readonly Color Card = new Color32(42, 46, 58, 255);
        public static readonly Color CardSel = new Color32(74, 66, 40, 255);
        public static readonly Color Fg = new Color32(236, 233, 225, 255);
        public static readonly Color Muted = new Color32(169, 167, 159, 255);
        public static readonly Color Gold = new Color32(240, 198, 116, 255);
        public static readonly Color Warn = new Color32(255, 138, 128, 255);
        public static readonly Color Good = new Color32(127, 217, 154, 255);
        public static readonly Color Btn = new Color32(60, 66, 82, 255);
        public static readonly Color BtnPrimary = new Color32(240, 198, 116, 255);
        public static readonly Color Overlay = new Color32(18, 20, 28, 215);
        public static readonly Color Hp = new Color32(95, 209, 111, 255);
        public static readonly Color Xp = new Color32(143, 162, 240, 255);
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

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft, bool outline = false)
        {
            var go = Node("text", parent);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            if (outline)
            {
                var o = go.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.85f);
                o.effectDistance = new Vector2(2, -2);
            }
            return t;
        }

        public static Button Button(Transform parent, string text, Action onClick, int size = 34, bool primary = false, bool danger = false)
        {
            var img = Box(parent, primary ? Theme.BtnPrimary : Theme.Btn, "button");
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(1, 1, 1, 0.4f);
            b.colors = colors;
            var t = Label(img.transform, text, size, primary ? new Color32(30, 28, 22, 255) : danger ? Theme.Warn : Theme.Fg, TextAnchor.MiddleCenter);
            Anchor(t.rectTransform, 0, 0, 1, 1, 12, 4, 12, 4);
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static void SetButtonText(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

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

        /// <summary>一條進度條（血量、經驗、生產進度）</summary>
        public static void Bar(Transform parent, float ratio, Color color, float height = 12)
        {
            var bg = Box(parent, new Color(1, 1, 1, 0.12f), "bar");
            Layout(bg.gameObject, height);
            var fill = Box(bg.transform, color, "fill");
            Anchor(fill.rectTransform, 0, 0, Mathf.Clamp01(ratio), 1);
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
            UiKit.VLayout(c, 24, 16);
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
                    var t = UiKit.Label(content, it.Title, 38, Theme.Gold);
                    t.fontStyle = FontStyle.Bold;
                    return;
                }
                case Item.Note:
                    UiKit.Label(content, it.Sub, 30, it.SubColor ?? Theme.Muted);
                    return;
                case Item.Buttons:
                    ButtonRow(content, it.Btns);
                    return;
            }
            // 卡片
            var card = UiKit.Box(content, it.Selected ? Theme.CardSel : Theme.Card, "card");
            if (it.Dim) card.color = new Color(card.color.r, card.color.g, card.color.b, 0.55f);
            UiKit.VLayout(card.gameObject, 22, 8);
            if (it.OnClick != null)
            {
                var b = card.gameObject.AddComponent<Button>();
                var act = it.OnClick;
                b.onClick.AddListener(() => act());
            }
            if (it.Title != null || it.Right != null)
            {
                var row = UiKit.Node("title", card.transform);
                UiKit.HLayout(row, 0, 12);
                var t = UiKit.Label(row.transform, it.Title ?? "", 34, it.Dim ? Theme.Muted : Theme.Fg);
                t.fontStyle = FontStyle.Bold;
                UiKit.Layout(t.gameObject, flexW: 1);
                if (it.Right != null)
                {
                    var r = UiKit.Label(row.transform, it.Right, 28, Theme.Muted, TextAnchor.MiddleRight);
                    UiKit.Layout(r.gameObject, flexW: 0);
                }
            }
            if (!string.IsNullOrEmpty(it.Sub)) UiKit.Label(card.transform, it.Sub, 29, it.SubColor ?? Theme.Muted);
            if (it.Bars != null) foreach (var (ratio, color) in it.Bars) UiKit.Bar(card.transform, ratio, color);
            if (it.Btns != null && it.Btns.Count > 0) ButtonRow(card.transform, it.Btns);
        }

        static void ButtonRow(Transform parent, List<Btn> btns)
        {
            var row = UiKit.Node("buttons", parent);
            var h = UiKit.HLayout(row, 0, 14);
            h.childForceExpandWidth = true;
            UiKit.Layout(row, 92);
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
