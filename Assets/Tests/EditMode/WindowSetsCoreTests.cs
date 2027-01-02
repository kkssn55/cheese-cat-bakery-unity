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

        [TestCase(2, 0, 100, true, 10, 0)]
        [TestCase(2, 3, 100, true, 10, 4)]
        [TestCase(3, 40, 100, true, 10, 0)]
        [TestCase(2, 40, 80, true, 8, 0)]
        [TestCase(2, 40, 100, false, 10, 0)]
        [TestCase(2, 40, 130, true, 10, 4)]
        [TestCase(2, 999999988, 100, true, 10, 4)]
        [TestCase(2, 999999989, 100, true, 10, 0)]
        public void LiveBillPredictsTheReceiptWithoutChargingOrSpendingStock(
            int day,int cash,int percent,bool enabled,int bread,int milk)
        {
            var s=Cafe(cash,day).Store;
            if (!enabled) Assert.That(s.SetMilk(false));
            Assert.That(s.SetTag(Bread.Cheese,percent));
            Assert.That(s.CurrentBill().Payment,Is.Zero);
            s.Advance(percent>100 ? BakeryBusiness.Visit : BakeryBusiness.Arrival);
            var before=s.Snapshot();
            var bill=s.CurrentBill();
            Assert.That(bill.BreadPrice==bread && bill.Drink==milk && bill.Tips==0);
            Assert.That(bill.Cost,Is.EqualTo(milk>0 ? 3 : 0));
            Assert.That(bill.Payment,Is.EqualTo(bread+milk));
            for (int i=0;i<120;i++) Assert.That(s.CurrentBill(),Is.EqualTo(bill));
            Assert.That(s.Cash==cash && s.Materials==before.materials && s.Sales==0 &&
                s.Stock(Bread.Cheese)==1 && s.Report.cups==0 && s.Completed==0);
            Assert.That(Load(s).CurrentBill(),Is.EqualTo(bill));
            Assert.That(s.Deal>0 ? s.Haggle() : s.Serve());
            Assert.That(s.LastPrice==bill.Payment && s.Cash-cash==bill.Net &&
                s.Materials-before.materials==bill.Cost && s.Report.drinks==milk);
            Assert.That(s.CurrentBill().Payment==0 && !s.Serve() && !s.Haggle());
            Assert.That(Load(s).Cash,Is.EqualTo(cash+bill.Net));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MilkAndTheLastLetterTipBelongToThisTicketOnly(bool edit)
        {
            var book=Cafe().Store.Snapshot();
            book.dining.post=new NeighbourPost { left=1,issue=1,bread=Bread.Cheese,tip=2 };
            Assert.That(BakeryBusiness.TryRestore(book,out var s));
            Assert.That(s.SetTag(Bread.Cheese,130));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.CompareDeal(out var offer));
            Assert.That(offer.Bill,Is.EqualTo(s.CurrentBill()));
            Assert.That(offer.Bill.BreadPrice==10 && offer.Bill.Drink==4 && offer.Bill.Tips==2);
            Assert.That(offer.Payment==16 && s.Letter.left==1 && s.Report.cups==0 && s.Cash==40);
            s=Load(s);
            Assert.That(s.AcceptDeal(offer,edit) && !s.AcceptDeal(offer,!edit));
            Assert.That(s.Sales==16 && s.Letter.left==0 && s.Report.cups==1 && s.Cash==40+offer.Bill.Net);
            Assert.That(s.Price(Bread.Cheese),Is.EqualTo(edit ? 10 : 13));
            Assert.That(Load(s).Estimate(Bread.Cheese,s.PricePercent(Bread.Cheese)),
                Is.EqualTo(edit ? offer.Change : offer.Keep));
        }

        [Test]
        public void TheQuoteTracksAnUnservedOrderAndNeverPromisesAFullTill()
        {
            var s=Cafe().Store;
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.CurrentBill().Payment==14 && s.SetMilk(false));
            Assert.That(s.CurrentBill().Payment==10 && s.SetMilk(true));
            Assert.That(s.CurrentBill().Payment==14 && s.SetTag(Bread.Cheese,130));
            Assert.That(s.CurrentBill().Payment,Is.Zero);
            s.Advance(BakeryBusiness.Inspect);
            var bill=s.CurrentBill();
            Assert.That(s.CompareDeal(out var choice) && choice.Payment==bill.Payment && bill.Payment==14);
            Assert.That(s.AcceptDeal(choice,true) && s.LastPrice==bill.Payment && s.Cash==40+bill.Net);

            var full=Cafe(999999990).Store;
            full.Advance(BakeryBusiness.Arrival);
            Assert.That(full.CurrentBill().Payment==0 && !full.Serve());
            Assert.That(full.SetTag(Bread.Cheese,130));
            full.Advance(BakeryBusiness.Inspect);
            Assert.That(full.Deal==10 && full.CurrentBill().Payment==0 && !full.Haggle());
            Assert.That(!full.CanTakePayment(10) && full.CanTakePayment(9) && !full.CanTakePayment(0));
            Assert.That(!full.CompareDeal(out _) && full.InspectCounter().Action!=Suggestion.Match);
            Assert.That(full.Cash==999999990 && full.Sales==0 && full.Report.cups==0);
            var empty=Cafe(ready:false).Store;
            empty.Advance(BakeryBusiness.Visit);
            Assert.That(empty.Wanted==Bread.Cheese && empty.CurrentBill().Payment==0);
        }

        [TestCase(40, 2, 4)]
        [TestCase(999999987, 2, 0)]
        [TestCase(999999988, 1, 0)]
        [TestCase(999999989, 0, 0)]
        public void LookingAtTheFinalLetterTipDoesNotUseItUp(int wallet,int tips,int drink)
        {
            var book=Cafe(wallet).Store.Snapshot();
            book.dining.post=new NeighbourPost{left=1,issue=1,bread=Bread.Cheese,tip=2};
            Assert.That(BakeryBusiness.TryRestore(book,out var s));
            s.Advance(BakeryBusiness.Arrival);
            var bill=s.CurrentBill();
            Assert.That(bill.Payment==10+tips+drink && bill.Tips==tips && bill.Drink==drink);
            Assert.That(s.Letter.left==1 && s.Report.neighbour==0 && s.Cash==wallet);
            Assert.That(s.CurrentBill().Payment==bill.Payment && s.Letter.left==1);
            Assert.That(s.Serve() && s.Letter.left==0 && s.Report.neighbour==tips);
            Assert.That(s.Report.drinks==drink && Load(s).Cash==wallet+bill.Net);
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
