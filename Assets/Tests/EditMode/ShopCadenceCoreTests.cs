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

        [TestCase(852,393,2,true,true)]
        [TestCase(1024,768,4,true,true)]
        [TestCase(1920,1080,2,true,false)]
        [TestCase(2622,1206,2,true,false)]
        [TestCase(2622,1206,4,false,false)]
        [TestCase(int.MaxValue,int.MaxValue,8,false,false)]
        [TestCase(852,393,0,false,false)]
        [TestCase(0,720,2,false,false)]
        public void TheDepthCopyCannotSpendTheBudgetTwice(int w,int h,int samples,bool shift,bool garden)
        {
            Assert.That(ShopCadence.Fits(w,h,samples,false),Is.EqualTo(shift));
            Assert.That(ShopCadence.Fits(w,h,samples,true),Is.EqualTo(garden));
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
        public void ASecondLongFrameCapturesTheRoomBeforeTheNextPress()
        {
            var p=new ShopCadence();
            Assert.That(p.Present(.4f,true,false),Is.False);
            Assert.That(p.Active,Is.False);
            Assert.That(p.Present(.1f,true,true),Is.False);
            Assert.That(p.Active);
            Assert.That(p.Present(.2f,false,true));
            Assert.That(p.Present(.02f,true,true),Is.False);
        }

        [TestCase(.099f)]
        [TestCase(.015f)]
        [TestCase(.51f)]
        [TestCase(float.NaN)]
        public void LongFramesMustBeConsecutiveAndFromTheSameSession(float between)
        {
            var p=new ShopCadence();
            p.Present(.11f,true,false);
            p.Present(between,true,false);
            p.Present(.11f,true,false);
            Assert.That(p.Active,Is.False);
            p.Reset();
            p.Present(.11f,true,false);
            Assert.That(p.Active,Is.False);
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
        public void OnlyAStillValidRoomCanAbsorbAnIsolatedStall()
        {
            var p=Slow();
            Assert.That(p.Present(.96f,false,true,true));
            Assert.That(p.Present(.04f,true,false,true),Is.False);
            Assert.That(p.Present(.51f,true,true,true),Is.False);
            Assert.That(p.Active);
            Assert.That(p.Present(.51f,false,true,true),Is.False);
            Assert.That(p.Active,Is.False);
            Assert.That(p.Present(.6f,false,true,true),Is.False);
            Assert.That(p.Active,Is.False);
        }

        [TestCase(.71f,false)]
        [TestCase(1.01f,true)]
        [TestCase(float.NaN,true)]
        [TestCase(float.PositiveInfinity,true)]
        public void AStallCannotBringBackAReleasedOrStaleView(float dt,bool valid)
        {
            var p=Slow();
            Assert.That(p.Present(dt,false,true,valid),Is.False);
            Assert.That(p.Active,Is.False);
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
