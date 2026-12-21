using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class TableServiceCoreTests
    {
        static BakeryBusiness Restore(ShopBook book)
        {
            Assert.That(BakeryBusiness.TryRestore(book,out var shop),"Unbalanced service ledger");
            Assert.That(shop.Served+shop.TableGuests+shop.Shipped,Is.EqualTo(shop.UnitsSold));
            Assert.That(shop.Opening+shop.Sales-shop.Ordered-shop.Purchases,Is.EqualTo(shop.Cash));
            return shop;
        }

        static ShopBook Pantry(int level=0)
        {
            // A loaf left in the display costs exactly one pack and has no sales yet.
            var b=new ShopBook { floor=level, openingPantry=25, materials=25, snacks=1 };
            b.made[(int)Bread.Loaf]=b.stock[(int)Bread.Loaf]=1;
            return b;
        }

        static void Walk(ShopRun trip,Func<bool> done)
        {
            for (int i=0;i<850 && !done();i++)
            {
                float x=trip.Cook.X,z=trip.Cook.Z;
                trip.Store.Advance(16);
                trip.Tick(.016f);
                Assert.That(trip.Cook.Walkable(trip.Cook.X,trip.Cook.Z));
                Assert.That(ShopFloor.Clear(x,z,trip.Cook.X,trip.Cook.Z));
                if (!trip.Cook.Moving) continue;
                var heading=BakerPath.Heading(trip.Cook.X-x,trip.Cook.Z-z);
                Assert.That(Acceptance.HeadingMatches(Math.Abs(BakerPath.Delta(trip.Cook.Yaw,heading))));
            }
            Assert.That(done());
        }

        [TestCase(0,false,55)]
        [TestCase(1,true,66)]
        [TestCase(2,true,66)]
        public void OneLoafOneTablePaidAtHandoffEvenAfterRelaunch(int level,bool snack,int price)
        {
            var s=Restore(Pantry(level));
            Assert.That(s.Tables,Is.EqualTo(level+1));
            Assert.That(!s.PlanTable(-1,Bread.Loaf) && !s.PlanTable(level+1,Bread.Loaf) &&
                !s.PlanTable(level,Bread.Cake) && !s.PlanTable(level,Bread.Pudding));
            Assert.That(s.PlanTable(level,Bread.Loaf) && s.Open());
            Assert.That(!s.PlanTable(level,Bread.Cheese));
            var trip=new ShopRun(s);
            Assert.That(!trip.DeliverTo(level+1,snack));
            Assert.That(trip.DeliverTo(level,snack) && s.PickingUp && s.Sales==0 && s.OnDisplay==0);
            Assert.That(s.Snacks,Is.EqualTo(1));
            Assert.That(!s.Display() && !trip.DeliverTo(level,snack));
            trip=new ShopRun(Restore(s.Snapshot()));
            s=trip.Store;
            Assert.That(trip.Pending==0 && trip.ResumeTable());
            Walk(trip,()=>!s.PickingUp);
            Assert.That(s.Sales==0 && !s.Display());
            trip.Cancel();
            trip=new ShopRun(Restore(s.Snapshot()));
            s=trip.Store;
            Assert.That(trip.ResumeTable() && !trip.ResumeTable());
            Walk(trip,()=>trip.Pending==0);
            Assert.That(trip.Cook.X,Is.EqualTo(ShopFloor.TableX(level)+ShopFloor.ServingSide).Within(.001));
            Assert.That(trip.Cook.X-ShopFloor.TableX(level)-ShopFloor.GuestSeatX,Is.GreaterThan(.9f));
            Assert.That(s.TableIncome==price && s.Profit==price-25 && s.Sales==price);
            Assert.That(s.Snacks== (snack ? 0 : 1) && s.Served==0 && s.TableGuests==1);
            Assert.That(s.Cash,Is.EqualTo(500+price));
            Assert.That(!trip.ResumeTable() && !trip.DeliverTo(level,false));
            s=Restore(s.Snapshot());
            Assert.That(s.Table(level).paid==price && s.Table(level).snack==snack);
            s.Advance(BakeryBusiness.ServiceMs);
            Assert.That(s.TodaySnacks==0 && s.TableGuests==1 && s.Sales==price);
            Assert.That(s.Tomorrow() && s.TableGuests==0 && s.TableIncome==0 && s.TableRun==-1);
            Assert.That(Restore(s.Snapshot()).Cash,Is.EqualTo(500+price));
        }

        [Test]
        public void HeldPieceCannotBeTakenByEitherRegisterOrBranch()
        {
            var book=Pantry(1);
            book.branches=book.staff=1;
            book.golden[(int)Bread.Loaf]=1;
            var s=Restore(book);
            Assert.That(s.Open() && s.TableQuote(0,true)==83);
            var run=new ShopRun(s);
            Assert.That(run.DeliverTo(0,true));
            s.Advance(BakeryBusiness.Visit+1);
            Assert.That(!s.Ship(0) && !s.Offer(Bread.Loaf) && s.Sales==0 && s.ClerkSales==0);
            Walk(run,()=>run.Pending==0);
            var settled=Restore(s.Snapshot());
            Assert.That(settled.Sales==83 && settled.GoldenSales==1 && settled.Premium==17 && settled.Profit+settled.Wages==58 && settled.Wages==settled.Elapsed/5000);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoChargeAtClosingOrForASecondTap(bool picked)
        {
            var s=Restore(Pantry());
            var run=new ShopRun(s);
            Assert.That(s.Open() && run.DeliverTo(0,true));
            if (picked) Walk(run,()=>!s.PickingUp);
            s.Advance(s.TimeLeft);
            run.Tick(.02f);
            Assert.That(s.Sales==0 && s.TableIncome==0 && s.Snacks==2 && s.TodaySnacks==1);
            Assert.That(!run.ResumeTable() && run.Pending==0);
            Assert.That(Restore(s.Snapshot()).TableRun,Is.EqualTo(-1));
        }

        [Test]
        public void EmptyPantryAndCorruptOrOccupiedReservationsNeverMintAnOrder()
        {
            var record=Pantry();
            record.snacks=0;
            var s=Restore(record);
            var run=new ShopRun(s);
            Assert.That(s.Open() && !run.DeliverTo(0,true) && s.OnDisplay==1 && s.Cash==500);
            Assert.That(run.DeliverTo(0,false));
            var bad=s.Snapshot();
            bad.addSnack=true;
            Assert.That(!BakeryBusiness.TryRestore(bad,out _));
            bad=s.Snapshot();
            bad.tableTrip=2;
            Assert.That(!BakeryBusiness.TryRestore(bad,out _));
            Walk(run,()=>run.Pending==0);
            bad=s.Snapshot();
            bad.window.paid++;
            Assert.That(!BakeryBusiness.TryRestore(bad,out _));
            bad=s.Snapshot();
            bad.window.menu=Bread.Croissant;
            Assert.That(!BakeryBusiness.TryRestore(bad,out _));
        }

        [Test]
        public void V2HasEmptySeatsAndPreservesEveryPurchasedPackAndFootprint()
        {
            var old=Pantry(2);
            old.version=2;
            old.packs[(int)Bread.Cheese]=2;
            old.openingPantry+=100;
            var moved=Restore(old);
            Assert.That(old.version==2 && moved.Snapshot().version==ShopBook.Version);
            Assert.That(moved.Tables==3 && moved.TableGuests==0 && moved.TableRun==-1 && moved.TotalPacks==2);
            Assert.That(moved.Snacks==1 && moved.OnDisplay==1 && moved.Cash==500);
            old.tableTrip=1;
            Assert.That(!BakeryBusiness.TryRestore(old,out _));
        }
    }
}
