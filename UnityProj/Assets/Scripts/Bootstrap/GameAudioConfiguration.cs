using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Game
{
    /// <summary>声明业务音频资源包，并允许可选音频集成在启动前注册安装入口。</summary>
    public static class GameAudioConfiguration
    {
        /// <summary>使用 Wwise 时随游戏构建和发布的原始音频资源包。</summary>
        public const string WWISEPACKAGENAME = "AudioPackage";

        private static Func<CancellationToken, UniTask> m_wwiseInstaller; // 在加载启动场景前注册的 Wwise 后端。

        /// <summary>当前音频集成需要的附加资源包，原生音频使用默认资源包。</summary>
        public static string PackageName => m_wwiseInstaller == null ? null : WWISEPACKAGENAME;

        /// <summary>注册可选 Wwise 集成的项目安装入口。</summary>
        /// <param name="installer">使用项目资源设置安装 Wwise 后端的入口。</param>
        /// <exception cref="ArgumentNullException">入口为空。</exception>
        public static void RegisterWwiseInstaller(Func<CancellationToken, UniTask> installer)
        {
            m_wwiseInstaller = installer ?? throw new ArgumentNullException(nameof(installer));
        }

        internal static UniTask InstallAsync(CancellationToken cancellationToken)
        {
            return m_wwiseInstaller == null
                ? GameAudioInstaller.InstallAsync(cancellationToken)
                : m_wwiseInstaller(cancellationToken);
        }
    }
}
