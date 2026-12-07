// 廣告（只有手機免費版）：
// ・獎勵廣告：玩家自己選擇看，看完拿好處（Core 的 Boosts）。買了完整版的人直接領，不用看。
// ・插頁廣告：只在自然的停頓點（早上結算），每 3 天最多一次、兩次之間至少 4 分鐘；劇情、對話框、突襲中不出現。買了就不再出現。
// 目前還沒接上廣告平台（AdMob）：先顯示「測試用的廣告畫面」幾秒，接上之後換成真的廣告。設計見 docs/ads-plan.md。
using System;
using UnityEngine;

namespace BorderLord.App
{
    public static class Ads
    {
        /// <summary>這個版本有廣告（手機版；電腦上可以用測試工具模擬）</summary>
        public static bool Enabled => Application.isMobilePlatform || PlayerPrefs.GetInt("sim_ads", 0) == 1;

        /// <summary>買了完整版（同時去除廣告）</summary>
        public static bool Removed => Edition.Purchased;

        /// <summary>獎勵功能有沒有開（手機版才有）</summary>
        public static bool BoostsOn => Enabled;

        /// <summary>獎勵按鈕上的字：買了就直接領</summary>
        public static string RewardLabel(string what) => Removed ? $"領取：{what}" : $"看廣告：{what}";

        public const int InterstitialEveryDays = 3;
        public const float InterstitialMinSeconds = 240;
        static float lastInterstitial = -9999;

        /// <summary>播放獎勵廣告，看完才給獎勵；買了完整版就直接給</summary>
        public static void Rewarded(Action onReward)
        {
            if (Removed)
            {
                onReward();
                return;
            }
            // TODO 接上 AdMob 的獎勵廣告：載入失敗時告訴玩家稍後再試，不給獎勵
            GameMain.I.ShowFakeAd("獎勵廣告", 3, onReward);
        }

        /// <summary>換日時呼叫：符合條件才播插頁廣告</summary>
        public static void MaybeInterstitial(int day)
        {
            if (!Enabled || Removed || day % InterstitialEveryDays != 0) return;
            if (Time.unscaledTime - lastInterstitial < InterstitialMinSeconds) return;
            lastInterstitial = Time.unscaledTime;
            // TODO 接上 AdMob 的插頁廣告
            GameMain.I.ShowFakeAd("插頁廣告", 3, null);
        }
    }
}
