using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Issue #4 §2 boundary table for cheese bread (T = 6 s).
    public sealed class GradingCoreTests
    {
        [TestCase(4199, BakeGrade.Raw)]
        [TestCase(4200, BakeGrade.Under)]
        [TestCase(5699, BakeGrade.Under)]
        [TestCase(5700, BakeGrade.Perfect)]
        [TestCase(6300, BakeGrade.Perfect)]
        [TestCase(6301, BakeGrade.Over)]
        [TestCase(6899, BakeGrade.Over)]
        [TestCase(6900, BakeGrade.Burnt)]
        public void CheeseBreadBoundaries(int ms, BakeGrade grade) =>
            Assert.That(Grading.Of(ms, Recipe.Get(Bread.Cheese).Seconds), Is.EqualTo(grade));

        [TestCase(Bread.Cheese, 6, 5700, 6300, 6900)]
        [TestCase(Bread.Croissant, 9, 8550, 9450, 10350)]
        [TestCase(Bread.Melon, 12, 11400, 12600, 13800)]
        [TestCase(Bread.Baguette, 16, 15200, 16800, 18400)]
        [TestCase(Bread.Cake, 28, 26600, 29400, 32200)]
        public void RecipeTableMatchesTheIssue(Bread bread, int seconds, int perfectFrom, int perfectTo, int burnt)
        {
            int t = Recipe.Get(bread).Seconds;
            Assert.That(t, Is.EqualTo(seconds));
            Assert.That(Grading.Of(perfectFrom - 1, t), Is.EqualTo(BakeGrade.Under));
            Assert.That(Grading.Of(perfectFrom, t), Is.EqualTo(BakeGrade.Perfect));
            Assert.That(Grading.Of(perfectTo, t), Is.EqualTo(BakeGrade.Perfect));
            Assert.That(Grading.Of(perfectTo + 1, t), Is.EqualTo(BakeGrade.Over));
            Assert.That(Grading.Of(burnt - 1, t), Is.EqualTo(BakeGrade.Over));
            Assert.That(Grading.Of(burnt, t), Is.EqualTo(BakeGrade.Burnt));
        }

        [Test]
        public void MultipliersAndTips()
        {
            Assert.That(Grading.Percent(BakeGrade.Raw), Is.EqualTo(40));
            Assert.That(Grading.Percent(BakeGrade.Under), Is.EqualTo(100));
            Assert.That(Grading.Percent(BakeGrade.Perfect), Is.EqualTo(150));
            Assert.That(Grading.Percent(BakeGrade.Over), Is.EqualTo(100));
            Assert.That(Grading.Percent(BakeGrade.Burnt), Is.Zero);
            foreach (BakeGrade g in System.Enum.GetValues(typeof(BakeGrade)))
                Assert.That(Grading.Tipped(g), Is.EqualTo(g == BakeGrade.Perfect));
        }
    }
}
