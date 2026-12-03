using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using WeChatWASM;
using YooAsset.Editor;

namespace Game.Editor
{
    /// <summary>
    /// 微信小游戏一键出包流程：增量准备资源包、执行生成并转换、同步本地资源分包。
    /// </summary>
    internal static class WeChatGameExport
    {
        private const string APPID = "wx9e6d2d0ed7b84b58"; // 当前小游戏工程的 AppID。
        private const string PROJECTNAME = "WaterSortPuzzle"; // 微信小游戏项目名称。
        private const string PACKAGENAME = "DefaultPackage"; // 随包内置的主资源包名称。
        private const string OUTPUTDIRECTORY = "BuildArtifacts/WeChat"; // 相对于 Unity 项目根目录的导出路径。
        private const string COLLECTORSETTINGPATH = "Assets/Settings/YooAsset/AssetBundleCollectorSetting.asset"; // 收集器配置路径。
        private const string STAMPRELATIVEPATH = "Library/WeChatDefaultPackageStamp.txt"; // 记录上次 WebGL 资源包指纹。
        private const string SHARESCRIPT = "water-sort-share.js"; // 微信分享配置单独写入生成目录。

        // 好友和朋友圈使用同一组文案，每次触发分享时重新抽取。
        private const string SHARESCRIPTCONTENT = @"// 由微信出包工具生成，请勿手动编辑。
const shareTitles = [
    '本来以为是个休闲小游戏，直到我打开了第二关……',
    '救命！第二关到底怎么过？我已经卡在这里一小时了，谁来帮我看看！',
    '第一关是热身，第二关才是真正的分水岭，99% 的人都在这折戟了。',
    '第一关有多简单，第二关就有多绝望……有人能破局吗？',
    '别笑，你上了你也得卡在第二关。',
    '笑啥呢？不信你来试试，第二关绝对让你怀疑人生。',
    '你别不服，这第二关真不是一般人能过去的，来证明一下？'
];

function createShareOptions() {
    return {
        title: shareTitles[Math.floor(Math.random() * shareTitles.length)],
        imageUrl: 'images/ShareCard.jpg'
    };
}

const shareMenus = ['shareAppMessage'];
wx.onShareAppMessage(createShareOptions);
if (typeof wx.onShareTimeline === 'function') {
    wx.onShareTimeline(createShareOptions);
    shareMenus.push('shareTimeline');
}
wx.showShareMenu({ menus: shareMenus });
";

        [MenuItem("★AlloyFramework★/出包/一键出微信包")]
        private static void BuildWeChatMiniGame()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                throw new BuildFailedException("请等待编辑器停止运行且编译完成后再执行一键出微信包。");
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                throw new BuildFailedException("请在 Build Settings 中切换到 WebGL 后再执行一键出微信包。");
            }

            // 1. 准备图形后端与按需增量构建 YooAsset 内置资源包。
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            EnsureDefaultPackageBuilt();

            // 2. 配置微信小游戏导出参数并执行「生成并转换」。
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string exportRoot = Path.GetFullPath(Path.Combine(projectRoot, OUTPUTDIRECTORY));
            var config = UnityUtil.GetEditorConf();
            config.CompileOptions.Webgl2 = true;
            config.ProjectConf.Appid = APPID;
            config.ProjectConf.projectName = PROJECTNAME;
            if (string.IsNullOrWhiteSpace(config.ProjectConf.CDN))
            {
                config.ProjectConf.assetLoadType = 1;
            }
            config.ProjectConf.relativeDST = OUTPUTDIRECTORY;
            config.ProjectConf.DST = exportRoot;
            config.CompileOptions.DeleteStreamingAssets = false;
            config.SDKOptions.PreloadWXFont = false;
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();

            string previousPythonUtf8 = Environment.GetEnvironmentVariable("PYTHONUTF8");
            try
            {
                // 强制 Emscripten 使用 UTF-8 读写临时 JS，避免中文 Windows 默认 GBK 解码失败。
                Environment.SetEnvironmentVariable("PYTHONUTF8", "1");
                WXConvertCore.WXExportError exportResult = WXConvertCore.DoExport(true);
                if (exportResult != WXConvertCore.WXExportError.SUCCEED)
                {
                    throw new BuildFailedException($"微信小游戏生成并转换失败：{exportResult}");
                }

                InstallShareCard(Path.Combine(exportRoot, "minigame"));

                // 3. 未配置 CDN 时自动同步 YooAsset 本地分包与 XHR 拦截脚本。
                if (string.IsNullOrWhiteSpace(config.ProjectConf.CDN))
                {
                    WeChatLocalYooPackagePostProcessor.ApplyToExport(exportRoot);
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("PYTHONUTF8", previousPythonUtf8);
                // 清空本机绝对路径，避免污染受 Git 跟踪的 MiniGameConfig.asset。
                config.ProjectConf.DST = string.Empty;
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
            }

            Debug.Log($"[WeChatExport] 一键出微信包完成：{Path.Combine(exportRoot, "minigame")}");
        }

        private static void InstallShareCard(string gameDirectory)
        {
            // 微信菜单直接使用包内图片，在 Unity 场景加载前也可以分享。
            var utf8 = new UTF8Encoding(false);
            string images = Path.Combine(gameDirectory, "images");
            Directory.CreateDirectory(images);
            File.Copy(Path.Combine(Application.dataPath, "Editor/WeChatArt/ShareCard.jpg"),
                Path.Combine(images, "ShareCard.jpg"), true);
            File.WriteAllText(Path.Combine(gameDirectory, SHARESCRIPT), SHARESCRIPTCONTENT, utf8);

            // 重复导出时用模块替换旧回调，避免新旧回调同时注册。
            const string LEGACYSHARECALLBACK = "wx.onShareAppMessage(() => ({ imageUrl: 'images/ShareCard.jpg' }));";
            string shareImport = $"require('./{SHARESCRIPT}');";
            string entry = Path.Combine(gameDirectory, "game.js");
            string originalEntry = File.ReadAllText(entry);
            string updatedEntry = originalEntry.Replace(LEGACYSHARECALLBACK, string.Empty);
            if (!updatedEntry.Contains(shareImport))
                updatedEntry += "\n" + shareImport + "\n";

            if (updatedEntry != originalEntry)
                File.WriteAllText(entry, updatedEntry, utf8);
        }

        private static void EnsureDefaultPackageBuilt()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string catalogPath = Path.Combine(
                Application.streamingAssetsPath, "yoo", PACKAGENAME, "BuildinCatalog.bytes");
            string stampPath = Path.Combine(projectRoot, STAMPRELATIVEPATH);
            string currentFingerprint = ComputeDefaultPackageFingerprint(projectRoot);

            // 内置目录存在且资产指纹与上次 WebGL 构建一致时跳过重复打包。
            if (File.Exists(catalogPath) && File.Exists(stampPath))
            {
                string previousFingerprint = File.ReadAllText(stampPath, Encoding.UTF8).Trim();
                if (string.Equals(previousFingerprint, currentFingerprint, StringComparison.Ordinal))
                {
                    Debug.Log("[WeChatExport] DefaultPackage 资源无变更，跳过重打 YooAsset 资源包。");
                    return;
                }
            }

            string version = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
            GamePackageBuildService.Build(PACKAGENAME, version, true);
            Directory.CreateDirectory(Path.GetDirectoryName(stampPath));
            File.WriteAllText(stampPath, currentFingerprint, new UTF8Encoding(false));
        }

        private static string ComputeDefaultPackageFingerprint(string projectRoot)
        {
            var entries = new List<string>();
            entries.Add("Target:" + BuildTarget.WebGL);

            string collectorFile = Path.Combine(projectRoot, COLLECTORSETTINGPATH);
            AppendFileEntry(entries, projectRoot, collectorFile);

            // 收集 DefaultPackage 全部资源目录及文件时间戳，任一增删改都会触发重打。
            AssetBundleCollectorPackage targetPackage = null;
            foreach (AssetBundleCollectorPackage package in AssetBundleCollectorSettingData.Setting.Packages)
            {
                if (package.PackageName == PACKAGENAME)
                {
                    targetPackage = package;
                    break;
                }
            }

            if (targetPackage != null)
            {
                foreach (AssetBundleCollectorGroup group in targetPackage.Groups)
                {
                    foreach (AssetBundleCollector collector in group.Collectors)
                    {
                        if (string.IsNullOrWhiteSpace(collector.CollectPath))
                        {
                            continue;
                        }
                        string fullPath = Path.Combine(projectRoot, collector.CollectPath);
                        if (Directory.Exists(fullPath))
                        {
                            AppendDirectoryEntries(entries, projectRoot, fullPath);
                        }
                        else if (File.Exists(fullPath))
                        {
                            AppendFileEntry(entries, projectRoot, fullPath);
                        }
                    }
                }
            }

            entries.Sort(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(string.Join("\n", entries));
                byte[] hash = sha.ComputeHash(bytes);
                var builder = new StringBuilder(hash.Length * 2);
                for (int index = 0; index < hash.Length; index++)
                {
                    builder.Append(hash[index].ToString("x2", CultureInfo.InvariantCulture));
                }
                return builder.ToString();
            }
        }

        private static void AppendDirectoryEntries(List<string> entries, string projectRoot, string directoryPath)
        {
            foreach (string filePath in Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories))
            {
                AppendFileEntry(entries, projectRoot, filePath);
            }
        }

        private static void AppendFileEntry(List<string> entries, string projectRoot, string filePath)
        {
            if (!File.Exists(filePath))
            {
                return;
            }
            var info = new FileInfo(filePath);
            string relativePath = filePath.StartsWith(projectRoot, StringComparison.OrdinalIgnoreCase)
                ? filePath.Substring(projectRoot.Length).TrimStart('\\', '/')
                : filePath;
            entries.Add($"{relativePath.Replace('\\', '/')}|{info.Length}|{info.LastWriteTimeUtc.Ticks}");
        }
    }
}
