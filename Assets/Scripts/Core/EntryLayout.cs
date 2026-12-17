using System;

namespace CheeseCat
{
    // All coordinates are relative to the usable rectangle, in screen pixels.
    public readonly struct EntryLayout
    {
        public readonly float LogoWidth, LogoHeight, Inset, ButtonWidth, ButtonHeight, CatHeight;

        public EntryLayout(float width, float height, float density)
        {
            if (width <= 0 || height <= 0)
                throw new ArgumentOutOfRangeException(nameof(width));

            float scale = Math.Min(width / 640f, height / 360f);
            Inset = 10f * scale;
            LogoWidth = Math.Min(230f * scale, width - 2f * Inset);
            LogoHeight = LogoWidth * (165f / 800f);
            float minTouch = 44f * Math.Max(1f, density);
            ButtonHeight = Math.Min(height - 2f * Inset, Math.Max(minTouch, 67f * scale));
            ButtonWidth = Math.Min(width - 2f * Inset, Math.Max(minTouch, 150f * scale));
            CatHeight = 128f * scale;
        }

        // Cover the viewport without stretching. UV coordinates start in the lower left.
        public static (float x, float y, float width, float height) Cover(float viewport, float art)
        {
            if (viewport <= 0 || art <= 0)
                throw new ArgumentOutOfRangeException(nameof(viewport));

            float w = Math.Min(1f, viewport / art);
            float h = Math.Min(1f, art / viewport);
            return ((1f - w) / 2f, (1f - h) / 2f, w, h);
        }
    }
}
