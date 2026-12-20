using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class OvenDayCoreTests
    {
        static OvenDay Reload(OvenDay day)
        {
            var path = new BakerPath();
            var copy = OvenDay.Restore(day.Snapshot(path), path);
            Assert.That(copy.Phase, Is.EqualTo(day.Phase));
            Assert.That(copy.Day, Is.EqualTo(day.Day));
            Assert.That(copy.Round, Is.EqualTo(day.Round));
            Assert.That(copy.Clock, Is.EqualTo(day.Clock));
            Assert.That(copy.Elapsed, Is.EqualTo(day.Elapsed));
            Assert.That(copy.Gold, Is.EqualTo(day.Gold));
            Assert.That(copy.Combo, Is.EqualTo(day.Combo));
            Assert.That(copy.Waiting, Is.EqualTo(day.Waiting));
            Assert.That(copy.Ticket, Is.EqualTo(day.Ticket));
            Assert.That(copy.RoundTally.gold, Is.EqualTo(day.RoundTally.gold));
            Assert.That(copy.DayTally.gold, Is.EqualTo(day.DayTally.gold));
            Assert.That(copy.CanFan, Is.EqualTo(day.CanFan));
            return copy;
        }

        // Take the waiting order to the oven and leave it at exactly `bakeMs` of heat.
        static OvenDay Oven(OvenDay d, int bakeMs)
        {
            Assert.That(d.Phase, Is.EqualTo(Service.Order));
            Assert.That(d.Use(Station.Counter), Is.False);
            Assert.That(d.Use(Station.Board));
            Assert.That(d.Use(Station.Board), Is.False);
            d.Advance(OvenDay.KneadMs - 1);
            Assert.That(d.Phase, Is.EqualTo(Service.Kneading));
            d = Reload(d);
            d.Advance(1);
            Assert.That(d.Carrying);
            Assert.That(d.Use(Station.Hearth));
            d.Advance(bakeMs);
            Assert.That(d.Phase, Is.EqualTo(Service.Baking));
            Assert.That(d.Elapsed, Is.EqualTo(bakeMs));
            return Reload(d);
        }

        static void Hand(OvenDay d)
        {
            Assert.That(d.Phase, Is.EqualTo(Service.Bread));
            Assert.That(d.Use(Station.Counter));
            d.Advance(OvenDay.ServeMs + OvenDay.CheerMs);
        }

        struct Sale { public int price, count, combo, tip; public BakeGrade grade; }

        // Plays one day with a fixed policy, optionally reloading the save every few steps.
        static OvenDay Play(OvenDay d, Func<OvenDay, int> pickup, bool reload, List<Sale> sales = null)
        {
            for (int step = 0; step < 200000 && !d.Closed; step++)
            {
                if (reload && step % 7 == 0) d = Reload(d);
                int orders = d.RoundTally.orders, tips = d.RoundTally.tips;
                var ticket = d.Ticket;
                int count = d.Count;
                var grade = d.Grade;
                switch (d.Phase)
                {
                    case Service.Order: Assert.That(d.Use(Station.Board)); break;
                    case Service.Dough: Assert.That(d.Use(Station.Hearth)); break;
                    case Service.Bread: Assert.That(d.Use(Station.Counter)); break;
                    case Service.Recess: Assert.That(d.NextRound()); break;
                    case Service.Baking:
                        int at = pickup(d);
                        if (d.Elapsed >= at && d.CanTake) Assert.That(d.Use(Station.Hearth));
                        else d.Advance(Math.Max(1, Math.Min(250, at - d.Elapsed)));
                        break;
                    default: d.Advance(250); break;
                }
                if (d.RoundTally.orders != orders && d.RoundTally.orders > 0)
                    sales?.Add(new Sale { price = ticket.Price, count = count, combo = d.Combo,
                        tip = d.RoundTally.tips - tips, grade = grade });
                Assert.That(d.Waiting, Is.LessThanOrEqualTo(OvenDay.MaxQueue));
            }
            Assert.That(d.Closed);
            return d;
        }

        [Test]
        public void TheFirstRoundOpensWithOneCheeseGuest()
        {
            var d = new OvenDay();
            Assert.That(d.Phase, Is.EqualTo(Service.Order));
            Assert.That(d.Day, Is.EqualTo(1));
            Assert.That(d.Round, Is.EqualTo(1));
            Assert.That(d.Waiting, Is.EqualTo(1));
            Assert.That(d.Guest, Is.Zero);
            Assert.That(d.Ticket.Id, Is.EqualTo(Bread.Cheese));
            Assert.That(d.Count, Is.EqualTo(1));
            Assert.That(d.RoundLeftMs, Is.EqualTo(OvenDay.RoundMs));
            d.Advance(OvenDay.PatienceMaxMs - 1);
            Assert.That(d.Waiting, Is.EqualTo(1));
            d = Reload(d);
            d.Advance(1);
            // Only one guest in the very first round. Leaving costs reputation.
            Assert.That(d.Waiting, Is.Zero);
            Assert.That(d.Phase, Is.EqualTo(Service.Idle));
            Assert.That(d.Guest, Is.EqualTo(-1));
            Assert.That(d.RoundTally.left, Is.EqualTo(1));
            Assert.That(d.RoundTally.reputation, Is.EqualTo(-1));
            d.Advance(OvenDay.RoundMs - OvenDay.PatienceMaxMs - 1);
            Assert.That(d.Phase, Is.EqualTo(Service.Idle));
            d.Advance(1);
            Assert.That(d.Phase, Is.EqualTo(Service.Recess));
            Assert.That(d.Gold, Is.Zero);
            Assert.That(d.Arrivals, Is.EqualTo(1));
        }

        [TestCase(4200, BakeGrade.Under, 10, 0, 15)]
        [TestCase(5699, BakeGrade.Under, 10, 0, 15)]
        [TestCase(5700, BakeGrade.Perfect, 15, 2, 20)]
        [TestCase(6000, BakeGrade.Perfect, 15, 2, 20)]
        [TestCase(6300, BakeGrade.Perfect, 15, 2, 20)]
        [TestCase(6301, BakeGrade.Over, 10, 0, 15)]
        [TestCase(6899, BakeGrade.Over, 10, 0, 15)]
        public void TakingOutTheTrayDecidesTheGrade(int heat, BakeGrade grade, int sale, int tip, int score)
        {
            var d = Oven(new OvenDay(), heat);
            Assert.That(d.CanTake);
            Assert.That(d.Heat, Is.EqualTo(grade));
            Assert.That(d.Use(Station.Hearth));
            Assert.That(d.Grade, Is.EqualTo(grade));
            Assert.That(d.Sales, Is.Zero);
            Assert.That(Reload(d).Use(Station.Hearth), Is.False);
            Assert.That(d.Use(Station.Counter));
            d.Advance(OvenDay.ServeMs - 1);
            d = Reload(d);
            Assert.That(d.Sales, Is.Zero);
            d.Advance(1);
            Assert.That(d.RoundTally.gold, Is.EqualTo(sale + tip));
            Assert.That(d.RoundTally.tips, Is.EqualTo(tip));
            Assert.That(d.RoundTally.score, Is.EqualTo(score));
            Assert.That(d.RoundTally.served, Is.EqualTo(1));
            Assert.That(d.Combo, Is.EqualTo(grade == BakeGrade.Perfect ? 1 : 0));
            Assert.That(d.Gold, Is.Zero, "Gold reaches the wallet only at the settlement");
            d.Advance(OvenDay.CheerMs);
            Assert.That(d.Phase, Is.EqualTo(Service.Idle));
            d.Advance(OvenDay.RoundMs);
            Assert.That(d.Phase, Is.EqualTo(Service.Recess));
            Assert.That(d.Gold, Is.EqualTo(sale + tip));
            d = Reload(d);
            d.Advance(int.MaxValue);
            Assert.That(d.Gold, Is.EqualTo(sale + tip), "A settled card never pays twice");
        }

        [Test]
        public void FanningStopsBeforeTheTrayCanBeTakenOut()
        {
            var d = Oven(new OvenDay(), 730);
            Assert.That(d.CanFan, Is.False);
            Assert.That(d.CanTake, Is.False);
            Assert.That(d.Use(Station.Hearth), Is.False);
            Assert.That(d.RemainingMs, Is.EqualTo(6000 - 730));
            d.Advance(OvenDay.FanGapMs - 730);
            Assert.That(d.CanFan);
            Assert.That(d.Use(Station.Hearth));
            Assert.That(Reload(d).Elapsed, Is.EqualTo(OvenDay.FanGapMs + 1500));
            d.Advance(OvenDay.FanGapMs);
            Assert.That(d.Elapsed, Is.EqualTo(3700));
            Assert.That(d.Use(Station.Hearth));
            Assert.That(d.Elapsed, Is.EqualTo(5200));
            Assert.That(d.CanFan, Is.False);
            Assert.That(d.CanTake);
            Assert.That(d.Heat, Is.EqualTo(BakeGrade.Under));
            // After T the number counts down to the burnt line.
            d.Advance(800);
            Assert.That(d.RemainingMs, Is.EqualTo(6900 - 6000));
            Assert.That(d.Heat, Is.EqualTo(BakeGrade.Perfect));
        }

        [Test]
        public void ABurntTrayIsThrownAwayAndTheGuestStillWaits()
        {
            var d = Oven(new OvenDay(), 6900);
            Assert.That(d.Heat, Is.EqualTo(BakeGrade.Burnt));
            Assert.That(d.RemainingMs, Is.Zero);
            Assert.That(d.Use(Station.Hearth));
            Assert.That(d.Phase, Is.EqualTo(Service.Order));
            Assert.That(d.RoundTally.burnt, Is.EqualTo(1));
            Assert.That(d.RoundTally.gold, Is.Zero);
            Assert.That(d.Waiting, Is.EqualTo(1));
            Assert.That(d.Patience, Is.Zero, "An order already taken does not run out of patience");
            d = Oven(Reload(d), 6000);
            Assert.That(d.Use(Station.Hearth));
            Hand(d);
            Assert.That(d.RoundTally.perfect, Is.EqualTo(1));
            Assert.That(d.RoundTally.orders, Is.EqualTo(1));

            // Left in the oven, a burnt tray is thrown away on its own.
            var e = Oven(new OvenDay(), 6899);
            e.Advance(1 + OvenDay.DiscardMs - 1);
            Assert.That(e.Phase, Is.EqualTo(Service.Baking));
            e.Advance(1);
            Assert.That(e.Phase, Is.EqualTo(Service.Order));
            Assert.That(e.RoundTally.burnt, Is.EqualTo(1));
        }

        [Test]
        public void ADayIsThreeRoundsAndPaysEachRoundOnce()
        {
            var d = new OvenDay();
            Assert.That(d.NextRound(), Is.False);
            Assert.That(d.Tomorrow(), Is.False);
            int paid = 0;
            for (int round = 1; round <= OvenDay.Rounds; round++)
            {
                Assert.That(d.Round, Is.EqualTo(round));
                for (int step = 0; step < 100000 && !d.Settling; step++)
                {
                    switch (d.Phase)
                    {
                        case Service.Order: d.Use(Station.Board); break;
                        case Service.Dough: d.Use(Station.Hearth); break;
                        case Service.Bread: d.Use(Station.Counter); break;
                        case Service.Baking:
                            if (d.Elapsed >= d.BakeMs) d.Use(Station.Hearth);
                            else d.Advance(Math.Min(250, d.BakeMs - d.Elapsed));
                            break;
                        default: d.Advance(250); break;
                    }
                }
                paid += d.RoundTally.gold;
                Assert.That(d.Gold, Is.EqualTo(paid));
                Assert.That(d.Phase, Is.EqualTo(round < OvenDay.Rounds ? Service.Recess : Service.Closed));
                d = Reload(d);
                d.Advance(OvenDay.RoundMs);
                Assert.That(d.Gold, Is.EqualTo(paid));
                if (round < OvenDay.Rounds) Assert.That(d.NextRound());
            }
            Assert.That(d.Closed);
            Assert.That(d.DayTally.gold, Is.EqualTo(paid));
            Assert.That(d.Best, Is.EqualTo(paid));
            Assert.That(d.DayTally.orders, Is.GreaterThan(3));
            Assert.That(d.Use(Station.Board), Is.False);
            Assert.That(d.NextRound(), Is.False);
            Assert.That(d.Tomorrow());
            Assert.That(d.Tomorrow(), Is.False);
            Assert.That(d.Day, Is.EqualTo(2));
            Assert.That(d.Round, Is.EqualTo(1));
            Assert.That(d.Sales, Is.Zero);
            Assert.That(d.Gold, Is.EqualTo(paid));
            Assert.That(Reload(d).Best, Is.EqualTo(paid));
            // From day 2 on, the first round is no longer limited to one guest.
            d.Advance(OvenDay.ArriveMaxMs);
            Assert.That(d.Arrivals, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void ReloadingEveryFewStepsDoesNotChangeTheOutcome()
        {
            var straight = new OvenDay();
            var saved = new OvenDay();
            for (int day = 0; day < 3; day++)
            {
                straight = Play(straight, d => d.BakeMs, false);
                saved = Play(saved, d => d.BakeMs, true);
                Assert.That(saved.Gold, Is.EqualTo(straight.Gold));
                Assert.That(saved.DayTally.score, Is.EqualTo(straight.DayTally.score));
                Assert.That(saved.DayTally.left, Is.EqualTo(straight.DayTally.left));
                Assert.That(saved.DayTally.bestCombo, Is.EqualTo(straight.DayTally.bestCombo));
                Assert.That(straight.Tomorrow() && saved.Tomorrow());
            }
        }

        [Test]
        public void ComboRaisesTipsByTenPercentEveryFiveUpToFifty()
        {
            var d = new OvenDay();
            var sales = new List<Sale>();
            for (int day = 0; day < 6; day++)
            {
                d = Play(d, x => x.BakeMs, false, sales);
                Assert.That(d.Tomorrow());
            }
            Assert.That(sales.Count, Is.GreaterThan(25));
            int maxBonus = 0;
            foreach (var s in sales)
            {
                Assert.That(s.grade, Is.EqualTo(BakeGrade.Perfect));
                int bonus = Math.Min(50, 10 * (s.combo / 5));
                maxBonus = Math.Max(maxBonus, bonus);
                Assert.That(s.tip, Is.EqualTo(s.price * s.count * 20 * (100 + bonus) / 10000));
            }
            Assert.That(maxBonus, Is.GreaterThanOrEqualTo(10), "The combo bonus was never reached");
        }

        [Test]
        public void RawAndBurntResetTheComboWhileNormalKeepsIt()
        {
            var d = Oven(new OvenDay(), 6000);
            d.Use(Station.Hearth);
            Hand(d);
            Assert.That(d.Combo, Is.EqualTo(1));
            d.Advance(OvenDay.RoundMs);
            Assert.That(d.NextRound());
            Assert.That(d.Phase, Is.EqualTo(Service.Order));
            d = Oven(d, d.UnderMs);
            Assert.That(d.Use(Station.Hearth));
            Hand(d);
            Assert.That(d.Combo, Is.EqualTo(1));
            for (int i = 0; i < 100 && d.Phase != Service.Order; i++) d.Advance(100);
            d = Oven(d, d.BurnMs);
            Assert.That(d.Use(Station.Hearth));
            Assert.That(d.Combo, Is.Zero);
            Assert.That(d.DayTally.bestCombo, Is.EqualTo(1));
        }

        [Test]
        public void GuestsArriveEightToFourteenSecondsApartAndNeverTooLate()
        {
            var d = new OvenDay();
            for (int day = 0; day < 4; day++)
            {
                for (int round = 0; round < OvenDay.Rounds; round++)
                {
                    // Idle play: every guest eventually leaves, so every arrival is observable.
                    // An attempt with a full queue or too little time left admits nobody.
                    for (int i = 0; i < 200000 && !d.Settling; i++)
                    {
                        int before = d.Arrivals, attempt = d.NextArrival;
                        d.Advance(1);
                        if (attempt >= 0 && d.NextArrival != attempt && !d.Closing && !(d.Day == 1 && d.Round == 1))
                            Assert.That(d.NextArrival - d.Clock, Is.InRange(OvenDay.ArriveMinMs, OvenDay.ArriveMaxMs));
                        if (d.Arrivals == before) continue;
                        int cheapest = OvenDay.KneadMs + 6000 + OvenDay.ServeMs + OvenDay.WalkMarginMs;
                        Assert.That(cheapest, Is.LessThanOrEqualTo(d.RoundLeftMs));
                        Assert.That(d.Waiting, Is.LessThanOrEqualTo(OvenDay.MaxQueue));
                    }
                    Assert.That(d.Settling);
                    Assert.That(d.Clock, Is.EqualTo(OvenDay.RoundMs));
                    if (d.Phase == Service.Recess) Assert.That(d.NextRound());
                }
                Assert.That(d.Closed);
                Assert.That(d.DayTally.left, Is.EqualTo(-d.DayTally.reputation));
                Assert.That(d.Gold, Is.Zero);
                Assert.That(d.Tomorrow());
            }
        }

        [Test]
        public void OrdersAndPatienceStayWithinTheIssueRanges()
        {
            var d = new OvenDay();
            for (int day = 0; day < 5; day++)
            {
                for (int i = 0; i < 1000000 && !d.Closed; i++)
                {
                    if (d.Phase == Service.Order)
                    {
                        Assert.That(d.Count, Is.InRange(1, OvenDay.MaxCount));
                        Assert.That(d.Patience, Is.InRange(1, OvenDay.PatienceMaxMs));
                        Assert.That(OvenDay.OnMenu(d.Ticket.Id));
                    }
                    d.Advance(500);
                    if (d.Phase == Service.Recess) d.NextRound();
                }
                Assert.That(d.Tomorrow());
            }
        }

        [TestCase(599999)]
        [TestCase(600000)]
        [TestCase(600001)]
        [TestCase(3600000)]
        public void FinishingALateOrderSurvivesSaveAndPaysOnce(int elapsed)
        {
            var d = Oven(new OvenDay(), 6000);
            Assert.That(d.Use(Station.Hearth));
            Hand(d);
            d.Advance(d.RoundLeftMs);
            Assert.That(d.NextRound());
            Assert.That(d.Use(Station.Board));
            d.Advance(elapsed);
            Assert.That(d.Closing);
            Assert.That(d.Phase, Is.EqualTo(Service.Dough));
            Assert.That(d.Waiting, Is.EqualTo(1));
            d = Reload(d);
            Assert.That(d.Round, Is.EqualTo(2));
            Assert.That(d.DayTally.orders, Is.EqualTo(1));
            int wallet = d.Gold;
            Assert.That(d.Use(Station.Hearth));
            d.Advance(d.BakeMs);
            Assert.That(d.Use(Station.Hearth));
            Hand(d);
            Assert.That(d.Phase, Is.EqualTo(Service.Recess));
            Assert.That(d.DayTally.orders, Is.EqualTo(2));
            int paid = wallet + d.RoundTally.gold;
            Assert.That(paid, Is.GreaterThan(wallet));
            d = Reload(d);
            d.Advance(elapsed);
            Assert.That(d.Gold, Is.EqualTo(paid));
            Assert.That(d.NextRound());
            Assert.That(Reload(d).Gold, Is.EqualTo(paid));
        }

        [Test]
        public void OldOvertimeSavesRequireAClosedDoorAndARealOrderOrReceipt()
        {
            var path = new BakerPath();
            var d = new OvenDay();
            Assert.That(d.Use(Station.Board));
            d.Advance(OvenDay.RoundMs);
            var late = d.Snapshot(path);
            late.clock = 600001;
            Assert.That(OvenDay.Restore(late, path).Phase, Is.EqualTo(Service.Dough));
            late.nextGuest = -1;
            Assert.That(OvenDay.Restore(late, path).Phase, Is.EqualTo(Service.Order));
            late.nextGuest = -2;
            late.queue[0].taken = false;
            Assert.That(OvenDay.Restore(late, path).Phase, Is.EqualTo(Service.Order));
            Assert.That(d.Use(Station.Hearth));
            d.Advance(d.BakeMs);
            Assert.That(d.Use(Station.Hearth));
            Hand(d);
            var paid = d.Snapshot(path);
            paid.clock = 630951;
            var restored = OvenDay.Restore(paid, path);
            Assert.That(restored.Phase, Is.EqualTo(Service.Recess));
            Assert.That(restored.Gold, Is.EqualTo(d.Gold));
            Assert.That(restored.DayTally.orders, Is.EqualTo(1));
            Assert.That(restored.RoundLeftMs, Is.Zero);
            paid.clock = int.MaxValue;
            Assert.That(OvenDay.Restore(paid, path).Phase, Is.EqualTo(Service.Order));
        }

        [Test]
        public void CorruptOrForeignSavesCannotAwardSales()
        {
            var good = new OvenDay().Snapshot(new BakerPath());
            foreach (var bad in new[] { null, new DaySave { version = 1 }, new DaySave { version = 0 },
                new DaySave { round = 4 }, new DaySave { phase = (Service)999 }, new DaySave { phase = Service.Baked },
                new DaySave { phase = Service.Serving, elapsed = int.MaxValue },
                new DaySave { phase = Service.Recess, round = 3 }, new DaySave { phase = Service.Closed, round = 2 },
                new DaySave { dayTally = new Tally { gold = -1 } },
                new DaySave { roundTally = new Tally { gold = 5 } },
                new DaySave { queue = new[] { new Guest { bread = 99, count = 1, patience = 1 } }, phase = Service.Order },
                new DaySave { queue = new[] { new Guest { bread = 1, count = 9, patience = 1 } }, phase = Service.Order },
                new DaySave { queue = new[] { new Guest { bread = 1, count = 1, patience = 1 } }, phase = Service.Bread } })
            {
                var d = OvenDay.Restore(bad, new BakerPath());
                Assert.That(d.Day, Is.EqualTo(1));
                Assert.That(d.Phase, Is.EqualTo(Service.Order));
                Assert.That(d.Sales, Is.Zero);
                Assert.That(d.Gold, Is.Zero);
                Assert.That(d.RoundTally.gold, Is.Zero);
            }
            Assert.That(OvenDay.Restore(good, new BakerPath()).Phase, Is.EqualTo(Service.Order));
            // Paid gold survives a save that cannot otherwise be read.
            var wallet = OvenDay.Restore(new DaySave { gold = 120, round = 9 }, new BakerPath());
            Assert.That(wallet.Gold, Is.EqualTo(120));
            Assert.That(wallet.Sales, Is.Zero);
        }

        [Test]
        public void SettlementSuggestsAnAffordableInvestment()
        {
            var d = new OvenDay();
            Assert.That(d.Candidate, Is.Null);
            Assert.That(d.Goal.Id, Is.EqualTo(Bread.Melon));
            var rich = OvenDay.Restore(new DaySave { gold = 300 }, new BakerPath());
            Assert.That(rich.Gold, Is.EqualTo(300));
            Assert.That(rich.Candidate.Id, Is.EqualTo(Bread.Melon));
            Assert.That(rich.Goal.Id, Is.EqualTo(Bread.Baguette));
        }

        [Test]
        public void BoardToCounterCanBePlayedUsingOnlyPhysicalArrivals()
        {
            var d = new OvenDay();
            var path = new BakerPath();
            foreach (var s in new[] { Station.Board, Station.Hearth, Station.Hearth, Station.Counter })
            {
                path.Approach(s);
                for (int i = 0; path.Travelling && i < 250; i++)
                {
                    d.Advance(20);
                    var arrived = path.Advance(.02f);
                    if (arrived != Station.None) Assert.That(d.Use(arrived));
                }
                if (d.Phase == Service.Kneading) d.Advance(OvenDay.KneadMs);
                if (d.Phase == Service.Baking) d.Advance(d.BakeMs - d.Elapsed);
            }
            d.Advance(OvenDay.ServeMs);
            Assert.That(d.RoundTally.gold, Is.EqualTo(17));
        }
    }
}
