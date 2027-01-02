using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class SideOvenCoreTests
    {
        static ShopRun Hot(int money=30,int cheese=3,bool automatic=true)
        {
            var b=new ShopBook { opening=money+280+5*cheese, cash=money+280+5*cheese, equipment=4 };
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            s.StartService();
            var first=s.Snapshot();
            first.floor=1;
            Assert.That(BakeryBusiness.TryRestore(first,out s));
            var run=new ShopRun(s);
            run.Automate(automatic);
            Assert.That(s.Improve(FitOut.SideOven) && !s.Improve(FitOut.SideOven));
            Assert.That(s.SetPortions(cheese) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            return run;
        }

        static ShopRun Reload(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var loaded),Is.True,"restore day "+s.Day);
            Assert.That(loaded.Space==s.Space && loaded.Cash==s.Cash && loaded.Materials==s.Materials);
            return new ShopRun(loaded);
        }

        [TestCase(0,0)]
        [TestCase(6,0)]
        [TestCase(7,1)]
        [TestCase(14,2)]
        [TestCase(30,2)]
        public void TwoKindsInFlightHaveOneBillAndOneReservation(int money,int pieces)
        {
            var run=Hot(money);
            var s=run.Store;
            run.Tick(.02f);
            Assert.That(run.SideStarted,Is.EqualTo(pieces>0));
            Assert.That(s.Reserved(Bread.Cheese)==3 && s.Reserved(Bread.Croissant)==pieces);
            Assert.That(s.Space==3-pieces && s.Cash==money-7*pieces && s.PerMinute==-15-7*pieces);
            for (int i=0;i<80;i++) run.Tick(.01f);
            Assert.That(!run.SideStarted && s.Materials==15+7*pieces);
            run=Reload(s);
            run.Automate(false);
            s=run.Store;
            s.Advance(30000);
            Assert.That(s.SideBatch.Empty && s.Stock(Bread.Croissant)==pieces && s.Step==BakeStep.Ready);
            Assert.That(Reload(s).Store.Space==3-pieces);
        }

        [Test]
        public void MainTrayHoldsTheOnlySpaceOrRecipe()
        {
            var run=Hot(100);
            var s=run.Store;
            s.SetGoal(Bread.Croissant,0);
            s.SetGoal(Bread.Cheese,6);
            run.Tick(.01f);
            Assert.That(!run.SideStarted);
            s.SetGoal(Bread.Croissant,6);
            run.Tick(.01f);
            Assert.That(run.SideStarted && s.Space==0 && s.SideBatch.count==3);
            Assert.That(s.SidePlan.Count==0 && Reload(s).Store.Space==0);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void OffManualOrReservedStopsTheSecondMix(int intervention)
        {
            var run=Hot(50,3,intervention!=0);
            if (intervention==1) run.HoldBowl();
            else if (intervention==2) Assert.That(run.Store.Add(Ingredient.Egg));
            else if (intervention==3) Assert.That(run.Prepare(Bread.Cheese));
            for (int i=0;i<30;i++) run.Tick(.01f);
            Assert.That(run.Store.SideBatch.Empty && run.Store.Cash==50);
            Reload(run.Store);
        }

        [Test]
        public void BothOvensCrossClosingTimeWithNoDuplicatePostingOrClaim()
        {
            const long utc=2200000000;
            var run=Hot(50);
            run.Tick(.01f);
            var b=run.Store.Snapshot();
            b.completed=b.missed=run.Store.Guests;
            b.visitTime=-1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            s.Advance(1);
            Assert.That(s.Day==2 && s.Materials==0 && s.Spent(Bread.Croissant)==0 && s.Space==1);
            run=Reload(s);
            run.Checkpoint(utc);
            int cash=s.Cash;
            var loaded=Reload(run.Store);
            Assert.That(loaded.ResumeShop(utc+3600));
            var after=loaded.Store;
            Assert.That(after.Cash==cash+after.ReturnSlip.Net && after.Space>=0 && after.SideBatch.Empty);
            Assert.That(after.PerMinute==0);
            Assert.That(!Reload(after).ResumeShop(utc+3600));
        }

        [Test]
        public void ImpossibleSecondLoadAndFakeLayoutsAreRejected()
        {
            var run=Hot();
            run.Tick(.01f);
            var s=run.Store;
            var b=s.Snapshot();
            b.dining.sideOven=false;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.dining.batch.left=b.dining.batch.duration+1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.dining.layout=24;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.report.tips=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
