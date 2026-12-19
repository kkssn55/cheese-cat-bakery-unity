using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // Issue #14: the second and third guests of the queue stand in the shop in 3D. Plan view, in the
    // same layout coordinates as BakerPath (x right across the screen, z towards the viewer).
    // Engine-free so the places, walks and hand-overs are tested without Unity.
    public sealed class WaitingLine
    {
        // Place 0 is the counter, where CounterScene draws the guest being served.
        // Place 1 (next in line) stands right and in front of that guest, place 2 right and behind.
        // Chosen against the 640x360 and 852x393 frames: the corners of each guest's bounds stay inside
        // the edge guide and clear of every HUD control, the guest at the counter and the decoration
        // pot stay in view, and everyone is at least Spacing apart.
        public const float CounterX = 3.36f, CounterZ = .52f, DoorX = 3.95f, DoorZ = -2.52f;
        public static readonly float[] PlaceX = { CounterX, 4.24f, 4.25f };
        public static readonly float[] PlaceZ = { CounterZ, 1.4f, .02f };
        public const int Places = OvenDay.MaxQueue;
        // A guest model is about one unit wide (ears and tail included, radius up to .55).
        public const float Spacing = 1f;
        // Side on, looking straight at the counter. Square to the screen, the bounds of a guest are at
        // their narrowest, which is what fits two of them between the counter guest and the edge guide.
        public const float StandYaw = -90;
        public const float Speed = 1.25f, TurnSpeed = 540, Snap = .0001f;
        // Whoever heads for place 1 from behind it comes round by the right wall, Spacing clear of the
        // guest at the counter.
        public const float EntryX = 4.4f, EntryZ = .4f;
        // The served guest leaves along a curve that bends towards the back counter, Spacing clear of
        // place 2: a quadratic from the counter to the door, pulled towards this point.
        public const float LeaveX = 3f, LeaveZ = -1f;
        // Half-width and height of a standing guest's bounds with their sway, for the order bubble.
        public const float Reach = .56f, Top = 1.5f;

        public sealed class Walker
        {
            public int Look, Bread, Count, Place;
            public float X, Z, Yaw, Distance;
            // Moving: took a step this frame. Standing: at their place and turned to the counter.
            public bool Moving, Standing;
            internal bool Same(Guest g) => g.look == Look && g.bread == Bread && g.count == Count;
        }

        readonly List<Walker> walkers = new List<Walker>();
        Guest head;

        // Guests drawn by the line: places 1 and 2, and a promoted guest still walking to the counter.
        public IReadOnlyList<Walker> Walkers => walkers;
        // The guest at the counter has not reached it yet: the line still draws them.
        public bool HeadWalking => walkers.Exists(w => w.Place == 0);
        // Counts every change of the guest at the counter, so the scene can restart its entry.
        public int HeadVersion { get; private set; }
        // True when the new guest at the counter came in through the door rather than from the line.
        public bool HeadFromDoor { get; private set; }

        public void Clear()
        {
            walkers.Clear();
            if (head != null) HeadVersion++;
            head = null;
            HeadFromDoor = false;
        }

        // Matches the new queue against the guests already drawn, keeping order. A guest who stays keeps
        // their position and walks on to their new place; a new guest walks in from the door; a guest no
        // longer in the queue leaves the line at once, as the guest at the counter always has.
        public void Sync(IReadOnlyList<Guest> queue)
        {
            if (queue == null || queue.Count == 0)
            {
                Clear();
                return;
            }
            var old = new List<Walker>();
            if (head != null) old.Add(null);
            foreach (var w in walkers) if (w.Place > 0) old.Add(w);
            var match = Match(queue, old);
            var next = new List<Walker>();
            bool newHead = head == null || match[0] != 0;
            HeadFromDoor = false;
            for (int j = 0; j < queue.Count && j < Places; j++)
            {
                int i = match[j];
                if (j == 0)
                {
                    if (!newHead) continue;
                    var promoted = i > 0 ? old[i] : null;
                    if (promoted != null)
                    {
                        promoted.Place = 0;
                        promoted.Standing = false;
                        next.Add(promoted);
                    }
                    else HeadFromDoor = true;
                    continue;
                }
                var w = i >= 0 && old[i] != null ? old[i] : Spawn(queue[j]);
                if (w.Place != j) w.Standing = false;
                w.Place = j;
                next.Add(w);
            }
            // A promoted guest from an earlier change keeps walking to the counter.
            if (!newHead)
                foreach (var w in walkers)
                    if (w.Place == 0) next.Insert(0, w);
            if (newHead) HeadVersion++;
            head = queue[0];
            walkers.Clear();
            walkers.AddRange(next);
        }

        // Longest order-preserving match between the new queue and the old line (null is the old head).
        int[] Match(IReadOnlyList<Guest> queue, List<Walker> old)
        {
            int n = queue.Count, m = old.Count;
            var best = new int[n + 1, m + 1];
            for (int a = n - 1; a >= 0; a--)
                for (int b = m - 1; b >= 0; b--)
                    best[a, b] = Same(queue[a], old[b]) ? best[a + 1, b + 1] + 1 : Math.Max(best[a + 1, b], best[a, b + 1]);
            var match = new int[n];
            for (int k = 0; k < n; k++) match[k] = -1;
            for (int a = 0, b = 0; a < n && b < m;)
            {
                if (Same(queue[a], old[b])) match[a++] = b++;
                else if (best[a + 1, b] >= best[a, b + 1]) a++;
                else b++;
            }
            return match;
        }

        bool Same(Guest g, Walker w) => w == null ? head != null && g.look == head.look && g.bread == head.bread &&
            g.count == head.count : w.Same(g);

        static Walker Spawn(Guest g) => new Walker
        {
            Look = g.look, Bread = g.bread, Count = g.count, X = DoorX, Z = DoorZ, Yaw = BakerPath.Heading(0, 1)
        };

        // Where the served guest is on the way out (0 at the counter, 1 at the door).
        public static void Leave(float progress, out float x, out float z)
        {
            float t = progress > 0 ? Math.Min(1, progress) : 0, u = 1 - t;
            x = u * u * CounterX + 2 * u * t * LeaveX + t * t * DoorX;
            z = u * u * CounterZ + 2 * u * t * LeaveZ + t * t * DoorZ;
        }

        // Each guest turns towards where they go first and walks only while facing within the 45 degree
        // limit, then turns to face the counter. A promoted guest leaves the line on reaching the counter.
        // Nobody walks while a guest ahead of them is still on the way, so two walks never cross.
        public void Advance(float dt)
        {
            if (!(dt > 0)) return;
            bool busy = false;
            for (int place = 0; place < Places; place++)
            {
                var w = walkers.Find(x => x.Place == place);
                if (w == null) continue;
                w.Moving = false;
                if (busy) continue;
                // Place 1 from behind: round by the right wall first.
                bool round = place == 1 && w.Z < EntryZ;
                float goalX = round ? EntryX : PlaceX[place], goalZ = round ? EntryZ : PlaceZ[place];
                float dx = goalX - w.X, dz = goalZ - w.Z;
                float span = (float)Math.Sqrt(dx * dx + dz * dz);
                if (span > Snap)
                {
                    busy = true;
                    w.Standing = false;
                    float yaw = BakerPath.Heading(dx, dz);
                    Turn(w, yaw, dt);
                    if (!Acceptance.HeadingMatches(BakerPath.Delta(w.Yaw, yaw))) continue;
                    float travel = Math.Min(span, Speed * dt);
                    bool there = travel >= span;
                    w.X = there ? goalX : w.X + dx * travel / span;
                    w.Z = there ? goalZ : w.Z + dz * travel / span;
                    w.Distance += travel;
                    w.Moving = true;
                    continue;
                }
                w.X = goalX;
                w.Z = goalZ;
                if (place == 0)
                {
                    walkers.Remove(w);
                    continue;
                }
                Turn(w, StandYaw, dt);
                w.Standing = w.Yaw == StandYaw;
            }
        }

        static void Turn(Walker w, float yaw, float dt)
        {
            float turn = TurnSpeed * dt, delta = BakerPath.Delta(w.Yaw, yaw);
            w.Yaw = Math.Abs(delta) <= turn ? yaw : BakerPath.Delta(0, w.Yaw + Math.Sign(delta) * turn);
        }
    }
}
