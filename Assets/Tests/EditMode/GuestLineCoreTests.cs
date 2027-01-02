using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class GuestLineCoreTests
    {
        const int Last = BakeryBusiness.Visit + BakeryBusiness.Patience;

        static float Apart(GuestLine.Spot a, GuestLine.Spot b) =>
            (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        [Test]
        public void EveryoneHasMovedUpBeforeTheTillCanSell()
        {
            for (int t = GuestLine.InLine; t <= Last; t += 10)
            {
                var till = GuestLine.At(0, t);
                Assert.That((till.X, till.Z), Is.EqualTo((GuestLine.TillX, GuestLine.TillZ)));
                for (int place = 0; place < GuestLine.Places; place++)
                {
                    var spot = GuestLine.At(place, t);
                    Assert.That(spot.Shown);
                    Assert.That(spot.Yaw, Is.EqualTo(GuestLine.Stand).Within(.001f));
                    Assert.That(spot.Pace, Is.Zero);
                }
            }
            // A restock for a waiting guest takes the visit back this far. Nobody may start walking again.
            Assert.That(GuestLine.InLine, Is.LessThanOrEqualTo(BakeryBusiness.Visit - BakeryBusiness.Restock));
        }

        // The served guest walks out while the clock is negative. The next visit starts where it ended.
        [Test]
        public void TheLineHoldsStillWhileTheServedGuestLeavesAndMovesUpFromThere()
        {
            for (int t = -BakeryBusiness.Exit; t < 0; t += 40)
            {
                Assert.That(GuestLine.At(0, t).Shown, Is.False);
                for (int place = 1; place < GuestLine.Places; place++)
                {
                    var spot = GuestLine.At(place, t);
                    Assert.That(spot.Shown && spot.Pace == 0);
                    var next = GuestLine.At(place - 1, 0);
                    Assert.That(Apart(spot, next), Is.LessThan(.001f));
                    Assert.That(next.Yaw, Is.EqualTo(spot.Yaw).Within(.001f));
                }
            }
            Assert.That(GuestLine.At(2, 0).Shown, Is.False);
            Assert.That(GuestLine.At(-1, 100).Shown || GuestLine.At(3, 100).Shown, Is.False);
            var door = GuestLine.At(2, GuestLine.ComesIn);
            Assert.That((door.X, door.Z), Is.EqualTo((WaitingLine.DoorX, WaitingLine.DoorZ)));
        }

        [Test]
        public void NobodySlidesJumpsOrSpins()
        {
            const int step = 10;
            for (int place = 0; place < GuestLine.Places; place++)
            {
                float fastest = 0;
                for (int t = 0; t < BakeryBusiness.Visit + 200; t += step)
                {
                    GuestLine.Spot a = GuestLine.At(place, t), b = GuestLine.At(place, t + step);
                    if (!a.Shown) continue;
                    float dx = b.X - a.X, dz = b.Z - a.Z, moved = Apart(a, b);
                    fastest = Math.Max(fastest, moved * 1000 / step);
                    float turned = Math.Abs(BakerPath.Delta(a.Yaw, b.Yaw));
                    Assert.That(turned, Is.LessThan(9), $"Place {place} at {t}");
                    Assert.That(b.Steps, Is.GreaterThanOrEqualTo(a.Steps));
                    if (moved < .0001f) continue;
                    float error = BakerPath.Delta(b.Yaw, BakerPath.Heading(-dx, dz));
                    Assert.That(Acceptance.HeadingMatches(error), $"Place {place} at {t}: {error:F1}");
                }
                Assert.That(fastest, Is.InRange(.8f, 3.4f), $"Place {place}");
            }
        }

        [Test]
        public void GuestsKeepClearOfEachOtherTheCounterAndTheFlowers()
        {
            float closest = float.MaxValue;
            for (int t = 0; t < BakeryBusiness.Visit + 200; t += 10)
                for (int a = 0; a < GuestLine.Places; a++)
                {
                    var spot = GuestLine.At(a, t);
                    if (!spot.Shown) continue;
                    Assert.That(spot.X, Is.InRange(3.2f, 4.3f), $"Place {a} at {t}"); // Counter edge 2.7, pot edge 4.67.
                    for (int b = a + 1; b < GuestLine.Places; b++)
                        if (GuestLine.At(b, t).Shown) closest = Math.Min(closest, Apart(spot, GuestLine.At(b, t)));
                }
            Assert.That(closest, Is.GreaterThan(.75f));
        }
    }
}
