using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class WindowPickCoreTests
    {
        static BakeryBusiness Open(int count=6,int cash=40,int day=1,int done=0,int floor=0)
        {
            var store=new BakeryBusiness();
            store.StartService();
            var b=store.Snapshot();
            b.day=day;
            b.cash=cash;
            b.unlocked=1<<(int)Bread.Melon;
            b.automatic=true;
            b.completed=b.missed=done;
            b.floor=b.staff=b.branches=floor;
            b.dining.menu=1<<(int)Bread.Cheese;
            b.made[3]=b.stock[3]=count;
            b.materials=count*(new BakeryBusiness()).Cost(ShopMenu.Get(Bread.Melon));
            if (day>1) b.materials-=count*((day-2)%3==0 ? 2 : 1);
            b.opening=cash+b.materials;
            return Read(b);
        }

        static BakeryBusiness Read(ShopBook b)
        {
            Assert.That(BakeryBusiness.TryRestore(b,out var s),Is.True);
            Assert.That(s.WindowPick,Is.EqualTo(b.dining.windowPick));
            Assert.That(s.Cash,Is.EqualTo(b.cash));
            return s;
        }

        [TestCase(6,40,Pressure.Full)]
        [TestCase(1,0,Pressure.ShortOfFunds)]
        public void MissOneThenOfferOneWithoutChangingTagsGoalsOrBoard(int count,int cash,Pressure pressure)
        {
            var s=Open(count,cash);
            Assert.That(!s.ShowNext(Bread.Melon) && s.Stranded==Bread.None);
            Assert.That(s.InspectCounter().Action!=Suggestion.Offer,"No buyer waiting");
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Substitute==Bread.None && s.Stranded==Bread.Melon);
            var a=s.InspectCounter();
            Assert.That(a.Problem==pressure && a.Action==Suggestion.Introduce && a.Bread==Bread.Melon);
            Assert.That(!s.ShowNext(Bread.Cheese) && !s.ShowNext(Bread.None));
            int cap=s.NextBudget(Bread.Melon);
            Assert.That(s.PickInBudget(Bread.Melon) && s.ShowNext(Bread.Melon));
            s=Read(s.Snapshot());
            Assert.That(s.Missed==1 && s.Served==0 && s.Cash==cash && s.Report.empty==1);
            Assert.That(s.Upcoming(1)==Bread.Melon && s.Demand(Bread.Melon)==1 && s.InCase(1));
            Assert.That(!s.ShowNext(Bread.Melon) && s.Stock(Bread.Melon)==count);
            Assert.That(!s.Listed(Bread.Melon) && s.Goal(Bread.Melon)==0);
            Assert.That(s.EstimateBoard(2).Receipts>=30,"Include the paid piece in forecasts");
            Assert.That(s.Estimate(Bread.Melon,100).Requests==1);
            var forecast=s.EstimateBoard(2);
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Wanted==Bread.Melon && s.Limit==cap && s.EstimateBoard(2).Equals(forecast));
            Assert.That(s.Promote(Bread.Cheese));
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.PostMenu(4) && s.Wanted==Bread.Melon);
            s=Read(s.Snapshot());
            Assert.That(s.Serve() && !s.Serve());
            s=Read(s.Snapshot());
            Assert.That(s.WindowPick==Bread.None && s.Cash==cash+30 && s.Sales==30 && s.Served==1);
            Assert.That(s.Stock(Bread.Melon)==count-1 && s.Upcoming(1)==Bread.Croissant);
            Assert.That(s.MenuSelection==4 && s.Price(Bread.Melon)==30 && s.Goal(Bread.Melon)==0);
        }

        [Test]
        public void DoNotSacrificeTheCustomerIfAnySubstituteOrNormalProductionIsPossible()
        {
            var s=Open(5);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Stranded==Bread.None && !s.ShowNext(Bread.Melon));
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(s.LetGo());
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            var b=s.Snapshot();
            b.made[1]=b.stock[1]=1;
            b.materials+=5;
            b.opening+=5;
            s=Read(b);
            Assert.That(s.Substitute==Bread.Cheese && s.InspectCounter().Action==Suggestion.Offer);
            Assert.That(!s.ShowNext(Bread.Melon) && s.Offer(s.Substitute));
            Assert.That(Read(s.Snapshot()).Substituted==1 && s.Missed==1);
        }

        [Test]
        public void AHighTagIsNotAFreeSaleAndTheExceptionDoesNotBecomeADiscount()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.SetTag(Bread.Melon,160) && !s.PickInBudget(Bread.Melon));
            int cap=s.NextBudget(Bread.Melon);
            Assert.That(s.ShowNext(Bread.Melon));
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(s.Sales==0 && s.Deal==cap && !s.Serve());
            s=Read(s.Snapshot());
            Assert.That(s.Haggle() && !s.Haggle());
            Assert.That(s.Price(Bread.Melon)==48 && s.Stock(Bread.Melon)==5 && s.Sales==cap);
            Assert.That(Read(s.Snapshot()).WindowPick,Is.EqualTo(Bread.None));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void LastGuestCrossesToTomorrowWithOneProtectedPiece(int day)
        {
            var s=Open(1,0,day,day==1 ? 8 : 10,2);
            Assert.That(s.Order(1,2));
            Assert.That(s.Completed==s.Guests-1);
            s.Advance(BakeryBusiness.Visit);
            int cap=s.NextBudget(Bread.Melon);
            Assert.That(s.ShowNext(Bread.Melon) && s.Upcoming(1)==Bread.Melon && s.Spare(Bread.Melon)==0);
            Assert.That(!s.Ship(1));
            s=Read(s.Snapshot());
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Day==day+1 && s.Wanted==Bread.Melon && s.Limit==cap && !s.Ship(1));
            s=Read(s.Snapshot());
            s.Advance(BakeryBusiness.Visit);
            if (s.Customer==BuyerStep.Waiting && s.Limit>=s.Price(Bread.Melon)) s.Advance(1500);
            if (s.Customer==BuyerStep.Waiting) Assert.That(s.Haggle());
            Assert.That(s.OnDisplay==0 && s.UnitsSold==1 && s.Shipped==0 && Read(s.Snapshot()).WindowPick==Bread.None);
        }

        [Test]
        public void TheWindowReservesStockAndDoesNotTriggerABatchForARetiredGoal()
        {
            var s=Open(1,0);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.SetGoal(Bread.Melon,5) && s.ShowNext(Bread.Melon));
            Assert.That(s.Refill().Count==0);
            var b=s.Snapshot();
            b.cash+=60;
            b.opening+=60;
            s=Read(b);
            Assert.That(s.Refill().Id==Bread.Cheese);
            Assert.That(s.TargetSpace(2,0)==2 && !s.ActiveTarget(Bread.Melon));
            var run=new ShopRun(s);
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700000090));
            Assert.That(s.ReturnSlip.sold==1 && s.ReturnSlip.revenue==30 && s.WindowPick==Bread.None);
            s=Read(s.Snapshot());
            Assert.That(!new ShopRun(s).ResumeShop(1700000090) && s.Sales==30);
        }

        [Test]
        public void ADeclinedIntroductionExpiresWithoutSellingOrRewritingTheMenu()
        {
            var s=Open();
            Assert.That(s.SetTag(Bread.Melon,160));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.ShowNext(Bread.Melon));
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit+BakeryBusiness.Patience);
            Assert.That(s.WindowPick==Bread.None && s.Upcoming(1)==Bread.Cheese && s.Stock(Bread.Melon)==6);
            Assert.That(s.Sales==0 && s.Missed==2 && Read(s.Snapshot()).MenuSelection==2);
        }

        [TestCase(Bread.None,true)]
        [TestCase(Bread.Cheese,false)]
        [TestCase(Bread.Croissant,false)]
        [TestCase(Bread.Pudding,false)]
        [TestCase((Bread)10,false)]
        [TestCase((Bread)(-1),false)]
        public void IgnoreAbsentFieldAndRefuseCorruptOrUnstockedPicks(Bread id,bool valid)
        {
            var b=Open().Snapshot();
            b.dining.windowPick=id;
            Assert.That(BakeryBusiness.TryRestore(b,out _),Is.EqualTo(valid));
        }
    }
}
