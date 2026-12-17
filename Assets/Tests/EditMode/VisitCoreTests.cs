using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class VisitCoreTests
    {
        const long Start = 1700000000000L;

        static BakeryLoop Reload(BakeryLoop current)
        {
            BakerySave save = current.Snapshot();
            Assert.That(save.version, Is.EqualTo(1));
            var restored = new BakeryLoop(save.lastMs, save);
            Assert.That(restored.NextStep, Is.EqualTo(current.NextStep));
            Assert.That(restored.ServedCheese, Is.EqualTo(current.ServedCheese));
            Assert.That(restored.Gold, Is.EqualTo(current.Gold));
            return restored;
        }

        [Test]
        public void FromFirstOrderToOneInvestmentAcrossRestarts()
        {
            var s = new BakeryLoop(Start);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Ingredients));
            Assert.That(s.Change(Ingredient.Flour, 1), Is.True);
            s = Reload(s);
            Assert.That(s.Change(Ingredient.Milk, 1), Is.True);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Bake));
            s = Reload(s);
            Assert.That(s.Bake(), Is.True);
            s.Advance(Start + 3000);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Baking));
            s = Reload(s);
            Assert.That(s.BakeProgress, Is.EqualTo(.5f).Within(.001));
            s.Advance(Start + 5999);
            Assert.That(s.Serve(), Is.False);
            Assert.That(s.BakeProgress, Is.LessThan(1f));
            s.Advance(Start + 6000);
            s = Reload(s);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Serve));
            Assert.That(s.Discovered(Bread.Cheese) && !s.ServedCheese, Is.True);
            Assert.That(s.BakeProgress, Is.EqualTo(1f));
            Assert.That(s.Serve(), Is.True);
            s = Reload(s);
            Assert.That(s.Serve(), Is.False);
            Assert.That(s.BakeProgress, Is.Zero);
            Assert.That(s.ServedCheese && s.Gold == 0, Is.True);
            s.Advance(Start + 23999);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Till));
            s.Advance(Start + 24000);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Income));
            Assert.That(s.ClaimIncome(), Is.True);
            s = Reload(s);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.PlacePlant));
            Assert.That(s.BuyPlant(), Is.True);
            s = Reload(s);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.PlantReward));
            Assert.That(s.ClaimPlant(), Is.True);
            s = Reload(s);
            Assert.That(s.Gold, Is.EqualTo(33));
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Invest));
            Assert.That(s.UpgradeCounter(), Is.True);
            s = Reload(s);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.FreePlay));
            Assert.That(s.ClaimIncome() || s.BuyPlant() || s.ClaimPlant() || s.UpgradeCounter(), Is.False);
            Assert.That(s.Gold, Is.EqualTo(3));
        }

        [Test]
        public void OffMenuTastingKeepsCheeseOrderAndDoesNotRepeatEarlierClaims()
        {
            var s = new BakeryLoop(Start);
            s.Change(Ingredient.Milk, 1);
            s.Change(Ingredient.Egg, 1);
            Assert.That(s.Bake(), Is.True);
            s.Advance(Start + 24000);
            Assert.That(s.ClaimIncome() && s.BuyPlant() && s.ClaimPlant(), Is.True);
            Assert.That(s.Serve(), Is.True);
            s = Reload(s);
            Assert.That(s.Discovered(Bread.Pudding) && !s.ServedCheese, Is.True);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Ingredients));
            Assert.That(s.Fill(Bread.Cheese) && s.Bake(), Is.True);
            s.Advance(Start + 30000);
            Assert.That(s.Serve(), Is.True);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Invest));
            Assert.That(s.Gold, Is.EqualTo(33));
        }

        [Test]
        public void ExistingGuestWithSecondBatchDoesNotReplayTheFirstOrder()
        {
            var s = new BakeryLoop(Start);
            Assert.That(s.Fill(Bread.Cheese) && s.Bake(), Is.True);
            s = new BakeryLoop(Start + 6000, s.Snapshot());
            Assert.That(s.Ready && !s.ServedCheese, Is.True);
            Assert.That(s.Serve() && s.Fill(Bread.Cheese) && s.Bake(), Is.True);
            s = Reload(s);
            Assert.That(s.ServedCheese, Is.True);
            s.Advance(Start + 12000);
            Assert.That(Reload(s).ServedCheese, Is.True);
            Assert.That(s.NextStep, Is.EqualTo(VisitStep.Till));
        }

        [Test]
        public void BuyingANewMenuAlsoCompletesFirstInvestment()
        {
            var s = new BakeryLoop(Start);
            Assert.That(s.Fill(Bread.Cheese) && s.Bake(), Is.True);
            s.Advance(Start + 240000);
            Assert.That(s.ClaimIncome() && s.BuyPlant() && s.ClaimPlant(), Is.True);
            Assert.That(s.Unlock(Bread.Croissant) && s.Serve(), Is.True);
            Assert.That(Reload(s).NextStep, Is.EqualTo(VisitStep.FreePlay));
        }
    }
}
