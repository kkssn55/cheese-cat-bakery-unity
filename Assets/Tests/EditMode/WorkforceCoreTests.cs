using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public class WorkforceCoreTests
    {
        [Test]
        public void RestHasNoWageAndWorkloadSlowsRealMixingAndRecovers()
        {
            var s=Resume(new ShopBook {floor=1,staff=1});
            Assert.That(s.Role(0)==Duty.Register && s.Assign(0,Duty.Baking));
            Assert.That(!s.Assign(1,Duty.Serving) && !s.Assign(0,(Duty)99));
            Assert.That(s.Buy(Packs(Bread.Loaf,2)) && s.Open());
            Assert.That(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Knead());
            Assert.That(s.Remaining==1000 && s.Fatigue(0)==5 && s.Worker(0).tasks==1);
            s.Advance(1000);
            Assert.That(s.UseOven());
            s.Advance(23000);
            Assert.That(s.Fatigue(0)==11 && s.WageBill==4 && s.Wages==4);
            Assert.That(s.Assign(0,Duty.Rest));
            s.Advance(6000);
            Assert.That(s.Fatigue(0)==0 && s.WageBill==4 && s.Worker(0).breaks==6000);
            s.Advance(120000);
            Assert.That(s.Sales==0 && s.Materials==25 && s.Profit==-29 && s.Cash==446);
            Assert.That(!s.Advance(1) && !s.Assign(0,Duty.Pantry));
            Assert.That(Resume(s.Snapshot()).Wages==4 && s.Tomorrow() && s.Wages==0 && s.Cash==446);
        }

        [TestCase(49,100,1000)]
        [TestCase(50,80,1100)]
        [TestCase(79,80,1100)]
        [TestCase(80,60,1200)]
        public void EfficiencyBoundaryChangesRealDelayAndJobSwapsAreAtomic(int fatigue,int efficiency,int mixing)
        {
            var b=new ShopBook {floor=2,staff=2};
            b.ledger.team[0].fatigue=fatigue*BakeryBusiness.WorkPerPoint;
            var s=Resume(b);
            Assert.That(s.Efficiency(0)==efficiency && s.Assign(0,Duty.Serving));
            Assert.That(s.Runner==0 && s.Cashier==1 && s.CarryTime==2200+(100-efficiency)*20);
            Assert.That(s.Assign(0,Duty.Register) && s.TillDelay==(100-efficiency)*20);
            Assert.That(s.Assign(0,Duty.Baking) && s.MixingTime==mixing);
            Assert.That(s.Assign(1,Duty.Rest) && s.Assign(0,Duty.Rest) && Resume(s.Snapshot()).Baker==-1);
        }

        [Test]
        public void AFirstHireCanServeAndCannotChangeRolesWithATray()
        {
            var s=Resume(new ShopBook {floor=1,staff=1});
            Assert.That(s.Assign(0,Duty.Serving) && s.Buy(Packs(Bread.Loaf,1)) && s.Open());
            Assert.That(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(1500);
            Assert.That(s.UseOven());
            s.Advance(8000);
            Assert.That(!s.Delivery.Empty && !s.Assign(0,Duty.Baking));
            s=Resume(s.Snapshot());
            s.Advance(s.Delivery.left);
            Assert.That(!s.Assign(0,Duty.Rest) && s.AssistantBatches==1 && s.Worker(0).tasks==1);
            s.Advance(s.HelperReturn);
            Assert.That(s.Assign(0,Duty.Pantry) && Resume(s.Snapshot()).Role(0)==Duty.Pantry);
        }

        [Test]
        public void PreservationSavesTheMostExpensiveLotsAndCannotReapplyAfterClosing()
        {
            var original=Resume(new ShopBook {floor=1,staff=1});
            Assert.That(original.Buy(Packs(Bread.Cheese,3)) && original.Open());
            original.Advance(150000);
            Assert.That(original.Tomorrow() && original.Expiring==6);
            var s=Resume(original.Snapshot());
            Assert.That(s.Assign(0,Duty.Pantry) && s.Open());
            s.Advance(40000);
            Assert.That(s.StockProtection==2 && s.Assign(0,Duty.Rest));
            s.Advance(s.TimeLeft);
            Assert.That(s.WasteCount==4 && s.WasteCost==60 && s.Preserved==2);
            Assert.That(s.Wages==8 && s.Profit==-68 && Resume(s.Snapshot()).WasteCost==60);
            Assert.That(s.Tomorrow() && s.UseToday(IngredientStock.Special(Bread.Cheese))==2);
        }

        [Test]
        public void LongShiftAndSmallStepsReconcileAcrossFatigueThresholds()
        {
            var b=new ShopBook {floor=1,staff=1};
            b.ledger.team[0].fatigue=49*BakeryBusiness.WorkPerPoint;
            foreach (int delta in new[]{ 33,150000 })
            {
                var s=Resume(b);
                Assert.That(s.Assign(0,Duty.Pantry) && s.Buy(Packs(Bread.Loaf,1)) && s.Open());
                while(s.TimeLeft>0) s.Advance(delta);
                Assert.That(s.StockProtection==5 && s.Fatigue(0)==86 && s.Wages==30);
                Assert.That(s.Tomorrow() && s.Fatigue(0)==66);
            }
        }
    }
}
