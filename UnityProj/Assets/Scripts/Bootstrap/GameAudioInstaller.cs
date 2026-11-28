using System;
using System.Threading;
using AlloyFramework.Audio;
using Cysharp.Threading.Tasks;
using Game.WaterSortPuzzle;
using UnityEngine;

namespace Game
{
    internal static class GameAudioInstaller
    {
        internal static UniTask InstallAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var settings = new AlloyFramework.Audio.AudioSettings { Platform = Application.platform.ToString() };

            // 每个事件独立保留资源组，Unity 后端根据组名加载 DefaultPackage 中的 AudioClip。
            string[] keys =
            {
                UnityAudioBackend.BGMKEY,
                UnityAudioBackend.COUNTDOWNKEY,
                UnityAudioBackend.POURKEY
            };
            var groups = new AudioContentGroup[keys.Length];
            var events = new AudioEventDependency[keys.Length];
            for (int index = 0; index < keys.Length; index++)
            {
                string key = keys[index];
                groups[index] = new AudioContentGroup
                {
                    Key = key,
                    Files = Array.Empty<AudioContentFile>(),
                    Banks = Array.Empty<AudioBankDefinition>(),
                    PreparedEvents = new[] { key }
                };
                events[index] = new AudioEventDependency { Key = key, Groups = new[] { key } };
            }

            // 资源组无需交付原始文件，框架仍负责预载、播放和卸载的生命周期。
            var manifest = new AudioContentManifest
            {
                Platform = settings.Platform,
                Language = settings.Language,
                Version = "UnityAudio",
                Init = new AudioContentGroup
                {
                    Key = "Init",
                    Files = Array.Empty<AudioContentFile>(),
                    Banks = Array.Empty<AudioBankDefinition>(),
                    PreparedEvents = Array.Empty<string>()
                },
                Groups = groups,
                Events = events
            };
            var provider = new ResourceAudioContentProvider(manifest, string.Empty);
            AudioManager.Instance.Install(new UnityAudioBackend(), provider, settings);
            return UniTask.CompletedTask;
        }
    }
}
