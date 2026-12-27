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
