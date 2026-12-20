using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    // Issue #4 section 8: the wave is signed off on joints that move. These are the rules the baker's
    // arm follows while the Wave clip plays, and the measures every motion check uses.
    public sealed class WaveArmCoreTests
    {
        const int Rate = Acceptance.MotionSamplesPerSecond;

        static List<float> Samples(Func<float, float> joint, float from, float to)
        {
            var list = new List<float>();
            for (int i = (int)Math.Ceiling(from * Rate); i <= (int)Math.Floor(to * Rate); i++) list.Add(joint(i / (float)Rate));
            return list;
        }

        static float FirstPeak(Func<float, float> joint)
        {
            // Finer than the sampling rate, from the moment the arm is up.
            float best = float.NegativeInfinity, at = 0;
            for (float t = WaveArm.RaiseEnd; t <= WaveArm.RaiseEnd + WaveArm.Period; t += .001f)
            {
                if (joint(t) <= best) continue;
                best = joint(t);
                at = t;
            }
            return at;
        }

        [Test]
        public void ThePawIsDownAtBothEndsOfTheClip()
        {
            foreach (float t in new[] { 0f, WaveArm.RaiseStart, WaveArm.LowerEnd, WaveArm.Seconds })
            {
                Assert.That(WaveArm.Up(t), Is.EqualTo(0), "up at " + t);
                Assert.That(WaveArm.Elbow(t), Is.EqualTo(0), "elbow at " + t);
                Assert.That(WaveArm.Paw(t), Is.EqualTo(0), "paw at " + t);
                Assert.That(WaveArm.ArmShare(t), Is.EqualTo(1), "shoulder at " + t);
            }
            // So the clip loops, and blends into the next action, exactly as before.
            Assert.That(WaveArm.LowerEnd, Is.LessThan(WaveArm.Seconds));
        }

        [Test]
        public void TheForearmSwingsFromTheElbowAndTurnsRound()
        {
            var whole = Samples(WaveArm.Elbow, 0, WaveArm.Seconds);
            Assert.That(MotionTrace.Range(whole), Is.GreaterThanOrEqualTo(Acceptance.MinWaveElbowSwing));
            var waving = Samples(WaveArm.Elbow, WaveArm.RaiseEnd, WaveArm.LowerStart);
            Assert.That(waving.Max(), Is.InRange(WaveArm.Bend + WaveArm.Swing - 1, WaveArm.Bend + WaveArm.Swing));
            Assert.That(waving.Min(), Is.InRange(WaveArm.Bend - WaveArm.Swing, WaveArm.Bend - WaveArm.Swing + 1));
            // Out, in, out, in: the forearm changes direction at least three times while the paw is up.
            Assert.That(MotionTrace.Reversals(waving, Acceptance.MotionSlackDegrees),
                Is.GreaterThanOrEqualTo(Acceptance.MinWaveReversals));
            // The elbow never straightens or folds past what the arm's mesh was checked at.
            Assert.That(whole.Min(), Is.GreaterThanOrEqualTo(0));
            Assert.That(whole.Max(), Is.LessThanOrEqualTo(90));
        }

        [Test]
        public void ThePawSwingsAboutTheWristBehindTheForearm()
        {
            var waving = Samples(WaveArm.Paw, WaveArm.RaiseEnd, WaveArm.LowerStart);
            Assert.That(MotionTrace.Range(waving), Is.GreaterThanOrEqualTo(Acceptance.MinWavePawSwing));
            Assert.That(MotionTrace.Reversals(waving, Acceptance.MotionSlackDegrees),
                Is.GreaterThanOrEqualTo(Acceptance.MinWaveReversals));
            float late = FirstPeak(WaveArm.Paw) - FirstPeak(WaveArm.Elbow);
            Assert.That(late, Is.EqualTo(WaveArm.PawLate / 360 * WaveArm.Period).Within(.003f));
        }

        [Test]
        public void TheShoulderKeepsPartOfItsLiftWhileTheForearmWaves()
        {
            foreach (float t in new[] { WaveArm.RaiseEnd, 1f, WaveArm.LowerStart })
                Assert.That(WaveArm.ArmShare(t), Is.EqualTo(WaveArm.ArmKeep).Within(1e-6f), "at " + t);
            Assert.That(WaveArm.ArmKeep, Is.InRange(.5f, 1f));
        }

        [Test]
        public void NothingHoldsStillWhileThePawIsUp()
        {
            int limit = (int)(Acceptance.MaxWaveStillSeconds * Rate);
            foreach (var joint in new Func<float, float>[] { WaveArm.Elbow, WaveArm.Paw })
            {
                var waving = Samples(joint, WaveArm.RaiseEnd, WaveArm.LowerStart);
                Assert.That(MotionTrace.LongestStill(waving, Acceptance.MotionSlackDegrees), Is.LessThanOrEqualTo(limit));
            }
        }

        [Test]
        public void AStillJointIsNotSignedOff()
        {
            // The measures themselves: a pose held for the whole clip moves nothing, turns nowhere
            // and is still from the first sample to the last.
            var held = Enumerable.Repeat(63f, 61).ToList();
            Assert.That(MotionTrace.Range(held), Is.EqualTo(0));
            Assert.That(MotionTrace.Reversals(held, Acceptance.MotionSlackDegrees), Is.EqualTo(0));
            Assert.That(MotionTrace.LongestStill(held, Acceptance.MotionSlackDegrees), Is.EqualTo(60));
            // The old wave's elbow: 7 to 17 degrees, far below the swing asked for.
            var stiff = Enumerable.Range(0, 61).Select(i => 12 + 5 * (float)Math.Sin(i * Math.PI / 10)).ToList();
            Assert.That(MotionTrace.Range(stiff), Is.LessThan(Acceptance.MinWaveElbowSwing));
            // A swing of 60 degrees every 20 samples, three times over.
            var swing = Enumerable.Range(0, 61).Select(i => 30 * (float)Math.Sin(i * Math.PI / 10)).ToList();
            Assert.That(MotionTrace.Range(swing), Is.EqualTo(60).Within(.01f));
            Assert.That(MotionTrace.Reversals(swing, Acceptance.MotionSlackDegrees), Is.EqualTo(6));
            Assert.That(MotionTrace.LongestStill(swing, Acceptance.MotionSlackDegrees), Is.LessThanOrEqualTo(4));
            // Jitter inside the slack is not a turn.
            var jitter = Enumerable.Range(0, 61).Select(i => i % 2 == 0 ? 10f : 11f).ToList();
            Assert.That(MotionTrace.Reversals(jitter, Acceptance.MotionSlackDegrees), Is.EqualTo(0));
            Assert.That(MotionTrace.Range(new List<float>()), Is.EqualTo(0));
            Assert.That(MotionTrace.Reversals(new List<float>(), 1), Is.EqualTo(0));
            Assert.That(MotionTrace.LongestStill(new List<float>(), 1), Is.EqualTo(0));
        }
    }
}
