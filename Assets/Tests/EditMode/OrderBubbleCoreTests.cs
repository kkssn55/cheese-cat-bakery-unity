using System.Collections.Generic;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // The bread picture in a guest's order bubble (issue #14): which breads can be ordered at all, how
    // big the picture has to be, and where a sliced paper keeps its own pixels.
    public sealed class OrderBubbleCoreTests
    {
        [Test]
        public void EveryBreadAGuestCanOrderIsListedOnce()
        {
            var ids = new List<Bread>();
            foreach (var r in OvenDay.Orderable) ids.Add(r.Id);
            Assert.That(ids, Is.EqualTo(new[] { Bread.Cheese, Bread.Croissant, Bread.Cake,
                Bread.Melon, Bread.Baguette, Bread.Donut }));
            foreach (var r in OvenDay.Orderable) Assert.That(r.Hidden, Is.False, r.Name);
            // Exactly the breads a shop that bought everything sells, and nothing a guest cannot order.
            var path = new BakerPath();
            var save = new OvenDay().Snapshot(path);
            foreach (var r in OvenDay.Investments) save.learned |= 1 << (int)r.Id;
            var rich = OvenDay.Restore(save, path);
            foreach (var r in Recipe.All)
                Assert.That(rich.Sells(r.Id), Is.EqualTo(ids.Contains(r.Id)), r.Name);
            // A new shop sells the first three of them.
            var plain = new OvenDay();
            for (int i = 0; i < ids.Count; i++) Assert.That(plain.Sells(ids[i]), Is.EqualTo(i < 3), ids[i].ToString());
        }

        [TestCase(360, 24, 16)]
        [TestCase(393, 27, 18)]
        [TestCase(1080, 72, 48)]
        public void TheOrderPictureHasALeastSizeAtTheReferenceHeight(int height, int longSide, int shortSide)
        {
            Assert.That((Acceptance.MinOrderPictureLong, Acceptance.MinOrderPictureShort), Is.EqualTo((72, 48)));
            Assert.That(Acceptance.FitsOrderPicture(longSide, shortSide, height), Is.True);
            Assert.That(Acceptance.FitsOrderPicture(shortSide, longSide, height), Is.True);
            Assert.That(Acceptance.FitsOrderPicture(longSide - 1, shortSide, height), Is.False);
            Assert.That(Acceptance.FitsOrderPicture(longSide, shortSide - 1, height), Is.False);
            Assert.That(Acceptance.FitsOrderPicture(longSide, shortSide, 0), Is.False);
            Assert.That(Acceptance.OrderPictureContrast, Is.EqualTo(60));
            Assert.That(Acceptance.MinOrderPictureShown, Is.EqualTo(.4f));
        }

        [Test]
        public void AWholePictureReachesTheEdgesOfItsBox()
        {
            Assert.That((Acceptance.OrderPictureEdgePixels, Acceptance.OrderPictureEdgeShare), Is.EqualTo((2, .05f)));
            // Two pixels on a small picture, a twentieth of the side on a large one.
            Assert.That(Acceptance.ReachesEdge(2, 22), Is.True);
            Assert.That(Acceptance.ReachesEdge(2.01f, 22), Is.False);
            Assert.That(Acceptance.ReachesEdge(5, 100), Is.True);
            Assert.That(Acceptance.ReachesEdge(5.01f, 100), Is.False);
            Assert.That(Acceptance.ReachesEdge(0, 0), Is.True);
        }

        [Test]
        public void ASlicedPaperKeepsItsEndsAndStretchesOnlyItsMiddle()
        {
            // A 654-pixel paper with ends of 146 pixels, drawn 182 wide at 4.90625 pixels to the unit.
            const float width = 182, pixels = 654, end = 146, perUnit = 4.90625f;
            float edge = end / perUnit;
            Assert.That(Acceptance.SlicedColumn(0, width, pixels, end, end, perUnit), Is.EqualTo(0).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(edge / 2, width, pixels, end, end, perUnit), Is.EqualTo(end / 2).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(edge, width, pixels, end, end, perUnit), Is.EqualTo(end).Within(.001f));
            // The middle of the paper stays its middle, so the tail still points at the guest.
            Assert.That(Acceptance.SlicedColumn(width / 2, width, pixels, end, end, perUnit), Is.EqualTo(pixels / 2).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(width - edge, width, pixels, end, end, perUnit), Is.EqualTo(pixels - end).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(width - edge / 2, width, pixels, end, end, perUnit), Is.EqualTo(pixels - end / 2).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(width, width, pixels, end, end, perUnit), Is.EqualTo(pixels).Within(.001f));
            // Never backwards.
            float last = -1;
            for (int i = 0; i <= 182; i++)
            {
                float column = Acceptance.SlicedColumn(i, width, pixels, end, end, perUnit);
                Assert.That(column, Is.GreaterThan(last), i.ToString());
                last = column;
            }
            // Without ends it is a plain stretch.
            Assert.That(Acceptance.SlicedColumn(50, 200, 400, 0, 0, 1), Is.EqualTo(100).Within(.001f));
            // Ends longer than the paper are shrunk together.
            Assert.That(Acceptance.SlicedColumn(10, 20, 400, 100, 100, 1), Is.EqualTo(100).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(5, 20, 400, 100, 100, 1), Is.EqualTo(50).Within(.001f));
            Assert.That(Acceptance.SlicedColumn(15, 20, 400, 100, 100, 1), Is.EqualTo(350).Within(.001f));
        }
    }
}
