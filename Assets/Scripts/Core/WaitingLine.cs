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
        // Place 1 (next in line) stands right and in front of that guest, place 2 to their right.
        // Chosen against the 640x360 and 852x393 frames: clear of every HUD control, inside the edge
        // guide, never in front of the decoration pot, and at least Spacing from each other.
        public const float CounterX = 3.36f, CounterZ = .52f, DoorX = 3.95f, DoorZ = -2.52f;
        public static readonly float[] PlaceX = { CounterX, 4.35f, 4.37f };
        public static readonly float[] PlaceZ = { CounterZ, 1.41f, .40f };
        public const int Places = OvenDay.MaxQueue;
        // A guest model is about one unit wide (ears and tail included, radius up to .55).
        public const float Spacing = 1f;
        // Facing the counter, as CounterScene turns the guest at the counter (54 degrees in Unity).
        public const float StandYaw = -54;
        public const float Speed = 1.25f, TurnSpeed = 540, Snap = .0001f;
        // Detours that keep every walk Spacing clear of the other guests: a new guest heading for
        // place 1 comes round by the right wall, past the guest at the counter; the next guest walks to
        // the counter round the front, past place 2. Whoever moves up behind them waits until they arrive.
        public const float EntryX = 4.6f, EntryZ = -.1f, PassX = 3.8f, PassZ = 1.4f;

        public sealed class Walker
        {
            public int Look, Bread, Count, Place;
            public float X, Z, Yaw, Distance, ViaX, ViaZ;
            public bool Moving, Via, Hold;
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
                        promoted.Via = true;
                        promoted.ViaX = PassX;
                        promoted.ViaZ = PassZ;
                        next.Add(promoted);
                    }
                    else HeadFromDoor = true;
                    continue;
                }
                var w = i >= 0 && old[i] != null ? old[i] : Spawn(queue[j], j == 1);
                if (newHead && w.Place > j) w.Hold = true;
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

        static Walker Spawn(Guest g, bool via) => new Walker
        {
            Look = g.look, Bread = g.bread, Count = g.count, X = DoorX, Z = DoorZ,
            Via = via, ViaX = EntryX, ViaZ = EntryZ, Yaw = BakerPath.Heading(0, 1)
        };

        // Each guest turns towards where they go first and walks only while facing within the 45 degree
        // limit, then turns to face the counter. A promoted guest leaves the line on reaching the counter.
        // While the next guest walks to the counter, the guests moving up behind them wait.
        public void Advance(float dt)
        {
            if (!(dt > 0)) return;
            bool promoting = HeadWalking;
            for (int i = walkers.Count - 1; i >= 0; i--)
            {
                var w = walkers[i];
                w.Moving = false;
                if (w.Hold && promoting) continue;
                w.Hold = false;
                float goalX = w.Via ? w.ViaX : PlaceX[w.Place], goalZ = w.Via ? w.ViaZ : PlaceZ[w.Place];
                float dx = goalX - w.X, dz = goalZ - w.Z;
                float span = (float)Math.Sqrt(dx * dx + dz * dz);
                if (span <= Snap && w.Via)
                {
                    w.Via = false;
                    goalX = PlaceX[w.Place];
                    goalZ = PlaceZ[w.Place];
                    dx = goalX - w.X;
                    dz = goalZ - w.Z;
                    span = (float)Math.Sqrt(dx * dx + dz * dz);
                }
                if (span > Snap)
                {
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
                if (w.Place == 0) walkers.RemoveAt(i);
                else Turn(w, StandYaw, dt);
            }
        }

        static void Turn(Walker w, float yaw, float dt)
        {
            float turn = TurnSpeed * dt, delta = BakerPath.Delta(w.Yaw, yaw);
            w.Yaw = BakerPath.Delta(0, w.Yaw + Math.Max(-turn, Math.Min(turn, delta)));
        }
    }
}
