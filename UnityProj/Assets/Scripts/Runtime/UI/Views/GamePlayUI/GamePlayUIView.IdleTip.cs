using Game.WaterSortPuzzle;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    public sealed partial class GamePlayUIView
    {
        private const float IDLETIPDELAYSECONDS = 5f; // 玩家连续未移动水瓶触发提示引导的秒数。
        private const float IDLEBUBBLEBOBAMPLITUDE = 4f; // 提示气泡上下轻微浮动幅度。
        private const float IDLEBUBBLEBOBSPEED = 4f; // 提示气泡浮动角速度。
        private const float IDLEFRAMEMINALPHA = 0.25f; // 虚线框透明度闪烁的最低不透明度。
        private const float IDLEFRAMEBLINKSPEED = 5.5f; // 虚线框透明度闪烁角速度。

        private GameObject m_idleTipRoot; // 包裹提示与撤回按钮的虚线框和气泡根节点。
        private Graphic m_idleFrameGraphic; // 虚线框绘制组件，用于做透明度闪烁。
        private RectTransform m_idleBubbleRect; // 虚线框上方的气泡节点。
        private float m_idleBubbleBaseY; // 提示气泡的基础纵向偏移。
        private float m_idleSeconds; // 本局距离上次移动水瓶的累计空闲秒数。
        private bool m_idleTipVisible; // 当前是否正在显示空闲引导提示。

        private void InitIdleTip()
        {
            if (m_idleTipRoot == null && GoIdleTip != null)
            {
                m_idleTipRoot = GoIdleTip;
                m_idleFrameGraphic = GoIdleTip.GetComponent<Graphic>();
                if (ImgBubble != null)
                {
                    m_idleBubbleRect = ImgBubble.rectTransform;
                    m_idleBubbleBaseY = m_idleBubbleRect.anchoredPosition.y;
                }
            }

            ResetIdleTip();
        }

        private void ResetIdleTip()
        {
            m_idleSeconds = 0f;
            SetIdleTipVisible(false);
        }

        private void HandleIdlePourEvent(PourCommand command)
        {
            ResetIdleTip();
        }

        private void TickIdleTip(float deltaTime)
        {
            if (m_idleTipRoot == null)
            {
                return;
            }

            // 仅在玩家可操作、未开启提示且未处于倒水动画时累计空闲时间。
            bool canAccumulate = CanPlay && m_hintRemaining == 0 && !m_hintPending && m_hintSearch == null
                && (BtnHint.interactable || BtnReturn.interactable);
            if (!canAccumulate)
            {
                ResetIdleTip();
                return;
            }

            m_idleSeconds += deltaTime;
            if (!m_idleTipVisible && m_idleSeconds >= IDLETIPDELAYSECONDS)
            {
                SetIdleTipVisible(true);
            }

            if (m_idleTipVisible)
            {
                if (m_idleFrameGraphic != null)
                {
                    Color frameColor = m_idleFrameGraphic.color;
                    float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * IDLEFRAMEBLINKSPEED);
                    frameColor.a = Mathf.Lerp(IDLEFRAMEMINALPHA, 1f, wave);
                    m_idleFrameGraphic.color = frameColor;
                }

                if (m_idleBubbleRect != null)
                {
                    Vector2 position = m_idleBubbleRect.anchoredPosition;
                    position.y = m_idleBubbleBaseY + Mathf.Sin(Time.unscaledTime * IDLEBUBBLEBOBSPEED) *
                        IDLEBUBBLEBOBAMPLITUDE;
                    m_idleBubbleRect.anchoredPosition = position;
                }
            }
        }

        private void SetIdleTipVisible(bool visible)
        {
            m_idleTipVisible = visible;
            if (m_idleTipRoot != null && m_idleTipRoot.activeSelf != visible)
            {
                m_idleTipRoot.SetActive(visible);
            }
            if (!visible)
            {
                if (m_idleFrameGraphic != null)
                {
                    Color frameColor = m_idleFrameGraphic.color;
                    frameColor.a = 1f;
                    m_idleFrameGraphic.color = frameColor;
                }
                if (m_idleBubbleRect != null)
                {
                    Vector2 position = m_idleBubbleRect.anchoredPosition;
                    position.y = m_idleBubbleBaseY;
                    m_idleBubbleRect.anchoredPosition = position;
                }
            }
        }
    }
}
