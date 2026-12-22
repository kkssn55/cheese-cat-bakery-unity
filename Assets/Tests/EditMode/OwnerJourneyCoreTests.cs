using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public sealed class OwnerJourneyCoreTests
    {
        static BakeryBusiness Checkpoint(BakeryBusiness s)
        {
            var b=s.Snapshot();
            s=Resume(b);
            Assert.That(s.Cash,Is.EqualTo(s.Opening+s.Sales+s.Refunded+s.Collected-s.Ordered-s.Purchases-b.ledger.wages
                -s.MarketGap-s.RepairPaid-s.RentPaid));
            Assert.That(s.UnitsSold,Is.EqualTo(s.Served+s.AwaySold+s.Shipped+s.TableGuests));
            int till=s.ServiceTips;
            foreach(var r in BakeryMenu.All) till+=s.Revenue(r.Id);
            Assert.That(s.Sales,Is.EqualTo(till));
            Assert.That(s.Profit,Is.EqualTo(till+s.FarmCredit-s.Wages-s.Materials-s.WasteCost-s.MarketGap-s.RepairPaid));
            return s;
        }

        [Test]
        public void ThreeWeeksOfStaffAndMixedRevenueSurviveEveryHandoffAndReset()
        {
            var s=Resume(new ShopBook {opening=2000,cash=2000,staff=2,floor=2,branches=2,equipment=7});
            Assert.That(s.BuyFurniture(Furniture.Flowers) && s.PlaceFurniture(0,Furniture.Flowers));
            int lifetime=0,sold=0;
            long time=1700000000;
            for(int day=1;day<=21;day++)
            {
                Assert.That(s.Day==day && s.Sales==0 && s.Wages==0 && s.Opinions==0);
                Assert.That(s.At(0)==Furniture.Flowers && s.Event==(LocalEvent)((day-1)%5));
                if (s.Role(0)!=Duty.Register) Assert.That(s.Assign(0,Duty.Register));
                if (s.Role(1)!=Duty.Serving) Assert.That(s.Assign(1,Duty.Serving));
                var kits=Packs(Bread.Loaf,4);
                kits[(int)Bread.Cheese]=3;
                Assert.That(s.Buy(kits) && s.Promote(Bread.Loaf) && s.PlanTable(0,Bread.Cheese));
                Assert.That(s.SetPrice(Bread.Loaf,day%3-1));
                // Day 13 brings the worn element. Both trays are due at the usual time.
                Assert.That(s.OvenTrouble==(day==13) && (!s.OvenTrouble || s.Repair()));
                Assert.That(s.OpenWithTrays(Bread.Loaf,3,Bread.Cheese,3));
                s.Advance(8010);
                Assert.That(!s.Delivery.Empty && !s.Assign(1,Duty.Pantry));
                s=Checkpoint(s);
                s.Advance(7490);
                Assert.That(s.AssistantBatches==2 && s.Stock(Bread.Cheese)==3 && s.Ship(1));
                var run=new ShopRun(s);
                Assert.That(run.DeliverTo(0,false));
                s=Checkpoint(s);
                run=new ShopRun(s);
                Assert.That(run.ResumeTable());
                for(int n=0;n<720 && s.TableRun>=0;n++)
                {
                    s.Advance(33);
                    run.Tick(.033f);
                }
                Assert.That(s.TableGuests==1 && s.ServiceTips==12 && s.TableIncome==132);
                s=Checkpoint(s);
                Assert.That(s.Assign(1,Duty.Baking));
                Assert.That(s.Stamp(time,true) && s.ReturnAt(time+=7200));
                Assert.That(s.AwaySold>=1 && s.AwaySold<=4);
                s=Checkpoint(s);
                int receipt=s.AwayIncome;
                s.DismissReturn();
                Assert.That(!s.ReturnAt(time) && s.AwayIncome==receipt);
                Assert.That(s.Assign(0,day%2==0 ? Duty.Rest : Duty.Pantry));
                s.Advance(s.TimeLeft-1);
                s=Checkpoint(s);
                s.Advance(1);
                s=Checkpoint(s);
                sold+=s.UnitsSold;
                lifetime+=s.UnitsSold;
                Assert.That(s.WeeklySales==sold && s.LifetimeSales==lifetime && s.Wages>0);
                int profit=s.Profit;
                if (day%3==0)
                {
                    int cash=s.Cash, prize=s.Rewards;
                    Assert.That(prize>0 && s.CollectRewards() && !s.CollectRewards());
                    Assert.That(s.Cash==cash+prize && s.Profit==profit);
                }
                if (day%7==0)
                {
                    Assert.That(s.EarnedWeekly(0) && sold>=BakeryBusiness.WeekTarget);
                    sold=0;
                }
                s=Checkpoint(s);
                int end=s.Cash, remaining=s.PantryValue;
                Assert.That(!s.Advance(1) && s.Tomorrow() && !s.Tomorrow());
                s=Checkpoint(s);
                Assert.That(s.Cash==end && s.Opening==end && s.PantryValue==remaining && s.WeeklySales==sold);
            }
            Assert.That(s.Week==4 && s.LifetimeSales==lifetime && s.Rewards==0);
        }

        [Test]
        public void DisabledAndCorruptLedgersFailClosedWithoutCrashingOrInventingAGrant()
        {
            var data=new ShopBook();
            data.ledger.bins=null;
            Assert.That(!BakeryBusiness.TryRestore(data,out _));
            data=new ShopBook();
            data.ledger.team=new Timecard[1];
            Assert.That(!BakeryBusiness.TryRestore(data,out _));
            data=new ShopBook();
            data.ledger.places=null;
            Assert.That(!BakeryBusiness.TryRestore(data,out _));
            data=new ShopBook();
            data.ledger.note=new AwayNote {seconds=1800,sold=1,income=55};
            Assert.That(!BakeryBusiness.TryRestore(data,out _));
            data=new ShopBook();
            data.ledger.priceWait=1;
            Assert.That(!BakeryBusiness.TryRestore(data,out _));
            data=new ShopBook();
            data.ledger.reputation=101;
            Assert.That(!BakeryBusiness.TryRestore(data,out _));
            var original=Resume(new ShopBook());
            data=original.Snapshot();
            data.ledger.awayMoney=null;
            Assert.That(!BakeryBusiness.TryRestore(data,out _) && original.Cash==500);
            Assert.That(Checkpoint(original).Rewards==0);
        }
    }
}
