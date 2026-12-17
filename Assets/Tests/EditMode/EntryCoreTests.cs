using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class EntryCoreTests
    {
        [TestCase(640, 360, 0, 0, 0, 1f)]
        [TestCase(852, 393, 59, 59, 21, 1f)]
        [TestCase(800, 450, 44, 0, 20, 1f)]
        [TestCase(800, 450, 0, 44, 20, 1f)]
        [TestCase(2556, 1179, 177, 177, 63, 3f)]
        [TestCase(1280, 720, 0, 0, 0, 1f)]
        public void SafeAreaFitsWordmarkAndAction(int width, int height, int left, int right,
                                                int bottom, float density)
        {
            int w = width - left - right;
            int h = height - bottom;
            var layout = new EntryLayout(w, h, density);
            Assert.That(layout.ButtonWidth, Is.InRange(44f * density, w - layout.Inset * 2));
            Assert.That(layout.ButtonHeight, Is.GreaterThanOrEqualTo(44f * density));
            Assert.That(layout.LogoWidth, Is.LessThanOrEqualTo(w - layout.Inset * 2));
            Assert.That(layout.LogoHeight + layout.ButtonHeight + 2 * layout.Inset, Is.LessThan(h));
            var uv = EntryLayout.Cover((float)width / height, 1672f / 941f);
            Assert.That(uv.x + uv.width, Is.LessThanOrEqualTo(1f));
            Assert.That(uv.y + uv.height, Is.LessThanOrEqualTo(1f));
            Assert.That(uv.width * 1672 / (uv.height * 941), Is.EqualTo((float)width / height).Within(.001));
        }
    }
}
