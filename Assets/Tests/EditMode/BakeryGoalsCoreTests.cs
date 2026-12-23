using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public class BakeryGoalsCoreTests
    {
        [Test]
        public void ClosingPostsGoalsOnceAndAClaimDoesNotChangeOperatingProfit()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Bread.Loaf,3)) && s.Open() && s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(1500);
            Assert.That(s.UseOven());
            s.Advance(6000);
            Assert.That(s.UseOven() && s.Display());
            s.Advance(20000);
            Assert.That(s.Rewards==0 && !s.CollectRewards() && s.Goals==1 && !s.EarnedDaily(0));
            s.Advance(s.TimeLeft);
            Assert.That(s.EarnedDaily(0) && s.Rewards==10 && s.Sales==165 && s.Profit==90);
            Assert.That(s.Improve(FitOut.Floor) && s.Rewards==60 && s.Earned(Milestone.WiderShop));
            s=Resume(s.Snapshot());
            int balance=s.Cash;
            Assert.That(s.CollectRewards() && s.Cash==balance+60 && s.Collected==60 && s.Profit==90);
            Assert.That(!s.CollectRewards() && !s.Advance(150000));
            s=Resume(s.Snapshot());
            Assert.That(s.Rewards==0 && s.Tomorrow() && s.Collected==0 && !s.EarnedDaily(0));
            Assert.That(s.WeeklySales==3 && s.LifetimeSales==3 && s.Earned(Milestone.WiderShop));
        }

        [Test]
        public void WeekSevenIncludesTheLastShiftAndUnclaimedCreditCrossesMonday()
        {
            var s=Resume(new ShopBook { floor=1,staff=1 });
            long time=10000;
            Assert.That(s.Assign(0,Duty.Baking));
            for(int d=1;d<=7;d++)
            {
                Assert.That(s.WeekDay==d && s.Buy(Packs(Bread.Loaf,5)) && s.Open());
                Assert.That(s.Stamp(time,true) && s.ReturnAt(time+=9000));
                s.DismissReturn();
                Assert.That(s.WeeklySales==5*d && !s.EarnedWeekly(0));
                s.Advance(150000);
                Assert.That(s.EarnedDaily(0) && s.EarnedWeekly(0)==(d==7));
                s=Resume(s.Snapshot());
                Assert.That(s.Tomorrow());
            }
            Assert.That(s.LifetimeSales==35 && s.Week==2 && s.WeekDay==1 && s.WeeklySales==0 && !s.EarnedWeekly(0));
            Assert.That(s.Earned(Milestone.FirstHire) && s.Earned(Milestone.WiderShop));
            // The two trend days for loaves in week one are days 3 and 5.
            Assert.That(s.Rewards,Is.EqualTo(7*10+2*15+100+50+75));
            Assert.That(s.CollectRewards() && !Resume(s.Snapshot()).CollectRewards());
        }

        [Test]
        public void EditsToACreditOrCompletedFlagDoNotMintCash()
        {
            var b=new ShopBook();
            b.ledger.goals.pending=100;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.ledger.goals.pending=0;
            b.ledger.goals.weekMask=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.ledger.goals.weekMask=0;
            b.ledger.goals.career=2;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
