// 文字工具：Unity 的文字元件畫不出彩色 emoji，所以把核心邏輯訊息裡的 emoji 換成文字或拿掉。
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BorderLord.Core;

namespace BorderLord.App
{
    public static class Txt
    {
        /// <summary>HUD 用的短寫法：12,345 → 1.2萬；10 萬以上不寫小數</summary>
        public static string Short(long n)
        {
            if (System.Math.Abs(n) < 10000) return n.ToString("#,0");
            double w = n / 10000.0;
            return (System.Math.Abs(w) >= 10 ? w.ToString("0") : w.ToString("0.#")) + "萬";
        }

        /// <summary>有意義的圖示換成文字（素材、艾格爾），其餘的 emoji 拿掉</summary>
        static readonly Dictionary<string, string> words = new Dictionary<string, string>
        {
            ["💰"] = "金",
            ["🪨"] = "礦石",
            ["🐾"] = "獸皮",
            ["🌿"] = "藥草",
            ["🦴"] = "骨頭",
            ["💎"] = "魔晶",
        };

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            foreach (var kv in words) s = s.Replace(kv.Key, kv.Value);
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsHighSurrogate(c))
                {
                    i++; // 拿掉補充平面的字元（大多是 emoji）
                    continue;
                }
                if (c == '️' || c == '‍') continue;
                if (c >= '☀' && c <= '➿') continue; // 雜項符號與裝飾符號（⚔ ⚒ ⛏ ❗……）
                if (c >= '⬀' && c <= '⯿') continue; // ⭐ 等
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        /// <summary>素材袋：「礦石 3・獸皮 2」</summary>
        public static string Bag(Dictionary<string, int> bag, string sep = "・") =>
            string.Join(sep, bag.Where(kv => kv.Value > 0).Select(kv => $"{Data.Mats[kv.Key].Name} {kv.Value}"));

        public static string Who(Adventurer m) => m.Id == G.MasterId ? "公會長（你）" : m.Name;

        public static string Pct(double a, double b) => b <= 0 ? "0" : ((int)(a / b * 100)).ToString();
    }
}
