using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Issue #4 section 8. The imported Wave clip swings a straight forepaw from the shoulder: its
    // elbow moves 7 to 17 degrees over the whole wave. While that clip plays, the baker keeps part of
    // the shoulder lift, swings the forearm from the elbow, and lets the paw follow the forearm late.
    // Angles are degrees, t is the time into the two-second clip. Cheese.glb itself is unchanged.
    public static class WaveArm
    {
        public const float Seconds = 2f;
        // The arm comes up, waves, and goes down again.
        public const float RaiseStart = .05f, RaiseEnd = .40f, LowerStart = 1.58f, LowerEnd = 1.96f;
        // One swing of the forearm, there and back.
        public const float Period = .62f;
        // Share of the clip's shoulder lift that stays while the forearm does the waving.
        public const float ArmKeep = .70f;
        // Elbow: the middle of the swing and half its width. The forearm runs behind the shoulder's sway.
        public const float Bend = 58, Swing = 30, ElbowLate = 35;
        // Paw: its own swing about the wrist, and how far behind the forearm it runs.
        public const float Flick = 20, PawLate = 70;

        static float Ease(float from, float to, float t)
        {
            float x = Math.Min(1, Math.Max(0, (t - from) / (to - from)));
            return x * x * (3 - 2 * x);
        }

        static float Sine(float degrees) => (float)Math.Sin(degrees * Math.PI / 180);
        static float Turn(float t) => 360 * (t - RaiseEnd) / Period - ElbowLate;

        // 0 with the paw down, 1 while it waves.
        public static float Up(float t) => Ease(RaiseStart, RaiseEnd, t) * (1 - Ease(LowerStart, LowerEnd, t));
        // Share of the clip's own shoulder turn to keep.
        public static float ArmShare(float t) => 1 - (1 - ArmKeep) * Up(t);
        // Extra bend at the elbow, on top of the clip's.
        public static float Elbow(float t) => Up(t) * (Bend + Swing * Sine(Turn(t)));
        // Turn of the paw about the wrist. It replaces the clip's.
        public static float Paw(float t) => Up(t) * Flick * Sine(Turn(t) - PawLate);
    }

    // What a joint did over a stretch of evenly spaced samples. A motion is signed off on these
    // numbers, never on a single still (issue #4 section 8).
    public static class MotionTrace
    {
        public static float Range(IReadOnlyList<float> samples)
        {
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            foreach (float v in samples)
            {
                low = Math.Min(low, v);
                high = Math.Max(high, v);
            }
            return samples.Count == 0 ? 0 : high - low;
        }

        // Times the joint turned round. A turn counts once the joint has come back by more than slack.
        public static int Reversals(IReadOnlyList<float> samples, float slack)
        {
            int turns = 0, heading = 0;
            float extreme = samples.Count > 0 ? samples[0] : 0;
            foreach (float v in samples)
            {
                if (heading == 0)
                {
                    if (Math.Abs(v - extreme) <= slack) continue;
                    heading = v > extreme ? 1 : -1;
                    extreme = v;
                }
                else if ((v - extreme) * heading >= 0) extreme = v;
                else if (Math.Abs(v - extreme) > slack)
                {
                    turns++;
                    heading = -heading;
                    extreme = v;
                }
            }
            return turns;
        }

        // Longest stretch, in samples, over which the joint stayed within slack of where it was.
        public static int LongestStill(IReadOnlyList<float> samples, float slack)
        {
            int longest = 0;
            for (int from = 0; from < samples.Count; from++)
            {
                float low = samples[from], high = samples[from];
                int to = from;
                while (to + 1 < samples.Count)
                {
                    float next = samples[to + 1];
                    if (Math.Max(high, next) - Math.Min(low, next) > slack) break;
                    low = Math.Min(low, next);
                    high = Math.Max(high, next);
                    to++;
                }
                longest = Math.Max(longest, to - from);
            }
            return longest;
        }
    }
}
