using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class OrderCoreTests
    {
        [Test]
        public void ServeOnlyAfterBakingAndOnlyOnce()
        {
            var shift = new OrderShift(true);
            Assert.That(shift.Ticket.Id, Is.EqualTo(Bread.Cheese));
            Assert.That(shift.Tap(-1) || shift.Tap(2), Is.False);
            Assert.That(shift.Tap(0) && shift.Tap(1), Is.True);
            shift.Advance(5999);
            Assert.That(shift.WaitSeconds(0), Is.EqualTo(1));
            Assert.That(shift.Tap(0), Is.False);
            Assert.That(shift.Score, Is.Zero);
            shift.Advance(6000);
            Assert.That(shift.Tap(0), Is.True);
            Assert.That(shift.Tap(0), Is.False);
            Assert.That(shift.Score, Is.EqualTo(1));
            Assert.That(shift.Tap(1), Is.True);
            Assert.That(shift.Orders, Is.EqualTo(1));
            Assert.That(shift.Score, Is.EqualTo(4));
            Assert.That(shift.Ticket.Id, Is.EqualTo(Bread.Croissant));
            Assert.That(shift.Tap(0), Is.True);
            Assert.That(shift.WaitSeconds(0), Is.EqualTo(9));
        }

        [Test]
        public void MissOnlyClearsTheOverdueOvenAndCombo()
        {
            var shift = new OrderShift(false);
            shift.Tap(0);
            shift.Advance(500);
            shift.Tap(1);
            shift.Advance(7999);
            Assert.That(shift.Tap(0), Is.True);
            Assert.That(shift.Combo, Is.EqualTo(1));
            shift.Advance(8500);
            Assert.That(shift.Missed, Is.EqualTo(1));
            Assert.That(shift.Combo, Is.Zero);
            Assert.That(shift.Score, Is.EqualTo(1));
            Assert.That(shift.Tap(1), Is.True);
            shift.Advance(14500);
            Assert.That(shift.Tap(1), Is.True);
            Assert.That(shift.Score, Is.EqualTo(4));
            Assert.That(shift.Ticket.Id, Is.EqualTo(Bread.Cheese));
        }

        [Test]
        public void ComboAndOrderBonusHaveSeparateBoundaries()
        {
            var shift = new OrderShift(false);
            for (int i = 1; i <= 4; i++)
            {
                shift.Tap(0);
                shift.Tap(1);
                shift.Advance(6000 * i);
                shift.Tap(0);
                if (i == 4) Assert.That(shift.Score, Is.EqualTo(13));
                shift.Tap(1);
            }
            Assert.That(shift.Combo, Is.EqualTo(8));
            Assert.That(shift.Score, Is.EqualTo(17));
        }

        [Test]
        public void DeadlineCannotBeRolledBackOrConvertedToCurrency()
        {
            var loop = new BakeryLoop(0);
            loop.Fill(Bread.Cheese);
            loop.Bake();
            var shift = new OrderShift(false);
            shift.Tap(0);
            shift.Advance(6000);
            shift.Tap(0);
            loop.Record(shift);
            Assert.That(loop.BestScore, Is.Zero);
            shift.Advance(53999);
            Assert.That(shift.Tap(0), Is.True);
            shift.Advance(60000);
            shift.Advance(59999);
            Assert.That(shift.Ended && !shift.Tap(0), Is.True);
            loop.Record(shift);
            loop.Record(shift);
            loop.Advance(60000);
            var loaded = new BakeryLoop(60000, loop.Snapshot());
            Assert.That(loaded.BestScore, Is.EqualTo(1));
            Assert.That(loaded.Gold, Is.EqualTo(7));
            Assert.That(loaded.Ready, Is.True);
            Assert.That(loaded.Serve(), Is.True);
            Assert.That(loaded.Gold, Is.EqualTo(7));
        }

        [Test]
        public void DoNotIssueImpossibleTicket()
        {
            var shift = new OrderShift(true);
            shift.Advance(54000);
            Assert.That(shift.Ended, Is.True);
            Assert.That(shift.CanStart(1), Is.False);
        }
    }
}
