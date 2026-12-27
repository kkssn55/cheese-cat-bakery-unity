using NUnit.Framework;
using static CheeseCat.Tests.ExpansionCoreTests;

namespace CheeseCat.Tests
{
    public sealed class OutletOrdersCoreTests
    {
        static BakeryBusiness With(Bread id,int quantity,bool melon=false)
        {
            var b=Shop().Store.Snapshot();
            if (melon) b.unlocked=1<<(int)Bread.Melon;
            Assert.That(BakeryBusiness.TryRestore(b,out var shop));
            b.made[(int)id]=b.stock[(int)id]=quantity;
            b.materials=quantity*shop.Cost(ShopMenu.Get(id));
            b.cash=b.opening-b.materials;
            Assert.That(BakeryBusiness.TryRestore(b,out var ready));
            return ready;
        }

        static BakeryBusiness Close(BakeryBusiness s)
        {
            int day=s.Day;
            for(int i=0;i<600 && s.Day==day;i++) s.Advance(1000);
            Assert.That(s.Day,Is.EqualTo(day+1));
            return Reload(s);
        }

        [Test]
        public void DefaultContractsUseTheSameLoavesAndPricesAsTheOldSave()
        {
            var s=Shop().Store;
            for(int i=0;i<2;i++)
            {
                var order=s.Contract(i);
                Assert.That(order.Price==BakeryBusiness.BranchPrice(i) && order.Pieces==BakeryBusiness.BranchLimit(i));
                Assert.That(order.Bread==BakeryBusiness.BranchBread(i));
            }
            Assert.That(!s.Order(-1,0) && !s.Order(2,0) && !s.Order(1,3) && !s.Order(0,-2));
            Assert.That(!s.Order(1,2) && !Shop(branches:1).Store.Order(1,0));
            Assert.That(s.Order(0,1) && s.Order(0,2) && s.Order(0,0));
            Assert.That(Reload(s).Orders(0),Is.EqualTo(default(OrderBook)));
        }

        [Test]
        public void FirstDispatchFixesThePriceAndQuotaUntilTomorrow()
        {
            var s=With(Bread.Croissant,5);
            int cash=s.Cash;
            Assert.That(s.Order(0,2) && s.Contract(0).Bread==Bread.Croissant);
            Assert.That(s.Ship(0) && s.Order(0,1));
            Assert.That(s.Orders(0).current==2 && s.Orders(0).next==1);
            Assert.That(s.Ship(0) && s.Order(0,0) && !s.Ship(0));
            s=Reload(s);
            Assert.That(s.Cash==cash+38 && s.BranchIncome==38 && s.Sales==38 && s.Stock(Bread.Croissant)==3);
            Assert.That(s.Order(0,2) && s.Order(0,1));
            s=Close(s);
            Assert.That(s.Contract(0).Bread==Bread.Cheese && s.Dispatches(0)==0 && s.BranchIncome==0);
        }

        [Test]
        public void OverlappingOrdersShareStockNotTheCounterReservationOrThePrice()
        {
            var s=With(Bread.Cheese,4);
            Assert.That(s.Wanted==Bread.Cheese && s.Order(0,1) && s.Spare(Bread.Cheese)==3);
            int wallet=s.Cash;
            Assert.That(s.Ship(0) && s.Ship(1) && s.Ship(1) && !s.Ship(0) && !s.Ship(1));
            s=Reload(s);
            Assert.That(s.Spare(Bread.Cheese)==0 && s.Cash==wallet+35 && s.BranchIncome==35);
            Assert.That(s.OutletCount(Bread.Cheese)==3 && s.Stock(Bread.Cheese)==1);
            s.Advance(BakeryBusiness.Visit+1000);
            s=Reload(s);
            Assert.That(s.Served==1 && s.Stock(Bread.Cheese)==0 && s.UnitsSold==4 && s.BranchIncome==35);
        }

        [Test]
        public void ASharedSignCanReserveAMixerTrayWithoutAutoChangingTheGoal()
        {
            var s=Shop().Store;
            const Bread id=Bread.Croissant;
            Assert.That(s.Goal(id)==2 && s.DispatchGoal(id)==1 && s.DispatchGoal(Bread.None)==0);
            Assert.That(s.PostMenu(1<<(int)id) && s.Order(0,2) && s.Order(1,1));
            Assert.That(s.SetAutoShip(0,true) && s.SetAutoShip(1,true));
            Assert.That(s.DispatchGoal(id)==5 && s.DispatchGoal(Bread.Loaf)==1);
            var run=new ShopRun(s);
            run.Automate(true);
            Assert.That(s.Refill().Count==2 && Reload(s).Goal(id)==2);
            Assert.That(s.SetGoal(id,s.DispatchGoal(id)));
            Assert.That(s.Refill().Count==5);
            int cash=s.Cash;
            for (int i=0;i<3200 && s.Shipped<2;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Served==2 && s.Dispatches(0)==1 && s.Dispatches(1)==1);
            Assert.That(s.Stock(id)>0 && s.BranchIncome==37 && s.Cash==cash+s.Sales-s.Materials);
            Assert.That(Reload(s).Goal(id)==5 && s.Missed==0);
            Assert.That(s.PostMenu(0) && s.Goal(id)==5 && s.DispatchGoal(id)==1);
        }

        [TestCase(12,0)]
        [TestCase(13,1)]
        public void ASharedTrayKeepsOneForTheNextGuestAndAlternatesFirstDibs(int day,int first)
        {
            var b=Shop(day:day).Store.Snapshot();
            b.stock[(int)Bread.Cheese]=b.made[(int)Bread.Cheese]=3;
            b.materials=3*Shop(day:day).Store.Cost(ShopMenu.Get(Bread.Cheese));
            b.cash-=b.materials;
            b.equipment=0;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.Order(0,1));
            Assert.That(s.SetAutoShip(0,true) && s.SetAutoShip(1,true));
            Assert.That(s.DispatchGoal(Bread.Cheese)==3);
            new ShopRun(s).Automate(true);
            s.Advance(BakeryBusiness.Visit+1000);
            Assert.That(s.Dispatches(first)==1 && s.Shipped==1 && s.Stock(Bread.Cheese)==1);
            Assert.That(s.Customer==BuyerStep.Leaving && s.Spare(Bread.Cheese)==0 && !s.Ship(0) && !s.Ship(1));
            Assert.That(Reload(s).BranchIncome==s.Contract(first).Price);
        }

        [Test]
        public void MelonAffectsRefillEvenIfTheCounterDoesNotListIt()
        {
            var s=With(Bread.Cheese,3,true);
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
            Assert.That(s.Order(1,2) && s.SetAutoShip(1,true));
            Assert.That(s.SetGoal(Bread.Melon,2));
            new ShopRun(s).Automate(true);
            Assert.That(s.Refill().Id==Bread.Melon && s.Refill().Count==2);
            Assert.That(Reload(s).Goal(Bread.Melon)==2 && !s.Listed(Bread.Melon));
        }

        [TestCase(0,0)]
        [TestCase(0,2)]
        [TestCase(1,0)]
        [TestCase(2,1)]
        [TestCase(1,2)]
        [TestCase(2,2)]
        public void OfflineInvoicesUseBothSavedOrdersAndCanOnlyBePostedOnce(int rail,int park)
        {
            var s=With(Bread.Cheese,2,true);
            var run=new ShopRun(s);
            run.Automate(true);
            foreach (var id in new[]{Bread.Loaf,Bread.Croissant,Bread.Cheese,Bread.Melon}) s.SetGoal(id,2);
            Assert.That(s.Order(0,rail) && s.Order(1,park) && s.SetAutoShip(0,true) && s.SetAutoShip(1,true));
            const long start=1700000000, back=start+3*BakeryBusiness.OfflineCap;
            int before=s.Cash;
            run.Checkpoint(start);
            var r=new ShopRun(Reload(s));
            Assert.That(r.ResumeShop(back));
            var t=Reload(r.Store);
            var slip=t.ReturnSlip;
            Assert.That(slip.Capped && slip.shipped>0 && t.Cash==before+slip.Net && slip.shipped*2<=slip.sold);
            int a=t.Contract(0).Price,b=t.Contract(1).Price;
            Assert.That(slip.branchRevenue,Is.InRange(System.Math.Min(a,b)*slip.shipped,System.Math.Max(a,b)*slip.shipped));
            Assert.That(!new ShopRun(t).ResumeShop(back) && t.Cash==before+slip.Net);
        }

        [Test]
        public void InvalidTermsAndInvoiceRewritesAreRefused()
        {
            var s=With(Bread.Loaf,2);
            var b=s.Snapshot();
            b.railOrder.next=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.parkOrder.current=b.parkOrder.next=2;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            Assert.That(s.Ship(0));
            b=s.Snapshot();
            b.railOrder.current=2;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.railOrder.next=int.MinValue;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.cash++; b.sales++; b.takings[(int)Bread.Loaf]++;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
