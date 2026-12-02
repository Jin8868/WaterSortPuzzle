using AlloyFramework.UI;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.UI
{
    public sealed class TipsUIController : UIController<TipsUIView, TipsUIData>
    {
        private const float HOLDSECONDS = 1.25f; // 横幅保持完全可见的秒数。
        private const float FADESECONDS = 0.4f; // 横幅上浮淡出的秒数。
        private const float LIFTDISTANCE = 54f; // 横幅淡出期间向上移动的参考画布距离。

        private int m_presentationID; // 每条提示使用不同编号，防止旧提示关闭新提示。

        protected override void OnOpen()
        {
            Present(Data);
        }

        protected override void OnRefresh(TipsUIData data)
        {
            Present(data);
        }

        protected override void OnClose()
        {
            m_presentationID++;
        }

        protected override void OnDispose()
        {
            m_presentationID++;
        }

        private void Present(TipsUIData data)
        {
            // 刷新同一个界面时重置位置、透明度和停留时间。
            m_presentationID++;
            View.SetMessage(data.Message);
            View.SetPresentation(0f, 1f);
            DismissAsync(m_presentationID).Forget(Debug.LogException);
        }

        private async UniTask DismissAsync(int presentationID)
        {
            float elapsed = 0f;
            while (elapsed < HOLDSECONDS + FADESECONDS)
            {
                await UniTask.NextFrame();
                if (presentationID != m_presentationID)
                    return;

                // 使用未缩放时间，使暂停期间仍能完成淡出。
                elapsed += Time.unscaledDeltaTime;
                float fade = Mathf.Clamp01((elapsed - HOLDSECONDS) / FADESECONDS);
                View.SetPresentation(LIFTDISTANCE * fade, 1f - fade);
            }

            await CloseAsync();
        }
    }
}
