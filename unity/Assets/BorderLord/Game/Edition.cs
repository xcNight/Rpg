// 版本：電腦版（完整內容、付費下載）與手機版（精簡設定、免費下載、有廣告、玩到第一章；一次購買「完整版」解鎖全部內容並去除廣告）。
// 電腦版也可以另外出試玩版（玩到第一章），用測試工具模擬。
// 購買目前先記在 PlayerPrefs；上架前改成接 Google Play 的應用程式內購買（以商店的購買紀錄為準，換手機也能還原）。
using BorderLord.Core;
using UnityEngine;

namespace BorderLord.App
{
    public static class Edition
    {
        /// <summary>手機精簡版：隱藏需要細調的設定（營業時間、貸款、各素材收購價）。測試工具可以在電腦上模擬</summary>
        public static bool Lite => Application.isMobilePlatform || PlayerPrefs.GetInt("sim_lite", 0) == 1;

        /// <summary>這台裝置買過完整版（解鎖全部內容、去除廣告）</summary>
        public static bool Purchased => PlayerPrefs.GetInt("full_unlocked", 0) == 1;

        /// <summary>試玩版（玩到第一章）：手機免費版還沒購買時；電腦上可以用測試工具模擬</summary>
        public static bool Trial => (Application.isMobilePlatform || PlayerPrefs.GetInt("sim_trial", 0) == 1) && !Purchased;

        /// <summary>完整版的價格（顯示用；實際價格以商店設定為準）</summary>
        public const string PriceText = "NT$ 150";

        /// <summary>把版本狀態告訴核心規則</summary>
        public static void Apply() => License.Full = !Trial;

        /// <summary>
        /// 購買完整版。目前還沒接上 Google Play：在編輯器與開發版直接解鎖，正式版回傳 false（介面顯示「即將開放」）。
        /// </summary>
        public static bool Buy()
        {
            if (!(Application.isEditor || Debug.isDebugBuild)) return false;
            PlayerPrefs.SetInt("full_unlocked", 1);
            Apply();
            return true;
        }

        public static void SetSim(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            Apply();
        }

        public static void ResetPurchase()
        {
            PlayerPrefs.DeleteKey("full_unlocked");
            Apply();
        }
    }
}
