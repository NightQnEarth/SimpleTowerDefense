using UnityEngine;
using UnityEngine.UI;

namespace SimpleTowerDefense.Game
{
    public static class UiChrome
    {
        public static readonly Color Ink = new Color(0.28f, 0.15f, 0.07f, 1f);
        public static readonly Color Cream = new Color(0.99f, 0.95f, 0.86f, 1f);
        public static readonly Color MuteInk = new Color(0.36f, 0.32f, 0.27f, 1f);

        public static Sprite Panel { get; private set; }
        public static Sprite Button { get; private set; }
        public static Sprite ButtonMuted { get; private set; }
        public static Sprite ButtonActive { get; private set; }

        enum Kind
        {
            Panel,
            Button,
            Muted,
            Active
        }

        public static void Ensure()
        {
            if (Panel != null)
                return;
            Panel = Make(64, 64, 14, Kind.Panel);
            Button = Make(64, 40, 10, Kind.Button);
            ButtonMuted = Make(64, 40, 10, Kind.Muted);
            ButtonActive = Make(64, 40, 10, Kind.Active);
        }

        static Sprite Make(int width, int height, int border, Kind kind)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "Ui" + kind;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = Paint(x, y, width, height, border, kind);
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static Color32 Paint(int x, int y, int width, int height, int border, Kind kind)
        {
            int left = x;
            int right = width - 1 - x;
            int bottom = y;
            int top = height - 1 - y;
            int edge = left;
            if (right < edge)
                edge = right;
            if (bottom < edge)
                edge = bottom;
            if (top < edge)
                edge = top;

            bool lit = top + left <= bottom + right;
            if (kind == Kind.Active && edge <= 2)
                return edge == 0 ? Rgb(96, 56, 12) : Rgb(244, 198, 72);
            bool stud = Stud(x, y, width, height);
            if (stud && edge > 0 && edge < border)
                return kind == Kind.Muted ? Rgb(176, 164, 148) : Rgb(244, 224, 170);

            if (edge == 0)
                return kind == Kind.Active ? Rgb(228, 176, 64) : Rgb(42, 24, 14);
            if (edge == 1)
                return lit ? Rgb(232, 196, 128) : Rgb(58, 32, 16);

            if (edge < border)
            {
                Color32 plank = kind == Kind.Muted
                    ? (lit ? Rgb(132, 120, 108) : Rgb(104, 96, 86))
                    : (lit ? Rgb(156, 102, 48) : Rgb(112, 68, 30));
                if ((x + y) % 6 == 0)
                    plank = Darken(plank);
                if (edge == border - 1)
                    return Rgb(48, 26, 14);
                if (kind == Kind.Panel && edge == border - 2)
                    return Rgb(176, 132, 64);
                return plank;
            }

            if (kind == Kind.Panel)
            {
                Color32 paper = ((x / 2) + (y / 3)) % 9 == 0 ? Rgb(196, 160, 104) : Rgb(214, 180, 122);
                return paper;
            }

            if (kind == Kind.Muted)
                return top < height / 2 ? Rgb(128, 118, 106) : Rgb(116, 108, 98);

            Color32 face = top < height / 2 ? Rgb(196, 132, 60) : Rgb(168, 108, 44);
            if (kind == Kind.Active && top < 3)
                face = Rgb(214, 154, 72);
            return face;
        }

        static bool Stud(int x, int y, int width, int height)
        {
            return Dot(x, y, 4, 4)
                || Dot(x, y, width - 6, 4)
                || Dot(x, y, 4, height - 6)
                || Dot(x, y, width - 6, height - 6);
        }

        static bool Dot(int x, int y, int cx, int cy)
        {
            return x >= cx && x <= cx + 1 && y >= cy && y <= cy + 1;
        }

        static Color32 Rgb(int r, int g, int b)
        {
            return new Color32((byte)r, (byte)g, (byte)b, 255);
        }

        static Color32 Darken(Color32 color)
        {
            return new Color32((byte)(color.r * 3 / 4), (byte)(color.g * 3 / 4), (byte)(color.b * 3 / 4), 255);
        }
    }

    public sealed class SafeArea : MonoBehaviour
    {
        Rect _last = new Rect(-1f, -1f, -1f, -1f);
        RectTransform _rect;

        void Awake()
        {
            _rect = GetComponent<RectTransform>();
            Apply();
        }

        void Update()
        {
            if (_last != Screen.safeArea)
                Apply();
        }

        void Apply()
        {
            if (_rect == null || Screen.width < 2 || Screen.height < 2)
                return;
            _last = Screen.safeArea;
            Vector2 min = _last.position;
            Vector2 max = _last.position + _last.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;
            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
