using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopBalanceCoreTests
    {
        const long Baseline = 1700000000;

        static ShopRun Start(bool middle)
        {
            var record = middle ? new ShopBook
            {
                day = 12, regulars = 2, equipment = 7, unlocked = 1 << (int)Bread.Melon,
                cash = 420, opening = 420
            } : new ShopBook();
            Assert.That(BakeryBusiness.TryRestore(record, out var store));
            store.StartService();
            var run = new ShopRun(store);
            if (middle)
            {
                store.SetGoal(Bread.Croissant, 3);
                store.SetGoal(Bread.Melon, 2);
            }
            run.Automate(true);
            run.Checkpoint(Baseline);
            return run;
        }

        static int Finish(ShopRun run)
        {
            var s = run.Store;
            int ms = 0;
            while (!s.Mission.Ready && ms < 180000)
            {
                s.Advance(50);
                run.Tick(.05f);
                ms += 50;
            }
            Assert.That(s.ClaimMission(s.Mission.Id), s.Mission.Kind + " timed out");
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out _));
            return ms;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReturnAndCompleteThreeMissions(bool middle)
        {
            int cap = BakeryBusiness.OfflineCap;
            foreach (int away in new[] { 30, 60, 300, 1800, cap, 12 * 3600 })
            {
                var run = Start(middle);
                var s = run.Store;
                int wallet = s.Cash;
                Assert.That(run.ResumeShop(Baseline + away));
                var result = s.ReturnSlip;
                TestContext.WriteLine($"Return mid={middle} seconds={away} sold={result.sold} displayed={result.displayed} " +
                    $"gross={result.revenue} costs={result.costs} net={result.Net} cash={s.Cash} stock={s.OnDisplay} day={s.Day}");
                Assert.That(s.Cash - wallet, Is.EqualTo(result.Net));
                Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out _));
                Assert.That(s.Mission.Progress, Is.Zero);
                s.DismissReturn();
                if (away != 1800) continue;
                Assert.That(result.Net, Is.InRange(1, middle ? 80 : 40));
                for (int i = 0; i < 3; i++)
                {
                    var m = s.Mission;
                    int ms = Finish(run);
                    TestContext.WriteLine($"Mission mid={middle} {m.Kind} {m.Target} " +
                        $"seconds={ms/1000.0:F2} reward={m.Reward}");
                    Assert.That(ms, Is.InRange(60000, 180000), m.Kind.ToString());
                }
            }
        }

        // Include both sides of the cap and varied positions in the daily ticket queue.
        [TestCase(false)]
        [TestCase(true)]
        public void SweepEveryReturnMinute(bool middle)
        {
            const int samples = BakeryBusiness.OfflineCap / 60 + 1;
            var times = new[] { new int[samples], new int[samples], new int[samples] };
            for (int minute = 0; minute < samples; minute++)
            {
                var run = Start(middle);
                run.ResumeShop(Baseline + 60 * minute);
                run.Store.DismissReturn();
                for (int i = 0; i < times.Length; i++)
                    times[i][minute] = Finish(run);
            }
            for (int i = 0; i < times.Length; i++)
            {
                int[] ms = times[i];
                Array.Sort(ms);
                int early = Array.FindAll(ms, n => n < 60000).Length;
                TestContext.WriteLine($"Sweep mid={middle} {(MissionKind)i} samples={samples} " +
                    $"minMs={ms[0]} medianMs={ms[samples/2]} maxMs={ms[samples-1]} under60s={early}");
                Assert.That(early, Is.LessThan(samples / 10));
            }
        }
    }
}
