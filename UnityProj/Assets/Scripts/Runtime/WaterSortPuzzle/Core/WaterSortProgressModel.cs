using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using AlloyFramework;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Game.WaterSortPuzzle
{
    /// <summary>管理有限关卡成绩、无尽最高分与本地进度存档。</summary>
    internal sealed partial class WaterSortProgressModel : ModelBase
    {
        private const string FILENAME = "WaterSortProgress.json"; // 本地进度存档文件名。
        private const int SAVEVERSION = 6; // 第六版将第三关旧布局的成绩转为历史通关。

        private ProgressData m_progress; // 已成功加载或保存的进度快照。

        private ProgressData Progress => m_progress
            ?? throw new InvalidOperationException("关卡进度尚未加载。");

        internal async UniTask LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (m_progress != null)
                return;

            string json = await WaterSortLocalStorage.ReadTextAsync(FILENAME, cancellationToken);

            // 首次启动使用空存档；现有存档须通过验证后才替换内存数据。
            cancellationToken.ThrowIfCancellationRequested();
            m_progress ??= json == null
                ? new ProgressData { Version = SAVEVERSION, Records = new List<LevelRecord>() }
                : ReadProgress(json);
        }

        internal int GetBestScore(int levelID)
        {
            int index = FindRecordIndex(levelID);
            return index >= 0 ? Progress.Records[index].BestScore : 0;
        }

        internal bool IsCompleted(int levelID)
        {
            if (levelID < 1 || levelID > WaterSortLevelCatalog.Count)
                return false;

            int index = FindRecordIndex(levelID);
            if (index < 0)
                return false;

            LevelRecord record = Progress.Records[index];
            return WaterSortLevelCatalog.GetSummary(levelID).IsInfinity
                ? record.BestScore > 0
                : record.HasCompletion || record.CompletedByGM || record.CompletedPreviousLayout;
        }

        internal bool IsUnlocked(int levelID)
        {
            if (levelID < 1 || levelID > WaterSortLevelCatalog.Count)
                return false;

            int prerequisiteID = WaterSortLevelCatalog.GetSummary(levelID).PrerequisiteID;
            if (prerequisiteID == 0 || (IsCompleted(prerequisiteID) && (levelID != 4 || IsCompleted(2))))
                return true;

            int index = FindRecordIndex(levelID);
            return index >= 0 && (Progress.Records[index].UnlockedByGM
                || Progress.Records[index].UnlockedBeforeReorder);
        }

        internal bool TryGetLevelRecord(int levelID, out int bestMoveCount, out float fastestSeconds)
        {
            int index = FindRecordIndex(levelID);
            if (index >= 0 && Progress.Records[index].HasCompletion)
            {
                LevelRecord record = Progress.Records[index];
                bestMoveCount = record.BestMoveCount;
                fastestSeconds = record.FastestSeconds;
                return true;
            }

            bestMoveCount = -1;
            fastestSeconds = -1f;
            return false;
        }

        internal void RecordCompletion(int levelID, int moveCount, float elapsedSeconds)
        {
            if (!IsUnlocked(levelID) || WaterSortLevelCatalog.GetSummary(levelID).IsInfinity
                || moveCount < 0 || !IsValidTime(elapsedSeconds))
                return;

            int index = FindRecordIndex(levelID);
            if (index >= 0 && Progress.Records[index].HasCompletion)
            {
                // 最少步数与最快用时分别比较，可以来自不同的通关回合。
                LevelRecord previousRecord = Progress.Records[index];
                if (moveCount >= previousRecord.BestMoveCount && elapsedSeconds >= previousRecord.FastestSeconds)
                    return;

                moveCount = Math.Min(moveCount, previousRecord.BestMoveCount);
                elapsedSeconds = Math.Min(elapsedSeconds, previousRecord.FastestSeconds);
            }

            LevelRecord record = index >= 0 ? Progress.Records[index] : new LevelRecord { LevelID = levelID };
            record.HasCompletion = true;
            record.BestMoveCount = moveCount;
            record.FastestSeconds = elapsedSeconds;
            SaveRecord(index, record);
        }

        internal void RecordBestScore(int levelID, int score)
        {
            if (score <= 0 || !IsUnlocked(levelID) || !WaterSortLevelCatalog.GetSummary(levelID).IsInfinity)
                return;

            int index = FindRecordIndex(levelID);
            if (index >= 0 && score <= Progress.Records[index].BestScore)
                return;

            LevelRecord record = index >= 0 ? Progress.Records[index] : new LevelRecord { LevelID = levelID };
            record.BestScore = score;
            SaveRecord(index, record);
        }

        internal int GetHintRemaining(LevelDefinition level)
        {
            int index = FindRecordIndex(level.ID);
            return index >= 0 && Progress.Records[index].HasHintBalance
                ? Progress.Records[index].HintRemaining : level.FreeHintCount;
        }

        internal int GetReverseRemaining(LevelDefinition level)
        {
            int index = FindRecordIndex(level.ID);
            return index >= 0 && Progress.Records[index].HasReverseBalance
                ? Progress.Records[index].ReverseRemaining : level.ReverseCount;
        }

        internal void SaveHintRemaining(int levelID, int remaining)
        {
            int index = FindRecordIndex(levelID);
            LevelRecord record = index >= 0 ? Progress.Records[index] : new LevelRecord { LevelID = levelID };
            int previous = record.HasHintBalance
                ? record.HintRemaining : WaterSortLevelCatalog.Get(levelID).FreeHintCount;
            record.HintsUsed += Math.Max(0, previous - remaining);
            record.HasHintBalance = true;
            record.HintRemaining = remaining;
            SaveRecord(index, record, keepBalance: true);
        }

        internal void SaveReverseRemaining(int levelID, int remaining)
        {
            int index = FindRecordIndex(levelID);
            LevelRecord record = index >= 0 ? Progress.Records[index] : new LevelRecord { LevelID = levelID };
            int previous = record.HasReverseBalance
                ? record.ReverseRemaining : WaterSortLevelCatalog.Get(levelID).ReverseCount;
            record.ReversesUsed += Math.Max(0, previous - remaining);
            record.HasReverseBalance = true;
            record.ReverseRemaining = remaining;
            SaveRecord(index, record, keepBalance: true);
        }

        internal void CompleteNormalLevelsThrough(int targetNumber)
        {
            // 选关页按目录顺序显示普通关；跳过无尽关和独立挑战的内部 ID。
            var records = new List<LevelRecord>(Progress.Records);
            int normalNumber = 0;
            bool changed = false;
            for (int id = 1; id <= WaterSortLevelCatalog.Count; id++)
            {
                if (WaterSortLevelCatalog.GetSummary(id).IsChallenge)
                    continue;

                normalNumber++;
                if (!IsCompleted(id))
                {
                    int index = FindRecordIndex(id);
                    LevelRecord record = index < 0 ? new LevelRecord { LevelID = id } : records[index];
                    record.CompletedByGM = true;
                    if (index < 0)
                        records.Add(record);
                    else
                        records[index] = record;
                    changed = true;
                }

                if (normalNumber == targetNumber)
                {
                    if (changed)
                        SaveRecords(records);
                    return;
                }
            }

            throw new ArgumentOutOfRangeException(nameof(targetNumber), $"请输入 1 到 {normalNumber} 的普通关卡序号。");
        }

        internal void UnlockLevelsForGM(int? endlessNumber = null)
        {
            // 指定序号时只解锁无尽前 N 关；不指定时解锁整个目录，包含独立挑战。
            var records = new List<LevelRecord>(Progress.Records);
            bool changed = false;
            int number = 0;
            for (int id = 1; id <= WaterSortLevelCatalog.Count; id++)
            {
                if (endlessNumber.HasValue && !WaterSortLevelCatalog.GetSummary(id).IsInfinity)
                    continue;

                number++;
                if (!IsUnlocked(id))
                {
                    int index = FindRecordIndex(id);
                    LevelRecord record = index < 0 ? new LevelRecord { LevelID = id } : records[index];
                    record.UnlockedByGM = true;
                    if (index < 0)
                        records.Add(record);
                    else
                        records[index] = record;
                    changed = true;
                }

                if (number == endlessNumber)
                    break;
            }

            // 无效输入丢弃暂存修改；成功时只写一次，不生成成绩或推进通关状态。
            if (endlessNumber.HasValue && number != endlessNumber)
                throw new ArgumentOutOfRangeException(nameof(endlessNumber), $"请输入 1 到 {number} 的无尽关卡序号。");
            if (changed)
                SaveRecords(records);
        }

        internal void DeleteSave()
        {
            // 先删除持久化存档，删除成功后再发布空快照。
            WaterSortLocalStorage.Delete(FILENAME);
            m_progress = new ProgressData { Version = SAVEVERSION, Records = new List<LevelRecord>() };
        }

        private static ProgressData ReadProgress(string json)
        {
            ProgressData progress;
            try
            {
                progress = JsonUtility.FromJson<ProgressData>(json);
            }
            catch (ArgumentException exception)
            {
                throw new InvalidDataException("无法解析关卡进度存档。", exception);
            }

            // 读取时拒绝版本不兼容、字段无效和关卡记录重复的存档。
            if (progress == null || progress.Records == null
                || (progress.Version < 1 || progress.Version > SAVEVERSION))
                throw new InvalidDataException("关卡进度存档的结构或版本无效。");

            var levelIDs = new HashSet<int>();
            foreach (LevelRecord record in progress.Records)
            {
                bool validResult = record.HasCompletion
                    ? record.BestScore == 0 && record.BestMoveCount >= 0 && IsValidTime(record.FastestSeconds)
                    : (record.BestScore > 0 || ((record.CompletedByGM || record.UnlockedByGM
                            || record.UnlockedBeforeReorder || record.CompletedPreviousLayout
                            || record.HasHintBalance || record.HasReverseBalance) && record.BestScore == 0))
                        && record.BestMoveCount == 0 && record.FastestSeconds == 0f;
                if (record.LevelID < 1 || !validResult || !levelIDs.Add(record.LevelID)
                    || record.HintRemaining < -1 || record.ReverseRemaining < -1
                    || record.HintsUsed < 0 || record.ReversesUsed < 0)
                    throw new InvalidDataException($"关卡进度存档包含无效记录，关卡编号 {record.LevelID}。");
            }

            if (progress.Version == 1)
                MigrateLevelOrder(progress);
            if (progress.Version == 2)
            {
                // 已替换的普通谜题保留通关与解锁，旧题步数和用时不能参与新题评星。
                for (int index = 0; index < progress.Records.Count; index++)
                {
                    LevelRecord record = progress.Records[index];
                    bool replaced = (record.LevelID >= 3 && record.LevelID <= 12)
                        || (record.LevelID >= 15 && record.LevelID <= 32);
                    if (!replaced || !record.HasCompletion)
                        continue;

                    record.HasCompletion = false;
                    record.CompletedPreviousLayout = true;
                    record.BestMoveCount = 0;
                    record.FastestSeconds = 0f;
                    progress.Records[index] = record;
                }
                progress.Version = 3;
            }
            if (progress.Version == 3)
            {
                MigrateSecondAndThirdLevels(progress);
                progress.Version = 4;
            }
            if (progress.Version == 4)
            {
                // 旧版只有使用提示或领取视频提示才会写入余额。已开启的引导不结转剩余步数。
                for (int index = 0; index < progress.Records.Count; index++)
                {
                    LevelRecord record = progress.Records[index];
                    if (!record.HasHintBalance)
                        continue;
                    record.HintRemaining = 0;
                    record.HintsUsed = 1;
                    progress.Records[index] = record;
                }
                progress.Version = 5;
            }
            if (progress.Version == 5)
            {
                // 保留第三关通关状态和已用额度，新布局重新记录步数和耗时。
                for (int index = 0; index < progress.Records.Count; index++)
                {
                    LevelRecord record = progress.Records[index];
                    if (record.LevelID != 3 || !record.HasCompletion)
                        continue;
                    record.CompletedPreviousLayout = true;
                    record.HasCompletion = false;
                    record.BestMoveCount = 0;
                    record.FastestSeconds = 0f;
                    progress.Records[index] = record;
                    break;
                }
                progress.Version = SAVEVERSION;
            }
            return progress;
        }

        private static void MigrateLevelOrder(ProgressData progress)
        {
            // 旧版普通关 7、5、6 分别移动到新版 5、6、7，成绩随原题迁移。
            var completed = new HashSet<int>();
            var positions = new Dictionary<int, int>();
            for (int index = 0; index < progress.Records.Count; index++)
            {
                LevelRecord record = progress.Records[index];
                if (record.HasCompletion || record.CompletedByGM)
                    completed.Add(record.LevelID);

                record.LevelID = MapPreviousLevel(record.LevelID);
                progress.Records[index] = record;
                positions.Add(record.LevelID, index);
            }

            // 保留此前能进入的题目，包括尚未产生通关记录的下一关。
            for (int previousID = 5; previousID <= 8; previousID++)
            {
                if (!completed.Contains(previousID - 1) && !completed.Contains(previousID))
                    continue;

                int levelID = MapPreviousLevel(previousID);
                if (positions.TryGetValue(levelID, out int position))
                {
                    LevelRecord record = progress.Records[position];
                    record.UnlockedBeforeReorder = true;
                    progress.Records[position] = record;
                }
                else
                {
                    progress.Records.Add(new LevelRecord { LevelID = levelID, UnlockedBeforeReorder = true });
                }
            }

            progress.Version = 2;
        }

        private static int MapPreviousLevel(int levelID)
        {
            if (levelID == 7) return 5;
            if (levelID == 5 || levelID == 6) return levelID + 1;
            return levelID;
        }

        private static bool IsValidTime(float seconds)
        {
            return seconds >= 0f && !float.IsInfinity(seconds);
        }

        private int FindRecordIndex(int levelID)
        {
            List<LevelRecord> records = Progress.Records;
            for (int index = 0; index < records.Count; index++)
            {
                if (records[index].LevelID == levelID)
                    return index;
            }

            return -1;
        }

        private void SaveRecord(int index, LevelRecord record, bool keepBalance = false)
        {
            // 在写盘前构建新快照，保存失败时仍以旧存档为准。
            var records = new List<LevelRecord>(Progress.Records);
            if (index < 0)
                records.Add(record);
            else
            {
                record.UnlockedByGM = records[index].UnlockedByGM;
                record.UnlockedBeforeReorder = records[index].UnlockedBeforeReorder;
                records[index] = record;
            }

            SaveRecords(records, keepBalance);
        }

        private void SaveRecords(List<LevelRecord> records, bool keepBalance = false)
        {
            var pendingProgress = new ProgressData { Version = SAVEVERSION, Records = records };
            // 已提交的倒水与视频奖励无法回滚，写盘失败后仍在当前会话使用最新额度。
            if (keepBalance)
                m_progress = pendingProgress;
            WaterSortLocalStorage.WriteText(FILENAME, JsonUtility.ToJson(pendingProgress));
            m_progress = pendingProgress;
        }

        [Serializable]
        private sealed class ProgressData
        {
            /// <summary>存档结构版本。</summary>
            public int Version;

            /// <summary>以关卡编号区分的已保存成绩。</summary>
            public List<LevelRecord> Records;
        }

        [Serializable]
        private struct LevelRecord
        {
            /// <summary>本关有独立于关卡初始配置的提示余额。</summary>
            public bool HasHintBalance;
            /// <summary>本关剩余免费提示次数。</summary>
            public int HintRemaining;
            /// <summary>本关累计开启的免费提示次数。</summary>
            public int HintsUsed;
            /// <summary>本关有独立于关卡初始配置的撤回余额。</summary>
            public bool HasReverseBalance;
            /// <summary>本关剩余撤回次数。</summary>
            public int ReverseRemaining;
            /// <summary>本关累计消耗的有限撤回次数。</summary>
            public int ReversesUsed;

            /// <summary>关卡目录中的唯一编号。</summary>
            public int LevelID;

            /// <summary>该记录是否保存了有限关卡的通关成绩。</summary>
            public bool HasCompletion;

            /// <summary>由 GM 标记通关，个人成绩在玩家实际通关时记录。</summary>
            public bool CompletedByGM;

            /// <summary>GM 直接授予进入权限，独立于通关和得分。</summary>
            public bool UnlockedByGM;

            /// <summary>调整关卡顺序之前已开放的原题。</summary>
            public bool UnlockedBeforeReorder;

            /// <summary>通关过旧版布局，可继续解锁后续关卡。</summary>
            public bool CompletedPreviousLayout;

            /// <summary>有限关卡最少步数。</summary>
            public int BestMoveCount;

            /// <summary>有限关卡最快用时，单位为秒。</summary>
            public float FastestSeconds;

            /// <summary>无尽关卡最高分。</summary>
            public int BestScore;
        }
    }
}
