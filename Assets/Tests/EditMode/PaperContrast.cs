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
        // Unity's live CanvasScaler reads the host Game view before every render.
        // Keep the requested test resolution through ForceUpdateCanvases.
        internal static void Fit(ShopHud hud,Rect safe,int width,int height,float density)
        {
            var canvas=hud.Safe.GetComponentInParent<Canvas>();
            var scaler=canvas.GetComponent<CanvasScaler>();
            Assert.That(scaler.uiScaleMode,Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.matchWidthOrHeight,Is.EqualTo(.5f));
            Assert.That(scaler.referenceResolution,Is.EqualTo(new Vector2(1920,1080)));
            scaler.enabled=false;
            canvas.scaleFactor=Mathf.Sqrt(width*height/(1920f*1080));
            hud.Fit(safe,width,height,density);
        }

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

        public static bool Darker(Color32 pressed,Color32 rest) =>
            Luminance(pressed,Color.white)<Luminance(rest,Color.white);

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

        // New stationery uses the source PNG for coverage only. The active
        // pigments come from the theme. The player also samples behind the
        // actual glyphs, including shadows, panel fibre and the 3D backdrop.
        readonly HashSet<(Color32,Color32)> inks=new HashSet<(Color32,Color32)>();
        public void Check(Text label,BakeryTheme theme)
        {
            var sheet=label.GetComponentInParent<PaperSurface>();
            Assert.That(sheet,Is.Not.Null,label.text);
            Assert.That(label.font,Is.SameAs(theme.typeface));
            Assert.That(label.color.a,Is.EqualTo(1));
            Assert.That(label.lineSpacing,Is.EqualTo(theme.leading));
            Assert.That(label.resizeTextForBestFit ? label.resizeTextMinSize : label.fontSize,
                Is.GreaterThanOrEqualTo(theme.minimum));
            Assert.That(sheet.Ground.hasBorder);
            Assert.That(sheet.Ground.type,Is.EqualTo(Image.Type.Sliced));
            Assert.That(sheet.Ground.material.shader,Is.SameAs(theme.print));
            Assert.That(sheet.Ground.material.GetTexture("_Fibre"),Is.SameAs(theme.fibre));
            foreach (char c in label.text)
                if (!char.IsWhiteSpace(c)) Assert.That(label.font.HasCharacter(c), Is.True, c.ToString());
            void Colour(Color32 bg)
            {
                Color32 fg=label.color;
                if (!inks.Add((fg,bg))) return;
                double f=Luminance(fg,Color.white),b=Luminance(bg,Color.white);
                double contrast=(Math.Max(f,b)+.05)/(Math.Min(f,b)+.05);
                Assert.That(contrast,Is.GreaterThanOrEqualTo(theme.minContrast),label.text);
                minimum=Math.Min(minimum,contrast);
            }
            Colour(sheet.Ground.color);
            if (sheet.GetComponent<Button>())
            {
                Colour(theme[Pigment.Cream200]);
                if (sheet.fill==Pigment.Cheese400) Colour(theme[Pigment.Cheese500]);
            }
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

        public void Report() => Debug.Log($"Bakery source contrast {minimum:F2}:1 in {regions.Count} regions, {inks.Count} ink pairs");
    }
}
