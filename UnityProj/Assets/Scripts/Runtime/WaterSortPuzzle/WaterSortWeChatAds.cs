using System.Runtime.InteropServices;

namespace Game.WaterSortPuzzle
{
    internal static class WaterSortWeChatAds
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private const int HINTCAPABILITY = 1; // 提示激励视频能力位。
        private const int INTERSTITIALCAPABILITY = 2; // 插屏能力位。
        private const int BANNERCAPABILITY = 4; // 横幅能力位。
        private const int UNDOCAPABILITY = 8; // 撤销激励视频能力位。
        private const int HINTSLOT = 0; // 网页端桥接使用的提示广告位。
        private const int UNDOSLOT = 1; // 网页端桥接使用的撤销广告位。

        private static readonly int m_capabilities = WaterSortAdCapabilities(); // 当前账号配置且平台支持的广告类型。

        [DllImport("__Internal")] private static extern int WaterSortAdCapabilities();
        [DllImport("__Internal")] private static extern int WaterSortRewardStart(int slot);
        [DllImport("__Internal")] private static extern int WaterSortRewardResult();
        [DllImport("__Internal")] private static extern void WaterSortRewardCancel();
        [DllImport("__Internal")] private static extern void WaterSortAdSelection(int visible);
        [DllImport("__Internal")] private static extern float WaterSortBannerInset(float reservedInset);
        [DllImport("__Internal")] private static extern void WaterSortInterstitial();
        [DllImport("__Internal")] private static extern void WaterSortInterstitialCancel();
        [DllImport("__Internal")] private static extern void WaterSortPrepareGameplayAds();
        [DllImport("__Internal")] private static extern void WaterSortCancelPreparation();
        [DllImport("__Internal")] private static extern int WaterSortInterstitialActive();

        internal static bool HintRewardAvailable => (m_capabilities & HINTCAPABILITY) != 0;
        internal static bool IsInterstitialActive =>
            (m_capabilities & INTERSTITIALCAPABILITY) != 0 && WaterSortInterstitialActive() != 0;
        internal static void PrepareGameplayAds()
        {
            if ((m_capabilities & (HINTCAPABILITY | UNDOCAPABILITY | INTERSTITIALCAPABILITY)) != 0)
                WaterSortPrepareGameplayAds();
        }

        internal static void CancelPreparation()
        {
            if (m_capabilities != 0)
                WaterSortCancelPreparation();
        }

        internal static bool UndoRewardAvailable => (m_capabilities & UNDOCAPABILITY) != 0;
        internal static bool SelectionEnabled => (m_capabilities & BANNERCAPABILITY) != 0;
        internal static float FitBanner(float reservedInset) =>
            SelectionEnabled ? WaterSortBannerInset(reservedInset) : 0f;
        internal static bool BeginHintReward() => HintRewardAvailable && WaterSortRewardStart(HINTSLOT) != 0;
        internal static bool BeginUndoReward() => UndoRewardAvailable && WaterSortRewardStart(UNDOSLOT) != 0;
        internal static int RewardResult => WaterSortRewardResult();
        internal static void CancelReward() => WaterSortRewardCancel();
        internal static void SetSelection(bool visible)
        {
            if (SelectionEnabled)
                WaterSortAdSelection(visible ? 1 : 0);
        }

        internal static void ShowInterstitial()
        {
            if ((m_capabilities & INTERSTITIALCAPABILITY) != 0)
                WaterSortInterstitial();
        }

        internal static void CancelInterstitial()
        {
            if ((m_capabilities & INTERSTITIALCAPABILITY) != 0)
                WaterSortInterstitialCancel();
        }
#else
        internal static bool HintRewardAvailable => false;
        internal static bool IsInterstitialActive => false;
        internal static void PrepareGameplayAds() { }
        internal static void CancelPreparation() { }
        internal static bool UndoRewardAvailable => false;
        internal static bool SelectionEnabled => false;
        internal static float FitBanner(float reservedInset) => 0f;
        internal static bool BeginHintReward() => false;
        internal static bool BeginUndoReward() => false;
        internal static int RewardResult => -1;
        internal static void CancelReward() { }
        internal static void SetSelection(bool visible) { }
        internal static void ShowInterstitial() { }
        internal static void CancelInterstitial() { }
#endif
    }
}
