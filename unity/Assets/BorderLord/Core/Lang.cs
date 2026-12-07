// 多語言：用「繁體中文原文」當作查詢的鍵，查不到翻譯就顯示原文，所以可以一段一段慢慢翻。
//
// 翻譯表是 JSON：{ "中文原文": "翻譯", ... }，空字串代表還沒翻（會顯示中文）。
// 有變數的句子用 {0}、{1} 當作佔位：
//   "金幣 {0}": "Gold {0}"
//   "{0}和{1}為了戰利品吵了起來。": "{0} and {1} are fighting over the loot."
// 顯示時整句比對，佔位的部分（名字、數字）會再查一次翻譯。多行的文字找不到整段時，會一行一行翻。
// 翻譯表放在 Resources/Lang/<語言代碼>.json；用 tools/lang/extract.py 把程式裡的中文字串補進翻譯表。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace BorderLord.Core
{
    public static class Lang
    {
        public const string Default = "zh-TW";
        public static string Code { get; private set; } = Default;

        static Dictionary<string, string> exact;
        static List<(Regex re, string to, int holes)> templates;
        static Dictionary<string, string> cache;

        /// <summary>目前是不是原文（不用查表）</summary>
        public static bool IsDefault => exact == null;

        /// <summary>切換語言；table 是 null 或語言是預設時回到中文</summary>
        public static void Use(string code, IDictionary<string, string> table)
        {
            if (code == null || code == Default || table == null)
            {
                Code = Default;
                exact = null;
                templates = null;
                cache = null;
                return;
            }
            Code = code;
            exact = new Dictionary<string, string>();
            templates = new List<(Regex, string, int)>();
            cache = new Dictionary<string, string>();
            // 佔位越少、固定的字越多的句子越優先（比較精確）
            foreach (var kv in table.Where(kv => !string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                                    .OrderByDescending(kv => Regex.Replace(kv.Key, @"\{\d+\}", "").Length))
            {
                if (!Regex.IsMatch(kv.Key, @"\{\d+\}"))
                {
                    exact[kv.Key] = kv.Value;
                    continue;
                }
                var pattern = new StringBuilder("^");
                int holes = 0;
                foreach (var part in Regex.Split(kv.Key, @"(\{\d+\})"))
                {
                    var m = Regex.Match(part, @"^\{(\d+)\}$");
                    if (m.Success)
                    {
                        pattern.Append($"(?<g{m.Groups[1].Value}>.+?)");
                        holes++;
                    }
                    else pattern.Append(Regex.Escape(part));
                }
                pattern.Append("$");
                try
                {
                    templates.Add((new Regex(pattern.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant), kv.Value, holes));
                }
                catch (ArgumentException)
                {
                    // 同一個佔位出現兩次等寫法錯誤的句子：跳過
                }
            }
        }

        /// <summary>讀 JSON 翻譯表；格式不對回傳 null。以底線開頭的區塊（例如 "_extra"）裡的句子也會讀進來</summary>
        public static Dictionary<string, string> Parse(string json)
        {
            try
            {
                var root = Newtonsoft.Json.Linq.JObject.Parse(json);
                var o = new Dictionary<string, string>();
                foreach (var p in root.Properties())
                {
                    if (p.Value.Type == Newtonsoft.Json.Linq.JTokenType.String) o[p.Name] = (string)p.Value;
                    else if (p.Name.StartsWith("_") && p.Value is Newtonsoft.Json.Linq.JObject sub)
                        foreach (var q in sub.Properties())
                            if (q.Value.Type == Newtonsoft.Json.Linq.JTokenType.String && !o.ContainsKey(q.Name)) o[q.Name] = (string)q.Value;
                }
                return o;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>翻譯一段文字（找不到就回傳原文）</summary>
        public static string T(string s) => IsDefault || string.IsNullOrEmpty(s) ? s : Lookup(s, 0);

        /// <summary>先翻譯樣板再填入變數：Lang.F("金幣 {0}", n)</summary>
        public static string F(string template, params object[] args) => string.Format(T(template), args);

        static string Lookup(string s, int depth)
        {
            if (cache.TryGetValue(s, out var hit)) return hit;
            string r = Translate(s, depth);
            if (cache.Count > 20000) cache.Clear();
            cache[s] = r;
            return r;
        }

        static string Translate(string s, int depth)
        {
            if (exact.TryGetValue(s, out var e)) return e;
            if (depth < 3)
            {
                foreach (var (re, to, holes) in templates)
                {
                    var m = re.Match(s);
                    if (!m.Success) continue;
                    var outp = to;
                    for (int i = 0; i < 10; i++)
                    {
                        var grp = m.Groups["g" + i];
                        if (!grp.Success) continue;
                        outp = outp.Replace("{" + i + "}", Lookup(grp.Value, depth + 1));
                    }
                    return outp;
                }
                // 多行：一行一行翻
                if (s.IndexOf('\n') >= 0)
                {
                    var lines = s.Split('\n');
                    if (lines.Length > 1) return string.Join("\n", lines.Select(l => l.Length == 0 ? l : Lookup(l, depth + 1)));
                }
            }
            return s;
        }
    }
}
