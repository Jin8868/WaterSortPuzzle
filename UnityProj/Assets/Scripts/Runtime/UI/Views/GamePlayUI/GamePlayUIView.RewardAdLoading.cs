using AlloyFramework;
using Game.WaterSortPuzzle;
using UnityEngine;

namespace Game.UI
{
    public sealed partial class GamePlayUIView
    {
        private const float REWARDADFAKECAP = 0.9f; // 激励视频拉取阶段的默认假进度上限。
        private const float REWARDADFAKEDURATION = 2f; // 拉取阶段从 0 匀速推进到 90% 的默认时长（秒）。
        private const float REWARDADSHOWCAP = 0.99f; // 原生播放器拉起阶段的平滑推进上限，避免提前定在 100%。
        private const float REWARDADSHOWSPEED = 0.9f; // 原生播放器拉起阶段每秒平滑推进速率。

        private IAssetHandle<GameObject> m_rewardAdPopupHandle; // 激励视频加载弹窗预制体资源句柄。
        private AdLoadingUI m_rewardAdPopup; // 从独立预制体实例化的激励视频加载弹窗。
        private float m_rewardAdProgress; // 当前激励视频加载弹窗的显示进度。

        private void ShowRewardAdLoadingOverlay()
        {
            if (!EnsureRewardAdLoadingOverlay())
            {
                return;
            }

            m_rewardAdProgress = 0f;
            m_rewardAdPopup.transform.SetAsLastSibling();
            m_rewardAdPopup.gameObject.SetActive(true);
            m_rewardAdPopup.ResetProgress();
        }

        private void HideRewardAdLoadingOverlay()
        {
            if (m_rewardAdPopup != null && m_rewardAdPopup.gameObject.activeSelf)
            {
                m_rewardAdPopup.gameObject.SetActive(false);
            }
        }

        private void TickRewardAdLoadingOverlay(float deltaTime)
        {
            if (m_rewardAdPopup == null || !m_rewardAdPopup.gameObject.activeSelf)
            {
                return;
            }

            int phase = WaterSortWeChatAds.RewardPhase;
            // 原生视频真正打开时到达 100% 并立即关闭加载弹窗；异常结束时直接关闭。
            if (phase == WaterSortWeChatAds.REWARDPHASEOPENED)
            {
                m_rewardAdProgress = 1f;
                m_rewardAdPopup.SetProgress(m_rewardAdProgress);
                HideRewardAdLoadingOverlay();
                return;
            }

            if (phase == WaterSortWeChatAds.REWARDPHASEIDLE)
            {
                HideRewardAdLoadingOverlay();
                return;
            }

            // 物料就绪、正在拉起原生播放器期间平滑追赶到 99%，不再提前停在 100% 干等。
            if (phase == WaterSortWeChatAds.REWARDPHASELOADED)
            {
                if (deltaTime > 0f && m_rewardAdProgress < REWARDADSHOWCAP)
                {
                    m_rewardAdProgress = Mathf.MoveTowards(
                        m_rewardAdProgress, REWARDADSHOWCAP, deltaTime * REWARDADSHOWSPEED);
                    m_rewardAdPopup.SetProgress(m_rewardAdProgress);
                }
                return;
            }

            // 拉取阶段默认 2 秒内从 0 匀速推进到 90%，未完成则停在 90% 等待就绪。
            if (deltaTime > 0f && m_rewardAdProgress < REWARDADFAKECAP)
            {
                float step = deltaTime * (REWARDADFAKECAP / REWARDADFAKEDURATION);
                m_rewardAdProgress = Mathf.MoveTowards(m_rewardAdProgress, REWARDADFAKECAP, step);
                m_rewardAdPopup.SetProgress(m_rewardAdProgress);
            }
        }

        private bool EnsureRewardAdLoadingOverlay()
        {
            if (m_rewardAdPopup != null)
            {
                return true;
            }

            if (m_rewardAdPopupHandle == null || m_rewardAdPopupHandle.Asset == null)
            {
                Debug.LogWarning("[GamePlayUI] 激励视频加载弹窗预制体尚未就绪：Prefabs/UI/AdLoadingUI/AdLoadingUI");
                return false;
            }

            GameObject instance = Instantiate(m_rewardAdPopupHandle.Asset, transform, false);
            instance.name = m_rewardAdPopupHandle.Asset.name;
            m_rewardAdPopup = instance.GetComponent<AdLoadingUI>();
            if (m_rewardAdPopup == null)
            {
                Destroy(instance);
                Debug.LogWarning("[GamePlayUI] 激励视频加载弹窗预制体缺少 AdLoadingUI 组件。");
                return false;
            }

            m_rewardAdPopup.gameObject.SetActive(false);
            return true;
        }
    }
}
