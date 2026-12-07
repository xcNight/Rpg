// UnityEngine 裡繪圖程式用得到的幾個型別的簡化版（只在預覽工具裡用）。
using System;

namespace UnityEngine
{
    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a)
        {
            this.r = r; this.g = g; this.b = b; this.a = a;
        }
        public static implicit operator Color32(Color c) => new Color32((byte)Math.Round(Math.Clamp(c.r, 0, 1) * 255), (byte)Math.Round(Math.Clamp(c.g, 0, 1) * 255), (byte)Math.Round(Math.Clamp(c.b, 0, 1) * 255), (byte)Math.Round(Math.Clamp(c.a, 0, 1) * 255));
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1)
        {
            this.r = r; this.g = g; this.b = b; this.a = a;
        }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y)
        {
            this.x = x; this.y = y;
        }
    }

    public static class ColorUtility
    {
        public static bool TryParseHtmlString(string s, out Color c)
        {
            c = new Color(0, 0, 0, 1);
            if (string.IsNullOrEmpty(s) || s[0] != '#') return false;
            string h = s.Substring(1);
            if (h.Length == 3) h = $"{h[0]}{h[0]}{h[1]}{h[1]}{h[2]}{h[2]}";
            if (h.Length != 6 && h.Length != 8) return false;
            int v(int i) => Convert.ToInt32(h.Substring(i, 2), 16);
            c = new Color(v(0) / 255f, v(2) / 255f, v(4) / 255f, h.Length == 8 ? v(6) / 255f : 1);
            return true;
        }
    }

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public static float Abs(float v) => Math.Abs(v);
        public static int Abs(int v) => Math.Abs(v);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Clamp(float v, float a, float b) => Math.Clamp(v, a, b);
        public static int Clamp(int v, int a, int b) => Math.Clamp(v, a, b);
        public static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);
        public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Sin(float v) => (float)Math.Sin(v);
        public static float Cos(float v) => (float)Math.Cos(v);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Pow(float a, float b) => (float)Math.Pow(a, b);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float SmoothStep(float a, float b, float t)
        {
            t = Clamp01(t);
            t = -2f * t * t * t + 3f * t * t;
            return b * t + a * (1f - t);
        }
        public static int FloorToInt(float v) => (int)Math.Floor(v);
        public static int CeilToInt(float v) => (int)Math.Ceiling(v);
        public static int RoundToInt(float v) => (int)Math.Round(v);
        public static float Floor(float v) => (float)Math.Floor(v);
        public static float Round(float v) => (float)Math.Round(v);
    }
}
