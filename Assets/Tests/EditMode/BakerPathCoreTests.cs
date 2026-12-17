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
        public void ReroutingFromVariedPositionsStillArrivesOnce()
        {
            const int seed = 1017, routes = 5000, stepBudget = 1000;
            var sample = new Random(seed);
            var path = new BakerPath();
            float maxAngle = 0, longest = 0;
            int movingSteps = 0;
            var goals = new[] { Station.Board, Station.Hearth, Station.Counter };
            for (int i = 0; i < routes; i++)
            {
                var target = goals[i % goals.Length];
                path.Restore((float)(sample.NextDouble() - .5) * 6, (float)sample.NextDouble()*4 - .9f,
                    sample.Next(-180,181));
                path.Approach(target);
                float duration = 0;
                Station arrived = Station.None;
                for (int k = 0; k < stepBudget && path.Travelling; k++)
                {
                    float dt = 1f / sample.Next(24,121);
                    float x = path.X, z = path.Z;
                    duration += dt;
                    arrived = path.Advance(dt);
                    if (!BakerPath.Inside(path.X,path.Z) || !BakerPath.Inside((x+path.X)*.5f,(z+path.Z)*.5f))
                        Assert.Fail($"Left the walkable floor at route {i}, step {k}");
                    if (!path.Moving) continue;
                    movingSteps++;
                    float error = Math.Abs(BakerPath.Delta(path.Yaw,BakerPath.Heading(path.X-x,path.Z-z)));
                    if (!Acceptance.HeadingMatches(error))
                        Assert.Fail($"Route {i}, step {k}, {error} degrees");
                    maxAngle = Math.Max(maxAngle,error);
                }
                if (path.Travelling || arrived != target || path.Advance(1f/60) != Station.None)
                    Assert.Fail($"Missing or repeated arrival on route {i} to {target}");
                longest = Math.Max(longest,duration);
            }
            Assert.That(movingSteps, Is.Positive);
            TestContext.WriteLine($"Bakery routes seed={seed} routes={routes} movingSteps={movingSteps} " +
                                  $"maxDeg={maxAngle:F5} maxSeconds={longest:F3}");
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
