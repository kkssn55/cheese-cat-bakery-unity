using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopLineCoreTests
    {
        const float Step=1f/30;

        static BakeryBusiness Busy()
        {
            Assert.That(BakeryBusiness.TryRestore(new ShopBook { day=3,cash=2000,opening=2000,floor=2,regulars=2 },out var shop));
            var basket=new int[BakeryMenu.Slots];
            basket[(int)Bread.Loaf]=3;
            Assert.That(shop.Buy(basket) && shop.Open());
            return shop;
        }

        static float Apart(ShopLine.Guest a,ShopLine.Guest b) =>
            (float)Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z));

        // Looking round, habits and twitching ears are only for somebody who stands, so an arrived
        // guest has to stand exactly and not almost.
        [Test]
        public void WhoHasArrivedAtTheCounterStands()
        {
            var shop=Busy();
            var line=new ShopLine();
            int walked=0, stood=0;
            for (int i=0;i<300;i++)
            {
                line.Tick(shop,Step,false);
                if (line.Counter.Visit==0 && line.Counter.Stride>0) walked++;
                if (shop.Customer==BuyerStep.Waiting)
                {
                    stood++;
                    Assert.That(line.Counter.Stride,Is.EqualTo(0),"tick "+i);
                }
                shop.Advance(33);
            }
            Assert.That(walked,Is.GreaterThan(20));
            Assert.That(stood,Is.GreaterThan(60));
        }

        // The head turns with the attention, and ears and hats follow the head. It may not jump when
        // somebody leaves the line for the counter.
        [Test]
        public void NobodyLetsGoOfTheCounterInOneStep()
        {
            var shop=Busy();
            var line=new ShopLine();
            int walkedUp=0, waited=0;
            var before=new Dictionary<int,float>();
            for (int i=0;i<3000 && shop.Hours==ShopHours.Open;i++)
            {
                line.Tick(shop,Step,false);
                var g=line.Counter;
                if (g.Visit>=0 && before.TryGetValue(g.Visit,out float last) && shop.Customer==BuyerStep.Entering)
                {
                    Assert.That(Math.Abs(g.Attention-last),Is.LessThan(.25f),$"Visit {g.Visit} at {shop.Elapsed}");
                    if (last>.4f && g.Attention<.45f && g.Attention>.3f) walkedUp++;
                }
                before.Clear();
                foreach (var one in new[] { line.Counter,line.At(0),line.At(1) }) if (one.Visit>=0) before[one.Visit]=one.Attention;
                if (shop.Customer==BuyerStep.Waiting && ++waited%20==0) Assert.That(shop.LetGo());
                shop.Advance(33);
            }
            Assert.That(walkedUp,Is.GreaterThan(0),"nobody came from the line");
        }

        // The rule of the player check, for everyone in the shop: no sliding, no jumping,
        // no walking through each other.
        [TestCase(0)]
        [TestCase(700)]
        [TestCase(4000)]
        public void NobodySlidesJumpsOrOverlaps(int thinking)
        {
            var shop=Busy();
            var line=new ShopLine();
            var before=new Dictionary<int,(float x,float z)>();
            float closest=9;
            string where="";
            int fromLine=0, full=0;
            int waited=0, ms=0;
            for (int tick=1;shop.Hours==ShopHours.Open;tick++)
            {
                line.Tick(shop,Step,false);
                var guests=new List<ShopLine.Guest> { line.Counter,line.At(0),line.At(1) }.Where(g=>g.Visit>=0).ToList();
                Assert.That(guests.Select(g=>g.Visit),Is.Unique);
                Assert.That(guests.Select(g=>BakeryBusiness.KindAt(g.Visit)),Is.Unique,"One figure in two places");
                foreach (var g in guests)
                {
                    if (before.TryGetValue(g.Visit,out var old))
                    {
                        double dx=g.X-old.x, dz=g.Z-old.z, moved=Math.Sqrt(dx*dx+dz*dz);
                        Assert.That(moved,Is.LessThan(.24),$"Visit {g.Visit} jumped at {shop.Elapsed}");
                        if (moved>1e-5)
                        {
                            double way=Math.Atan2(-dx,dz)*180/Math.PI;
                            Assert.That(Acceptance.HeadingMatches((float)Math.IEEERemainder(way-g.Yaw,360)),
                                $"Visit {g.Visit} walks sideways at {shop.Elapsed}");
                        }
                    }
                    else Assert.That(Math.Abs(g.X-ShopLine.DoorX)+Math.Abs(g.Z-ShopLine.DoorZ),Is.LessThan(.1f),"Appeared inside");
                    before[g.Visit]=(g.X,g.Z);
                    foreach (var other in guests)
                    {
                        if (other==g || Apart(g,other)>=closest) continue;
                        closest=Apart(g,other);
                        where=$"{shop.Customer} at {shop.Elapsed}: {g.Visit} ({g.X:F2},{g.Z:F2}) and {other.Visit} ({other.X:F2},{other.Z:F2})";
                    }
                }
                if (line.At(1).Visit>=0) full++;
                if (shop.Customer==BuyerStep.Entering && line.Counter.Z>1.2f) fromLine++;
                if (shop.Customer==BuyerStep.Waiting && (waited+=33)>=thinking) { waited=0; Assert.That(shop.LetGo()); }
                int now=(int)(tick*1000L/30);
                shop.Advance(now-ms);
                ms=now;
            }
            Assert.That(closest,Is.GreaterThan(.72f),"Guests walk through each other, "+where);
            Assert.That(full,Is.GreaterThan(30));
            Assert.That(fromLine,Is.GreaterThan(5));
            line.Tick(shop,Step,false);
            Assert.That(new[] { line.Counter.Visit,line.At(0).Visit,line.At(1).Visit },Is.All.EqualTo(-1),"Closed");
        }

        [Test]
        public void RestoredShopShowsEveryoneInPlace()
        {
            var shop=Busy();
            var line=new ShopLine();
            for (int i=0;i<200;i++) { line.Tick(shop,Step,false); shop.Advance(33); }
            Assert.That(shop.Customer,Is.EqualTo(BuyerStep.Waiting));
            Assert.That(BakeryBusiness.TryRestore(shop.Snapshot(),out var again));
            line.Tick(again,0,false);
            for (int i=0;i<2;i++)
            {
                Assert.That(line.At(i).Visit,Is.EqualTo(shop.Completed+1+i));
                Assert.That(line.At(i).X,Is.EqualTo(ShopLine.PlaceX[i]));
                Assert.That(line.At(i).Z,Is.EqualTo(ShopLine.PlaceZ[i]));
            }
            Assert.That(line.Counter.X,Is.EqualTo(ShopLine.TillX).Within(.001f));
            Assert.That(line.Counter.Z,Is.EqualTo(ShopLine.TillZ).Within(.001f));
        }

        [Test]
        public void LessMotionPutsTheLineInItsPlaces()
        {
            var shop=Busy();
            var line=new ShopLine();
            line.Tick(shop,Step,true);
            for (int i=0;i<2;i++)
            {
                Assert.That(line.At(i).Visit,Is.EqualTo(i+1));
                Assert.That(line.At(i).X,Is.EqualTo(ShopLine.PlaceX[i]));
                Assert.That(line.At(i).Stride,Is.Zero);
            }
        }

        // The places leave room for the served guest, for each other and for the furniture.
        [Test]
        public void PlacesAreClear()
        {
            Assert.That(ShopLine.PlaceX.Length,Is.EqualTo(ShopCheer.Places));
            var things=new[] { (4.89f,1.22f,.72f),(4.92f,2.53f,.8f),(4.84f,-1.17f,1f),(ShopLine.TillX,ShopLine.TillZ,1f) };
            for (int i=0;i<ShopCheer.Places;i++)
                foreach (var (x,z,room) in things)
                    Assert.That(Math.Sqrt(Math.Pow(ShopLine.PlaceX[i]-x,2)+Math.Pow(ShopLine.PlaceZ[i]-z,2)),Is.GreaterThan(room),$"Place {i} at {x},{z}");
        }
    }
}
