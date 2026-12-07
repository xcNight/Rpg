// 語言設定：翻譯表放在 Resources/Lang/<代碼>.json（JSON：中文原文 → 翻譯），選的語言存在 PlayerPrefs。
// 新增語言：在 Languages 加一筆，再用 tools/lang/extract.py 產生翻譯表給翻譯的人填。
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using UnityEngine;

namespace BorderLord.App
{
    public static class LangKit
    {
        /// <summary>遊戲支援的語言（代碼、在選單上的名字）</summary>
        public static readonly (string code, string name)[] Languages =
        {
            (Lang.Default, "繁體中文"),
            ("en", "English"),
        };

        /// <summary>有翻譯表（或是預設語言）才列在設定裡</summary>
        public static List<(string code, string name)> Available() =>
            Languages.Where(l => l.code == Lang.Default || Resources.Load<TextAsset>("Lang/" + l.code) != null).ToList();

        /// <summary>遊戲啟動時讀上次選的語言</summary>
        public static void Init() => Apply(PlayerPrefs.GetString("lang", Lang.Default));

        public static void Set(string code)
        {
            PlayerPrefs.SetString("lang", code);
            Apply(code);
        }

        static void Apply(string code)
        {
            if (code == Lang.Default)
            {
                Lang.Use(Lang.Default, null);
                return;
            }
            var asset = Resources.Load<TextAsset>("Lang/" + code);
            var table = asset != null ? Lang.Parse(asset.text) : null;
            if (table == null) Debug.LogWarning($"找不到語言 {code} 的翻譯表，改用中文");
            Lang.Use(code, table);
        }
    }
}
