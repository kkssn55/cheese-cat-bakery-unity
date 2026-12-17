using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class BakerPathCoreTests
    {
        [TestCase(Station.Board, BakerPath.BoardX, BakerPath.BoardZ, -90)]
        [TestCase(Station.Hearth, BakerPath.OvenX, BakerPath.OvenZ, 129.3669f)]
        [TestCase(Station.Counter, BakerPath.CounterX, BakerPath.CounterZ, 90)]
        public void BothSidesOfRugReachEachPadWithoutCuttingThroughFurniture(Station goal, float x, float z, float yaw)
        {
            foreach (var hz in new[] { 24, 30, 60, 120 })
            foreach (var side in new[] { BakerPath.RugLeft, BakerPath.RugRight })
            {
                var path = new BakerPath();
                path.Restore(side, 2.55f, 170);
                path.Approach(goal);
                int arrivals = 0;
                for (int i = 0; i < hz * 7; i++)
                {
                    var previousX = path.X;
                    var previousZ = path.Z;
                    var arrival = path.Advance(1f/hz);
                    if (arrival != Station.None)
                    {
                        Assert.That(arrival, Is.EqualTo(goal));
                        arrivals++;
                    }
                    Assert.That(BakerPath.Inside(path.X, path.Z));
                    Assert.That(BakerPath.Inside((previousX+path.X)*.5f, (previousZ+path.Z)*.5f));
                    if (!path.Moving) continue;
                    var direction = BakerPath.Heading(path.X-previousX,path.Z-previousZ);
                    Assert.That(Math.Abs(BakerPath.Delta(path.Yaw,direction)), Is.LessThanOrEqualTo(Acceptance.MaxHeadingErrorDegrees));
                }
                Assert.That(arrivals, Is.EqualTo(1));
                Assert.That(path.X, Is.EqualTo(x));
                Assert.That(path.Z, Is.EqualTo(z));
                Assert.That(Math.Abs(BakerPath.Delta(path.Yaw,yaw)), Is.LessThan(Acceptance.MaxArrivalErrorExclusive));
            }
        }

        [Test]
        public void DragOrKeySupersedesOldStationAndCannotExitShop()
        {
            var path = new BakerPath();
            path.Approach(Station.Board);
            path.Floor(10, 10);
            for (int i = 0; i < 340; i++) Assert.That(path.Advance(.02f), Is.EqualTo(Station.None));
            Assert.That(path.X, Is.EqualTo(BakerPath.RugRight));
            Assert.That(path.Z, Is.EqualTo(BakerPath.Front));
            path.Approach(Station.Counter);
            for (int i = 0; i < 380; i++)
            {
                Assert.That(path.Advance(.02f,-1,-1), Is.EqualTo(Station.None));
                Assert.That(BakerPath.Inside(path.X,path.Z));
            }
            Assert.That(path.Travelling, Is.False);
            Assert.That(path.X, Is.EqualTo(BakerPath.Left));
            Assert.That(path.Z, Is.EqualTo(BakerPath.Back));
        }

        [Test]
        public void InputsStayFiniteAndOneMoveCannotTeleportAcrossTheRoom()
        {
            var path = new BakerPath();
            path.Restore(float.NaN, 0, float.NaN);
            path.Floor(float.PositiveInfinity, float.NegativeInfinity);
            path.Advance(float.NaN);
            Assert.That(path.Travelling, Is.False);
            path.Advance(240, 0, 1);
            Assert.That(path.Z, Is.InRange(1.22f,1.29f));
            Assert.That(path.StepTime, Is.GreaterThan(0));
        }
    }
}
