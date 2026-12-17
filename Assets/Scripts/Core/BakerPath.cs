using System;

namespace CheeseCat
{
    public enum Station { None, Board, Hearth, Counter }

    // In plan view, x runs right across the screen and z runs towards the viewer.
    // A narrower aisle joins the clear area in front of the two counters.
    public sealed class BakerPath
    {
        public const float Left = -1.08f, Right = 1.075f, Front = 2.69f, Back = -.40f;
        public const float Junction = 1.98f, RugLeft = -2.32f, RugRight = 2.54f;
        public const float BoardX = -1.08f, BoardZ = .348f;
        // The baker works from the left of the opening so the rising pastry stays in view.
        public const float HearthX = -.243f, TrayZ = -.961f;
        public const float OvenX = HearthX - .724f, OvenZ = -.367f;
        public const float CounterX = 1.075f, CounterZ = .652f;
        public const float WalkPeriod = .6f, Stride = .418f;
        const float Speed = 1.25f, TurnSpeed = 760, Snap = .0001f;
        float goalX, goalZ, finalYaw;
        bool pending;

        public float X { get; private set; }
        public float Z { get; private set; } = 1.22f;
        public float Yaw { get; private set; }
        public float StepTime { get; private set; }
        public bool Moving { get; private set; }
        public bool Travelling => pending;
        public Station Destination { get; private set; }

        static float Limit(float x, float low, float high) => Math.Min(Math.Max(x, low), high);
        static float RowX(float x, float z) => z < Junction ? Limit(x, Left, Right) : Limit(x, RugLeft, RugRight);
        static float Length(float a, float b) => (float)Math.Sqrt(a * a + b * b);
        static bool Finite(float value) => !float.IsInfinity(value) && !float.IsNaN(value);
        public static float Heading(float dx, float dz) => (float)(Math.Atan2(dx, dz) * 180 / Math.PI);
        public static float Delta(float from, float to) => ((to - from) % 360 + 540) % 360 - 180;
        public static bool Inside(float x, float z) => z >= Back && z <= Front && x == RowX(x, z);

        public void Stop()
        {
            Destination = Station.None;
            Moving = pending = false;
        }

        public void Restore(float x, float z, float yaw)
        {
            Stop();
            if (!Finite(x) || !Finite(z) || !Finite(yaw)) return;
            Z = Limit(z, Back, Front);
            X = RowX(x, Z);
            Yaw = Delta(0, yaw);
        }

        public void Floor(float x, float z)
        {
            if (!Finite(x) || !Finite(z)) return;
            goalZ = Limit(z, Back, Front);
            goalX = RowX(x, goalZ);
            Destination = Station.None;
            pending = true;
        }

        public void Approach(Station station)
        {
            switch (station)
            {
                case Station.Board: Floor(BoardX, BoardZ); finalYaw = -90; break;
                case Station.Hearth:
                    Floor(OvenX, OvenZ);
                    finalYaw = Heading(HearthX - OvenX, TrayZ - OvenZ);
                    break;
                case Station.Counter: Floor(CounterX, CounterZ); finalYaw = 90; break;
                default: Stop(); return;
            }
            Destination = station;
        }

        bool Turn(float yaw, float dt)
        {
            float turn = TurnSpeed * dt;
            Yaw = Delta(0, Yaw + Limit(Delta(Yaw, yaw), -turn, turn));
            return Math.Abs(Delta(Yaw, yaw)) < Acceptance.MaxArrivalErrorExclusive;
        }

        // Returns a station once, after reaching the pad and turning to face the work.
        public Station Advance(float dt, float axisX = 0, float axisZ = 0)
        {
            Moving = false;
            if (!Finite(dt) || !Finite(axisX) || !Finite(axisZ) || dt <= 0) return Station.None;
            dt = Math.Min(.05f,dt);
            bool manual = Length(axisX,axisZ) > .001f;
            if (!pending && !manual) return Station.None;
            float x = goalX, z = goalZ;
            if (manual)
            {
                Stop();
                float distance = Speed * dt / Math.Max(1, Length(axisX, axisZ));
                z = Limit(Z + axisZ * distance, Back, Front);
                if (X < Left || X > Right) z = Math.Max(z, Junction);
                x = RowX(X + axisX * distance, z);
            }
            else if ((X < Left || X > Right) && goalZ < Junction)
            {
                x = Limit(X, Left, Right);
                z = Junction;
            }
            else if ((goalX < Left || goalX > Right) && Z < Junction)
            {
                x = Limit(goalX, Left, Right);
                z = Junction;
            }
            float dx = x - X, dz = z - Z;
            float span = Length(dx, dz);
            if (span > Snap)
            {
                float yaw = Heading(dx, dz);
                Turn(yaw, dt);
                if (!Acceptance.HeadingMatches(Delta(Yaw, yaw))) return Station.None;
                float travel = Math.Min(span, Speed * dt);
                Z = travel >= span ? z : Z + dz * travel / span;
                X = RowX(travel >= span ? x : X + dx * travel / span, Z);
                Moving = true;
                StepTime += travel * WalkPeriod / Stride;
                return Station.None;
            }
            if (manual) return Station.None;
            X = x;
            Z = z;
            if (x != goalX || z != goalZ) return Station.None;
            if (Destination != Station.None && !Turn(finalYaw, dt)) return Station.None;
            var arrived = Destination;
            Stop();
            return arrived;
        }
    }
}
