using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Issue #14: the second and third guests of the queue are drawn in the shop.
    public sealed class WaitingLineCoreTests
    {
        static Guest G(int look, int bread = 1, int count = 1) => new Guest { look = look, bread = bread, count = count };

        static float Gap(int a, int b) => (float)Math.Sqrt(Math.Pow(WaitingLine.PlaceX[a] - WaitingLine.PlaceX[b], 2) +
            Math.Pow(WaitingLine.PlaceZ[a] - WaitingLine.PlaceZ[b], 2));

        // Distance from a point to the straight walk between two places.
        static float FromWalk(float px, float pz, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az;
            float t = Math.Max(0, Math.Min(1, ((px - ax) * dx + (pz - az) * dz) / (dx * dx + dz * dz)));
            float x = ax + t * dx - px, z = az + t * dz - pz;
            return (float)Math.Sqrt(x * x + z * z);
        }

        static void Settle(WaitingLine line, int frames = 400)
        {
            for (int i = 0; i < frames; i++) line.Advance(1f / 30);
        }

        [Test]
        public void PlacesKeepTheirDistance()
        {
            Assert.That(WaitingLine.Places, Is.EqualTo(OvenDay.MaxQueue));
            Assert.That((WaitingLine.PlaceX[0], WaitingLine.PlaceZ[0]), Is.EqualTo((WaitingLine.CounterX, WaitingLine.CounterZ)));
            for (int a = 0; a < WaitingLine.Places; a++)
            {
                // Off the baker's floor, which ends at the counter.
                Assert.That(BakerPath.Inside(WaitingLine.PlaceX[a], WaitingLine.PlaceZ[a]), Is.False, "place " + a);
                for (int b = a + 1; b < WaitingLine.Places; b++)
                    Assert.That(Gap(a, b), Is.GreaterThanOrEqualTo(WaitingLine.Spacing), $"places {a} and {b}");
            }
            // A new third guest comes in from the door to place 2 while place 1 waits.
            Assert.That(FromWalk(WaitingLine.PlaceX[1], WaitingLine.PlaceZ[1], WaitingLine.DoorX, WaitingLine.DoorZ,
                WaitingLine.PlaceX[2], WaitingLine.PlaceZ[2]), Is.GreaterThanOrEqualTo(WaitingLine.Spacing));
        }

        [Test]
        public void TheServedGuestLeavesClearOfTheLine()
        {
            WaitingLine.Leave(0, out float x, out float z);
            Assert.That((x, z), Is.EqualTo((WaitingLine.CounterX, WaitingLine.CounterZ)));
            WaitingLine.Leave(1, out x, out z);
            Assert.That((x, z), Is.EqualTo((WaitingLine.DoorX, WaitingLine.DoorZ)));
            WaitingLine.Leave(float.NaN, out x, out z);
            Assert.That(float.IsNaN(x) || float.IsNaN(z), Is.False);
            float closest = float.MaxValue, lastZ = WaitingLine.CounterZ;
            for (int i = 1; i <= 1000; i++)
            {
                WaitingLine.Leave(i / 1000f, out x, out z);
                // Always away from the viewer, towards the door, and never through the counter.
                Assert.That(z, Is.LessThan(lastZ));
                Assert.That(BakerPath.Inside(x, z), Is.False);
                lastZ = z;
                for (int place = 1; place < WaitingLine.Places; place++)
                    closest = Math.Min(closest, (float)Math.Sqrt(Math.Pow(WaitingLine.PlaceX[place] - x, 2) +
                        Math.Pow(WaitingLine.PlaceZ[place] - z, 2)));
            }
            Assert.That(closest, Is.GreaterThanOrEqualTo(.95f * WaitingLine.Spacing));
        }

        [Test]
        public void NewGuestsWalkInAndFaceTheCounter()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0) });
            Assert.That(line.HeadFromDoor);
            Assert.That(line.Walkers, Is.Empty);
            line.Sync(new[] { G(0), G(1) });
            Assert.That(line.HeadFromDoor, Is.False);
            var w = line.Walkers.Single();
            Assert.That((w.Place, w.Look, w.X, w.Z), Is.EqualTo((1, 1, WaitingLine.DoorX, WaitingLine.DoorZ)));
            float maxError = 0;
            for (int i = 0; i < 600; i++)
            {
                float x = w.X, z = w.Z;
                line.Advance(1f / 30);
                if (!w.Moving) continue;
                float step = BakerPath.Heading(w.X - x, w.Z - z);
                maxError = Math.Max(maxError, Math.Abs(BakerPath.Delta(w.Yaw, step)));
            }
            Assert.That(maxError, Is.LessThanOrEqualTo(Acceptance.MaxHeadingErrorDegrees));
            Assert.That((w.X, w.Z), Is.EqualTo((WaitingLine.PlaceX[1], WaitingLine.PlaceZ[1])));
            Assert.That(w.Moving, Is.False);
            Assert.That(w.Standing);
            Assert.That(w.Yaw, Is.EqualTo(WaitingLine.StandYaw));
        }

        [Test]
        public void TheNextGuestWalksToTheCounterAndTheLineMovesUp()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0) });
            line.Sync(new[] { G(0), G(1) });
            line.Sync(new[] { G(0), G(1), G(2) });
            Settle(line);
            int version = line.HeadVersion;
            var second = line.Walkers.Single(w => w.Look == 1);
            var third = line.Walkers.Single(w => w.Look == 2);
            Assert.That((second.Place, third.Place), Is.EqualTo((1, 2)));

            // The first guest is served and leaves.
            line.Sync(new[] { G(1), G(2) });
            Assert.That(line.HeadVersion, Is.EqualTo(version + 1));
            Assert.That(line.HeadFromDoor, Is.False);
            Assert.That(line.HeadWalking);
            Assert.That((second.Place, third.Place), Is.EqualTo((0, 1)));
            Assert.That((second.X, second.Z), Is.EqualTo((WaitingLine.PlaceX[1], WaitingLine.PlaceZ[1])));
            Assert.That(second.Standing || third.Standing, Is.False);
            // A sync in the middle of the walk keeps it going. The guest behind waits until the counter
            // guest has arrived, so the two never come close.
            line.Advance(.2f);
            line.Sync(new[] { G(1), G(2) });
            Assert.That(line.HeadWalking);
            Assert.That(line.HeadVersion, Is.EqualTo(version + 1));
            Assert.That((third.X, third.Z), Is.EqualTo((WaitingLine.PlaceX[2], WaitingLine.PlaceZ[2])));
            float closest = float.MaxValue;
            for (int i = 0; i < 400; i++)
            {
                line.Advance(1f / 30);
                if (line.HeadWalking)
                    closest = Math.Min(closest, (float)Math.Sqrt(Math.Pow(second.X - third.X, 2) + Math.Pow(second.Z - third.Z, 2)));
                else
                    closest = Math.Min(closest, (float)Math.Sqrt(Math.Pow(WaitingLine.CounterX - third.X, 2) +
                        Math.Pow(WaitingLine.CounterZ - third.Z, 2)));
            }
            Assert.That(closest, Is.GreaterThanOrEqualTo(.95f * WaitingLine.Spacing));
            Assert.That(line.HeadWalking, Is.False);
            Assert.That(line.Walkers.Single(), Is.SameAs(third));
            Assert.That((third.X, third.Z, third.Standing), Is.EqualTo((WaitingLine.PlaceX[1], WaitingLine.PlaceZ[1], true)));
        }

        [Test]
        public void AGuestWhoArrivesDuringTheHandOverWaitsTheirTurn()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0) });
            line.Sync(new[] { G(0), G(1) });
            line.Sync(new[] { G(0), G(1), G(2) });
            Settle(line);
            // The first guest leaves and a fourth walks in at the same moment.
            line.Sync(new[] { G(1), G(2), G(0, 2) });
            var late = line.Walkers.Single(w => w.Bread == 2);
            Assert.That((late.Place, late.X, late.Z), Is.EqualTo((2, WaitingLine.DoorX, WaitingLine.DoorZ)));
            float closest = float.MaxValue;
            int walking = 0;
            for (int i = 0; i < 900; i++)
            {
                line.Advance(1f / 30);
                walking = Math.Max(walking, line.Walkers.Count(w => w.Moving));
                var all = line.Walkers.Select(w => (w.X, w.Z)).ToList();
                if (!line.HeadWalking) all.Add((WaitingLine.CounterX, WaitingLine.CounterZ));
                for (int a = 0; a < all.Count; a++)
                    for (int b = a + 1; b < all.Count; b++)
                        closest = Math.Min(closest, (float)Math.Sqrt(Math.Pow(all[a].X - all[b].X, 2) + Math.Pow(all[a].Z - all[b].Z, 2)));
            }
            Assert.That(walking, Is.EqualTo(1));
            Assert.That(closest, Is.GreaterThanOrEqualTo(.95f * WaitingLine.Spacing));
            Assert.That(line.Walkers.Count, Is.EqualTo(2));
            Assert.That(line.Walkers.All(w => w.Standing));
            Assert.That((late.X, late.Z), Is.EqualTo((WaitingLine.PlaceX[2], WaitingLine.PlaceZ[2])));
        }

        [Test]
        public void ArrivalsKeepClearOfTheGuestAtTheCounter()
        {
            // The walk to place 1 comes round by the right wall; the walk to place 2 goes straight.
            Assert.That(WaitingLine.EntryZ, Is.GreaterThan(WaitingLine.PlaceZ[2]).And.LessThan(WaitingLine.PlaceZ[1]));
            foreach (int place in new[] { 1, 2 })
            {
                var line = new WaitingLine();
                var queue = new List<Guest> { G(0) };
                line.Sync(queue);
                for (int p = 1; p <= place; p++)
                {
                    queue.Add(G(p));
                    line.Sync(queue.ToArray());
                    if (p < place) Settle(line);
                }
                var w = line.Walkers.Single(x => x.Place == place);
                float closest = float.MaxValue;
                for (int i = 0; i < 600; i++)
                {
                    line.Advance(1f / 30);
                    closest = Math.Min(closest, (float)Math.Sqrt(Math.Pow(WaitingLine.CounterX - w.X, 2) +
                        Math.Pow(WaitingLine.CounterZ - w.Z, 2)));
                    foreach (var other in line.Walkers)
                        if (other != w)
                            closest = Math.Min(closest, (float)Math.Sqrt(Math.Pow(other.X - w.X, 2) + Math.Pow(other.Z - w.Z, 2)));
                }
                Assert.That(closest, Is.GreaterThanOrEqualTo(.95f * WaitingLine.Spacing), "place " + place);
                Assert.That((w.X, w.Z, w.Moving), Is.EqualTo((WaitingLine.PlaceX[place], WaitingLine.PlaceZ[place], false)));
            }
        }

        [Test]
        public void AGuestWhoGivesUpLeavesTheLine()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0) });
            line.Sync(new[] { G(0), G(1, 2) });
            line.Sync(new[] { G(0), G(1, 2), G(2, 3) });
            Settle(line);
            int version = line.HeadVersion;
            var third = line.Walkers.Single(w => w.Look == 2);
            line.Sync(new[] { G(0), G(2, 3) });
            Assert.That(line.HeadVersion, Is.EqualTo(version));
            Assert.That(line.Walkers.Single(), Is.SameAs(third));
            Assert.That(third.Place, Is.EqualTo(1));
            // Same look, different order: a new guest, not the one who left.
            line.Sync(new[] { G(0), G(2, 3), G(1, 1) });
            Assert.That(line.Walkers.Count, Is.EqualTo(2));
            Assert.That(line.Walkers[1].X, Is.EqualTo(WaitingLine.DoorX));
        }

        // Every frame of a way in or out: whoever moves looks where they go, nobody turns or strides all
        // at once, and paws only step while the body goes somewhere.
        static void Follow(Func<float, WaitingLine.Caller> way, int frames)
        {
            var last = way(0);
            for (int i = 1; i <= frames; i++)
            {
                var now = way(i / (float)frames);
                float dx = now.X - last.X, dz = now.Z - last.Z, step = (float)Math.Sqrt(dx * dx + dz * dz);
                if (step * frames / WaitingLine.ArriveSeconds > .05f)
                {
                    Assert.That(Math.Abs(BakerPath.Delta(now.Yaw, BakerPath.Heading(dx, dz))),
                        Is.LessThanOrEqualTo(Acceptance.MaxHeadingErrorDegrees), "frame " + i);
                    Assert.That(Math.Max(now.Stride, last.Stride), Is.GreaterThan(0), "slides at frame " + i);
                }
                Assert.That(step, Is.LessThan(.15f), "jumps at frame " + i);
                Assert.That(Math.Abs(BakerPath.Delta(last.Yaw, now.Yaw)), Is.LessThan(40), "spins at frame " + i);
                Assert.That(Math.Abs(now.Stride - last.Stride), Is.LessThan(.3f), "frame " + i);
                Assert.That(Math.Abs(now.Attention - last.Attention), Is.LessThan(.3f), "frame " + i);
                last = now;
            }
        }

        [Test]
        public void TheGuestAtTheCounterWalksInTurnsAndWalksOut()
        {
            var door = WaitingLine.Arrive(0);
            Assert.That((door.X, door.Z, door.Stride, door.Attention), Is.EqualTo((WaitingLine.DoorX, WaitingLine.DoorZ, 0f, 0f)));
            var there = WaitingLine.Arrive(1);
            Assert.That((there.X, there.Z, there.Stride, there.Attention),
                Is.EqualTo((WaitingLine.CounterX, WaitingLine.CounterZ, 0f, 1f)));
            Assert.That(there.Yaw, Is.EqualTo(WaitingLine.CounterYaw).Within(.001f));
            // Between the counter on their left and the viewer: the order is heard and the face is seen.
            Assert.That(there.Yaw, Is.InRange(-75, -30));
            Follow(WaitingLine.Arrive, 48);

            // The way out begins as the guest stood, with a turn on the spot.
            var served = WaitingLine.Depart(0);
            Assert.That((served.X, served.Z, served.Stride, served.Attention),
                Is.EqualTo((there.X, there.Z, there.Stride, there.Attention)));
            Assert.That(served.Yaw, Is.EqualTo(WaitingLine.CounterYaw).Within(.001f));
            var turned = WaitingLine.Depart(WaitingLine.Departs);
            Assert.That((turned.X, turned.Z, turned.Stride), Is.EqualTo((there.X, there.Z, 0f)));
            Follow(WaitingLine.Depart, 48);
            var gone = WaitingLine.Depart(1);
            Assert.That((gone.X, gone.Z, gone.Stride), Is.EqualTo((WaitingLine.DoorX, WaitingLine.DoorZ, 0f)));
        }

        [Test]
        public void StepsAndLooksOfTheLineComeAndGoWithoutAJump()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0) });
            line.Sync(new[] { G(0), G(1) });
            line.Sync(new[] { G(0), G(1), G(2) });
            var before = line.Walkers.ToDictionary(w => w, w => (w.Stride, w.Attention));
            void Go(int frames)
            {
                for (int i = 0; i < frames; i++)
                {
                    line.Advance(1f / 30);
                    foreach (var w in line.Walkers)
                    {
                        Assert.That(w.Stride, Is.InRange(0, 1));
                        Assert.That(w.Attention, Is.InRange(0, 1));
                        Assert.That(Math.Abs(w.Stride - before[w].Stride), Is.LessThan(.24f));
                        Assert.That(Math.Abs(w.Attention - before[w].Attention), Is.LessThan(.14f));
                        before[w] = (w.Stride, w.Attention);
                    }
                }
            }
            Go(400);
            // Whoever stands is at exactly 0 steps, so the habits of waiting come out, and looks at the counter.
            Assert.That(line.Walkers.All(w => w.Standing && w.Stride == 0 && w.Attention == 1));

            // Moving up, the first in line ends in the very pose of a guest at the counter.
            var next = line.Walkers.Single(w => w.Place == 1);
            line.Sync(new[] { G(1), G(2) });
            int walking = 0;
            for (; line.HeadWalking && walking < 200; walking++) Go(1);
            Assert.That(walking, Is.InRange(20, 90));
            var there = WaitingLine.Arrive(1);
            Assert.That((next.X, next.Z, next.Stride, next.Attention), Is.EqualTo((there.X, there.Z, there.Stride, there.Attention)));
            Assert.That(next.Yaw, Is.EqualTo(there.Yaw).Within(.001f));
        }

        [Test]
        public void ANewRoundEmptiesTheLine()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0), G(1), G(2) });
            Assert.That(line.Walkers.Count, Is.EqualTo(2));
            int version = line.HeadVersion;
            line.Sync(new List<Guest>());
            Assert.That(line.Walkers, Is.Empty);
            Assert.That(line.HeadVersion, Is.EqualTo(version + 1));
            line.Sync(new[] { G(1) });
            Assert.That(line.HeadFromDoor);
            Assert.That(line.HeadVersion, Is.EqualTo(version + 2));
        }

        [Test]
        public void IgnoresBadSteps()
        {
            var line = new WaitingLine();
            line.Sync(new[] { G(0), G(1) });
            var w = line.Walkers.Single();
            line.Advance(float.NaN);
            line.Advance(-1);
            line.Advance(0);
            Assert.That((w.X, w.Z), Is.EqualTo((WaitingLine.DoorX, WaitingLine.DoorZ)));
            line.Sync(null);
            Assert.That(line.Walkers, Is.Empty);
        }
    }
}
