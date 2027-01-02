using NUnit.Framework;
using UnityEngine;

namespace CheeseCat.Tests
{
    // Deliberately omit the new fields. A newly serialized ShopBook cannot test
    // how the Unity reader initializes absent arrays, timestamps and receipts.
    public sealed class ShopReturnSaveTests
    {
        const string FirstDay = @"{
            ""version"":1,""day"":1,""opening"":40,""cash"":35,""materials"":5,
            ""stock"":[0,1,0,0,0,0,0,0,0],""made"":[0,1,0,0,0,0,0,0,0],
            ""sold"":[0,0,0,0,0,0,0,0,0],""takings"":[0,0,0,0,0,0,0,0,0],
            ""price"":[0,0,1,0,0,0,0,0,0],""featured"":1,""pinned"":1,""portions"":1,""hours"":1";

        [TestCase(false)]
        [TestCase(true)]
        public void ReadOldV1WithAndWithoutTheContinuousExtension(bool automatic)
        {
            const string live = @",""continuous"":true,""automatic"":true,
                ""targets"":[0,3,2,0,0,0,0,0,0],""carried"":[0,0,0,0,0,0,0,0,0]";
            string json = FirstDay + (automatic ? live : "") + "}";
            var raw = JsonUtility.FromJson<ShopBook>(json);
            Assert.That(BakeryBusiness.TryRestore(raw, out var s));
            s.StartService();
            var run = new ShopRun(s);
            const long start = 2200000000L;
            Assert.That(run.ResumeShop(start), Is.False);
            Assert.That(s.Automatic, Is.EqualTo(automatic));
            Assert.That(s.Stock(Bread.Cheese), Is.EqualTo(1));
            Assert.That(s.PriceLevel(Bread.Croissant), Is.EqualTo(1));
            Assert.That(s.Cash, Is.EqualTo(35));
            Assert.That(s.Mission.Progress, Is.Zero);
            run.Checkpoint(start);
            Assert.That(run.ResumeShop(start + 1800));
            string saved = JsonUtility.ToJson(s.Snapshot());
            Assert.That(BakeryBusiness.TryRestore(JsonUtility.FromJson<ShopBook>(saved), out var loaded));
            Assert.That(loaded.SavedUtc, Is.EqualTo(start + 1800));
            Assert.That(loaded.ReturnSlip.Pending);
            Assert.That(loaded.ReturnSlip.Automatic, Is.EqualTo(automatic));
            Assert.That(loaded.ReturnSlip.sold > 0, Is.EqualTo(automatic));
            Assert.That(new ShopRun(loaded).ResumeShop(start + 1800), Is.False);
            Assert.That(loaded.Cash, Is.EqualTo(s.Cash));
        }
    }
}
