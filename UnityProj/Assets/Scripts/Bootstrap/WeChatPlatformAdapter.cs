#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using AlloyFramework.UI;
using UnityEngine;
using WeChatWASM;

namespace Game
{
    /// <summary>
    /// 微信小游戏运行时平台适配：让顶部安全区自动避开右上角胶囊按钮。
    /// </summary>
    internal static class WeChatPlatformAdapter
    {
        private const double CAPSULEBOTTOMPADDING = 8.0; // 胶囊按钮下方额外保留的逻辑像素间距。
        private const float MAXTOPINSETRATIO = 0.25f; // 顶部安全区最大占比上限，避免异常数据挤占主区域。

        private static bool m_initialized; // 防止重复注册平台适配回调。

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            if (m_initialized)
            {
                return;
            }
            m_initialized = true;

            // 注册顶部安全区修正委托，使所有挂有 UISafeAreaFitter 的界面自动避让微信胶囊按钮。
            UIScreenAdaptation.SafeAreaAdjuster = AdjustSafeAreaForWeChatCapsule;
        }

        private static Rect AdjustSafeAreaForWeChatCapsule(int screenWidth, int screenHeight, Rect safeArea)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return safeArea;
            }

            try
            {
                WindowInfo windowInfo = WX.GetWindowInfo();
                ClientRect menuRect = WX.GetMenuButtonBoundingClientRect();
                if (windowInfo == null || menuRect == null || windowInfo.windowHeight <= 0.0 || menuRect.bottom <= 0.0)
                {
                    return safeArea;
                }

                // 微信窗口坐标以左上角为原点，转换为 Unity Screen.safeArea（左下角为原点）的顶部保留高度。
                double capsuleBottom = menuRect.bottom + CAPSULEBOTTOMPADDING;
                float topInsetPx = (float)(capsuleBottom / windowInfo.windowHeight * screenHeight);
                float clampedTopInset = Mathf.Clamp(topInsetPx, 0f, screenHeight * MAXTOPINSETRATIO);
                float maxAllowedYMax = screenHeight - clampedTopInset;
                if (safeArea.yMax > maxAllowedYMax)
                {
                    safeArea.yMax = Mathf.Max(safeArea.yMin, maxAllowedYMax);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WeChatPlatform] 获取微信胶囊按钮安全区失败：{exception.Message}");
            }

            return safeArea;
        }
    }
}
#endif
