using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public class AwayTradeCoreTests
    {
        static BakeryBusiness Ready(bool bake=true,int n=12)
        {
            var b=new ShopBook {floor=1,staff=1};
            b.ledger.team[0].fatigue=80*BakeryBusiness.WorkPerPoint;
            var s=Resume(b);
            Assert.That(s.Assign(0,bake ? Duty.Baking : Duty.Rest));
            Assert.That(s.Buy(Packs(Bread.Loaf,n)) && s.Open() && s.Stamp(10000,true));
            return s;
        }

        [TestCase(1799,0,5)]
        [TestCase(1800,1,6)]
        [TestCase(3599,1,11)]
        [TestCase(3600,2,12)]
        [TestCase(14400,8,48)]
        [TestCase(8640000,8,48)]
        public void ElapsedCapAndNoClockReplay(int gap,int count,int recovery)
        {
            var s=Ready();
            int cash=s.Cash;
            Assert.That(s.ReturnAt(10000+gap));
            Assert.That(s.Elapsed==0 && s.AwaySold==count && s.AwayIncome==44*count && s.Serving);
            Assert.That(s.Packs(Bread.Loaf)==12-count && s.Materials==count*25 && s.Cash==cash+count*44);
            Assert.That(s.Fatigue(0)==80-recovery && s.ReturnNote.Pending==(gap>=1800));
            if (count>0)
                Assert.That(s.ReturnNote.baked==count && s.ReturnNote.recovery==recovery &&
                    s.ReturnNote.ingredients==count*25 && s.ReturnNote.capped==(gap>14400));
            s=Resume(s.Snapshot());
            Assert.That(!s.Stamp(9999,true) && !s.ReturnAt(9000) && !s.ReturnAt(10000+gap));
            Assert.That(s.AwaySold==count && s.Materials==count*25);
            s.DismissReturn();
            Assert.That(!Resume(s.Snapshot()).ReturnNote.Pending);
        }

        [Test]
        public void AReturnRetargetsTheBatchToTheRemainingPortions()
        {
            var s=Ready(n:3);
            Assert.That(s.Portions==3 && s.ReturnAt(13600));
            Assert.That(s.ReturnNote.baked==2 && s.Packs(Bread.Loaf)==1 && s.Portions==1);
            s=Resume(s.Snapshot());
            s.DismissReturn();
            var run=new ShopRun(s);
            Assert.That(run.PrepareBatch(),"Primary action must work with the single remaining portion");
        }

        [Test]
        public void OfflineNeverAdvancesLiveOvenOrSpendsTheLastPaidKitTwice()
        {
            var s=Ready(n:2);
            Assert.That(s.Add(Ingredient.Flour) && s.SetPortions(1) && s.Knead());
            s.Advance(1500);
            Assert.That(s.UseOven());
            Assert.That(s.ReturnAt(24400) && s.AwaySold==0 && s.Packs(Bread.Loaf)==1 && s.Remaining==6000);
            s.DismissReturn();
            s.Advance(6000);
            Assert.That(s.UseOven() && s.Display() && s.Stamp(24500,true));
            Assert.That(s.ReturnAt(38900) && s.AwaySold==2 && s.ReturnNote.baked==1);
            Assert.That(s.Materials==50 && s.PantryValue==0 && s.Stock(Bread.Loaf)==0);
            s=Resume(s.Snapshot());
            s.DismissReturn();
            s.Advance(s.TimeLeft);
            Assert.That(s.Sales==88 && s.Served==0 && s.Profit==8 && s.TodaySnacks==0);
            Assert.That(s.Tomorrow() && s.AwaySold==0 && s.LifetimeSales==2);
        }

        [Test]
        public void PendingReceiptAndEightSalesCannotBeFarmedByCyclingTheApp()
        {
            var s=Ready();
            Assert.That(s.ReturnAt(17200) && s.ReturnNote.sold==4);
            Assert.That(s.Stamp(17200,true) && !s.ReturnAt(24400) && s.AwaySold==4);
            s.DismissReturn();
            Assert.That(s.Stamp(24400,true) && s.ReturnAt(38800) && s.AwaySold==8 && s.ReturnNote.sold==4);
            Assert.That(s.ReturnNote.capped && s.Packs(Bread.Loaf)==4);
            s=Resume(s.Snapshot());
            s.DismissReturn();
            Assert.That(s.Stamp(38800,true) && s.ReturnAt(53200) && s.AwaySold==8 && s.ReturnNote.sold==0);
        }

        [Test]
        public void DisableOrFreezeTradeAndNeverSellDuringPreparationOrAfterClosing()
        {
            var s=Ready();
            s.ToggleConsignment();
            Assert.That(s.ReturnAt(11800) && s.AwaySold==0 && s.Fatigue(0)==74);
            s.DismissReturn();
            s.ToggleConsignment();
            Assert.That(s.Stamp(11800,false) && s.ReturnAt(13600) && s.AwaySold==0 && s.Fatigue(0)==68);
            s.DismissReturn();
            s.Advance(150000);
            int profit=s.Profit, cash=s.Cash;
            Assert.That(s.Stamp(13600,true) && s.ReturnAt(28000) && s.Cash==cash && s.Profit==profit);
            Assert.That(s.Tomorrow() && s.Stamp(28000,true));
            s.ReturnAt(42400);
            Assert.That(s.Hours==ShopHours.Preparing && s.Sales==0 && s.Cash==cash && s.AwaySold==0);
        }

        [Test]
        public void NoOfflineBakingWithoutAStaffBaker()
        {
            var s=Ready(false);
            Assert.That(s.ReturnAt(11800) && s.AwaySold==0 && s.Packs(Bread.Loaf)==12);
            var bad=s.Snapshot();
            bad.ledger.away[1]++;
            Assert.That(!BakeryBusiness.TryRestore(bad,out _));
            Assert.That(!s.Stamp(long.MaxValue,true) && !s.ReturnAt(long.MaxValue));
        }
    }
}
