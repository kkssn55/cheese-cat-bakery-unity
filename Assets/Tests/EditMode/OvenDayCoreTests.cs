using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class OvenDayCoreTests
    {
        static OvenDay Reload(OvenDay day)
        {
            var path = new BakerPath();
            var saved = day.Snapshot(path);
            var copy = OvenDay.Restore(saved, path);
            Assert.That(copy.Phase, Is.EqualTo(day.Phase));
            Assert.That(copy.Sales, Is.EqualTo(day.Sales));
            Assert.That(copy.Hearts, Is.EqualTo(day.Hearts));
            Assert.That(copy.Elapsed, Is.EqualTo(day.Elapsed));
            Assert.That(copy.Ticket, Is.EqualTo(day.Ticket));
            return copy;
        }

        static OvenDay Bake(OvenDay d, bool fan)
        {
            Assert.That(d.Use(Station.Counter), Is.False);
            Assert.That(d.Use(Station.Board));
            Assert.That(d.Use(Station.Board), Is.False);
            d.Advance(OvenDay.KneadMs - 1);
            Assert.That(d.Phase, Is.EqualTo(Service.Kneading));
            d = Reload(d);
            d.Advance(1);
            Assert.That(d.Carrying);
            Assert.That(d.Use(Station.Hearth));
            Assert.That(d.Use(Station.Hearth), Is.False);
            if (fan)
            {
                d.Advance(OvenDay.FanGapMs);
                Assert.That(d.Use(Station.Hearth));
                Assert.That(Reload(d).Use(Station.Hearth), Is.False);
                Assert.That(d.Elapsed, Is.EqualTo(OvenDay.FanGapMs + d.BakeMs/4));
            }
            d.Advance(d.RemainingMs - 1);
            Assert.That(d.Phase, Is.EqualTo(Service.Baking));
            d = Reload(d);
            d.Advance(1);
            Assert.That(d.Phase, Is.EqualTo(Service.Baked));
            return d;
        }

        [TestCase(1,6000)]
        [TestCase(2,9000)]
        [TestCase(3,28000)]
        public void EarlyGaugeTimeSurvivesReloadBeforeFirstFan(int shift, int bakeMs)
        {
            var day = OvenDay.Restore(new DaySave { day = shift },new BakerPath());
            Assert.That(day.Use(Station.Board));
            day.Advance(OvenDay.KneadMs);
            Assert.That(day.Use(Station.Hearth));
            day.Advance(730);
            day = Reload(day);
            Assert.That(day.Phase, Is.EqualTo(Service.Baking));
            Assert.That(day.BakeMs, Is.EqualTo(bakeMs));
            Assert.That(day.RemainingMs, Is.EqualTo(bakeMs-730));
            Assert.That(day.CanFan, Is.False);
            day.Advance(OvenDay.FanGapMs-730);
            Assert.That(day.CanFan && day.Use(Station.Hearth));
            Assert.That(Reload(day).RemainingMs, Is.EqualTo(bakeMs-bakeMs/4-OvenDay.FanGapMs));
        }

        [TestCase(1999,true)]
        [TestCase(2000,true)]
        [TestCase(2001,false)]
        [TestCase(int.MaxValue,false)]
        public void NoSaleUntilHandOffAndNeverPayTwice(int wait, bool golden)
        {
            var d = Bake(new OvenDay(), false);
            d.Advance(wait);
            d = Reload(d);
            Assert.That(d.Use(Station.Hearth));
            Assert.That(d.Golden, Is.EqualTo(golden));
            Assert.That(d.Sales, Is.Zero);
            Assert.That(Reload(d).Use(Station.Hearth), Is.False);
            Assert.That(d.Use(Station.Counter));
            Assert.That(d.Use(Station.Counter), Is.False);
            d.Advance(OvenDay.ServeMs - 1);
            d = Reload(d);
            Assert.That(d.Sales, Is.Zero);
            d.Advance(1);
            Assert.That(d.Hearts, Is.EqualTo(golden ? 1 : 0));
            Assert.That(d.Sales, Is.EqualTo(10));
            d = Reload(d);
            d.Advance(int.MaxValue);
            Assert.That(d.Order, Is.EqualTo(1));
            Assert.That(d.Sales, Is.EqualTo(10));
            Assert.That(d.Use(Station.Counter), Is.False);
        }

        [Test]
        public void ThreeOrdersEndAShiftAndTomorrowRotatesCustomers()
        {
            var d = new OvenDay();
            Assert.That(d.Tomorrow(), Is.False);
            foreach (var name in new[] { "치즈빵","크루아상","딸기 케이크" })
            {
                Assert.That(d.Ticket.Name, Is.EqualTo(name));
                d = Bake(d,true);
                Assert.That(d.Use(Station.Hearth));
                Assert.That(d.Use(Station.Counter));
                d.Advance(OvenDay.ServeMs+OvenDay.CheerMs);
                d = Reload(d);
            }
            Assert.That(d.Closed);
            Assert.That(d.Sales, Is.EqualTo(148));
            Assert.That(d.Best, Is.EqualTo(3));
            Assert.That(d.Use(Station.Board), Is.False);
            Assert.That(d.Tomorrow());
            Assert.That(d.Tomorrow(), Is.False);
            Assert.That(d.Sales, Is.Zero);
            Assert.That(d.Day, Is.EqualTo(2));
            Assert.That(Reload(d).Best, Is.EqualTo(3));
            Assert.That(d.Ticket.Id, Is.EqualTo(Bread.Croissant));
        }

        [Test]
        public void CorruptOrForeignSavesCannotAwardSales()
        {
            foreach (var bad in new[] { null, new DaySave { version = 0 }, new DaySave { order = int.MaxValue },
                new DaySave { order = 1, phase = Service.Closed }, new DaySave { phase = (Service)999 },
                new DaySave { phase = Service.Serving, elapsed = int.MaxValue }, new DaySave { hearts = 2 } })
            {
                var d = OvenDay.Restore(bad, new BakerPath());
                Assert.That(d.Phase, Is.EqualTo(Service.Order));
                Assert.That(d.Sales, Is.Zero);
                Assert.That(d.Hearts, Is.Zero);
            }
        }

        [Test]
        public void BoardToCounterCanBePlayedUsingOnlyPhysicalArrivals()
        {
            var d = new OvenDay();
            var path = new BakerPath();
            foreach (var s in new[] { Station.Board, Station.Hearth, Station.Hearth, Station.Counter })
            {
                path.Approach(s);
                for (int i = 0; path.Travelling && i < 250; i++)
                {
                    d.Advance(20);
                    var arrived = path.Advance(.02f);
                    if (arrived != Station.None) Assert.That(d.Use(arrived));
                }
                if (d.Phase == Service.Kneading) d.Advance(OvenDay.KneadMs);
                if (d.Phase == Service.Baking) d.Advance(d.BakeMs);
            }
            d.Advance(OvenDay.ServeMs);
            Assert.That(d.Sales, Is.EqualTo(10));
        }
    }
}
