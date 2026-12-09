// 王國大地圖（第五階段 5d，需求 A-2）：美術音樂工作區的 world.png 上，由遊戲疊上地名、道路、城鎮、商隊與據點。
// 城鎮的位置在 regions.json，其他地名在 map_labels.json；字用霞鶩文楷（Resources/Fonts/LXGWWenKaiTC-Map）。
// 點城鎮看資訊，可以設成商隊的目的地。畫面每 0.5 秒更新一次（商隊會沿著道路移動）。
using System;
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using UnityEngine;
using UnityEngine.UI;

namespace BorderLord.App
{
    public sealed class MapView
    {
        /// <summary>目前看的圖：world 世界地圖（有城鎮圓點與道路）、kingdom 王國地圖（城鎮畫在插圖上，只疊名字）</summary>
        string mapKey = "world";
        readonly RawImage image;
        readonly Button worldBtn, kingdomBtn;
        readonly GameObject root;
        readonly RectTransform map;
        readonly RectTransform overlay;
        readonly Text info, title;
        readonly Button pickBtn;
        readonly Func<Game> game;
        readonly Action<string> onPick;
        static Font mapFont;
        string selected;
        float refreshT;
        bool built;

        public bool Open => root.activeSelf;

        public MapView(Transform parent, Func<Game> game, Action<string> onPick)
        {
            this.game = game;
            this.onPick = onPick;
            var bg = UiKit.Box(parent, new Color(0.08f, 0.05f, 0.02f, 0.94f), "map");
            root = bg.gameObject;
            UiKit.Anchor(bg.rectTransform, 0, 0, 1, 1);

            title = UiKit.Label(root.transform, "王國大地圖", 40, Theme.Light, TextAnchor.MiddleLeft);
            UiKit.Anchor(title.rectTransform, 0, 1, 1, 1, 30, -90, 200, -10);
            UiKit.Shade(title);
            var close = UiKit.Button(root.transform, "關閉", Hide, 32);
            worldBtn = UiKit.Button(root.transform, "世界地圖", () => SetMap("world"), 28);
            UiKit.Anchor(worldBtn.GetComponent<RectTransform>(), 1, 1, 1, 1, -560, -88, -380, -12);
            kingdomBtn = UiKit.Button(root.transform, "王國地圖", () => SetMap("kingdom"), 28);
            UiKit.Anchor(kingdomBtn.GetComponent<RectTransform>(), 1, 1, 1, 1, -370, -88, -190, -12);
            UiKit.Anchor(close.GetComponent<RectTransform>(), 1, 1, 1, 1, -180, -88, -20, -12);

            // 地圖：保持 2048×1280 的比例，放在標題和下方資訊之間
            var holder = UiKit.Rt(UiKit.Node("holder", root.transform));
            UiKit.Anchor(holder, 0, 0, 1, 1, 16, 260, 16, 100);
            var img = UiKit.Node("image", holder).AddComponent<RawImage>();
            image = img;
            map = img.rectTransform;
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 2048f / 1280f;
            LoadTexture();
            overlay = UiKit.Rt(UiKit.Node("overlay", map));
            UiKit.Anchor(overlay, 0, 0, 1, 1);

            // 下方：點到的城鎮資訊
            var box = UiKit.Frame(root.transform, UiKit.BoardSprite, "info");
            UiKit.Anchor(box.rectTransform, 0, 0, 1, 0, 16, 16, 16, 250);
            info = UiKit.Label(box.transform, "點地圖上的城鎮看資訊。", 28, Theme.Fg, TextAnchor.UpperLeft);
            UiKit.Anchor(info.rectTransform, 0, 0, 1, 1, 24, 16, 260, 16);
            pickBtn = UiKit.Button(box.transform, "設成商隊目的地", () => { if (selected != null) { onPick?.Invoke(selected); Hide(); } }, 28, primary: true);
            UiKit.Anchor(pickBtn.GetComponent<RectTransform>(), 1, 0, 1, 0, -250, 20, -20, 110);
            root.SetActive(false);
        }

        static Font MapFont => mapFont != null ? mapFont : (mapFont = Resources.Load<Font>("Fonts/LXGWWenKaiTC-Map") ?? UiKit.Font);

        static bool HasKingdom => Resources.Load<Texture2D>("Art/maps/kingdom") != null;

        void LoadTexture()
        {
            var tex = Resources.Load<Texture2D>("Art/maps/" + mapKey);
            image.texture = tex;
            image.color = tex != null ? Color.white : new Color(0.86f, 0.78f, 0.6f);
        }

        void SetMap(string key)
        {
            if (key == "kingdom" && !HasKingdom) return;
            mapKey = key;
            LoadTexture();
            built = false;
            refreshT = 1;
        }

        public void Show()
        {
            kingdomBtn.gameObject.SetActive(HasKingdom);
            worldBtn.gameObject.SetActive(HasKingdom);
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            built = false;
            refreshT = 1;
        }

        public void Hide() => root.SetActive(false);

        /// <summary>每一幀呼叫：打開時每 0.5 秒重畫疊在地圖上的東西</summary>
        public void Tick()
        {
            if (!Open) return;
            refreshT += Time.unscaledDeltaTime;
            if (refreshT < 0.5f && built) return;
            refreshT = 0;
            var g = game();
            if (g == null) return;
            var size = map.rect.size;
            if (size.x < 10) return; // 版面還沒排好
            Rebuild(g, size);
            built = true;
        }

        /// <summary>折線上走到第 f（0～1）比例的位置</summary>
        static Vector2 Along(List<Vector2> pts, float f)
        {
            float total = 0;
            for (int i = 1; i < pts.Count; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
            float d = Mathf.Clamp01(f) * total;
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector2.Distance(pts[i - 1], pts[i]);
                if (d <= seg || i == pts.Count - 1) return Vector2.Lerp(pts[i - 1], pts[i], seg > 0 ? Mathf.Clamp01(d / seg) : 1);
                d -= seg;
            }
            return pts[pts.Count - 1];
        }

        Vector2 At(double x, double y, Vector2 size) => new Vector2((float)x * size.x, -(float)y * size.y);

        bool World => mapKey == "world";
        /// <summary>城鎮在目前這張圖上的位置；王國地圖上沒有的城鎮回傳 null</summary>
        Vector2? TownAt(TownDef t, Vector2 size) => World ? At(t.X, t.Y, size) : t.Kx is double kx && t.Ky is double ky ? At(kx, ky, size) : (Vector2?)null;

        void Rebuild(Game g, Vector2 size)
        {
            foreach (Transform c in overlay) UnityEngine.Object.Destroy(c.gameObject);
            float k = size.x / 1600f; // 字與圖示跟著地圖大小縮放
            // 道路
            foreach (var r in World ? Commerce.Data.Routes : new List<RouteDef>())
            {
                var a = Commerce.Town(r.A);
                var b = Commerce.Town(r.B);
                if (a == null || b == null) continue;
                bool open = (a.Id == Commerce.Home || Commerce.CanVisit(g, a)) && (b.Id == Commerce.Home || Commerce.CanVisit(g, b));
                // 道路照中途點畫成折線
                var pts = new List<Vector2> { At(a.X, a.Y, size) };
                pts.AddRange(r.Via.Select(v => At(v[0], v[1], size)));
                pts.Add(At(b.X, b.Y, size));
                for (int i = 1; i < pts.Count; i++)
                    Line(pts[i - 1], pts[i], Mathf.Max(2, 4 * k), open ? new Color(0.45f, 0.25f, 0.08f, 0.85f) : new Color(0.35f, 0.3f, 0.25f, 0.35f));
            }
            // 地名
            foreach (var l in MapData.On(mapKey))
            {
                int fs = Mathf.RoundToInt((l.Size == "large" ? 40 : l.Size == "small" ? 20 : 28) * k);
                var col = l.Kind == "sea" ? new Color(0.08f, 0.2f, 0.36f, 1f) : l.Kind == "country" ? new Color(0.25f, 0.1f, 0.03f, 1f) : new Color(0.22f, 0.13f, 0.05f, 1f);
                Text(l.Name, At(l.X, l.Y, size), fs, col, l.Kind == "country");
            }
            // 城鎮
            var c0 = g.Commerce;
            foreach (var t in Commerce.Data.Towns)
            {
                bool home = t.Id == Commerce.Home;
                bool open = home || Commerce.CanVisit(g, t);
                var pp = TownAt(t, size);
                if (pp == null) continue;
                var p = pp.Value;
                // 王國地圖的城鎮畫在插圖上：不畫圓點，只留一塊看不見的可點範圍
                var col = !World ? new Color(1, 1, 1, 0) : home ? new Color(0.95f, 0.75f, 0.2f) : open ? new Color(0.98f, 0.95f, 0.85f) : new Color(0.55f, 0.5f, 0.45f);
                string id = t.Id;
                var dot = UiKit.Box(overlay, col, "town");
                if (World) dot.sprite = UiKit.GlowSprite;
                var rt = dot.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.sizeDelta = World ? new Vector2(46, 46) * Mathf.Max(0.7f, k) * (selected == id ? 1.4f : 1) : new Vector2(120, 100) * Mathf.Max(0.7f, k);
                rt.anchoredPosition = p;
                dot.raycastTarget = true;
                var btn = dot.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() => { selected = id; built = false; refreshT = 1; });
                var post = c0 == null ? null : Branches.At(g, t.Id);
                var rivals = Rivals.In(g, t.Id).Select(r => r.Name.Substring(0, 2)).ToList();
                string mark = (post != null ? (post.Lv == 0 ? "⛺" : "🏠") : "") + (rivals.Count > 0 ? $"［{string.Join("・", rivals)}］" : "");
                int nameSize = Mathf.RoundToInt(26 * Mathf.Max(0.8f, k));
                Text(t.Name, p + new Vector2(0, -34 * Mathf.Max(0.7f, k)), nameSize, open ? new Color(0.2f, 0.1f, 0.03f) : new Color(0.35f, 0.3f, 0.25f), true, anchorTop: true, plate: true);
                // 據點與其他商會的記號用一般字型（地圖字型只有地名的字）
                if (mark.Length > 0) Text(mark, p + new Vector2(0, -34 * Mathf.Max(0.7f, k) - nameSize * 1.3f), Mathf.RoundToInt(nameSize * 0.8f), new Color(0.25f, 0.12f, 0.04f), false, anchorTop: true, mapFont: false);
            }
            // 商隊：沿著霜溪鎮到目的地的直線移動
            if (c0 != null)
            {
                var home = Commerce.Town(Commerce.Home);
                foreach (var cv in c0.Caravans)
                {
                    var t = Commerce.Town(cv.Town);
                    if (t == null || home == null) continue;
                    double f = cv.Phase == "going"
                        ? Math.Min(1, (g.Day + g.Time / Sim.DaySeconds - cv.Departed) / Math.Max(1, cv.Arrive - cv.Departed))
                        : 1 - Math.Min(1, (g.Day + g.Time / Sim.DaySeconds - cv.Arrive) / Math.Max(1, cv.Return - cv.Arrive));
                    // 沿著道路（含中途點）走；路線找不到時走直線
                    var path = Commerce.PathTo(t.Id, !World)?.Select(q => At(q.x, q.y, size)).ToList();
                    if (path == null || path.Count < 2)
                    {
                        var a0 = TownAt(home, size);
                        var b0 = TownAt(t, size);
                        if (a0 == null || b0 == null) continue;
                        path = new List<Vector2> { a0.Value, b0.Value };
                    }
                    var p = Along(path, (float)f);
                    Text("⛵", p + new Vector2(0, 18 * k), Mathf.RoundToInt(34 * Mathf.Max(0.8f, k)), Color.white, true, mapFont: false);
                }
            }
            RefreshInfo(g);
        }

        void RefreshInfo(Game g)
        {
            var t = Commerce.Town(selected);
            pickBtn.gameObject.SetActive(t != null && Commerce.CanVisit(g, t));
            if (t == null)
            {
                info.text = Lang.T("點地圖上的城鎮看資訊。") + (g.Commerce == null ? Lang.T("\n成立白帆商會之後，可以派商隊到其他城鎮。") : "");
                return;
            }
            var lines = new List<string>
            {
                $"<b>{t.Name}</b>（{t.Region}）" + (t.Id == Commerce.Home ? "・公會所在地" : $"・單程 {t.Days} 天・商會 {t.CommerceLv} 級開放・通行稅 {t.Toll:P0}"),
                t.Desc,
            };
            if (t.Wants.Count > 0) lines.Add("缺貨、出價高：" + string.Join("、", t.Wants));
            var sells = Catalog.Loaded ? Catalog.Data.Materials.Where(m => Commerce.Sells(m, t) && m.Regions.Count > 0).Select(m => m.Name).ToList() : new List<string>();
            if (sells.Count > 0) lines.Add("特產：" + string.Join("、", sells));
            var post = Branches.At(g, t.Id);
            if (post != null) lines.Add($"白帆商會的{Branches.KindName(post)}：知名度 {post.Fame:0}、貨架 {Branches.Count(post)}／{Branches.Cap(post)}");
            var rv = Rivals.In(g, t.Id).Select(r => $"{r.Name}（關係 {r.Rel}）").ToList();
            if (rv.Count > 0) lines.Add("其他商會：" + string.Join("、", rv));
            info.text = string.Join("\n", lines.Select(Lang.T));
        }

        /// <summary>
        /// 地圖上的字：水彩底圖深淺不一，字會被吃掉，所以每個字都加一圈較粗、不透明的羊皮紙色光暈；
        /// 城鎮名（plate）另外墊一塊半透明的羊皮紙底
        /// </summary>
        void Text(string s, Vector2 p, int size, Color c, bool bold, bool anchorTop = false, bool mapFont = true, bool plate = false)
        {
            if (plate)
            {
                var bg = UiKit.Box(overlay, new Color(0.99f, 0.95f, 0.84f, 0.88f), "plate");
                var br = bg.rectTransform;
                br.anchorMin = br.anchorMax = new Vector2(0, 1);
                br.pivot = new Vector2(0.5f, anchorTop ? 1 : 0.5f);
                br.sizeDelta = new Vector2(size * (s.Length + 0.8f), size * 1.45f);
                br.anchoredPosition = p + new Vector2(0, anchorTop ? size * 0.12f : 0);
                bg.raycastTarget = false;
            }
            var t = UiKit.Label(overlay, s, size, c, TextAnchor.MiddleCenter);
            if (mapFont) t.font = MapFont;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, anchorTop ? 1 : 0.5f);
            rt.sizeDelta = new Vector2(400, size * (plate ? 1.45f : 2.6f));
            rt.anchoredPosition = p;
            // 光暈：兩層描邊（右下、左上），粗一點、幾乎不透明
            var halo = new Color(1, 0.96f, 0.86f, 0.95f);
            float w = Mathf.Max(2f, size / 14f);
            var o1 = t.gameObject.AddComponent<Outline>();
            o1.effectColor = halo;
            o1.effectDistance = new Vector2(w, -w);
            var o2 = t.gameObject.AddComponent<Outline>();
            o2.effectColor = halo;
            o2.effectDistance = new Vector2(-w, w);
        }

        void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            var img = UiKit.Box(overlay, c, "road");
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 0.5f);
            var d = b - a;
            rt.sizeDelta = new Vector2(d.magnitude, width);
            rt.anchoredPosition = a;
            rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            img.raycastTarget = false;
        }
    }
}
