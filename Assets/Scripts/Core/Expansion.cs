using System;

namespace CheeseCat
{
    public sealed partial class BakeryBusiness
    {
        public int FloorLevel => book.floor;
        public int Staff => book.staff;
        public int Branches => book.branches;
        public int ClerkSales => book.clerkSales;
        public int AssistantBatches => book.deliveries;
        public OvenLoad Delivery => book.delivery;
        public int HelperReturn => book.helperReturn;
        public const int CarryMs = 2200, ReturnMs = 1500;
        public int Shipped => book.station+book.park;
        public int Dispatches(int branch) => branch==0 ? book.station : book.park;
        public static Bread BranchBread(int branch) => branch==0 ? Bread.Loaf : Bread.Cheese;
        public static int BranchLimit(int branch) => branch==0 ? 3 : 5;
        public static int BranchPrice(int branch) => Quote(BranchBread(branch),1);
        public int BranchSales(int branch) => branch==0 ? book.stationSales : book.parkSales;
        public bool HasDispatchesLeft => Branches>0 && Dispatches(0)<BranchLimit(0) ||
            Branches>1 && Dispatches(1)<BranchLimit(1);
        public int BranchIncome => book.stationSales+book.parkSales;

        public int Level(FitOut item)
        {
            switch (item)
            {
                case FitOut.Floor: return FloorLevel;
                case FitOut.Staff: return Staff;
                case FitOut.Branch: return Branches;
                default: return (book.equipment & (1<<(int)item))!=0 ? 1 : 0;
            }
        }
        public bool Owns(FitOut item) => Level(item)>0;
        public bool FullyBuilt(FitOut item) => Level(item)>=(item>=FitOut.Floor ? 2 : 1);
        public int UpgradePrice(FitOut item)
        {
            switch (item)
            {
                case FitOut.Showcase: return 350;
                case FitOut.Mixer: return 450;
                case FitOut.Oven: return 600;
                case FitOut.Floor: return FloorLevel==0 ? 400 : 800;
                case FitOut.Staff: return Staff==0 ? 350 : 650;
                case FitOut.Branch: return Branches==0 ? 900 : 1500;
                default: throw new ArgumentOutOfRangeException(nameof(item));
            }
        }
        public bool RoomFor(FitOut item) => item==FitOut.Staff ? Staff<FloorLevel :
            item!=FitOut.Branch || Branches<Staff;
        public bool CanImprove(FitOut item) => (uint)item<=(uint)FitOut.Branch && Hours==ShopHours.Closed &&
            !Expanded && !FullyBuilt(item) && RoomFor(item) && Cash>=UpgradePrice(item);
        public bool Improve(FitOut item)
        {
            if (!CanImprove(item)) return false;
            int price=UpgradePrice(item);
            book.expanded=true;
            book.cash-=price;
            book.purchases+=price;
            if (item==FitOut.Floor) book.floor++;
            else if (item==FitOut.Staff) book.staff++;
            else if (item==FitOut.Branch) book.branches++;
            else book.equipment|=1<<(int)item;
            return true;
        }

        // A branch buys actual display stock. The same piece cannot be sold at
        // the register or be converted into a treat at the end of this day.
        public bool CanShip(int branch) => Hours==ShopHours.Open && (uint)branch<Branches &&
            Dispatches(branch)<BranchLimit(branch) && Stock(BranchBread(branch))>0;
        public bool Ship(int branch)
        {
            if (!CanShip(branch)) return false;
            int paid=Sell(BranchBread(branch),BranchPrice(branch));
            if (branch==0) { book.station++; book.stationSales+=paid; }
            else { book.park++; book.parkSales+=paid; }
            return true;
        }

        // Leave the entire golden tap window to the owner. An uncollected
        // tray then makes a real, interrupt-safe trip to the display.
        // Transient like the movement queue. Reloading never commits an old tap.
        internal int Collecting { get; set; } = -1;
        bool Deliver(int dt)
        {
            if (Staff<2) return false;
            bool changed=false;
            if (HelperReturn>0)
            {
                book.helperReturn=Math.Max(0,HelperReturn-dt);
                if (HelperReturn>0) return false;
                changed=true;
            }
            if (!Delivery.Empty)
            {
                book.delivery.left=Math.Max(0,Delivery.left-dt);
                if (Delivery.left!=0) return false;
                PutOnShelf(Delivery.bread,Delivery.count,false);
                book.delivery=default;
                book.deliveries++;
                book.helperReturn=ReturnMs;
                return true;
            }
            int slot=-1;
            for (int i=0;i<OvenCount;i++)
                if (i!=Collecting && Oven(i).Ready && !Oven(i).Golden &&
                    (slot<0 || Oven(i).age>Oven(slot).age)) slot=i;
            if (slot<0) return changed;
            var load=Oven(slot);
            book.delivery=new OvenLoad { bread=load.bread, count=load.count, duration=CarryMs, left=CarryMs };
            book.ovens[slot]=default;
            return true;
        }
    }
}
