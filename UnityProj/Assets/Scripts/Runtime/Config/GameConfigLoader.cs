using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;

namespace Game
{
    internal sealed class GameConfigLoader : IAlloyConfigLoader
    {
        /// <summary>
        /// 在启用 Luban 时加载游戏配置并注册业务配置表。
        /// </summary>
        /// <param name="config">用于注册配置表的框架配置入口。</param>
        /// <param name="cancellationToken">用于取消本次加载的令牌。</param>
        /// <returns>表示异步加载过程的任务。</returns>
#if ALLOYLUBAN
        public async UniTask LoadAsync(AlloyConfig config, CancellationToken cancellationToken)
        {
            // 启动阶段当前只有一张表，后续可在此继续注册其他配置组。
            await GameConfig.LoadStartupAsync(cancellationToken);
            config.Register(new UIJumpConfigTableProvider(GameConfig.StartupTables.UIJumpConfigTable));
        }
#else
        public UniTask LoadAsync(AlloyConfig config, CancellationToken cancellationToken)
        {
            // 无配置表时仍完成框架配置初始化，保留启动取消语义。
            cancellationToken.ThrowIfCancellationRequested();
            return UniTask.CompletedTask;
        }
#endif

        /// <summary>
        /// 释放游戏配置加载器持有的资源。
        /// </summary>
        public void Unload()
        {
#if ALLOYLUBAN
            GameConfig.UnloadStartup();
#endif
        }
    }
}
