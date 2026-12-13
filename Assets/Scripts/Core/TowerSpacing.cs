namespace SimpleTowerDefense.Core
{
    public static class TowerSpacing
    {
        public static bool Near(Cell a, Cell b)
        {
            int dx = a.X - b.X;
            int dy = a.Y - b.Y;
            if (dx < 0)
                dx = -dx;
            if (dy < 0)
                dy = -dy;
            int reach = dx > dy ? dx : dy;
            return reach <= 1;
        }

        public static bool NearRoad(LevelSpec level, Cell cell)
        {
            if (level == null || level.Path == null)
                return false;
            for (int i = 0; i < level.Path.Length; i++)
            {
                if (Near(level.Path[i], cell))
                    return true;
            }

            return false;
        }
    }
}
