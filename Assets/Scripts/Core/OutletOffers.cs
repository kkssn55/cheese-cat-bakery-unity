using System;

namespace CheeseCat
{
    // Terms are per delivered piece. Old slots and v5 handovers use offer 0.
    public readonly struct OutletOffer
    {
        public readonly Bread Bread;
        public readonly int Pieces, Price;
        internal OutletOffer(Bread bread,int pieces,int price)
        {
            Bread=bread;
            Pieces=pieces;
            Price=price;
        }
    }

    [Serializable]
    public struct OrderBook
    {
        public int current, next;
    }

    public sealed partial class BakeryBusiness
    {
        public const int OffersPerBranch=3;

        public static OutletOffer Terms(int branch,int option)
        {
            if ((uint)branch>1 || (uint)option>=OffersPerBranch) return default;
            if (option==0) return new OutletOffer(BranchBread(branch),BranchLimit(branch),BranchPrice(branch));
            if (branch==0)
                return option==1 ? new OutletOffer(Bread.Cheese,3,11) : new OutletOffer(Bread.Croissant,2,19);
            return option==1 ? new OutletOffer(Bread.Croissant,4,18) : new OutletOffer(Bread.Melon,2,30);
        }

        public OrderBook Orders(int branch) => branch==0 ? book.railOrder : branch==1 ? book.parkOrder : default;
        public OutletOffer Contract(int branch) => Terms(branch,Orders(branch).current);
        // A pending receipt can cover several days, including the old terms
        // of a branch whose order has since changed.
        int OutletCeiling => Branches<2 || !Known(Bread.Melon) ? Terms(0,2).Price : Terms(1,2).Price;

        public bool CanOrder(int branch,int option) =>
            (uint)branch<Branches && (uint)option<OffersPerBranch && Known(Terms(branch,option).Bread);

        // An invoice fixes that branch's item, limit and price for the rest of
        // the day. Until then changes apply immediately. Revisions stay free.
        public bool Order(int branch,int option)
        {
            if (!CanOrder(branch,option)) return false;
            var row=Orders(branch);
            row.next=option;
            if (Dispatches(branch)==0) row.current=option;
            if (branch==0) book.railOrder=row;
            else book.parkOrder=row;
            return true;
        }

        // One place for the two independent switches. The global kitchen
        // can be off while a proprietor keeps a standing branch order.
        public bool DispatchWaiting(int branch) => AutoShip(branch) &&
            (!Automatic || Goal(Contract(branch).Bread)==0);

        // Prefer an empty target over a low one. A selected location wins
        // equal shortages. Fulfilled, manual and closed outlets need no edit.
        public Bread DispatchShortage(int preferred=-1)
        {
            Bread result=Bread.None;
            int rank=0;
            for (int site=0; site<Branches; site++)
            {
                var order=Contract(site);
                int goal=Goal(order.Bread);
                if (!AutoShip(site) || Dispatches(site)>=order.Pieces || goal>=DispatchGoal(order.Bread))
                    continue;
                int need=(goal==0 ? 4 : 2)+(site==preferred ? 1 : 0);
                if (need<=rank) continue;
                result=order.Bread;
                rank=need;
            }
            return result;
        }

        // When a single bread fills every order, the next guest needs it
        // after each sale too. For mixed menus keep one counter piece only
        // if a remaining ticket can buy that bread at its current price.
        // The suggestion never spends or changes the player's target.
        public int DispatchGoal(Bread id)
        {
            if (!Continuous || !Known(id)) return 0;
            if (MenuSelection==Bit(id)) return BatchLimit;
            return Demand(id,true)>0 ? 2 : 1;
        }

        // A preview belongs to a live, opted-in delivery. Never create a
        // target for a closed shop, a finished contract or a manual shift.
        public bool CanSuggestDispatch(Bread id) => Continuous && Automatic && !PreviewTomorrow &&
            Known(id) && ForOutlet(id) && Goal(id)<DispatchGoal(id);

        // The queue already shows tomorrow's first guest during today's last
        // exit. Request(Completed) has no ticket at that index. Use the same
        // next loaf as the queue, including a one-off window pick.
        public int Spare(Bread id)
        {
            if (!Known(id)) return 0;
            var counter = Customer==BuyerStep.Leaving ? Upcoming(1) : Request(Completed);
            return Math.Max(0,Stock(id)-(counter==id ? 1 : 0));
        }
        // Evaluate the proposed contract, not the one being replaced.
        // Switching the only active route away from a bread can free target
        // space, but never frees a paid loaf or another shop's commitment.
        public GoalEstimate EstimateDispatchGoal(int branch,int option)
        {
            if (!Continuous || !CanOrder(branch,option) || Dispatches(branch)!=0) return default;
            var after=new BakeryBusiness(Snapshot());
            after.Order(branch,option);
            var id=after.Contract(branch).Bread;
            return after.EstimateGoal(id,after.DispatchGoal(id));
        }

        // For the contract cards, quote one alternative at a time. Two
        // outlets can be drawing from the same tray. A signature or a
        // preview never reserves a loaf or changes the balance.
        public int AvailableToShip(int branch,int option)
        {
            if (!Continuous || !CanOrder(branch,option)) return 0;
            var invoice=Orders(branch);
            int sent=Dispatches(branch);
            if (sent>0 && option!=invoice.current) return 0;
            var order=Terms(branch,option);
            int remaining=Math.Min(order.Pieces-sent,(MaxCash-Cash)/order.Price);
            return Math.Min(remaining,Spare(order.Bread));
        }

        public int OutletCount(Bread id) =>
            (Contract(0).Bread==id ? book.station : 0)+(Contract(1).Bread==id ? book.park : 0);
        int OutletRevenue(Bread id) =>
            (Contract(0).Bread==id ? book.station*Contract(0).Price : 0)+
            (Contract(1).Bread==id ? book.park*Contract(1).Price : 0);

        bool ValidOrder(int branch)
        {
            var row=Orders(branch);
            if (branch>=Branches) return row.current==0 && row.next==0;
            if (!CanOrder(branch,row.current) || !CanOrder(branch,row.next)) return false;
            int imported=branch==0 ? Transfer.station : Transfer.park;
            if (Transfer.active && imported>0 && row.current!=0) return false;
            return row.current==row.next || Dispatches(branch)>0;
        }
    }
}
