using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopMissionCoreTests
    {
        static ShopRun Live()
        {
            var run = new ShopRun(new BakeryBusiness());
            run.Store.StartService();
            return run;
        }

        static ShopRun Reload(ShopRun run)
        {
            Assert.That(BakeryBusiness.TryRestore(run.Store.Snapshot(), out var s));
            return new ShopRun(s);
        }

        static void PlayTo(ShopRun run, int progress)
        {
            for (int i = 0; i < 6000 && run.Store.Mission.Progress < progress; i++)
            {
                run.Store.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(run.Store.Mission.Progress, Is.GreaterThanOrEqualTo(progress));
        }

        [Test]
        public void ManualSalesCountAtTheRegisterAndCarryAcrossDays()
        {
            var run = Live();
            var s = run.Store;
            Assert.That(s.ClaimMission(0), Is.False);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.Mission.Progress, Is.Zero);
            s.Advance(BakeryBusiness.Restock);
            Assert.That(s.Mission.Progress, Is.EqualTo(1));
            Assert.That(s.Offer(Bread.Cheese), Is.False);
            Assert.That(Reload(run).Store.Mission.Progress, Is.EqualTo(1));
            s.Advance(200000);
            Assert.That(s.Day, Is.GreaterThan(1));
            Assert.That(s.OnDisplay, Is.Zero);
            Assert.That(Reload(run).Store.Mission.Progress, Is.EqualTo(3));
        }

        [Test]
        public void UnclaimedGoalSurvivesAbsenceAndOnlyItsOwnCardCanPayOnce()
        {
            var run = Live();
            run.Automate(true);
            PlayTo(run, 3);
            run = Reload(run);
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700001800));
            Assert.That(run.Store.ReturnSlip.sold, Is.Positive);
            Assert.That(run.Store.Mission.Progress, Is.EqualTo(3));
            run.Store.DismissReturn();
            PlayTo(run, run.Store.Mission.Target);
            run.Checkpoint(1700001801);
            run = Reload(run);
            Assert.That(run.ResumeShop(1700005401));
            run.Store.DismissReturn();
            var s = run.Store;
            var first = s.Mission;
            Assert.That(first.Ready);
            int wallet = s.Cash, sales = s.Sales, profit = s.Profit;
            Assert.That(s.ClaimMission(first.Id + 1), Is.False);
            Assert.That(s.ClaimMission(first.Id));
            Assert.That(s.Cash, Is.EqualTo(wallet + 8));
            Assert.That(s.MissionGold, Is.EqualTo(8));
            Assert.That(s.Sales, Is.EqualTo(sales));
            Assert.That(s.Profit, Is.EqualTo(profit));
            Assert.That(s.ClaimMission(first.Id), Is.False);
            run = Reload(run);
            Assert.That(run.Store.Mission.Kind, Is.EqualTo(MissionKind.Display));
            Assert.That(run.Store.Mission.Progress, Is.Zero);
            PlayTo(run, run.Store.Mission.Target);
            Assert.That(run.Store.ClaimMission(first.Id), Is.False);
            Assert.That(run.Store.ClaimMission(first.Id + 1));
            Assert.That(run.Store.Mission.Kind, Is.EqualTo(MissionKind.Revenue));
            PlayTo(run, run.Store.Mission.Target);
            var final = run.Store.Mission;
            Assert.That(final.Progress, Is.EqualTo(final.Target));
            Assert.That(run.Store.ClaimMission(final.Id));
            var next = Reload(run).Store;
            Assert.That(next.Mission.Id, Is.EqualTo(3));
            Assert.That(next.Mission.Kind, Is.EqualTo(MissionKind.Sell));
            Assert.That(next.ClaimMission(first.Id), Is.False);
            Assert.That(next.Cash, Is.EqualTo(next.Opening + next.Sales + next.MissionGold - next.Materials - next.Purchases));
        }

        [Test]
        public void ProgressComesFromTheEventNotTheBalanceOrOfflineProduction()
        {
            var book = Live().Store.Snapshot();
            book.missionId = 1;
            Assert.That(BakeryBusiness.TryRestore(book, out var s));
            var run = new ShopRun(s);
            run.Automate(true);
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700001800));
            Assert.That(s.ReturnSlip.displayed, Is.Positive);
            Assert.That(s.Mission.Progress, Is.Zero);
            s.DismissReturn();
            PlayTo(run, 1);
            Assert.That(s.Mission.Progress, Is.InRange(1, s.BatchLimit));
            Assert.That(Reload(run).Store.Mission.Progress, Is.EqualTo(s.Mission.Progress));
        }

        [Test]
        public void UpgradesChangeTheNextGoalAndLeaveTheCurrentCardAlone()
        {
            var book = new ShopBook { cash = 500, opening = 500 };
            Assert.That(BakeryBusiness.TryRestore(book, out var s));
            s.StartService();
            Assert.That(s.Mission.Target, Is.EqualTo(9));
            Assert.That(s.Improve(FitOut.Showcase) && s.Improve(FitOut.Oven) && s.Improve(FitOut.Mixer));
            var run = Reload(new ShopRun(s));
            run.Store.StartService();
            Assert.That(run.Store.Mission.Target, Is.EqualTo(9));
            Assert.That(run.Store.Mission.Reward, Is.EqualTo(8));
            var next = run.Store.NextMission;
            Assert.That(next.Target, Is.EqualTo(10));
            Assert.That(next.Reward, Is.EqualTo(9));
            run.Automate(true);
            PlayTo(run, 9);
            Assert.That(run.Store.ClaimMission(0));
            var restored = Reload(run).Store;
            Assert.That(restored.Mission.Id, Is.EqualTo(next.Id));
            Assert.That(restored.Mission.Target, Is.EqualTo(next.Target));
            Assert.That(restored.Mission.Reward, Is.EqualTo(next.Reward));
            var invalid = restored.Snapshot();
            invalid.equipment = 0;
            Assert.That(BakeryBusiness.TryRestore(invalid, out _), Is.False);
        }

        [Test]
        public void ClaimWaitsForRoomInTheWallet()
        {
            var raw = Live().Store.Snapshot();
            raw.opening = raw.cash = 999999998;
            raw.missionProgress = 9;
            Assert.That(BakeryBusiness.TryRestore(raw, out var s));
            Assert.That(s.CanClaimMission || s.ClaimMission(0), Is.False);
            Assert.That(s.Mission.Ready);
            Assert.That(s.Improve(FitOut.Showcase));
            Assert.That(s.CanClaimMission && s.ClaimMission(0));
            Assert.That(s.Cash, Is.EqualTo(raw.cash - BakeryBusiness.UpgradePrice(FitOut.Showcase) + 8));
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out _));
        }

        // Cards from before guests stopped blocking the till for 30 seconds over a price.
        [TestCase(MissionLevel.Brisk, 0, 9, 8)]
        [TestCase(MissionLevel.Brisk, 1, 9, 8)]
        [TestCase(MissionLevel.Brisk, 2, 130, 10)]
        [TestCase(MissionLevel.Standard, 0, 7, 6)]
        [TestCase(MissionLevel.Standard, 1, 7, 8)]
        [TestCase(MissionLevel.Standard, 2, 120, 10)]
        [TestCase(MissionLevel.Equipped, 0, 10, 9)]
        [TestCase(MissionLevel.Equipped, 1, 8, 9)]
        [TestCase(MissionLevel.Equipped, 2, 120, 10)]
        [TestCase(MissionLevel.Expanded, 0, 8, 7)]
        [TestCase(MissionLevel.Expanded, 1, 9, 9)]
        [TestCase(MissionLevel.Expanded, 2, 110, 10)]
        [TestCase(MissionLevel.OneOutlet, 0, 9, 8)]
        [TestCase(MissionLevel.OneOutlet, 1, 11, 10)]
        [TestCase(MissionLevel.OneOutlet, 2, 125, 11)]
        [TestCase(MissionLevel.TwoOutlets, 0, 12, 10)]
        [TestCase(MissionLevel.TwoOutlets, 1, 12, 11)]
        [TestCase(MissionLevel.TwoOutlets, 2, 155, 13)]
        public void CardIssuedByAnEarlierVersionKeepsItsGoalAndPaysOnce(MissionLevel level, int id, int target, int reward)
        {
            var raw = Live().Store.Snapshot();
            raw.missionId = id;
            raw.missionLevel = level;
            raw.missionProgress = target;
            if (level == MissionLevel.Equipped) raw.equipment = 7; // Showcase, mixer and oven.
            if (level == MissionLevel.Expanded || level == MissionLevel.OneOutlet || level == MissionLevel.TwoOutlets)
            {
                raw.floor = raw.staff = raw.branches = 2;
                raw.team[0].duty = Duty.Pantry;
                raw.team[1].duty = Duty.Rest;
            }
            Assert.That(BakeryBusiness.TryRestore(raw, out var s));
            Assert.That(s.Mission.Target, Is.EqualTo(target));
            Assert.That(s.Mission.Reward, Is.EqualTo(reward));
            int wallet = s.Cash;
            Assert.That(s.ClaimMission(id) && !s.ClaimMission(id));
            Assert.That(s.Cash, Is.EqualTo(wallet + reward));
            Assert.That(s.Snapshot().missionLevel, Is.EqualTo(
                level == MissionLevel.Equipped ? MissionLevel.BriskEquipped :
                level == MissionLevel.Standard || level == MissionLevel.Brisk ? MissionLevel.Window : MissionLevel.BriskExpanded));
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out _));
        }

        [TestCase(0, 10, 11, 185)]
        [TestCase(1, 14, 13, 215)]
        [TestCase(2, 14, 13, 215)]
        [TestCase(3, 16, 15, 235)]
        public void PremiumGoalsFollowActiveRoutesAtIssueAndSurviveReassignment(int routes, int sell, int display, int revenue)
        {
            var raw = Live().Store.Snapshot();
            raw.floor = raw.staff = raw.branches = 2;
            raw.equipment = 7;
            raw.team[0].duty = Duty.Baking;
            raw.automatic = true;
            raw.automaticBranches = routes;
            raw.unlocked = 1 << (int)Bread.Melon;
            raw.targets[(int)Bread.Melon] = raw.targets[(int)Bread.Loaf] = 2;
            int[] targets = { sell, display, revenue };
            for (int id = 0; id < targets.Length; id++)
            {
                raw.missionLevel = MissionLevel.Unset;
                raw.missionId = id;
                Assert.That(BakeryBusiness.TryRestore(raw, out var store));
                store.StartService();
                Assert.That(store.Mission.Target, Is.EqualTo(targets[id]));
                Assert.That(store.Assign(0, Duty.Register));
                Assert.That(store.SetAutoShip(0, false) && store.SetAutoShip(1, false));
                Assert.That(store.PostMenu(1 << (int)Bread.Cheese));
                Assert.That(BakeryBusiness.TryRestore(store.Snapshot(), out var copy));
                Assert.That(copy.Mission.Target, Is.EqualTo(targets[id]));
            }
        }

        [Test]
        public void InvalidProgressOrUnbalancedRewardRejectsSave()
        {
            var raw = Live().Store.Snapshot();
            raw.missionId = -1;
            Assert.That(BakeryBusiness.TryRestore(raw, out _), Is.False);
            raw.missionId = 0;
            raw.missionProgress = int.MaxValue;
            Assert.That(BakeryBusiness.TryRestore(raw, out _), Is.False);
            raw.missionProgress = 0;
            raw.missionId = 1;
            raw.missionGold = 6;
            Assert.That(BakeryBusiness.TryRestore(raw, out _), Is.False);
            raw.cash += 6;
            Assert.That(BakeryBusiness.TryRestore(raw, out _));
            raw.continuous = false;
            raw.targets = raw.carried = null;
            Assert.That(BakeryBusiness.TryRestore(raw, out _), Is.False);
        }
    }
}
