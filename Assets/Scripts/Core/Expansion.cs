using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CheeseCat
{
    // Counter-only bread retains its v5 id. Keep the Oven Rush catalogue and prices unchanged.
    public static class ShopMenu
    {
        public const int Slots = (int)Bread.Loaf + 1;
        public static readonly Recipe Loaf = new Recipe(Bread.Loaf, "식빵", 1,0,0, 6,7,0);
        public static readonly ReadOnlyCollection<Recipe> All = new List<Recipe>(Recipe.All) { Loaf }.AsReadOnly();
        public static Recipe Get(Bread id) => id == Bread.Loaf ? Loaf : Recipe.Get(id);
    }

    public sealed partial class BakeryBusiness
    {
        public int FloorLevel => book.floor;
        public int Staff => book.staff;
        public int Branches => book.branches;
        public bool Expanded => book.expanded;
        public int ClerkSales => book.clerkSales;
        public int AssistantBatches => book.deliveries;
        public int Level(FitOut item)
        {
            switch (item)
            {
                case FitOut.Floor: return FloorLevel;
                case FitOut.Staff: return Staff;
                case FitOut.Branch: return Branches;
                default: return Owns(item) ? 1 : 0;
            }
        }

        // One construction, hire or new outlet per business day. Equipment still follows
        // the existing rules for an idle oven. No closure or loss of an in-flight order.
        public int ExpansionPrice(FitOut item)
        {
            switch (item)
            {
                case FitOut.Tables: return 30;
                case FitOut.SideOven: return 280;
                case FitOut.Floor: return FloorLevel == 0 ? 120 : 260;
                case FitOut.Staff: return Staff == 0 ? 100 : 200;
                case FitOut.Branch: return Branches == 0 ? 240 : 440;
                default: throw new ArgumentOutOfRangeException(nameof(item));
            }
        }

        public bool RoomFor(FitOut item) => item == FitOut.Tables ? Tables == 2 :
            item == FitOut.SideOven ? FloorLevel > 0 && Owns(FitOut.Oven) && !Owns(item) : item == FitOut.Floor ? FloorLevel < 2 :
            item == FitOut.Staff ? Staff < FloorLevel : item == FitOut.Branch && Branches < Staff;
        public bool CanExpand(FitOut item) => Continuous && (item >= FitOut.Tables || !Expanded) &&
            RoomFor(item) && Cash >= ExpansionPrice(item);

        bool Expand(FitOut item)
        {
            if (!CanExpand(item)) return false;
            int price = ExpansionPrice(item);
            book.expanded = true;
            book.cash -= price;
            book.purchases += price;
            if (item == FitOut.Floor)
            {
                book.floor++;
                // The footprint changes now. Keep today's last ticket and guest count stable.
                book.widened = true;
            }
            else if (item == FitOut.Staff)
            {
                var role = Staff == 0 || Role(0) == Duty.Serving ? Duty.Register : Duty.Serving;
                book.team[book.staff++].duty = role;
            }
            else book.branches++;
            return true;
        }

        public static Bread BranchBread(int branch) => branch == 0 ? Bread.Loaf : Bread.Cheese;
        public static int BranchLimit(int branch) => branch == 0 ? 3 : 5;
        public static int BranchPrice(int branch) => Quote(BranchBread(branch), 1);
        public int Dispatches(int branch) => (branch == 0 ? book.station : book.park) +
            (Transfer.active ? (branch == 0 ? Transfer.station : Transfer.park) : 0);
        public int Shipped => book.station + book.park;
        public int BranchIncome => book.station * BranchPrice(0) + book.park * BranchPrice(1) +
            (Transfer.active ? Transfer.branchIncome : 0);
        public bool AutoShip(int branch) => (uint)branch < Branches && (book.automaticBranches & (1 << branch)) != 0;
        public bool SetAutoShip(int branch, bool enabled)
        {
            if ((uint)branch >= Branches) return false;
            if (enabled) book.automaticBranches |= 1 << branch;
            else book.automaticBranches &= ~(1 << branch);
            return true;
        }

        public bool CanShip(int branch)
        {
            if (!Continuous || (uint)branch >= Branches || Dispatches(branch) >= BranchLimit(branch) ||
                Cash > MaxCash - BranchPrice(branch)) return false;
            var id = BranchBread(branch);
            return Stock(id) > (Wanted == id ? 1 : 0);
        }

        public bool Ship(int branch)
        {
            if (!CanShip(branch)) return false;
            int price = BranchPrice(branch);
            Sell(BranchBread(branch), price);
            if (branch == 0) book.station++;
            else book.park++;
            if (settlingOffline)
            {
                book.returnSlip.shipped++;
                book.returnSlip.branchRevenue += price;
            }
            return true;
        }

        // An opt-in delivery rides along with one completed counter sale. A branch
        // has no clock, wallet, or second offline settlement of its own.
        void DispatchSurplus()
        {
            if (!Automatic || (settlingOffline && ReturnSlip.mode == ShopAbsence.ManualWork)) return;
            for (int i = 0; i < Branches; i++)
            {
                var id = BranchBread(i);
                if (!AutoShip(i) || Goal(id) == 0 || Stock(id) <= (Request(Completed) == id ? 1 : 0)) continue;
                if (Ship(i)) break;
            }
        }

        bool ValidExpansion()
        {
            if ((uint)FloorLevel > 2 || (uint)Staff > FloorLevel || (uint)Branches > Staff ||
                (uint)book.automaticBranches >= 1 << Branches || book.widened && (!Expanded || FloorLevel == 0) ||
                Expanded && (FloorLevel == 0 || Purchases < 100) || !Continuous && FloorLevel > 0 ||
                (uint)ClerkSales > Served || (uint)AssistantBatches > Guests + Capacity + 8 ||
                Staff == 0 && (ClerkSales != 0 || AssistantBatches != 0)) return false;
            for (int i = 0; i < 2; i++)
            {
                int n = i == 0 ? book.station : book.park;
                if ((uint)n > BranchLimit(i) || Dispatches(i) > BranchLimit(i) || i >= Branches && Dispatches(i) != 0 ||
                    n > Sold(BranchBread(i))) return false;
            }
            return ValidTeam();
        }
    }
}
