using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class AcceptanceCoreTests
    {
        // External requirements stay literal here so changing both validator and layout cannot mask drift.
        [Test]
        public void ContrastIncludesTheBoundary()
        {
            Assert.That(Acceptance.Readable(4.4999), Is.False);
            Assert.That(Acceptance.Readable(4.5), Is.True);
        }

        [TestCase(360, 10)]
        [TestCase(393, 11)]
        [TestCase(720, 20)]
        [TestCase(1080, 30)]
        [TestCase(2160, 60)]
        public void TextRequiresThirtyPixelsAtReferenceHeight(int height, int minimumWholePixels)
        {
            Assert.That(Acceptance.MinTextPixels, Is.EqualTo(30));
            Assert.That(Acceptance.FitsText(minimumWholePixels - 1, height), Is.False);
            Assert.That(Acceptance.FitsText(minimumWholePixels, height), Is.True);
            Assert.That(Acceptance.FitsText(29.99f, 1080), Is.False);
            Assert.That(Acceptance.FitsText(30, 0), Is.False);
        }

        [Test]
        public void WalkingBoundaryIsInclusiveInBothDirections()
        {
            Assert.That(Acceptance.HeadingMatches(-45f) && Acceptance.HeadingMatches(45f));
            Assert.That(Acceptance.HeadingMatches(-45.001f) || Acceptance.HeadingMatches(45.001f), Is.False);
            Assert.That(Acceptance.HeadingMatches(float.NaN), Is.False);
            Assert.That(Acceptance.MaxArrivalErrorExclusive, Is.EqualTo(.01f));
        }

        [Test]
        public void BothScreensRequireEveryViewWithoutLayoutOrMaterialErrors()
        {
            Assert.That((Acceptance.CompactWidth, Acceptance.CompactHeight), Is.EqualTo((640, 360)));
            Assert.That((Acceptance.WideWidth, Acceptance.WideHeight), Is.EqualTo((852, 393)));
            Assert.That(Acceptance.ViewsPerSize, Is.EqualTo(12));
            Assert.That(Acceptance.MaxLayoutViolations, Is.Zero);
            Assert.That(Acceptance.MaxMissingShaderPixels, Is.Zero);
            Assert.That(Acceptance.MinRedLevels, Is.EqualTo(36));
        }

        [TestCase(1, 44)]
        [TestCase(2, 88)]
        [TestCase(3, 132)]
        public void ScaledTouchTargetsIncludeTheBoundary(int density, int minimum)
        {
            Assert.That(Acceptance.FitsTouch(minimum - .01f, density), Is.False);
            Assert.That(Acceptance.FitsTouch(minimum, density), Is.True);
        }
    }
}
