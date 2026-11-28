using UnityEngine;

namespace Game.WaterSortPuzzle
{
    internal sealed class UnityAudioPlaybackHost : MonoBehaviour
    {
        private bool m_applicationPaused; // 挂起期间暂缓判断自然播放结束。

        internal UnityAudioBackend Backend { get; set; }

        private void Update()
        {
            Backend?.Tick(m_applicationPaused);
        }

        private void OnApplicationPause(bool paused)
        {
            m_applicationPaused = paused;
        }
    }
}
