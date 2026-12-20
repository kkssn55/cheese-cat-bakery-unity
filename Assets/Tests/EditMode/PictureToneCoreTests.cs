using NUnit.Framework;

namespace CheeseCat.Tests
{
    // The rule that deepens a reviewed picture too pale for its paper (the melon bread in the order
    // bubble), and the mark a picture has to reach to stand out from that paper.
    public sealed class PictureToneCoreTests
    {
        [Test]
        public void ThePaleFillingIsDeepenedALittleAndTheDrawnLinesMore()
        {
            Assert.That((PictureTone.Fill, PictureTone.Line), Is.EqualTo((1.5, 3.5)));
            Assert.That((PictureTone.Pale, PictureTone.Drawn), Is.EqualTo((.8, .45)));
            Assert.That(PictureTone.Power(1), Is.EqualTo(1.5));
            Assert.That(PictureTone.Power(.8), Is.EqualTo(1.5));
            Assert.That(PictureTone.Power(.45), Is.EqualTo(3.5));
            Assert.That(PictureTone.Power(0), Is.EqualTo(3.5));
            Assert.That(PictureTone.Power(.625), Is.EqualTo(2.5).Within(1e-9));
            // Never a jump: the darker the pixel, the stronger the power.
            double last = PictureTone.Power(1);
            for (int i = 999; i >= 0; i--)
            {
                double power = PictureTone.Power(i / 1000.0);
                Assert.That(power, Is.GreaterThanOrEqualTo(last), i.ToString());
                Assert.That(power - last, Is.LessThan(.01), i.ToString());
                last = power;
            }
        }

        [Test]
        public void NothingGetsLighterAndWhiteAndBlackStay()
        {
            foreach (double power in new[] { PictureTone.Fill, 2.5, PictureTone.Line })
            {
                Assert.That(PictureTone.Deepen(255, power), Is.EqualTo(255));
                Assert.That(PictureTone.Deepen(0, power), Is.EqualTo(0));
                int last = -1;
                for (int v = 0; v < 256; v++)
                {
                    int deep = PictureTone.Deepen((byte)v, power);
                    Assert.That(deep, Is.LessThanOrEqualTo(v), v.ToString());
                    Assert.That(deep, Is.GreaterThanOrEqualTo(last), v.ToString());
                    last = deep;
                }
            }
        }

        // The melon bread's filling, two of its line colours, a grey and the bubble's paper.
        [TestCase(255, 255, 255, 255, 255, 255)]
        [TestCase(0, 0, 0, 0, 0, 0)]
        [TestCase(250, 236, 196, 248, 227, 172)]
        [TestCase(214, 150, 80, 138, 40, 4)]
        [TestCase(237, 187, 119, 203, 97, 24)]
        [TestCase(200, 200, 200, 126, 126, 126)]
        [TestCase(254, 250, 232, 254, 248, 221)]
        public void AColourIsDeepenedByItsOwnLightness(int r, int g, int b, int deepR, int deepG, int deepB)
        {
            byte red = (byte)r, green = (byte)g, blue = (byte)b;
            PictureTone.Deepen(ref red, ref green, ref blue);
            Assert.That((red, green, blue), Is.EqualTo(((byte)deepR, (byte)deepG, (byte)deepB)));
        }

        [Test]
        public void ContrastIsTheOneTheLetteringRuleUses()
        {
            Assert.That(PictureTone.Luminance(255, 255, 255), Is.EqualTo(1).Within(1e-9));
            Assert.That(PictureTone.Luminance(0, 0, 0), Is.EqualTo(0));
            Assert.That(PictureTone.Contrast(1, 0), Is.EqualTo(21).Within(1e-9));
            Assert.That(PictureTone.Contrast(0, 1), Is.EqualTo(21).Within(1e-9));
            Assert.That(PictureTone.Contrast(.4, .4), Is.EqualTo(1));
            // The melon bread's line colour on the bubble's paper: under the mark for an outline as the
            // artist drew it, over it once deepened.
            double paper = PictureTone.Luminance(254, 250, 232);
            Assert.That(PictureTone.Contrast(paper, PictureTone.Luminance(214, 150, 80)), Is.LessThan(Acceptance.GraphicContrast));
            Assert.That(PictureTone.Contrast(paper, PictureTone.Luminance(138, 40, 4)), Is.GreaterThan(Acceptance.GraphicContrast));
        }

        [Test]
        public void AnOrderPictureHasToStandOutFromThePaper()
        {
            Assert.That(Acceptance.MinOrderPictureStrength, Is.EqualTo(180));
            Assert.That(Acceptance.GraphicContrast, Is.EqualTo(3));
            Assert.That(Acceptance.StandsOut(180), Is.True);
            Assert.That(Acceptance.StandsOut(179.9f), Is.False);
            // The melon bread as the artist drew it (125) did not; the palest of the others (197) does.
            Assert.That(Acceptance.StandsOut(125), Is.False);
            Assert.That(Acceptance.StandsOut(197), Is.True);
            // Above the mark for a pixel to count at all, below the most a pixel can change.
            Assert.That(Acceptance.MinOrderPictureStrength, Is.GreaterThan(Acceptance.OrderPictureContrast).And.LessThan(765));
        }
    }
}
