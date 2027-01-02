using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class PracticeCoreTests
    {
        static BakeryBusiness Read(ShopBook b)
        {
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            return s;
        }

        static ShopBook Shop()
        {
            var s=new BakeryBusiness();
            s.StartService();
            var b=s.Snapshot();
            b.floor=b.staff=2;
            b.made[1]=b.stock[1]=1;
            b.cash=120;
            b.materials=5;
            b.opening=125;
            return b;
        }

        [TestCase(0,Duty.Register,2)]
        [TestCase(0,Duty.Serving,1)]
        [TestCase(0,Duty.Baking,1)]
        [TestCase(0,Duty.Pantry,2)]
        [TestCase(1,Duty.Register,1)]
        [TestCase(1,Duty.Serving,2)]
        [TestCase(1,Duty.Baking,2)]
        [TestCase(1,Duty.Pantry,1)]
        [TestCase(1,Duty.Rest,0)]
        [TestCase(-1,Duty.Register,0)]
        public void EveryoneCanLearnButDifferentWorkComesNaturally(int index,Duty duty,int marks)
        {
            Assert.That(BakeryBusiness.MarksPerTask(index,duty),Is.EqualTo(marks));
        }

        [Test]
        public void AnOwnerWhoStepsInDoesNotTrainTheCashier()
        {
            var s=Read(Shop());
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.Serve());
            Assert.That(s.Record(0).register==0 && !s.WearPin(0,Duty.Register));
            Assert.That(s.Assign(0,Duty.Rest) && s.Assign(0,Duty.Register) && s.Assign(0,Duty.Rest));
            s.Advance(3000);
            Assert.That(s.Record(0).Equals(default(Practice)) && s.Worker(0).tasks==0);
            Read(s.Snapshot());
        }

        [Test]
        public void TheLastStampDoesNotDiscountItselfAndTheChosenBadgePersistsOvernight()
        {
            var b=Shop();
            b.team[0].practice.register=10;
            var s=Read(b);
            Assert.That(!s.WearPin(0,Duty.Register));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Record(0).register==12 && s.Record(0).Rank(Duty.Register)==1 && s.Record(0).Pin==0);
            int cash=s.Cash,wages=s.Wages,fatigue=s.Worker(0).fatigue;
            Assert.That(fatigue==BakeryBusiness.Visit+4*BakeryBusiness.WorkPerPoint);
            Assert.That(s.WearPin(0,Duty.Register) && !s.WearPin(0,Duty.Register));
            Assert.That(s.Cash==cash && s.Wages==wages && s.Worker(0).fatigue==fatigue);
            while (s.Day==1) s.Advance(1000);
            s=Read(s.Snapshot());
            Assert.That(s.Record(0).favourite==Duty.Register && s.Record(0).Pin==1 && s.Worker(0).tasks==0);
            Assert.That(s.WearPin(0,Duty.Automatic) && s.Record(0).register==12);
        }

        [TestCase(12,1)]
        [TestCase(46,1)]
        [TestCase(48,2)]
        public void ActiveSpecialityOnlyReducesFatigueForItsActualJob(int stamps,int relief)
        {
            var b=Shop();
            b.team[0].practice=new Practice { register=stamps, dough=48 };
            var free=Read(b);
            var pinned=Read(b);
            var other=Read(b);
            Assert.That(pinned.WearPin(0,Duty.Register) && other.WearPin(0,Duty.Baking));
            foreach (var s in new[]{free,pinned,other})
            {
                s.Advance(BakeryBusiness.Visit);
                Assert.That(s.ClerkSales==1 && s.Record(0).register==System.Math.Min(48,stamps+2));
                Read(s.Snapshot());
            }
            Assert.That(pinned.Cash==free.Cash && pinned.Report.Equals(free.Report));
            Assert.That(free.Worker(0).fatigue==other.Worker(0).fatigue &&
                free.Worker(0).fatigue-pinned.Worker(0).fatigue==relief*BakeryBusiness.WorkPerPoint);
            Assert.That(pinned.Assign(1,Duty.Register) && pinned.Record(1).Pin==0 && pinned.Record(0).Pin>0);
        }

        [TestCase(0,60,800)]
        [TestCase(12,80,400)]
        [TestCase(48,100,0)]
        public void ExperiencedRunnerKeepsTheQuotedTimeEvenWhenSavedMidDelivery(int stamps,int efficiency,int extra)
        {
            var b=Shop();
            b.team[1].practice.shelf=stamps;
            b.team[1].fatigue=90*BakeryBusiness.WorkPerPoint;
            var s=Read(b);
            Assert.That(s.WearPin(1,Duty.Serving)==(stamps>0));
            Assert.That(s.Efficiency(1)==efficiency && s.CarryAt(1)==BakeryBusiness.CarryMs+extra);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow+100);
            s=Read(s.Snapshot());
            Assert.That(s.Delivery.duration==BakeryBusiness.CarryMs+extra && s.Delivery.left==s.Delivery.duration-100);
            s.Advance(s.Delivery.left);
            Assert.That(s.Delivery.Empty && s.AssistantBatches==1);
        }

        [Test]
        public void TheDestinationForecastNeverBorrowsTheClerksMedal()
        {
            var b=Shop();
            b.team[0].fatigue=95*BakeryBusiness.WorkPerPoint;
            b.team[0].practice=new Practice { register=48, dough=12, pantry=48 };
            var s=Read(b);
            Assert.That(s.WearPin(0,Duty.Register) && s.Efficiency(0)==100);
            Assert.That(s.CarryAt(0)==BakeryBusiness.CarryMs+800);
            Assert.That(s.KneadAt(0)==BakeryBusiness.KneadTime-300 && s.EfficiencyFor(0,Duty.Pantry)==60);
            Assert.That(s.WearPin(0,Duty.Baking) && s.Efficiency(0)==60);
            int preview=s.KneadAt(0);
            Assert.That(preview==BakeryBusiness.KneadTime-400);
            Assert.That(s.Assign(0,Duty.Baking) && s.Efficiency(0)==80 && s.MixingTime==preview);
            Assert.That(s.WearPin(0,Duty.Pantry) && s.EfficiencyFor(0,Duty.Pantry)==100);
            Assert.That(s.Assign(0,Duty.Pantry) && s.Efficiency(0)==100 && s.Fatigue(0)==95);
            Assert.That(s.Efficiency(2)==0 && s.EfficiencyFor(-1,Duty.Pantry)==0);
        }

        [Test]
        public void TheRunnerLearnsOnArrivalAndCannotSwitchWithATrayInHand()
        {
            var b=Shop();
            b.team[1].practice.shelf=10;
            b.team[1].practice.dough=48;
            var s=Read(b);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            Assert.That(!s.Delivery.Empty && !s.WearPin(1,Duty.Baking) && s.Record(1).shelf==10);
            s=Read(s.Snapshot());
            s.Advance(s.Delivery.left);
            Assert.That(s.Record(1).shelf==12 && !s.WearPin(1,Duty.Serving));
            s.Advance(s.HelperReturn);
            Assert.That(s.WearPin(1,Duty.Serving) && s.Record(1).shelf==12);
            Read(s.Snapshot());
        }

        [Test]
        public void SamePaidDoughCanTrainTwoDifferentJobsButOnlyOnceEach()
        {
            var s=Read(Shop());
            Assert.That(s.Assign(0,Duty.Pantry) && s.Assign(1,Duty.Baking));
            Assert.That(s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead() && !s.Knead());
            Assert.That(s.Record(0).pantry==2 && s.Record(1).dough==2);
            s=Read(s.Snapshot());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Record(0).pantry==2 && s.Record(1).dough==2);
        }

        [Test]
        public void ReturningAgainCannotAddAStampForTheSameService()
        {
            var s=Read(Shop());
            var run=new ShopRun(s);
            run.Automate(true);
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700000060));
            Assert.That(s.Record(0).register==2 && s.ReturnSlip.sold==1);
            var copy=Read(s.Snapshot());
            Assert.That(!new ShopRun(copy).ResumeShop(1700000060) && copy.Record(0).register==2);
        }

        [Test]
        public void RejectAFreeMedalOutOfRangeOrAttachedToAnEmptyPosition()
        {
            var b=Shop();
            b.team[0].practice.favourite=Duty.Register;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.team[0].practice=new Practice { shelf=49 };
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.team[0].practice=new Practice { pantry=-1 };
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.team[0].practice=new Practice { register=48,favourite=Duty.Rest };
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.team[0].practice=new Practice { register=48 };
            b.staff=0;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
