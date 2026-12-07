// 成就的記錄與平台通知：解鎖的成就存在 PlayerPrefs（三個存檔欄位共用）。
// 上架 Steam 時，在 OnUnlock 接上 Steamworks.NET：
//   SteamUserStats.SetAchievement(id); SteamUserStats.StoreStats();
// 並在 Steamworks 後台建立同樣 Id 的成就（名稱、說明照 Core/Achievements.cs）。
using System.Collections.Generic;
using System.Linq;
using BorderLord.Core;
using UnityEngine;

namespace BorderLord.App
{
    public static class AchievementKit
    {
        const string Key = "achievements";
        static HashSet<string> unlocked;

        /// <summary>平台的成就通知（Steam 等）；沒有接就不做事</summary>
        public static System.Action<string> OnUnlock;

        public static HashSet<string> Unlocked
        {
            get
            {
                if (unlocked == null)
                    unlocked = new HashSet<string>(PlayerPrefs.GetString(Key, "").Split(',').Where(s => s.Length > 0 && Achievements.Def(s) != null));
                return unlocked;
            }
        }

        public static bool Has(string id) => Unlocked.Contains(id);

        /// <summary>檢查這一局有沒有新達成的成就；回傳新達成的（介面拿來提示）</summary>
        public static List<AchDef> Check(Game g)
        {
            var got = Achievements.Check(g, Unlocked);
            if (got.Count == 0) return got;
            foreach (var d in got)
            {
                Unlocked.Add(d.Id);
                try
                {
                    OnUnlock?.Invoke(d.Id);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("成就通知失敗：" + e.Message);
                }
            }
            Save();
            return got;
        }

        static void Save()
        {
            PlayerPrefs.SetString(Key, string.Join(",", Unlocked));
            PlayerPrefs.Save();
        }

        /// <summary>測試用：清掉全部成就</summary>
        public static void ResetAll()
        {
            Unlocked.Clear();
            Save();
        }
    }
}
