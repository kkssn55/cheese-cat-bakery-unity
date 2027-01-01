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
        public void ABranchSwitchWaitsForBothTheKitchenAndItsOwnRecipe()
        {
            var run=Shop();
            var s=run.Store;
            run.Automate(false);
            Assert.That(s.SetGoal(Bread.Loaf,1) && s.SetAutoShip(0,true));
            Assert.That(s.DispatchWaiting(0) && !s.DispatchWaiting(1));
            Assert.That(!s.DispatchWaiting(-1) && !s.DispatchWaiting(2) && !Shop(branches:0).Store.DispatchWaiting(0));
            run.Automate(true);
            Assert.That(!s.DispatchWaiting(0));
            Assert.That(s.SetGoal(Bread.Loaf,0) && s.DispatchWaiting(0));
            s=Reload(s);
            Assert.That(s.DispatchWaiting(0) && s.AutoShip(0) && s.Automatic);
            Assert.That(s.SetAutoShip(0,false) && !s.DispatchWaiting(0));
            Assert.That(s.DispatchShortage(0),Is.EqualTo(Bread.None));
        }

        [Test]
        public void TheSelectedShopBreaksTiesButNeverHidesAnEmptyTarget()
        {
            var s=Shop().Store;
            Assert.That(s.PostMenu(1<<(int)Bread.Loaf) && s.SetGoal(Bread.Loaf,0) &&
                s.SetGoal(Bread.Cheese,0) && s.SetAutoShip(1,true) && s.SetAutoShip(0,true));
            int cash=s.Cash;
            Assert.That(s.DispatchShortage(),Is.EqualTo(Bread.Loaf));
            Assert.That(s.DispatchShortage(1),Is.EqualTo(Bread.Cheese));
            Assert.That(s.DispatchShortage(0),Is.EqualTo(Bread.Loaf));
            Assert.That(s.SetGoal(Bread.Loaf,1) && s.DispatchGoal(Bread.Loaf)>1);
            Assert.That(s.DispatchShortage(0),Is.EqualTo(Bread.Cheese));
            Assert.That(s.SetGoal(Bread.Cheese,1));
            Assert.That(Reload(s).DispatchShortage(1),Is.EqualTo(Bread.Loaf));
            Assert.That(s.SetGoal(Bread.Loaf,s.DispatchGoal(Bread.Loaf)));
            Assert.That(s.DispatchShortage(0),Is.EqualTo(Bread.None));
            Assert.That(s.Shipped==0 && s.Cash==cash && s.Materials==0);
        }

        [Test]
        public void ACompletedOrderCannotPullFocusAwayFromAnotherBranch()
        {
            var s=With(Bread.Cheese,6);
            Assert.That(s.Order(0,1) && s.SetGoal(Bread.Cheese,0) &&
                s.SetAutoShip(0,true) && s.SetAutoShip(1,true));
            for (int i=0;i<3;i++) Assert.That(s.Ship(0));
            Assert.That(s.DispatchShortage(0),Is.EqualTo(Bread.Cheese));
            Assert.That(s.SetAutoShip(1,false));
            Assert.That(Reload(s).DispatchShortage(0),Is.EqualTo(Bread.None));
        }

        [TestCase(0,0,0,FitOut.Floor)]
        [TestCase(1,0,0,FitOut.Staff)]
        [TestCase(2,1,0,FitOut.Branch)]
        [TestCase(1,1,1,FitOut.Floor)]
        [TestCase(2,1,1,FitOut.Staff)]
        [TestCase(2,2,1,FitOut.Branch)]
        [TestCase(2,2,2,null)]
        public void AnUnopenedOutletPointsToTheFirstMissingStep(int floor,int staff,int branches,FitOut? next)
        {
            var s=Shop(floor,staff,branches,cash:600).Store;
            Assert.That(s.NextOutletStep,Is.EqualTo(next));
            if (!next.HasValue) return;
            Assert.That(s.RoomFor(next.Value) && s.Improve(next.Value));
            Assert.That(!s.CanExpand(FitOut.Branch));
            Assert.That(Reload(s).NextOutletStep,Is.Not.EqualTo(next));
        }

        [Test]
        public void AQuoteCannotSpendTheSameSurplusTwiceOrCountTomorrowsRate()
        {
            var s=With(Bread.Cheese,5);
            int cash=s.Cash;
            Assert.That(s.AvailableToShip(-1,1)==0 && s.AvailableToShip(2,1)==0 &&
                        s.AvailableToShip(0,-1)==0 && s.AvailableToShip(1,3)==0);
            Assert.That(Shop(branches:1).Store.AvailableToShip(1,0)==0);
            Assert.That(s.AvailableToShip(0,1)==3 && s.AvailableToShip(1,0)==4);
            Assert.That(!s.CanShip(0) && s.Cash==cash && s.Shipped==0);
            Assert.That(s.Order(0,1) && s.Ship(0) && s.Order(0,2));
            s=Reload(s);
            Assert.That(s.AvailableToShip(0,2)==0 && s.AvailableToShip(0,1)==2 && s.AvailableToShip(1,0)==3);
            for(int i=3;i>0;i--)
            {
                Assert.That(s.AvailableToShip(1,0)==i && s.Ship(1));
            }
            s=Reload(s);
            Assert.That(s.Stock(Bread.Cheese)==1 && s.AvailableToShip(0,1)==0 && !s.CanShip(0));
            Assert.That(s.Cash,Is.EqualTo(cash+11+3*s.Contract(1).Price));
        }

        [Test]
        public void SwitchingRoutesFreesOnlyUnbakedTargetsAndLeavesTheOtherRouteAlone()
        {
            var s=With(Bread.Cheese,1);
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant) && s.Order(0,1) &&
                s.SetGoal(Bread.Cheese,4) && s.SetGoal(Bread.Loaf,0) && s.SetAutoShip(0,true));
            int cash=s.Cash;
            var first=s.EstimateDispatchGoal(0,0);
            Assert.That(first.Active && first.Paid==0 && first.Missing==1);
            Assert.That(first.SpaceAtTargets,Is.EqualTo(s.Capacity-1-2-1));
            Assert.That(first.Bill==s.BatchCost(ShopMenu.Loaf,1) && first.CashAfter==cash-first.Bill);
            Assert.That(s.SetAutoShip(1,true));
            var both=s.EstimateDispatchGoal(0,0);
            Assert.That(both.SpaceAtTargets,Is.EqualTo(s.Capacity-4-2-1));
            var raised=s.EstimateDispatchGoal(0,2);
            Assert.That(raised.SpaceAtTargets,Is.EqualTo(s.Capacity-4-s.BatchLimit));
            Assert.That(s.EstimateDispatchGoal(2,1).Active || s.EstimateDispatchGoal(0,3).Active,Is.False);
            s=Reload(s);
            Assert.That(s.Cash==cash && s.Shipped==0 && s.Stock(Bread.Cheese)==1);
            Assert.That(s.Goal(Bread.Cheese)==4 && s.Goal(Bread.Loaf)==0 && s.Goal(Bread.Croissant)==2);
            Assert.That(s.Orders(0).current==1 && s.Orders(0).next==1);
        }

        [Test]
        public void TheLoafQuoteWontStartABatchWithAFullShelfOrEmptyWallet()
        {
            var full=With(Bread.Cheese,Shop().Store.Capacity);
            Assert.That(full.SetAutoShip(0,true));
            var q=full.EstimateDispatchGoal(0,0);
            Assert.That(q.Active && q.FreeSpace==0 && q.SpaceAtTargets<0 && q.Batch==0 && q.Bill==0 && q.MissingGold==0);
            var empty=Shop(cash:0).Store;
            Assert.That(empty.SetAutoShip(0,true));
            q=empty.EstimateDispatchGoal(0,0);
            Assert.That(q.FreeSpace>0 && q.Missing==1 && q.Batch==0 && q.Bill==0 &&
                q.MissingGold==empty.BatchCost(ShopMenu.Loaf,1));
            var fixedInvoice=With(Bread.Loaf,1);
            Assert.That(fixedInvoice.Ship(0) && fixedInvoice.Order(0,2));
            Assert.That(fixedInvoice.EstimateDispatchGoal(0,2),Is.EqualTo(default(GoalEstimate)));
        }

        [Test]
        public void AManualDispatchDuringAnExitDoesNotOverwriteTheCounterTicket()
        {
            var s=With(Bread.Cheese,5);
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.Order(0,1) && s.SetAutoShip(0,true));
            new ShopRun(s).Automate(true);
            s.Advance(BakeryBusiness.Visit+1000);
            Assert.That(s.CheckoutBranch==0 && s.Ship(1) && s.CheckoutBranch==0);
            Assert.That(s.Sales,Is.EqualTo(s.LastPrice+23));
            Assert.That(s.SetAutoShip(0,false));
            s.Advance(-s.VisitTime+BakeryBusiness.Visit+1000);
            Assert.That(s.Served==2 && s.Shipped==2 && s.CheckoutBranch==-1);
        }

        [Test]
        public void EvenAnUnconfirmedQuoteStopsAtTheWalletLimit()
        {
            var b=With(Bread.Cheese,5).Snapshot();
            b.opening=999999999;
            b.cash=b.opening-b.materials;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.AvailableToShip(0,1)==1 && s.Order(0,1) && s.Ship(0));
            s=Reload(s);
            Assert.That(s.Stock(Bread.Cheese)==4 && s.AvailableToShip(0,1)==0 && !s.CanShip(0));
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
        public void TodaysBreadLedgerUsesBothContractsWithoutCountingThemAsWalkIns()
        {
            var s=With(Bread.Cheese,4);
            const Bread id=Bread.Cheese;
            var initial=s.SalesFor(id);
            Assert.That(s.Order(0,1) && s.Ship(0) && s.Ship(1) && s.Order(0,2));
            s=Reload(s);
            var sent=s.SalesFor(id);
            Assert.That(sent.Shipped==2 && sent.Counter==0 && sent.Stock==2 && sent.Orders==initial.Orders);
            Assert.That(sent.Receipts==23 && s.BranchIncome==23 && s.SalesFor(Bread.Croissant).Shipped==0);
            s.Advance(BakeryBusiness.Visit+1000);
            s=Reload(s);
            var paid=s.SalesFor(id);
            Assert.That(paid.Counter==1 && paid.Shipped==2 && paid.Receipts==s.Sales && paid.Stock==1);
            Assert.That(paid.Orders==initial.Orders-1 && paid.Receipts==23+s.LastPrice);
            var next=Close(s).SalesFor(id);
            Assert.That(next.Shipped==0 && next.Counter==0 && next.Receipts==0);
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
        public void ACounterBuyerAddsOneToAnUnfilledBranchTargetOnlyWhenTheyCanPay()
        {
            var b=Shop(day:13).Store.Snapshot();
            b.unlocked=120;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            const Bread id=Bread.Melon;
            Assert.That(s.Order(1,2) && s.SetAutoShip(1,true) && s.SetGoal(id,1));
            var run=new ShopRun(s);
            Assert.That(!s.CanSuggestDispatch(id));
            run.Automate(true);
            Assert.That(s.Demand(id)==1 && s.Demand(id,true)==1 && s.DispatchGoal(id)==2);
            Assert.That(s.CanSuggestDispatch(id) && s.DispatchShortage()==id);
            var quote=s.EstimateDispatchGoal(1,2);
            Assert.That(quote.Batch==2 && quote.Bill==s.BatchCost(ShopMenu.Get(id),2));
            Assert.That(s.SetTag(id,130) && s.Demand(id)==1 && s.Demand(id,true)==0);
            Assert.That(s.DispatchGoal(id)==1 && s.DispatchShortage(1)==Bread.None && !s.CanSuggestDispatch(id));
            Assert.That(s.EstimateDispatchGoal(1,2).Batch==1);
            s=Reload(s);
            Assert.That(s.Goal(id)==1 && s.Shipped==0 && s.Cash==b.cash && s.Materials==0);
            Assert.That(s.DispatchGoal(id)==1 && s.SetTag(id,120) && s.CanSuggestDispatch(id));
            Assert.That(s.SetAutoShip(1,false) && !s.CanSuggestDispatch(id) && s.DispatchShortage()==Bread.None);
        }

        [Test]
        public void TheNextLoafQuoteCountsTheFirstPaidPiecesOnlyOnce()
        {
            const Bread id=Bread.Croissant;
            var s=Shop(cash:11).Store;
            Assert.That(s.Order(0,2) && s.SetAutoShip(0,true) && s.SetGoal(id,0));
            new ShopRun(s).Automate(true);
            Assert.That(s.CanSuggestDispatch(id) && s.DispatchGoal(id)==2);
            var q=s.EstimateDispatchGoal(0,2);
            Assert.That(q.Batch==1 && q.Bill==6 && q.CashAfter==5 && q.MissingGold==1);
            Assert.That(s.EstimateGoal(id,1).MissingGold==0 && s.EstimateGoal(id,0).MissingGold==0);
            Assert.That(s.SetGoal(id,2) && !s.CanSuggestDispatch(id));
            s=Reload(s);
            Assert.That(s.Cash==11 && s.Materials==0 && s.EstimateGoal(id,2).MissingGold==1);
            var stock=With(id,1);
            var less=stock.EstimateGoal(id,2);
            Assert.That(less.Paid==1 && less.Batch==1 && less.MissingGold==0 && less.Bill==6);
            var paid=stock.EstimateGoal(id,1);
            Assert.That(paid.Paid==1 && paid.Batch==0 && paid.Bill==0 && paid.MissingGold==0);
        }

        [Test]
        public void PreviewIsAbsentOnManualClosedAndCompletedRoutesAndSurvivesReloadWhenActive()
        {
            var s=With(Bread.Croissant,3);
            const Bread id=Bread.Croissant;
            new ShopRun(s).Automate(true);
            Assert.That(s.Order(0,2) && s.SetGoal(id,0) && !s.CanSuggestDispatch(id));
            Assert.That(!s.CanSuggestDispatch(Bread.None) && !s.CanSuggestDispatch(Bread.Melon));
            Assert.That(s.SetAutoShip(0,true) && Reload(s).CanSuggestDispatch(id));
            Assert.That(s.Ship(0) && s.CanSuggestDispatch(id) && s.Ship(0));
            s=Reload(s);
            Assert.That(!s.CanSuggestDispatch(id) && s.DispatchShortage()==Bread.None && s.Goal(id)==0);
            Assert.That(s.Dispatches(0)==2 && s.Stock(id)==1 && s.BranchIncome==38);
            var closed=Shop(branches:0);
            closed.Automate(true);
            Assert.That(!closed.Store.CanSuggestDispatch(id));
        }

        [Test]
        public void ASharedSignCanReserveAMixerTrayWithoutAutoChangingTheGoal()
        {
            var s=Shop().Store;
            const Bread id=Bread.Croissant;
            Assert.That(s.Goal(id)==2 && s.Demand(id,true)>0 && s.DispatchGoal(id)==2 && s.DispatchGoal(Bread.None)==0);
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
            Assert.That(s.PostMenu(0) && s.Goal(id)==5 && s.Demand(id,true)>0 && s.DispatchGoal(id)==2);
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
            Assert.That(s.CheckoutBranch,Is.EqualTo(first));
            var again=Reload(s);
            Assert.That(again.BranchIncome==s.Contract(first).Price && again.CheckoutBranch==-1);
            s.Advance(-s.VisitTime);
            Assert.That(s.CheckoutBranch,Is.EqualTo(-1));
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

        // The guest already heading for the counter may be tomorrow's
        // first guest. This is the same promise the queue shows on screen.
        [TestCase(false,2)]
        [TestCase(true,2)]
        [TestCase(false,3)]
        [TestCase(true,3)]
        public void LastCheckoutKeepsOneLoafForTheNextVisibleGuest(bool automatic,int pieces)
        {
            var b=With(Bread.Cheese,pieces).Snapshot();
            b.completed=b.missed=Shop().Store.Guests-1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.Order(0,1));
            Assert.That(s.SetAutoShip(0,automatic) && s.SetAutoShip(1,automatic));
            new ShopRun(s).Automate(automatic);
            int day=s.Day, cash=s.Cash;
            s.Advance(BakeryBusiness.Visit+1200);
            Assert.That(s.PreviewTomorrow && s.Completed==s.Guests && s.Served==1);
            Assert.That(s.Upcoming(1),Is.EqualTo(Bread.Cheese));
            if (!automatic && pieces>2) Assert.That(s.Ship(0));
            s=Reload(s);
            Assert.That(s.Shipped,Is.EqualTo(pieces-2),"The next ticket is not surplus");
            Assert.That(s.Stock(Bread.Cheese),Is.EqualTo(1));
            Assert.That(s.InCase(1) && !s.Ship(0) && !s.Ship(1));
            Assert.That(s.Cash,Is.EqualTo(cash+s.LastPrice+s.BranchIncome));
            s.Advance(-s.VisitTime);
            s=Reload(s);
            Assert.That(s.Day==day+1 && s.Wanted==Bread.Cheese);
            Assert.That(s.Stock(Bread.Cheese)==1 && s.Spare(Bread.Cheese)==0 && s.Shipped==0);
        }

        [TestCase(2)]
        [TestCase(3)]
        public void ReturningDuringTheLastSaleProtectsTomorrowAndPostsOnlyOnce(int pieces)
        {
            var b=With(Bread.Cheese,pieces).Snapshot();
            b.completed=b.missed=Shop().Store.Guests-1;
            b.visitTime=BakeryBusiness.Visit-50;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.Order(0,1));
            Assert.That(s.SetAutoShip(0,true) && s.SetAutoShip(1,true));
            var r=new ShopRun(s);
            r.Automate(true);
            const long start=1700000000, back=start+BakeryBusiness.OfflineInterval;
            int cash=s.Cash;
            r.Checkpoint(start);
            var resume=new ShopRun(Reload(s));
            Assert.That(resume.ResumeShop(back));
            Assert.That(resume.Store.CheckoutBranch,Is.EqualTo(-1));
            s=Reload(resume.Store);
            Assert.That(s.ReturnSlip.shipped,Is.EqualTo(pieces-2));
            Assert.That(s.ReturnSlip.sold,Is.EqualTo(pieces-1));
            Assert.That(s.Stock(Bread.Cheese),Is.EqualTo(1));
            Assert.That(s.Spare(Bread.Cheese),Is.Zero);
            Assert.That(s.Cash,Is.EqualTo(cash+s.ReturnSlip.Net));
            var again=new ShopRun(Reload(s));
            Assert.That(!again.ResumeShop(back));
            Assert.That(again.Store.Cash==s.Cash && again.Store.Stock(Bread.Cheese)==1);
        }

        [Test]
        public void TheNewSignReleasesAFormerReservationButKeepsTheNewOne()
        {
            var b=With(Bread.Cheese,2).Snapshot();
            b.completed=b.missed=Shop().Store.Guests-1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            s.Advance(BakeryBusiness.Visit+1200);
            Assert.That(s.Served==1 && s.Stock(Bread.Cheese)==1);
            Assert.That(s.PreviewTomorrow && s.Upcoming(1)==Bread.Cheese);
            Assert.That(s.Spare(Bread.Cheese),Is.Zero);
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant) && s.Upcoming(1)==Bread.Croissant);
            Assert.That(s.Spare(Bread.Cheese)==1 && s.Ship(1));
            Assert.That(Reload(s).BranchIncome,Is.EqualTo(s.Contract(1).Price));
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
