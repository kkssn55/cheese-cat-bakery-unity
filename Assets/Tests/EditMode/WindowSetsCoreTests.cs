using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class WindowSetsCoreTests
    {
        static ShopRun Cafe(int cash=40,int day=2,bool ready=true)
        {
            var s=new BakeryBusiness();
            s.StartService();
            var b=s.Snapshot();
            b.dining.moreTables=true;
            b.day=day;
            b.cash=cash;
            if (ready)
            {
                b.stock[1]=b.made[1]=1;
                b.materials=day>1 && (day-2)%3<2 ? 4 : 5;
            }
            b.opening=b.cash+b.materials;
            Assert.That(BakeryBusiness.TryRestore(b,out s));
            return new ShopRun(s);
        }

        static BakeryBusiness Load(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var copy));
            Assert.That(copy.OfferMilk==s.OfferMilk && copy.Profit==s.Profit && copy.Report.Equals(s.Report));
            Assert.That(copy.Cups(Bread.Cheese),Is.EqualTo(s.Cups(Bread.Cheese)));
            return copy;
        }

        [Test]
        public void SeatingDoesNotChangeTodaysTicketAndCannotSendABillWithoutASale()
        {
            var s=new BakeryBusiness();
            s.StartService();
            Assert.That(!s.SetMilk(true) && !s.OfferMilk);
            Assert.That(s.Improve(FitOut.Tables));
            Assert.That(s.OfferMilk && s.EstimateBoard(0).Cups==0);
            int wallet=s.Cash;
            while (s.Day==1) s.Advance(1000);
            Assert.That(s.EstimateBoard(0).Cups>0 && s.Report.cups==0 && s.Materials==0 && s.Cash==wallet);
            Assert.That(Load(s).Yesterday.drinks==0);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MilkIsOneReceiptOneCostAndOneLoafEvenIfTappedAgain(bool byHand)
        {
            var s=Cafe().Store;
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.WindowOrder(Bread.Cheese,10)==4 && s.MilkCost==3);
            if (byHand) Assert.That(s.Serve());
            else s.Advance(BakeryBusiness.Visit-BakeryBusiness.Arrival);
            Assert.That(!s.Serve() && !s.Haggle() && !s.Offer(Bread.Cheese));
            Assert.That(s.Cash==51 && s.Sales==14 && s.UnitsSold==1 && s.OnDisplay==0 && s.Materials==7);
            Assert.That(s.Report.cups==1 && s.Report.drinks==4 && s.PerMinute==11);
            Assert.That(s.LastPrice==14 && s.Revenue(Bread.Cheese)==14 && s.Spent(Bread.Cheese)==7);
            Assert.That(s.Mission.Progress,Is.EqualTo(1));
            s=Load(s);
            Assert.That(s.SetMilk(false) && !s.SetMilk(false) && !Load(s).OfferMilk && s.Cash==51);
            while (s.Day==2) s.Advance(1000);
            Assert.That(s.YesterdayProfit==7 && s.Yesterday.drinks==4 && s.Report.cups==0 && s.Materials==0);
            Assert.That(Load(s).Cups(Bread.Cheese)==0);
        }

        [TestCase(2, 2, 100, true)]    // Can't buy milk in advance
        [TestCase(3, 40, 100, true)]   // Take-away
        [TestCase(2, 40, 80, true)]    // A discounted order
        [TestCase(2, 40, 100, false)]  // Opted out
        [TestCase(2, 999999989, 100, true)] // No room for a net gain of eleven
        public void APlainOrderStillWorks(int day,int cash,int percent,bool enabled)
        {
            var s=Cafe(cash,day).Store;
            if (!enabled) Assert.That(s.SetMilk(false));
            Assert.That(s.SetTag(Bread.Cheese,percent));
            int cost=s.Materials;
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Served==1 && s.Cash==cash+s.Price(Bread.Cheese) && s.Materials==cost);
            Assert.That(s.Report.drinks==0 && Load(s).Report.cups==0);
        }

        [Test]
        public void TheForecastAndTheCounterUseTheSameGuestAndCost()
        {
            var s=Cafe().Store;
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
            var plain=s.EstimateBoard(s.MenuSelection,false);
            var set=s.EstimateBoard(s.MenuSelection);
            Assert.That(set.Cups>0 && set.Cups==s.Estimate(Bread.Cheese,100).Cups);
            Assert.That(set.Margin==plain.Margin+set.Cups*(4-s.MilkCost));
            Assert.That(set.Receipts==plain.Receipts+set.Cups*4 && set.Buyers==plain.Buyers);
            s.Advance(BakeryBusiness.Visit);
            var rest=s.EstimateBoard(s.MenuSelection);
            Assert.That(set.Receipts==rest.Receipts+s.Sales && set.Cups==rest.Cups+1);
        }

        [Test]
        public void AReturnWithOnlyPrepaidStockIncludesMilkAndNeverRepeatsIt()
        {
            var run=Cafe();
            run.Automate(true);
            var s=run.Store;
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700000060));
            var slip=s.ReturnSlip;
            Assert.That(slip.cups==1 && slip.costs==3 && slip.revenue==14 && slip.displayed==0 && slip.sold==1);
            Assert.That(slip.Net==11 && s.Cash==51 && s.Mission.Progress==0);
            Assert.That(!new ShopRun(Load(s)).ResumeShop(1700000060));
            Assert.That(!run.ResumeShop(1700000059) && s.Cash==51);
        }

        [Test]
        public void AManualBowlNeverSpendsMilkMoneyWhileAway()
        {
            var run=Cafe();
            run.Automate(true);
            run.HoldBowl();
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700000060));
            var slip=run.Store.ReturnSlip;
            Assert.That(slip.mode==ShopAbsence.ManualWork && slip.sold==1 && slip.revenue==10);
            Assert.That(slip.costs==0 && slip.cups==0 && Load(run.Store).Cash==50);
        }

        [Test]
        public void BadCountsAndAnUnfundedDrinkCannotBeRestored()
        {
            var s=Cafe().Store;
            s.Advance(BakeryBusiness.Visit);
            var b=s.Snapshot();
            b.cups[1]=2;
            Assert.That(!BakeryBusiness.TryRestore(b,out _) && s.Cups(Bread.Cheese)==1);
            b=s.Snapshot();
            b.report.drinks++;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.materials-=3;
            b.cash+=3;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.cups=new int[1];
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
