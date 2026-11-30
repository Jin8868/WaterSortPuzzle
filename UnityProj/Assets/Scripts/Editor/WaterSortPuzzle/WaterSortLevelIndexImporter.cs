using System;
using System.Collections.Generic;
using System.IO;
using Game.WaterSortPuzzle;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    internal sealed class WaterSortLevelIndexImporter : AssetPostprocessor
    {
        private const string LEVELDIRECTORY = "Assets/Res/Config/WaterSortLevels"; // 关卡源文件目录。
        private const string INDEXPATH = "Assets/Res/Config/WaterSortLevelIndex.json"; // 打包到首屏的选关索引。
        private const string RESROOT = "Assets/Res/"; // 项目资源地址的公共根目录。

        private static void OnPostprocessAllAssets(
            string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            // 索引位于源目录外，导入生成结果时不会再次触发生成。
            if (!ContainsLevel(importedAssets) && !ContainsLevel(deletedAssets)
                && !ContainsLevel(movedAssets) && !ContainsLevel(movedFromAssetPaths))
                return;

            RebuildIndex();
        }

        private static bool ContainsLevel(string[] paths)
        {
            foreach (string path in paths)
            {
                if (path.StartsWith(LEVELDIRECTORY + "/", StringComparison.Ordinal)
                    && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static void RebuildIndex()
        {
            // 在编辑期校验完整布局，按编号组织摘要，文件名仅用于资源寻址。
            var entries = new SortedDictionary<int, LevelIndexEntry>();
            foreach (string file in Directory.GetFiles(LEVELDIRECTORY, "*.json", SearchOption.AllDirectories))
            {
                string json = File.ReadAllText(file);
                LevelDefinition level = WaterSortLevelCatalog.Parse(json);
                var entry = JsonUtility.FromJson<LevelIndexEntry>(JsonUtility.ToJson(level));
                string assetPath = file.Replace('\\', '/');
                entry.Address = Path.ChangeExtension(assetPath.Substring(RESROOT.Length), null);
                entries.Add(level.ID, entry);
            }

            var index = new WaterSortLevelIndex { Levels = new LevelIndexEntry[entries.Count] };
            for (int position = 0; position < index.Levels.Length; position++)
            {
                if (!entries.TryGetValue(position + 1, out LevelIndexEntry entry))
                    throw new InvalidDataException($"关卡编号不连续，缺少第 {position + 1} 关。");

                index.Levels[position] = entry;
            }

            string content = JsonUtility.ToJson(index);
            if (File.Exists(INDEXPATH) && File.ReadAllText(INDEXPATH) == content)
                return;

            File.WriteAllText(INDEXPATH, content);
            AssetDatabase.ImportAsset(INDEXPATH);
        }
    }
}
