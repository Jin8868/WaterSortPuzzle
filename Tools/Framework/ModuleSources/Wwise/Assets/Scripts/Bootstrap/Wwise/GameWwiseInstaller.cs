using System.Threading;
using AlloyFramework;
using AlloyFramework.Audio.Wwise;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace Game
{
    internal static class GameWwiseInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            // 启动场景加载前提供后端入口，资源初始化后由 AudioManager 调用。
            GameAudioConfiguration.RegisterWwiseInstaller(InstallAsync);
        }

        private static UniTask InstallAsync(CancellationToken cancellationToken)
        {
            return WwiseAudioInstaller.InstallAsync(
                GameAudioConfiguration.WWISEPACKAGENAME,
                "WwiseAudio",
                "Config/WwiseInitializationSettings",
                ResourceSettings.DefaultPackageName,
                cancellationToken);
        }
    }
}
