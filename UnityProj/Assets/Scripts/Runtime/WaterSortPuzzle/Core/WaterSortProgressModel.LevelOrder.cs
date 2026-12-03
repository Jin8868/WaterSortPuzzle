namespace Game.WaterSortPuzzle
{
    internal sealed partial class WaterSortProgressModel
    {
        private static void MigrateSecondAndThirdLevels(ProgressData progress)
        {
            // 成绩属于题目，进度条上的可进入位置属于玩家；交换题目前分别记录。
            var unlocked = new bool[5];
            for (int index = 0; index < progress.Records.Count; index++)
            {
                LevelRecord record = progress.Records[index];
                if (record.LevelID > 4)
                    continue;

                bool completed = record.HasCompletion || record.CompletedByGM || record.CompletedPreviousLayout;
                if (completed || record.UnlockedBeforeReorder || record.UnlockedByGM)
                    unlocked[record.LevelID] = true;
                if (completed && record.LevelID < 4)
                    unlocked[record.LevelID + 1] = true;

                if (record.LevelID == 2 || record.LevelID == 3)
                {
                    record.LevelID = 5 - record.LevelID;
                    progress.Records[index] = record;
                }
            }

            // 标记升级前已开放的位置，包括尚未打过、没有个人成绩的下一关。
            for (int levelID = 2; levelID <= 4; levelID++)
            {
                if (!unlocked[levelID])
                    continue;

                int index = 0;
                while (index < progress.Records.Count && progress.Records[index].LevelID != levelID)
                    index++;
                if (index == progress.Records.Count)
                {
                    progress.Records.Add(new LevelRecord { LevelID = levelID, UnlockedBeforeReorder = true });
                    continue;
                }

                LevelRecord record = progress.Records[index];
                record.UnlockedBeforeReorder = true;
                progress.Records[index] = record;
            }
        }
    }
}
