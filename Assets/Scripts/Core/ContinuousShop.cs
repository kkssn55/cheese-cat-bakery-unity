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
        // Seconds left once a loaf is in the case but over their budget: enough to read the note
        // and tap. Nobody blocks the till for half a minute over a price.
        public const int PriceWait = 14000;
        public bool Continuous => book.continuous;
        public bool Automatic => book.automatic;
        public bool CanManage => Continuous || Hours == ShopHours.Preparing;
        public bool HasSettlement => book.hasSettlement;
        public int YesterdaySales => book.yesterdaySales;
        public int YesterdayMaterials => book.yesterdayMaterials;
        public int YesterdayAdjustment => book.yesterdayAdjustment;
        // Imported ledgers store the components separately. Add them as
        // wide values so a high cost cannot wrap around into a surplus.
        public long YesterdayExpenses => (long)YesterdayMaterials + YesterdayWages;
        public long YesterdayProfit => YesterdaySales - YesterdayExpenses + YesterdayAdjustment;
        public int YesterdayPurchases => book.yesterdayPurchases;

        // Daybreak stock includes paid work on the bench, in the ovens and
        // in transit. A sale during the new day must not rewrite that count.
        public int OpeningLoaves => Continuous && HasSettlement ? Sum(book.carried) : 0;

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

        // What the guest at the till would pay today for a loaf tagged above their budget.
        // Only ask for a tap when the cashier has no authority to close the sale.
        public int Deal => Continuous && Customer == BuyerStep.Waiting && Stock(Wanted) > 0 &&
            !WillPay(Wanted, Limit) ? Limit : 0;

        // One sale at the guest's price. The tag, and every later guest, keep the owner's price.
        public bool Haggle() => CanTakePayment(Deal) && AtRegister(Wanted, Deal);

        // Move the clock on once, instead of keeping a second deadline in the book. An absence keeps
        // the full wait, because nobody is there to answer.
        bool ShortenWait()
        {
            const int late = Visit + Patience - PriceWait;
            if (settlingOffline || VisitTime >= late || Deal == 0) return false;
            book.visitTime = late;
            return true;
        }

        // The guests in line behind the one at the till, tomorrow's first ones after today's last.
        // 1 is next. While the last guest walks out, the next one already heads the line.
        public Bread Upcoming(int ahead)
        {
            if (!Continuous || ahead < 1) return Bread.None;
            int i = Completed + ahead - (Customer == BuyerStep.Leaving ? 1 : 0);
            return i < Guests ? Request(i) : NextDay(i - Guests);
        }

        // A loaf for that guest is already in the case, after everyone in front of them took theirs.
        public bool InCase(int ahead)
        {
            var id = Upcoming(ahead);
            if (id == Bread.None) return false;
            int left = Stock(id) - (Wanted == id ? 1 : 0);
            for (int i = 1; i < ahead; i++) if (Upcoming(i) == id) left--;
            return left > 0;
        }

        Bread NextDay(int index) => index == 0 ?
            (Completed==Guests && WindowPick!=Bread.None ? WindowPick : book.featured) :
            MenuSelection==0 ? MenuFor(Math.Min(MaxDay, Day + 1), index) :
            BoardOrder(MenuSelection,Math.Min(MaxDay,Day+1),index);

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
            CloseDining();
            CloseShift();
            book.day = Math.Min(MaxDay, Day + 1);
            book.opening = Cash;
            book.missionGold = book.visitGold = 0;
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
            if (ticket != Bread.None && WillPay(ticket, Limit) && Reserved(ticket) == 0)
            {
                var first = BatchFor(ticket, space);
                if (first.Count > 0) return first;
            }
            for (int i = 0; i < Branches; i++)
            {
                var order = Contract(i);
                var id = order.Bread;
                int left = order.Pieces - Dispatches(i);
                if (!AutoShip(i) || left <= 0 || Reserved(id) > 0) continue;
                var plan = BatchFor(id, Math.Min(space, left));
                if (plan.Count > 0) return plan;
            }
            return default;
        }

        public RefillPlan Refill() => Refill(false);

        // For the first paid batch the owner sees a quote before opting in.
        // Looking at a quote must never enable dispatch or spend any supplies.
        internal RefillPlan FirstBatchQuote() => PlanRefill(false);

        RefillPlan Refill(bool second) => Automatic ? PlanRefill(second) :
            new RefillPlan(Bread.None, 0, BakeProblem.Busy);

        RefillPlan PlanRefill(bool second)
        {
            if (!Continuous || Step != (second ? BakeStep.InOven : BakeStep.Empty) || InBowl != 0 || Trial != null || PreviousBatches != 0)
                return new RefillPlan(Bread.None, 0, BakeProblem.Busy);
            int space = Space;
            var outlet = second ? default : OutletBatch(space);
            if (outlet.Count > 0) return outlet;
            for (int i = Completed; i < Guests; i++)
            {
                if (i==Completed && WindowPick!=Bread.None) continue;
                var id = Request(i);
                if (second && id == book.batch || !WillPay(id, Budget(i))) continue;
                var plan = BatchFor(id, space);
                if (plan.Count > 0) return plan;
            }
            RefillPlan blocked = default;
            for (int i = 0; i < ShopMenu.All.Count; i++)
            {
                var id = ShopMenu.All[i].Id;
                if (second && id == book.batch || MenuSelection!=0 && !Listed(id) && !ForOutlet(id)) continue;
                var plan = BatchFor(id, space);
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
