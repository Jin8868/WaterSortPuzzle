using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    internal sealed class WaterSortStarRow : MonoBehaviour
    {
        [SerializeField] private Sprite m_earnedStar; // 已获得的星星图案。
        [SerializeField] private Sprite m_emptyStar; // 未获得的星星图案。
        [SerializeField] private Image[] m_stars; // 从左到右的星级插槽。

        internal void Display(int? count)
        {
            gameObject.SetActive(count.HasValue);
            if (!count.HasValue)
                return;

            for (int index = 0; index < m_stars.Length; index++)
            {
                m_stars[index].sprite = index < count.Value ? m_earnedStar : m_emptyStar;
            }
        }
    }
}
