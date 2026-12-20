using System.IO;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CheeseCat.Tests
{
    // The melon bread's reviewed picture is too pale for the cream paper of the order bubble, so the
    // game shows a deepened copy of it. The copy is tied to the reviewed file here: the same pixels in
    // the same places with the same transparency, each colour deepened by the rule in PictureTone and
    // by nothing else. Nothing is drawn, and the reviewed file itself stays in the project unchanged.
    public sealed class OrderPictureToneTests
    {
        const string Reviewed = "Assets/Art/Interface/breads/melon_pan.png";
        const string Shown = "Assets/Art/Atelier/MelonPanDeep.png";
        const string ReviewedDigest = "9ecc65a01a5e592ece30c039a3d55f43b5f5ac0d001665ba4e3680a26010d906";

        static Color32[] Pixels(string path, out int width, out int height)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(image.LoadImage(File.ReadAllBytes(path)), Is.True, path);
                width = image.width;
                height = image.height;
                return image.GetPixels32();
            }
            finally { Object.DestroyImmediate(image); }
        }

        [Test]
        public void TheMelonBreadShownIsItsReviewedPictureDeepenedAndNothingElse()
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                string hash = System.BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(Reviewed)));
                Assert.That(hash.Replace("-", "").ToLowerInvariant(), Is.EqualTo(ReviewedDigest), Reviewed);
            }
            var reviewed = Pixels(Reviewed, out int width, out int height);
            var shown = Pixels(Shown, out int shownWidth, out int shownHeight);
            Assert.That((shownWidth, shownHeight), Is.EqualTo((width, height)));
            Assert.That((width, height), Is.EqualTo((200, 158)));

            int farthest = 0, deeper = 0, opaque = 0;
            for (int i = 0; i < reviewed.Length; i++)
            {
                var artist = reviewed[i];
                var copy = shown[i];
                // The same silhouette, pixel for pixel.
                Assert.That(copy.a, Is.EqualTo(artist.a), "Transparency changed at " + i);
                byte r = artist.r, g = artist.g, b = artist.b;
                PictureTone.Deepen(ref r, ref g, ref b);
                farthest = Mathf.Max(farthest, Mathf.Abs(copy.r - r), Mathf.Abs(copy.g - g), Mathf.Abs(copy.b - b));
                // Never lighter than the artist's colour.
                Assert.That(copy.r <= artist.r && copy.g <= artist.g && copy.b <= artist.b, Is.True, "Lighter at " + i);
                if (artist.a < 255) continue;
                opaque++;
                if (copy.r < artist.r || copy.g < artist.g || copy.b < artist.b) deeper++;
            }
            // One level of rounding at most between this rule and the tool that wrote the file.
            Assert.That(farthest, Is.LessThanOrEqualTo(1));
            Assert.That(opaque, Is.EqualTo(21752));
            Assert.That(deeper, Is.GreaterThan(opaque * 9 / 10));
        }

        [Test]
        public void TheDeepenedLinesReachAnOutlinesContrastOnTheBubblesPaper()
        {
            // The paper under the picture: the clear part of speech.png's left end, inside the stitches.
            var paper = Pixels("Assets/Art/Interface/interface/speech.png", out int paperWidth, out int paperHeight);
            double light = 0;
            int counted = 0;
            for (int y = paperHeight * 27 / 100; y < paperHeight * 77 / 100; y++)
            for (int x = 54; x < 225; x++)
            {
                var c = paper[y * paperWidth + x];
                Assert.That(c.a, Is.EqualTo(255));
                light += PictureTone.Luminance(c.r, c.g, c.b);
                counted++;
            }
            light /= counted;
            Assert.That(light, Is.GreaterThan(.9));

            double Share(string path)
            {
                var pixels = Pixels(path, out _, out _);
                var solid = pixels.Where(c => c.a == 255).ToArray();
                return solid.Count(c => PictureTone.Contrast(light, PictureTone.Luminance(c.r, c.g, c.b))
                    >= Acceptance.GraphicContrast) / (double)solid.Length;
            }
            // As drawn, almost none of the melon bread reaches it (0.6%); deepened, its lines do (11.7%),
            // more than the cheese bread's (6.7%).
            Assert.That(Share(Reviewed), Is.LessThan(.01));
            Assert.That(Share(Shown), Is.GreaterThan(.1));
            Assert.That(Share(Shown), Is.GreaterThan(Share("Assets/Art/Interface/breads/cheese_bread.png")));
        }

        [Test]
        public void TheDeepenedCopyIsImportedLikeTheReviewedPictureAndShownEverywhere()
        {
            var reviewed = (TextureImporter)AssetImporter.GetAtPath(Reviewed);
            var shown = (TextureImporter)AssetImporter.GetAtPath(Shown);
            Assert.That(shown.textureType, Is.EqualTo(TextureImporterType.Sprite));
            Assert.That(shown.textureType, Is.EqualTo(reviewed.textureType));
            Assert.That(shown.spritePixelsPerUnit, Is.EqualTo(reviewed.spritePixelsPerUnit));
            Assert.That(shown.filterMode, Is.EqualTo(reviewed.filterMode));
            Assert.That(shown.mipmapEnabled, Is.EqualTo(reviewed.mipmapEnabled));
            Assert.That(shown.sRGBTexture, Is.EqualTo(reviewed.sRGBTexture));
            Assert.That(shown.alphaIsTransparency, Is.EqualTo(reviewed.alphaIsTransparency));
            Assert.That(shown.textureCompression, Is.EqualTo(reviewed.textureCompression));

            // The bubble, the investment card and the tray all show the deepened copy.
            var art = WorkshopArt.Load();
            int order = OvenDay.Orderable.ToList().FindIndex(r => r.Id == Bread.Melon);
            int loaf = OvenDay.Investments.ToList().FindIndex(r => r.Id == Bread.Melon);
            Assert.That(order >= 0 && loaf >= 0, Is.True);
            Assert.That(AssetDatabase.GetAssetPath(art.orders[order]), Is.EqualTo(Shown));
            Assert.That(art.loaves[loaf], Is.SameAs(art.orders[order]));
            Assert.That(art.OrderPicture(Bread.Melon), Is.SameAs(art.orders[order]));
            // No other bread is deepened: each of the others is its reviewed file itself.
            foreach (var sprite in art.orders.Where((_, i) => i != order))
                Assert.That(AssetDatabase.GetAssetPath(sprite), Does.StartWith("Assets/Art/Interface/breads/"));
        }
    }
}
