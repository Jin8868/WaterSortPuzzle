using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_WEBGL && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace Game.UI
{
    /// <summary>
    /// 微信小游戏移动端输入框适配组件，点击或选中 InputField 时调起微信原生软键盘并同步输入内容。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InputField))]
    public sealed class WeChatInputFieldAdapter : MonoBehaviour, IPointerClickHandler, ISelectHandler
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private const double DEFAULTMAXLENGTH = 100.0; // 未设置字数上限时的微信软键盘默认最大长度。
        private const string CONFIRMTYPEDONE = "done"; // 微信软键盘确认按钮默认文案类型。

        private InputField m_inputField; // 关联的 UGUI 输入框组件。
        private bool m_isShown; // 当前是否已调起微信软键盘并注册监听。
#endif

        private void Awake()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            m_inputField = GetComponent<InputField>();
#endif
        }

        /// <summary>
        /// 点击输入框时在微信小游戏环境下调起原生软键盘。
        /// </summary>
        /// <param name="eventData">当前指针点击事件数据。</param>
        public void OnPointerClick(PointerEventData eventData)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ShowWeChatKeyboard();
#endif
        }

        /// <summary>
        /// 选中输入框时在微信小游戏环境下调起原生软键盘。
        /// </summary>
        /// <param name="eventData">当前选中事件数据。</param>
        public void OnSelect(BaseEventData eventData)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            ShowWeChatKeyboard();
#endif
        }

        private void OnDisable()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            HideWeChatKeyboard();
#endif
        }

        private void OnDestroy()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            HideWeChatKeyboard();
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        private void ShowWeChatKeyboard()
        {
            if (m_isShown || m_inputField == null || !m_inputField.interactable || !m_inputField.isActiveAndEnabled)
            {
                return;
            }

            // 按当前 InputField 的文本、字数上限与多行设置调起微信原生软键盘。
            m_isShown = true;
            double maxLength = m_inputField.characterLimit > 0 ? m_inputField.characterLimit : DEFAULTMAXLENGTH;
            WX.ShowKeyboard(new ShowKeyboardOption
            {
                defaultValue = m_inputField.text ?? string.Empty,
                maxLength = maxLength,
                multiple = m_inputField.multiLine,
                confirmHold = false,
                confirmType = CONFIRMTYPEDONE
            });

            WX.OnKeyboardInput(HandleKeyboardInput);
            WX.OnKeyboardConfirm(HandleKeyboardConfirm);
            WX.OnKeyboardComplete(HandleKeyboardComplete);
        }

        private void HideWeChatKeyboard()
        {
            if (!m_isShown)
            {
                return;
            }

            UnregisterKeyboardListeners();
            WX.HideKeyboard(new HideKeyboardOption());
        }

        private void UnregisterKeyboardListeners()
        {
            m_isShown = false;
            WX.OffKeyboardInput(HandleKeyboardInput);
            WX.OffKeyboardConfirm(HandleKeyboardConfirm);
            WX.OffKeyboardComplete(HandleKeyboardComplete);
        }

        private void HandleKeyboardInput(OnKeyboardInputListenerResult result)
        {
            if (m_inputField == null || result == null)
            {
                return;
            }

            m_inputField.text = result.value ?? string.Empty;
        }

        private void HandleKeyboardConfirm(OnKeyboardInputListenerResult result)
        {
            if (m_inputField != null && result != null)
            {
                m_inputField.text = result.value ?? string.Empty;
            }

            HideWeChatKeyboard();
        }

        private void HandleKeyboardComplete(OnKeyboardInputListenerResult result)
        {
            if (m_inputField != null)
            {
                if (result != null)
                {
                    m_inputField.text = result.value ?? string.Empty;
                }
                m_inputField.DeactivateInputField();
            }

            UnregisterKeyboardListeners();
        }
#endif
    }
}
