namespace CheeseCat
{
    // A preview never changes the bowl, the pinned recipe or the cook's walk. The same
    // ingredients can fit several known breads. Each persisted bread id has one bit.
    public readonly struct RecipeChoices
    {
        readonly int mask;
        public readonly Bread First;
        public readonly int Count;
        public bool Multiple => Count > 1;
        public bool Includes(Bread id) => (uint)id < ShopMenu.Slots && (mask & (1 << (int)id)) != 0;

        internal RecipeChoices(Bread first, int mask, int count)
        {
            First = first;
            this.mask = mask;
            Count = count;
        }
    }

    // Price for one specific action. A disabled card keeps its reason,
    // never the sale price of a loaf the player cannot bake.
    public readonly struct TrayQuote
    {
        public readonly Bread Id;
        public readonly int Count, Cost, MissingGold, Seconds;
        public readonly BakeProblem Problem;
        public readonly bool Sample;

        internal TrayQuote(BakeryBusiness store, Recipe recipe, int count, BakeProblem problem)
        {
            Id=recipe.Id;
            Count=count;
            Sample=store.Sample && recipe.Id==Bread.Cheese && count==1;
            Cost=Sample ? 0 : store.BatchCost(recipe,count);
            MissingGold=System.Math.Max(0,Cost-store.Cash);
            Seconds=store.Seconds(recipe);
            Problem=problem;
        }

        public bool Matches(TrayQuote other) => Id==other.Id && Count==other.Count &&
            Cost==other.Cost && MissingGold==other.MissingGold && Seconds==other.Seconds &&
            Problem==other.Problem && Sample==other.Sample;
    }

    // Status for one visitor. A paid job (including a runner or auxiliary
    // oven) covers a ticket once. A manual reservation is not paid stock.
    public enum TicketPrep { None, Missing, Shelf, Reserved, Picking, Bowl, Kneading, Dough, Baking, Ready, Tray, Delivery }

    public sealed partial class ShopRun
    {
        public TicketPrep Ticket
        {
            get
            {
                var id=Store.Wanted;
                if (id==Bread.None) return TicketPrep.None;
                if (Store.Stock(id)>0) return TicketPrep.Shelf;
                if (Store.Delivery.Pieces(id)>0) return TicketPrep.Delivery;
                if (Store.Batch?.Id==id)
                {
                    switch (Store.Step)
                    {
                        case BakeStep.Kneading: return TicketPrep.Kneading;
                        case BakeStep.Dough: return TicketPrep.Dough;
                        case BakeStep.InOven: return TicketPrep.Baking;
                        case BakeStep.Ready: return TicketPrep.Ready;
                        case BakeStep.OnTray: return TicketPrep.Tray;
                    }
                }
                if (Store.Reserved(id)>0) return TicketPrep.Baking;
                if (NextRecipe==id) return TicketPrep.Reserved;
                // Until the board is reached, the automatic trip has no bill.
                // Re-read the policy, since players can edit it on the way.
                if (autoStop && Current==WorkPlace.Board && Store.Refill().Id==id)
                    return TicketPrep.Picking;
                // A subset, an oversized mix, or a discovery must still offer
                // the normal recipe picker. Never change a hand-edited amount.
                var pinned=Store.Pinned;
                if (Store.Trial!=null || pinned?.Id!=id || !pinned.Ingredients.Matches(Plan))
                    return TicketPrep.Missing;
                return Mixing ? TicketPrep.Picking : TicketPrep.Bowl;
            }
        }

        // Reviewing an alternative never starts work. A mill order needs
        // its own labelled confirmation. As with the counter's mill button,
        // take no money until an eligible loaf reaches the worktop.
        public bool TryAlternative(BoardPrice proposal,out MenuAlternative alternative) =>
            Store.CompareReplacement(proposal,CanAskMill,out alternative);

        public bool ApplyMenuChoice(MenuAlternative shown,int refill=0)
        {
            if (!TryAlternative(shown.Original,out var live) || !live.Equals(shown)) return false;
            if (live.Mill)
            {
                // AskMill can fail if a hand-picked batch is in progress.
                // The remaining edit is a single validated, known listing
                // with no target changes, independent of the cook's route.
                if (refill!=0 || !AskMill(live.Original.Day,live.Original.Guest)) return false;
            }
            return Store.PostMenu(live.Replacement.Selection,refill);
        }

        // The mill already pays for one cheese loaf if the last coin
        // is spent. A size chosen before a purchase can no longer be paid
        // for. The size alone must not block the free loaf, but keep
        // protecting a paused automatic route and every nonempty bowl.
        public bool CanAskMill => Store.Continuous && CanChangeOrder && (!HoldingBowl || !Store.Automatic) &&
            Store.InBowl==0 && Store.Trial==null && NextRecipe==Bread.None &&
            Store.Sample && Store.FirstBatchQuote().Count==0;

        public bool AskMill(int day,int guest)
        {
            if (day!=Store.Day || guest!=Store.Completed || !CanAskMill) return false;
            if (!Prepare(Bread.Cheese) || !Queue(WorkPlace.Board)) return false;
            // A reward or policy edit while collecting flour must never
            // turn a free loaf into a charge. Only the walk is transient.
            millOrder=true;
            return true;
        }

        // Only offer a persistent refill when an actual guest would buy
        // this loaf. Never take an unpaid mix or an already promised tray
        // from the owner. A separate choice to bake by hand remains valid.
        public bool CanRefillTicket => Store.Automatic && Store.Customer==BuyerStep.Waiting &&
            Ticket==TicketPrep.Missing && !ManualRoute && !HoldingBowl && !Mixing &&
            NextRecipe==Bread.None && Store.InBowl==0 && Store.Trial==null &&
            Store.InspectCounter().Action==Suggestion.Goal;

        public bool SetTicketGoal(int day,int completed,Bread id,int count) =>
            count>0 && Store.Day==day && Store.Completed==completed && Store.Wanted==id &&
            CanRefillTicket && Store.SetGoal(id,count);

        // The response on a customer card forwards at most one station
        // command. Don't take over a manual route or a second oven.
        public WorkPlace TicketStop
        {
            get
            {
                if (Pending>0 || !CanRoute) return WorkPlace.Floor;
                switch (Ticket)
                {
                    case TicketPrep.Bowl when Store.Step==BakeStep.Empty && Store.PreviousBatches==0:
                        return WorkPlace.Board;
                    case TicketPrep.Dough:
                    case TicketPrep.Ready: return WorkPlace.Oven;
                    case TicketPrep.Tray: return WorkPlace.Display;
                    default: return WorkPlace.Floor;
                }
            }
        }

        // A manual recipe can take over an unpaid automatic trip to the board.
        // It must never steal a paid batch's route, or replace a queued knead.
        bool CanPickUp => Commission==Bread.None && CanRoute && Store.CanMix &&
            (autoStop ? Current == WorkPlace.Board :
                !pending.Contains(WorkPlace.Board) && !pending.Contains(WorkPlace.Oven) &&
                !pending.Contains(WorkPlace.Display));

        // A paid tray can occupy Cheese's paws. One replaceable, unpaid reservation
        // waits for the bowl. Like the walk itself it is local to the active visit.
        public Bread NextRecipe { get; private set; }
        public bool CanReserve => Commission==Bread.None && !CanPickUp && CanRoute && Store.Serving && Store.Batch != null &&
            Store.InBowl == 0 && !Mixing;
        public bool CanPrepare => CanPickUp || CanReserve;
        public void CancelReservation()
        {
            if (NextRecipe != Bread.None) HoldingBowl = false;
            NextRecipe = Bread.None;
        }

        // A board tap uses the bowl's portions. A new recipe starts
        // from demand. Reopening a hand-sized refill keeps its count.
        int PreparationCount(Bread request,Bread choice)
        {
            if (request==Bread.None || (HoldingBowl && Store.Automatic &&
                choice==request && choice==Store.Pinned.Id && Store.Trial==null)) return Store.Portions;
            return Store.SuggestedPortions(choice);
        }

        // Use the same rule for the two places that offer a choice.
        // Only a primary card can represent a customer quote or a one-loaf swap.
        public TrayQuote PreviewTray(Bread request,Bread choice,OpeningQuote offer=default)
        {
            if (!Store.Known(choice)) return default;
            var recipe=ShopMenu.Get(choice);
            int count=request==choice && offer.Id==choice ?
                System.Math.Max(1,offer.Count) : PreparationCount(request,choice);
            return new TrayQuote(Store,recipe,count,CheckBatch(recipe,count));
        }

        BakeProblem CheckBatch(Recipe recipe,int pieces)
        {
            if (recipe == null || !Store.Known(recipe.Id)) return BakeProblem.Locked;
            if (pieces > Store.Space) return BakeProblem.Full;
            if (Store.BatchCost(recipe,pieces) > Store.Cash &&
                !(Store.Sample && recipe.Id == Bread.Cheese && pieces == 1)) return BakeProblem.Funds;
            return BakeProblem.None;
        }

        // A manually sized batch is offered only for an idle empty bowl.
        // Checkout, the free mill loaf and deliberate recipe trials keep
        // their own controls. Recheck funds and shelf space on release.
        bool CanGather => Store.Continuous && CanChangeOrder && CanPickUp &&
            Store.Step==BakeStep.Empty && Store.PreviousBatches==0 && Store.InBowl==0 &&
            Store.Trial==null && NextRecipe==Bread.None && !Store.Sample &&
            !Store.CanServe && Store.Deal==0;

        // A hand-sized tray pauses the next refill, never the paid loaf.
        // Keep BatchOffer empty in automatic mode. The owner must ask
        // for these pickups, even when the guide would suggest more.
        public OpeningQuote HeldPickup
        {
            get
            {
                if (!HoldingBowl || !Store.Automatic || !CanChangeOrder || !CanPickUp ||
                    Store.Step!=BakeStep.Empty && Store.Step!=BakeStep.InOven ||
                    Store.PreviousBatches!=0 || Store.InBowl!=0 || Store.Trial!=null ||
                    NextRecipe!=Bread.None || Store.Sample || Store.CanServe || Store.Deal!=0 ||
                    CheckBatch(Store.Pinned,Store.Portions)!=BakeProblem.None) return default;
                return new OpeningQuote(Store,new RefillPlan(Store.Pinned.Id,Store.Portions),true);
            }
        }

        public bool PickHeld(OpeningQuote shown) =>
            shown.Count>0 && shown.Matches(HeldPickup) && Prepare(shown.Id,shown.Id,shown.Count);

        public bool ReleaseBowl()
        {
            if (!HoldingBowl || !Store.Automatic || Mixing || Store.InBowl!=0 ||
                NextRecipe!=Bread.None || Commission!=Bread.None) return false;
            HoldingBowl=false;
            return true;
        }

        // Name a single correction only when removing that scoop gives a
        // complete, known recipe. Never identify an undiscovered ingredient
        // ratio or silently choose between two equally valid corrections.
        public bool TryBowlFix(out Ingredient extra,out Bread result)
        {
            extra=default;
            result=Bread.None;
            if (Store.Trial!=null || Guide!=null) return false;
            var plan=Plan;
            for (int i=0;i<3;i++)
            {
                var item=(Ingredient)i;
                var reduced=plan;
                if (!reduced.Change(item,-1)) continue;
                var recipe=Store.Match(reduced);
                if (recipe==null || !Store.Known(recipe.Id)) continue;
                if (result!=Bread.None)
                {
                    extra=default;
                    result=Bread.None;
                    return false;
                }
                extra=item;
                result=recipe.Id;
            }
            return result!=Bread.None;
        }

        // None asks about the actual board tap. An explicit request includes the missing
        // pickups for that recipe once, not another full recipe on top of the bowl.
        public RecipeChoices Choices(Bread request = Bread.None)
        {
            if (!CanPickUp && (request == Bread.None || !CanReserve)) return default;
            var available = Plan;
            if (request != Bread.None)
            {
                var recipe = ShopMenu.Get(request);
                if (CheckBatch(recipe,1) != BakeProblem.None) return default;
                var need = recipe.Ingredients;
                if (Fits(available, need)) return new RecipeChoices(request, 1 << (int)request, 1);
                available.flour = System.Math.Max(available.flour, need.flour);
                available.milk = System.Math.Max(available.milk, need.milk);
                available.egg = System.Math.Max(available.egg, need.egg);
            }
            else
            {
                // Keep clue experiments and exact discoveries intact.
                // A croissant prepared on purpose does not ask about cheese bread again.
                if (Store.Trial != null || Fits(available, Store.Target.Ingredients)) return default;
                var exact = Store.Match(available);
                if (exact != null && exact.Hidden && !Store.Known(exact.Id)) return default;
            }

            int mask = 0, count = 0;
            Bread first = Bread.None;
            for (int i = 0; i < ShopMenu.All.Count; i++)
            {
                var r = ShopMenu.All[i];
                if (!Fits(r.Ingredients, available) ||
                    CheckBatch(r,request == Bread.None ? Store.Portions : 1) != BakeProblem.None) continue;
                if (first == Bread.None || r.Id == request) first = r.Id;
                mask |= 1 << (int)r.Id;
                count++;
            }
            return new RecipeChoices(first, mask, count);
        }

        // Confirm against the live bowl. Only unpaid excess is put back. Reuse the
        // existing stops, including a pickup under way, and queue only the differences.
        // One bowl describes the ratio for the whole batch. Knead alone pays for it.
        public bool Prepare(Bread request, Bread choice = Bread.None) => Prepare(request,choice,0);

        // The offer has already sized the tray against the live bowl.
        // Do not replace it with a second, independent recommendation.
        bool Prepare(Bread request,Bread choice,int quotedCount)
        {
            Notice = null;
            if (request != Bread.None)
            {
                var problem = CheckBatch(ShopMenu.Get(request),1);
                if (problem != BakeProblem.None) return Deny(Explain(problem));
            }
            var options = Choices(request);
            if (choice == Bread.None && !options.Multiple) choice = options.First;
            if (!options.Includes(choice)) return Deny(options.Multiple ? "만들 빵을 골라 주세요" : "지금은 담을 수 없어요");
            var recipe = ShopMenu.Get(choice);
            bool board = request == Bread.None;
            if (board && (Store.Step != BakeStep.Empty || Store.PreviousBatches != 0))
                return Deny(Explain(BakeProblem.Busy));
            int count=quotedCount>0 ? quotedCount : PreparationCount(request,choice);
            var check=CheckBatch(recipe,count);
            if (check!=BakeProblem.None) return Deny(Explain(check));
            if (count>Store.BatchLimit || !Store.Mark(choice) || !board && !Store.SetPortions(count)) return false;
            if (CanReserve)
            {
                NextRecipe = choice;
                return true;
            }
            CancelReservation();
            if (autoStop) StopRoute();
            for (int i = 0; i < 3; i++)
            {
                var item = (Ingredient)i;
                int excess = Measure(Plan, item) - Measure(recipe.Ingredients, item);
                for (int n = 0; n < excess; n++) PutBack(item);
            }
            // Even the largest recipe fits MaxStops, leaving room for the board and oven.
            for (var bin = WorkPlace.Flour; bin <= WorkPlace.Egg; bin++)
                if (Missing(bin) > 0 && !MeasureBin(bin)) return false;
            Suggest();
            return !board || Queue(WorkPlace.Board);
        }

        void StartReservedRecipe()
        {
            if (NextRecipe == Bread.None || !CanPickUp) return;
            var id = NextRecipe;
            CancelReservation();
            // Recheck cash and space after the previous trip. A failed request
            // is consumed once, not retried every frame by automatic dispatch.
            int pieces = Store.Portions;
            if (Prepare(id) && CheckBatch(Store.Pinned,pieces) == BakeProblem.None)
                Store.SetPortions(pieces);
        }
    }
}
