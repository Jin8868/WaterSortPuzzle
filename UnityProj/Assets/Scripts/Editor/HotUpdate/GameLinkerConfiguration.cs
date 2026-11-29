#if ALLOYHYBRIDCLR
using System.IO;
using AlloyFramework;
using HybridCLR.Editor.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;

namespace Game.Editor
{
    /// <summary>让 HybridCLR 裁剪依赖仅在指定代码模式的构建中生效。</summary>
    public sealed class GameLinkerConfiguration : IUnityLinkerProcessor, IPreprocessBuildWithReport
    {
        internal const string GENERATEDPATH = "../Library/HybridCLR/LinkerDependencies.xml"; // SDK 输出，相对 Assets。

        /// <summary>在 SDK 调整 IL2CPP 环境之前确认当前构建模式。</summary>
        public int callbackOrder => -10000;

        /// <summary>为内置代码模式关闭 HybridCLR 构建回调。</summary>
        /// <param name="report">当前构建报告。</param>
        public void OnPreprocessBuild(BuildReport report)
        {
            HybridCLRSettings settings = HybridCLRSettings.Instance;
            if (GameHotUpdateSettings.Load().CodeMode == EGameCodeMode.Default && settings.enable)
            {
                settings.enable = false;
                HybridCLRSettings.Save();
            }
        }

        /// <summary>为 HybridCLR 的临时裁剪及最终 Player 提供同一份保留规则。</summary>
        /// <param name="report">当前构建报告。</param>
        /// <param name="data">当前 UnityLinker 构建参数。</param>
        /// <returns>编辑器生成的裁剪规则路径，内置代码模式返回空。</returns>
        /// <exception cref="BuildFailedException">HybridCLR 裁剪规则尚未生成。</exception>
        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            if (GameHotUpdateSettings.Load().CodeMode != EGameCodeMode.HybridCLR)
            {
                return null;
            }
            string path = Path.GetFullPath(Path.Combine("Assets", GENERATEDPATH));
            if (!File.Exists(path))
            {
                throw new BuildFailedException("缺少 HybridCLR 裁剪依赖，请先准备主包代码。");
            }
            return path;
        }

        /// <summary>UnityLinker 运行前的接口回调。</summary>
        /// <param name="report">当前构建报告。</param>
        /// <param name="data">当前 UnityLinker 构建参数。</param>
        public void OnBeforeRun(BuildReport report, UnityLinkerBuildPipelineData data)
        {
        }

        /// <summary>UnityLinker 运行后的接口回调。</summary>
        /// <param name="report">当前构建报告。</param>
        /// <param name="data">当前 UnityLinker 构建参数。</param>
        public void OnAfterRun(BuildReport report, UnityLinkerBuildPipelineData data)
        {
        }
    }
}
#endif
