using System.Runtime.InteropServices;

namespace Game.WaterSortPuzzle
{
    internal static class WaterSortWeChatAds
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private static readonly int m_capabilities = WaterSortAdCapabilities(); // 当前账号配置且平台支持的广告类型。
        private static int m_settlements; // 本次启动已结算的局数，首局不展示插屏。
        internal static void RecordSettlement() => m_settlements++;

        [DllImport("__Internal")] private static extern int WaterSortAdCapabilities();
        [DllImport("__Internal")] private static extern int WaterSortRewardStart();
        [DllImport("__Internal")] private static extern int WaterSortRewardResult();
        [DllImport("__Internal")] private static extern void WaterSortRewardCancel();
        [DllImport("__Internal")] private static extern void WaterSortAdSelection(int visible);
        [DllImport("__Internal")] private static extern float WaterSortBannerInset(float reservedInset);
        [DllImport("__Internal")] private static extern void WaterSortInterstitial();

        internal static bool RewardAvailable => (m_capabilities & 1) != 0;
        internal static bool SelectionEnabled => (m_capabilities & 6) != 0;
        internal static float FitBanner(float reservedInset) =>
            (m_capabilities & 4) != 0 ? WaterSortBannerInset(reservedInset) : 0f;
        internal static bool BeginReward() => RewardAvailable && WaterSortRewardStart() != 0;
        internal static int RewardResult => WaterSortRewardResult();
        internal static void CancelReward() => WaterSortRewardCancel();
        internal static void SetSelection(bool visible)
        {
            if (SelectionEnabled) WaterSortAdSelection(visible ? 1 : 0);
        }

        internal static void ShowInterstitial()
        {
            if ((m_capabilities & 2) != 0 && m_settlements > 1) WaterSortInterstitial();
        }
#else
        internal static bool RewardAvailable => false;
        internal static bool SelectionEnabled => false;
        internal static float FitBanner(float reservedInset) => 0f;
        internal static bool BeginReward() => false;
        internal static int RewardResult => -1;
        internal static void CancelReward() { }
        internal static void SetSelection(bool visible) { }
        internal static void ShowInterstitial() { }
        internal static void RecordSettlement() { }
#endif
    }
}
