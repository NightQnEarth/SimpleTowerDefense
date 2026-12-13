namespace SimpleTowerDefense.Core
{
    public static class CampaignProgress
    {
        public static int ClampUnlocked(int unlocked, int levelCount)
        {
            if (levelCount < 1)
                levelCount = 1;
            if (unlocked < 1)
                return 1;
            if (unlocked > levelCount)
                return levelCount;
            return unlocked;
        }

        public static int AfterWin(int unlocked, int levelIndex, int levelCount)
        {
            unlocked = ClampUnlocked(unlocked, levelCount);
            if (levelIndex < 0 || levelIndex >= levelCount)
                return unlocked;
            if (levelIndex + 1 >= unlocked && unlocked < levelCount)
                return unlocked + 1;
            return unlocked;
        }

        public static string MatchEndTitle(bool won, int levelIndex, int levelCount)
        {
            if (!won)
                return "Поражение";
            if (levelCount > 0 && levelIndex >= levelCount - 1)
                return "Победа\nВы прошли кампанию!";
            return "Победа";
        }

        public static int ResetValue()
        {
            return 1;
        }
    }
}
