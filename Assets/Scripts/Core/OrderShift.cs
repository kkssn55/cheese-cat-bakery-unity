using System;

namespace CheeseCat
{
    // Optional 60-second service practice, separate from the saved tasting oven and the till.
    // A completed shift records only a personal best. Leaving a shift never spends currency.
    public sealed class OrderShift
    {
        public const int DurationMs = 60000, Count = 2, ComboBonusAt = 8, OrderBonus = 2;
        readonly bool croissant;
        readonly int[] readyAt = new int[Count];
        int time;

        public int SecondsLeft => (DurationMs - time + 999) / 1000;
        public int Score { get; private set; }
        public int Served { get; private set; }
        public int Orders => Served / Count;
        public int Remaining => Count - Served % Count;
        public int Combo { get; private set; }
        public int Missed { get; private set; }
        public Recipe Ticket { get; private set; }
        public bool Ended => time >= DurationMs || Ticket == null;

        // Retain the existing stage duration and floor from core/rush.js.
        int HoldMs => Math.Max(900, 2000 - 180 * (Orders / 2));

        public OrderShift(bool croissantUnlocked)
        {
            croissant = croissantUnlocked;
            Ticket = Recipe.Get(Bread.Cheese);
        }

        public void Advance(int elapsedMs)
        {
            if (Ended || elapsedMs <= time) return;
            time = Math.Min(elapsedMs, DurationMs);
            bool busy = false;
            for (int i = 0; i < Count; i++)
            {
                if (readyAt[i] == 0) continue;
                if (time >= readyAt[i] + HoldMs)
                {
                    readyAt[i] = 0;
                    Combo = 0;
                    Missed++;
                }
                else busy = true;
            }
            if (!busy && time + Ticket.Seconds * 1000 >= DurationMs) Ticket = null;
        }

        public bool Baking(int lane) => !Ended && lane >= 0 && lane < Count && readyAt[lane] != 0;
        public bool Done(int lane) => Baking(lane) && time >= readyAt[lane];
        public int WaitSeconds(int lane) => Baking(lane) && !Done(lane) ? (readyAt[lane] - time + 999) / 1000 : 0;

        public bool CanStart(int lane)
        {
            if (Ended || lane < 0 || lane >= Count || Baking(lane) ||
                time + Ticket.Seconds * 1000 >= DurationMs) return false;
            int busy = 0;
            foreach (int due in readyAt)
                if (due != 0) busy++;
            return busy < Remaining;
        }

        public bool Tap(int lane)
        {
            if (CanStart(lane))
            {
                readyAt[lane] = time + Ticket.Seconds * 1000;
                return true;
            }
            if (!Done(lane)) return false;
            readyAt[lane] = 0;
            Combo++;
            Served++;
            Score += Combo >= ComboBonusAt ? 2 : 1;
            if (Served % Count == 0)
            {
                Score += OrderBonus;
                var next = croissant && Orders % 2 != 0 ? Bread.Croissant : Bread.Cheese;
                Ticket = Recipe.Get(next);
                if (time + Ticket.Seconds * 1000 >= DurationMs) Ticket = null;
            }
            return true;
        }
    }
}
