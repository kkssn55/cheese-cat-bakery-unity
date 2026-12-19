using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Issue #14: buying a bread on a settlement card. The bread is ordered from the next round, and
    // every purchase raises what all breads sell for.
    public sealed class InvestCoreTests
    {
        // The single opening guest gives up and the first round closes: a settlement card with no sales.
        static OvenDay Settled(int gold)
        {
            var d = new OvenDay();
            d.Advance(OvenDay.RoundMs);
            Assert.That(d.Phase, Is.EqualTo(Service.Recess));
            Assert.That(d.Gold, Is.Zero);
            if (gold > 0) Assert.That(d.Earn(gold));
            return d;
        }

        static OvenDay Reload(OvenDay d)
        {
            var path = new BakerPath();
            return OvenDay.Restore(d.Snapshot(path), path);
        }

        // A quick baker who takes every order at once and takes each tray out at T. `seen` is called
        // once for every guest who reaches the counter.
        static void Play(OvenDay d, Action<OvenDay> seen = null)
        {
            int walk = 0, last = -1;
            for (int guard = 0; guard < 200000 && !d.Settling; guard++)
            {
                if (seen != null && d.Present && d.Phase == Service.Order && d.Arrivals != last)
                {
                    last = d.Arrivals;
                    seen(d);
                }
                if (walk > 0)
                {
                    int step = Math.Min(walk, 33);
                    walk -= step;
                    d.Advance(step);
                    continue;
                }
                switch (d.Phase)
                {
                    case Service.Order: Assert.That(d.Use(Station.Board)); walk = 900; break;
                    case Service.Dough: Assert.That(d.Use(Station.Hearth)); walk = 900; break;
                    case Service.Baking:
                        if (d.CanFan) Assert.That(d.Use(Station.Hearth));
                        else if (d.CanTake && d.Elapsed >= d.BakeMs)
                        {
                            Assert.That(d.Use(Station.Hearth));
                            walk = 1200;
                        }
                        else d.Advance(33);
                        break;
                    case Service.Bread: Assert.That(d.Use(Station.Counter)); break;
                    default: d.Advance(33); break;
                }
            }
            Assert.That(d.Settling);
        }

        [Test]
        public void TheShelfIsTheBreadsOffTheOpeningMenuCheapestFirst()
        {
            var ids = new List<Bread>();
            int cost = 0;
            foreach (var r in OvenDay.Investments)
            {
                ids.Add(r.Id);
                Assert.That(r.Hidden, Is.False);
                Assert.That(OvenDay.OnMenu(r.Id), Is.False);
                Assert.That(r.UnlockCost, Is.GreaterThan(cost));
                cost = r.UnlockCost;
            }
            Assert.That(ids, Is.EqualTo(new[] { Bread.Melon, Bread.Baguette, Bread.Donut }));
            Assert.That(OvenDay.Investments[0].UnlockCost, Is.EqualTo(300));
            Assert.That(OvenDay.Investments[1].UnlockCost, Is.EqualTo(1200));
            Assert.That(OvenDay.Investments[2].UnlockCost, Is.EqualTo(4000));
            Assert.That(OvenDay.Looks, Is.EqualTo(3));
        }

        [Test]
        public void NothingIsBoughtWhileGuestsAreServed()
        {
            var d = new OvenDay();
            Assert.That(d.Earn(5000));
            Assert.That(d.Phase, Is.EqualTo(Service.Order));
            foreach (var r in OvenDay.Investments)
            {
                Assert.That(d.CanInvest(r.Id), Is.False);
                Assert.That(d.Invest(r.Id), Is.False);
            }
            Assert.That(d.Gold, Is.EqualTo(5000));
            Assert.That(d.MenuSize, Is.EqualTo(3));
            Assert.That(d.FreshMenu, Is.Empty);
            Assert.That(d.HasOffers);
        }

        [Test]
        public void ABreadIsPaidForInFullAndOnlyOnce()
        {
            var d = Settled(299);
            Assert.That(d.CanInvest(Bread.Melon), Is.False);
            Assert.That(d.Invest(Bread.Melon), Is.False);
            Assert.That(d.Gold, Is.EqualTo(299));
            Assert.That(d.Candidate, Is.Null);
            Assert.That(d.Goal.Id, Is.EqualTo(Bread.Melon));

            Assert.That(d.Earn(1));
            Assert.That(d.Candidate.Id, Is.EqualTo(Bread.Melon));
            Assert.That(d.CanInvest(Bread.Melon));
            // Not a bread that is sold from the start, a hidden recipe, or nothing at all.
            foreach (var other in new[] { Bread.None, Bread.Cheese, Bread.Croissant, Bread.Cake, Bread.Pudding, Bread.Cookie,
                         (Bread)99, (Bread)(-1) })
            {
                Assert.That(d.CanInvest(other), Is.False, other.ToString());
                Assert.That(d.Invest(other), Is.False, other.ToString());
                Assert.That(d.Owns(other), Is.False, other.ToString());
            }
            Assert.That(d.Gold, Is.EqualTo(300));

            Assert.That(d.Invest(Bread.Melon));
            Assert.That(d.Gold, Is.Zero);
            Assert.That(d.Owns(Bread.Melon) && d.Sells(Bread.Melon));
            Assert.That(d.Fresh(Bread.Melon));
            Assert.That(d.FreshMenu.Count, Is.EqualTo(1));
            Assert.That(d.MenuSize, Is.EqualTo(4));
            Assert.That(d.BonusPercent, Is.EqualTo(OvenDay.MenuBonusPercent));
            // Bought once. More gold does not buy it again.
            Assert.That(d.Earn(5200));
            Assert.That(d.CanInvest(Bread.Melon), Is.False);
            Assert.That(d.Invest(Bread.Melon), Is.False);
            Assert.That(d.Gold, Is.EqualTo(5200));
            // The card suggests what is left, cheapest first.
            Assert.That(d.Candidate.Id, Is.EqualTo(Bread.Baguette));
            Assert.That(d.Goal, Is.Null);
            Assert.That(d.Invest(Bread.Donut));
            Assert.That(d.Invest(Bread.Baguette));
            // All three were bought on this card, listed cheapest first.
            Assert.That(d.FreshMenu.Count, Is.EqualTo(3));
            Assert.That(d.FreshMenu[0].Id, Is.EqualTo(Bread.Melon));
            Assert.That(d.FreshMenu[2].Id, Is.EqualTo(Bread.Donut));
            Assert.That(d.BonusPercent, Is.EqualTo(45));
            Assert.That(d.Gold, Is.Zero);
            Assert.That(d.MenuSize, Is.EqualTo(6));
            Assert.That(d.HasOffers, Is.False);
            Assert.That(d.Candidate, Is.Null);
            Assert.That(d.Goal, Is.Null);
        }

        [Test]
        public void ABoughtBreadIsOrderedFromTheNextRound()
        {
            var d = Settled(300);
            Assert.That(d.Invest(Bread.Melon));
            Assert.That(d.NextRound());
            // The card is closed: the purchase is no longer new, and it is on the menu.
            Assert.That(d.Fresh(Bread.Melon), Is.False);
            Assert.That(d.FreshMenu, Is.Empty);
            Assert.That(d.Owns(Bread.Melon));

            var heads = new Dictionary<Bread, int>();
            for (int round = 0; round < 12; round++)
            {
                Play(d, x =>
                {
                    var bread = x.Ticket.Id;
                    Assert.That(x.Sells(bread), bread.ToString());
                    // Still only orders that can be finished before closing (issue #4 §1).
                    Assert.That(OvenDay.KneadMs + x.Ticket.Seconds * 1000 + OvenDay.ServeMs + OvenDay.WalkMarginMs,
                        Is.LessThanOrEqualTo(OvenDay.RoundMs));
                    heads[bread] = heads.TryGetValue(bread, out int n) ? n + 1 : 1;
                });
                d = Reload(d);
                if (d.Closed) Assert.That(d.Tomorrow());
                else Assert.That(d.NextRound());
            }
            Assert.That(heads.ContainsKey(Bread.Melon), "No guest ordered the bought bread");
            Assert.That(heads[Bread.Melon], Is.GreaterThan(1));
            // The breads nobody bought are never ordered.
            Assert.That(heads.ContainsKey(Bread.Baguette), Is.False);
            Assert.That(heads.ContainsKey(Bread.Donut), Is.False);
        }

        [Test]
        public void AShopThatBoughtNothingDrawsTheSameOrdersAsBefore()
        {
            // Rich but not buying: the wallet alone changes no order.
            var plain = new OvenDay();
            var rich = new OvenDay();
            Assert.That(rich.Earn(100000));
            for (int round = 0; round < 9; round++)
            {
                var a = new List<int>();
                var b = new List<int>();
                Play(plain, x => a.Add((int)x.Ticket.Id * 10 + x.Count));
                Play(rich, x => b.Add((int)x.Ticket.Id * 10 + x.Count));
                Assert.That(b, Is.EqualTo(a));
                Assert.That(rich.RoundTally.gold, Is.EqualTo(plain.RoundTally.gold));
                foreach (int order in a) Assert.That(OvenDay.OnMenu((Bread)(order / 10)));
                if (plain.Closed)
                {
                    Assert.That(plain.Tomorrow() && rich.Tomorrow());
                }
                else Assert.That(plain.NextRound() && rich.NextRound());
            }
        }

        [Test]
        public void EveryPurchaseRaisesSalesAndTips()
        {
            // One perfect cheese bread: 10 gold x1.5 and a 20% tip. Each bought bread adds 15% to both.
            int[] expected = { 17, 19, 21, 23 };
            for (int bought = 0; bought <= 3; bought++)
            {
                var d = Settled(10000);
                for (int i = 0; i < bought; i++) Assert.That(d.Invest(OvenDay.Investments[i].Id));
                Assert.That(d.BonusPercent, Is.EqualTo(15 * bought));
                // Serve whoever comes until a guest orders one cheese bread, and count what that order pays.
                int paid = -1;
                for (int round = 0; round < 30 && paid < 0; round++)
                {
                    if (d.Closed) Assert.That(d.Tomorrow());
                    else Assert.That(d.NextRound());
                    for (int guard = 0; guard < 200000 && !d.Settling && paid < 0; guard++)
                    {
                        if (d.Phase == Service.Order && d.Ticket.Id == Bread.Cheese && d.Count == 1 && d.RoundLeftMs > 20000)
                        {
                            int before = d.RoundTally.gold, tips = d.RoundTally.tips;
                            Assert.That(d.Use(Station.Board));
                            d.Advance(OvenDay.KneadMs);
                            Assert.That(d.Use(Station.Hearth));
                            d.Advance(d.BakeMs);
                            Assert.That(d.Heat, Is.EqualTo(BakeGrade.Perfect));
                            Assert.That(d.Use(Station.Hearth));
                            Assert.That(d.Use(Station.Counter));
                            d.Advance(OvenDay.ServeMs);
                            paid = d.RoundTally.gold - before;
                            Assert.That(d.RoundTally.tips - tips, Is.EqualTo(2));
                        }
                        else if (d.Phase == Service.Order)
                        {
                            // Someone else's order: serve it so the line moves on.
                            Assert.That(d.Use(Station.Board));
                            d.Advance(OvenDay.KneadMs);
                            Assert.That(d.Use(Station.Hearth));
                            d.Advance(d.BakeMs);
                            Assert.That(d.Use(Station.Hearth));
                            Assert.That(d.Use(Station.Counter));
                            d.Advance(OvenDay.ServeMs + OvenDay.CheerMs);
                        }
                        else d.Advance(33);
                    }
                    if (paid < 0 && !d.Settling) d.Advance(OvenDay.RoundMs * 3);
                }
                Assert.That(paid, Is.EqualTo(expected[bought]), $"with {bought} bought");
            }
        }

        [Test]
        public void EachInvestmentPaysForItself()
        {
            // The same quick baker over 60 days. Without the sales bonus the first purchase loses
            // money, because the 30-gold melon bread takes orders away from the 120-gold cake.
            var average = new double[OvenDay.Investments.Count + 1];
            for (int bought = 0; bought < average.Length; bought++)
            {
                var d = Settled(100000);
                for (int i = 0; i < bought; i++) Assert.That(d.Invest(OvenDay.Investments[i].Id));
                Assert.That(d.NextRound());
                long total = 0;
                int days = 0;
                while (days < 60)
                {
                    Play(d);
                    if (!d.Closed)
                    {
                        Assert.That(d.NextRound());
                        continue;
                    }
                    if (d.Day > 1)
                    {
                        total += d.DayTally.gold;
                        days++;
                    }
                    Assert.That(d.Tomorrow());
                }
                average[bought] = (double)total / days;
            }
            for (int bought = 1; bought < average.Length; bought++)
            {
                double gain = average[bought] - average[bought - 1];
                Assert.That(gain, Is.Positive, $"purchase {bought} earns {average[bought]:F0} after {average[bought - 1]:F0}");
                // Paid back within ten days of play.
                Assert.That(gain * 10, Is.GreaterThan(OvenDay.Investments[bought - 1].UnlockCost),
                    $"purchase {bought} gains {gain:F0} a day");
            }
        }

        [Test]
        public void APurchaseSurvivesSavingOnTheCardAndInTheNextRound()
        {
            var d = Settled(1500);
            Assert.That(d.Invest(Bread.Baguette));
            var copy = Reload(d);
            Assert.That(copy.Phase, Is.EqualTo(Service.Recess));
            Assert.That(copy.Gold, Is.EqualTo(300));
            Assert.That(copy.Owns(Bread.Baguette));
            Assert.That(copy.Owns(Bread.Melon), Is.False);
            Assert.That(copy.Fresh(Bread.Baguette));
            Assert.That(copy.Fresh(Bread.Melon), Is.False);
            Assert.That(copy.MenuSize, Is.EqualTo(4));
            // Reloading the card pays nothing back and charges nothing again.
            Assert.That(copy.Invest(Bread.Baguette), Is.False);
            Assert.That(copy.Invest(Bread.Melon));
            Assert.That(copy.Gold, Is.Zero);
            Assert.That(copy.NextRound());

            // A guest who ordered a bought bread is still there after a reload.
            bool found = false;
            for (int round = 0; round < 12 && !found; round++)
            {
                for (int guard = 0; guard < 200000 && !copy.Settling && !found; guard++)
                {
                    if (copy.Phase == Service.Order && copy.Owns(copy.Ticket.Id))
                    {
                        var bread = copy.Ticket.Id;
                        Assert.That(copy.Use(Station.Board));
                        var again = Reload(copy);
                        Assert.That(again.Phase, Is.EqualTo(Service.Kneading));
                        Assert.That(again.Ticket.Id, Is.EqualTo(bread));
                        Assert.That(again.Owns(Bread.Melon) && again.Owns(Bread.Baguette));
                        Assert.That(again.FreshMenu, Is.Empty);
                        found = true;
                    }
                    else if (copy.Phase == Service.Order)
                    {
                        Assert.That(copy.Use(Station.Board));
                        copy.Advance(OvenDay.KneadMs);
                        Assert.That(copy.Use(Station.Hearth));
                        copy.Advance(copy.BakeMs);
                        Assert.That(copy.Use(Station.Hearth));
                        Assert.That(copy.Use(Station.Counter));
                        copy.Advance(OvenDay.ServeMs + OvenDay.CheerMs);
                    }
                    else copy.Advance(33);
                }
                if (found) break;
                if (copy.Closed) Assert.That(copy.Tomorrow());
                else Assert.That(copy.NextRound());
            }
            Assert.That(found, "No guest ordered a bought bread");
        }

        [Test]
        public void SavesFromBeforeInvestmentsAndBrokenSavesAreHandled()
        {
            var path = new BakerPath();
            // A save written before investments has no purchases: the fields read as 0.
            var old = new OvenDay().Snapshot(path);
            Assert.That(old.learned, Is.Zero);
            Assert.That(old.fresh, Is.Zero);
            var opened = OvenDay.Restore(old, path);
            Assert.That(opened.MenuSize, Is.EqualTo(3));
            Assert.That(opened.Phase, Is.EqualTo(Service.Order));

            var d = Settled(1500);
            Assert.That(d.Invest(Bread.Melon));
            var good = d.Snapshot(path);
            Assert.That(good.learned, Is.EqualTo(1 << (int)Bread.Melon));
            Assert.That(good.fresh, Is.EqualTo(1 << (int)Bread.Melon));

            DaySave Broken(Action<DaySave> change)
            {
                var copy = d.Snapshot(path);
                change(copy);
                return copy;
            }
            // Each of these is refused as a whole. The wallet is kept, and so is a bread that was paid for.
            foreach (var bad in new[]
                     {
                         Broken(s => s.fresh = 1 << (int)Bread.Baguette),
                         Broken(s => s.fresh = -1),
                         Broken(s => s.fresh = 1),
                         Broken(s => { s.phase = Service.Idle; s.clock = 0; s.nextGuest = 0; }),
                     })
            {
                var kept = OvenDay.Restore(bad, path);
                Assert.That(kept.Day, Is.EqualTo(1));
                Assert.That(kept.Round, Is.EqualTo(1));
                Assert.That(kept.Phase, Is.EqualTo(Service.Order));
                Assert.That(kept.Gold, Is.EqualTo(1200));
                Assert.That(kept.Owns(Bread.Melon));
                Assert.That(kept.FreshMenu, Is.Empty);
            }
            // Bits that are not breads for sale are never taken as purchases.
            foreach (int mask in new[] { 1 << (int)Bread.Cheese, 1 << (int)Bread.Cake, 1 << (int)Bread.Pudding, 1, 1 << 20, -1 })
            {
                var kept = OvenDay.Restore(Broken(s => { s.learned = mask; s.fresh = 0; }), path);
                Assert.That(kept.MenuSize, Is.EqualTo(3), mask.ToString());
                Assert.That(kept.Gold, Is.EqualTo(1200), mask.ToString());
                Assert.That(kept.Phase, Is.EqualTo(Service.Order), mask.ToString());
            }
            // A guest cannot have ordered a bread the shop never bought.
            var day = new OvenDay();
            var queue = day.Snapshot(path);
            Assert.That(queue.queue.Length, Is.EqualTo(1));
            queue.queue[0].bread = (int)Bread.Melon;
            Assert.That(OvenDay.Restore(queue, path).Ticket.Id, Is.EqualTo(Bread.Cheese));
            queue.learned = 1 << (int)Bread.Melon;
            Assert.That(OvenDay.Restore(queue, path).Ticket.Id, Is.EqualTo(Bread.Melon));
            Assert.That(OvenDay.Restore(good, path).Fresh(Bread.Melon));
        }
    }
}
