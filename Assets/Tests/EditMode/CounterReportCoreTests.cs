using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class CounterReportCoreTests
    {
        static BakeryBusiness Open(int n=2)
        {
            var book=new ShopBook { opening=40, cash=40-n*5, materials=n*5 };
            book.made[1]=book.stock[1]=n;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            store.StartService();
            Assert.That(store.SetTag(Bread.Cheese,130));
            return store;
        }

        static BakeryBusiness Reload(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var copy));
            Assert.That(copy.Report,Is.EqualTo(s.Report));
            Assert.That(copy.Yesterday,Is.EqualTo(s.Yesterday));
            return copy;
        }

        static BakeryBusiness AfterMiss()
        {
            var s=Open();
            while (s.Day==1) s.Advance(500);
            Assert.That(s.Yesterday.priceMiss==Bread.Cheese && s.Yesterday.refusedTag==130 &&
                s.Yesterday.refusedLimit==12);
            return Reload(s);
        }

        [Test]
        public void LedgerSeparatesPostedPriceReceiptsAndRemainingOrders()
        {
            var s=Open();
            const Bread id=Bread.Cheese;
            var initial=s.SalesFor(id);
            Assert.That(initial.Stock==2 && initial.Price==13 && initial.Counter==0 && initial.Shipped==0 &&
                        initial.Receipts==0 && initial.Orders==3);
            Assert.That(s.SalesFor(Bread.None),Is.EqualTo(default(BreadSales)));
            Assert.That(s.SalesFor(Bread.Cake),Is.EqualTo(default(BreadSales)));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Limit==10 && s.SalesFor(id).Orders==3 && s.Haggle());
            var after=Reload(s).SalesFor(id);
            Assert.That(after.Price==13 && after.Receipts==10 && after.Stock==1 &&
                        after.Counter==1 && after.Shipped==0 && after.Orders==2);
            int cash=s.Cash;
            Assert.That(s.SetTag(id,160));
            var repriced=Reload(s).SalesFor(id);
            Assert.That(repriced.Price==16 && repriced.Receipts==10 && repriced.Counter==1 && s.Cash==cash);
            Assert.That(initial.Price==13 && initial.Stock==2 && initial.Receipts==0);
        }

        [Test]
        public void LedgerReportsTheActualLoafAfterASubstitutionAndClearsAtRollover()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(s.Wanted==Bread.Croissant && s.Offer(Bread.Cheese));
            s=Reload(s);
            Assert.That(s.Substituted==1 && s.SalesFor(Bread.Croissant).Counter==0 &&
                        s.SalesFor(Bread.Croissant).Receipts==0 && s.SalesFor(Bread.Croissant).Orders==1);
            Assert.That(s.SalesFor(Bread.Cheese).Counter==1 && s.SalesFor(Bread.Cheese).Receipts==13);
            for (int i=s.Completed;i<s.Guests;i++)
            {
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo());
                Assert.That(s.Completed,Is.EqualTo(i+1));
            }
            s=Reload(s);
            var closing=s.SalesFor(Bread.Cheese);
            Assert.That(s.PreviewTomorrow && closing.Orders==0 && closing.Counter==1 && closing.Receipts==13);
            s.Advance(BakeryBusiness.Exit);
            var next=Reload(s).SalesFor(Bread.Cheese);
            Assert.That(s.Day==2 && next.Stock==1 && next.Receipts==0 && next.Counter==0 && next.Orders>0);
        }

        [Test]
        public void YesterdayIsOnlyAnExampleUntilThePriceIsConfirmed()
        {
            var s=AfterMiss();
            var closed=s.Yesterday;
            var current=s.RecentChange;
            s.Advance(BakeryBusiness.Arrival);
            int cash=s.Cash, stock=s.Stock(Bread.Cheese), at=s.VisitTime;
            Assert.That(s.CompareLostOrder(Bread.Cheese,out var q));
            Assert.That((q.Tomorrow,q.Current,q.Gold,q.Match),Is.EqualTo((false,130,12,120)));
            Assert.That(q.Change.Requests,Is.EqualTo(q.Keep.Requests));
            Assert.That(q.Change,Is.EqualTo(s.Estimate(Bread.Cheese,120)));
            Assert.That(q.Keep,Is.EqualTo(s.Estimate(Bread.Cheese,130)));
            // No day-two cheese customer has the high day-one budget.
            Assert.That(q.Keep.Buyers==0 && q.Change.Buyers==0);
            Assert.That(s.FirstBuyerBelow(Bread.Cheese,q.Match,out var next,out var lower));
            Assert.That(next==10 && lower.Buyers>0 && lower.Equals(s.Estimate(Bread.Cheese,100)));
            Assert.That(lower.Covered==System.Math.Min(stock,lower.Buyers));
            Assert.That(Reload(s).CompareLostOrder(Bread.Cheese,out var again) && again.Equals(q));
            Assert.That(s.Yesterday.Equals(closed) && s.RecentChange.Equals(current) && s.VisitTime==at &&
                s.Cash==cash && s.Stock(Bread.Cheese)==stock && s.Price(Bread.Cheese)==13);
            Assert.That(s.SetTag(Bread.Cheese,q.Match) && !s.CompareLostOrder(Bread.Cheese,out _));
            s=Reload(s);
            Assert.That(s.Price(Bread.Cheese)==12 && s.Yesterday.Equals(closed) &&
                s.RecentChange.before==130 && s.RecentChange.after==120 && s.RecentChange.skipTicket);
        }

        [TestCase(false,110,14,20,40,30,42,27)]
        [TestCase(true,130,18,23,44,34,50,35)]
        public void MoreCustomersCanLowerMarginAndClerkCanMatchOnlySomeBudgets(bool clerk,int tag,
            int budget,int gold,int keepSales,int keepMargin,int changeSales,int changeMargin)
        {
            const Bread roll=Bread.Croissant;
            var first=new BakeryBusiness();
            first.StartService();
            var opening=first.Snapshot();
            if (clerk)
            {
                opening.staff=opening.floor=1;
                opening.opening=opening.cash=180;
            }
            Assert.That(BakeryBusiness.TryRestore(opening,out var s));
            var run=new ShopRun(s);
            run.Automate(true);
            Assert.That(s.PostMenu(0) && s.SetTag(roll,tag) && s.SetGoal(roll,2));
            for (int i=0;i<3600 && s.Day==1;i++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(s.Day==2 && s.Completed==0 && s.Yesterday.priceMiss==roll);
            s=Reload(s);
            Assert.That(s.CompareLostOrder(roll,out var quote));
            Assert.That((s.Price(roll),quote.Gold,quote.Change.Requests),Is.EqualTo((gold,budget,3)));
            Assert.That((quote.Keep.Buyers,quote.Keep.Receipts,quote.Keep.Margin),
                Is.EqualTo((2,keepSales,keepMargin)));
            Assert.That((quote.Change.Buyers,quote.Change.Receipts,quote.Change.Margin),
                Is.EqualTo((3,changeSales,changeMargin)));
            Assert.That(!s.FirstBuyerBelow(roll,tag,out _,out _));
            Assert.That(s.PricePercent(roll)==tag && s.Sales==0 && s.Completed==0);
        }

        [Test]
        public void NoBudgetGuessForUnknownLegacyOrAlreadyFilledOrder()
        {
            Assert.That(!Open().CompareLostOrder(Bread.Cheese,out _));
            var s=AfterMiss();
            Assert.That(!s.CompareLostOrder(Bread.Croissant,out _) && !s.CompareLostOrder(Bread.None,out _) &&
                !s.CompareLostOrder((Bread)92,out _));
            var legacy=s.Snapshot();
            legacy.previous.priceMiss=Bread.None;
            legacy.previous.refusedTag=legacy.previous.refusedLimit=0;
            Assert.That(BakeryBusiness.TryRestore(legacy,out var earlier) && earlier.Yesterday.tooDear>0 &&
                !earlier.CompareLostOrder(Bread.Cheese,out _));
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(!s.CompareLostOrder(Bread.Cheese,out _));
        }

        [TestCase(70)]
        [TestCase(80)]
        [TestCase(90)]
        [TestCase(100)]
        [TestCase(110)]
        [TestCase(120)]
        [TestCase(130)]
        [TestCase(140)]
        [TestCase(150)]
        [TestCase(160)]
        public void OnlyTheClosestPriceWithNewDemandIsShownWhenNobodyCanPay(int start)
        {
            var s=AfterMiss();
            foreach (var id in new[]{Bread.Cheese,Bread.Croissant})
            {
                var old=s.Estimate(id,start);
                int expected=0;
                if (old.Buyers==0)
                    for (int step=70;step<start;step+=10)
                        if (s.Estimate(id,step).Buyers>0) expected=step;
                Assert.That(s.FirstBuyerBelow(id,start,out var price,out var next),Is.EqualTo(expected>0));
                Assert.That(price,Is.EqualTo(BakeryBusiness.TagPrice(id,expected)));
                Assert.That(next,Is.EqualTo(expected>0 ? s.Estimate(id,expected) : default));
                if (expected>0) Assert.That(next.Requests==old.Requests &&
                    next.Covered==System.Math.Min(s.Reserved(id),next.Buyers));
            }
            Assert.That(s.Price(Bread.Cheese)==13 && s.Price(Bread.Croissant)==18);
        }

        [Test]
        public void NoDemandOnTheNewMenuAndInvalidStepsDoNotInviteAnotherDiscount()
        {
            var s=AfterMiss();
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(!s.FirstBuyerBelow(Bread.Cheese,130,out _,out _));
            foreach (var id in new[]{Bread.None,Bread.Cake,(Bread)99})
                Assert.That(!s.FirstBuyerBelow(id,130,out _,out _));
            foreach (int tag in new[]{-10,0,65,69,131,170,999})
                Assert.That(!s.FirstBuyerBelow(Bread.Croissant,tag,out _,out _));
        }

        [TestCase(70)]
        [TestCase(80)]
        [TestCase(90)]
        [TestCase(100)]
        [TestCase(110)]
        [TestCase(120)]
        [TestCase(130)]
        [TestCase(140)]
        [TestCase(150)]
        [TestCase(160)]
        public void TheComparisonFollowsTodaysPriceEvenBelowTheOldBudget(int tag)
        {
            var s=AfterMiss();
            Assert.That(s.SetTag(Bread.Cheese,tag));
            if (tag==120) { Assert.That(!s.CompareLostOrder(Bread.Cheese,out _)); return; }
            Assert.That(s.CompareLostOrder(Bread.Cheese,out var q));
            Assert.That(q.Current==tag && q.Keep.Equals(s.Estimate(Bread.Cheese,tag)) &&
                q.Change.Equals(s.Estimate(Bread.Cheese,120)) && q.Gold==12);
            Assert.That(s.PricePercent(Bread.Cheese)==tag && s.Yesterday.refusedTag==130);
        }

        [Test]
        public void TheLastExitPreviewsTheNextCustomerListButDoesNotReplaceYesterday()
        {
            var s=AfterMiss();
            while (s.Day==2 && !s.PreviewTomorrow) s.Advance(50);
            var before=s.Yesterday;
            Assert.That(s.PreviewTomorrow && s.CompareLostOrder(Bread.Cheese,out _));
            Assert.That(s.CompareLostOrder(Bread.Cheese,out var q) && q.Tomorrow);
            Assert.That(s.Day==2 && s.Yesterday.Equals(before) && s.VisitTime<0);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==3 && q.Keep.Equals(s.Estimate(Bread.Cheese,q.Current)) &&
                q.Change.Equals(s.Estimate(Bread.Cheese,q.Match)));
        }

        [Test]
        public void TwoReasonsRetainOnlyTheLastExampleUntilTheNextSettlement()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            Assert.That(s.Report.priceMiss,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Report.refusedLimit,Is.EqualTo(10));
            Assert.That(s.Report.refusedTag,Is.EqualTo(130));
            Assert.That(s.SetTag(Bread.Cheese,160));
            s=Reload(s);
            Assert.That(s.Report.refusedTag,Is.EqualTo(130));
            for(int i=1;i<5;i++)
            {
                s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
                Assert.That(s.LetGo());
            }
            s=Reload(s);
            Assert.That(s.Report.stockMiss,Is.EqualTo(Bread.Croissant));
            Assert.That(s.Report.empty,Is.EqualTo(2));
            Assert.That(s.Report.tooDear,Is.EqualTo(3));
            Assert.That(s.Report.refusedTag,Is.EqualTo(160));
            Assert.That(s.Report.refusedLimit,Is.EqualTo(12));
            var last=s.Report;
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Day,Is.EqualTo(2));
            Assert.That(s.SetTag(Bread.Cheese,70));
            s=Reload(s);
            Assert.That(s.Yesterday,Is.EqualTo(last));
            Assert.That(s.Report,Is.EqualTo(default(CounterReport)));
            Assert.That(s.Stock(Bread.Cheese),Is.EqualTo(2));
            Assert.That(s.Cash,Is.EqualTo(30));
            while (s.Day==2) s.Advance(1000);
            s=Reload(s);
            Assert.That(s.Yesterday.priceMiss,Is.EqualTo(Bread.None));
            Assert.That(s.Yesterday.refusedLimit,Is.Zero);
        }

        [Test]
        public void AHighPriceWithNoStockOnlyCountsAsAStockout()
        {
            var s=Open(0);
            s.Advance(BakeryBusiness.Visit+BakeryBusiness.Patience);
            s=Reload(s);
            Assert.That(s.Report.stockMiss,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Report.empty,Is.EqualTo(1));
            Assert.That(s.Report.tooDear,Is.Zero);
            Assert.That(s.Report.priceMiss,Is.EqualTo(Bread.None));
        }

        [Test]
        public void OneOffDiscountDoesNotLogARejection()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Haggle() && !s.LetGo());
            Assert.That(Reload(s).Report,Is.EqualTo(default(CounterReport)));
            Assert.That(s.Price(Bread.Cheese),Is.EqualTo(13));
        }

        [Test]
        public void TotalsFromOlderBooksDoNotInventMissingExamples()
        {
            var s=Open(0);
            s.Advance(BakeryBusiness.Visit+BakeryBusiness.Patience);
            var book=s.Snapshot();
            book.report.stockMiss=Bread.None;
            Assert.That(BakeryBusiness.TryRestore(book,out var mid));
            Assert.That(mid.Report.empty,Is.EqualTo(1));
            s=Open();
            while(s.Day==1) s.Advance(1000);
            book=s.Snapshot();
            book.previous=new CounterReport { empty=2, tooDear=3 };
            Assert.That(BakeryBusiness.TryRestore(book,out var t));
            Assert.That(t.Yesterday.priceMiss,Is.EqualTo(Bread.None));
            Assert.That(t.Yesterday.stockMiss,Is.EqualTo(Bread.None));
            Assert.That(t.Yesterday.tooDear,Is.EqualTo(3));
        }

        [TestCase(-1,130,10)]
        [TestCase(200,130,10)]
        [TestCase(0,130,10)]
        [TestCase(1,131,10)]
        [TestCase(1,180,10)]
        [TestCase(1,130,-1)]
        [TestCase(1,130,9)]
        [TestCase(1,130,13)]
        [TestCase(1,100,10)]
        [TestCase(3,130,10)]
        public void ImpossibleExamplesAreRejectedInEitherColumn(int id,int tag,int limit)
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            var b=s.Snapshot();
            b.report.priceMiss=(Bread)id;
            b.report.refusedTag=tag;
            b.report.refusedLimit=limit;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            var bad=b.report;
            while (s.Day==1) s.Advance(1000);
            b=s.Snapshot();
            b.previous=bad;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void AnExampleNeedsACountAndAnUnlockedBread()
        {
            var s=Open();
            while (s.Day==1) s.Advance(1000);
            var b=s.Snapshot();
            b.previous.empty=0;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.previous.empty=2;
            b.previous.stockMiss=(Bread)int.MinValue;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.previous.tooDear=0;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
