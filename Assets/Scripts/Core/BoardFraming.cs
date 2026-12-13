namespace SimpleTowerDefense.Core
{
    public static class BoardFraming
    {
        public const float TopInset = 0.06f;
        public const float BottomInset = 0.10f;
        public const float SidePad = 1f;

        public static void Compute(
            int width,
            int height,
            float aspect,
            out float orthographicSize,
            out float cameraY)
        {
            if (aspect < 0.5f)
                aspect = 0.5f;
            float usable = 1f - TopInset - BottomInset;
            if (usable < 0.2f)
                usable = 0.2f;
            float sizeByHeight = height / (2f * usable);
            float sizeByWidth = width / (2f * aspect * SidePad);
            orthographicSize = sizeByHeight > sizeByWidth ? sizeByHeight : sizeByWidth;
            cameraY = height * 0.5f - orthographicSize * (BottomInset - TopInset);
        }

        public static float MapFillRatio(int width, int height, float aspect, float orthographicSize)
        {
            if (aspect < 0.5f)
                aspect = 0.5f;
            if (orthographicSize < 0.01f)
                return 0f;
            float viewH = orthographicSize * 2f;
            float viewW = viewH * aspect;
            float fillH = height / viewH;
            float fillW = width / viewW;
            return fillH < fillW ? fillH : fillW;
        }
    }
}
