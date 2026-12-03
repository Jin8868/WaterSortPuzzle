namespace Game.WaterSortPuzzle
{
    internal static class WaterSortStars
    {
        internal const int TWOSTAREXTRAMOVES = 3; // 二星相对最优步数允许额外多出的步数。

        internal static int? Calculate(LevelSummary level, bool completed, int moveCount)
        {
            // 无尽挑战使用积分记录，没有基于最优步数的星级。
            if (level.IsInfinity)
                return null;

            if (!completed)
                return 0;

            // 旧题保留通关记录，但没有可与当前题目比较的步数。
            if (moveCount < 0 || level.OptimalSteps < 0)
                return 1;

            if (moveCount <= level.OptimalSteps)
                return 3;

            return moveCount - level.OptimalSteps <= TWOSTAREXTRAMOVES ? 2 : 1;
        }
    }
}
