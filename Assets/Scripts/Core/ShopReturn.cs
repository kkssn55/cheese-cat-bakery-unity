using System;

namespace CheeseCat
{
    public enum ShopAbsence { None, Off, Auto, ManualWork }

    // A receipt is a view of money already posted to the shop. It is never redeemable.
    [Serializable]
    public struct ReturnSummary
    {
        public long elapsed;
        // Saves through v6 originally posted at most three hours. A popup may
        // survive the update. Report that original limit without resettling.
        public int limit;
        public int Limit => limit == 0 ? 3 * 3600 : limit;
        public ShopAbsence mode;
        public int sold, revenue, displayed, costs, shipped, branchRevenue, wages, cups, styleTips;
        public Bread overBudget;
        public bool Pending => elapsed > 0;
        public bool Automatic => mode == ShopAbsence.Auto || mode == ShopAbsence.ManualWork;
        public int Net => revenue - costs - wages;
        public bool Capped => Automatic && elapsed > Limit;
    }

    public sealed partial class BakeryBusiness
    {
        public const int OfflineInterval = 30, OfflineCap = 8 * 60 * 60;
        const int ServiceMs = 2000;
        const long MaxUtc = 253402300799L;
        bool settlingOffline;
        public long SavedUtc => book.savedUtc;
        public ReturnSummary ReturnSlip => book.returnSlip;
        public void DismissReturn() => book.returnSlip = default;
        static int ServiceTicks(int milliseconds) => (milliseconds + ServiceMs - 1) / ServiceMs;

        internal void Stamp(long utc, ShopAbsence mode)
        {
            if (!Continuous || utc <= 0 || utc > MaxUtc) return;
            book.savedUtc = Math.Max(SavedUtc, utc);
            book.savedMode = mode;
        }

        // Consume the entire gap, even discarded fractions, closed hours and time above
        // the cap. A clock correction can never move the start of the next interval back.
        internal bool Settle(long utc)
        {
            if (!Continuous || utc <= SavedUtc || utc > MaxUtc) return false;
            long elapsed = SavedUtc == 0 ? 0 : utc - SavedUtc;
            var mode = book.savedMode;
            Stamp(utc, ShopAbsence.None);
            if (elapsed < OfflineInterval || mode == ShopAbsence.None) return false;
            book.returnSlip = new ReturnSummary { elapsed = elapsed, limit = OfflineCap, mode = Automatic ? mode : ShopAbsence.Off };
            if (!ReturnSlip.Automatic) return true;

            int ticks = (int)Math.Min(elapsed, OfflineCap) / OfflineInterval;
            pulse = null;
            settlingOffline = true;
            try
            {
                // At most 960 iterations. Use the original ticket, budget, patience,
                // wholesale price and settlement rules, without playing back movements.
                for (int left = ticks - 1; left >= 0; left--)
                {
                    Advance(ServiceMs);
                    if (mode == ShopAbsence.ManualWork) continue;
                    switch (Step)
                    {
                        case BakeStep.Ready:
                            if (RunnerCanCollect) break;
                            goto case BakeStep.Dough;
                        case BakeStep.Dough:
                            UseOven();
                            break;
                        case BakeStep.OnTray:
                            Display();
                            break;
                        case BakeStep.Empty:
                            var plan = Refill();
                            if (plan.Count == 0) break;
                            var recipe = ShopMenu.Get(plan.Id);
                            // Leave time for kneading, baking, pickup and display. A brief
                            // absence should not charge for a new, unfinished batch.
                            int pickup = Runner < 0 ? 1 : ServiceTicks(PickupWindow + CarryMs + 800);
                            int needed = ServiceTicks(MixingTime) + ServiceTicks(Seconds(recipe) * 1000) + pickup;
                            if (left < needed) break;
                            int before = Cash;
                            StartBatch(recipe, plan.Count, false);
                            book.returnSlip.costs += before - Cash;
                            break;
                    }
                }
            }
            finally { settlingOffline = false; }
            return true;
        }

        bool ValidReturn()
        {
            var r = ReturnSlip;
            if (SavedUtc < 0 || SavedUtc > MaxUtc || (uint)book.savedMode > (uint)ShopAbsence.ManualWork ||
                (SavedUtc == 0 && book.savedMode != ShopAbsence.None) || !Continuous && SavedUtc != 0)
                return false;
            if (!r.Pending)
                return r.limit == 0 && r.styleTips == 0 && r.cups == 0 && r.elapsed == 0 && r.mode == ShopAbsence.None && r.sold == 0 && r.displayed == 0 &&
                    r.revenue == 0 && r.costs == 0 && r.overBudget == Bread.None &&
                    r.shipped == 0 && r.branchRevenue == 0 && r.wages == 0;
            if (r.limit != 0 && r.limit != OfflineCap || r.elapsed < OfflineInterval || r.elapsed > SavedUtc || r.mode == ShopAbsence.None ||
                (uint)r.mode > (uint)ShopAbsence.ManualWork || r.overBudget != Bread.None && !Known(r.overBudget))
                return false;
            int ticks = r.Automatic ? (int)Math.Min(r.elapsed, r.Limit) / OfflineInterval : 0;
            int counter = r.sold - r.shipped;
            // A v5 handover may bring up to 60 unpaid gold. Include a full
            // saved workday per employee, then only the simulated shift time.
            int wages = ticks==0 || Staff==0 ? 0 : 60 + Staff*((620000+ticks*ServiceMs)/WageInterval);
            return (uint)r.sold <= ticks * 2 && (uint)counter <= ticks && (uint)r.shipped <= counter &&
                (r.shipped == 0 || Branches > 0 && r.mode == ShopAbsence.Auto) &&
                r.branchRevenue >= r.shipped * BranchPrice(0) &&
                r.branchRevenue <= r.shipped * (r.limit==0 ? BranchPrice(1) : OutletCeiling) &&
                r.branchRevenue <= r.revenue && (uint)r.wages <= wages &&
                (uint)r.cups <= counter && (r.cups == 0 || Tables==4 && r.mode==ShopAbsence.Auto && r.costs>=2*r.cups) &&
                (uint)r.displayed <= (ticks == 0 ? 0 : ticks * BatchLimit + Capacity) &&
                ValidStyleSlip(r,counter) && r.revenue>=r.styleTips + r.branchRevenue &&
                (uint)r.revenue <= r.sold * (TagPrice(Bread.Cake, 160) + 1) + r.cups * MilkPrice(Bread.Cake) + r.styleTips &&
                (uint)r.costs <= r.displayed * CostCeiling + 3*r.cups;
        }

        // Maximum possible unit cost over all wholesale days and ingredient quantities.
        const int CostCeiling = 4 * 2 + 3 * 3 + 3 * 4;
    }
}
