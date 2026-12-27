using System;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class VillageCoreTests
    {
        [Test]
        public void BothSitesHaveASpecificLandmarkBeforeAndAfterOpening()
        {
            var shops=VillageSquare.Shops;
            Assert.That(shops.Count,Is.EqualTo(3));
            Assert.That(shops[0].X,Is.Zero);
            Assert.That(shops[0].Z,Is.LessThan(shops[1].Z-2));
            Assert.That(shops[1].X,Is.LessThan(-5));
            Assert.That(shops[2].X,Is.GreaterThan(5));
            Assert.That(VillageSquare.BeforeOpening.Count,Is.EqualTo(2));
            for (int i=1;i<=2;i++)
            {
                var garden=VillageSquare.BeforeOpening[i-1];
                Assert.That(garden.X,Is.EqualTo(shops[i].X));
                Assert.That(garden.Model,Is.Not.EqualTo(shops[i].Model));
            }
            var models=Enumerable.Range(0,TownPlan.ModelCount).Select(i=>TownPlan.Model(i))
                .Where(m=>m.Painted).Select(m=>m.Name).ToArray();
            foreach (var item in shops.Concat(VillageSquare.BeforeOpening).Concat(VillageSquare.Surroundings))
                Assert.That(models,Does.Contain("town_"+item.Model));
        }

        [Test]
        public void TheDeckReachesBothBanksAndReturnsToGround()
        {
            var bridge=VillageSquare.Surroundings.Single(s=>s.Model==VillageSquare.Bridge);
            Assert.That(bridge.X,Is.Zero);
            Assert.That(bridge.Z-bridge.Size*.5f,Is.LessThan(VillageSquare.Bank));
            Assert.That(VillageSquare.Deck(VillageSquare.Stream),Is.EqualTo(.41f));
            Assert.That(VillageSquare.Deck(bridge.Z+bridge.Size*.5f),Is.Zero.Within(1e-5));
            Assert.That(VillageSquare.Deck(bridge.Z-bridge.Size*.5f),Is.Zero.Within(1e-5));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void WalkersTurnWithoutJumpingOrWalkingThroughTheFountain(int cat)
        {
            var before=VillageSquare.Walk(cat,0);
            double distance=0, nearest=double.MaxValue, biggestStep=0;
            float highest=0, headingError=0;
            double sliding=0;
            for (int i=1;i<=3600;i++)
            {
                var p=VillageSquare.Walk(cat,i/60f);
                double step=Math.Sqrt(Math.Pow(p.X-before.X,2)+Math.Pow(p.Z-before.Z,2));
                if (p.Pace==0 && before.Pace==0) sliding+=step;
                if (step>.001)
                {
                    float direction=BakerPath.Heading(before.X-p.X,p.Z-before.Z);
                    headingError=Math.Max(headingError,Math.Abs(BakerPath.Delta(direction,p.Yaw)));
                }
                distance+=step;
                biggestStep=Math.Max(biggestStep,step);
                nearest=Math.Min(nearest,Math.Sqrt(p.X*p.X+p.Z*p.Z));
                highest=Math.Max(highest,VillageSquare.Deck(p.Z));
                before=p;
            }
            Assert.That(distance,Is.GreaterThan(cat==5 ? 26 : 28));
            Assert.That(nearest,Is.GreaterThan(1.6));
            Assert.That(biggestStep,Is.LessThan(.021));
            Assert.That(sliding,Is.Zero.Within(.0001));
            Assert.That(headingError,Is.LessThan(.2f));
            Assert.That(highest,Is.EqualTo(cat==2 ? .41f : 0).Within(.001));
        }

        [Test]
        public void NeighboursShareAConversationWithoutSharingAFootprint()
        {
            double closest=double.MaxValue;
            var replies=new int[2];
            var spots=new GuestLine.Spot[VillageSquare.Residents];
            for (int i=0;i<7200;i++)
            {
                float t=i/60f;
                for (int a=0;a<spots.Length;a++)
                {
                    var p=spots[a]=VillageSquare.Walk(a,t);
                    for (int b=0;b<a;b++)
                    {
                        float x=spots[b].X-p.X, z=spots[b].Z-p.Z;
                        closest=Math.Min(closest,Math.Sqrt(x*x+z*z));
                    }
                }
                for (int j=0;j<2;j++)
                {
                    if (VillageSquare.Greeting(j,t)<.82f || VillageSquare.Greeting(j+3,t)<.82f) continue;
                    var visitor=spots[j];
                    var neighbour=spots[j+3];
                    Assert.That(visitor.Pace+neighbour.Pace,Is.Zero);
                    Assert.That(Math.Abs(visitor.X-neighbour.X),Is.InRange(1.35f,1.4f));
                    Assert.That(Math.Abs(BakerPath.Delta(visitor.Yaw,neighbour.Yaw)),Is.GreaterThan(150f));
                    replies[j]++;
                }
            }
            Assert.That(closest,Is.GreaterThan(1.4));
            Assert.That(replies[0],Is.GreaterThan(80));
            Assert.That(replies[1],Is.GreaterThan(80));
            Assert.That(VillageSquare.Greeting(2,5),Is.Zero);
            Assert.That(VillageSquare.Walk(-1,2).Shown,Is.False);
            Assert.That(VillageSquare.Walk(spots.Length,2).Shown,Is.False);
            Assert.That(VillageSquare.Walk(0,float.NaN).Shown,Is.False);
        }

        [Test]
        public void RepliesHaveAnAnticipationAHoldAndAnEnd()
        {
            Assert.That(VillageSquare.Wave(0,1.44f),Is.Zero);
            Assert.That(VillageSquare.Wave(.2f,1.44f),Is.InRange(.1f,.9f));
            Assert.That(VillageSquare.Wave(.5f,1.44f),Is.EqualTo(1));
            Assert.That(VillageSquare.Wave(1.34f,1.44f),Is.InRange(.01f,.35f));
            Assert.That(VillageSquare.Wave(1.44f,1.44f),Is.Zero);
            Assert.That(VillageSquare.Wave(8,1.44f),Is.Zero);
        }

        [Test]
        public void TrainSlowsAtThePlatformAndOnlyLoopsOutOfView()
        {
            Assert.That(VillageSquare.Train(0),Is.GreaterThan(VillageSquare.Platform));
            Assert.That(VillageSquare.Train(1),Is.EqualTo(VillageSquare.Platform));
            Assert.That(VillageSquare.Train(5),Is.EqualTo(VillageSquare.Platform));
            Assert.That(VillageSquare.Train(7),Is.LessThan(VillageSquare.Platform));
            int loops=0;
            float previous=VillageSquare.Train(0);
            for (int i=1;i<=2880;i++)
            {
                float t=i/60f;
                float current=VillageSquare.Train(t);
                if (current>previous)
                {
                    Assert.That(previous,Is.LessThan(-20));
                    Assert.That(current,Is.GreaterThan(17));
                    loops++;
                }
                else Assert.That(previous-current,Is.LessThan(.042f));
                previous=current;
            }
            Assert.That(loops,Is.EqualTo(2));
            Assert.That(previous,Is.EqualTo(VillageSquare.Train(0)).Within(.0001f));
        }

        [TestCase(640,360,320,170,552,339)]
        [TestCase(852,393,406,189,738,372)]
        [TestCase(1024,768,512,380,1024,746)]
        [TestCase(667,375,333,187,667,375)]
        public void PinchingKeepsThePointBetweenFingersAndReturningRestoresTheFraming(
            int w,int h,int cx,int cy,int sw,int sh)
        {
            var c=new VillageCamera();
            c.Fit(w,h,cx,cy,sw,sh);
            float units=c.Pixels;
            foreach (var p in VillageSquare.Shops)
                Assert.That((Math.Abs(p.X)+p.Size*.5f)*units,Is.LessThan(sw*.5f));
            c.PinchStart(cx+32,cy+8,61);
            c.Pinch(cx+47,cy+15,122);
            Assert.That(c.Zoom,Is.EqualTo(2));
            Assert.That(c.X+47/c.Pixels,Is.EqualTo(32/units).Within(.0001));
            Assert.That(c.Z+15/(c.Pixels*VillageCamera.Tilt),
                Is.EqualTo(VillageCamera.HomeZ+8/(units*VillageCamera.Tilt)).Within(.0001));
            c.Drag(100000,100000,.016f);
            Assert.That(Math.Abs(c.X)+Math.Max(cx,w-cx)/c.Pixels,Is.LessThan(14.01f));
            Assert.That(c.Z-cy/(c.Pixels*VillageCamera.Tilt),Is.EqualTo(VillageCamera.North).Within(.001));
            c.Drag(0,-100000,.016f);
            Assert.That(c.Z+(h-cy)/(c.Pixels*VillageCamera.Tilt),Is.EqualTo(VillageCamera.South).Within(.001));
            c.Wheel(cx,cy,1000);
            Assert.That(c.Zoom,Is.EqualTo(VillageCamera.Closest));
            c.Home(false);
            c.Drag(96,123,.01f);
            Assert.That(c.Zoom,Is.EqualTo(1));
            Assert.That(c.X,Is.Zero);
            Assert.That(c.Z,Is.EqualTo(VillageCamera.HomeZ));
        }

        [Test]
        public void ACancelledOrDegenerateGestureCannotPoisonTheNextVisit()
        {
            var c=new VillageCamera();
            c.Fit(852,393,426,196,734,372);
            c.Home(true);
            c.PinchStart(0,0,0);
            c.Pinch(10,20,60);
            c.Wheel(0,5,float.NaN);
            c.Grab();
            c.Drag(float.PositiveInfinity,2,.01f);
            c.Release();
            c.Pinch(0,0,360);
            Assert.That(c.X,Is.Zero);
            Assert.That(c.Z,Is.EqualTo(VillageCamera.HomeZ));
            Assert.That(c.Zoom,Is.EqualTo(1.38f));
        }
    }
}
