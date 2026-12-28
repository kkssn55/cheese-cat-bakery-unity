using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class StaffPlanCoreTests
    {
        static BakeryBusiness Team(int cookie=0,int pepper=0)
        {
            var s=ExpansionCoreTests.Shop().Store.Snapshot();
            s.team[0].fatigue=cookie*BakeryBusiness.WorkPerPoint;
            s.team[1].fatigue=pepper*BakeryBusiness.WorkPerPoint;
            Assert.That(BakeryBusiness.TryRestore(s,out var result));
            return result;
        }

        [TestCase(0,1000,2200,5,0)]
        [TestCase(49,1000,2200,5,24500)]
        [TestCase(50,1100,2600,4,25000)]
        [TestCase(80,1200,3000,3,40000)]
        [TestCase(100,1200,3000,3,50000)]
        public void ProposalEqualsCostAndDurationAtCurrentFatigue(int fatigue,int mix,int carry,int pantry,int rest)
        {
            var s=Team(0,fatigue);
            Assert.That(s.KneadAt(1),Is.EqualTo(mix));
            Assert.That(s.CarryAt(1),Is.EqualTo(carry));
            Assert.That(s.DiscountAt(1),Is.EqualTo(pantry));
            Assert.That(s.RestMs(1),Is.EqualTo(rest));
            Assert.That(s.CarryTime,Is.EqualTo(carry));
            Assert.That(s.Assign(1,Duty.Baking) && s.MixingTime==mix);
            var r=Recipe.Get(Bread.Cheese);
            var cost=s.BatchCost(r,5);
            Assert.That(s.Assign(1,Duty.Pantry) && s.BatchCost(r,5)==cost-pantry);
            Assert.That(s.Assign(1,Duty.Rest));
            if (rest>0)
            {
                s.Advance(rest-1);
                Assert.That(s.RestMs(1),Is.EqualTo(1));
                s.Advance(1);
            }
            Assert.That(s.RestMs(1),Is.Zero);
        }

        [TestCase(70)]
        [TestCase(100)]
        [TestCase(120)]
        [TestCase(130)]
        [TestCase(160)]
        public void RegisterCountsOnlyOrdersThatWouldOtherwiseRejectTheTag(int tag)
        {
            var s=Team();
            foreach (var recipe in ShopMenu.All)
                if (s.Known(recipe.Id)) Assert.That(s.SetTag(recipe.Id,tag));
            int extra=s.ClerkMatches;
            int expected=s.EstimateBoard(s.MenuSelection).Buyers;
            Assert.That(s.Assign(0,Duty.Rest));
            int alone=s.EstimateBoard(s.MenuSelection).Buyers;
            Assert.That(s.ClerkMatches,Is.EqualTo(extra));
            Assert.That(extra,Is.EqualTo(expected-alone));
            Assert.That(s.Cashier,Is.EqualTo(-1));
            Assert.That(s.Sales+s.Completed,Is.Zero);
        }

        [Test]
        public void BothPeopleCanRestAndEitherCanReturnWithoutCallingTheOtherBack()
        {
            var s=Team(83,93);
            Assert.That(s.NeedsRest,Is.EqualTo(1));
            Assert.That(s.Assign(1,Duty.Rest) && s.NeedsRest==0);
            Assert.That(s.CanAssign(0,Duty.Rest) && s.Assign(0,Duty.Rest));
            Assert.That(s.NeedsRest,Is.EqualTo(-1));
            Assert.That(!s.CanAssign(0,Duty.Rest) && !s.Assign(0,Duty.Rest));
            Assert.That(s.Assign(0,Duty.Register) && s.Role(1)==Duty.Rest);
            Assert.That(s.CanAssign(1,Duty.Register) && s.Assign(1,Duty.Register));
            Assert.That(s.Role(0)==Duty.Rest && s.Role(1)==Duty.Register);
        }

        [Test]
        public void ShiftReviewWaitsForActualRecoveryAndNeverReassignsAnyone()
        {
            var s=Team(80,90);
            Assert.That(s.ShiftReview,Is.EqualTo(1));
            Assert.That(s.Assign(1,Duty.Rest));
            Assert.That(s.ShiftReview,Is.EqualTo(0));
            Assert.That(s.Assign(0,Duty.Rest));
            Assert.That(s.ShiftReview,Is.EqualTo(0));
            s.Advance(s.RestMs(0)-1);
            Assert.That(s.RestMs(0),Is.EqualTo(1));
            Assert.That(s.Fatigue(0),Is.Zero);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var saved));
            Assert.That(saved.ShiftReview==0 && saved.RestMs(0)==1);
            saved.Advance(1);
            Assert.That(saved.ShiftReview==0 && saved.RestMs(0)==0 && saved.Cashier<0 && saved.Runner<0);
            Assert.That(saved.Assign(0,Duty.Register) && saved.ShiftReview==1 && saved.RestMs(1)>0);
            Assert.That(saved.Assign(1,Duty.Serving) && saved.ShiftReview==-1);
        }

        [Test]
        public void ARecoveredCatCanTakeOverBeforeAnotherCatGoesOnBreak()
        {
            var s=Team(0,92);
            Assert.That(s.NeedsRest==1 && s.Assign(0,Duty.Rest));
            Assert.That(s.ShiftReview==0 && s.NeedsRest==1 && s.Runner==1);
            Assert.That(s.Assign(s.ShiftReview,Duty.Serving));
            Assert.That(s.Runner==0 && s.Role(1)==Duty.Rest && s.ShiftReview==1 && s.RestMs(1)==46000);
            Assert.That(s.NeedsRest,Is.EqualTo(-1));
        }

        [Test]
        public void BadgeEfficiencyAndTrayLocksHideUnnecessaryShiftPrompts()
        {
            var s=Team(95,79);
            var book=s.Snapshot();
            book.team[0].practice.register=Practice.GoldPin;
            book.team[0].practice.favourite=Duty.Register;
            Assert.That(BakeryBusiness.TryRestore(book,out s));
            Assert.That(s.Efficiency(0)==100 && s.ShiftReview==-1);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            Assert.That(s.AtWorkWithTray(1) && s.Fatigue(1)>=80 && s.ShiftReview==-1);
            s.Advance(s.Delivery.left+s.HelperReturn);
            if (s.HelperReturn>0) s.Advance(s.HelperReturn);
            Assert.That(s.ShiftReview,Is.EqualTo(1));
        }

        static ShopRun WaitingAtOven(int staff=1,bool cheese=true)
        {
            var run=ExpansionCoreTests.Shop(2,staff,0,day:1);
            var s=run.Store;
            Assert.That(s.Wanted,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Add(Ingredient.Flour) && (cheese || s.Add(Ingredient.Flour)) &&
                s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            return run;
        }

        [Test]
        public void SuggestARunnerDuringTheBakeWithoutTakingTheTillOrChargingAgain()
        {
            var run=WaitingAtOven();
            var s=run.Store;
            run.Automate(true);
            int paid=s.Materials;
            Assert.That(s.InspectCounter().Problem==Pressure.Busy && s.InspectCounter().Action==Suggestion.Assign);
            Assert.That(s.RunnerCandidate==0 && s.Cashier==0 && s.Runner<0);
            Assert.That(s.Assign(s.RunnerCandidate,Duty.Serving));
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            Assert.That(s.AtWorkWithTray(0) && s.RunnerCandidate==-1 && s.Delivery.bread==Bread.Cheese);
            Assert.That(s.InspectCounter().Action!=Suggestion.Assign && s.Materials==paid);
        }

        [Test]
        public void ManualBakerCanHandOffBothStopsWithoutOptingIntoAutomaticRefills()
        {
            var run=WaitingAtOven();
            var s=run.Store;
            int bill=s.Materials;
            Assert.That(!s.Automatic && s.Cashier==0 && s.RunnerCandidate==0);
            Assert.That(s.InspectCounter().Action==Suggestion.Assign && s.Cashier==0);
            Assert.That(s.Assign(s.RunnerCandidate,Duty.Serving));
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow-1);
            Assert.That(s.Step==BakeStep.Ready && s.RunnerCanCollect && s.Delivery.Empty);
            s.Advance(1);
            int tray=s.Delivery.count;
            Assert.That(tray>0 && s.AssistantBatches==0 && s.Step==BakeStep.Empty);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var loaded));
            var resumed=new ShopRun(loaded);
            loaded.Advance(loaded.Delivery.left);
            Assert.That(loaded.AssistantBatches==1 && loaded.Stock(Bread.Cheese)+loaded.Sold(Bread.Cheese)==tray);
            loaded.Advance(loaded.HelperReturn);
            resumed.Tick(.05f);
            Assert.That(!loaded.Automatic && loaded.Materials==bill && resumed.Pending==0 &&
                loaded.AssistantBatches==1 && loaded.Delivery.Empty && loaded.Step==BakeStep.Empty);
        }

        [Test]
        public void ManualBakerKeepsThePickupShortcutAtTheBell()
        {
            var run=WaitingAtOven();
            var s=run.Store;
            Assert.That(s.RunnerCandidate==0 && run.Queue(WorkPlace.Oven) && s.RunnerCandidate<0);
            run.Cancel();
            Assert.That(s.RunnerCandidate==0);
            s.Advance(s.Remaining);
            Assert.That(s.RunnerCandidate<0 && s.InspectCounter().Action==Suggestion.Collect);
            Assert.That(s.Step==BakeStep.Ready && s.Assign(0,Duty.Serving) && run.Queue(WorkPlace.Oven));
            s.Advance(BakeryBusiness.PickupWindow);
            Assert.That(s.Step==BakeStep.Ready && s.Delivery.Empty);
            for (int i=0;i<200 && s.Step!=BakeStep.OnTray;i++) run.Tick(.05f);
            Assert.That(s.Step==BakeStep.OnTray && s.AssistantBatches==0 && s.Delivery.Empty);
        }

        [Test]
        public void ManualOfferNeverInterruptsAnExistingDeliveryOrAnUnrelatedOrder()
        {
            var other=WaitingAtOven(cheese:false);
            Assert.That(!other.Store.Automatic && other.Store.RunnerCandidate<0);
            var run=WaitingAtOven(2);
            var s=run.Store;
            Assert.That(s.Runner==1 && s.RunnerCandidate<0);
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            Assert.That(s.AtWorkWithTray(1) && s.RunnerCandidate<0 && !s.Assign(0,Duty.Serving));
        }

        [Test]
        public void LeaveAPromisedPickupAndAnUnrelatedBatchAlone()
        {
            var run=WaitingAtOven();
            var s=run.Store;
            run.Automate(true);
            Assert.That(run.Queue(WorkPlace.Oven) && s.RunnerCandidate<0);
            s.Advance(s.Remaining);
            Assert.That(s.InspectCounter().Action==Suggestion.Collect && s.RunnerCandidate<0);
            var other=WaitingAtOven(cheese:false);
            other.Automate(true);
            Assert.That(other.Store.RunnerCandidate<0);
            other.Store.Advance(other.Store.Remaining);
            Assert.That(other.Store.UseOven() && other.Store.Step==BakeStep.OnTray && other.Store.RunnerCandidate<0);
        }

        [Test]
        public void PreferAnAvailableColleagueAndRespectAnUnfinishedBreak()
        {
            var run=WaitingAtOven(2);
            var s=run.Store;
            run.Automate(true);
            Assert.That(s.RunnerCandidate==-1 && s.Assign(1,Duty.Pantry));
            Assert.That(s.RunnerCandidate==1 && s.Assign(1,Duty.Rest));
            Assert.That(s.RestMs(1)>0 && s.RunnerCandidate==0 && s.Cashier==0);
            Assert.That(s.Assign(0,Duty.Rest) && s.RunnerCandidate==-1);
            s.Advance(s.RestMs(1));
            Assert.That(s.Role(1)==Duty.Rest && s.RunnerCandidate>=0);
        }

        [Test]
        public void NoSwapWhileServingAndBothTargetsAreAvailableAfterTheReturn()
        {
            var s=Team(82,98);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining+BakeryBusiness.PickupWindow);
            Assert.That(s.AtWorkWithTray(1));
            Assert.That(s.NeedsRest,Is.EqualTo(0));
            Assert.That(!s.CanAssign(1,Duty.Rest) && !s.CanAssign(0,Duty.Serving));
            Assert.That(!s.Assign(0,Duty.Serving));
            s.Advance(s.Delivery.left);
            Assert.That(!s.CanAssign(1,Duty.Rest));
            s.Advance(s.HelperReturn);
            Assert.That(s.CanAssign(0,Duty.Serving));
            Assert.That(s.NeedsRest,Is.EqualTo(1));
            Assert.That(s.CanAssign(1,Duty.Rest) && s.Assign(1,Duty.Rest));
            Assert.That(!s.CanAssign(-1,Duty.Serving) && !s.CanAssign(2,Duty.Serving));
            Assert.That(!s.CanAssign(0,Duty.Automatic) && !s.CanAssign(0,(Duty)44));
        }
    }
}
