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
        public Duty HiringRole => Staff == 0 || Role(0) == Duty.Serving ? Duty.Register : Duty.Serving;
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
                var role = HiringRole;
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
        public int BranchIncome => book.station * Contract(0).Price + book.park * Contract(1).Price +
            (Transfer.active ? Transfer.branchIncome : 0);
        public bool AutoShip(int branch) => (uint)branch < Branches && (book.automaticBranches & (1 << branch)) != 0;
        public bool SetAutoShip(int branch, bool enabled)
        {
            if ((uint)branch >= Branches) return false;
            if (enabled) book.automaticBranches |= 1 << branch;
            else book.automaticBranches &= ~(1 << branch);
            return true;
        }

        // A next hire may require a floor even if we can already open
        // a branch. Quotes depend on the requested tier, never the wallet.
        public FitOut? ExpansionStep(FitOut target)
        {
            if (target < FitOut.Floor || target > FitOut.Branch || Level(target) == 2) return null;
            if (RoomFor(target)) return target;
            return target == FitOut.Branch && RoomFor(FitOut.Staff) ? FitOut.Staff : FitOut.Floor;
        }

        public FitOut? NextOutletStep => ExpansionStep(FitOut.Branch);

        public bool CanShip(int branch) => AvailableToShip(branch, Orders(branch).current) > 0;

        public bool Ship(int branch)
        {
            if (!CanShip(branch)) return false;
            var offer = Contract(branch);
            int price = offer.Price;
            Sell(offer.Bread, price);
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
        // This is a live receipt, not a second credit. A manual shipment
        // during the exit cannot replace it. Restores use the saved totals.
        int checkoutBranch = -1;
        public int CheckoutBranch => Customer == BuyerStep.Leaving && LastSale != Bread.None ? checkoutBranch : -1;

        void DispatchSurplus()
        {
            checkoutBranch = -1;
            if (!Automatic || (settlingOffline && ReturnSlip.mode == ShopAbsence.ManualWork)) return;
            // When two outlets share a tray, give the next spare piece to
            // the less supplied shop. Alternate the first tray each day so a
            // single surplus piece per day need not always go to the station.
            bool parkFirst = Branches == 2 && Contract(0).Bread == Contract(1).Bread &&
                (Dispatches(1) < Dispatches(0) || Dispatches(1) == Dispatches(0) && Day % 2 == 1);
            for (int n = 0; n < Branches; n++)
            {
                int i = parkFirst ? 1 - n : n;
                var id = Contract(i).Bread;
                if (!AutoShip(i) || Goal(id) == 0) continue;
                if (!Ship(i)) continue;
                if (!settlingOffline) checkoutBranch = i;
                break;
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
                if (!ValidOrder(i)) return false;
                var order = Contract(i);
                if ((uint)n > order.Pieces || Dispatches(i) > order.Pieces || i >= Branches && Dispatches(i) != 0 ||
                    OutletCount(order.Bread) > Sold(order.Bread)) return false;
            }
            return ValidTeam();
        }
    }
}
