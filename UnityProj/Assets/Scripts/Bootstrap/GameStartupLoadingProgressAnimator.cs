using AlloyFramework;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>在业务侧平滑驱动启动 Loading 进度条：前 85% 匀速推进，最后 15% 由真实启动阶段驱动。</summary>
    public sealed class GameStartupLoadingProgressAnimator : MonoBehaviour
    {
        private const float FAKEPROGRESSCAP = 0.85f; // 假进度匀速推进的上限。
        private const float FAKEPROGRESSSPEED = 0.6f; // 假进度每秒匀速推进的速率。
        private const float REALPROGRESSWEIGHT = 0.15f; // 留给真实启动逻辑的尾部进度权重。
        private const float FINALPROGRESSSPEED = 1.2f; // 尾部真实进度的平滑追赶速率。

        [SerializeField]
        private Slider m_progressSlider; // 启动界面的进度条组件。
        [SerializeField]
        private Text m_percentText; // 进度条上显示的醒目百分比文本。

        private Canvas m_canvas; // 挂载在根节点上的启动画布。
        private int m_lastLoadingRound = -1; // 最近一次处理的启动轮次。
        private int m_lastDisplayedPercent = -1; // 上次写入的整型百分比，避免同值重复分配字符串。
        private float m_fakeProgress; // 匀速递增的假进度值。
        private float m_realProgress; // 单调递增的真实启动阶段进度。
        private float m_displayedProgress; // 当前展示给进度条的平滑进度。

        private void Awake()
        {
            m_canvas = GetComponent<Canvas>();
            if (m_progressSlider == null)
            {
                m_progressSlider = GetComponentInChildren<Slider>(true);
            }
        }

        private void LateUpdate()
        {
            if (m_progressSlider == null) return;
            StartupLoadingSnapshot snapshot = StartupLoading.Snapshot;
            if (snapshot == null) return;

            // 新一轮启动开始时重置进度状态。
            if (snapshot.Round != m_lastLoadingRound)
            {
                m_lastLoadingRound = snapshot.Round;
                m_lastDisplayedPercent = -1;
                m_fakeProgress = 0f;
                m_realProgress = 0f;
                m_displayedProgress = 0f;
            }

            // 读取框架公开的真实启动快照，并保证尾部真实进度单调递增。
            m_realProgress = Mathf.Max(m_realProgress, MapRealProgress(snapshot));
            if (snapshot.Stage == EStartupLoadingStage.Completed)
            {
                m_fakeProgress = FAKEPROGRESSCAP;
                m_displayedProgress = 1f;
                ApplyDisplayedProgress();
                return;
            }

            // 启动画布可见且无错误时，前 85% 匀速推进，最后 15% 交给真实进度。
            bool isCanvasVisible = m_canvas == null || m_canvas.enabled;
            if (isCanvasVisible && snapshot.IsVisible && StartupLoading.Error == null)
            {
                AdvanceProgress(Time.unscaledDeltaTime);
            }

            // 在 LateUpdate 统一写回，覆盖框架本帧直接写入的瞬时步骤进度。
            ApplyDisplayedProgress();
        }

        private void ApplyDisplayedProgress()
        {
            m_progressSlider.SetValueWithoutNotify(m_displayedProgress);
            if (m_percentText == null) return;
            int percent = Mathf.Clamp(Mathf.RoundToInt(m_displayedProgress * 100f), 0, 100);
            if (percent == m_lastDisplayedPercent) return;
            m_lastDisplayedPercent = percent;
            m_percentText.text = $"{percent}%";
        }

        private void AdvanceProgress(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (m_fakeProgress < FAKEPROGRESSCAP)
            {
                m_fakeProgress = Mathf.MoveTowards(m_fakeProgress, FAKEPROGRESSCAP, deltaTime * FAKEPROGRESSSPEED);
                m_displayedProgress = Mathf.Max(m_displayedProgress, m_fakeProgress);
                return;
            }

            float targetProgress = Mathf.Clamp01(FAKEPROGRESSCAP + m_realProgress * REALPROGRESSWEIGHT);
            if (targetProgress > m_displayedProgress)
            {
                m_displayedProgress = Mathf.MoveTowards(
                    m_displayedProgress, targetProgress, deltaTime * FINALPROGRESSSPEED);
            }
        }

        private static float MapRealProgress(StartupLoadingSnapshot snapshot)
        {
            float stepProgress = Mathf.Clamp01(snapshot.OverallProgress);
            switch (snapshot.Stage)
            {
                case EStartupLoadingStage.WaitingForLoading:
                    return 0f;
                case EStartupLoadingStage.CheckingRelease:
                    return 0.05f + 0.05f * stepProgress;
                case EStartupLoadingStage.PreparingPackages:
                case EStartupLoadingStage.DownloadingContent:
                    return 0.1f + 0.25f * stepProgress;
                case EStartupLoadingStage.PreparingGameCode:
                    return 0.35f + 0.1f * stepProgress;
                case EStartupLoadingStage.InitializingSystems:
                    return 0.45f + 0.1f * stepProgress;
                case EStartupLoadingStage.ReadyForBusiness:
                    return 0.6f;
                case EStartupLoadingStage.InitializingBusiness:
                    return 0.6f + 0.1f * stepProgress;
                case EStartupLoadingStage.LoadingScene:
                    return 0.7f + 0.15f * stepProgress;
                case EStartupLoadingStage.OpeningHome:
                    return 0.85f + 0.14f * stepProgress;
                case EStartupLoadingStage.Completed:
                    return 1f;
                default:
                    return 0f;
            }
        }
    }
}
