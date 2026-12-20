using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Design queue Q2: docs/design-direction.md 2-1, checks 1, 2 and 4. Checks 3 (44pt tap target)
    // and 5 (never while walking on screen) belong to the screen, which this change does not touch.
    public sealed class BakerMoodCoreTests
    {
        static readonly Cue[] None = new Cue[0];

        // Plays whole days with a simple player and an optional mood watching every 100 ms tick.
        // Every burnEvery-th order is left in the oven until it burns. Returns the moods seen.
        static List<string> Play(OvenDay d, BakerMood mood, int days, int burnEvery, bool help, int tick = 100)
        {
            var seen = new List<string>();
            int orders = 0;
            bool burning = false;
            for (int guard = 0; guard < 2000000; guard++)
            {
                if (d.Phase == Service.Closed)
                {
                    if (d.Day >= days) break;
                    d.Tomorrow();
                }
                else if (d.Phase == Service.Recess) d.NextRound();
                else if (d.Phase == Service.Order)
                {
                    d.Use(Station.Board);
                    burning = burnEvery > 0 && ++orders % burnEvery == 0;
                }
                else if (d.Phase == Service.Dough) d.Use(Station.Hearth);
                else if (d.Phase == Service.Baking && !burning && d.Elapsed >= d.BakeMs) d.Use(Station.Hearth);
                else if (d.Phase == Service.Bread) d.Use(Station.Counter);
                d.Advance(tick);
                var cues = d.DrainCues();
                if (mood == null) continue;
                var started = mood.Observe(d.Day, d.Round, d.Phase, tick, false, cues);
                if (started != Mood.None) seen.Add($"{d.Day}.{d.Round}@{d.Clock}:{started}");
                if (help && mood.Current != Mood.None) mood.Help();
            }
            return seen;
        }

        static string Settlement(OvenDay d) =>
            $"{d.Day} {d.Round} {d.Phase} {d.Gold} {d.Best} {d.Combo} {d.Arrivals} " +
            $"{d.DayTally.served} {d.DayTally.orders} {d.DayTally.perfect} {d.DayTally.burnt} {d.DayTally.tips} " +
            $"{d.DayTally.gold} {d.DayTally.score} {d.DayTally.left}";

        [Test]
        public void TheSettlementIsTheSameWithOrWithoutTheMood()
        {
            // Check 1: the distractions never hold up an order, a bake or a sale.
            foreach (bool help in new[] { false, true })
            {
                var plain = new OvenDay();
                var watched = new OvenDay();
                Play(plain, null, 6, 4, false);
                var seen = Play(watched, new BakerMood(), 6, 4, help);
                Assert.That(Settlement(watched), Is.EqualTo(Settlement(plain)));
                Assert.That(seen.Any(s => s.EndsWith("Panic")), "the burnt trays set off Panic");
                Assert.That(seen.Any(s => s.EndsWith("Flour")), "some kneads leave flour on the face");
            }
        }

        [Test]
        public void EveryBurntTraySetsOffPanicEvenOnTheFirstDay()
        {
            var d = new OvenDay();
            var mood = new BakerMood();
            d.Use(Station.Board);
            d.Advance(OvenDay.KneadMs);
            mood.Observe(d.Day, d.Round, d.Phase, OvenDay.KneadMs, false, d.DrainCues());
            if (mood.Current == Mood.Flour) mood.Help();
            d.Use(Station.Hearth);
            d.Advance(d.BurnMs + OvenDay.DiscardMs);
            var cues = d.DrainCues();
            Assert.That(cues, Is.EqualTo(new[] { Cue.Burnt }));
            mood.Observe(d.Day, d.Round, d.Phase, d.BurnMs + OvenDay.DiscardMs, false, cues);
            Assert.That(mood.Current, Is.EqualTo(Mood.Panic));
            Assert.That(mood.Help(), Is.EqualTo(Reaction.Calm));
            Assert.That(mood.Current, Is.EqualTo(Mood.None));
            Assert.That(mood.Help(), Is.EqualTo(Reaction.None));
        }

        [Test]
        public void ATrayThatBurnsAsTheRoundClosesStillReportsItsPanic()
        {
            // The round settles in the same tick, so nothing stays on screen to help with.
            var mood = new BakerMood();
            Assert.That(mood.Observe(2, 3, Service.Closed, 100, false, new[] { Cue.Burnt }), Is.EqualTo(Mood.Panic));
            Assert.That(mood.Current, Is.EqualTo(Mood.None));
            Assert.That(mood.Observe(2, 3, Service.Closed, 100, false, None), Is.EqualTo(Mood.None));
        }

        [Test]
        public void ObserveReportsAMoodOnlyInTheTickItStarts()
        {
            var mood = new BakerMood();
            Assert.That(mood.Observe(2, 1, Service.Order, 100, false, new[] { Cue.Burnt }), Is.EqualTo(Mood.Panic));
            Assert.That(mood.Observe(2, 1, Service.Order, 100, false, None), Is.EqualTo(Mood.None));
            Assert.That(mood.Current, Is.EqualTo(Mood.Panic));
            // A second burnt tray while still panicking is reported again.
            Assert.That(mood.Observe(2, 1, Service.Order, 100, false, new[] { Cue.Burnt }), Is.EqualTo(Mood.Panic));
        }

        [Test]
        public void PanicTakesOverAnotherMood()
        {
            var mood = new BakerMood();
            mood.Observe(2, 1, Service.Idle, 0, false, None);
            for (int i = 0; i < 400 && mood.Current != Mood.Doze; i++)
            {
                // Each new round gives the doze another chance.
                mood.Observe(2 + i / 3, 1 + i % 3, Service.Idle, BakerMood.DozeIdleMs, false, None);
            }
            Assert.That(mood.Current, Is.EqualTo(Mood.Doze));
            mood.Observe(mood.Day, mood.Round, Service.Idle, 100, false, new[] { Cue.Burnt });
            Assert.That(mood.Current, Is.EqualTo(Mood.Panic));
        }

        [Test]
        public void ThereIsNoDozeOnTheFirstDayAndAtMostOnePerRound()
        {
            // Check 2, over many seeds: an empty shop all round long, helped awake every time.
            for (int day = 1; day <= 400; day++)
                for (int round = 1; round <= OvenDay.Rounds; round++)
                {
                    var mood = new BakerMood();
                    int dozes = 0;
                    for (int ms = 0; ms < OvenDay.RoundMs; ms += 100)
                    {
                        mood.Observe(day, round, Service.Idle, 100, false, None);
                        if (mood.Current == Mood.Doze)
                        {
                            dozes++;
                            Assert.That(mood.Help(), Is.EqualTo(Reaction.Stretch));
                        }
                    }
                    Assert.That(dozes, Is.LessThanOrEqualTo(day < BakerMood.DozeFromDay ? 0 : BakerMood.DozesPerRound),
                        $"day {day} round {round}");
                    Assert.That(mood.Dozes, Is.EqualTo(dozes));
                }
        }

        [Test]
        public void ADozeNeedsSixSecondsOfStandingInAnEmptyShop()
        {
            // Find a round whose dice say yes to the first roll.
            int day = 2, round = 1;
            for (; day < 500; day++)
            {
                var probe = new BakerMood();
                probe.Observe(day, round, Service.Idle, BakerMood.DozeIdleMs, false, None);
                if (probe.Current == Mood.Doze) break;
            }
            Assert.That(day, Is.LessThan(500));

            var mood = new BakerMood();
            mood.Observe(day, round, Service.Idle, BakerMood.DozeIdleMs - 1, false, None);
            Assert.That(mood.Current, Is.EqualTo(Mood.None));
            // Walking starts the count again.
            mood.Observe(day, round, Service.Idle, 100, true, None);
            Assert.That(mood.IdleMs, Is.EqualTo(0));
            mood.Observe(day, round, Service.Idle, BakerMood.DozeIdleMs - 1, false, None);
            Assert.That(mood.Current, Is.EqualTo(Mood.None));
            // So does work.
            mood.Observe(day, round, Service.Order, 100, false, None);
            Assert.That(mood.IdleMs, Is.EqualTo(0));
            mood.Observe(day, round, Service.Idle, BakerMood.DozeIdleMs, false, None);
            Assert.That(mood.Current, Is.EqualTo(Mood.Doze));
        }

        [Test]
        public void ADozeEndsByItselfWhenAGuestArrives()
        {
            var mood = new BakerMood();
            for (int i = 0; i < 400 && mood.Current != Mood.Doze; i++)
                mood.Observe(2 + i / 3, 1 + i % 3, Service.Idle, BakerMood.DozeIdleMs, false, None);
            Assert.That(mood.Current, Is.EqualTo(Mood.Doze));
            mood.Observe(mood.Day, mood.Round, Service.Order, 16, false, None);
            Assert.That(mood.Current, Is.EqualTo(Mood.None));
        }

        [Test]
        public void FlourFollowsAboutOneKneadInSeven()
        {
            int kneads = 0, flour = 0;
            for (int day = 1; day <= 1000; day++)
                for (int round = 1; round <= OvenDay.Rounds; round++)
                {
                    var mood = new BakerMood();
                    for (int k = 0; k < 4; k++)
                    {
                        mood.Observe(day, round, Service.Kneading, 100, false, None);
                        Assert.That(mood.Current, Is.EqualTo(Mood.None), "never while kneading");
                        mood.Observe(day, round, Service.Dough, 100, false, None);
                        kneads++;
                        if (mood.Current == Mood.Flour)
                        {
                            flour++;
                            Assert.That(mood.Help(), Is.EqualTo(Reaction.FlourShake));
                        }
                        mood.Observe(day, round, Service.Baking, 100, false, None);
                        Assert.That(mood.Current, Is.EqualTo(Mood.None), "only at the end of kneading");
                    }
                }
            double share = (double)flour / kneads;
            Assert.That(share, Is.InRange(.13, .17), $"{flour} of {kneads}");
        }

        [Test]
        public void MoodsEndWithTheRound()
        {
            var mood = new BakerMood();
            mood.Observe(3, 2, Service.Idle, 100, false, new[] { Cue.Burnt });
            Assert.That(mood.Current, Is.EqualTo(Mood.Panic));
            mood.Observe(3, 2, Service.Recess, 100, false, None);
            Assert.That(mood.Current, Is.EqualTo(Mood.None));
            mood.Observe(3, 3, Service.Idle, 100, false, None);
            Assert.That((mood.Day, mood.Round, mood.Dozes), Is.EqualTo((3, 3, 0)));
        }

        [Test]
        public void TheSameDayAndRoundGiveTheSameDistractionsAfterAReload()
        {
            // Check 4: a full play, and the same play saved and restored halfway through each round.
            var whole = Play(new OvenDay(), new BakerMood(), 5, 3, true);

            var d = new OvenDay();
            var mood = new BakerMood();
            var seen = new List<string>();
            int orders = 0, ticks = 0;
            bool burning = false;
            for (int guard = 0; guard < 2000000; guard++)
            {
                if (d.Phase == Service.Closed)
                {
                    if (d.Day >= 5) break;
                    d.Tomorrow();
                }
                else if (d.Phase == Service.Recess) d.NextRound();
                else if (d.Phase == Service.Order)
                {
                    d.Use(Station.Board);
                    burning = ++orders % 3 == 0;
                }
                else if (d.Phase == Service.Dough) d.Use(Station.Hearth);
                else if (d.Phase == Service.Baking && !burning && d.Elapsed >= d.BakeMs) d.Use(Station.Hearth);
                else if (d.Phase == Service.Bread) d.Use(Station.Counter);
                d.Advance(100);
                var cues = d.DrainCues();
                var started = mood.Observe(d.Day, d.Round, d.Phase, 100, false, cues);
                if (started != Mood.None) seen.Add($"{d.Day}.{d.Round}@{d.Clock}:{started}");
                if (mood.Current != Mood.None) mood.Help();
                // Save and reload the mood every 37 ticks, as a phone might at any moment.
                if (++ticks % 37 == 0) mood = BakerMood.Restore(Copy(mood.Snapshot()));
            }
            Assert.That(seen, Is.EqualTo(whole));
            Assert.That(whole.Count, Is.GreaterThan(5));
        }

        static MoodSave Copy(MoodSave s) => new MoodSave
        {
            version = s.version, day = s.day, round = s.round, mood = s.mood, last = s.last, dice = s.dice,
            dozes = s.dozes, idle = s.idle, rolled = s.rolled
        };

        [Test]
        public void AnUnreadableSaveGivesACalmBaker()
        {
            var good = new BakerMood();
            good.Observe(4, 2, Service.Idle, 100, false, new[] { Cue.Burnt });
            var save = good.Snapshot();
            Assert.That(BakerMood.Restore(Copy(save)).Current, Is.EqualTo(Mood.Panic));

            var broken = new List<Action<MoodSave>>
            {
                s => s.version = 0, s => s.day = 0, s => s.round = 4, s => s.mood = (Mood)9,
                s => s.last = (Service)99, s => s.dice = 0, s => s.dozes = 2, s => s.idle = -1,
                s => { s.mood = Mood.Doze; s.dozes = 0; },
                s => { s.mood = Mood.Doze; s.dozes = 1; s.day = 1; },
            };
            foreach (var breakIt in broken)
            {
                var s = Copy(save);
                breakIt(s);
                var m = BakerMood.Restore(s);
                Assert.That((m.Day, m.Round, m.Current, m.Dozes), Is.EqualTo((1, 1, Mood.None, 0)));
            }
            Assert.That(BakerMood.Restore(null).Current, Is.EqualTo(Mood.None));
        }

        [Test]
        public void TheMoodKeepsItsOwnDice()
        {
            // The day's orders come from the day's dice; the mood's rolls must not shift them.
            var plain = new OvenDay();
            var watched = new OvenDay();
            var mood = new BakerMood();
            for (int i = 0; i < 3000; i++)
            {
                plain.Advance(100);
                watched.Advance(100);
                mood.Observe(watched.Day, watched.Round, watched.Phase, 100, false, watched.DrainCues());
                Assert.That(watched.NextArrival, Is.EqualTo(plain.NextArrival));
                Assert.That(watched.Waiting, Is.EqualTo(plain.Waiting));
            }
        }
    }
}
