using System;

namespace CheeseCat
{
    public enum ChangeKind { None, Price, Menu }

    // A small observation window, never another ledger. Only actual in-person
    // tickets enter the sample. There is no inferred sale for the old policy.
    [Serializable]
    public struct CounterSample
    {
        public const int Size=4;
        public ChangeKind kind;
        public Bread bread;
        public int before, after;
        public bool skipTicket;
        public int guests, orders, bought, cheaper, swapped, tooDear, empty, receipts;

        // Zero is the rotating menu. Its actual range depends on the day
        // and the shop, so a single changed bit is not a single-loaf edit
        // when either board uses that mode.
        public Bread ChangedListing
        {
            get
            {
                if (kind!=ChangeKind.Menu || before==0 || after==0) return Bread.None;
                int changed=before^after;
                foreach (var recipe in ShopMenu.All)
                    if (changed==(1<<(int)recipe.Id)) return recipe.Id;
                return Bread.None;
            }
        }

        public bool RestoresListing => ChangedListing!=Bread.None && (before & ~after)!=0;

        public bool Active => kind!=ChangeKind.None;
        public bool Complete => guests==Size;
        public int Passed => orders-bought-swapped-tooDear-empty;

        internal void Observe(Bread wanted,Bread sale,int ticket,int paid,int total,bool inStock,int limit,bool offline)
        {
            if (!Active || Complete) return;
            // The order in the customer's paws stays with the old decision,
            // including if that guest leaves while the shop is closed.
            if (skipTicket) { skipTicket=false; return; }
            if (offline) return;
            guests++;
            if (kind==ChangeKind.Price && wanted!=bread) return;
            orders++;
            if (sale==wanted)
            {
                bought++;
                if (paid<ticket) cheaper++;
                receipts+=total;
            }
            else if (sale!=Bread.None) swapped++;
            else if (!inStock) empty++;
            else if (ticket>limit) tooDear++;
        }

        internal bool ValidCounts()
        {
            if ((uint)guests>Size || (uint)orders>guests || (uint)bought>orders || (uint)cheaper>bought ||
                (uint)swapped>orders || (uint)tooDear>orders || (uint)empty>orders || Passed<0 ||
                skipTicket && guests!=0) return false;
            // Maximum tag + sign + letter + milk + window tip. A replacement
            // is a separate sale in the till, never a sale of the requested item.
            int ceiling=BakeryBusiness.TagPrice(Bread.Cake,160)+1+3+BakeryBusiness.MilkPrice(Bread.Cake)+3;
            return receipts>=bought && receipts<=bought*ceiling;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public CounterSample RecentChange => book.change;

        // The last posted price is a comparison point, not a second
        // transaction. Re-evaluate the offer against today's stock and guests.
        public bool TryPreviousPrice(Bread id,out int percent)
        {
            percent=0;
            var change=RecentChange;
            if (change.kind!=ChangeKind.Price || change.bread!=id || !ValidChange() ||
                TagPrice(id,change.before)==Price(id)) return false;
            percent=change.before;
            return true;
        }

        void ObservePrice(Bread id,int price)
        {
            int previous=PricePercent(id);
            if (!Continuous || previous==price) return;
            book.change=new CounterSample { kind=ChangeKind.Price, bread=id,
                before=previous, after=price, skipTicket=HasTicket(Completed) };
        }

        void ObserveMenu(int selection)
        {
            book.change=new CounterSample { kind=ChangeKind.Menu,
                before=MenuSelection, after=selection, skipTicket=HasTicket(Completed) };
        }

        bool ValidChange()
        {
            var c=RecentChange;
            if (!c.Active) return c.Equals(default(CounterSample));
            if (!Continuous || c.before==c.after || !c.ValidCounts() || c.skipTicket && !HasTicket(Completed))
                return false;
            switch (c.kind)
            {
                case ChangeKind.Price:
                    return Known(c.bread) && c.before%10==0 && TagPrice(c.bread,c.before)>0 &&
                        c.after==PricePercent(c.bread);
                case ChangeKind.Menu:
                    return c.bread==Bread.None && CanList(c.before) &&
                        c.after==MenuSelection && c.orders==c.guests;
                default: return false;
            }
        }

        // Re-price remaining orders on the same book. The old menu is applied
        // as a new choice today: it must not resurrect yesterday's sign,
        // change a ticket already held by a visitor, or undo any actual sale.
        public bool CompareChange(CounterSample shown,out MenuEstimate keep,out MenuEstimate revert)
        {
            keep=revert=default;
            if (!shown.Active || !shown.Equals(RecentChange)) return false;
            var shop=PreviewTomorrow ? NextCounter() : this;
            if (shown.kind==ChangeKind.Price)
            {
                keep=shop.Estimate(shown.bread,shown.after);
                revert=shop.Estimate(shown.bread,shown.before);
            }
            else
            {
                keep=shop.EstimateBoard(shown.after);
                revert=shop.EstimateBoard(shown.before);
            }
            return true;
        }

        // Test a single refill rule on copies of BOTH alternatives. The
        // previous board can contain a loaf that is off the current menu.
        // Cost and space refer to the board on which it first goes short.
        public bool CompareRefill(CounterSample shown,Bread bread,int target,
            out MenuEstimate keep,out MenuEstimate revert,out GoalEstimate batch)
        {
            keep=revert=default;
            batch=default;
            if (!Automatic || !Known(bread) || (uint)target>Capacity || Goal(bread)!=0 ||
                !shown.Active || !shown.Equals(RecentChange)) return false;
            var test=PreviewTomorrow ? NextCounter() : new BakeryBusiness(Snapshot());
            if (!test.CompareChange(shown,out var current,out var old) ||
                current.FirstMissing!=bread && old.FirstMissing!=bread ||
                !test.SetGoal(bread,target) || !test.CompareChange(shown,out keep,out revert)) return false;
            if (shown.kind==ChangeKind.Menu && current.FirstMissing!=bread && !test.PostMenu(shown.before))
                return false;
            batch=test.EstimateGoal(bread,target);
            return true;
        }

        // Only update a recipe still missing from this comparison. The old
        // policy is never applied implicitly, even on a one-item board.
        public bool ApplyRefill(CounterSample shown,Bread bread,int target) =>
            target>0 && CompareRefill(shown,bread,target,out _,out _,out _) && SetGoal(bread,target);

        // Only undo the named choice. Leave stock, targets, money, today's
        // tickets and other adjustments alone, then observe the next four.
        public bool RevertChange(CounterSample shown)
        {
            if (!shown.Active || !shown.Equals(RecentChange)) return false;
            return shown.kind==ChangeKind.Menu ? PostMenu(shown.before) : SetTag(shown.bread,shown.before);
        }
    }
}
