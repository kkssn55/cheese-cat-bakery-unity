using System;

namespace CheeseCat
{
    // The two guests behind the one at the till of the open shop. Everybody's place is a function of
    // the visit clock alone: a save, a pause or an absence cannot leave anyone standing in the aisle.
    // Plan view in the same coordinates as ShopFloor (+x to the till, +z to the front). Yaw 0 looks
    // out of the screen, positive turns towards the counter.
    public static class GuestLine
    {
        public const int Places = 3; // The till, next, and after that.
        public const float TillX = 3.45f, TillZ = .99f, NextX = 3.35f, NextZ = 2.3f, LastX = 4.22f, LastZ = 2.5f;
        // Side on with the face to the viewer, like the guest at the till.
        public const float Stand = 62;
        // A guest walks 3.55 units between the door and the till. VisitorRig counts its steps by that.
        public const float Walk = 3.55f;
        // The newcomer is at the end of the line before the earliest sale can call the next one forward,
        // and before the moment a loaf put out for a waiting guest takes the visit back to.
        public const int ComesIn = 100, InLine = 2630;

        public readonly struct Spot
        {
            public readonly float X, Z, Yaw, Steps, Pace;
            public readonly bool Shown;
            internal Spot(float x, float z, float yaw, float steps = 0, float pace = 0)
            {
                X = x; Z = z; Yaw = yaw; Steps = steps; Pace = pace; Shown = true;
            }
        }

        // Before zero the served guest is still walking out and the line waits.
        public static Spot At(int place, int visitTime)
        {
            if ((uint)place >= Places) return default;
            if (visitTime < 0) return place == 0 ? default : Still(place);
            if (place == 0) return Move(visitTime, 0, 260, 1500, 1900, NextX, NextZ, TillX, TillZ);
            if (place == 1) return Move(visitTime, 420, 600, 1700, 1950, LastX, LastZ, NextX, NextZ);
            return visitTime < ComesIn ? default : FromDoor(visitTime);
        }

        static Spot Still(int place) => place == 1 ? new Spot(NextX, NextZ, Stand) : new Spot(LastX, LastZ, Stand);

        static float Ease(float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return t * t * (3 - 2 * t);
        }

        static float Part(int now, int from, int to) => Math.Max(0, Math.Min(1, (now - from) / (float)(to - from)));
        static float Turn(float from, float to, float t) => BakerPath.Delta(0, from + BakerPath.Delta(from, to) * Ease(t));
        // Feet only stop swinging at the very ends of a walk.
        static float Swing(float along) => Math.Min(1, (float)Math.Sin(Math.PI * along) * 2.7f);

        // Turn towards the new place, walk there in a straight line, then turn back to the counter.
        static Spot Move(int now, int start, int turned, int there, int settled, float x, float z, float tx, float tz)
        {
            float dx = tx - x, dz = tz - z, length = (float)Math.Sqrt(dx * dx + dz * dz);
            float way = BakerPath.Heading(-dx, dz), along = Ease(Part(now, turned, there));
            float yaw = now < turned ? Turn(Stand, way, Part(now, start, turned)) : Turn(way, Stand, Part(now, there, settled));
            bool walking = now > turned && now < there;
            return new Spot(x + dx * along, z + dz * along, yaw, length * along / Walk, walking ? Swing(along) : 0);
        }

        // Down the aisle between the guest at the till and the flowerpot.
        static Spot FromDoor(int now)
        {
            const int there = InLine - 250;
            const float bendFrom = -1.4f, bend = 1.8f, length = LastZ - WaitingLine.DoorZ;
            float along = Ease(Part(now, ComesIn, there));
            float z = WaitingLine.DoorZ + length * along;
            float t = Math.Max(0, Math.Min(1, (z - bendFrom) / bend));
            float x = WaitingLine.DoorX + (LastX - WaitingLine.DoorX) * Ease(t);
            float slope = (LastX - WaitingLine.DoorX) * 6 * t * (1 - t) / bend;
            float yaw = Turn(BakerPath.Heading(-slope, 1), Stand, Part(now, there, InLine));
            return new Spot(x, z, yaw, length * along / Walk, now < there ? Swing(along) : 0);
        }
    }
}
