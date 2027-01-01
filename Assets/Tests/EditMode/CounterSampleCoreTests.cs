using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class CounterSampleCoreTests
    {
        const int Cheese=1<<(int)Bread.Cheese, Roll=1<<(int)Bread.Croissant;

        [TestCase(0,0,MenuChoice.Neither)]
        [TestCase(0,1,MenuChoice.Change)]
        [TestCase(1,0,MenuChoice.Change)]
        [TestCase(1,1,MenuChoice.Change)]
        [TestCase(-1,-1,MenuChoice.Keep)]
        [TestCase(0,-1,MenuChoice.Keep)]
        [TestCase(-1,0,MenuChoice.Keep)]
        [TestCase(1,-1,MenuChoice.Neither)]
        [TestCase(-1,1,MenuChoice.Neither)]
        public void APriceComparisonOnlyEmphasizesAnUnambiguousGain(int orders,int profit,MenuChoice focus)
        {
            var now=new MenuEstimate(5,2,20,10);
            var alternative=new MenuEstimate(5,2+orders,20+profit,10);
            var choice=new SalesComparison(now,alternative,true);
            Assert.That(choice.Buyers,Is.EqualTo(orders));
            Assert.That(choice.Margin,Is.EqualTo(profit));
            Assert.That(choice.Advantage,Is.EqualTo(focus));
        }

        [Test]
        public void ExtraGuestDoesNotPayForTheThirdCroissant()
        {
            var keep=new MenuEstimate(3,2,40,10);
            var lower=new MenuEstimate(3,3,42,15);
            var change=new SalesComparison(keep,lower,true);
            Assert.That(change.MoreSalesForLessProfit && change.Buyers==1 &&
                change.Receipts==2 && change.Materials==5 && change.Margin==-3);
            Assert.That(change.Advantage,Is.EqualTo(MenuChoice.Neither));
            var undo=new SalesComparison(lower,keep,true);
            Assert.That(!undo.MoreSalesForLessProfit && undo.Buyers==-1 &&
                undo.Receipts==-2 && undo.Materials==-5 && undo.Margin==3);
        }

        [Test]
        public void OnlyCoveredLoavesCountTowardTheAutomaticBreakdown()
        {
            var keep=new MenuEstimate(3,2,40,10);
            var trial=new MenuEstimate(3,3,42,15,uncovered:1,uncoveredMargin:9,uncoveredReceipts:14);
            var auto=new SalesComparison(keep,trial,true);
            Assert.That(auto.Limited && !auto.MoreSalesForLessProfit && auto.Buyers==0 &&
                auto.Receipts==-12 && auto.Materials==0 && auto.Margin==-12);
            var manual=new SalesComparison(keep,trial,false);
            Assert.That(manual.MoreSalesForLessProfit && manual.Receipts==2 &&
                manual.Materials==5 && manual.Margin==-3);
        }

        [Test]
        public void RefillLimitChangesWhichMenuIsWorthKeeping()
        {
            var now=new MenuEstimate(8,6,66,30);
            var old=new MenuEstimate(8,7,100,49,uncovered:3,uncoveredMargin:27);
            var hand=new SalesComparison(now,old,false);
            Assert.That(!hand.Limited && hand.Buyers==1 && hand.Margin==15);
            Assert.That(hand.Advantage,Is.EqualTo(MenuChoice.Change));
            var limited=new SalesComparison(now,old,true);
            Assert.That(limited.Limited && limited.Buyers==-2 && limited.Margin==-12);
            Assert.That(limited.Advantage,Is.EqualTo(MenuChoice.Keep));
            var reversed=new SalesComparison(old,now,true);
            Assert.That(reversed.Limited && reversed.Buyers==2 && reversed.Margin==12);
            Assert.That(reversed.Advantage,Is.EqualTo(MenuChoice.Change));
        }

        [Test]
        public void ARevertNamesOnlyTheSingleListingItWillChange()
        {
            foreach (var recipe in ShopMenu.All)
            {
                int bit=1<<(int)recipe.Id;
                int initial=recipe.Id==Bread.Cheese ? Roll : Cheese;
                foreach (bool reintroduce in new[]{true,false})
                {
                    int extra=initial|bit;
                    var change=new CounterSample { kind=ChangeKind.Menu,
                        before=reintroduce ? extra : initial, after=reintroduce ? initial : extra };
                    Assert.That(change.ChangedListing,Is.EqualTo(recipe.Id));
                    Assert.That(change.RestoresListing,Is.EqualTo(reintroduce));
                }
            }
        }

        [TestCase(ChangeKind.None,0,0)]
        [TestCase(ChangeKind.Menu,0,Cheese)]
        [TestCase(ChangeKind.Menu,Roll,0)]
        [TestCase(ChangeKind.Menu,Cheese,Roll)]
        [TestCase(ChangeKind.Menu,Cheese,Cheese)]
        [TestCase(ChangeKind.Price,100,110)]
        public void ARevertNeverDescribesTheRotatingBoardOrASwapAsAddingOneBread(
            ChangeKind kind,int first,int second)
        {
            var sample=new CounterSample { kind=kind,before=first,after=second };
            Assert.That(sample.ChangedListing,Is.EqualTo(Bread.None));
            Assert.That(sample.RestoresListing,Is.False);
        }

        [Test]
        public void ReversingTheListingPreservesTheHeldOrderAndSwapsTheNextRevert()
        {
            var shop=Begin(1);
            Assert.That(shop.PostMenu(Cheese|Roll));
            shop.Advance(BakeryBusiness.Arrival);
            int beforeCash=shop.Cash;
            var requested=shop.Wanted;
            Assert.That(shop.PostMenu(Roll));
            var change=shop.RecentChange;
            Assert.That(change.ChangedListing==Bread.Cheese && change.RestoresListing && change.skipTicket);
            var loaded=Read(shop.Snapshot());
            Assert.That(loaded.RecentChange,Is.EqualTo(change));
            Assert.That(loaded.RevertChange(change) && !loaded.RevertChange(change));
            Assert.That(loaded.RecentChange.ChangedListing==Bread.Cheese && !loaded.RecentChange.RestoresListing);
            Assert.That(loaded.Wanted==requested && loaded.Cash==beforeCash && loaded.MenuSelection==(Cheese|Roll));
        }

        static BakeryBusiness Read(ShopBook b)
        {
            Assert.That(BakeryBusiness.TryRestore(b,out var store),Is.True);
            Assert.That(store.RecentChange,Is.EqualTo(b.change));
            return store;
        }

        static BakeryBusiness Begin(int pieces=2)
        {
            var shop=new BakeryBusiness();
            shop.StartService();
            var b=shop.Snapshot();
            b.made[1]=b.stock[1]=pieces;
            b.opening=(b.cash=40)+(b.materials=pieces*5);
            return Read(b);
        }

        static void CheckPreview(BakeryBusiness store)
        {
            var shown=store.RecentChange;
            int money=store.Cash, day=store.Day, visit=store.VisitTime;
            var ticket=store.Wanted;
            var copy=Read(store.Snapshot());
            Assert.That(store.CompareChange(shown,out var keep,out var revert));
            MenuEstimate Quote(BakeryBusiness s) => shown.kind==ChangeKind.Price ?
                s.Estimate(shown.bread,s.PricePercent(shown.bread)) : s.EstimateBoard(s.MenuSelection);
            Assert.That(keep,Is.EqualTo(Quote(copy)));
            Assert.That(copy.RevertChange(shown));
            Assert.That(revert,Is.EqualTo(Quote(copy)));
            Assert.That(!copy.CompareChange(shown,out var a,out var b));
            Assert.That(a.Requests==0 && b.Requests==0);
            Assert.That(store.Wanted==ticket && store.Cash==money && store.Day==day &&
                store.VisitTime==visit && store.RecentChange.Equals(shown));
            Read(store.Snapshot());
        }

        static BakeryBusiness CloseCheeseOnly()
        {
            var s=Begin(5);
            Assert.That(s.SetGoal(Bread.Croissant,0) && s.SetTag(Bread.Croissant,80) && s.PostMenu(Cheese));
            new ShopRun(s).Automate(true);
            for (int i=0;i<120 && !s.PreviewTomorrow;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow && s.Day==1 && s.Completed==5 && s.Sales==40);
            return s;
        }

        [Test]
        public void RefillPreviewsBothBoardsAtTomorrowsCostWithoutPostingTheOtherMenu()
        {
            var s=CloseCheeseOnly();
            var shown=s.RecentChange;
            int cash=s.Cash, visit=s.VisitTime;
            Assert.That(s.CompareChange(shown,out var keep,out var undo));
            Assert.That(keep.Covered==6 && keep.CoveredMargin==36);
            Assert.That(undo.Buyers==7 && undo.Covered==4 && undo.CoveredMargin==24);
            Assert.That(!s.Listed(Bread.Croissant) && undo.FirstMissing==Bread.Croissant);
            for (int n=0;n<=s.Capacity;n++)
            {
                Assert.That(s.CompareRefill(shown,Bread.Croissant,n,out var current,out var previous,out var plan));
                Assert.That(current,Is.EqualTo(keep));
                Assert.That(previous.Covered==(n==0 ? 4 : 7) && previous.CoveredMargin==(n==0 ? 24 : 51));
                Assert.That(plan.Active && plan.Batch==System.Math.Min(s.BatchLimit,n) && plan.Bill==5*plan.Batch);
                Assert.That(plan.CashAfter,Is.EqualTo(cash-plan.Bill));
                Assert.That(s.Cash==cash && s.VisitTime==visit && s.RecentChange.Equals(shown) &&
                    s.Day==1 && s.MenuSelection==Cheese && s.Goal(Bread.Croissant)==0 && s.Sales==40);
            }
            Assert.That(!s.ApplyRefill(shown,Bread.Croissant,0));
            Assert.That(s.ApplyRefill(shown,Bread.Croissant,2));
            Assert.That(!s.ApplyRefill(shown,Bread.Croissant,1));
            s=Read(s.Snapshot());
            Assert.That(!s.ActiveTarget(Bread.Croissant) && s.Goal(Bread.Croissant)==2);
            Assert.That(s.CompareChange(shown,out var after,out var potential) && after.Equals(keep));
            Assert.That(potential.Covered==7 && potential.CoveredMargin==51);
            Assert.That(s.MenuSelection==Cheese && s.Sales==40 && s.Cash==cash && s.RevertChange(shown));
            Assert.That(s.ActiveTarget(Bread.Croissant) && s.Goal(Bread.Croissant)==2 &&
                s.MenuSelection==0 && s.Day==1 && s.VisitTime==visit && s.Cash==cash);
            Assert.That(s.RecentChange.guests==0 && !s.CompareRefill(shown,Bread.Croissant,2,out _,out _,out _));
            Read(s.Snapshot());
        }

        [Test]
        public void PricePreviewRefillsOnlyTheSelectedLoafAndOnlyWhileTheQuoteIsCurrent()
        {
            var s=Begin(1);
            Assert.That(s.PostMenu(Cheese) && s.SetGoal(Bread.Cheese,0) && s.SetTag(Bread.Cheese,130));
            var shown=s.RecentChange;
            var run=new ShopRun(s);
            Assert.That(!s.ApplyRefill(shown,Bread.Cheese,2));
            run.Automate(true);
            Assert.That(s.CompareRefill(shown,Bread.Cheese,3,out var high,out var original,out var batch));
            Assert.That(high.Buyers==0 && original.Covered==4 && original.CoveredMargin==20);
            Assert.That(batch.Stock==1 && batch.Missing==2 && batch.Batch==2 && batch.Bill==10);
            Assert.That(!s.ApplyRefill(shown,Bread.None,1) && !s.ApplyRefill(shown,(Bread)999,1));
            Assert.That(!s.ApplyRefill(shown,Bread.Cheese,-1) && !s.ApplyRefill(shown,Bread.Cheese,s.Capacity+1));
            Assert.That(s.SetGoal(Bread.Croissant,0) && !s.ApplyRefill(shown,Bread.Croissant,1));
            Assert.That(s.SetGoal(Bread.Cheese,1) && !s.ApplyRefill(shown,Bread.Cheese,2));
            Assert.That(s.SetGoal(Bread.Cheese,0) && s.SetTag(Bread.Cheese,120));
            Assert.That(!s.ApplyRefill(shown,Bread.Cheese,3));
            Assert.That(s.ApplyRefill(s.RecentChange,Bread.Cheese,3));
            Assert.That(s.Stock(Bread.Cheese)==1 && s.Goal(Bread.Cheese)==3 &&
                s.Price(Bread.Cheese)==12 && s.MenuSelection==Cheese && s.Cash==40 && s.Completed==0);
            Read(s.Snapshot());
        }

        [Test]
        public void ACarriedOrderStillUsesItsIngredientBudgetWhenTheBoardNoLongerListsIt()
        {
            var s=Begin(0);
            Assert.That(s.SetGoal(Bread.Cheese,0));
            new ShopRun(s).Automate(true);
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.PostMenu(Roll) && s.RecentChange.skipTicket && s.Wanted==Bread.Cheese);
            var sample=s.RecentChange;
            Assert.That(!s.Listed(Bread.Cheese) && s.EstimateGoal(Bread.Cheese,0).Active);
            Assert.That(s.CompareRefill(sample,Bread.Cheese,1,out var keep,out _,out var batch));
            Assert.That(keep.Covered>0 && batch.Bill==5 && batch.CashAfter==35);
            Assert.That(s.ApplyRefill(sample,Bread.Cheese,1));
            Assert.That(s.Wanted==Bread.Cheese && s.ActiveTarget(Bread.Cheese) && s.MenuSelection==Roll &&
                s.RecentChange.Equals(sample) && s.Cash==40 && s.Stock(Bread.Cheese)==0);
            Read(s.Snapshot());
        }

        [TestCase(0,40,0,3,0,false)]
        [TestCase(2,40,0,3,0,false)]
        [TestCase(0,6,0,1,0,false)]
        [TestCase(0,4,0,1,0,true)]
        [TestCase(0,0,0,1,0,true)]
        [TestCase(0,3,1,0,2,false)]
        [TestCase(0,40,5,1,0,false)]
        [TestCase(0,40,6,0,0,false)]
        public void PriceSupplyQuotesOnlyTheFirstTrayAndCannotSubmitAnOrder(
            int paid,int cash,int other,int batch,int gold,bool sample)
        {
            var start=Begin(paid);
            var b=start.Snapshot();
            b.stock[2]=b.made[2]=other;
            b.materials+=other*start.Cost(ShopMenu.Get(Bread.Croissant));
            b.opening=(b.cash=cash)+b.materials;
            var s=Read(b);
            var quote=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(quote.Ready==paid && quote.FreeSpace==6-paid-other);
            Assert.That(quote.Batch==batch && quote.MissingGold==gold && quote.FreeSample==sample);
            Assert.That(quote.Short(0)==0 && quote.FirstTray(paid)==0 &&
                quote.FirstTray(paid+1)==System.Math.Min(batch,1));
            for (int tag=70;tag<=160;tag+=10)
            {
                var demand=s.Estimate(Bread.Cheese,tag);
                Assert.That(quote.Short(demand.Buyers),Is.EqualTo(demand.Uncovered));
                Assert.That(quote.FirstTray(demand.Buyers),Is.EqualTo(System.Math.Min(batch,demand.Uncovered)));
            }
            Assert.That(s.SupplyAtCounter(Bread.None),Is.EqualTo(default(PriceSupply)));
            Assert.That(s.SupplyAtCounter(Bread.Cake),Is.EqualTo(default(PriceSupply)));
            Assert.That(s.Cash==cash && s.Count==0 && s.Space==6-paid-other && s.Sample==sample);
            Assert.That(s.Stock(Bread.Cheese)==paid && s.Stock(Bread.Croissant)==other);
            Assert.That(Read(s.Snapshot()).SupplyAtCounter(Bread.Cheese),Is.EqualTo(quote));
        }

        [Test]
        public void CheeseSampleCannotBeQuotedForAnyOtherRecipe()
        {
            var b=Begin(0).Snapshot();
            b.cash=b.opening=0;
            var shop=Read(b);
            var roll=shop.SupplyAtCounter(Bread.Croissant);
            Assert.That(shop.Sample && roll.Batch==0 && !roll.FreeSample);
            Assert.That(roll.MissingGold,Is.EqualTo(shop.BatchCost(ShopMenu.Get(Bread.Croissant),1)));
            var help=shop.SupplyAtCounter(Bread.Cheese);
            Assert.That(help.FreeSample && help.Batch==1 && help.FirstTray(4)==1);
            Assert.That(shop.Sample && shop.Cash==0);
        }

        [Test]
        public void APositiveAutomaticGoalDoesNotCreatePreparedStockOrSpace()
        {
            var start=Begin(1);
            var b=start.Snapshot();
            b.stock[2]=b.made[2]=5;
            b.materials+=5*start.Cost(ShopMenu.Get(Bread.Croissant));
            b.opening=b.cash+b.materials;
            var s=Read(b);
            Assert.That(s.PostMenu(Cheese) && s.SetGoal(Bread.Cheese,3));
            var run=new ShopRun(s);
            run.Automate(true);
            var plan=s.Estimate(Bread.Cheese,90);
            var quote=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(plan.Covered==plan.Buyers && plan.Covered>1);
            Assert.That(quote.Ready==1 && quote.Short(plan.Buyers)==plan.Buyers-1);
            Assert.That(quote.Batch==0 && quote.FreeSpace==0);
            run.Automate(false);
            var manual=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(s.Estimate(Bread.Cheese,90).Covered==1 && !manual.Automatic);
            Assert.That(quote.Automatic && quote.Target==3 && manual.Batch==0 && manual.Ready==quote.Ready);
        }


        [TestCase(0,0,0)]
        [TestCase(0,1,1)]
        [TestCase(1,1,0)]
        [TestCase(2,1,0)]
        [TestCase(1,3,2)]
        [TestCase(0,6,3)]
        public void PriceQuoteDoesNotPromiseARefillBeyondTheAutomaticGoal(int paid,int target,int first)
        {
            var s=Begin(paid);
            var run=new ShopRun(s);
            Assert.That(s.PostMenu(Cheese) && s.SetGoal(Bread.Cheese,target));
            run.Automate(true);
            var quote=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(quote.ToTarget==System.Math.Max(0,target-paid) && quote.Automatic);
            Assert.That(quote.FirstTray(6),Is.EqualTo(first));
            Assert.That(quote.FirstTray(paid),Is.Zero);
            Assert.That(quote.FirstTray(6),Is.EqualTo(s.Refill().Count));
            Assert.That(s.Count==0 && s.Reserved(Bread.Cheese)==paid && s.Goal(Bread.Cheese)==target);
            run.Automate(false);
            var manual=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(manual.FirstTray(6)==3 && manual.Batch==quote.Batch && !manual.Automatic);
        }

        [Test]
        public void FreeFlourOnAPriceSlipStillNeedsAHandAtTheMill()
        {
            var start=Begin(0).Snapshot();
            start.cash=start.opening=0;
            var s=Read(start);
            var run=new ShopRun(s);
            Assert.That(s.PostMenu(Cheese) && s.SetGoal(Bread.Cheese,1));
            run.Automate(true);
            var quote=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(quote.FreeSample && quote.Batch==1 && quote.MissingGold==0);
            Assert.That(s.Refill().Count==0 && run.CanAskMill && s.Sample && !s.UsingSample);
        }

        [TestCase(0,0,0)]
        [TestCase(5,40,1)]
        [TestCase(6,40,0)]
        public void RefillDistinguishesPotentialDemandFromTheFirstAffordableTray(int other,int cash,int batch)
        {
            var start=Begin(0);
            var b=start.Snapshot();
            b.stock[2]=b.made[2]=other;
            b.materials=other*start.Cost(ShopMenu.Get(Bread.Croissant));
            b.opening=(b.cash=cash)+b.materials;
            var s=Read(b);
            Assert.That(s.PostMenu(Cheese) && s.SetGoal(Bread.Cheese,0) && s.SetTag(Bread.Cheese,130));
            new ShopRun(s).Automate(true);
            Assert.That(s.CompareRefill(s.RecentChange,Bread.Cheese,3,out var high,out var original,out var plan));
            Assert.That(original.Covered==4 && high.Covered==0 && plan.Missing==3);
            Assert.That(plan.CashAfter==cash-plan.Bill && plan.FreeSpace==6-other);
            Assert.That(plan.Batch==batch && plan.Bill==5*batch && s.Goal(Bread.Cheese)==0);
            Assert.That(s.Cash==cash && s.Stock(Bread.Croissant)==other && s.Space==6-other);
            Read(s.Snapshot());
        }

        [Test]
        public void UndoQuoteUsesTheRemainingOrdersAtBothTagsEvenAfterFourGuests()
        {
            var s=Begin(6);
            Assert.That(!s.CompareChange(s.RecentChange,out _,out _));
            Assert.That(s.PostMenu(Cheese) && s.SetTag(Bread.Cheese,130));
            CheckPreview(s);
            Assert.That(s.CompareChange(s.RecentChange,out var keep,out var revert));
            Assert.That(keep.Requests==5 && keep.Buyers==0 && keep.Margin==0);
            Assert.That(revert.Requests==5 && revert.Buyers==4 && revert.Margin==20);
            for (int i=0;i<4;i++)
            {
                s.Advance(BakeryBusiness.Visit);
                Assert.That(s.Haggle());
                s.Advance(BakeryBusiness.Exit);
            }
            Assert.That(s.RecentChange.Complete && s.Completed==4);
            CheckPreview(s);
            Assert.That(s.CompareChange(s.RecentChange,out keep,out revert));
            Assert.That(keep.Buyers==0 && revert.Buyers==1 && revert.Margin==5);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Haggle() && s.PreviewTomorrow);
            CheckPreview(s);
            Assert.That(s.CompareChange(s.RecentChange,out keep,out revert));
            Assert.That(keep.Requests>5 && keep.Buyers==0 && revert.Margin==6*revert.Buyers);
            Assert.That(s.Day==1 && s.PreviewTomorrow && s.RecentChange.Complete);
        }

        [Test]
        public void ComparingTwoMenusRespectsTheTicketAndDoesNotRestoreAnOldRecommendation()
        {
            var s=Begin(1);
            Assert.That(s.Recommend(Bread.Cheese));
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.PostMenu(Roll) && s.RecentChange.skipTicket && s.Special==Bread.None);
            CheckPreview(s);
            Assert.That(s.CompareChange(s.RecentChange,out var keep,out var revert));
            Assert.That(keep.Requests==5 && revert.Requests==5 && s.Wanted==Bread.Cheese);
            Assert.That(keep.Receipts!=revert.Receipts);
            Assert.That(s.MenuSelection==Roll && s.Special==Bread.None && s.Stock(Bread.Cheese)==1);
            Assert.That(s.Serve());
            CheckPreview(s);
            Assert.That(s.RecentChange.guests==0 && s.Served==1 && s.Cash==50);
        }

        [Test]
        public void CoverageOnlySpendsAPrepaidPieceOnceAndSkipsOverBudgetCustomers()
        {
            var s=Begin(1);
            var run=new ShopRun(s);
            run.Automate(true);
            Assert.That(s.SetGoal(Bread.Cheese,0) && s.PostMenu(Cheese));
            var full=s.EstimateBoard(Cheese);
            Assert.That(full.Buyers==4 && full.Covered==1 && full.CoveredMargin==5);
            Assert.That(full.FirstMissing==Bread.Cheese && full.Uncovered==3 && full.Margin==20);
            Assert.That(s.Estimate(Bread.Cheese,100),Is.EqualTo(full));
            Assert.That(s.SetTag(Bread.Cheese,130));
            Assert.That(s.CompareChange(s.RecentChange,out var high,out var normal));
            Assert.That(high.Uncovered==0 && high.Covered==0 && high.FirstMissing==Bread.None);
            Assert.That(normal,Is.EqualTo(full));
            CheckPreview(s);
            Assert.That(s.Stock(Bread.Cheese)==1 && s.Cash==40 && s.Completed==0);
        }

        [Test]
        public void CommittedDoughCountsBeforeItReachesTheShelfAndASliderCannotStartABatch()
        {
            var s=Begin(0);
            Assert.That(s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            int dough=s.Count, money=s.Cash;
            Assert.That(s.PostMenu(Cheese) && s.SetGoal(Bread.Cheese,0));
            var run=new ShopRun(s);
            run.Automate(true);
            var current=s.EstimateBoard(Cheese);
            Assert.That(dough>0 && current.Buyers>dough && current.Covered==dough);
            var quote=s.SupplyAtCounter(Bread.Cheese);
            Assert.That(quote.Ready==dough && quote.Short(current.Buyers)==current.Uncovered &&
                quote.FreeSpace==s.Capacity-dough && quote.FirstTray(dough)==0);
            Assert.That(current.CoveredMargin==dough*5 && current.UncoveredMargin==current.Margin-dough*5);
            var more=s.EstimateBoard(Cheese,refill:Cheese);
            Assert.That(more.Covered==current.Buyers && more.Margin==current.Margin && more.Uncovered==0);
            Assert.That(s.EstimateBoard(Cheese,refill:Roll),Is.EqualTo(default(MenuEstimate)));
            Assert.That(s.Stock(Bread.Cheese)==0 && s.Goal(Bread.Cheese)==0 && s.Cash==money && s.Count==dough);
            Assert.That(s.PostMenu(Cheese,Cheese) && s.EstimateBoard(Cheese).Equals(more));
            run.Automate(false);
            Assert.That(s.EstimateBoard(Cheese),Is.EqualTo(current));
            Read(s.Snapshot());
        }

        [Test]
        public void PricesForUnfilledOrdersDoNotCountTheirDrinksOrTipsAsReachableMargin()
        {
            var b=Begin(1).Snapshot();
            b.dining.moreTables=true;
            var s=Read(b);
            new ShopRun(s).Automate(true);
            Assert.That(s.OfferMilk && s.SetGoal(Bread.Cheese,0) && s.PostMenu(Cheese));
            var plan=s.EstimateBoard(Cheese);
            Assert.That(plan.Cups>1 && plan.Covered==1 && plan.CoveredMargin>5);
            Assert.That(plan,Is.EqualTo(s.Estimate(Bread.Cheese,100)));
            int cash=s.Cash;
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.Serve() && s.Cups(Bread.Cheese)==1);
            Assert.That(plan.CoveredMargin,Is.EqualTo(s.Cash-cash-s.Cost(ShopMenu.Get(Bread.Cheese))));
            var after=s.EstimateBoard(Cheese);
            Assert.That(after.Covered==0 && after.CoveredMargin==0 && after.Margin==plan.UncoveredMargin);
            Read(s.Snapshot());
        }

        [Test]
        public void APriceWithNoRequestsIsNotMistakenForARefusal()
        {
            var s=Begin();
            Assert.That(s.PostMenu(Cheese) && s.SetTag(Bread.Croissant,160));
            Assert.That(s.CompareChange(s.RecentChange,out var keep,out var revert));
            Assert.That(keep.Requests==0 && revert.Requests==0 && s.RecentChange.tooDear==0);
            CheckPreview(s);
        }

        [Test]
        public void PriorPriceFollowsTheLastDecisionWithoutSpendingOrRenewingItsSample()
        {
            var s=Begin();
            Assert.That(!s.TryPreviousPrice(Bread.Cheese,out var tick) && tick==0);
            Assert.That(s.SetTag(Bread.Cheese,130));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Haggle());
            s=Read(s.Snapshot());
            var sold=s.RecentChange;
            Assert.That(!s.TryPreviousPrice(Bread.Croissant,out tick) && tick==0);
            Assert.That(s.TryPreviousPrice(Bread.Cheese,out tick) && tick==100);
            var preview=s.Estimate(Bread.Cheese,tick);
            Assert.That(preview.Requests,Is.EqualTo(2));
            Assert.That(s.Price(Bread.Cheese)==13 && s.Cash==50 && s.Stock(Bread.Cheese)==1);
            Assert.That(s.RecentChange,Is.EqualTo(sold));
            Assert.That(s.SetTag(Bread.Cheese,tick));
            Assert.That(s.TryPreviousPrice(Bread.Cheese,out tick) && tick==130);
            Assert.That(!s.RevertChange(sold) && s.PostMenu(Cheese));
            Assert.That(!Read(s.Snapshot()).TryPreviousPrice(Bread.Cheese,out tick) && tick==0);
        }

        [Test]
        public void AdjacentTicksForTheSameRoundedGoldDoNotOfferASecondPrice()
        {
            var b=Begin().Snapshot();
            b.floor=1;
            var shop=Read(b);
            Assert.That(shop.SetTag(Bread.Loaf,80) && shop.SetTag(Bread.Loaf,90));
            Assert.That(shop.Price(Bread.Loaf),Is.EqualTo(6));
            Assert.That(!Read(shop.Snapshot()).TryPreviousPrice(Bread.Loaf,out var tick) && tick==0);
            Assert.That(shop.SetTag(Bread.Loaf,100));
            Assert.That(shop.TryPreviousPrice(Bread.Loaf,out tick) && tick==90);
        }

        [Test]
        public void SameTagOrAnotherPreviewCannotWipeTheRecordOrChargeAnotherSale()
        {
            var s=Begin();
            Assert.That(!s.RecentChange.Active && s.SetTag(Bread.Cheese,130));
            var starting=s.RecentChange;
            Assert.That(starting.kind==ChangeKind.Price && starting.before==100 && starting.after==130);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Haggle() && !s.Haggle());
            s=Read(s.Snapshot());
            var sale=s.RecentChange;
            Assert.That(sale.guests==1 && sale.orders==1 && sale.bought==1 && sale.cheaper==1 && sale.receipts==10);
            Assert.That(!s.SetTag(Bread.Cheese,125) && s.SetTag(Bread.Cheese,130) && s.PostMenu(0));
            s.Estimate(Bread.Cheese,100);
            s.EstimateBoard(Roll);
            Assert.That(s.RecentChange,Is.EqualTo(sale));
            Assert.That(!s.RevertChange(starting) && s.RevertChange(sale) && !s.RevertChange(sale));
            Assert.That(s.Price(Bread.Cheese)==10 && s.Cash==50 && s.Sales==10 && s.Stock(Bread.Cheese)==1);
            Assert.That(Read(s.Snapshot()).RecentChange.guests==0 && s.RecentChange.before==130);
        }

        [Test]
        public void OnlyTheFirstFourNewShoppersCountEvenAcrossASettlement()
        {
            var s=Begin(6);
            Assert.That(s.PostMenu(Cheese) && s.SetTag(Bread.Cheese,70));
            s.Advance(3*(BakeryBusiness.Visit+BakeryBusiness.Exit));
            Assert.That(s.RecentChange.guests==3);
            Assert.That(s.SetPrice(Bread.Cheese,-1));
            s.Advance(4*(BakeryBusiness.Visit+BakeryBusiness.Exit+BakeryBusiness.Patience));
            s=Read(s.Snapshot());
            var c=s.RecentChange;
            Assert.That(s.Day>1 && c.Complete && c.before==70 && c.after==80 && c.orders==4);
            Assert.That((c.bought,c.receipts,c.empty),Is.EqualTo((3,24,1)));
            s.Advance(120000);
            Assert.That(Read(s.Snapshot()).RecentChange,Is.EqualTo(c));
        }

        [Test]
        public void OldTicketIsIgnoredButLaterSubstitutionIsNotCountedAsAFullPriceSale()
        {
            var s=Begin();
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.PostMenu(Roll) && s.RecentChange.skipTicket);
            s=Read(s.Snapshot());
            Assert.That(s.Wanted==Bread.Cheese && s.Serve());
            Assert.That(!s.RecentChange.skipTicket && s.RecentChange.guests==0);
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(s.Wanted==Bread.Croissant && s.Offer(Bread.Cheese));
            var c=Read(s.Snapshot()).RecentChange;
            Assert.That(c.guests==1 && c.orders==1 && c.swapped==1 && c.bought==0 && c.receipts==0 &&
                c.Passed==0 && s.Sales==20);
            Assert.That(s.RevertChange(c) && s.MenuSelection==0 && s.Cash==60 &&
                s.Stock(Bread.Cheese)==0 && s.Goal(Bread.Cheese)==3);
        }

        [Test]
        public void RefusalNoStockAndNoDemandAreDifferentReactions()
        {
            var s=Begin(1);
            Assert.That(s.PostMenu(Cheese) && s.SetPrice(Bread.Cheese,1));
            s.Advance(BakeryBusiness.Visit+BakeryBusiness.PriceWait+1000);
            Assert.That(s.RecentChange.tooDear==1 && s.RecentChange.bought==0);
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit+1000);
            Assert.That(s.RecentChange.bought==1 && s.RecentChange.receipts==12);
            s.Advance(180000);
            var c=Read(s.Snapshot()).RecentChange;
            Assert.That(c.Complete && c.empty==2 && c.tooDear==1);
            Assert.That(s.SetTag(Bread.Croissant,150));
            s.Advance(200000);
            var empty=Read(s.Snapshot()).RecentChange;
            Assert.That(empty.Complete && empty.orders==0 && empty.empty==0 && empty.tooDear==0);
        }

        [Test]
        public void OfflineCanFinishAnOldTicketWithoutConsumingNewSamples()
        {
            var s=Begin(3);
            var run=new ShopRun(s);
            run.Automate(true);
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.SetTag(Bread.Cheese,110) && s.RecentChange.skipTicket);
            run.Checkpoint(1750000000);
            var back=new ShopRun(Read(s.Snapshot()));
            Assert.That(back.ResumeShop(1750003600));
            var returned=Read(back.Store.Snapshot());
            Assert.That(returned.ReturnSlip.sold>0 && returned.RecentChange.kind==ChangeKind.Price &&
                !returned.RecentChange.skipTicket && returned.RecentChange.guests==0 && returned.RecentChange.receipts==0);
            var cash=returned.Cash;
            Assert.That(!new ShopRun(returned).ResumeShop(1750003600) && returned.Cash==cash);
        }

        [Test]
        public void DeliveriesAreNotCounterVisits()
        {
            var b=Begin(3).Snapshot();
            b.floor=b.staff=b.branches=2;
            var s=Read(b);
            Assert.That(s.SetTag(Bread.Cheese,110) && s.Ship(1) && s.BranchIncome>0);
            Assert.That(Read(s.Snapshot()).RecentChange.guests==0 && s.RecentChange.receipts==0);
        }

        [Test]
        public void ACorruptNoteCannotBeReplayedAsAnEdit()
        {
            var s=Begin();
            Assert.That(s.SetTag(Bread.Cheese,110));
            var b=s.Snapshot();
            b.change.orders=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.change=s.RecentChange;
            b.change.receipts=int.MaxValue;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.change=s.RecentChange;
            b.change.after=120;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.change=s.RecentChange;
            b.change.before=1600;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.change=default;
            Assert.That(!Read(b).RecentChange.Active && !s.RevertChange(b.change));
        }
    }
}
