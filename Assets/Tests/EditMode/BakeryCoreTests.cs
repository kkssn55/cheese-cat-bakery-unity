using System;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class BakeryCoreTests
    {
        const long Now = 1700000000000L;

        static BakeryLoop CheeseInOven()
        {
            var loop = new BakeryLoop(Now);
            Assert.That(loop.Change(Ingredient.Flour, 1), Is.True);
            Assert.That(loop.Change(Ingredient.Milk, 1), Is.True);
            Assert.That(loop.Bake(), Is.True);
            return loop;
        }

        static BakeryLoop FirstPlant()
        {
            var loop = new BakeryLoop(Now);
            loop.Advance(Now + 24000);
            Assert.That(loop.ClaimIncome(), Is.True);
            Assert.That(loop.Gold, Is.EqualTo(43));
            Assert.That(loop.BuyPlant(), Is.True);
            Assert.That(loop.Gold, Is.EqualTo(3));
            Assert.That(loop.ClaimPlant(), Is.True);
            Assert.That(loop.Gold, Is.EqualTo(33));
            return loop;
        }

        [TestCase(Bread.Cheese, 1, 1, 0, 6, 10, 0, "폭신한 빵")]
        [TestCase(Bread.Croissant, 2, 1, 0, 9, 18, 60, "폭신한 빵")]
        [TestCase(Bread.Melon, 2, 1, 1, 12, 30, 300, "달콤한 빵")]
        [TestCase(Bread.Baguette, 4, 0, 1, 16, 48, 1200, "달콤한 빵")]
        [TestCase(Bread.Donut, 3, 2, 2, 20, 75, 4000, "반짝이는 빵")]
        [TestCase(Bread.Cake, 4, 3, 3, 28, 120, 12000, "반짝이는 빵")]
        [TestCase(Bread.Pudding, 0, 1, 1, 6, 10, 0, "반짝이는 빵")]
        [TestCase(Bread.Cookie, 2, 0, 1, 9, 18, 60, "반짝이는 빵")]
        public void RecipeMatchesSource(Bread id, int flour, int milk, int egg, int seconds, int price, int cost, string grade)
        {
            var r = Recipe.Match(new Mix(flour, milk, egg));
            Assert.That(r.Id, Is.EqualTo(id));
            Assert.That(Recipe.Get(id), Is.SameAs(r));
            Assert.That(r.Seconds, Is.EqualTo(seconds));
            Assert.That(r.Price, Is.EqualTo(price));
            Assert.That(r.UnlockCost, Is.EqualTo(cost));
            Assert.That(r.Grade, Is.EqualTo(grade));
        }

        [Test]
        public void ExactlyThreeGradesKeepHiddenDiscoverySeparate()
        {
            Assert.That(Recipe.All.Select(r => r.Grade).Distinct(),
                Is.EquivalentTo(new[] { "폭신한 빵", "달콤한 빵", "반짝이는 빵" }));
            Assert.That(Recipe.All.Where(r => r.Hidden).Select(r => r.Id),
                Is.EquivalentTo(new[] { Bread.Pudding, Bread.Cookie }));
            Assert.That(Recipe.Get(Bread.Pudding).Menu, Is.EqualTo(Bread.Cheese));
            Assert.That(Recipe.Get(Bread.Cookie).Menu, Is.EqualTo(Bread.Croissant));
        }

        [Test]
        public void OnlyValidMixInOpenSlotCanStart()
        {
            var s = new BakeryLoop(Now);
            Assert.That(s.Bake(), Is.False);
            Assert.That(s.Change((Ingredient)99, 1), Is.False);
            Assert.That(s.Change(Ingredient.Flour, -1), Is.False);
            Assert.That(s.Change(Ingredient.Egg, 2), Is.False);
            Assert.That(s.Fill(Bread.Croissant), Is.False);
            Assert.That(s.Fill(Bread.Cheese), Is.True);
            Assert.That(s.Change(Ingredient.Flour, 1), Is.True);
            Assert.That(s.Bake(), Is.False);
            Assert.That(s.Change(Ingredient.Flour, -1), Is.True);
            Assert.That(s.Bake(), Is.True);
            Assert.That(s.Change(Ingredient.Egg, 1), Is.False);
            Assert.That(s.Clear() || s.Fill(Bread.Cheese) || s.Bake() || s.Serve(), Is.False);
        }

        [Test]
        public void ExactBakeDeadlineThenSingleServingAcrossReloads()
        {
            var s = CheeseInOven();
            s.Advance(Now + 3000);
            var resumed = new BakeryLoop(Now + 5999, s.Snapshot());
            Assert.That(resumed.BakeSeconds, Is.EqualTo(1));
            Assert.That(resumed.Serve(), Is.False);
            resumed.Advance(Now + 6000);
            Assert.That(resumed.Ready && resumed.First && resumed.Discovered(Bread.Cheese), Is.True);
            var ready = new BakeryLoop(Now + 6001, resumed.Snapshot());
            Assert.That(ready.First && ready.Serve(), Is.True);
            Assert.That(ready.Gold, Is.Zero);
            Assert.That(ready.Serve(), Is.False);
            var served = new BakeryLoop(Now + 6002, ready.Snapshot());
            Assert.That(served.Serve(), Is.False);
            Assert.That(served.Fill(Bread.Cheese) && served.Bake(), Is.True);
            served.Advance(Now + 12002);
            Assert.That(served.First, Is.False);
            Assert.That(served.Serve(), Is.True);
            Assert.That(served.Gold, Is.EqualTo(1), "Only the till paid");
        }

        [Test]
        public void HiddenRecipeMustFirstBeBakedByHand()
        {
            var s = new BakeryLoop(Now);
            Assert.That(s.Fill(Bread.Pudding), Is.False);
            s.Change(Ingredient.Egg, 1);
            s.Change(Ingredient.Milk, 1);
            Assert.That(s.Bake(), Is.True);
            var ready = new BakeryLoop(Now + 6000, s.Snapshot());
            Assert.That(ready.First && ready.Serve(), Is.True);
            Assert.That(ready.Fill(Bread.Pudding), Is.True);
            Assert.That(ready.Available(Bread.Cookie), Is.False);
            Assert.That(ready.Unlock(Bread.Cookie), Is.False);
        }

        [TestCase(7999, 0)]
        [TestCase(8000, 1)]
        [TestCase(23999, 2)]
        [TestCase(24000, 3)]
        public void LiveTillTicksOnlyAtBoundaries(int elapsed, int ticks)
        {
            var s = new BakeryLoop(Now);
            s.Advance(Now + elapsed);
            s.Advance(Now + elapsed);
            Assert.That(s.Gold, Is.EqualTo(ticks));
            Assert.That(s.Ticks, Is.EqualTo(ticks));
            Assert.That(s.ClaimIncome(), Is.EqualTo(ticks >= 3));
        }

        [Test]
        public void InvestmentReceiptAndClaimsSurviveQuit()
        {
            var s = FirstPlant();
            var again = new BakeryLoop(Now + 24000, s.Snapshot());
            Assert.That(again.ClaimIncome() || again.BuyPlant() || again.ClaimPlant(), Is.False);
            Assert.That(again.UpgradeCounter(), Is.True);
            Assert.That(again.UpgradeCounter(), Is.False);
            Assert.That(again.Gold, Is.EqualTo(3));
            var last = new BakeryLoop(Now + 24000, again.Snapshot());
            Assert.That(last.Plant && last.CounterUp, Is.True);
            last.Advance(Now + 104000);
            Assert.That(last.Gold, Is.EqualTo(14));
            Assert.That(last.Snapshot().fraction, Is.EqualTo(.76).Within(.00001));
        }

        [Test]
        public void SavingForNextRecipeDoesNotBuyAnythingTwice()
        {
            var s = FirstPlant();
            Assert.That(s.Unlock(Bread.Croissant), Is.False);
            s.Advance(Now + 24000 + 26 * BakeryLoop.TickMs);
            Assert.That(s.Gold, Is.EqualTo(60));
            Assert.That(s.Unlock(Bread.Croissant), Is.True);
            Assert.That(s.Gold, Is.Zero);
            Assert.That(s.CounterUp, Is.False);
            Assert.That(s.Available(Bread.Cookie), Is.True);
            Assert.That(s.Fill(Bread.Cookie), Is.False);
            Assert.That(s.Fill(Bread.Croissant) && s.Bake(), Is.True);
            s.Advance(Now + 24000 + 100 * BakeryLoop.TickMs);
            Assert.That(s.Ready, Is.True);
            Assert.That(s.Unlock(Bread.Croissant) || s.Unlock(Bread.Pudding), Is.False);
        }

        [TestCase(7999, false, 0)]
        [TestCase(8000, false, 1)]
        [TestCase(1799999, false, 224)]
        [TestCase(1800000, true, 225)]
        [TestCase(1800001, true, 225)]
        [TestCase(28800000, true, 2887)]
        [TestCase(72000000, true, 2887)]
        public void OfflineIncomeAndPopupAreSeparate(int elapsed, bool popup, int coins)
        {
            var s = new BakeryLoop(Now + elapsed, new BakeryLoop(Now).Snapshot());
            Assert.That(s.Away.Visible, Is.EqualTo(popup));
            Assert.That(s.Gold, Is.EqualTo(coins));
            Assert.That(s.Ticks, Is.Zero);
            if (elapsed >= 28800000)
            {
                Assert.That(s.Away.AverageClean, Is.EqualTo(18.75).Within(.00001));
                Assert.That(s.Away.Seconds, Is.EqualTo(28800));
            }
            s.Resume(Now + elapsed);
            Assert.That(s.Away.Visible, Is.False);
            Assert.That(s.Gold, Is.EqualTo(coins));
        }

        [Test]
        public void ClockRegressionAndStaleSnapshotsCannotAwardAgain()
        {
            var s = new BakeryLoop(Now);
            s.Advance(Now + 8600);
            var snapshot = s.Snapshot();
            var loaded = new BakeryLoop(Now - 1000, snapshot);
            snapshot.gold = 999;
            loaded.Advance(Now + 15999);
            Assert.That(loaded.Gold, Is.EqualTo(1));
            loaded.Advance(Now + 16000);
            Assert.That(loaded.Gold, Is.EqualTo(2));
            Assert.That(loaded.Ticks, Is.EqualTo(2));
        }

        [Test]
        public void InvalidStateCannotSelectAnUnknownRecipe()
        {
            var s = new BakeryLoop(Now, new BakerySave { lastMs = Now, mix = new Mix(9, -1, 5),
                gold = -5, tickMs = 8000, batch = (Bread)80, fraction = double.NaN, clean = double.NaN });
            Assert.That(s.Batch, Is.Null);
            Assert.That(s.Ingredients.Matches(default), Is.True);
            Assert.That(s.Bake(), Is.False);
            s.Advance(Now + 8000);
            Assert.That(s.Gold, Is.EqualTo(1));
            Assert.Throws<NotSupportedException>(() => new BakeryLoop(Now, new BakerySave { version = 2 }));
        }
    }
}
