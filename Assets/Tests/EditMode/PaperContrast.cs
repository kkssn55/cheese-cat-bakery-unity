using System;
using System.Collections.Generic;
using System.IO;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Source PNGs only. Actual device texture compression, antialiasing and readability still need QA.
namespace CheeseCat.Tests
{
    internal sealed class PaperContrast
    {
        readonly Dictionary<string, Pixels> decoded = new Dictionary<string, Pixels>();
        readonly HashSet<(string, Rect, Color32, Color)> regions = new HashSet<(string, Rect, Color32, Color)>();
        double minimum = double.MaxValue;

        sealed class Pixels
        {
            public readonly int Width, Height;
            public readonly Color32[] Data;
            public Pixels(string path)
            {
                var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    Assert.That(image.LoadImage(File.ReadAllBytes(path)), Is.True, path);
                    Width = image.width;
                    Height = image.height;
                    Data = image.GetPixels32();
                }
                finally { UnityEngine.Object.DestroyImmediate(image); }
            }
        }

        static double Linear(double value) =>
            value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);

        static double Luminance(Color32 c, Color tint) => .2126 * Linear(c.r * tint.r / 255.0)
            + .7152 * Linear(c.g * tint.g / 255.0) + .0722 * Linear(c.b * tint.b / 255.0);

        public void Check(Sprite sprite, Rect uv, Color32 ink, Color tint)
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            if (!regions.Add((path, uv, ink, tint))) return;
            if (!decoded.TryGetValue(path, out var pixels))
                decoded[path] = pixels = new Pixels(path);

            double text = Luminance(ink, Color.white);
            double weakest = double.MaxValue;
            int x0 = Mathf.FloorToInt(uv.xMin * pixels.Width), x1 = Mathf.CeilToInt(uv.xMax * pixels.Width);
            int y0 = Mathf.FloorToInt(uv.yMin * pixels.Height), y1 = Mathf.CeilToInt(uv.yMax * pixels.Height);
            Assert.That(x0 >= 0 && y0 >= 0 && x1 <= pixels.Width && y1 <= pixels.Height && x0 < x1 && y0 < y1,
                        Is.True, path);
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                var color = pixels.Data[y * pixels.Width + x];
                if (color.a < 255) Assert.Fail("Transparent lettering area on " + path);
                double paper = Luminance(color, tint);
                weakest = Math.Min(weakest, (Math.Max(text, paper) + .05) / (Math.Min(text, paper) + .05));
            }
            Assert.That(weakest, Is.GreaterThanOrEqualTo(Acceptance.MinTextContrast), path + " " + uv);
            minimum = Math.Min(minimum, weakest);
        }

        public void Check(Text label, Image background)
        {
            var rc = background.rectTransform;
            var corners = new Vector3[4];
            label.rectTransform.GetWorldCorners(corners);
            var bounds = rc.rect;
            if (background.preserveAspect)
            {
                var sprite = background.sprite.rect;
                float scale = Mathf.Min(bounds.width / sprite.width, bounds.height / sprite.height);
                var size = sprite.size * scale;
                bounds = new Rect(bounds.min + Vector2.Scale(bounds.size - size, rc.pivot), size);
            }
            Vector2 low = ((Vector2)rc.InverseTransformPoint(corners[0]) - bounds.min) / bounds.size;
            Vector2 high = ((Vector2)rc.InverseTransformPoint(corners[2]) - bounds.min) / bounds.size;
            // A sliced paper keeps its ends at their own size: look at the pixels that are under the lettering.
            Rect uv = PaperBox.Under(background, Rect.MinMaxRect(low.x, low.y, high.x, high.y));
            Check(background.sprite, uv, label.color, Color.white);
            var button = background.GetComponent<Button>();
            if (button != null)
            {
                Check(background.sprite, uv, label.color, button.colors.pressedColor);
                Check(background.sprite, uv, label.color, button.colors.disabledColor);
            }
            foreach (char c in label.text)
                if (!char.IsWhiteSpace(c)) Assert.That(label.font.HasCharacter(c), Is.True, c.ToString());
        }

        public void Report() => Debug.Log($"Bakery source contrast {minimum:F2}:1 in {regions.Count} regions");
    }
}
