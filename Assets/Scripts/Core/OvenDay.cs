using System;

namespace CheeseCat
{
    public enum Service { Order, Kneading, Dough, Baking, Baked, Bread, Serving, Thanks, Closed }

    [Serializable]
    public sealed class DaySave
    {
        public int version = 1;
        public int day = 1;
        public int order, hearts, best;
        public Service phase;
        public int elapsed, nextFan;
        public bool golden;
        public float x, z = 1.22f, yaw;
    }

    // One short shift. Only the exact hand-off can book a sale. The paper study's
    // wallet and unlocks live under a different key and are never changed here.
    public sealed class OvenDay
    {
        public const int KneadMs = 2400, ServeMs = 1300, CheerMs = 1650;
        public const int GoldenMs = 2000, FanGapMs = 1100;
        static readonly Bread[] Menu = { Bread.Cheese, Bread.Croissant, Bread.Cake };

        public static int Orders => Menu.Length;
        public int Day { get; private set; } = 1;
        public int Order { get; private set; }
        public int Hearts { get; private set; }
        public int Best { get; private set; }
        public int Elapsed { get; private set; }
        public bool Golden { get; private set; }
        public Service Phase { get; private set; }
        public bool Busy => Phase == Service.Kneading || Phase == Service.Serving || Phase == Service.Thanks;
        public bool Closed => Phase == Service.Closed;
        public bool Carrying => Phase == Service.Dough || Phase == Service.Bread;
        public int Served => Order + (Phase == Service.Thanks || Closed ? 1 : 0);
        public int Guest => (Order + Day - 1) % Orders;
        public Recipe Ticket => Product(Order);
        public int BakeMs => Ticket.Seconds * 1000;
        public int RemainingMs => Phase == Service.Baking ? BakeMs - Elapsed : 0;
        public bool CanFan => Phase == Service.Baking && Elapsed >= nextFan;
        public int Sales
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Served; i++) sum += Product(i).Price;
                return sum;
            }
        }
        int nextFan;
        Recipe Product(int index) => Recipe.Get(Menu[(index + Day - 1) % Orders]);

        public Station Target
        {
            get
            {
                switch (Phase)
                {
                    case Service.Order: return Station.Board;
                    case Service.Dough:
                    case Service.Baking:
                    case Service.Baked: return Station.Hearth;
                    case Service.Bread: return Station.Counter;
                    default: return Station.None;
                }
            }
        }

        public bool Use(Station station)
        {
            if (station == Station.None || station != Target) return false;
            switch (Phase)
            {
                case Service.Order:
                    Start(Service.Kneading);
                    break;
                case Service.Dough:
                    Start(Service.Baking);
                    nextFan = FanGapMs;
                    break;
                case Service.Baking:
                    if (!CanFan) return false;
                    // A deliberate fan stroke advances heat by one quarter of this recipe.
                    Elapsed = Math.Min(BakeMs, Elapsed + BakeMs / 4);
                    nextFan = Elapsed + FanGapMs;
                    if (Elapsed == BakeMs) Start(Service.Baked);
                    break;
                case Service.Baked:
                    Golden = Elapsed <= GoldenMs;
                    Start(Service.Bread);
                    break;
                case Service.Bread:
                    Start(Service.Serving);
                    break;
                default: return false;
            }
            return true;
        }

        void Start(Service state)
        {
            Phase = state;
            Elapsed = nextFan = 0;
        }

        int Limit(Service phase)
        {
            switch (phase)
            {
                case Service.Kneading: return KneadMs;
                case Service.Baking: return BakeMs;
                case Service.Serving: return ServeMs;
                case Service.Thanks: return CheerMs;
                default: return 0;
            }
        }

        public void Advance(int ms)
        {
            while (ms > 0 && !Closed)
            {
                int limit = Limit(Phase);
                if (limit == 0)
                {
                    if (Phase == Service.Baked)
                        Elapsed = (int)Math.Min(GoldenMs + 1L, Elapsed + (long)ms);
                    return;
                }
                int dt = Math.Min(ms, limit - Elapsed);
                Elapsed += dt;
                ms -= dt;
                if (Elapsed < limit) return;
                switch (Phase)
                {
                    case Service.Kneading: Start(Service.Dough); break;
                    case Service.Baking: Start(Service.Baked); break;
                    case Service.Serving:
                        if (Golden) Hearts++;
                        Start(Service.Thanks);
                        break;
                    case Service.Thanks:
                        Golden = false;
                        if (Order == Orders - 1)
                        {
                            Best = Math.Max(Best, Hearts);
                            Start(Service.Closed);
                        }
                        else
                        {
                            Order++;
                            Start(Service.Order);
                        }
                        break;
                }
            }
        }

        public bool Tomorrow()
        {
            if (!Closed) return false;
            Day = Math.Min(Day + 1, 9999);
            Hearts = Order = 0;
            Start(Service.Order);
            return true;
        }

        public DaySave Snapshot(BakerPath path) => new DaySave
        {
            day = Day, phase = Phase, order = Order, hearts = Hearts, best = Best,
            elapsed = Elapsed, golden = Golden, nextFan = nextFan,
            x = path.X, z = path.Z, yaw = path.Yaw
        };

        public static OvenDay Restore(DaySave saved, BakerPath path)
        {
            if (saved == null || saved.version != 1 || saved.day < 1 || saved.day > 9999 ||
                saved.order < 0 || saved.order >= Orders || saved.hearts < 0 ||
                saved.best < 0 || saved.best > Orders || saved.elapsed < 0 ||
                !Enum.IsDefined(typeof(Service), saved.phase)) return new OvenDay();
            var d = new OvenDay { Day = saved.day, Order = saved.order, Hearts = saved.hearts, Best = saved.best,
                Elapsed = saved.elapsed, Phase = saved.phase, Golden = saved.golden, nextFan = saved.nextFan };
            int limit = d.Limit(d.Phase);
            if (d.Hearts > d.Served || (d.Closed && (d.Served != Orders || d.Best < d.Hearts)) ||
                d.Elapsed > (limit > 0 ? limit - 1 : d.Phase == Service.Baked ? GoldenMs + 1 : 0) ||
                (d.Golden && d.Phase != Service.Bread && d.Phase != Service.Serving && d.Phase != Service.Thanks) ||
                (d.Phase == Service.Baking ? d.nextFan < FanGapMs || d.nextFan > d.Elapsed + FanGapMs : d.nextFan != 0))
                return new OvenDay();
            path.Restore(saved.x, saved.z, saved.yaw);
            return d;
        }
    }
}
