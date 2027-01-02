using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class StockTargetCoreTests
    {
        const Bread Cheese=Bread.Cheese;

        static BakeryBusiness Open(int stock=0,int wallet=120,bool pantry=false)
        {
            var s=new BakeryBusiness();
            s.StartService();
            var b=s.Snapshot();
            b.automatic=true;
            b.made[1]=b.stock[1]=stock;
            b.materials=stock*5;
            b.cash=wallet;
            b.opening=wallet+b.materials;
            if (pantry)
            {
                b.staff=b.floor=1;
                b.team[0].duty=Duty.Pantry;
            }
            Assert.That(BakeryBusiness.TryRestore(b,out s));
            return s;
        }

        [Test]
        public void MovingTheHandleLeavesTheOldDecisionInEffectUntilConfirmation()
        {
            var s=Open();
            for (int n=0;n<=6;n++)
            {
                var draft=s.EstimateGoal(Cheese,n);
                Assert.That(draft.Missing==n && draft.Paid==0 && draft.SpaceAtTargets==4-n);
                Assert.That(draft.Batch==System.Math.Min(n,3) && draft.Bill==draft.Batch*5);
                Assert.That(s.Goal(Cheese)==3 && s.Cash==120 && s.Refill().Count==3);
            }
            Assert.That(s.SetGoal(Cheese,1) && s.Refill().Count==1);
            Assert.That(s.SetGoal(Cheese,0) && s.Refill().Id!=Cheese);
            Assert.That(s.EstimateGoal(Cheese,-1).Equals(default(GoalEstimate)));
            Assert.That(s.EstimateGoal(Cheese,7).Equals(default(GoalEstimate)));
            Assert.That(s.EstimateGoal(Bread.Cake,1).Equals(default(GoalEstimate)));
            Assert.That(!s.SetGoal(Cheese,s.Capacity+1) && s.Goal(Cheese)==0);
        }

        [TestCase(0,4,false,0,0)]
        [TestCase(0,4,true,1,4)]
        [TestCase(0,9,true,2,8)]
        [TestCase(0,15,false,3,15)]
        [TestCase(5,15,false,1,5)]
        [TestCase(6,15,false,0,0)]
        public void QuoteSeesThePantryTheWalletAndTheLastShelfSpace(int stock,int wallet,bool pantry,int count,int cost)
        {
            var s=Open(stock,wallet,pantry);
            var draft=s.EstimateGoal(Cheese,s.Capacity);
            Assert.That(draft.Batch==count && draft.Bill==cost && draft.Missing==6-stock);
            Assert.That(s.Stock(Cheese)==stock && s.Cash==wallet);
            if (count>0)
            {
                Assert.That(s.SetGoal(Cheese,s.Capacity));
                var plan=s.Refill();
                Assert.That(plan.Id==Cheese && plan.Count==count && s.BatchCost(Recipe.Get(Cheese),count)==cost);
            }
        }

        [Test]
        public void LoweringAGoalDoesNotRecallAPaidBatch()
        {
            var s=Open(1);
            Assert.That(s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            int paid=s.Count;
            var old=s.EstimateGoal(Cheese,0);
            Assert.That(old.Stock==1 && old.Making==paid && old.Paid==1+paid && old.Batch==0);
            Assert.That(old.SpaceAtTargets==s.Capacity-old.Paid-2);
            Assert.That(s.SetGoal(Cheese,0) && s.Count==paid && s.OnDisplay==1);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var loaded));
            Assert.That(loaded.EstimateGoal(Cheese,0).Equals(old));
        }

        [Test]
        public void ChangingTheSignKeepsOnlyTheAlreadyVisibleTicketActive()
        {
            var s=Open();
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            var pause=s.EstimateGoal(Cheese,4);
            Assert.That(!pause.Active && pause.Missing==0 && pause.Batch==0 && pause.SpaceAtTargets==4);
            s=Open();
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            var active=s.EstimateGoal(Cheese,4);
            Assert.That(s.Wanted==Cheese && active.Active && active.Missing==4 && active.Batch==3 && active.SpaceAtTargets==0);
        }

        [TestCase(.000,0,0,true)]
        [TestCase(.184,0,0,true)]
        [TestCase(.319,20,21,true)]
        [TestCase(.320,0,0,false)]
        [TestCase(.370,0,0,false)]
        [TestCase(.184,36,48,false)]
        [TestCase(.184,57,0,false)]
        [TestCase(-1,0,0,false)]
        public void OnlyAFastPurchaseAtTheSamePlaceNeedsAnotherTap(double pause,int x,int y,bool blocked)
        {
            var last=new PurchaseTap(100,480,321);
            Assert.That(last.Repeats(100+pause,480+x,321+y,56),Is.EqualTo(blocked));
            Assert.That(default(PurchaseTap).Repeats(.01,0,0,56),Is.False);
        }

        [TestCase(.410,.406,0,true)]
        [TestCase(.505,.298,0,true)]
        [TestCase(.710,.545,0,true)]
        [TestCase(.421,.045,0,false)]
        [TestCase(.570,.400,96,false)]
        public void APendingPressDuringASlowFrameCannotBuy(double gap,double frame,int x,bool blocked)
        {
            var press=new PurchaseTap(1,489,84);
            Assert.That(press.Repeats(1+gap,489+x,84,56,frame),Is.EqualTo(blocked));
        }

        [Test]
        public void PaymentWaitsForThePriceToAppearAfterASlowFrame()
        {
            var press=new PurchaseTap(60,489,84).ShownAt(60.39);
            Assert.That(press.Repeats(60.397,489,84,56));
            Assert.That(press.Repeats(60.58,486,81,56));
            Assert.That(!press.Repeats(60.71,489,84,56));
            Assert.That(!press.Repeats(60.58,363,84,56));
            Assert.That(!default(PurchaseTap).ShownAt(0).Repeats(.01,0,0,56));
            Assert.That(!press.Repeats(double.NaN,489,84,56));
        }

        [Test]
        public void HoldingAdvancesOnlyOneStepAfterAFrameDrop()
        {
            var press=new StepRepeat();
            Assert.That(!press.Tick(float.NaN) && !press.Tick(float.PositiveInfinity));
            Assert.That(!press.Tick(.41f) && !press.Repeated);
            Assert.That(press.Tick(StepRepeat.Delay) && !press.Tick(.50f) && press.Repeated);
            Assert.That(press.Tick(.60f) && press.Tick(3) && !press.Tick(3) && !press.Tick(3.1f));
            press=default;
            Assert.That(!press.Tick(.08f) && !press.Repeated);
        }
    }
}
