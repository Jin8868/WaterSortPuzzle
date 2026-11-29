using System;
#if ALLOYHYBRIDCLR
using System.Reflection;
#endif
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using UnityEngine.Scripting;

namespace Game
{
    internal sealed class DefaultGameCodePreparation : IGameCodePreparation
    {
        private readonly GameCodePreparationResult m_result; // 供后续步骤读取的静态业务代码准备结果。
#if ALLOYHYBRIDCLR
        private readonly string m_runtimeAssemblyName; // 静态业务程序集名称。
        private readonly string m_installerTypeName; // 显式业务安装入口类型名称。
#endif

        /// <summary>根据主包启动配置创建静态业务代码准备服务。</summary>
        /// <param name="result">与后续业务步骤共享的准备结果。</param>
        /// <param name="runtimeAssemblyName">静态业务程序集名称。</param>
        /// <param name="installerTypeName">业务安装入口的完整类型名称。</param>
        /// <exception cref="ArgumentNullException">参数为空。</exception>
        /// <exception cref="InvalidOperationException">配置与主包静态安装入口不一致。</exception>
        [Preserve]
        public DefaultGameCodePreparation(
            GameCodePreparationResult result,
            string runtimeAssemblyName,
            string installerTypeName)
        {
            m_result = result ?? throw new ArgumentNullException(nameof(result));
#if ALLOYHYBRIDCLR
            m_runtimeAssemblyName = runtimeAssemblyName ?? throw new ArgumentNullException(nameof(runtimeAssemblyName));
            m_installerTypeName = installerTypeName ?? throw new ArgumentNullException(nameof(installerTypeName));
#else
            // 默认包使用静态引用，并检查启动配置仍指向实际的安装入口。
            Type installerType = typeof(GameRuntimeInstaller);
            if (runtimeAssemblyName != installerType.Assembly.GetName().Name ||
                installerTypeName != installerType.FullName)
            {
                throw new InvalidOperationException("启动配置与主包内置的业务安装入口不一致。");
            }
#endif
        }

        /// <summary>从静态业务程序集中安装配置加载器。</summary>
        /// <param name="context">当前框架上下文。</param>
        /// <param name="cancellationToken">启动取消令牌。</param>
        /// <returns>业务安装完成的操作。</returns>
        /// <exception cref="InvalidOperationException">静态业务程序集或安装入口缺失。</exception>
        public UniTask PrepareAsync(FrameworkContext context, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
#if ALLOYHYBRIDCLR
            // 业务 DLL 在主包托管程序集内；按名称解析可以避免 Bootstrap 持有热更新边界上的静态引用。
            Assembly assembly = Assembly.Load(new AssemblyName(m_runtimeAssemblyName));
            MethodInfo installer = assembly.GetType(m_installerTypeName, false)?.GetMethod(
                "Install", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (installer == null || installer.ReturnType != typeof(void) || installer.ContainsGenericParameters)
            {
                throw new InvalidOperationException("Default 模式业务安装入口缺失或签名不合法。");
            }
            installer.Invoke(null, null);
#else
            GameRuntimeInstaller.Install();
#endif
            cancellationToken.ThrowIfCancellationRequested();
#if ALLOYHYBRIDCLR
            m_result.RuntimeAssembly = assembly;
#else
            m_result.RuntimeAssembly = typeof(GameRuntimeInstaller).Assembly;
#endif
            m_result.IsCompleted = true;
            return UniTask.CompletedTask;
        }
    }
}
