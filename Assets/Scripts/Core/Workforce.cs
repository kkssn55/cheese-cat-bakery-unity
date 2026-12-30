using System;

namespace CheeseCat
{
    // Numeric values and fatigue units are shared with the v5 employee cards.
    public enum Duty { Automatic, Register, Serving, Baking, Pantry, Rest }

    [Serializable]
    public struct Timecard
    {
        public Duty duty;
        public int fatigue, worked, breaks, tasks;
        public Practice practice;
    }

    [Serializable]
    public struct OvenLoad
    {
        public Bread bread;
        public int count, left, duration, age;
        public bool Empty => bread == Bread.None;
        public int Pieces(Bread id) => bread == id ? count : 0;
    }

    // Compare automatic discounts with unattended checkout. Only tickets that
    // can be supplied are counted. A price match is not necessarily an extra sale.
    public readonly struct RegisterImpact
    {
        public readonly MenuEstimate Alone,Staffed;
        public int Matched => Staffed.Buyers-Alone.Buyers;
        public int Pieces => Staffed.Covered-Alone.Covered;
        public int Receipts => Staffed.CoveredReceipts-Alone.CoveredReceipts;
        public int Margin => Staffed.CoveredMargin-Alone.CoveredMargin;

        internal RegisterImpact(MenuEstimate alone,MenuEstimate staffed)
        {
            Alone=alone;
            Staffed=staffed;
        }
    }

    // Only compare the *additional* wage of this worker with rest. An
    // earlier part interval still counts after a break. The total time left
    // depends on stock and future taps, so quote a threshold, not a payout.
    public readonly struct RegisterShift
    {
        public readonly RegisterImpact Sales;
        public readonly Duty Current;
        readonly int longestShift;
        public readonly int NextWageMs;
        public int MaxExtraWages => AdditionalWages(longestShift);
        public Duty Next => Current==Duty.Register ? Duty.Rest : Duty.Register;
        public bool RestOption => Current==Duty.Rest || Next==Duty.Rest;

        // The additional pay incurred by assigning this worker to the till
        // rather than resting for this many milliseconds, before any cash cap.
        public int AdditionalWages(int ms) => !RestOption || NextWageMs<=0 || ms<NextWageMs ?
            0 : 1+(ms-NextWageMs)/BakeryBusiness.WageInterval;

        public int? BreakEvenMs => RestOption && Sales.Margin>0 && Sales.Margin<=MaxExtraWages ?
            NextWageMs+(Sales.Margin-1)*BakeryBusiness.WageInterval : (int?)null;

        internal RegisterShift(RegisterImpact sales,Duty current,int worked,int remaining)
        {
            Sales=sales;
            Current=current;
            NextWageMs=BakeryBusiness.WageInterval-worked%BakeryBusiness.WageInterval;
            longestShift=remaining;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public const int WageInterval = 20000, WorkPerPoint = 4000, OvernightRest = 20;
        const int RestRate=8;
        public const int CarryMs = 2200, ReturnMs = 1500, PickupWindow = 2000;
        const int MaxFatigue = 100 * WorkPerPoint;
        public Timecard Worker(int i) => (uint)i < Staff ? book.team[i] : default;
        public Duty Role(int i)
        {
            if ((uint)i >= Staff) return Duty.Automatic;
            var job = Worker(i).duty;
            return job != Duty.Automatic ? job : i == 0 ? Duty.Register : Duty.Serving;
        }

        public int Employee(Duty duty)
        {
            for (int i = 0; i < Staff; i++) if (Role(i) == duty) return i;
            return -1;
        }

        public int Runner => Employee(Duty.Serving);
        public int Baker => Employee(Duty.Baking);
        public int Cashier => Employee(Duty.Register);
        public int Fatigue(int i) => Worker(i).fatigue / WorkPerPoint;
        public int Efficiency(int i) => EfficiencyFor(i, Role(i));

        // Preview the *destination* job. Carrying a till pin across to the oven
        // must not shorten the forecast or the next batch. Keep the same three
        // effort tiers so trays already on the road retain their saved duration.
        public int EfficiencyFor(int i, Duty job)
        {
            if ((uint)i >= Staff) return 0;
            int usual = Fatigue(i) >= 80 ? 60 : Fatigue(i) >= 50 ? 80 : 100;
            return Math.Max(usual, Record(i).Minimum(job));
        }

        int Delay(int i, Duty job) => 20 * (100 - EfficiencyFor(i, job));
        int PantryLimit(int i) => EfficiencyFor(i, Duty.Pantry) / 20;
        public int MixingTime => KneadAt(Baker);
        public int CarryTime => CarryMs + Delay(Runner, Duty.Serving);
        int TillDelay => Cashier < 0 ? 0 : Delay(Cashier, Duty.Register);
        public int WageBill => Worker(0).worked / WageInterval + Worker(1).worked / WageInterval +
            (Transfer.active ? Transfer.unpaid : 0);
        public int Wages => Math.Min(Cash, WageBill);
        public int YesterdayWages => book.yesterdayWages;
        public OvenLoad Delivery => book.delivery;
        public int HelperReturn => book.helperReturn;
        public int PreviousBatches => book.previousOvens[0].count + book.previousOvens[1].count;
        public int Space => Capacity - OnDisplay - Count - Delivery.count - PreviousBatches - SideBatch.count;
        public bool AtWorkWithTray(int i) => i >= 0 && i == Runner && (!Delivery.Empty || HelperReturn > 0);

        public bool CanAssign(int i, Duty duty) => (uint)i < Staff && duty >= Duty.Register &&
            duty <= Duty.Rest && Role(i) != duty && !AtWorkWithTray(i) &&
            (duty == Duty.Rest || !AtWorkWithTray(Employee(duty)));

        // Assign swaps two occupied jobs. Rest has no exclusive slot.
        public int CashierAfter(int i,Duty job)
        {
            if (!CanAssign(i,job)) return Cashier;
            if (job==Duty.Register) return i;
            if (Cashier!=i) return Cashier;
            return job==Duty.Rest ? -1 : Employee(job);
        }

        public bool Assign(int i, Duty duty)
        {
            if (!CanAssign(i, duty)) return false;
            int other = duty == Duty.Rest ? -1 : Employee(duty);
            if (other >= 0) book.team[other].duty = Role(i);
            book.team[i].duty = duty;
            return true;
        }

        // A forecast for this worker at their current fatigue. Nothing is clocked
        // or reserved by hovering a duty. Ready stock and the kitchen queue are
        // deliberately not a guarantee of sales, so count budget matches only.
        public int ClerkMatches
        {
            get
            {
                int extra=0;
                for (int j=Completed;j<Guests;j++)
                {
                    var id=Request(j);
                    int cap=Budget(j);
                    if (Price(id)>cap && CanMatch(id,PricePercent(id),cap)) extra++;
                }
                return extra;
            }
        }
        // For the paused individual card only. Do not recalculate on every
        // frame of a drag. The longest remaining day lets every guest wait
        // out the full patience period and includes the final walk out.
        public bool QuoteRegister(int worker,out RegisterShift shift)
        {
            shift=default;
            if (!Continuous || (uint)worker>=Staff || PreviewTomorrow) return false;
            var current=Role(worker);
            var next=current==Duty.Register ? Duty.Rest : Duty.Register;
            if (!CanAssign(worker,next) || next==Duty.Register && Cashier>=0) return false;
            var sale=CompareRegister();
            if (sale.Alone.Requests==0) return false;
            int remaining=sale.Alone.Requests*(Visit+Patience+Exit)-VisitTime;
            shift=new RegisterShift(sale,current,Worker(worker).worked,remaining);
            return true;
        }

        public int KneadAt(int i) => KneadTime-5*EfficiencyFor(i,Duty.Baking);
        public int CarryAt(int i) => (uint)i<Staff ? CarryMs+Delay(i,Duty.Serving) : 0;
        public int DiscountAt(int i) => Math.Min(BatchLimit,PantryLimit(i));
        public int RestMs(int i) => (Worker(i).fatigue+RestRate-1)/RestRate;

        // A pantry worker saves one gold on the first 5 / 4 / 3 pieces, never
        // making an ingredient free. Previously purchased v5 supplies pay first.
        int Invoice(Recipe recipe, int count)
        {
            int unit = Cost(recipe);
            int saved = unit == 1 ? 0 : Math.Min(count, PantryLimit(Employee(Duty.Pantry)));
            return unit * count - saved;
        }

        public int BatchCost(Recipe recipe, int count) => Math.Max(0, Invoice(recipe, count) - Transfer.supplies);

        int Affordable(Recipe recipe)
        {
            for (int n = BatchLimit; n > 0; n--) if (BatchCost(recipe, n) <= Cash) return n;
            return 0;
        }

        int PayForBatch(Recipe recipe, int count)
        {
            int invoice = Invoice(recipe, count);
            int credit = Math.Min(Transfer.supplies, invoice);
            book.transfer.supplies -= credit;
            book.covered[(int)recipe.Id] += Cost(recipe) * count - invoice + credit;
            if (invoice < Cost(recipe) * count) Effort(Employee(Duty.Pantry), 3);
            return invoice - credit;
        }

        void Effort(int i, int points)
        {
            if ((uint)i >= Staff) return;
            ref var w = ref book.team[i];
            w.tasks++;
            var role=Role(i);
            // Finish the current task at its original rank. No credit for an
            // assignment alone, an idle second, a rest, or a manual delivery.
            points-=w.practice.Relief(role);
            w.fatigue = Math.Min(MaxFatigue, w.fatigue + points * WorkPerPoint);
            w.practice.Complete(role,MarksPerTask(i,role));
        }

        void WorkFor(int dt)
        {
            for (int i = 0; i < Staff; i++)
            {
                ref var w = ref book.team[i];
                if (Role(i) == Duty.Rest)
                {
                    w.breaks += dt;
                    w.fatigue = Math.Max(0, w.fatigue - RestRate * dt);
                }
                else
                {
                    w.worked += dt;
                    w.fatigue = Math.Min(MaxFatigue, w.fatigue + dt);
                }
            }
        }

        void CloseShift()
        {
            int wages = Wages;
            book.cash -= wages;
            book.yesterdayWages = wages;
            if (settlingOffline) book.returnSlip.wages += wages;
            for (int i = 0; i < Staff; i++)
            {
                ref var w = ref book.team[i];
                w.fatigue = Math.Max(0, w.fatigue - OvernightRest * WorkPerPoint);
                w.breaks = w.worked = w.tasks = 0;
            }
            book.railOrder.current=book.railOrder.next;
            book.parkOrder.current=book.parkOrder.next;
            book.station = book.park = book.deliveries = book.clerkSales = 0;
            book.expanded = book.widened = book.transfer.active = false;
            book.transferredGold = 0;
            Array.Clear(book.covered, 0, book.covered.Length);
        }

        // Transient like the route itself. A queued manual pickup always beats the runner.
        internal bool Collecting { get; set; }
        public bool RunnerCanCollect => Runner >= 0 && Delivery.Empty && HelperReturn == 0 &&
            (settlingOffline ? ReturnSlip.mode == ShopAbsence.Auto : !Collecting);

        int NextKitchenEvent(int dt)
        {
            if (Remaining > 0) dt = Math.Min(dt, Remaining);
            if (!Delivery.Empty) dt = Math.Min(dt, Delivery.left);
            if (!SideBatch.Empty) dt = Math.Min(dt, SideBatch.left);
            if (HelperReturn > 0) dt = Math.Min(dt, HelperReturn);
            foreach (var tray in book.previousOvens)
                if (!tray.Empty) dt = Math.Min(dt, tray.left);
            if (Step == BakeStep.Ready && RunnerCanCollect)
                dt = Math.Min(dt, Math.Max(1, PickupWindow - book.readyAge));
            return dt;
        }

        bool AdvanceKitchen(int dt)
        {
            bool changed = false;
            WorkFor(dt);
            if (Remaining > 0)
            {
                book.remaining -= dt;
                if (Remaining == 0)
                {
                    book.step = Step == BakeStep.Kneading ? BakeStep.Dough : BakeStep.Ready;
                    changed = true;
                }
            }
            else if (Step == BakeStep.Ready && Runner >= 0)
                book.readyAge = Math.Min(PickupWindow, book.readyAge + dt);

            if (!SideBatch.Empty && (book.dining.batch.left -= dt) == 0)
            {
                PutOnShelf(SideBatch.bread, SideBatch.count);
                book.dining.batch = default;
                changed = true;
            }
            // The two paid ovens in an imported v5 kitchen finish just once. They
            // reserve display space until the last loaf lands, even across midnight.
            for (int i = 0; i < book.previousOvens.Length; i++)
            {
                ref var tray = ref book.previousOvens[i];
                if (tray.Empty || (tray.left -= dt) > 0) continue;
                PutOnShelf(tray.bread, tray.count);
                tray = default;
                changed = true;
            }
            if (HelperReturn > 0)
            {
                book.helperReturn -= dt;
                if (HelperReturn == 0) changed = true;
            }
            if (!Delivery.Empty && (book.delivery.left -= dt) == 0)
            {
                PutOnShelf(Delivery.bread, Delivery.count);
                book.delivery = default;
                book.deliveries++;
                book.helperReturn = ReturnMs;
                Effort(Runner, 6);
                changed = true;
            }
            if (Step == BakeStep.Ready && RunnerCanCollect && book.readyAge >= PickupWindow)
            {
                book.delivery = new OvenLoad { bread = book.batch, count = Count, left = CarryTime, duration = CarryTime };
                ClearHands();
                changed = true;
            }
            return changed;
        }

        internal static bool ValidWorker(Timecard w, bool hired, int maxMs)
        {
            if (!hired) return w.duty == Duty.Automatic && w.fatigue == 0 && w.worked == 0 && w.breaks == 0 && w.tasks == 0 &&
                w.practice.Equals(default(Practice));
            return w.practice.Valid && (uint)w.duty <= (uint)Duty.Rest && (uint)w.fatigue <= MaxFatigue &&
                (uint)w.worked <= maxMs && (uint)w.breaks <= maxMs - w.worked && (uint)w.tasks <= 500;
        }

        bool ValidTeam()
        {
            if (Staff == 2 && Role(0) == Role(1) && Role(0) != Duty.Rest ||
                (uint)HelperReturn > ReturnMs || HelperReturn > 0 && (Runner < 0 || !Delivery.Empty) ||
                (uint)book.readyAge > PickupWindow || book.readyAge > 0 && Step != BakeStep.Ready ||
                (uint)YesterdayWages > 200) return false;
            for (int i = 0; i < 2; i++)
            {
                // At most 17 waits of 30 s plus entry and exit and a v5 partial pay period.
                if (!ValidWorker(book.team[i], i < Staff, 620000)) return false;
                var load = book.previousOvens[i];
                if (!ValidLoad(load, false) || !load.Empty && (Transfer.day == 0 || i == 1 && !Owns(FitOut.Oven))) return false;
            }
            return ValidLoad(Delivery, true);
        }

        bool ValidLoad(OvenLoad load, bool delivery)
        {
            if (load.Empty) return load.count == 0 && load.duration == 0 && load.left == 0 && load.age == 0;
            if (load.count < 1 || load.count > BatchLimit || !Known(load.bread) || load.left <= 0 ||
                load.left > load.duration || load.age != 0) return false;
            return delivery ? Runner >= 0 && (load.duration == CarryMs || load.duration == CarryMs + 400 ||
                load.duration == CarryMs + 800) : load.duration <= 36400;
        }
    }
}
