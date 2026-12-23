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
            !Expanded && !FullyBuilt(item) && RoomFor(item) && Arrears==0 && Cash>=UpgradePrice(item);
        public bool Improve(FitOut item)
        {
            if (!CanImprove(item)) return false;
            int price=UpgradePrice(item);
            book.expanded=true;
            book.cash-=price;
            book.purchases+=price;
            if (item==FitOut.Floor) { book.floor++; book.widened=true; }
            else if (item==FitOut.Staff) Hire();
            else if (item==FitOut.Branch) book.branches++;
            else book.equipment|=1<<(int)item;
            CheckCareer();
            return true;
        }

        // Before opening, prepare two recipes that the owner has already learned.
        // Planning never consumes packs. Both ovens start at t=0 on confirmation,
        // so a return trip to the pantry cannot eat up the shorter baking time.
        public bool CanPlanTrays
        {
            get
            {
                if (Hours!=ShopHours.Preparing || OvenCount!=2 || Trial!=null ||
                    InBowl!=0 || InProgress!=0 || OnDisplay!=0 || TotalPacks==0) return false;
                foreach(var first in BakeryMenu.All)
                {
                    if (!Known(first.Id) || Packs(first.Id)==0) continue;
                    foreach(var second in BakeryMenu.All)
                        if (TrayLimit(second.Id,first.Id,1)>0) return true;
                }
                return false;
            }
        }

        public int TrayLimit(Bread id,Bread other,int used)
        {
            if (!Known(id) || !Known(other) || used<1 || used>BatchLimit) return 0;
            int left=AvailablePieces(id,other,used);
            return Math.Max(0,Math.Min(left,Math.Min(BatchLimit,Space-used)));
        }

        public bool OpenWithTrays(Bread first,int a,Bread second,int b)
        {
            if (!CanPlanTrays || a<1 || b<1 || a>TrayLimit(first,second,b) ||
                b>TrayLimit(second,first,a)) return false;
            if (!Open()) return false;
            Consume(first,a);
            Consume(second,b);
            book.materials+=BakeryMenu.Cost(first)*a+BakeryMenu.Cost(second)*b;
            Heat(0,first,a);
            Heat(1,second,b);
            var next=NextBake();
            if (next!=null) SetPlan(next.Id);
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
            if (Runner<0) return false;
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
                Effort(Runner,6);
                book.helperReturn=ReturnMs;
                return true;
            }
            int slot=-1;
            for (int i=0;i<OvenCount;i++)
                if (i!=Collecting && Oven(i).Ready && !Oven(i).Golden &&
                    (slot<0 || Oven(i).age>Oven(slot).age)) slot=i;
            if (slot<0) return changed;
            var load=Oven(slot);
            book.delivery=new OvenLoad { bread=load.bread, count=load.count, duration=CarryTime, left=CarryTime };
            book.ovens[slot]=default;
            return true;
        }
    }
}
