using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>激励视频加载弹窗视图组件，负责更新环形进度条与百分比文案。</summary>
    public sealed class AdLoadingUI : MonoBehaviour
    {
        [SerializeField]
        private Image m_ringFillImage; // 环形进度条填充图像（Radial360）。
        [SerializeField]
        private Text m_percentText; // 圆环中央的百分比文本。

        private int m_displayedPercent = -1; // 上次刷新的整型百分比，避免重复拼接字符串。

        /// <summary>刷新弹窗环形进度条与百分比显示。</summary>
        /// <param name="progress">零到一之间的归一化进度。</param>
        public void SetProgress(float progress)
        {
            float clamped = Mathf.Clamp01(progress);
            if (m_ringFillImage != null)
            {
                m_ringFillImage.fillAmount = clamped;
            }

            if (m_percentText == null)
            {
                return;
            }

            int percent = Mathf.Clamp(Mathf.RoundToInt(clamped * 100f), 0, 100);
            if (percent == m_displayedPercent)
            {
                return;
            }

            m_displayedPercent = percent;
            m_percentText.text = $"{percent}%";
        }

        /// <summary>重置显示状态为零进度。</summary>
        public void ResetProgress()
        {
            m_displayedPercent = -1;
            SetProgress(0f);
        }
    }
}
