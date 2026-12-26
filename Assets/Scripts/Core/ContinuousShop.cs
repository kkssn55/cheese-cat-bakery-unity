using System;

namespace CheeseCat
{
    // The HUD and the cook consult the same decision. A default plan means all goals are met.
    public readonly struct RefillPlan
    {
        public readonly Bread Id;
        public readonly int Count;
        public readonly BakeProblem Problem;

        internal RefillPlan(Bread id, int count, BakeProblem problem = BakeProblem.None)
        {
            Id = id;
            Count = count;
            Problem = problem;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public const int Patience = 30000;
        public bool Continuous => book.continuous;
        public bool Automatic => book.automatic;
        public bool CanManage => Continuous || Hours == ShopHours.Preparing;
        public bool HasSettlement => book.hasSettlement;
        public int YesterdaySales => book.yesterdaySales;
        public int YesterdayProfit => YesterdaySales - book.yesterdayMaterials - YesterdayWages + book.yesterdayAdjustment;
        public int YesterdayPurchases => book.yesterdayPurchases;

        public void StartService()
        {
            // Lock the goal when it is issued. An upgrade must not move the finish
            // line on a card the player has seen, even after reloading the shop.
            if (book.missionLevel == MissionLevel.Unset)
                book.missionLevel = book.missionProgress == 0 ? NextLevel : MissionLevel.Standard;
            if (Continuous) return;
            book.targets = ShopBook.Row();
            book.targets[(int)Bread.Cheese] = 3;
            book.targets[(int)Bread.Croissant] = 2;
            book.carried = ShopBook.Row();
            book.continuous = true;
            book.hours = ShopHours.Open;
            if (Completed == Guests && VisitTime == 0) RollDay();
        }

        void KeepTicket()
        {
            if (Continuous && Customer != BuyerStep.Entering) book.ticket = Wanted;
        }

        void RollDay()
        {
            book.hasSettlement = true;
            book.yesterdaySales = Sales;
            book.yesterdayMaterials = Materials;
            book.yesterdayPurchases = Purchases;
            book.yesterdayAdjustment = Transfer.active ? Transfer.adjustment : 0;
            book.regulars = NextRegulars;
            CloseShift();
            book.day = Math.Min(MaxDay, Day + 1);
            book.opening = Cash;
            book.missionGold = 0;
            book.materials = book.sales = book.purchases = 0;
            book.completed = book.missed = book.substituted = book.priceLosses = 0;
            book.lastSale = Bread.None;
            book.lastPrice = 0;
            book.assisted = false;
            for (int i = 1; i < book.stock.Length; i++)
            {
                book.sold[i] = book.takings[i] = 0;
                book.made[i] = book.stock[i];
                if (Continuous) book.carried[i] = Reserved((Bread)i);
            }
        }

        bool ValidPolicy()
        {
            if (!Continuous)
                return !Automatic && book.ticket == Bread.None &&
                    (book.carried == null || book.carried.Length == 0) &&
                    (book.targets == null || book.targets.Length == 0);
            if (HasSettlement && Day == 1 || YesterdaySales < 0 || book.yesterdayMaterials < 0 || YesterdayPurchases < 0 ||
                book.yesterdayAdjustment < -1000000 || book.yesterdayAdjustment > 1000000 ||
                Hours != ShopHours.Open || book.targets?.Length != ShopMenu.Slots || book.carried?.Length != ShopMenu.Slots ||
                book.targets[0] != 0 || book.carried[0] != 0 || Completed == Guests && VisitTime == 0 ||
                book.ticket != Bread.None && (!Known(book.ticket) || VisitTime < Arrival || Completed >= Guests))
                return false;
            for (int i = 1; i < ShopMenu.Slots; i++)
                if ((uint)book.targets[i] > Capacity || (uint)book.carried[i] > Capacity ||
                    (book.targets[i] + book.carried[i] > 0 && !Known((Bread)i))) return false;
            return Sum(book.carried) <= Capacity && (Day > 1 || Transfer.active || Sum(book.carried) == 0);
        }

        public int Goal(Bread id) => Continuous && Known(id) ? book.targets[(int)id] : 0;

        public bool SetGoal(Bread id, int n)
        {
            if (!Continuous || !Known(id) || (uint)n > Capacity) return false;
            book.targets[(int)id] = n;
            return true;
        }

        internal void SetAutomatic(bool on) => book.automatic = Continuous && on;

        RefillPlan BatchFor(Bread id, int space)
        {
            int need = Goal(id) - Reserved(id);
            if (need <= 0) return default;
            if (space <= 0) return new RefillPlan(Bread.None, 0, BakeProblem.Full);
            int affordable = Affordable(ShopMenu.Get(id));
            if (affordable == 0) return new RefillPlan(Bread.None, 0, BakeProblem.Funds);
            return new RefillPlan(id, Math.Min(Math.Min(need, BatchLimit), Math.Min(space, affordable)));
        }

        // Cover the guest at the till before an opted-in outlet. Waiting for every
        // future order's target to fill first can starve a loaf-only dispatch forever.
        RefillPlan OutletBatch(int space)
        {
            if (Branches == 0 || book.automaticBranches == 0 || space <= 0) return default;
            var ticket = Wanted;
            if (ticket != Bread.None && (Cashier >= 0 || Price(ticket) <= Limit) && Reserved(ticket) == 0)
            {
                var first = BatchFor(ticket, space);
                if (first.Count > 0) return first;
            }
            for (int i = 0; i < Branches; i++)
            {
                var id = BranchBread(i);
                int left = BranchLimit(i) - Dispatches(i);
                if (!AutoShip(i) || left <= 0 || Reserved(id) > 0) continue;
                var plan = BatchFor(id, Math.Min(space, left));
                if (plan.Count > 0) return plan;
            }
            return default;
        }

        public RefillPlan Refill()
        {
            if (!Automatic || Step != BakeStep.Empty || InBowl != 0 || Trial != null || PreviousBatches != 0)
                return new RefillPlan(Bread.None, 0, BakeProblem.Busy);
            int space = Space;
            var outlet = OutletBatch(space);
            if (outlet.Count > 0) return outlet;
            for (int i = Completed; i < Guests; i++)
            {
                var id = Request(i);
                if (Cashier < 0 && Price(id) > Budget(i)) continue;
                var plan = BatchFor(id, space);
                if (plan.Count > 0) return plan;
            }
            RefillPlan blocked = default;
            for (int i = 0; i < ShopMenu.All.Count; i++)
            {
                var plan = BatchFor(ShopMenu.All[i].Id, space);
                if (plan.Count > 0) return plan;
                if (plan.Problem != BakeProblem.None) blocked = plan;
            }
            return blocked;
        }

        // Recheck at the board. Never leave a partial automatic mix in the player's bowl.
        internal bool PrepareRefill()
        {
            var plan = Refill();
            if (plan.Count == 0) return false;
            StartBatch(ShopMenu.Get(plan.Id), plan.Count, false);
            return true;
        }
    }
}
