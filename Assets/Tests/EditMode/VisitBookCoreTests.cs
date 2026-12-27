using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class VisitBookCoreTests
    {
        const long Monday=1798383600; // 2026-12-28, 00:00 in Korea
        const int Day=86400;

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
