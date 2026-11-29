using System.IO;
using UnityEditor;
using UnityEditor.Build;

namespace Game.Editor
{
    internal static class GameAudioBuild
    {
        private const string BRIDGEASSET = "Assets/Scripts/Bootstrap/Wwise/Game.Wwise.asmdef"; // 可选音频程序集。
        private const string SETTINGSASSET =
            "Assets/Wwise/ScriptableObjects/AkWwiseInitializationSettings.asset"; // 默认包中的 SDK 初始化设置。

        internal static string PackageName =>
            File.Exists(BRIDGEASSET) ? GameAudioConfiguration.WWISEPACKAGENAME : null;

        internal static void Prepare(BuildTarget target)
        {
            if (PackageName == null)
            {
                return;
            }

            // 构建产物以目标平台命名，编辑器模拟运行由 Collector 单独识别主机平台。
            string platform;
            switch (target)
            {
                case BuildTarget.StandaloneWindows64:
                    platform = "Windows";
                    break;
                case BuildTarget.Android:
                    platform = "Android";
                    break;
                default:
                    throw new BuildFailedException($"构建目标缺少 Wwise 配置：{target}");
            }

            string manifestPath = $"Assets/Res/WwiseAudio/{platform}/AlloyAudioManifest.json";
            if (!File.Exists(manifestPath))
            {
                throw new BuildFailedException($"缺少 Wwise 音频清单，请先生成并导出 {platform} 音频内容。");
            }
            if (AssetDatabase.LoadMainAssetAtPath(SETTINGSASSET) == null)
            {
                throw new BuildFailedException($"缺少 Wwise 初始化设置：{SETTINGSASSET}");
            }
        }
    }
}
