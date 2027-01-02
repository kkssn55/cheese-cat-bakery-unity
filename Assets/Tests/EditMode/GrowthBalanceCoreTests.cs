using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class GrowthBalanceCoreTests
    {
        const long Baseline = 2200000000L;

        static ShopRun Start(int level, bool equipment, bool melon, bool ship)
        {
            var s = new BakeryBusiness();
            s.StartService();
            var b = s.Snapshot();
            b.floor = b.staff = b.branches = level;
            b.equipment = equipment ? 7 : 0;
            b.cash = b.opening = 420;
            b.day = 12;
            b.regulars = 2;
            b.unlocked = melon ? 1 << (int)Bread.Melon : 0;
            // Issue a new card for this team. An existing player's card is locked.
            b.missionLevel = MissionLevel.Unset;
            Assert.That(BakeryBusiness.TryRestore(b, out s));
            s.StartService();
            if (melon)
            {
                s.SetGoal(Bread.Croissant, 3);
                s.SetGoal(Bread.Melon, 2);
            }
            s.SetGoal(Bread.Loaf, 2);
            for (int i = 0; i < level; i++) s.SetAutoShip(i, ship);
            var run = new ShopRun(s);
            run.Automate(true);
            run.Checkpoint(Baseline);
            return run;
        }

        [TestCase(1, true, true, true)]
        [TestCase(1, true, true, false)]
        [TestCase(2, true, true, true)]
        [TestCase(2, true, true, false)]
        [TestCase(1, false, false, true)]
        [TestCase(1, false, false, false)]
        [TestCase(2, false, false, true)]
        [TestCase(2, false, false, false)]
        [TestCase(1, true, false, true)]
        [TestCase(1, true, false, false)]
        [TestCase(2, true, false, true)]
        [TestCase(2, true, false, false)]
        public void ReturnThenEarnThreeGoalsAtEveryMinute(int level, bool equipment, bool melon, bool ship)
        {
            const int samples = BakeryBusiness.OfflineCap / 60 + 1;
            var times = new[] { new int[samples], new int[samples], new int[samples] };
            for (int i = 0; i < samples; i++)
            {
                var run = Start(level, equipment, melon, ship);
                var s = run.Store;
                long utc = Baseline + 60*i;
                run.ResumeShop(utc);
                var r = s.ReturnSlip;
                Assert.That(s.Cash == 420 + r.Net && s.OnDisplay == r.displayed - r.sold);
                Assert.That(s.Space >= 0 && s.Step == BakeStep.Empty && s.Delivery.Empty && s.Mission.Progress == 0);
                Assert.That(ship || r.shipped == 0);
                Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out var restored));
                Assert.That(!new ShopRun(restored).ResumeShop(utc) && restored.Cash == s.Cash);
                if (i == 30 || i == 60 || i == 180)
                    TestContext.WriteLine($"Return minute={i} sales={r.sold} shipped={r.shipped} branch={r.branchRevenue} " +
                        $"gross={r.revenue} costs={r.costs} wages={r.wages} net={r.Net} cash={s.Cash} stock={s.OnDisplay}");
                s.DismissReturn();
                for (int kind = 0; kind < 3; kind++)
                {
                    int ms = 0;
                    while (!s.Mission.Ready && ms < 180000)
                    {
                        s.Advance(50);
                        run.Tick(.05f);
                        ms += 50;
                    }
                    var card = s.Mission;
                    Assert.That(s.ClaimMission(card.Id) && !s.ClaimMission(card.Id), $"minute={i} {card.Kind}");
                    Assert.That(ms, Is.InRange(60000, 180000), $"minute={i} {card.Kind}");
                    times[kind][i] = ms;
                    Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out _));
                }
            }
            for (int kind = 0; kind < 3; kind++)
            {
                var t = times[kind];
                Array.Sort(t);
                TestContext.WriteLine($"Growth level={level} gear={equipment} melon={melon} autoShip={ship} " +
                    $"goal={(MissionKind)kind} n={samples} min={t[0]} median={t[samples/2]} max={t[samples-1]} ms");
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReachBothOutletsFromTheOpeningGift(bool ship)
        {
            var s = new BakeryBusiness();
            s.StartService();
            var run = new ShopRun(s);
            run.Automate(true);
            var route = new[] { FitOut.Floor, FitOut.Staff, FitOut.Showcase, FitOut.Oven, FitOut.Mixer,
                FitOut.Branch, FitOut.Floor, FitOut.Staff, FitOut.Branch };
            int next = 0, wages = 0, rewards = 0, invested = 0, sent = 0, sales = 0, materials = 0;
            for (int ms = 50; ms <= 3600000 && next < route.Length; ms += 50)
            {
                int day = s.Day, shipments = s.Shipped, costs = s.Materials;
                s.Advance(50);
                run.Tick(.05f);
                if (s.Day != day)
                {
                    wages += s.YesterdayWages;
                    sales += s.YesterdaySales;
                    materials += costs;
                    sent += shipments;
                }
                if (s.CanClaimMission)
                {
                    rewards += s.Mission.Reward;
                    Assert.That(s.ClaimMission(s.Mission.Id));
                }
                var item = route[next];
                int price = item >= FitOut.Floor ? s.ExpansionPrice(item) : BakeryBusiness.UpgradePrice(item);
                var card = s.Mission;
                if (s.Cash < price + 40 || !s.Improve(item)) continue;
                Assert.That(s.Mission.Target == card.Target && s.Mission.Reward == card.Reward);
                if (item == FitOut.Branch)
                {
                    s.SetGoal(Bread.Loaf, 2);
                    s.SetAutoShip(s.Branches-1, ship);
                }
                next++;
                invested += price;
                TestContext.WriteLine($"Journey autoShip={ship} ms={ms} day={s.Day} {item} level={s.Level(item)} " +
                    $"cost={price} invested={invested} cash={s.Cash} wages={wages} rewards={rewards} shipped={sent+s.Shipped}");
                Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out _));
            }
            Assert.That(next == route.Length && s.Branches == 2 && s.Staff == 2 && s.FloorLevel == 2);
            Assert.That(sent > 0, Is.EqualTo(ship));
            Assert.That(s.Cash, Is.EqualTo(40 + sales + s.Sales + rewards - materials - s.Materials - wages - invested));
        }
    }
}
