using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class VisitBookCoreTests
    {
        const long Monday=1798383600; // 2026-12-28, 00:00 in Korea
        const int Day=86400;

        [Test]
        public void AWeeklyRewardDoesNotFillAnyDailyStep()
        {
            var v=new VisitBook { festival=VisitBook.FestivalOrders, stamps=1, displayed=VisitBook.Trays-1,
                sold=VisitBook.Orders-1, revenue=VisitBook.Earnings-1 };
            Assert.That(v.GoalsMet==0 && !v.Complete && v.Reward==VisitBook.FestivalGold);
            v.festivalPaid=true;
            v.revenue++;
            Assert.That(v.GoalsMet==1 && !v.Complete && v.Reward==0);
            v.sold++;
            Assert.That(v.GoalsMet==2 && !v.Complete && v.Reward==0);
            v.displayed++;
            Assert.That(v.GoalsMet==3 && v.Complete && v.Reward==7);
            v.collected=true;
            Assert.That(v.GoalsMet==3 && v.Reward==0);
        }

        [Test]
        public void DailyProgressCountsOnlyCompletedStepsInAnyOrder()
        {
            for (int mask=0;mask<8;mask++)
            {
                var v=new VisitBook {
                    sold=(mask&1)==0 ? 1 : VisitBook.Orders,
                    displayed=(mask&2)==0 ? 0 : VisitBook.Trays,
                    revenue=(mask&4)==0 ? 1 : VisitBook.Earnings
                };
                Assert.That(v.GoalsMet,Is.EqualTo((mask&1)+((mask>>1)&1)+(mask>>2)));
                Assert.That(v.Complete,Is.EqualTo(mask==7));
            }
        }

        static BakeryBusiness Shop(long utc=Monday)
        {
            var s=new BakeryBusiness();
            s.StartService();
            if (utc!=0) Assert.That(s.VisitDay(utc));
            return s;
        }

        static BakeryBusiness Reload(BakeryBusiness s)
        {
            var b=s.Snapshot();
            Assert.That(BakeryBusiness.TryRestore(b,out var copy),Is.True);
            Assert.That(copy.Visits,Is.EqualTo(s.Visits));
            Assert.That(copy.Cash,Is.EqualTo(s.Cash));
            return copy;
        }

        static void Play(BakeryBusiness s,int seconds)
        {
            var run=new ShopRun(s);
            run.Automate(true);
            for (int i=0;i<20*seconds;i++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
        }

        [Test]
        public void OldBooksAndTheClosedLoopNeverAcquireACalendarImplicitly()
        {
            Assert.That(!new BakeryBusiness().VisitDay(Monday));
            var s=Shop(0);
            Play(s,120);
            Assert.That(!s.Meet(Familiar.Calico) && s.Day>1);
            Assert.That(Reload(s).Visits,Is.EqualTo(default(VisitBook)));
            Assert.That(s.VisitDay(Monday));
            Assert.That(s.Visits.sold==0 && s.Visits.stamps==0 && !s.CanCollectVisit);
        }

        [Test]
        public void ATradingDayDoesNotResetTheWeekAndOneTickCannotReclaimGold()
        {
            var s=Shop();
            Play(s,300);
            Assert.That(s.Day>2 && s.Visits.Complete && s.Visits.FairComplete);
            Assert.That(s.Visits.stamps==1 && s.Visits.Reward==12);
            var v=s.Visits;
            int cash=s.Cash;
            int sales=s.Sales;
            Assert.That(!s.CollectVisit(v.date-1,12) && !s.CollectVisit(v.date,7));
            Assert.That(s.CollectVisit(v.date,12) && s.Cash==cash+12 && s.Sales==sales);
            Assert.That(s.VisitGold==12 && !s.CollectVisit(v.date,12));
            s=Reload(s);
            Play(s,300);
            s=Reload(s);
            Assert.That(s.VisitGold==0 && !s.CollectVisit(v.date,12) && s.Visits.stamps==1);
            Assert.That(s.VisitDay(Monday+Day));
            Assert.That(s.Visits.sold==0 && s.Visits.festivalPaid && s.Visits.festival==4);
            Play(s,300);
            Assert.That(s.Visits.stamps==2 && s.Visits.Reward==7);
            Assert.That(s.CollectVisit(s.Visits.date,7) && Reload(s).VisitGold==7);
        }

        [Test]
        public void WeeklySalesCanBeClaimedFirstWithoutSpendingTheDayPrize()
        {
            var s=Shop();
            var book=s.Snapshot();
            book.visits.stamps=1;
            book.visits.festival=4;
            Assert.That(BakeryBusiness.TryRestore(book,out s));
            Assert.That(s.CollectVisit(s.Visits.date,5));
            Assert.That(s.Visits.festivalPaid && !s.Visits.collected);
            Play(s,300);
            Assert.That(Reload(s).Visits.Reward==7);
        }

        [Test]
        public void LateSundayAdvanceAndClockCorrectionsCannotDuplicateAFair()
        {
            var s=Shop(Monday-1);
            Play(s,300);
            var v=s.Visits;
            Assert.That(v.DaysLeft==1 && v.FairComplete && v.Complete);
            Assert.That(s.VisitDay(Monday));
            Assert.That(s.Visits.DaysLeft==7 && s.Visits.Request!=v.Request &&
                !s.Visits.FairComplete && s.Visits.sold==0 && s.Visits.revenue==0);
            Assert.That(!s.CollectVisit(v.date,v.Reward));
            Assert.That(!s.VisitDay(Monday-1) && !s.VisitDay(Monday+Day-1));
            Assert.That(!s.VisitDay(long.MaxValue) && !s.VisitDay(0));
            new ShopRun(s).Checkpoint(Monday+5*Day);
            Assert.That(!s.VisitDay(Monday+4*Day) && s.VisitDay(Monday+5*Day));
            Assert.That(!s.VisitDay(Monday+5*Day) && Reload(s).Visits.stamps==1);
        }

        [Test]
        public void OfflineReceiptsAndEmptyVisitsNeverStampOrCountAsLiveSales()
        {
            var s=Shop();
            var run=new ShopRun(s);
            run.Automate(true);
            run.Checkpoint(Monday);
            Assert.That(run.ResumeShop(Monday+3*Day) && s.ReturnSlip.sold>0);
            Assert.That(s.Visits.revenue==0 && s.Visits.displayed==0 && s.Visits.stamps==0);
            int cash=s.Cash;
            for (int i=3;i<30;i++)
                Assert.That(s.VisitDay(Monday+i*Day) && !s.CanCollectVisit);
            Assert.That(!run.ResumeShop(Monday+3*Day) && s.Cash==cash && Reload(s).Visits.stamps==0);
        }

        [Test]
        public void SkippedDatesKeepStampsAndDaySevenPaysDoubleThenCycles()
        {
            var s=Shop();
            for (int i=1;i<=8;i++)
            {
                if (i>1) Assert.That(s.VisitDay(Monday+3*Day*(i-1)));
                Assert.That(s.Visits.Prize,Is.EqualTo(i==7 ? 14 : 7),"Prize shown before the first sale");
                Play(s,240);
                var v=s.Visits;
                Assert.That(v.Complete && v.stamps==(i-1)%7+1 && v.Prize==(i==7 ? 14 : 7));
                Assert.That(s.CollectVisit(v.date,v.Reward));
                s=Reload(s);
                Assert.That(!s.CollectVisit(v.date,v.Reward));
            }
        }

        [Test]
        public void OnlyFirstMeetingsAreNewAndStaffMustBeOnThePayroll()
        {
            var s=Shop();
            Assert.That(!s.Meet(Familiar.Cookie) && !s.Meet((Familiar)(-1)));
            Assert.That(!s.Recognise((Familiar)40) && !s.Recognise(Familiar.Pepper));
            for (int i=0;i<4;i++) Assert.That(s.Meet((Familiar)i));
            s=Reload(s);
            Assert.That(s.VisitDay(Monday+55*Day) && s.AlbumSize==4);
            Assert.That(!s.Meet(Familiar.Spectacles) && s.Recognise(Familiar.Spectacles));
        }

        [TestCase(0,Bread.Croissant)]
        [TestCase(7,Bread.Cheese)]
        public void MarketComparesTheWeeklyLoafAndTheWholeCounter(int later,Bread bread)
        {
            var s=Shop(Monday+later*Day);
            new ShopRun(s).Automate(true);
            var current=s.EstimateBoard(s.MenuSelection);
            int mask=1<<(int)bread;
            var visits=s.Visits;
            Assert.That(s.CompareFair(out var q));
            Assert.That(q.Bread==bread && q.Date==visits.date && q.Need==4 && q.Current==0 &&
                q.Now.Equals(current) && q.Alternative==mask && q.Other.Requests==s.Guests &&
                q.OtherBread.Requests==s.Guests && q.Other.Covered==q.OtherBread.Covered &&
                q.NowBread.Requests<q.OtherBread.Requests);
            Assert.That(s.MenuSelection==0 && !s.RecentChange.Active && s.Visits.Equals(visits));
            s=Reload(s);
            Assert.That(s.PostFair(q) && !s.PostFair(q));
            Assert.That(s.MenuSelection==mask && s.EstimateBoard(mask).Equals(q.Other) &&
                s.Estimate(bread,s.PricePercent(bread)).Equals(q.OtherBread) && s.Cash==40 &&
                s.Sales==0 && !s.CanCollectVisit && s.Visits.Equals(visits));
            Assert.That(s.RecentChange.kind==ChangeKind.Menu && s.RecentChange.guests==0);
            Assert.That(s.CompareFair(out var next) && next.Alternative==0);
            s=Reload(s);
            Assert.That(s.RevertChange(s.RecentChange) && s.MenuSelection==0);
        }

        [Test]
        public void TheCustomerInFrontKeepsTheOriginalOrderDuringFairPreparation()
        {
            var s=Shop();
            new ShopRun(s).Automate(true);
            Assert.That(s.PostMenu(2) && s.SetGoal(Bread.Croissant,0));
            Assert.That(s.CompareFair(out var early));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Wanted==Bread.Cheese && !s.PostFair(early));
            Assert.That(s.CompareFair(out var q));
            Assert.That(q.NowBread.Requests==0 && q.OtherBread.Requests==s.Guests-1 &&
                q.OtherBread.Buyers>0 && q.OtherBread.Covered==0);
            Assert.That(s.PostFair(q) && s.Wanted==Bread.Cheese && s.Goal(Bread.Croissant)==0 &&
                s.RecentChange.skipTicket && s.VisitTime==BakeryBusiness.Visit);
            Assert.That(Reload(s).Wanted==Bread.Cheese);
        }

        [Test]
        public void EditingPriceQuantityOrCalendarCannotConfirmAnOldFair()
        {
            var s=Shop();
            new ShopRun(s).Automate(true);
            Assert.That(s.CompareFair(out var q));
            Assert.That(s.SetGoal(q.Bread,0) && !s.PostFair(q));
            Assert.That(s.CompareFair(out var recost));
            Assert.That(s.SetTag(q.Bread,160) && !s.PostFair(recost));
            Assert.That(s.CompareFair(out var high));
            Assert.That(high.OtherBread.Buyers==0 && s.VisitDay(Monday+Day) && !s.PostFair(high));
            Assert.That(s.CompareFair(out var sunday));
            Assert.That(s.VisitDay(Monday+7*Day) && !s.PostFair(sunday) && s.MenuSelection==0);
            Assert.That(Reload(s).Visits.Request!=sunday.Bread && s.Cash==40 && s.Visits.Reward==0);
        }

        // Keep the comparison on identical remaining guests. A week can
        // outlast this service and its prize is never a till transaction.
        [TestCase(1, 0, 100, 0, 18, 3, MenuChoice.Change)]
        [TestCase(1, 0, 80, 4, -2, 0, MenuChoice.Keep)]
        [TestCase(12, 0, 120, 0, -7, 2, MenuChoice.Neither)]
        [TestCase(12, 0, 130, 0, -25, 1, MenuChoice.Neither)]
        [TestCase(12, 0, 130, 4, 11, -1, MenuChoice.Neither)]
        [TestCase(1, 7, 80, 2, 5, -1, MenuChoice.Neither)]
        public void CompareWeeklyProgressAndMarginBeforeHighlightingAnAction(
            int day,int later,int tag,int menu,int margin,int progress,MenuChoice choice)
        {
            var b=Shop(Monday+later*Day).Snapshot();
            b.day=day;
            if (day>1)
            {
                b.dining.moreTables=true;
                b.regulars=2;
                b.opening=b.cash=180;
            }
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            var loaf=s.Visits.Request;
            Assert.That(s.PostMenu(menu) && s.SetGoal(loaf,1) && s.SetTag(loaf,tag));
            new ShopRun(s).Automate(true);
            var start=s.Snapshot();
            Assert.That(s.CompareFair(out var q));
            Assert.That(q.MarginChange,Is.EqualTo(margin));
            Assert.That(q.ProgressChange,Is.EqualTo(progress));
            Assert.That(q.Advantage,Is.EqualTo(choice));
            Assert.That(q.RemainingNow,Is.InRange(0,4));
            Assert.That(q.RemainingOther,Is.InRange(0,4));
            Assert.That(s.MenuSelection==menu && s.Cash==start.cash && s.Sales==0 && !s.CanCollectVisit);
            var copy=Reload(s);
            Assert.That(copy.CompareFair(out var again) && again.Equals(q));
            Assert.That(copy.PostFair(q) && !copy.PostFair(q) && copy.VisitGold==0);
        }

        [Test]
        public void FairWithNoAutomaticSupplyDoesNotNudgeThePlayerToSwitch()
        {
            var s=Shop();
            Assert.That(s.CompareFair(out var manual) && manual.Advantage==MenuChoice.Neither);
            new ShopRun(s).Automate(true);
            Assert.That(s.SetGoal(s.Visits.Request,0));
            Assert.That(s.CompareFair(out var none) && none.Advantage==MenuChoice.Neither);
            Assert.That(s.SetGoal(s.Visits.Request,1) && !s.PostFair(none));
            Assert.That(s.CompareFair(out var again) && again.Advantage==MenuChoice.Change);
        }

        [Test]
        public void MissingCashOrRoomIsVisibleBeforeSwitchingEvenWhenCustomersWouldPay()
        {
            var b=Shop().Snapshot();
            b.automatic=true;
            b.opening=b.cash=5;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.CompareFair(out var cash) && cash.OtherBread.Covered==4 &&
                cash.Supply.Batch==0 && cash.Supply.Missing>0 && cash.Supply.CashAfter==5 &&
                cash.Cost==7 && cash.Supply.FreeSpace==6 && cash.SupplyBlocked && cash.Advantage==MenuChoice.Neither);
            // A different purse or occupied shelf invalidates the displayed next batch.
            b.opening=b.cash=40;
            Assert.That(BakeryBusiness.TryRestore(b,out s) && !s.PostFair(cash));
            Assert.That(s.CompareFair(out var free) && free.Supply.Batch>0);
            b.stock[1]=b.made[1]=6;
            b.materials=6*s.Cost(ShopMenu.Get(Bread.Cheese));
            b.cash-=b.materials;
            Assert.That(BakeryBusiness.TryRestore(b,out s) && !s.PostFair(free));
            Assert.That(s.CompareFair(out var full) && full.Supply.FreeSpace==0 &&
                full.Supply.SpaceAtTargets<0 && full.Supply.Batch==0 && full.OtherBread.Buyers==4 &&
                full.SupplyBlocked && full.Advantage==MenuChoice.Neither);
            Assert.That(s.Cash==10 && s.MenuSelection==0 && s.Stock(Bread.Cheese)==6);
        }

        [Test]
        public void RemovingAMenuDoesNotFreeASlotPromisedToTheCustomerAtTheCounter()
        {
            var s=Shop();
            new ShopRun(s).Automate(true);
            Assert.That(s.SetGoal(Bread.Cheese,4) && s.SetGoal(Bread.Croissant,5));
            Assert.That(s.CompareFair(out var early) && early.Supply.SpaceAtTargets==1);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.CompareFair(out var late) && late.Supply.SpaceAtTargets==-3);
            Assert.That(s.PostFair(late) && s.Wanted==Bread.Cheese &&
                s.InspectShelf().Remaining==late.Supply.SpaceAtTargets);
        }

        [Test]
        public void NewMenuDoesNotRepriceOrDiscardDoughOrEnableAutomaticBaking()
        {
            var s=Shop();
            var run=new ShopRun(s);
            Assert.That(run.Prepare(Bread.Cheese) && run.Queue(WorkPlace.Board));
            for (int i=0;i<400 && s.Step==BakeStep.Empty;i++) run.Tick(.05f);
            Assert.That(s.Step==BakeStep.Kneading && s.Batch.Id==Bread.Cheese);
            var b=s.Snapshot();
            Assert.That(s.CompareFair(out var q) && q.OtherBread.Covered==0 && !q.Automatic);
            Assert.That(s.PostFair(q) && !s.Automatic && s.Batch.Id==Bread.Cheese && s.Cash==b.cash &&
                s.Materials==b.materials && s.Count==b.count && s.Goal(Bread.Cheese)==3);
            Assert.That(Reload(s).Step==s.Step);
        }

        [Test]
        public void WeeklyPlanAtTheLastExitCountsOnlyNextDayAndPaysAfterFourRealSales()
        {
            var s=Shop();
            for (int i=0;i<36*s.Guests && s.Completed<s.Guests;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow);
            new ShopRun(s).Automate(true);
            Assert.That(s.CompareFair(out var q));
            Assert.That(q.Tomorrow && q.Day==1 && q.OtherBread.Buyers>=4 && s.Day==1);
            Assert.That(s.PostFair(q) && s.PreviewTomorrow && s.Visits.Reward==0);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==2 && s.EstimateBoard(s.MenuSelection).Equals(q.Other));
            var game=new ShopRun(s);
            for (int i=0;i<5000 && !s.Visits.FairComplete;i++)
            {
                Assert.That(!s.CanCollectVisit);
                s.Advance(50);
                game.Tick(.05f);
            }
            Assert.That(s.Visits.festival==4 && !s.CompareFair(out _) && !s.PostFair(q));
            int cash=s.Cash;
            Assert.That(s.CollectVisit(q.Date,5) && !Reload(s).CollectVisit(q.Date,5) && s.Cash==cash+5);
        }

        [Test]
        public void RejectUnbalancedClaimsAndImpossibleAlbumOrCalendarStates()
        {
            var s=Shop();
            var b=s.Snapshot();
            b.visitGold=7;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.visitGold=0;
            b.visits.stamps=8;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.visits.stamps=1;
            b.visits.faces=16;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.visits.faces=0;
            b.visits.collected=true;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.visits.collected=false;
            b.visits.date=int.MaxValue;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
