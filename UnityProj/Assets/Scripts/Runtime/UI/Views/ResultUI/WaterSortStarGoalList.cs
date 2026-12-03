using Game.WaterSortPuzzle;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>结算界面的三行三星达成条件列表，区分已达成与未达成两种视觉状态。</summary>
    public sealed class WaterSortStarGoalList : MonoBehaviour
    {
        private static readonly Color m_achievedBgColor = new Color(0.16f, 0.34f, 0.48f, 0.55f); // 已达成行背景色。
        private static readonly Color m_unachievedBgColor = new Color(0.05f, 0.11f, 0.2f, 0.55f); // 未达成行背景色。
        private static readonly Color m_achievedDescColor = new Color(1f, 0.96f, 0.84f, 1f); // 已达成条件文字颜色。
        private static readonly Color m_unachievedDescColor = new Color(0.55f, 0.66f, 0.78f, 0.88f); // 未达成条件文字颜色。
        private static readonly Color m_achievedStateColor = new Color(1f, 0.85f, 0.44f, 1f); // 已达成状态标签颜色。
        private static readonly Color m_unachievedStateColor = new Color(0.45f, 0.55f, 0.67f, 0.85f); // 未达成状态标签颜色。

        [SerializeField]
        private Sprite m_earnedStar; // 达成状态显示的金色星图标。
        [SerializeField]
        private Sprite m_emptyStar; // 未达成状态显示的灰暗星图标。
        [SerializeField]
        private Image[] m_rowBackgrounds; // 从上到下三行的背景底板。
        [SerializeField]
        private Image[] m_starIcons; // 从上到下三行的星级图标。
        [SerializeField]
        private Text[] m_descTexts; // 从上到下三行的达成条件说明。
        [SerializeField]
        private Text[] m_stateTexts; // 从上到下三行的达成状态标签。

        /// <summary>按当前结算星级和关卡最优步数刷新三行条件与达成状态。</summary>
        /// <param name="starCount">本局获得的星级；无尽模式为空。</param>
        /// <param name="optimalSteps">本关最优步数；未配置时小于零。</param>
        public void Display(int? starCount, int optimalSteps)
        {
            if (!starCount.HasValue || optimalSteps < 0)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            int earned = starCount.Value;
            ApplyRow(0, "完成本关", earned >= 1);
            ApplyRow(1, $"{optimalSteps + WaterSortStars.TWOSTAREXTRAMOVES}步内完成", earned >= 2);
            ApplyRow(2, $"{optimalSteps}步内完成", earned >= 3);
        }

        private void ApplyRow(int index, string description, bool achieved)
        {
            if (m_rowBackgrounds != null && index < m_rowBackgrounds.Length && m_rowBackgrounds[index] != null)
            {
                m_rowBackgrounds[index].color = achieved ? m_achievedBgColor : m_unachievedBgColor;
            }

            if (m_starIcons != null && index < m_starIcons.Length && m_starIcons[index] != null)
            {
                m_starIcons[index].sprite = achieved ? m_earnedStar : m_emptyStar;
            }

            if (m_descTexts != null && index < m_descTexts.Length && m_descTexts[index] != null)
            {
                m_descTexts[index].text = description;
                m_descTexts[index].color = achieved ? m_achievedDescColor : m_unachievedDescColor;
            }

            if (m_stateTexts != null && index < m_stateTexts.Length && m_stateTexts[index] != null)
            {
                m_stateTexts[index].text = achieved ? "已达成" : "未达成";
                m_stateTexts[index].color = achieved ? m_achievedStateColor : m_unachievedStateColor;
            }
        }
    }
}
