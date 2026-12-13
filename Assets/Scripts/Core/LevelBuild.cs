namespace SimpleTowerDefense.Core
{
    public static class LevelBuild
    {
        public static bool TryFindOpenCell(LevelSpec level, out Cell cell)
        {
            cell = default;
            if (level == null)
                return false;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    var candidate = new Cell(x, y);
                    Vec2 shift;
                    if (!level.InBounds(candidate) || level.Blocked.Contains(candidate) || !TowerSpacing.TryFit(level.Path, candidate, out shift))
                        continue;
                    cell = candidate;
                    return true;
                }
            }

            return false;
        }

        public static int CountOpenCells(LevelSpec level)
        {
            if (level == null)
                return 0;
            int count = 0;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                {
                    var candidate = new Cell(x, y);
                    Vec2 shift;
                    if (level.InBounds(candidate) && !level.Blocked.Contains(candidate) && TowerSpacing.TryFit(level.Path, candidate, out shift))
                        count += 1;
                }
            }

            return count;
        }
    }
}
