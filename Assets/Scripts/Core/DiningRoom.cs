using System;

namespace CheeseCat
{
    [Serializable]
    public struct DiningRoom
    {
        public bool moreTables, openedToday, sideOven, breadOnly;
        public bool flowers, tea;
        public WindowStyle style;
        public int layout, handoff, menu;
        public OvenLoad batch;
        public Bread special, windowPick;
        // Optional for older saves. Only the current sign can be undone.
        public Bread previousFeature;
        public NeighbourPost post;
    }

    // All fields have a useful zero value for existing saves. No second till or saved clock.
    public sealed partial class BakeryBusiness
    {
        public int Tables => book.dining.moreTables ? 4 : 2;
        public int TableLayout => book.dining.layout;
        public int TableGuests => book.dining.openedToday ? 0 : Tables - 2;
        public OvenLoad SideBatch => book.dining.batch;

        bool Install(FitOut item)
        {
            if (!CanExpand(item)) return false;
            if (item == FitOut.Tables)
                book.dining.moreTables = book.dining.openedToday = true;
            else book.dining.sideOven = true;
            int price = ExpansionPrice(item);
            book.cash -= price;
            book.purchases += price;
            return true;
        }

        // The four window bays are clear of both the kitchen and the queue.
        // layout is a permutation index. A trade exchanges two tables, never creates a fifth.
        public int TableAt(int bay) => TableAt(TableLayout,bay);
        int TableAt(int order,int bay)
        {
            if ((uint)bay >= 4) return -1;
            int available = 0x3210;
            for (int i = 0; i < bay; i++)
            {
                int shift = (order % (4-i)) * 4;
                order /= 4-i;
                int mask = (1 << shift)-1;
                available = (available & mask) | ((available >> 4) & ~mask);
            }
            int table = (available >> ((order % (4-bay)) * 4)) & 15;
            return table < Tables ? table : -1;
        }

        public bool Arrange(int from,int to)
        {
            if (!Continuous || (uint)to >= 4 || from == to || TableAt(from) < 0) return false;
            // Empty spaces have no identity. Keep the first arrangement matching the swap.
            int a = TableAt(0), b = TableAt(1), c = TableAt(2), d = TableAt(3);
            int Before(int i) => i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
            for (int order = 0; order < 24; order++)
            {
                bool same = true;
                for (int slot = 0; slot < 4; slot++)
                    if (TableAt(order,slot) != Before(slot == from ? to : slot == to ? from : slot)) { same=false; break; }
                if (same) { book.dining.layout = order; return true; }
            }
            return false;
        }

        public RefillPlan SidePlan => !Owns(FitOut.SideOven) || !SideBatch.Empty ?
            new RefillPlan(Bread.None,0,BakeProblem.Busy) : Refill(true);

        // A single automatic pan, only alongside an active oven and a different recipe.
        // This helper includes mixing and a slide onto the display. Its arrival shares
        // the same reservation, ingredient bill and day-rollover logic as the first pan.
        internal bool FillSideOven()
        {
            var plan = SidePlan;
            if (plan.Count == 0 || settlingOffline) return false;
            var recipe = ShopMenu.Get(plan.Id);
            int duration = MixingTime + Seconds(recipe)*1000 + CarryMs;
            int cost = PayForBatch(recipe, plan.Count);
            book.cash -= cost;
            book.materials += cost;
            book.dining.batch = new OvenLoad { bread=plan.Id, count=plan.Count, left=duration, duration=duration };
            RecordCost(cost);
            Effort(Baker,4);
            return true;
        }

        void CloseDining()
        {
            book.dining.openedToday = false;
            book.dining.special = book.dining.previousFeature = Bread.None;
            RecordWages(Wages);
            book.cups = null;
            book.previous = book.report;
            book.report = default;
        }

        bool ValidDining()
        {
            var d = book.dining;
            if ((!Continuous && !d.Equals(default(DiningRoom))) ||
                d.openedToday && (!d.moreTables || Purchases < ExpansionPrice(FitOut.Tables)) ||
                d.menu!=0 && (!CanList(d.menu) || !Listed(book.featured)) ||
                (uint)d.layout >= 24 || d.sideOven && (FloorLevel==0 || !Owns(FitOut.Oven)) ||
                d.handoff!=0 && (d.handoff<Arrival || d.handoff>=GuestLine.InLine || VisitTime>=0 ||
                    LastSale==Bread.None || book.report.assists==0) ||
                d.special != Bread.None && (d.special != book.featured || !Known(d.special)) ||
                d.previousFeature!=Bread.None &&
                    (d.special==Bread.None || d.previousFeature==d.special || !Listed(d.previousFeature)) ||
                !ValidStyle() || !ValidPick || !ValidTags() || !ValidCups() || !ValidPost() || !ValidReport(book.report,Served) || !ValidReport(book.previous,17) ||
                book.report.tooDear>PriceLosses || book.report.empty>Missed-PriceLosses) return false;
            if (!ValidLoad(d.batch,false)) return false;
            if (d.batch.Empty) return true;
            if (!d.sideOven || PreviousBatches > 0) return false;
            int mixing = d.batch.duration - Seconds(ShopMenu.Get(d.batch.bread))*1000 - CarryMs;
            return mixing == KneadTime || mixing == KneadTime-500 || mixing == KneadTime-400 || mixing == KneadTime-300;
        }
    }
}
