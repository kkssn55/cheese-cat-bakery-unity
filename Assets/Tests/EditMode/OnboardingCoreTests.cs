using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Issue #4 §5 / issue #14: the first three minutes.
    public sealed class OnboardingCoreTests
    {
        static Onboarding Reload(Onboarding lessons)
        {
            var copy = Onboarding.Restore(lessons.Snapshot());
            Assert.That(copy, Is.Not.Null);
            Assert.That(Same(copy.Snapshot(), lessons.Snapshot()));
            return copy;
        }

        static bool Same(LessonSave a, LessonSave b) => a.version == b.version && a.step == b.step && a.name == b.name &&
            a.coat == b.coat && a.gift == b.gift && a.pot == b.pot && a.decor == b.decor && a.shared == b.shared &&
            a.skipped == b.skipped;

        // What the shop does every frame: set the assist, advance, follow, save and reload.
        static Onboarding Frame(Onboarding lessons, OvenDay day, int ms = 0)
        {
            day.AssistMs = lessons.Assist(day);
            day.Advance(ms);
            lessons.Follow(day);
            day.AssistMs = lessons.Assist(day);
            return Reload(lessons);
        }

        static Onboarding Started(out OvenDay day)
        {
            var lessons = new Onboarding();
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Profile));
            Assert.That(lessons.Begin("보리", Coat.Calico));
            Assert.That(lessons.Begin("다시", Coat.Milk), Is.False);
            day = new OvenDay();
            return Frame(lessons, day);
        }

        // Plays the first order and takes the tray at exactly `takeMs` of heat.
        static Onboarding FirstTray(Onboarding lessons, OvenDay day, int takeMs)
        {
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Order));
            Assert.That(day.Use(Station.Board));
            lessons = Frame(lessons, day);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Oven));
            lessons = Frame(lessons, day, OvenDay.KneadMs);
            Assert.That(day.Phase, Is.EqualTo(Service.Dough));
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Oven));
            Assert.That(day.Use(Station.Hearth));
            lessons = Frame(lessons, day, takeMs);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Take));
            Assert.That(day.Elapsed, Is.EqualTo(takeMs));
            return lessons;
        }

        [TestCase("보리", "보리")]
        [TestCase("  보리  ", "보리")]
        [TestCase("치즈 냥이", "치즈 냥이")]
        [TestCase("a    b", "a b")]
        [TestCase("가나다라마바사아자차", "가나다라마바사아")]
        [TestCase("<b>냥</b>", "b냥b")]
        [TestCase("냥\u0000\u200B\n", "냥")]
        [TestCase("\uD83D\uDE00냥\uD83D\uDC31", "냥")]
        [TestCase("", Onboarding.DefaultName)]
        [TestCase("   ", Onboarding.DefaultName)]
        [TestCase("\uD83D\uDE00", Onboarding.DefaultName)]
        [TestCase(null, Onboarding.DefaultName)]
        public void NamesKeepOnlyLettersTheShopCanDraw(string raw, string expected)
        {
            var name = Onboarding.Clean(raw);
            Assert.That(name, Is.EqualTo(expected));
            Assert.That(name.Length, Is.InRange(1, Onboarding.MaxName));
            Assert.That(Onboarding.Clean(name), Is.EqualTo(name));
        }

        [Test]
        public void TheFirstThreeMinutesPayTheGiftPotAndDecorationOnce()
        {
            var lessons = Started(out var day);
            Assert.That(lessons.Name, Is.EqualTo("보리"));
            Assert.That(lessons.Coat, Is.EqualTo(Coat.Calico));
            // §3: the first round still has exactly one guest, ordering one cheese bread.
            Assert.That(day.Waiting, Is.EqualTo(1));
            Assert.That(day.Ticket.Id, Is.EqualTo(Bread.Cheese));
            Assert.That(day.Count, Is.EqualTo(1));
            Assert.That(day.AssistMs, Is.EqualTo(Onboarding.AssistMs));

            // 4.9 s is "normal" for cheese without help, perfect with the first-take assist.
            lessons = FirstTray(lessons, day, 4900);
            Assert.That(day.Heat, Is.EqualTo(BakeGrade.Perfect));
            Assert.That(day.Use(Station.Hearth));
            Assert.That(day.Grade, Is.EqualTo(BakeGrade.Perfect));
            lessons = Frame(lessons, day);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Serve));
            Assert.That(day.AssistMs, Is.Zero);
            Assert.That(day.Use(Station.Counter));
            lessons = Frame(lessons, day, OvenDay.ServeMs + OvenDay.CheerMs);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Payday));
            Assert.That(day.Gold, Is.Zero, "Gold reaches the wallet only at the settlement");
            Assert.That(lessons.Holding(day), Is.False);
            Assert.That(lessons.Collect(day), Is.False);

            lessons = Frame(lessons, day, OvenDay.RoundMs);
            Assert.That(day.Phase, Is.EqualTo(Service.Recess));
            Assert.That(day.Arrivals, Is.EqualTo(1));
            int round = 10 * 150 / 100 + 10 * OvenDay.TipPercent / 100;
            Assert.That(round, Is.EqualTo(17));
            Assert.That(day.Gold, Is.EqualTo(round));
            Assert.That(lessons.Holding(day));
            Assert.That(lessons.Carding(day), Is.False, "The first settlement card is shown first");

            Assert.That(lessons.Collect(day));
            Assert.That(lessons.Collect(day), Is.False);
            lessons = Frame(lessons, day);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Pot));
            Assert.That(lessons.Gift);
            Assert.That(day.Gold, Is.EqualTo(round + Onboarding.OpeningGift));
            Assert.That(lessons.Carding(day));
            Assert.That(lessons.ClaimDecor(day), Is.False);

            Assert.That(lessons.PlacePot(day));
            Assert.That(lessons.PlacePot(day), Is.False);
            lessons = Frame(lessons, day);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Decor));
            Assert.That(lessons.Pot);
            Assert.That(day.Gold, Is.EqualTo(round + Onboarding.OpeningGift - Onboarding.PotCost));

            Assert.That(lessons.ClaimDecor(day));
            Assert.That(lessons.ClaimDecor(day), Is.False);
            lessons = Frame(lessons, day);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Share));
            Assert.That(day.Gold, Is.EqualTo(round + Onboarding.OpeningGift - Onboarding.PotCost + Onboarding.DecorReward));
            Assert.That(lessons.Holding(day));

            Assert.That(lessons.Share(false));
            lessons = Frame(lessons, day);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Done));
            Assert.That(lessons.Shared, Is.False);
            Assert.That(lessons.Skipped, Is.False);
            Assert.That(lessons.Holding(day), Is.False);
            Assert.That(day.Gold, Is.EqualTo(47));

            // Free play: the second round follows the normal rules, without assist.
            Assert.That(day.NextRound());
            lessons = Frame(lessons, day);
            Assert.That(day.Round, Is.EqualTo(2));
            Assert.That(day.AssistMs, Is.Zero);
            Assert.That(lessons.Follow(day), Is.False);
            Assert.That(day.Gold, Is.EqualTo(47));
        }

        [TestCase(4899, BakeGrade.Under)]
        [TestCase(4900, BakeGrade.Perfect)]
        [TestCase(7100, BakeGrade.Perfect)]
        [TestCase(7101, BakeGrade.Burnt)]
        public void TheFirstTakeWidensThePerfectWindowByPointEightSeconds(int takeMs, BakeGrade expected)
        {
            var lessons = FirstTray(Started(out var day), day, takeMs);
            Assert.That(day.AssistMs, Is.EqualTo(800));
            Assert.That(day.Heat, Is.EqualTo(expected));
            Assert.That(day.BurnMs, Is.EqualTo(7101));
            Assert.That(day.Use(Station.Hearth));
            lessons = Frame(lessons, day);
            Assert.That(day.AssistMs, Is.Zero);
            if (expected == BakeGrade.Burnt)
            {
                // A burnt first tray ends the assist. The guest still waits for a normal remake.
                Assert.That(day.Phase, Is.EqualTo(Service.Order));
                Assert.That(day.DayTally.burnt, Is.EqualTo(1));
                Assert.That(lessons.Step, Is.EqualTo(Lesson.Order));
                lessons = FirstTray(lessons, day, 4900);
                Assert.That(day.AssistMs, Is.Zero);
                Assert.That(day.Heat, Is.EqualTo(BakeGrade.Under));
            }
            else
            {
                Assert.That(day.Grade, Is.EqualTo(expected));
                Assert.That(lessons.Step, Is.EqualTo(Lesson.Serve));
            }
        }

        [Test]
        public void TheAssistedTrayBurnsAndIsThrownAwayLater()
        {
            var lessons = FirstTray(Started(out var day), day, 6000);
            Assert.That(day.RemainingMs, Is.EqualTo(1101));
            lessons = Frame(lessons, day, 1100);
            Assert.That(day.Heat, Is.EqualTo(BakeGrade.Perfect));
            lessons = Frame(lessons, day, 1);
            Assert.That(day.Heat, Is.EqualTo(BakeGrade.Burnt));
            Assert.That(day.AssistMs, Is.EqualTo(800), "The assist lasts until the tray leaves the oven");
            lessons = Frame(lessons, day, OvenDay.DiscardMs - 1);
            Assert.That(day.Phase, Is.EqualTo(Service.Baking));
            lessons = Frame(lessons, day, 1);
            Assert.That(day.Phase, Is.EqualTo(Service.Order));
            Assert.That(day.AssistMs, Is.Zero);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Order));
        }

        [Test]
        public void AssistedGradesWidenOnlyThePerfectEdges()
        {
            foreach (var r in Recipe.All)
            {
                int t = r.Seconds;
                for (int ms = 0; ms <= t * 1300; ms += 7)
                {
                    Assert.That(Grading.Of(ms, t, 0), Is.EqualTo(Grading.Of(ms, t)));
                    var plain = Grading.Of(ms, t);
                    var helped = Grading.Of(ms, t, Onboarding.AssistMs);
                    if (plain == BakeGrade.Perfect || plain == BakeGrade.Raw) Assert.That(helped, Is.EqualTo(plain));
                    if (helped == BakeGrade.Raw) Assert.That(plain, Is.EqualTo(BakeGrade.Raw));
                }
                Assert.That(Grading.Of(t * Grading.PerfectStart - 800, t, 800), Is.EqualTo(BakeGrade.Perfect));
                Assert.That(Grading.Of(t * Grading.PerfectStart - 801, t, 800), Is.EqualTo(BakeGrade.Under));
                Assert.That(Grading.Of(t * Grading.PerfectEnd + 800, t, 800), Is.EqualTo(BakeGrade.Perfect));
                Assert.That(Grading.BurnAt(t, 800), Is.EqualTo(Math.Max(t * Grading.BurnStart, t * Grading.PerfectEnd + 801)));
                Assert.That(Grading.BurnAt(t), Is.EqualTo(t * Grading.BurnStart));
            }
            // Croissant (9 s) keeps a short "over" zone: 10.251–10.349 s.
            Assert.That(Grading.Of(10251, 9, 800), Is.EqualTo(BakeGrade.Over));
            Assert.That(Grading.Of(10350, 9, 800), Is.EqualTo(BakeGrade.Burnt));
            Assert.That(() => Grading.Of(0, 6, -1), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void SkippingEndsTheLessonsWithoutRewards()
        {
            var day = new OvenDay();
            var early = new[] { new Onboarding(), Started(out _), FirstTray(Started(out var baking), baking, 3000) };
            foreach (var lessons in early)
            {
                lessons.Skip();
                Assert.That(lessons.Step, Is.EqualTo(Lesson.Done));
                Assert.That(lessons.Skipped);
                Assert.That(lessons.Assist(day), Is.Zero);
                Assert.That(lessons.Assist(baking), Is.Zero);
                Assert.That(lessons.Holding(day), Is.False);
                Assert.That(lessons.Collect(day), Is.False);
                Assert.That(lessons.PlacePot(day), Is.False);
                Assert.That(lessons.Begin("보리", Coat.Milk), Is.False);
                Assert.That(day.Gold, Is.Zero);
                Assert.That(Reload(lessons).Skipped);
            }
            // Skipping at the pot card keeps the gift that was already paid and adds nothing.
            var l = Started(out var d);
            l = FirstTray(l, d, 6000);
            d.Use(Station.Hearth);
            d.Use(Station.Counter);
            l = Frame(l, d, OvenDay.RoundMs);
            Assert.That(l.Collect(d));
            int gold = d.Gold;
            l.Skip();
            Assert.That(l.Holding(d), Is.False);
            Assert.That(d.Gold, Is.EqualTo(gold));
            Assert.That(d.NextRound());
        }

        [Test]
        public void AFirstRoundWithoutAServedOrderStillReachesTheGift()
        {
            var lessons = Started(out var day);
            // The guest leaves after 40 s of waiting; the round ends with nothing served.
            lessons = Frame(lessons, day, OvenDay.PatienceMaxMs);
            Assert.That(day.Waiting, Is.Zero);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Order));
            Assert.That(day.AssistMs, Is.EqualTo(Onboarding.AssistMs));
            lessons = Frame(lessons, day, OvenDay.RoundMs);
            Assert.That(day.Phase, Is.EqualTo(Service.Recess));
            Assert.That(day.Arrivals, Is.EqualTo(1));
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Payday));
            Assert.That(lessons.Collect(day));
            Assert.That(day.Gold, Is.EqualTo(Onboarding.OpeningGift));
            Assert.That(lessons.PlacePot(day));
            Assert.That(day.Gold, Is.Zero);
        }

        [Test]
        public void ReturningToTheShopNeverPaysTheGiftTwice()
        {
            var lessons = Started(out var day);
            lessons = Frame(lessons, day, OvenDay.RoundMs);
            Assert.That(lessons.Collect(day));
            int gold = day.Gold;
            for (int i = 0; i < 3; i++)
            {
                lessons = Reload(lessons);
                Assert.That(lessons.Collect(day), Is.False);
                lessons.Follow(day);
            }
            Assert.That(day.Gold, Is.EqualTo(gold));
            // A pot that cannot be paid stays unplaced.
            Assert.That(day.Spend(day.Gold));
            Assert.That(lessons.CanPlacePot(day), Is.False);
            Assert.That(lessons.PlacePot(day), Is.False);
            Assert.That(lessons.Step, Is.EqualTo(Lesson.Pot));
        }

        [Test]
        public void TheWalletRefusesPaymentsThatDoNotFit()
        {
            var day = new OvenDay();
            Assert.That(day.Spend(1), Is.False);
            Assert.That(day.Spend(0), Is.False);
            Assert.That(day.Earn(0), Is.False);
            Assert.That(day.Earn(-5), Is.False);
            Assert.That(day.Earn(40));
            Assert.That(day.Spend(-1), Is.False);
            Assert.That(day.Spend(41), Is.False);
            Assert.That(day.Spend(40));
            Assert.That(day.Gold, Is.Zero);
            Assert.That(day.Earn(OvenDay.MaxGold));
            Assert.That(day.Earn(1), Is.False);
            Assert.That(day.Gold, Is.EqualTo(OvenDay.MaxGold));
            day.AssistMs = -3;
            Assert.That(day.AssistMs, Is.Zero);
            day.AssistMs = int.MaxValue;
            Assert.That(day.AssistMs, Is.EqualTo(OvenDay.MaxAssistMs));
        }

        [Test]
        public void TheAssistedTrayCanBeSavedUntilItIsThrownAway()
        {
            var lessons = FirstTray(Started(out var day), day, 7101 + OvenDay.DiscardMs - 1);
            var path = new BakerPath();
            var copy = OvenDay.Restore(day.Snapshot(path), path);
            Assert.That(copy.Phase, Is.EqualTo(Service.Baking));
            Assert.That(copy.Elapsed, Is.EqualTo(day.Elapsed));
            copy.AssistMs = lessons.Assist(copy);
            copy.Advance(1);
            Assert.That(copy.Phase, Is.EqualTo(Service.Order));
        }

        [Test]
        public void BrokenLessonSavesAreRefused()
        {
            Assert.That(Onboarding.Restore(null), Is.Null);
            Func<Action<LessonSave>, LessonSave> broken = change =>
            {
                var s = new Onboarding().Snapshot();
                change(s);
                return s;
            };
            Assert.That(Onboarding.Restore(broken(s => { })), Is.Not.Null);
            var bad = new[]
            {
                broken(s => s.version = 2),
                broken(s => s.step = (Lesson)99),
                broken(s => s.coat = (Coat)9),
                broken(s => s.name = null),
                broken(s => s.name = "\uD83D\uDE00"),
                broken(s => s.name = "가나다라마바사아자"),
                broken(s => s.name = " 보리"),
                broken(s => { s.step = Lesson.Order; s.gift = true; }),
                broken(s => { s.step = Lesson.Pot; s.gift = true; s.pot = true; }),
                broken(s => { s.step = Lesson.Decor; s.gift = true; }),
                broken(s => { s.step = Lesson.Share; s.gift = true; s.pot = true; }),
                broken(s => { s.step = Lesson.Done; s.gift = true; s.pot = true; }),
                broken(s => { s.step = Lesson.Done; s.decor = true; s.skipped = true; }),
                broken(s => { s.step = Lesson.Share; s.gift = s.pot = s.decor = s.shared = true; }),
                broken(s => { s.step = Lesson.Order; s.skipped = true; }),
                broken(s => { s.step = Lesson.Done; s.skipped = true; s.shared = true; }),
            };
            foreach (var s in bad) Assert.That(Onboarding.Restore(s), Is.Null);
            var good = new[]
            {
                broken(s => { s.step = Lesson.Pot; s.gift = true; }),
                broken(s => { s.step = Lesson.Pot; }),
                broken(s => { s.step = Lesson.Decor; s.gift = s.pot = true; }),
                broken(s => { s.step = Lesson.Done; s.gift = s.pot = s.decor = s.shared = true; }),
                broken(s => { s.step = Lesson.Done; s.skipped = true; }),
                broken(s => { s.step = Lesson.Done; s.gift = s.pot = true; s.skipped = true; }),
            };
            foreach (var s in good) Assert.That(Onboarding.Restore(s), Is.Not.Null);
            Assert.That(Onboarding.Finished().Active, Is.False);
            Assert.That(Onboarding.Finished().Assist(new OvenDay()), Is.Zero);
        }
    }
}
