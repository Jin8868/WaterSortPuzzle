using AlloyFramework.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class TipsUIView : UIView
    {
        [SerializeField] private CanvasGroup m_banner; // 独立控制横幅透明度，框架仍控制根节点的输入。
        [SerializeField] private Text m_message; // 横幅提示文字。

        private RectTransform m_bannerRect; // 横幅的布局节点。
        private Vector2 m_origin; // 横幅在预制体中的起始位置。

        // <alloy-generated-bindings>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        // </alloy-generated-bindings>

        // <alloy-generated-animation-keys>
        // 此区块由 AlloyFramework UI 生成器维护，请勿手动修改。
        public static class AnimationKeys
        {
        }
        // </alloy-generated-animation-keys>

        private void Awake()
        {
            m_bannerRect = (RectTransform)m_banner.transform;
            m_origin = m_bannerRect.anchoredPosition;
        }

        internal void SetMessage(string message)
        {
            m_message.text = message;
        }

        internal void SetPresentation(float lift, float alpha)
        {
            m_bannerRect.anchoredPosition = m_origin + Vector2.up * lift;
            m_banner.alpha = alpha;
        }
    }
}
