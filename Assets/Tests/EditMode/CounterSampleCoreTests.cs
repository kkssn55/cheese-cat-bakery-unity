using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class CounterSampleCoreTests
    {
        const int Cheese=1<<(int)Bread.Cheese, Roll=1<<(int)Bread.Croissant;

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
