// 鏡頭與地圖上的輸入：單指（或滑鼠左鍵）拖曳移動、雙指或滾輪縮放、點一下選東西。
// 鋪路模式時單指拖曳改成「畫路」，移動地圖用雙指（電腦用右鍵或中鍵拖曳）。
// 按在介面上的手勢一律不處理。
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BorderLord.App
{
    public sealed class CameraRig
    {
        public readonly Camera Cam;
        public string Scene { get; private set; }
        /// <summary>點一下（世界座標）</summary>
        public Action<Vector3> Tap;
        /// <summary>滑鼠移過去（電腦才有）</summary>
        public Action<Vector3> Hover;
        /// <summary>鋪路模式：手指按下、拖動、放開</summary>
        public Action<Vector3> PaintBegin, Paint;
        public Func<bool> PaintMode = () => false;
        /// <summary>最近一次玩家手動移動鏡頭的時間（地城的自動跟隨會暫停一下）</summary>
        public float LastManual = -99;

        readonly Dictionary<string, (Vector2 pos, float size)> memory = new Dictionary<string, (Vector2, float)>();
        bool gestureOnUi, dragging, painting;
        Vector2 downPos, lastPos;
        float pinchDist;
        const float DragThreshold = 12;

        public CameraRig(Camera cam)
        {
            Cam = cam;
            Cam.orthographic = true;
            Cam.transparencySortMode = TransparencySortMode.CustomAxis;
            Cam.transparencySortAxis = new Vector3(0, 1, 0);
            Cam.clearFlags = CameraClearFlags.SolidColor;
        }

        float Aspect => Mathf.Max(0.1f, Cam.aspect);

        /// <summary>整個場景都看得到的大小（最遠能拉到這裡）</summary>
        float FitSize(string scene)
        {
            var b = WorldView.Bounds(scene);
            return Mathf.Max(b.height / 2, b.width / 2 / Aspect) * 1.02f;
        }
        const float MinSize = 3f;

        public void SetScene(string scene, Vector2? focus = null)
        {
            if (Scene != null) memory[Scene] = (Cam.transform.position, Cam.orthographicSize);
            Scene = scene;
            var b = WorldView.Bounds(scene);
            if (memory.TryGetValue(scene, out var m) && focus == null)
            {
                Cam.orthographicSize = m.size;
                Cam.transform.position = new Vector3(m.pos.x, m.pos.y, -10);
            }
            else
            {
                // 直式螢幕看 12～13 格寬，橫式看 24 格（地城看整個戰場的六成）
                float wantW = BorderLord.Core.Sim.IsDungeon(scene) ? (Aspect < 1 ? 11 : 18) : (Aspect < 1 ? 13 : 24);
                Cam.orthographicSize = wantW / Aspect / 2;
                var c = focus ?? b.center;
                Cam.transform.position = new Vector3(c.x, c.y, -10);
            }
            Cam.backgroundColor = BorderLord.Core.Sim.IsDungeon(scene) ? new Color(0.05f, 0.04f, 0.07f) : BorderLord.Core.Sim.IsField(scene) ? new Color(0.12f, 0.23f, 0.19f) : new Color(0.17f, 0.31f, 0.17f);
            Clamp();
        }

        public void Focus(Vector2 world)
        {
            Cam.transform.position = new Vector3(world.x, world.y, -10);
            Clamp();
        }

        /// <summary>慢慢跟著某個點（地城戰鬥用）</summary>
        public void Follow(Vector2 world, float dt)
        {
            var p = Cam.transform.position;
            float k = Mathf.Min(1, dt * 3);
            Cam.transform.position = new Vector3(p.x + (world.x - p.x) * k, p.y + (world.y - p.y) * k, -10);
            Clamp();
        }

        void Clamp()
        {
            if (Scene == null) return;
            var b = WorldView.Bounds(Scene);
            Cam.orthographicSize = Mathf.Clamp(Cam.orthographicSize, MinSize, FitSize(Scene));
            float hh = Cam.orthographicSize, hw = hh * Aspect;
            var p = Cam.transform.position;
            float x = hw * 2 >= b.width ? b.center.x : Mathf.Clamp(p.x, b.xMin + hw, b.xMax - hw);
            float y = hh * 2 >= b.height ? b.center.y : Mathf.Clamp(p.y, b.yMin + hh, b.yMax - hh);
            Cam.transform.position = new Vector3(x, y, -10);
        }

        Vector3 ToWorld(Vector2 screen)
        {
            var w = Cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10));
            w.z = 0;
            return w;
        }

        void ZoomAt(Vector2 screen, float factor)
        {
            var before = ToWorld(screen);
            Cam.orthographicSize *= factor;
            Clamp();
            var after = ToWorld(screen);
            Cam.transform.position += before - after;
            Clamp();
            LastManual = Time.unscaledTime;
        }

        void Pan(Vector2 screenDelta)
        {
            float unitsPerPixel = Cam.orthographicSize * 2 / Mathf.Max(1, Screen.height);
            Cam.transform.position -= new Vector3(screenDelta.x * unitsPerPixel, screenDelta.y * unitsPerPixel, 0);
            Clamp();
            LastManual = Time.unscaledTime;
        }

        static bool OverUi(int pointerId)
        {
            var es = EventSystem.current;
            return es != null && (pointerId < 0 ? es.IsPointerOverGameObject() : es.IsPointerOverGameObject(pointerId));
        }

        public void Update()
        {
            if (Input.touchSupported && Input.touchCount > 0) UpdateTouch();
            else UpdateMouse();
        }

        void UpdateTouch()
        {
            if (Input.touchCount >= 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                if (gestureOnUi) return;
                float d = Vector2.Distance(a.position, b.position);
                var mid = (a.position + b.position) / 2;
                if (a.phase == TouchPhase.Began || b.phase == TouchPhase.Began || pinchDist <= 0)
                {
                    pinchDist = d;
                    lastPos = mid;
                    dragging = true;
                    painting = false;
                    return;
                }
                if (d > 1) ZoomAt(mid, pinchDist / d);
                Pan(mid - lastPos);
                pinchDist = d;
                lastPos = mid;
                return;
            }
            pinchDist = 0;
            var t = Input.GetTouch(0);
            switch (t.phase)
            {
                case TouchPhase.Began:
                    Down(t.position, OverUi(t.fingerId));
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    Move(t.position, false);
                    break;
                case TouchPhase.Ended:
                    Up(t.position);
                    break;
                case TouchPhase.Canceled:
                    gestureOnUi = true;
                    break;
            }
        }

        void UpdateMouse()
        {
            Vector2 mp = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) Down(mp, OverUi(-1));
            else if (Input.GetMouseButton(0)) Move(mp, false);
            else if (Input.GetMouseButtonUp(0)) Up(mp);
            // 右鍵或中鍵拖曳：一律移動地圖
            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)) lastPos = mp;
            else if ((Input.GetMouseButton(1) || Input.GetMouseButton(2)) && !OverUi(-1))
            {
                Pan(mp - lastPos);
                lastPos = mp;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && !OverUi(-1)) ZoomAt(mp, Mathf.Exp(-wheel * 0.12f));
            if (!Input.GetMouseButton(0) && !OverUi(-1)) Hover?.Invoke(ToWorld(mp));
        }

        void Down(Vector2 p, bool onUi)
        {
            gestureOnUi = onUi;
            dragging = false;
            painting = false;
            downPos = lastPos = p;
            if (onUi) return;
            if (PaintMode())
            {
                painting = true;
                PaintBegin?.Invoke(ToWorld(p));
            }
        }

        void Move(Vector2 p, bool _)
        {
            if (gestureOnUi) return;
            if (painting)
            {
                Paint?.Invoke(ToWorld(p));
                lastPos = p;
                return;
            }
            if (!dragging && Vector2.Distance(p, downPos) > DragThreshold * Mathf.Max(1, Screen.dpi / 160f)) dragging = true;
            if (dragging) Pan(p - lastPos);
            lastPos = p;
        }

        void Up(Vector2 p)
        {
            if (!gestureOnUi && !dragging && !painting) Tap?.Invoke(ToWorld(p));
            dragging = false;
            painting = false;
            gestureOnUi = false;
        }
    }
}
