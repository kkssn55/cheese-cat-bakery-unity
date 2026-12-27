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

        // With a one-item sign, one piece is sold at the counter and the next
        // visitor needs another. Only the third can travel on that sale.
        // A mixer can cover two more visitors during the next bake. This is
        // advice, never a reason to silently raise a player's target.
        public int DispatchGoal(Bread id) =>
            !Continuous || !Known(id) ? 0 : MenuSelection==Bit(id) ? BatchLimit : 1;

        // The old customer is still walking out when the next ticket becomes
        // visible. Manual and automatic shipments must agree during that gap.
        public int Spare(Bread id) => !Known(id) ? 0 :
            Math.Max(0,Stock(id)-(WindowPick==id || Request(Completed)==id ? 1 : 0));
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
