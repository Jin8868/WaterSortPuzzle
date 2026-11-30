using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace Game.WaterSortPuzzle
{
    /// <summary>
    /// 跨平台本地存档读写辅助类：微信小游戏走原生持久化缓存，其余平台走持久化目录原子文件读写。
    /// </summary>
    internal static class WaterSortLocalStorage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        private const string STORAGEKEYPREFIX = "WaterSortPuzzle_"; // 微信本地存储键名前缀，避免与其他键冲突。
#endif

        internal static async UniTask<string> ReadTextAsync(string fileName, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
#if UNITY_WEBGL && !UNITY_EDITOR
            string key = STORAGEKEYPREFIX + fileName;
            if (!WX.StorageHasKeySync(key))
            {
                return null;
            }

            string content = WX.StorageGetStringSync(key, string.Empty);
            await UniTask.CompletedTask;
            return string.IsNullOrEmpty(content) ? null : content;
#else
            string path = Path.Combine(Application.persistentDataPath, fileName);
            try
            {
                using (var reader = new StreamReader(path))
                {
                    return await reader.ReadToEndAsync();
                }
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
#endif
        }

        internal static void WriteText(string fileName, string content)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // 微信小游戏下 System.IO.File 位于内存文件系统，重启会清空，必须改走微信原生持久化存储。
            WX.StorageSetStringSync(STORAGEKEYPREFIX + fileName, content ?? string.Empty);
#else
            string directory = Application.persistentDataPath;
            string path = Path.Combine(directory, fileName);
            string temporaryPath = path + ".tmp";

            // 先写入同目录临时文件再原子替换正式文件，避免半写内容被当成有效存档读取。
            Directory.CreateDirectory(directory);
            File.WriteAllText(temporaryPath, content ?? string.Empty);
            if (File.Exists(path))
            {
                File.Replace(temporaryPath, path, null);
            }
            else
            {
                File.Move(temporaryPath, path);
            }
#endif
        }

        internal static void Delete(string fileName)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            string key = STORAGEKEYPREFIX + fileName;
            if (WX.StorageHasKeySync(key))
            {
                WX.StorageDeleteKeySync(key);
            }
#else
            string directory = Application.persistentDataPath;
            try
            {
                string path = Path.Combine(directory, fileName);
                File.Delete(path + ".tmp");
                File.Delete(path);
            }
            catch (DirectoryNotFoundException)
            {
                // 首次启动尚未创建存档目录时，磁盘已处于空档状态。
            }
#endif
        }
    }
}
