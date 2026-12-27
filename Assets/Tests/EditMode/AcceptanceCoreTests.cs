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
            Assert.That((Acceptance.TabletWidth, Acceptance.TabletHeight), Is.EqualTo((1024, 768)));
            Assert.That((Acceptance.SmallWidth, Acceptance.SmallHeight), Is.EqualTo((667, 375)));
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

        // One overlap rule for the paper checks: boxes laid out edge to edge are not an overlap,
        // whichever way the layout rounded the shared edge; anything that covers a hundredth of
        // a pixel in both directions is.
        [Test]
        public void BoxesThatOnlyShareAnEdgeDoNotOverlap()
        {
            Assert.That(Acceptance.SharedEdgePixels, Is.EqualTo(.01f));
            // A box from (10,20) to (110,60).
            bool Over(float left, float bottom, float right, float top) =>
                Acceptance.Overlap(10, 20, 110, 60, left, bottom, right, top);
            // Apart, and touching along one edge or at one corner.
            Assert.That(Over(120, 20, 200, 60), Is.False);
            Assert.That(Over(110, 20, 200, 60), Is.False);
            Assert.That(Over(10, 60, 110, 90), Is.False);
            Assert.That(Over(110, 60, 200, 90), Is.False);
            // The same shared edge, a few float digits to either side.
            Assert.That(Over(109.9999f, 20, 200, 60), Is.False);
            Assert.That(Over(10, 59.9999f, 110, 90), Is.False);
            Assert.That(Over(110.0001f, 20, 200, 60), Is.False);
            // Half the allowance is still an edge; twice the allowance is an overlap.
            Assert.That(Over(109.995f, 20, 200, 60), Is.False);
            Assert.That(Over(109.98f, 20, 200, 60), Is.True);
            Assert.That(Over(10, 59.98f, 110, 90), Is.True);
            // Past the edge in one direction only is not an overlap.
            Assert.That(Over(109, 60, 200, 90), Is.False);
            Assert.That(Over(109, 59, 200, 90), Is.True);
            // Inside, around, and the same box. The order of the two boxes does not matter.
            Assert.That(Over(40, 30, 50, 40), Is.True);
            Assert.That(Over(0, 0, 300, 300), Is.True);
            Assert.That(Over(10, 20, 110, 60), Is.True);
            Assert.That(Acceptance.Overlap(109.98f, 20, 200, 60, 10, 20, 110, 60), Is.True);
            Assert.That(Acceptance.Overlap(110, 20, 200, 60, 10, 20, 110, 60), Is.False);
            // An empty box covers nothing.
            Assert.That(Over(50, 30, 50, 40), Is.False);
        }
    }
}
