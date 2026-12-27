using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopCadenceCoreTests
    {
        static ShopCadence Slow()
        {
            var p=new ShopCadence();
            for (int i=0;i<4;i++) Assert.That(p.Present(.08f,false,false),Is.False);
            Assert.That(p.Active);
            return p;
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void AHealthyDisplayOrSingleStallNeverRequiresAnotherBuffer(int hz)
        {
            var pace=new ShopCadence();
            for (int i=0;i<hz*3;i++)
            {
                Assert.That(pace.Present(i%hz==0 ? .21f : 1f/hz,false,true),Is.False);
                Assert.That(pace.Active,Is.False);
            }
        }

        [Test]
        public void StrongContactIsServedImmediatelyButCannotBlockTheRoom()
        {
            var p=Slow();
            for (int i=0;i<8;i++)
            {
                Assert.That(p.Present(.082f,false,false));
                Assert.That(p.Present(.018f,false,true));
                Assert.That(p.Present(.018f,false,true),Is.False);
            }
        }

        [Test]
        public void WorldChangeBeatsInputAndResetsTheFrameAge()
        {
            var p=Slow();
            Assert.That(p.Present(.08f,true,true),Is.False);
            Assert.That(p.Present(.08f,false,false));
            Assert.That(p.Present(.02f,true,true),Is.False);
            Assert.That(p.Present(.08f,false,true));
            Assert.That(p.Present(.02f,false,false),Is.False);
            p.Reset();
            Assert.That(p.Active,Is.False);
            Assert.That(p.Present(.07f,false,true),Is.False);
        }

        [Test]
        public void LightFramesAloneCannotHideAHeavySceneButRecoveryReleasesIt()
        {
            var p=Slow();
            for (int i=0;i<40;i++)
            {
                Assert.That(p.Present(.08f,false,false));
                Assert.That(p.Present(.01f,false,false),Is.False);
            }
            Assert.That(p.Active);
            for (int i=0;i<24;i++) p.Present(.016f,false,false);
            Assert.That(p.Active,Is.False);
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(-1f)]
        [TestCase(.58f)]
        public void DiscontinuitiesForgetEarlierFrames(float dt)
        {
            var p=Slow();
            Assert.That(p.Present(dt,false,true),Is.False);
            Assert.That(p.Active,Is.False);
        }
    }
}
