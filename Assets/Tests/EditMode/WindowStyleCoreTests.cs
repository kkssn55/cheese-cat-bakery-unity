using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class WindowStyleCoreTests
    {
        const WindowStyle Flowers=WindowStyle.FlowerShop, Tea=WindowStyle.TeaRoom, Plain=WindowStyle.Original;

        static BakeryBusiness Restore(ShopBook b)
        {
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            return s;
        }

        static BakeryBusiness Open(int wallet=2000)
        {
            var s=new BakeryBusiness();
            s.StartService();
            var b=s.Snapshot();
            b.dining.moreTables=true;
            b.day=2;
            b.cash=wallet;
            b.stock[1]=b.made[1]=2;
            b.materials=8;
            b.opening=wallet+b.materials;
            b.staff=b.floor=b.branches=2;
            return Restore(b);
        }

        [TestCase(Flowers, false, 2, 0)]
        [TestCase(Flowers, true, 0, 4)]
        [TestCase(Tea, true, 3, 4)]
        [TestCase(Tea, false, 0, 0)]
        public void ReceiptIncludesOnlyTheTipForTheActualOrder(WindowStyle style,bool milk,int tips,int drink)
        {
            var s=Open();
            Assert.That(s.Decorate(style,s.StyleCost(style)));
            if (!milk) Assert.That(s.SetMilk(false));
            s.Advance(BakeryBusiness.Arrival);
            int cash=s.Cash;
            var bill=s.CurrentBill();
            Assert.That(bill.Drink==drink && bill.Tips==tips && bill.Payment==10+drink+tips);
            Assert.That(s.Report.teas==0 && s.Report.bouquets==0 && s.Sales==0);
            Assert.That(s.Serve() && s.Cash-cash==bill.Net && s.LastPrice==bill.Payment);
            Assert.That(Restore(s.Snapshot()).Cash,Is.EqualTo(cash+bill.Net));
        }

        [Test]
        public void BothOutletsAndFourSeatsAreNeededEvenIfMoneyIsAvailable()
        {
            var b=Open().Snapshot();
            b.branches=1;
            var s=Restore(b);
            Assert.That(s.NextStyle==Plain && !s.CanDecorate && !s.Decorate(Flowers,650));
            b.branches=2;
            b.dining.moreTables=false;
            Assert.That(!Restore(b).Decorate(Tea,850));
            b.dining.tea=true;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void BuyOnceAndKeepBothSetsThroughRearrangingAndReloading()
        {
            var s=Open();
            Assert.That(s.NextStyle==Flowers && s.Decor==Plain && !s.OwnsStyle(Tea));
            Assert.That(!s.Decorate(Tea,0) && !s.Decorate(Flowers,850) && !s.Decorate((WindowStyle)9,-1));
            Assert.That(s.Decorate(Flowers,650) && !s.Decorate(Flowers,650) && !s.Decorate(Flowers,0));
            Assert.That(s.NextStyle==Tea && s.Cash==1350 && s.PerMinute==0);
            Assert.That(s.Decorate(Tea,850));
            s=Restore(s.Snapshot());
            Assert.That(s.Decor==Tea && s.NextStyle==Plain && s.OwnsStyle(Flowers));
            Assert.That(!s.Decorate(Flowers,650) && s.Decorate(Flowers,0));
            Assert.That(s.Decorate(Plain,0) && s.Decorate(Tea,0));
            Assert.That(s.Cash==500 && s.Purchases==1500 && s.OnDisplay==2 && s.PerMinute==0);
            while (s.Day==2) s.Advance(1000);
            s=Restore(s.Snapshot());
            Assert.That(s.Decor==Tea && s.Purchases==0 && s.YesterdayPurchases==1500);
        }

        [Test]
        public void AQuoteAboveTheWalletLeavesTheShopAsItWas()
        {
            var s=Open(649);
            Assert.That(!s.Decorate(Flowers,650) && !s.Decorate(Tea,850));
            Assert.That(!s.OwnsStyle(Flowers) && s.Decor==Plain && s.Cash==649 && s.Purchases==0);
        }

        [TestCase(Flowers,650,455)]
        [TestCase(Tea,850,595)]
        public void CalendarUsesTheSameThresholdAndLeavesRoomForDough(WindowStyle style,int price,int at)
        {
            Assert.That(!Open(at-1).PreviewStyle(style));
            var s=Open(at);
            Assert.That(s.PreviewStyle(style) && s.StyleReserveGap(style)==null);
            var shortfall=s.QuoteWindow(style);
            Assert.That(shortfall.Price==price && shortfall.Balance==at-price && shortfall.Missing==0);
            Assert.That(s.Cash==at && s.Decor==Plain && s.Purchases==0);

            s=Open(price);
            int piece=s.NextPiece().cost;
            Assert.That(piece,Is.GreaterThan(0));
            Assert.That(s.StyleReserveGap(style),Is.EqualTo(piece));
            Assert.That(s.QuoteWindow(style).Missing,Is.EqualTo(piece));
            Assert.That(s.Decorate(style,price) && !s.PreviewStyle(style) && s.StyleReserveGap(style)==null);
            Assert.That(s.StyleCost(Plain)==0 && s.QuoteWindow(Plain).Missing==0);

            s=Open(price+piece);
            Assert.That(s.StyleReserveGap(style)==0 && s.QuoteWindow(style).Missing==0);
            Assert.That(!s.PreviewStyle(Plain) && !s.PreviewStyle((WindowStyle)9));
        }

        [Test]
        public void AWindowQuotePricesMilkAndTipsAfterPayingForTheWindow()
        {
            var s=Open(850);
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
            var before=s.EstimateBoard(s.MenuSelection,style:Tea);
            var quote=s.QuoteWindow(Tea);
            Assert.That(before.Cups,Is.GreaterThan(0));
            Assert.That(quote.Sales.Cups==0 && quote.Sales.StyleTips==0);
            Assert.That(s.Cash==850 && s.Purchases==0 && s.Decor==Plain);
            Assert.That(s.Decorate(Tea,850));
            Assert.That(s.EstimateBoard(s.MenuSelection),Is.EqualTo(quote.Sales));
        }

        [TestCase(Flowers,false)]
        [TestCase(Tea,true)]
        public void TipsShowWhatThePaidTrayCanServeBeforeMoreManualBaking(WindowStyle style,bool milk)
        {
            var s=Open();
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
            if (!milk) Assert.That(s.SetMilk(false));
            var quote=s.QuoteWindow(style);
            var plan=quote.Sales;
            Assert.That(plan.Covered,Is.EqualTo(2));
            Assert.That(plan.CoveredStyleTips,Is.EqualTo(milk ? 3 : 4));
            Assert.That(plan.UncoveredStyleTips,Is.GreaterThan(0));
            Assert.That(s.Decorate(style,quote.Price));
            var offer=s.Estimate(Bread.Cheese,100);
            Assert.That(offer.CoveredStyleTips,Is.EqualTo(plan.CoveredStyleTips));
            Assert.That(offer.StyleTips,Is.EqualTo(plan.StyleTips));
            Assert.That(Restore(s.Snapshot()).QuoteWindow(style).Sales,Is.EqualTo(plan));
            Assert.That(s.OnDisplay==2 && s.Materials==8 && s.Report.StyleTips==0);
        }

        [Test]
        public void ClosingQuoteDeductsWagesOnACopyAndMatchesTheRealNextMorning()
        {
            var s=Open(864);
            while (!s.PreviewTomorrow && s.Day==2) s.Advance(100);
            Assert.That(s.PreviewTomorrow && s.Cash>=850);
            int cash=s.Cash;
            var plan=s.QuoteWindow(Tea);
            Assert.That(s.Day==2 && s.Decor==Plain && s.Purchases==0 && s.Cash==cash);
            Assert.That(plan.Tomorrow && s.StyleReserveGap(Tea)==null && plan.Balance==cash-850);
            Assert.That(s.Decorate(Tea,850));
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==3 && plan.Wages==s.YesterdayWages && plan.Available==s.Cash);
            Assert.That(plan.Sales,Is.EqualTo(s.EstimateBoard(s.MenuSelection)));
            Assert.That(plan.Missing,Is.EqualTo(System.Math.Max(0,s.NextPiece().cost-s.Cash)));
        }

        [TestCase(Flowers,false,2)]
        [TestCase(Flowers,true,0)]
        [TestCase(Tea,false,0)]
        [TestCase(Tea,true,3)]
        public void OneTicketOneTipInBothTheQuoteAndTheRegister(WindowStyle style,bool milk,int expected)
        {
            var s=Open();
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
            if (!milk) Assert.That(s.SetMilk(false));
            var before=s.EstimateBoard(s.MenuSelection);
            var preview=s.EstimateBoard(s.MenuSelection,style:style);
            int estimate=style==Flowers ? 2*(before.Buyers-before.Cups) : 3*before.Cups;
            Assert.That(preview.StyleTips==estimate && before.Receipts+estimate==preview.Receipts);
            Assert.That(s.Report.StyleTips==0 && s.Decor==Plain && s.Decorate(style,s.StyleCost(style)));
            Assert.That(s.Estimate(Bread.Cheese,100).StyleTips==estimate);
            int wallet=s.Cash;
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.Serve() && !s.Serve());
            var after=s.EstimateBoard(s.MenuSelection);
            Assert.That(s.LastPrice==10+(milk ? 4 : 0)+expected && s.Sales==s.LastPrice);
            Assert.That(s.Report.StyleTips==expected && s.Report.AllTips==expected);
            Assert.That(preview.Receipts==after.Receipts+s.LastPrice && preview.StyleTips==after.StyleTips+expected);
            Assert.That(s.Cash==wallet+s.LastPrice-(milk ? s.MilkCost : 0) && s.Decorate(Plain,0));
            Assert.That(Restore(s.Snapshot()).Report.StyleTips==expected);
            while (s.Day==2) s.Advance(1000);
            s=Restore(s.Snapshot());
            Assert.That(s.Yesterday.StyleTips==expected && s.Report.StyleTips==0);
        }

        [TestCase(Flowers,12)]
        [TestCase(Tea,17)]
        public void ReturnIncludesTheTipExactlyOnceAndTheReceiptIsNotRedeemable(WindowStyle style,int gross)
        {
            var s=Open();
            s.Decorate(style,s.StyleCost(style));
            if (style==Flowers) s.SetMilk(false);
            var run=new ShopRun(s);
            run.Automate(true);
            run.Checkpoint(1700000000);
            int wallet=s.Cash;
            Assert.That(run.ResumeShop(1700000060));
            var slip=s.ReturnSlip;
            Assert.That(slip.revenue==gross && slip.sold==1 && slip.styleTips==(style==Flowers ? 2 : 3));
            Assert.That(slip.Net==s.Cash-wallet && s.Mission.Progress==0);
            Assert.That(s.Decorate(Plain,0));
            s=Restore(s.Snapshot());
            Assert.That(!new ShopRun(s).ResumeShop(1700000060) && s.Cash==wallet+slip.Net);
            var b=s.Snapshot();
            b.returnSlip.styleTips++;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void NeitherAnUnownedThemeNorAnImpossibleTipSurvivesAReload()
        {
            var s=Open();
            var b=s.Snapshot();
            b.dining.style=Tea;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.dining.style=(WindowStyle)99;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            s.Decorate(Tea,850);
            s.Advance(BakeryBusiness.Visit);
            b=Restore(s.Snapshot()).Snapshot();
            b.report.teas=2;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.report.bouquets=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.report.teas=-1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.returnSlip.styleTips=3;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void AFullWalletDeclinesTheTipButKeepsTheSale()
        {
            var b=Open(999999988).Snapshot();
            b.dining.tea=true;
            b.dining.style=Tea;
            var s=Restore(b);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Report.cups==1 && s.Report.StyleTips==0 && s.Cash==999999999);
            Restore(s.Snapshot());
        }
    }
}
