namespace SimpleTowerDefense.Game
{
    public static class RoadTurns
    {
        public static int Cross(int inX, int inY, int outX, int outY)
        {
            return outX * inY - outY * inX;
        }
    }
}
