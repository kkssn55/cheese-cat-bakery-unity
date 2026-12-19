using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Design queue Q1: docs/design-direction.md 1-1, checks 1-3.
    public sealed class FeedbackCoreTests
    {
        sealed class Recorder : IFeedbackOutput
        {
            public readonly List<string> Sounds = new List<string>();
            public readonly List<Pulse> Pulses = new List<Pulse>();
            public void Sound(CueStyle style) => Sounds.Add(style.Sound);
            public void Haptic(Pulse pulse) => Pulses.Add(pulse);
        }

        // Kneads and bakes the head order, returning the cues raised by taking it out at bakeMs.
        static List<Cue> TakeAt(OvenDay d, int bakeMs)
        {
            Assert.That(d.Use(Station.Board));
            d.Advance(OvenDay.KneadMs);
            Assert.That(d.Use(Station.Hearth));
            d.DrainCues();
            d.Advance(bakeMs);
            Assert.That(d.Use(Station.Hearth));
            return d.DrainCues();
        }

        [TestCase(4200, Cue.TakeGood)]
        [TestCase(5699, Cue.TakeGood)]
        [TestCase(5700, Cue.TakePerfect)]
        [TestCase(6300, Cue.TakePerfect)]
        [TestCase(6301, Cue.TakeGood)]
        [TestCase(6899, Cue.TakeGood)]
        [TestCase(6900, Cue.Burnt)]
        public void TakingOutRaisesExactlyOneCueForTheGrade(int bakeMs, Cue expected)
        {
            var d = new OvenDay();
            Assert.That(TakeAt(d, bakeMs), Is.EqualTo(new[] { expected }));
            // The cue is raised in the same call that changes the state, not on a later tick.
            Assert.That(d.Phase, Is.EqualTo(expected == Cue.Burnt ? Service.Order : Service.Bread));
        }

        [Test]
        public void RawHasItsOwnCueEvenThoughTheScreenNeverOffersIt()
        {
            Assert.That(Feedback.Take(BakeGrade.Raw), Is.EqualTo(Cue.TakeRaw));
            Assert.That(Feedback.Take(BakeGrade.Under), Is.EqualTo(Cue.TakeGood));
            Assert.That(Feedback.Take(BakeGrade.Over), Is.EqualTo(Cue.TakeGood));
        }

        [Test]
        public void AnAutomaticallyDiscardedTrayRaisesOneBurntCue()
        {
            var d = new OvenDay();
            Assert.That(d.Use(Station.Board));
            d.Advance(OvenDay.KneadMs);
            Assert.That(d.Use(Station.Hearth));
            d.DrainCues();
            d.Advance(d.BurnMs + OvenDay.DiscardMs);
            Assert.That(d.DrainCues(), Is.EqualTo(new[] { Cue.Burnt }));
            Assert.That(d.Phase, Is.EqualTo(Service.Order));
        }

        [Test]
        public void ServingRaisesOneSaleAndTheRoundsEndOnce()
        {
            var d = new OvenDay();
            TakeAt(d, 6000);
            Assert.That(d.Use(Station.Counter));
            d.Advance(OvenDay.ServeMs);
            Assert.That(d.DrainCues(), Is.EqualTo(new[] { Cue.Sale }));
            d.Advance(d.RoundLeftMs);
            Assert.That(d.DrainCues(), Is.EqualTo(new[] { Cue.RoundEnd }));
            d.Advance(60000);
            Assert.That(d.DrainCues(), Is.Empty, "A settled card must not raise more cues");

            var all = new List<Cue>();
            while (!d.Closed)
            {
                if (d.Phase == Service.Recess) Assert.That(d.NextRound());
                else d.Advance(1000);
                all.AddRange(d.DrainCues());
            }
            Assert.That(all.Count(c => c == Cue.RoundEnd), Is.EqualTo(1));
            Assert.That(all.Count(c => c == Cue.DayEnd), Is.EqualTo(1));
            Assert.That(all.Last(), Is.EqualTo(Cue.DayEnd));
        }

        [Test]
        public void ReloadingNeverReplaysFeedback()
        {
            var d = new OvenDay();
            var path = new BakerPath();
            TakeAt(d, 6000);
            Assert.That(d.Use(Station.Counter));
            d.Advance(OvenDay.ServeMs);
            Assert.That(d.PendingCues, Is.Not.Empty);
            var copy = OvenDay.Restore(d.Snapshot(path), path);
            Assert.That(copy.Phase, Is.EqualTo(d.Phase));
            Assert.That(copy.PendingCues, Is.Empty);
        }

        [Test]
        public void ANewRoundOrDayStartsWithNoLeftoverCues()
        {
            // Settle round one and skip the drain the screen normally does every frame.
            var d = new OvenDay();
            TakeAt(d, 6000);
            Assert.That(d.Use(Station.Counter));
            d.Advance(OvenDay.ServeMs);
            d.Advance(d.RoundLeftMs);
            Assert.That(d.Phase, Is.EqualTo(Service.Recess));
            Assert.That(d.PendingCues, Is.EqualTo(new[] { Cue.Sale, Cue.RoundEnd }));
            Assert.That(d.NextRound());
            Assert.That(d.PendingCues, Is.Empty, "Round two must not replay round one's cues");

            while (!d.Closed)
            {
                if (d.Phase == Service.Recess) Assert.That(d.NextRound());
                else d.Advance(1000);
            }
            Assert.That(d.PendingCues.Last(), Is.EqualTo(Cue.DayEnd));
            Assert.That(d.Tomorrow());
            Assert.That(d.PendingCues, Is.Empty, "The next day must not replay the day's end");

            // Clearing does not swallow the new round's own cues.
            d.Advance(d.RoundLeftMs);
            Assert.That(d.DrainCues(), Is.EqualTo(new[] { Cue.RoundEnd }));
        }

        [Test]
        public void SettingsUseTheShopKeysAndNameTheirState()
        {
            Assert.That(FeedbackSettings.SoundKey, Is.EqualTo("cheesecat.atelier.v1.audio"));
            Assert.That(FeedbackSettings.HapticsKey, Is.EqualTo("cheesecat.atelier.v1.haptics"));
            // Default on (1); any other stored value is off, and toggling round-trips.
            Assert.That(FeedbackSettings.Read(1), Is.True);
            Assert.That(FeedbackSettings.Read(0), Is.False);
            Assert.That(FeedbackSettings.Read(2), Is.False);
            foreach (bool on in new[] { true, false })
                Assert.That(FeedbackSettings.Read(FeedbackSettings.Store(on)), Is.EqualTo(on));
            Assert.That(FeedbackSettings.SoundLabel(true), Is.EqualTo("소리 켜짐"));
            Assert.That(FeedbackSettings.SoundLabel(false), Is.EqualTo("소리 꺼짐"));
            Assert.That(FeedbackSettings.HapticsLabel(true), Is.EqualTo("진동 켜짐"));
            Assert.That(FeedbackSettings.HapticsLabel(false), Is.EqualTo("진동 꺼짐"));
        }

        [Test]
        public void TurningHapticsOffMidShiftSilencesOnlyPulses()
        {
            var output = new Recorder();
            var router = new FeedbackRouter();
            var perfect = new[] { Cue.TakePerfect };
            router.Play(perfect, output);
            router.Haptics = false;
            router.Play(perfect, output);
            router.Haptics = true;
            router.Play(perfect, output);
            Assert.That(output.Sounds.Count, Is.EqualTo(3));
            Assert.That(output.Pulses, Is.EqualTo(new[] { Pulse.Double, Pulse.Double }));
        }

        [Test]
        public void EveryCueHasASoundAndKnownHaptic()
        {
            foreach (Cue cue in Enum.GetValues(typeof(Cue)))
            {
                var style = Feedback.Of(cue);
                Assert.That(style.Sound, Does.StartWith("sfx_"), cue.ToString());
                Assert.That(style.Pitch, Is.InRange(.5f, 3f), cue.ToString());
                Assert.That(style.Volume, Is.InRange(.05f, 1f), cue.ToString());
            }
            Assert.That(Feedback.Of(Cue.TakePerfect).Haptic, Is.EqualTo(Pulse.Double));
            Assert.That(Feedback.Of(Cue.Burnt).Haptic, Is.EqualTo(Pulse.None));
        }

        [TestCase(true, true, 7, 5)]
        [TestCase(false, true, 0, 5)]
        [TestCase(true, false, 7, 0)]
        [TestCase(false, false, 0, 0)]
        public void SettingsSilenceSoundAndHapticsSeparately(bool sound, bool haptics, int sounds, int pulses)
        {
            var output = new Recorder();
            var router = new FeedbackRouter { Sound = sound, Haptics = haptics };
            var cues = (Cue[])Enum.GetValues(typeof(Cue));
            Assert.That(router.Play(cues, output), Is.EqualTo(sounds));
            Assert.That(output.Sounds.Count, Is.EqualTo(sounds));
            Assert.That(output.Pulses.Count, Is.EqualTo(pulses));
        }
    }
}
