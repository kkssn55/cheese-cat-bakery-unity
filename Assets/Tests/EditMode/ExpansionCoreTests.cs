using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ExpansionCoreTests
    {
        internal static ShopRun Shop(int floor = 2, int staff = 2, int branches = 2, int cash = 420, int day = 12)
        {
            var shop = new BakeryBusiness();
            shop.StartService();
            var b = shop.Snapshot();
            b.opening = b.cash = cash;
            b.floor = floor;
            b.staff = staff;
            b.branches = branches;
            b.day = day;
            b.equipment = 7;
            b.regulars = 2;
            Assert.That(BakeryBusiness.TryRestore(b, out var restored));
            return new ShopRun(restored);
        }

        internal static BakeryBusiness Reload(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(), out var restored), "Invalid save at " + s.Step);
            return restored;
        }

        internal static void Bake(BakeryBusiness s, Bread bread, int count)
        {
            Assert.That(s.SetPortions(count) && s.Add(Ingredient.Flour));
            if (bread == Bread.Cheese) Assert.That(s.Add(Ingredient.Milk));
            Assert.That(s.Knead() && s.Batch.Id == bread);
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.Step, Is.EqualTo(BakeStep.Ready));
        }

        static void NextDay(BakeryBusiness s)
        {
            int today = s.Day;
            for (int i = 0; i < 600 && today == s.Day; i++) s.Advance(1000);
            Assert.That(s.Day, Is.EqualTo(today + 1));
        }

        [TestCase(100,4,26)]
        [TestCase(70,5,18)]
        [TestCase(160,0,0)]
        public void SavingForAFloorDoesNotBuyItOrInflateTheMenuMargin(int tag,int buyers,int profit)
        {
            var s=new BakeryBusiness();
            s.StartService();
            if (tag!=100)
                Assert.That(s.SetTag(Bread.Cheese,tag) && s.SetTag(Bread.Croissant,tag));
            Assert.That(s.TrackProject(FitOut.Floor));
            s=Reload(s);
            var board=s.EstimateBoard(s.MenuSelection);
            Assert.That(board.Buyers,Is.EqualTo(buyers));
            Assert.That(board.Margin,Is.EqualTo(profit));
            Assert.That(s.Cash==40 && s.Purchases==0 && !s.Expanded && s.TrackedProject==FitOut.Floor);
            Assert.That(!s.Improve(FitOut.Floor));
            Assert.That(Reload(s).Cash,Is.EqualTo(40));
        }

        [Test]
        public void FirstReachableQuoteDependsOnTheRequestedTierNotTheWallet()
        {
            for (int floor=0;floor<=2;floor++)
            for (int staff=0;staff<=floor;staff++)
            for (int outlets=0;outlets<=staff;outlets++)
            {
                var s=Shop(floor,staff,outlets,0).Store;
                foreach (var item in new[]{FitOut.Floor,FitOut.Staff,FitOut.Branch})
                {
                    var step=s.ExpansionStep(item);
                    if (s.Level(item)==2)
                    {
                        Assert.That(step,Is.Null);
                        continue;
                    }
                    Assert.That(step.HasValue);
                    Assert.That(s.RoomFor(step.Value) && !s.CanExpand(step.Value));
                    Assert.That(s.TrackProject(step.Value));
                    var restored=Reload(s);
                    Assert.That(restored.TrackedProject,Is.EqualTo(step));
                    Assert.That(restored.InspectCounter().Project,Is.EqualTo(step));
                    Assert.That(!restored.Expanded && restored.Cash==0 && restored.Purchases==0);
                    Assert.That(s.TrackProject(null));
                }
                Assert.That(s.ExpansionStep(FitOut.Tables),Is.Null);
                Assert.That(s.ExpansionStep(FitOut.Showcase),Is.Null);
            }
        }

        [Test]
        public void ASecondHireNeedsADifferentEstimateFromTheFirstOutlet()
        {
            var s=Shop(1,1,0,500).Store;
            Assert.That(s.ExpansionStep(FitOut.Staff),Is.EqualTo(FitOut.Floor));
            Assert.That(s.ExpansionStep(FitOut.Branch),Is.EqualTo(FitOut.Branch));
            Assert.That(!s.TrackProject(FitOut.Staff) && s.TrackProject(FitOut.Floor));
            Assert.That(s.Improve(FitOut.Floor) && s.MenuCapacity==7);
            Assert.That(!s.TrackedProject.HasValue && s.ExpansionStep(FitOut.Staff)==FitOut.Staff);
            Assert.That(!s.CanExpand(FitOut.Staff) && s.TrackProject(FitOut.Staff));
            s=Reload(s);
            Assert.That(s.Cash==240 && s.Purchases==260 && s.Expanded && !s.Improve(FitOut.Staff));
            NextDay(s);
            Assert.That(s.CanExpand(FitOut.Staff) && s.Improve(FitOut.Staff));
            Assert.That(!s.TrackedProject.HasValue && s.Staff==2 && s.Purchases==200);
        }

        [TestCase(Duty.Serving, Duty.Register)]
        [TestCase(Duty.Register, Duty.Serving)]
        [TestCase(Duty.Pantry, Duty.Serving)]
        [TestCase(Duty.Rest, Duty.Serving)]
        public void HireStartsTheAdvertisedJobEvenAfterTheFirstWorkerChangesJobs(Duty first, Duty expected)
        {
            var s = Shop(2,0,0).Store;
            Assert.That(s.HiringRole, Is.EqualTo(Duty.Register));
            Assert.That(s.Improve(FitOut.Staff));
            NextDay(s);
            if (s.Role(0) != first) Assert.That(s.Assign(0, first));
            s = Reload(s);
            Assert.That(s.HiringRole, Is.EqualTo(expected));
            Assert.That(s.Improve(FitOut.Staff));
            s = Reload(s);
            Assert.That(s.Role(0), Is.EqualTo(first));
            Assert.That(s.Role(1), Is.EqualTo(expected));
        }

        [Test]
        public void ExpandDuringServiceWithOneDecisionPerDayAndNoTicketReset()
        {
            var s = Shop(0,0,0,3000).Store;
            Assert.That(!s.Known(Bread.Loaf) && !s.Improve(FitOut.Staff) && !s.Improve(FitOut.Branch));
            Assert.That(!s.Improve((FitOut)99) && !s.Improve((FitOut)(-1)));
            s.Advance(BakeryBusiness.Visit);
            foreach (var item in new[] { FitOut.Floor, FitOut.Staff, FitOut.Branch,
                FitOut.Floor, FitOut.Staff, FitOut.Branch })
            {
                var ticket = s.Wanted;
                int before = s.Cash, guests = s.Guests, cost = s.ExpansionPrice(item);
                Assert.That(s.Improve(item));
                Assert.That(s.Cash == before - cost && s.Purchases == cost && s.Expanded);
                Assert.That(s.Wanted == ticket && s.Guests == guests && s.Hours == ShopHours.Open);
                s = Reload(s);
                Assert.That(!s.Improve(FitOut.Floor) && !s.Improve(FitOut.Staff) && !s.Improve(FitOut.Branch));
                NextDay(s);
                Assert.That(!s.Expanded && s.YesterdayPurchases == cost && s.Guests == 7 + s.Regulars + 2*s.FloorLevel);
            }
            Assert.That(s.Staff == 2 && s.FloorLevel == 2 && s.Branches == 2 && s.Guests == 11);
            Assert.That(s.Role(0) == Duty.Register && s.Role(1) == Duty.Serving);
            Assert.That(!s.CanExpand(FitOut.Floor) && !s.CanExpand(FitOut.Staff) && !s.CanExpand(FitOut.Branch));
            Assert.That(!Shop(0,0,0,119).Store.Improve(FitOut.Floor));
            Reload(s);
        }

        [Test]
        public void ExtraFloorIsWalkableOnReloadAndDoesNotEnlargeTheRushCatalogue()
        {
            var run = Shop();
            var c = run.Cook;
            Assert.That(c.WestWall, Is.EqualTo(ShopFloor.Left - 2*ShopFloor.WingWidth));
            run.Walk(-20, 2.5f);
            for (int i = 0; i < 400 && c.Active; i++) run.Tick(.05f);
            Assert.That(c.X, Is.EqualTo(c.WestWall).Within(.001));
            var next = new ShopRun(Reload(run.Store));
            next.Cook.Place(c.X,c.Z,c.Yaw);
            Assert.That(next.Cook.X, Is.EqualTo(c.X));
            Assert.That(ShopMenu.Get(Bread.Loaf).Id, Is.EqualTo((Bread)9));
            Assert.That(Recipe.Get(Bread.Loaf), Is.Null);
            Assert.That(Recipe.All.Count, Is.EqualTo(8));
        }

        [Test]
        public void RealStockAndQuotaProtectTheCounterAndSurviveReload()
        {
            var s = Shop().Store;
            Assert.That(!s.Ship(-1) && !s.Ship(2) && !s.Ship(0));
            Bake(s, Bread.Loaf, 5);
            Assert.That(!s.Ship(0) && s.UseOven() && s.Display());
            int before = s.Cash;
            for (int i = 0; i < 3; i++) Assert.That(s.Ship(0));
            s = Reload(s);
            Assert.That(!s.Ship(0) && s.Stock(Bread.Loaf) == 2 && s.Sold(Bread.Loaf) == 3);
            Assert.That(s.Served == 0 && s.Shipped == 3 && s.Mission.Progress == 3);
            Assert.That(s.Cash == before + 3*BakeryBusiness.BranchPrice(0) && s.BranchIncome == s.Sales);
            Bake(s, Bread.Cheese, 2);
            Assert.That(s.UseOven() && s.Display() && s.Ship(1) && !s.Ship(1));
            Assert.That(s.Wanted == Bread.Cheese && s.Stock(Bread.Cheese) == 1);
            s.Advance(500);
            Assert.That(s.Served == 1 && s.Shipped == 4 && s.Stock(Bread.Cheese) == 0 && !s.Ship(1));
            Assert.That(s.UnitsSold == s.Served + s.Shipped);
            NextDay(s);
            Assert.That(s.Shipped == 0 && s.BranchIncome == 0 && s.Dispatches(0) == 0 && s.Ship(0));
            Reload(s);
        }

        [Test]
        public void CashierMatchesBudgetWithoutChangingTheTagOrSellingTwice()
        {
            var s = Shop(day:5).Store;
            Assert.That(s.SetPrice(Bread.Cheese, 1));
            Bake(s, Bread.Cheese, 2);
            Assert.That(s.UseOven() && s.Display());
            int limit = s.Limit;
            Assert.That(limit < s.Price(Bread.Cheese));
            s.Advance(400);
            Assert.That(s.ClerkSales == 1 && s.Served == 1 && s.LastPrice == limit);
            Assert.That(s.PriceLevel(Bread.Cheese) == 1 && !s.Offer(Bread.Cheese));
            s = Reload(s);
            s.Advance(100);
            Assert.That(s.Sales == limit && s.Worker(0).tasks == 1 && s.Stock(Bread.Cheese) == 1);
        }

        [Test]
        public void RunnerReservesTheTrayAndBothDirectionsOfTheTrip()
        {
            var run = Shop();
            var s = run.Store;
            run.Automate(true);
            Bake(s, Bread.Loaf, 4);
            Assert.That(s.SetGoal(Bread.Loaf, 4));
            s.Advance(BakeryBusiness.PickupWindow - 1);
            Assert.That(s.Delivery.Empty && s.Step == BakeStep.Ready);
            s.Advance(1);
            s = Reload(s);
            Assert.That(s.Delivery.count == 4 && s.Space == 6 && s.Reserved(Bread.Loaf) == 4);
            Assert.That(s.Step == BakeStep.Empty && !s.UseOven() && s.Refill().Id != Bread.Loaf);
            Assert.That(!s.Assign(1,Duty.Rest) && !s.Assign(0,Duty.Serving));
            s.Advance(s.Delivery.left);
            Assert.That(s.AssistantBatches == 1 && s.Stock(Bread.Loaf) == 4 && s.Delivery.Empty);
            s = Reload(s);
            Assert.That(!s.Assign(1,Duty.Rest) && !s.Assign(0,Duty.Serving));
            s.Advance(s.HelperReturn);
            Assert.That(s.Assign(0,Duty.Serving) && s.Cashier == 1 && s.Runner == 0);
            Assert.That(s.Stock(Bread.Loaf) == 4 && s.Materials == s.Spent(Bread.Loaf));
            Reload(s);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ManualOvenRouteOwnsPickupUntilCancelled(bool cancel)
        {
            var run = Shop();
            var s = run.Store;
            Bake(s, Bread.Loaf, 2);
            run.Automate(true);
            Assert.That(run.Queue(WorkPlace.Oven));
            s.Advance(3000);
            Assert.That(s.Delivery.Empty && s.Step == BakeStep.Ready && run.ManualRoute);
            if (cancel) run.Cancel();
            for (int i = 0; i < 160; i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.AssistantBatches, Is.EqualTo(cancel ? 1 : 0));
            Assert.That(s.Stock(Bread.Loaf), Is.EqualTo(2));
            Reload(s);
        }

        [Test]
        public void RestRecoversFatiguePantryActuallyDiscountsAndBakerSpeedsKneading()
        {
            var s = Shop().Store;
            Assert.That(!s.Assign(2,Duty.Pantry) && !s.Assign(1,(Duty)9));
            Assert.That(s.Assign(0,Duty.Pantry) && s.Assign(1,Duty.Baking));
            Assert.That(s.MixingTime, Is.EqualTo(1000));
            Assert.That(s.SetPortions(3) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk));
            int usual = s.Cost(ShopMenu.Get(Bread.Cheese)) * 3;
            Assert.That(s.Bill, Is.EqualTo(usual - 3));
            Assert.That(s.Knead() && s.Remaining == 1000 && s.Materials == usual - 3);
            s.Advance(40000);
            Assert.That(s.Fatigue(0) > 0 && s.Wages == 4 && s.Worker(1).tasks == 1);
            Assert.That(s.Assign(0,Duty.Rest) && s.Assign(1,Duty.Rest));
            s.Advance(30000);
            Assert.That(s.Fatigue(0) == 0 && s.Fatigue(1) == 0 && s.Wages == 4);
            int before = s.Cash;
            NextDay(s);
            Assert.That(s.Cash == before - 4 && s.Wages == 0 && s.YesterdayWages == 4);
            Assert.That(s.YesterdayProfit == -usual + 3 - 4 && s.Spent(Bread.Cheese) == 0);
            Reload(s);
        }

        [Test]
        public void AssignmentAndEnabledOutletsOnlyChangeTheNextCard()
        {
            var run = Shop();
            var s = run.Store;
            var snapshot = s.Snapshot();
            snapshot.missionProgress = s.Mission.Target; // A completed card brought from yesterday.
            Assert.That(BakeryBusiness.TryRestore(snapshot, out s));
            run = new ShopRun(s);
            var previous = s.Mission;
            Assert.That(previous.Ready && previous.Target == 9 && s.NextMission.Target == 13);
            Assert.That(s.Assign(0, Duty.Rest));
            Assert.That(s.SetAutoShip(0, true) && s.SetAutoShip(1, true));
            Assert.That(s.NextMission.Target == 10); // Master switch is off.
            run.Automate(true);
            Assert.That(s.NextMission.Target == 12); // Only cheese has a positive goal.
            Assert.That(s.SetGoal(Bread.Loaf, 2) && s.NextMission.Target == 13);
            Assert.That(s.ClaimMission(previous.Id) && s.Cash == 420 + previous.Reward);
            Assert.That(s.Mission.Target == 13 && s.Mission.Reward == 12 && s.NextMission.Target == 185);
            run.Automate(false);
            Assert.That(s.Assign(0, Duty.Register) && s.NextMission.Target == 200);
            s = Reload(s);
            Assert.That(s.Mission.Target == 13 && s.Mission.Reward == 12 && !s.ClaimMission(previous.Id));
            Assert.That(s.Assign(0, Duty.Pantry) && s.NextMission.Target == 145);
            Reload(s);
        }

        [Test]
        public void AStaffedCardStillLoadsWhenTheCashierTakesABreak()
        {
            var b = Shop().Store.Snapshot();
            b.missionLevel = MissionLevel.Staffed;
            b.missionProgress = 13;
            Assert.That(BakeryBusiness.TryRestore(b, out var s) && s.Assign(0, Duty.Rest));
            s = Reload(s);
            Assert.That(s.Mission.Target == 14 && s.Mission.Progress == 13 && s.NextMission.Target == 10);
            b = Shop(1, 1, 1).Store.Snapshot();
            b.missionLevel = MissionLevel.TwoOutlets;
            Assert.That(!BakeryBusiness.TryRestore(b, out _));
        }

        [Test]
        public void PaidDeliveryCrossesTheLastExitWithoutASecondCostOrWage()
        {
            var s = Shop().Store;
            const int cycle = BakeryBusiness.Visit + BakeryBusiness.Patience + BakeryBusiness.Exit;
            int prep = s.MixingTime + s.Seconds(ShopMenu.Loaf)*1000 + BakeryBusiness.PickupWindow;
            s.Advance(cycle*s.Guests - prep - 1000);
            Bake(s, Bread.Loaf, 3);
            s.Advance(BakeryBusiness.PickupWindow);
            Assert.That(s.VisitTime == -1000 && s.Delivery.count == 3 && !s.Ship(0));
            int cash = s.Cash, day = s.Day, cost = s.Materials;
            int due = (s.Worker(0).worked+1000)/BakeryBusiness.WageInterval +
                (s.Worker(1).worked+1000)/BakeryBusiness.WageInterval;
            s = Reload(s);
            s.Advance(1000);
            Assert.That(s.Day == day+1 && s.YesterdayWages == due && s.YesterdayProfit == -cost-due);
            Assert.That(s.Space == 7 && s.WageBill == 0 && s.Cash == cash-due && !s.Ship(0));
            s = Reload(s);
            s.Advance(s.Delivery.left);
            Assert.That(s.Materials == 0 && s.Stock(Bread.Loaf) == 3 && s.AssistantBatches == 1);
            Assert.That(s.Ship(0) && s.Cash == cash-due+8);
            s = Reload(s);
            s.Advance(s.HelperReturn);
            Assert.That(s.Stock(Bread.Loaf) == 2 && s.Shipped == 1 && s.Cash == cash-due+8);
        }

        [Test]
        public void ReservedManualWorkBlocksOfflineShipmentsEvenWhenTheTillSells()
        {
            var run = Shop();
            var s = run.Store;
            Bake(s, Bread.Loaf, 2);
            Assert.That(s.UseOven() && s.Display());
            Bake(s, Bread.Cheese, 2);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.SetGoal(Bread.Loaf, 2) && s.SetAutoShip(0, true));
            run.Automate(true);
            run.HoldBowl();
            run.Checkpoint(2000);
            run = new ShopRun(Reload(s));
            Assert.That(run.ResumeShop(2060));
            s = run.Store;
            Assert.That(s.ReturnSlip.mode == ShopAbsence.ManualWork && s.ReturnSlip.sold == 1);
            Assert.That(s.ReturnSlip.shipped == 0 && s.ReturnSlip.costs == 0 && s.Stock(Bread.Loaf) == 2);
            Assert.That(s.AutoShip(0) && s.Stock(Bread.Cheese) == 1 && s.Ship(0));
            Reload(s);
        }

        [Test]
        public void NoNegativePayAndNoPayWhileAwayWithAutomationOff()
        {
            var run = Shop(cash:1);
            var s = run.Store;
            run.Checkpoint(1000);
            Assert.That(run.ResumeShop(12000));
            Assert.That(!s.ReturnSlip.Automatic && s.ReturnSlip.wages == 0 && s.WageBill == 0);
            NextDay(s);
            Assert.That(s.Cash == 0 && s.YesterdayWages == 1 && s.Sample);
            NextDay(s);
            Assert.That(s.Cash == 0 && s.YesterdayWages == 0);
            Reload(s);
        }

        [Test]
        public void AutomaticDeliveriesUseOneClockAndBothMenusEvenWithAnEndlessQueue()
        {
            var run = Shop();
            var s = run.Store;
            run.Automate(true);
            Assert.That(!s.AutoShip(0) && !s.AutoShip(1) && !s.SetAutoShip(-1,true));
            Assert.That(s.SetGoal(Bread.Loaf,2) && s.SetAutoShip(0,true) && s.SetAutoShip(1,true));
            Assert.That(s.Refill().Id, Is.EqualTo(s.Wanted));
            const long start = 2200000000L;
            run.Checkpoint(start);
            Assert.That(run.ResumeShop(start + 43200));
            var r = s.ReturnSlip;
            Assert.That(r.Capped && r.wages > 0 && r.shipped > 0 && r.shipped <= r.sold / 2);
            Assert.That(r.branchRevenue > r.shipped * BakeryBusiness.BranchPrice(0));
            Assert.That(r.branchRevenue < r.shipped * BakeryBusiness.BranchPrice(1));
            Assert.That(r.sold + s.OnDisplay == r.displayed && s.Cash == 420 + r.revenue - r.costs - r.wages);
            Assert.That(s.Mission.Progress == 0 && s.Delivery.Empty && s.Step == BakeStep.Empty);
            run = new ShopRun(Reload(s));
            Assert.That(!run.ResumeShop(start + 43200) && !run.ResumeShop(start + 5400));
            run.Checkpoint(start + 5400);
            Assert.That(run.Store.SavedUtc == start + 43200 && !run.ResumeShop(start + 43200));
            Assert.That(run.Store.Cash, Is.EqualTo(420 + r.Net));
            run.Store.DismissReturn();
            run.Automate(false);
            run.Checkpoint(start + 43200);
            Assert.That(run.ResumeShop(start + 86400) && run.Store.Cash == 420 + r.Net);
            Assert.That(!run.Store.ReturnSlip.Automatic && run.Store.ReturnSlip.shipped == 0);
            Reload(run.Store);
        }

        [Test]
        public void InvalidTeamInventoryReceiptOrDependencyIsRejectedBeforeUse()
        {
            var s = Shop().Store;
            foreach (var change in new Action<ShopBook>[] {
                b => b.staff = 3, b => b.floor = 1, b => b.branches = -1, b => b.team = null,
                b => b.team[0].duty = Duty.Serving, b => b.team[1].fatigue = int.MaxValue,
                b => b.team[0].worked = -1, b => b.helperReturn = 2000, b => b.station = 1,
                b => b.park = 6, b => b.automaticBranches = 4, b => b.delivery.count = 4,
                b => b.previousOvens = null, b => b.readyAge = 100, b => b.covered[1] = 10,
                b => b.transferredGold = 50, b => b.returnSlip.branchRevenue = 1,
                b => b.transfer.pending = 99, b => b.version = 7 })
            {
                var b = s.Snapshot();
                change(b);
                Assert.That(!BakeryBusiness.TryRestore(b, out _));
                Assert.That(s.Runner == 1 && s.Cashier == 0 && s.Spent(Bread.Cheese) == 0);
            }
        }
    }
}
