using System;
using System.Collections.Generic;
using System.Threading;
using AlloyFramework;
using AlloyFramework.Audio;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.WaterSortPuzzle
{
    /// <summary>通过 Unity 原生音源播放倒水游戏的背景音乐和音效。</summary>
    public sealed class UnityAudioBackend : IAudioBackend, IAudioVolumeBackend
    {
        /// <summary>背景音乐事件和资源组名称。</summary>
        public const string BGMKEY = "Play_WaterSortBGM";

        /// <summary>倒数提示事件和资源组名称。</summary>
        public const string COUNTDOWNKEY = "Play_WaterSortCountdown";

        /// <summary>倒水事件和资源组名称。</summary>
        public const string POURKEY = "Play_WaterSortPour";

        private const string BGMLOCATION = "Audio/WaterSort/BGM"; // 主资源包中的背景音乐。
        private const string COUNTDOWNLOCATION = "Audio/WaterSort/Countdown"; // 主资源包中的倒数提示音。
        private const string POURLOCATION = "Audio/WaterSort/Pour"; // 主资源包中的倒水音效。
        private const float MINIMUMDECIBELS = -200f; // 现有音量参数约定的静音值。

        private readonly Dictionary<string, ClipGroup> m_groups = new Dictionary<string, ClipGroup>(); // 已就绪的音轨。
        private readonly Dictionary<long, Playback> m_playbacks = new Dictionary<long, Playback>(); // 播放实例。
        private readonly List<long> m_finishedIDs = new List<long>(); // 本帧结束的播放标识。
        private readonly Stack<AudioSource> m_idlePourSources = new Stack<AudioSource>(); // 等待复用的倒水音源。
        private GameObject m_root; // 所有音源的跨场景父节点。
        private UnityAudioPlaybackHost m_host; // 在 Unity 主线程检查播放状态。
        private Action<long, long> m_ended; // 向框架报告播放结束。
        private long m_session; // 隔离已关闭会话的异步加载。
        private float m_masterVolume = 1f; // 总音量倍率。
        private float m_bgmVolume = 1f; // 背景音乐音量倍率。
        private float m_sfxVolume = 1f; // 音效音量倍率。

        public bool IsReady => m_root != null;

        public EAudioCapabilities Capabilities => EAudioCapabilities.Pause
            | EAudioCapabilities.InstanceParameter | EAudioCapabilities.GlobalParameter;

        /// <inheritdoc />
        public UniTask InitializeAsync(
            AlloyFramework.Audio.AudioSettings settings,
            AudioContentLease initialContent,
            long session,
            Action<long, long> ended,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsReady)
                throw new InvalidOperationException("Unity 音频后端已初始化。");

            // 初始化组没有音轨，关卡音轨由框架按事件依赖加载。
            var root = new GameObject("[WaterSortPuzzle] Audio");
            try
            {
                Object.DontDestroyOnLoad(root);
                m_host = root.AddComponent<UnityAudioPlaybackHost>();
                m_host.Backend = this;
                m_root = root;
                m_session = session;
                m_ended = ended;
            }
            catch
            {
                Object.Destroy(root);
                throw;
            }

            return UniTask.CompletedTask;
        }

        /// <inheritdoc />
        public UniTask ShutdownAsync()
        {
            ShutdownImmediately();
            return UniTask.CompletedTask;
        }

        /// <inheritdoc />
        public void ShutdownImmediately()
        {
            // 框架负责发送关闭结果，停止后端回调后再释放音源和资源。
            m_ended = null;
            if (m_host != null)
                m_host.Backend = null;

            foreach (Playback playback in m_playbacks.Values)
                ReleaseSource(playback.Source);
            m_playbacks.Clear();
            m_idlePourSources.Clear();
            m_finishedIDs.Clear();

            foreach (ClipGroup group in m_groups.Values)
                group.Handle.Dispose();
            m_groups.Clear();

            if (m_root != null)
                Object.Destroy(m_root);
            m_root = null;
            m_host = null;
        }

        /// <inheritdoc />
        public async UniTask LoadGroupAsync(AudioContentLease content, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string key = content.Group.Key;
            if (!IsReady)
                throw new InvalidOperationException("Unity 音频后端尚未初始化。");

            string location = GetClipLocation(key);
            long session = m_session;
            IAssetHandle<AudioClip> handle = await ResourceManager.Instance.LoadAssetAsync<AudioClip>(
                location, cancellationToken: cancellationToken);
            try
            {
                // 会话或缓存组发生变化时，不把迟到的加载结果交给另一批请求。
                cancellationToken.ThrowIfCancellationRequested();
                if (!IsReady || session != m_session)
                    throw new OperationCanceledException("Unity 音频会话在音轨加载期间已关闭。");

                // 在音轨就绪时预备首个音源，减少第一次倒水时的开销。
                if (key == POURKEY && m_idlePourSources.Count == 0)
                    m_idlePourSources.Push(CreateSource(key));

                m_groups.Add(key, new ClipGroup(content, handle));
                handle = null;
            }
            finally
            {
                handle?.Dispose();
            }
        }

        /// <inheritdoc />
        public void UnloadGroup(AudioContentLease content)
        {
            string key = content.Group.Key;
            if (m_groups.TryGetValue(key, out ClipGroup group) && group.Content == content)
            {
                m_groups.Remove(key);
                group.Handle.Dispose();
            }
        }

        /// <inheritdoc />
        public AudioOperationResult Play(long playID, string key, AudioEmitter emitter)
        {
            if (!IsReady)
                return Failure(EAudioError.NotReady, "Unity 音频后端尚未初始化。");
            if (emitter != null)
                return Unsupported("空间发声");
            if (!m_groups.TryGetValue(key, out ClipGroup group))
                return Failure(EAudioError.NotReady, $"音频事件尚未加载：{key}");
            if (m_playbacks.ContainsKey(playID))
                return Failure(EAudioError.BackendFailure, $"播放标识已存在：{playID}");

            // 每次倒水各有独立音源，多个瓶子同时倒水时可分别终止。
            bool isPour = key == POURKEY;
            AudioSource source = isPour && m_idlePourSources.Count > 0 ? m_idlePourSources.Pop() : CreateSource(key);
            try
            {
                source.loop = key == BGMKEY || key == POURKEY;
                source.clip = group.Handle.Asset;
                var playback = new Playback(source, key == BGMKEY, isPour);
                ApplyVolume(playback);
                source.Play();
                m_playbacks.Add(playID, playback);
            }
            catch
            {
                ReleaseSource(source, isPour);
                throw;
            }

            return new AudioOperationResult();
        }

        /// <inheritdoc />
        public bool Stop(long playID, float fadeOutSeconds)
        {
            if (!m_playbacks.TryGetValue(playID, out Playback playback))
                return false;

            // 等帧更新交付结束通知，确保框架已记录停止原因。
            if (fadeOutSeconds <= 0f || playback.IsPaused)
            {
                playback.HasStopped = true;
                playback.Source.Stop();
            }
            else
            {
                playback.FadeDuration = fadeOutSeconds;
                playback.FadeEndTime = Time.realtimeSinceStartupAsDouble + fadeOutSeconds;
            }

            return true;
        }

        /// <inheritdoc />
        public bool SetPaused(long playID, bool paused)
        {
            if (!m_playbacks.TryGetValue(playID, out Playback playback) || playback.HasStopped)
                return false;
            if (playback.IsPaused == paused)
                return true;

            if (paused)
            {
                if (!playback.Source.isPlaying)
                    return false;
                playback.Source.Pause();
            }
            else
            {
                playback.Source.UnPause();
            }

            playback.IsPaused = paused;
            return true;
        }

        /// <inheritdoc />
        public AudioOperationResult SetChannelVolume(EAudioVolumeChannel channel, float volume)
        {
            if (!IsReady)
                return Failure(EAudioError.NotReady, "Unity 音频后端尚未初始化。");
            if (!(volume >= 0f && volume <= 1f))
                return Failure(EAudioError.BackendFailure, "音量必须在 0～1 范围内。");

            switch (channel)
            {
                case EAudioVolumeChannel.Master:
                    m_masterVolume = volume;
                    break;
                case EAudioVolumeChannel.BGM:
                    m_bgmVolume = volume;
                    break;
                case EAudioVolumeChannel.SFX:
                    m_sfxVolume = volume;
                    break;
                default:
                    return Failure(EAudioError.BackendFailure, "音量分类无效。");
            }

            // 分类设置立即影响当前所有音源，并供后续播放使用。
            foreach (Playback playback in m_playbacks.Values)
                ApplyVolume(playback);
            return new AudioOperationResult();
        }

        /// <inheritdoc />
        public AudioOperationResult SetPlaybackVolume(long playID, float volume)
        {
            if (!IsReady)
                return Failure(EAudioError.NotReady, "Unity 音频后端尚未初始化。");
            if (!(volume >= 0f && volume <= 1f))
                return Failure(EAudioError.BackendFailure, "音量必须在 0～1 范围内。");
            if (!m_playbacks.TryGetValue(playID, out Playback playback))
                return Failure(EAudioError.BackendFailure, $"播放标识已失效：{playID}");

            playback.Volume = volume;
            ApplyVolume(playback);
            return new AudioOperationResult();
        }

        /// <inheritdoc />
        public AudioOperationResult SetParameter(long playID, string key, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return Failure(EAudioError.BackendFailure, "音频参数必须是有限值。");

            // 兼容既有音量参数使用的分贝单位，统一由线性音量更新音源。
            float volume = value <= MINIMUMDECIBELS ? 0f : Mathf.Pow(10f, Mathf.Min(value, 0f) / 20f);
            if (playID == 0)
            {
                switch (key)
                {
                    case "AlloyMasterVolume": return SetChannelVolume(EAudioVolumeChannel.Master, volume);
                    case "AlloyBGMVolume": return SetChannelVolume(EAudioVolumeChannel.BGM, volume);
                    case "AlloySFXVolume": return SetChannelVolume(EAudioVolumeChannel.SFX, volume);
                }
            }
            else if (key == "AlloyInstanceVolume")
            {
                return SetPlaybackVolume(playID, volume);
            }

            return Unsupported($"音频参数 {key}");
        }

        /// <inheritdoc />
        public AudioOperationResult SetState(string groupKey, string valueKey)
        {
            return Unsupported("离散音频状态");
        }

        /// <inheritdoc />
        public AudioOperationResult SetSwitch(AudioEmitter emitter, string groupKey, string valueKey)
        {
            return Unsupported("发声对象切换组");
        }

        /// <summary>二维音源沿用场景中的 Unity 监听器。</summary>
        /// <param name="target">框架请求的空间监听目标，仅空间后端使用。</param>
        public void SetListener(Transform target)
        {
        }

        internal void Tick(bool applicationPaused)
        {
            if (!IsReady)
                return;

            bool systemPaused = applicationPaused || AudioListener.pause;
            double now = Time.realtimeSinceStartupAsDouble;
            // 先记录结束列表，通知可能重入框架并启动或关闭其他实例。
            foreach (KeyValuePair<long, Playback> entry in m_playbacks)
            {
                Playback playback = entry.Value;
                if (playback.HasStopped || playback.Source == null
                    || (!systemPaused && !playback.IsPaused && !playback.Source.isPlaying))
                {
                    m_finishedIDs.Add(entry.Key);
                    continue;
                }

                if (playback.FadeDuration <= 0f)
                    continue;
                if (now >= playback.FadeEndTime)
                {
                    m_finishedIDs.Add(entry.Key);
                    continue;
                }

                playback.FadeScale = Mathf.Clamp01((float)((playback.FadeEndTime - now) / playback.FadeDuration));
                ApplyVolume(playback);
            }

            for (int index = 0; index < m_finishedIDs.Count; index++)
            {
                long playID = m_finishedIDs[index];
                Playback playback = m_playbacks[playID];
                m_playbacks.Remove(playID);
                ReleaseSource(playback.Source, playback.IsPour);
                m_ended?.Invoke(m_session, playID);
            }

            m_finishedIDs.Clear();
        }

        private void ApplyVolume(Playback playback)
        {
            float categoryVolume = playback.IsMusic ? m_bgmVolume : m_sfxVolume;
            playback.Source.volume = m_masterVolume * categoryVolume * playback.Volume * playback.FadeScale;
        }

        private AudioSource CreateSource(string key)
        {
            var sourceObject = new GameObject(key);
            try
            {
                sourceObject.transform.SetParent(m_root.transform, false);
                AudioSource source = sourceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                return source;
            }
            catch
            {
                Object.Destroy(sourceObject);
                throw;
            }
        }

        private void ReleaseSource(AudioSource source, bool reuse = false)
        {
            if (source == null)
                return;

            source.Stop();
            source.clip = null;
            if (reuse)
                m_idlePourSources.Push(source);
            else
                Object.Destroy(source.gameObject);
        }

        private static string GetClipLocation(string key)
        {
            switch (key)
            {
                case BGMKEY: return BGMLOCATION;
                case COUNTDOWNKEY: return COUNTDOWNLOCATION;
                case POURKEY: return POURLOCATION;
                default: throw new InvalidOperationException($"未知的 Unity 音频资源组：{key}");
            }
        }

        private static AudioOperationResult Unsupported(string feature)
        {
            return Failure(EAudioError.UnsupportedCapability, $"Unity 音频后端不支持{feature}。");
        }

        private static AudioOperationResult Failure(EAudioError error, string message)
        {
            return new AudioOperationResult(error, message);
        }

        private sealed class ClipGroup
        {
            internal AudioContentLease Content { get; }
            internal IAssetHandle<AudioClip> Handle { get; }

            internal ClipGroup(AudioContentLease content, IAssetHandle<AudioClip> handle)
            {
                Content = content;
                Handle = handle;
            }
        }

        private sealed class Playback
        {
            internal AudioSource Source { get; }
            internal bool IsMusic { get; }
            internal bool IsPour { get; }
            internal bool IsPaused { get; set; }
            internal bool HasStopped { get; set; }
            internal float Volume { get; set; } = 1f;
            internal float FadeScale { get; set; } = 1f;
            internal float FadeDuration { get; set; }
            internal double FadeEndTime { get; set; }

            internal Playback(AudioSource source, bool isMusic, bool isPour)
            {
                Source = source;
                IsMusic = isMusic;
                IsPour = isPour;
            }
        }
    }
}
