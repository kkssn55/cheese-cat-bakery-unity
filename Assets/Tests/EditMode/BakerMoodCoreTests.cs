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
            // Check 2, over many seeds. Each round has nine separate empty spells of six seconds, so
            // without the limit most rounds would doze more than once. Helped awake every time.
            int roundsWithADoze = 0;
            for (int day = 1; day <= 400; day++)
                for (int round = 1; round <= OvenDay.Rounds; round++)
                {
                    var mood = new BakerMood();
                    int dozes = 0;
                    for (int spell = 0; spell < 9; spell++)
                    {
                        for (int ms = 0; ms < BakerMood.DozeIdleMs; ms += 100)
                        {
                            mood.Observe(day, round, Service.Idle, 100, false, None);
                            if (mood.Current == Mood.Doze)
                            {
                                dozes++;
                                Assert.That(mood.Help(), Is.EqualTo(Reaction.Stretch));
                            }
                        }
                        mood.Observe(day, round, Service.Order, 100, false, None);
                    }
                    Assert.That(dozes, Is.LessThanOrEqualTo(day < BakerMood.DozeFromDay ? 0 : BakerMood.DozesPerRound),
                        $"day {day} round {round}");
                    Assert.That(mood.Dozes, Is.EqualTo(dozes));
                    if (dozes > 0) roundsWithADoze++;
                }
            // Nine rolls at DozePercent: nearly every round from day 2 dozes once.
            Assert.That(roundsWithADoze, Is.GreaterThan(399 * OvenDay.Rounds * 9 / 10));
        }

        [Test]
        public void OneEmptySpellGivesOneRoll()
        {
            // A spell whose roll failed stays awake however long it lasts; the next spell rolls again.
            int failed = 0, dozedLater = 0;
            for (int day = 2; day <= 400; day++)
            {
                var mood = new BakerMood();
                mood.Observe(day, 1, Service.Idle, BakerMood.DozeIdleMs, false, None);
                if (mood.Current == Mood.Doze) continue;
                failed++;
                for (int ms = 0; ms < 40000; ms += 100)
                    mood.Observe(day, 1, Service.Idle, 100, false, None);
                Assert.That(mood.Current, Is.EqualTo(Mood.None), $"day {day}");
                for (int spell = 0; spell < 20 && mood.Current != Mood.Doze; spell++)
                {
                    mood.Observe(day, 1, Service.Order, 100, false, None);
                    mood.Observe(day, 1, Service.Idle, BakerMood.DozeIdleMs, false, None);
                }
                if (mood.Current == Mood.Doze) dozedLater++;
            }
            Assert.That(failed, Is.GreaterThan(200));
            Assert.That(dozedLater, Is.GreaterThan(failed * 9 / 10));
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
        public void AKneadCoveredByOneLongTickStillRollsForFlour()
        {
            // A slow frame can take the day from Order straight to Dough; the knead still happened.
            int kneads = 0, flour = 0;
            for (int day = 1; day <= 1000; day++)
                for (int round = 1; round <= OvenDay.Rounds; round++)
                {
                    var mood = new BakerMood();
                    mood.Observe(day, round, Service.Order, 100, false, None);
                    mood.Observe(day, round, Service.Dough, OvenDay.KneadMs, false, None);
                    kneads++;
                    if (mood.Current == Mood.Flour) flour++;
                    // Staying in Dough is not another knead.
                    mood.Help();
                    mood.Observe(day, round, Service.Dough, 100, false, None);
                    Assert.That(mood.Current, Is.EqualTo(Mood.None));
                }
            Assert.That((double)flour / kneads, Is.InRange(.12, .18), $"{flour} of {kneads}");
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

        [Test]
        public void DozesAlsoComeAtTheSameMomentsAfterAReload()
        {
            // Check 4 with dozes: the play above has none, so this script has long empty spells.
            List<string> Run(bool reload)
            {
                var mood = new BakerMood();
                var seen = new List<string>();
                int ticks = 0;
                for (int day = 2; day <= 40; day++)
                    for (int round = 1; round <= OvenDay.Rounds; round++)
                        for (int t = 0; t < 600; t++)
                        {
                            // 20 s cycles: 9 s empty, a 2.4 s knead, dough, a bake, now and then burnt.
                            int c = t % 200;
                            var phase = c < 90 ? Service.Idle : c < 94 ? Service.Order : c < 118 ? Service.Kneading :
                                c < 124 ? Service.Dough : c < 180 ? Service.Baking : Service.Serving;
                            var cues = c == 180 && (t + day + round) % 5 == 0 ? new[] { Cue.Burnt } : None;
                            var started = mood.Observe(day, round, phase, 100, false, cues);
                            if (started != Mood.None) seen.Add($"{day}.{round}@{t}:{started}");
                            // Help only now and then, so moods also sit through saves.
                            if (mood.Current != Mood.None && t % 7 == 0) mood.Help();
                            if (reload && ++ticks % 37 == 0) mood = BakerMood.Restore(Copy(mood.Snapshot()));
                        }
                return seen;
            }
            var whole = Run(false);
            Assert.That(Run(true), Is.EqualTo(whole));
            foreach (var kind in new[] { "Doze", "Flour", "Panic" })
                Assert.That(whole.Count(s => s.EndsWith(kind)), Is.GreaterThan(10), kind);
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
                s => s.last = Service.Recess,
                s => { s.idle = 100; s.last = Service.Order; },
                s => { s.rolled = true; s.idle = BakerMood.DozeIdleMs - 1; },
                s => { s.mood = Mood.Doze; s.dozes = 1; s.last = Service.Baking; s.idle = 0; },
                // A mood left over after the round settled; nothing else in these saves is wrong
                // (PR #28 review: the settling rule had no case of its own).
                s => { s.last = Service.Recess; s.idle = 0; s.rolled = false; },
                s => { s.last = Service.Closed; s.idle = 0; s.rolled = false; },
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
            // The day's orders come from the day's dice; the mood's rolls must not shift them. Two
            // identical plays in lock step over three days, one watched (and rolling) every tick.
            var plain = new OvenDay();
            var watched = new OvenDay();
            var mood = new BakerMood();
            int rolls = 0, ticks = 0;
            for (int guard = 0; guard < 400000 && watched.Day <= 3; guard++)
            {
                foreach (var d in new[] { plain, watched })
                {
                    if (d.Phase == Service.Closed) d.Tomorrow();
                    else if (d.Phase == Service.Recess) d.NextRound();
                    else if (d.Phase == Service.Order) d.Use(Station.Board);
                    else if (d.Phase == Service.Dough) d.Use(Station.Hearth);
                    else if (d.Phase == Service.Baking && d.Elapsed >= d.BakeMs) d.Use(Station.Hearth);
                    else if (d.Phase == Service.Bread) d.Use(Station.Counter);
                    d.Advance(100);
                }
                plain.DrainCues();
                var before = mood.Snapshot().dice;
                mood.Observe(watched.Day, watched.Round, watched.Phase, 100, false, watched.DrainCues());
                if (mood.Snapshot().dice != before && mood.Day == watched.Day && mood.Round == watched.Round) rolls++;
                ticks++;
                Assert.That((watched.Day, watched.Round, watched.Phase, watched.NextArrival, watched.Waiting, watched.Gold),
                    Is.EqualTo((plain.Day, plain.Round, plain.Phase, plain.NextArrival, plain.Waiting, plain.Gold)));
            }
            Assert.That(watched.Day, Is.EqualTo(4));
            Assert.That(rolls, Is.GreaterThan(20), $"the mood rolled its dice {rolls} times in {ticks} ticks");
        }
    }
}
