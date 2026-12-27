using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopReturnCoreTests
    {
        const long Departure = 1700000000;
        const int Cap = BakeryBusiness.OfflineCap;

        static ShopRun Start(int cash = 40)
        {
            Assert.That(BakeryBusiness.TryRestore(new ShopBook { opening = cash, cash = cash }, out var s));
            s.StartService();
            var run = new ShopRun(s);
            run.Automate(true);
            return run;
        }

        static ShopRun Reload(ShopRun run)
        {
            Assert.That(BakeryBusiness.TryRestore(run.Store.Snapshot(), out var restored));
            restored.StartService();
            return new ShopRun(restored);
        }

        static ReturnSummary Away(ShopRun run, long seconds)
        {
            int wallet = run.Store.Cash;
            run.Checkpoint(Departure);
            Assert.That(run.ResumeShop(Departure + seconds));
            var s = Reload(run).Store;
            var r = s.ReturnSlip;
            Assert.That(r.Pending && r.elapsed == seconds);
            Assert.That(s.Cash, Is.EqualTo(wallet + r.revenue - r.costs));
            Assert.That(s.OnDisplay + s.Count, Is.InRange(0, s.Capacity));
            Assert.That(s.Cash, Is.GreaterThanOrEqualTo(0));
            return r;
        }

        [Test]
        public void UnclockedV1CannotEarnRetroactiveIncome()
        {
            var run = Reload(Start());
            Assert.That(run.ResumeShop(Departure), Is.False);
            Assert.That(run.Store.SavedUtc, Is.EqualTo(Departure));
            Assert.That(run.Store.Cash, Is.EqualTo(40));
            Assert.That(run.Store.ReturnSlip.Pending, Is.False);
            Assert.That(run.Store.Mission.Id, Is.Zero);
        }

        [TestCase(-3600)]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(29)]
        public void NoPartialIntervalAndNoClockRollback(int seconds)
        {
            var run = Start();
            run.Checkpoint(Departure);
            Assert.That(run.ResumeShop(Departure + seconds), Is.False);
            Assert.That(run.Store.ReturnSlip.Pending, Is.False);
            Assert.That(run.Store.VisitTime, Is.Zero);
            Assert.That(run.Store.Cash, Is.EqualTo(40));
            run.Checkpoint(Departure + seconds);
            run = Reload(run);
            Assert.That(run.Store.SavedUtc, Is.EqualTo(Departure + System.Math.Max(seconds, 0)));
            Assert.That(run.ResumeShop(Departure + 29), Is.False);
            Assert.That(run.ResumeShop(long.MaxValue), Is.False);
            Assert.That(run.Store.SavedUtc, Is.EqualTo(Departure + 29));
        }

        [TestCase(30)]
        [TestCase(149)]
        [TestCase(179)]
        public void NoChargeForABatchThatWouldNotReachTheShelf(int seconds)
        {
            var run = Start();
            var r = Away(run, seconds);
            Assert.That(r.Automatic);
            Assert.That(r.costs + r.displayed + r.sold, Is.Zero);
            Assert.That(run.Store.Step, Is.EqualTo(BakeStep.Empty));
            Assert.That(run.Store.VisitTime, Is.EqualTo(seconds / 30 * 2000));
        }

        [TestCase(0, 0)]
        [TestCase(4, 0)]
        [TestCase(5, 1)]
        [TestCase(12, 2)]
        [TestCase(40, 3)]
        public void FirstTrayRespectsMixerFundsAndNeverUsesASample(int cash, int pieces)
        {
            var run = Start(cash);
            run.Store.SetGoal(Bread.Cheese, 6);
            var r = Away(run, 180);
            Assert.That(r.costs, Is.EqualTo(5 * pieces));
            Assert.That(r.displayed, Is.EqualTo(pieces));
            Assert.That(run.Store.Stock(Bread.Cheese), Is.EqualTo(pieces));
            Assert.That(run.Store.Snapshot().assisted, Is.False);
        }

        [Test]
        public void ManualOvenAndItsTicketStayFrozenWithAutomationOff()
        {
            var run = Start();
            var s = run.Store;
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            run.Automate(false);
            int time = s.Remaining, visit = s.VisitTime;
            var r = Away(run, Cap);
            Assert.That(r.mode, Is.EqualTo(ShopAbsence.Off));
            Assert.That(s.Remaining, Is.EqualTo(time));
            Assert.That(s.VisitTime, Is.EqualTo(visit));
            s.DismissReturn();
            s.Advance(time);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.Materials, Is.EqualTo(15));
            Assert.That(s.OnDisplay, Is.EqualTo(3));
        }

        [TestCase(0, 510)]
        [TestCase(7, 420)]
        public void LastAffordableCakeOnlyStartsIfItCanBeDisplayed(int equipment, int deadline)
        {
            var data = new ShopBook
            {
                cash = 29, opening = 29, equipment = equipment, unlocked = 1 << (int)Bread.Cake
            };
            Assert.That(BakeryBusiness.TryRestore(data, out var s));
            s.StartService();
            var run = new ShopRun(s);
            run.Automate(true);
            s.SetGoal(Bread.Cheese, 0);
            s.SetGoal(Bread.Croissant, 0);
            s.SetGoal(Bread.Cake, 3);
            Assert.That(Away(Reload(run), deadline - 1).costs, Is.Zero);
            var r = Away(run, deadline);
            Assert.That(r.costs, Is.EqualTo(29));
            Assert.That(s.Cash, Is.Zero);
            Assert.That(s.Stock(Bread.Cake), Is.EqualTo(1));
            Assert.That(s.Step, Is.EqualTo(BakeStep.Empty));
        }

        [Test]
        public void UnpaidSecretRecipeRemainsManualAcrossAColdStart()
        {
            var run = Start();
            Assert.That(run.Store.FollowHint(Bread.Pudding));
            run.Checkpoint(Departure);
            run = Reload(run);
            Assert.That(run.ResumeShop(Departure + Cap));
            Assert.That(run.Store.ReturnSlip.costs, Is.Zero);
            Assert.That(run.Store.Trial.Id, Is.EqualTo(Bread.Pudding));
            Assert.That(run.Store.Known(Bread.Pudding), Is.False);
            Assert.That(Reload(run).Store.InBowl, Is.Zero);
        }

        [Test]
        public void FullShelfAndOverBudgetTicketCannotProducePhantomSales()
        {
            var run = Start(200);
            var s = run.Store;
            s.SetGoal(Bread.Croissant, 0);
            s.SetGoal(Bread.Cheese, 6);
            s.SetPrice(Bread.Cheese, 1);
            var r = Away(run, 510);
            Assert.That(r.overBudget, Is.EqualTo(Bread.Cheese));
            Assert.That(r.costs, Is.EqualTo(30));
            Assert.That(r.sold + r.revenue, Is.Zero);
            Assert.That(s.OnDisplay, Is.EqualTo(s.Capacity));
            Assert.That(s.Refill().Count, Is.Zero);
            Assert.That(s.SetGoal(Bread.Croissant, 1));
            Assert.That(s.Refill().Problem, Is.EqualTo(BakeProblem.Full));
        }

        [Test]
        public void ZeroTargetsStillServeAPrepaidTrayWithoutRechargingIt()
        {
            var run = Start();
            var s = run.Store;
            s.SetGoal(Bread.Cheese, 0);
            s.SetGoal(Bread.Croissant, 0);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven() && s.Add(Ingredient.Egg));
            var r = Away(run, 1800);
            Assert.That(r.costs, Is.Zero);
            Assert.That(r.displayed, Is.EqualTo(3));
            Assert.That(r.sold, Is.InRange(1, 3));
            Assert.That(r.revenue, Is.EqualTo(10 * r.sold));
            Assert.That(s.OnDisplay + r.sold, Is.EqualTo(3));
            Assert.That(s.Bowl.egg, Is.EqualTo(1));
            Assert.That(s.Step, Is.EqualTo(BakeStep.Empty));
        }

        [Test]
        public void HeldBowlOrManualTripWinsOnResumeAndAfterReload()
        {
            var run = Start();
            run.HoldBowl();
            Assert.That(Away(run, 900).mode, Is.EqualTo(ShopAbsence.ManualWork));
            Assert.That(run.HoldingBowl && run.Store.Cash == 40);
            run.Cancel();
            Assert.That(run.Queue(WorkPlace.Milk));
            run.Checkpoint(Departure + 900);
            var cold = Reload(run);
            foreach (var current in new[] { run, cold })
            {
                Assert.That(current.ResumeShop(Departure + 1800));
                Assert.That(current.Store.ReturnSlip.mode, Is.EqualTo(ShopAbsence.ManualWork));
                Assert.That(current.Store.ReturnSlip.costs, Is.Zero);
            }
            Assert.That(run.Current, Is.EqualTo(WorkPlace.Milk));
            Assert.That(cold.Pending, Is.Zero);
        }

        // A stray tap just before locking the phone must not cost a night's baking.
        [TestCase(false)]
        [TestCase(true)]
        public void StrollOrOvenTapAtDepartureLeavesTheKitchenRunning(bool oven)
        {
            ShopRun plain = Start(), tapped = Start();
            foreach (var run in new[] { plain, tapped })
            {
                for (int i = 0; i < 1000 && (oven ? run.Store.Step != BakeStep.InOven : i < 1); i++)
                {
                    run.Store.Advance(50);
                    run.Tick(.05f);
                }
                while (run.IsWorking) { run.Store.Advance(50); run.Tick(.05f); }
            }
            if (oven) Assert.That(tapped.Queue(WorkPlace.Oven));
            else tapped.Walk(ShopFloor.Right, ShopFloor.Front);
            Assert.That(tapped.ManualRoute);
            plain.Checkpoint(Departure);
            tapped.Checkpoint(Departure);
            foreach (var current in new[] { tapped, Reload(tapped) })
            {
                Assert.That(current.ResumeShop(Departure + 1800));
                Assert.That(current.Store.ReturnSlip.mode, Is.EqualTo(ShopAbsence.Auto));
                Assert.That(current.Store.ReturnSlip.displayed, Is.Positive);
                Assert.That(current.Pending, Is.Zero);
            }
            Assert.That(plain.ResumeShop(Departure + 1800));
            Assert.That(tapped.Store.Cash, Is.EqualTo(plain.Store.Cash));
            Assert.That(tapped.Store.ReturnSlip.sold, Is.EqualTo(plain.Store.ReturnSlip.sold));
        }

        [Test]
        public void ObsoleteAutomaticWalkIsClearedOnceTheKitchenHasMovedOn()
        {
            var run = Start();
            run.Tick(.05f);
            Assert.That(run.Current, Is.EqualTo(WorkPlace.Board));
            var r = Away(run, 180);
            Assert.That(r.displayed, Is.EqualTo(3));
            Assert.That(run.Pending, Is.Zero);
            Assert.That(run.Cook.Active, Is.False);
            Assert.That(run.Store.Mission.Progress, Is.Zero);
        }

        [Test]
        public void AutomationMustBeEnabledAtDepartureAndRushTimeIsExcluded()
        {
            var run = Start();
            run.Automate(false);
            run.Checkpoint(Departure);
            run = Reload(run);
            run.Automate(true);
            Assert.That(run.ResumeShop(Departure + Cap));
            Assert.That(run.Store.ReturnSlip.mode, Is.EqualTo(ShopAbsence.Off));
            Assert.That(run.Store.VisitTime + run.Store.ReturnSlip.costs + run.Store.ReturnSlip.revenue, Is.Zero);
            run.Store.DismissReturn();
            run.Checkpoint(Departure + Cap, false);
            run = Reload(run);
            Assert.That(run.ResumeShop(Departure + 2 * Cap), Is.False);
            Assert.That(run.Store.ReturnSlip.Pending, Is.False);
            Assert.That(run.Store.Day, Is.EqualTo(1));
            Assert.That(run.Store.Cash, Is.EqualTo(40));
        }

        [Test]
        public void ExistingThreeHourReceiptsKeepTheirLimitAndAreNotReposted()
        {
            var old = Start();
            var receipt = Away(old, 3 * 3600);
            var disk = old.Store.Snapshot();
            // An unopened receipt from before the eight-hour cap.
            disk.returnSlip.limit = 0;
            disk.returnSlip.elapsed = 5 * 3600;
            disk.savedUtc = Departure + disk.returnSlip.elapsed;
            Assert.That(BakeryBusiness.TryRestore(disk, out var shop));
            Assert.That(shop.ReturnSlip.Capped);
            Assert.That(shop.ReturnSlip.Limit, Is.EqualTo(3 * 3600));
            var run = new ShopRun(shop);
            Assert.That(run.ResumeShop(disk.savedUtc), Is.False);
            Assert.That(shop.Cash, Is.EqualTo(disk.cash));
            Assert.That(shop.ReturnSlip.Net, Is.EqualTo(receipt.Net));
            var longer = Away(Start(), 5 * 3600);
            Assert.That(longer.Limit, Is.EqualTo(8 * 3600));
            Assert.That(longer.Capped, Is.False);
            Assert.That(longer.sold, Is.GreaterThan(receipt.sold));
            disk.returnSlip.limit = 10 * 3600;
            Assert.That(BakeryBusiness.TryRestore(disk, out _), Is.False);
        }

        [Test]
        public void ExcessTimeIsConsumedAndReceiptIsNotASecondPayout()
        {
            var exact = Start();
            var run = Start();
            var atCap = Away(exact, Cap);
            const long away = 5000000000L;
            var later = Away(run, away);
            Assert.That(later.Capped && !atCap.Capped);
            Assert.That(later.sold, Is.EqualTo(atCap.sold));
            Assert.That(later.revenue, Is.EqualTo(atCap.revenue));
            Assert.That(later.costs, Is.EqualTo(atCap.costs));
            Assert.That(later.displayed, Is.EqualTo(atCap.displayed));
            Assert.That(run.Store.Day, Is.EqualTo(exact.Store.Day));
            Assert.That(run.Store.Day, Is.GreaterThan(1));
            long now = Departure + away;
            int cash = run.Store.Cash;
            Assert.That(run.ResumeShop(now + Cap), Is.False, "a new departure is required");
            run.Checkpoint(now);
            run = Reload(run);
            Assert.That(run.ResumeShop(now), Is.False);
            Assert.That(run.Store.ReturnSlip.Pending);
            run.Store.DismissReturn();
            run.Checkpoint(Departure);
            run = Reload(run);
            Assert.That(run.ResumeShop(now + Cap), Is.False);
            Assert.That(run.Store.SavedUtc, Is.EqualTo(now + Cap));
            Assert.That(run.Store.ReturnSlip.Pending, Is.False);
            Assert.That(run.Store.Cash, Is.EqualTo(cash));
        }

        [Test]
        public void InvalidTimeOrImpossibleReceiptCannotBeLoaded()
        {
            var run = Start();
            Away(run, 180);
            var bad = run.Store.Snapshot();
            bad.savedUtc = -1;
            Assert.That(BakeryBusiness.TryRestore(bad, out _), Is.False);
            bad = run.Store.Snapshot();
            bad.returnSlip.sold = int.MaxValue;
            Assert.That(BakeryBusiness.TryRestore(bad, out _), Is.False);
            bad = run.Store.Snapshot();
            bad.returnSlip.mode = ShopAbsence.Off;
            Assert.That(BakeryBusiness.TryRestore(bad, out _), Is.False);
            bad = run.Store.Snapshot();
            bad.savedMode = (ShopAbsence)99;
            Assert.That(BakeryBusiness.TryRestore(bad, out _), Is.False);
        }
    }
}
