using System;
using System.Collections.Generic;

namespace CheeseCat
{
    // This is a quote, not a reservation. The price is per loaf, while
    // the material bill covers one batch. Equal amounts do not make
    // starting automation and collecting ingredients interchangeable.
    public readonly struct OpeningQuote
    {
        public readonly Bread Id;
        public readonly int Count, UnitPrice, Cost;
        // A positive buyer count is an unconfirmed, demand-led suggestion.
        // Zero and ByHand means the player already sized this tray.
        public readonly int Buyers;
        public readonly bool ByHand;
        readonly int day, guest;
        readonly Mix bowl;
        public bool Suggested => Buyers>0;

        // A blocked quote has a recipe and a per-piece cost, but no
        // accepted quantity. It must never start work on its own.
        public readonly int Limit, Match, MissingGold;
        public bool Blocked => Match!=0 || MissingGold>0;
        internal OpeningQuote(BakeryBusiness store,Bread id,int limit,int match,int missingGold)
            : this(store,new RefillPlan(id,0))
        {
            Limit=limit;
            Match=match;
            MissingGold=missingGold;
        }

        internal OpeningQuote(BakeryBusiness store,RefillPlan batch,bool byHand=false,int buyers=0)
            : this()
        {
            day=store.Day;
            guest=store.Completed;
            bowl=store.Bowl;
            ByHand=byHand;
            Buyers=buyers;
            Id=batch.Id;
            Count=batch.Count;
            UnitPrice=store.Price(Id);
            Cost=store.BatchCost(ShopMenu.Get(Id),Math.Max(1,Count));
        }

        internal bool ForGuest(BakeryBusiness store) =>
            store.Customer==BuyerStep.Waiting && day==store.Day && guest==store.Completed && Id==store.Wanted;

        public bool Matches(OpeningQuote other) => bowl.Matches(other.bowl) && SameTerms(other);

        internal bool SameTerms(OpeningQuote other) => Id==other.Id && Count==other.Count &&
            day==other.day && guest==other.guest && ByHand==other.ByHand && Buyers==other.Buyers &&
            UnitPrice==other.UnitPrice && Cost==other.Cost && Limit==other.Limit &&
            Match==other.Match && MissingGold==other.MissingGold;
    }

    public readonly struct TableTray
    {
        public readonly Bread Bread;
        public readonly int Count, Affordable, Missing;
        public readonly bool Manual, Preparing;
        public bool Reduced => Count>0;
        internal TableTray(Bread bread,int count,int affordable,int missing,bool manual,bool preparing)
        {
            Bread=bread;
            Count=count;
            Affordable=affordable;
            Missing=missing;
            Manual=manual;
            Preparing=preparing;
        }
        public bool Matches(TableTray other) => Bread==other.Bread && Count==other.Count &&
            Affordable==other.Affordable && Missing==other.Missing && Manual==other.Manual && Preparing==other.Preparing;
    }

    // Taps mark real stops. Only reaching the correct counter can change ingredients or bread.
    // A floor tap replaces unstarted stops. A queued pickup is a plan, not paid stock.
    public sealed partial class ShopRun
    {
        // Four flour, three milk and three eggs may be ordered before the first step.
        // Leave room to tap the board and oven during that walk.
        const int TakeMs=270, ReachMs=360;
        const int MaxStops = 4 + 3 + 3 + 2;
        readonly Queue<WorkPlace> pending = new Queue<WorkPlace>(MaxStops);
        public readonly BakeryBusiness Store;
        public readonly ShopFloor Cook = new ShopFloor();
        public WorkPlace Reached { get; private set; }
        public WorkPlace Star { get; private set; }
        public float ReachTime { get; private set; }
        public int Pending => pending.Count;
        public bool IsWorking => ReachTime > 0 || Store.Step == BakeStep.Kneading;
        public bool CanRoute => Store.Hours != ShopHours.Closed && !Store.CanClose;
        public bool CanChangeOrder => Pending == 0 && !Cook.Active && !IsWorking;
        public WorkPlace Current => pending.Count != 0 ? pending.Peek() : WorkPlace.Floor;
        public string Notice { get; private set; }

        bool autoStop, millOrder;
        public bool ManualRoute => !autoStop && (Pending > 0 || Cook.Active);
        public bool HoldingBowl { get; private set; }

        // An explicit recipe or batch-size selection reserves the next empty bowl.
        // Paid work can still reach the oven and display. Like a tap, this is local to this run.
        public void HoldBowl()
        {
            // A manual quantity replaces the suggested first refill. Do
            // not take over a partly filled bowl, a route or mill support.
            if (Store.InBowl>0 || (!Store.Automatic && !CanGather)) return;
            if (autoStop && Current == WorkPlace.Board) Cancel();
            HoldingBowl = true;
        }

        // A quote on a blank counter is an invitation, not a queued job. A hand
        // on the ingredients or a recipe reservation always takes precedence.
        public RefillPlan OpeningBatch
        {
            get
            {
                if (!Store.Continuous || Store.Day!=1 || Store.Transfer.day!=0 || Store.Automatic ||
                    Store.Completed!=0 || Store.OnDisplay!=0 || Store.Step!=BakeStep.Empty ||
                    Store.InBowl!=0 || Store.Trial!=null || !CanChangeOrder || HoldingBowl ||
                    NextRecipe!=Bread.None || Store.PreviousBatches!=0 || Store.Goal(Store.Wanted)==0)
                    return default;
                var next=Store.FirstBatchQuote();
                return next.Id==Store.Wanted ? next : default;
            }
        }

        public OpeningQuote FirstOffer
        {
            get
            {
                var batch=OpeningBatch;
                return batch.Count>0 ? new OpeningQuote(Store,batch) : default;
            }
        }

        // Installing tables changes only today's cash. Compare that balance
        // with the actual tray bill, including pantry help and carried supplies.
        // A planned pickup remains unpaid until it reaches the board.
        bool PreparingTray => !Store.Automatic && Store.Step==BakeStep.Empty && Store.Trial==null &&
            Store.PreviousBatches==0 && Commission==Bread.None && NextRecipe==Bread.None &&
            Store.Portions>1 && Store.Portions<=Store.Space && (Store.InBowl>0 || Mixing) &&
            Plan.Matches(Store.Pinned.Ingredients);

        public TableTray FirstTrayAfterTables() => FirstTrayAfterTables(Store.Project(FitOut.Tables));

        public TableTray FirstTrayAfterTables(Investment tables)
        {
            if (!tables.Ready || tables.Item!=FitOut.Tables || !Store.CanManage || Store.Day!=1 || Store.Completed!=0 ||
                Store.Automatic || Store.OnDisplay!=0 || Store.PreviewTomorrow || Store.Step!=BakeStep.Empty ||
                Store.Transfer.day!=0 || Store.PreviousBatches!=0 || Store.Trial!=null ||
                tables.Balance!=Store.Cash-tables.Cost || Store.Owns(FitOut.Tables)) return default;
            bool preparing=PreparingTray;
            var shown=preparing ? default : BatchOffer;
            if (!preparing && (shown.Count<=1 || shown.Suggested || Store.InBowl!=0)) return default;
            var recipe=preparing ? Store.Pinned : ShopMenu.Get(shown.Id);
            int count=preparing ? Store.Portions : shown.Count;
            int cost=preparing ? Store.BatchCost(recipe,count) : shown.Cost;
            if (cost>Store.Cash || cost<=tables.Balance) return default;
            for (int n=count-1;n>0;n--)
                if (Store.BatchCost(recipe,n)<=tables.Balance)
                    return new TableTray(recipe.Id,count,n,cost-tables.Balance,shown.ByHand || preparing,preparing);
            // Preserve the single-piece warning and separate free sample path.
            return default;
        }

        // Keep the hand-sized bowl. A tap may open the quantity page but it
        // must never silently take a scoop out, buy flour, or shrink an order.
        public int TrayShortfall
        {
            get
            {
                if (Store.Automatic || Store.Portions<2 || Store.Portions>Store.Space ||
                    !(HoldingBowl && CanGather || Store.InBowl>0 && CanChangeOrder && PreparingTray &&
                        !Store.CanServe && Store.Deal==0)) return 0;
                var recipe=Store.Pinned;
                return Store.BatchCost(recipe,1)<=Store.Cash ?
                    Math.Max(0,Store.BatchCost(recipe,Store.Portions)-Store.Cash) : 0;
            }
        }

        public bool BetweenGuests => Store.Customer==BuyerStep.Leaving &&
            !Store.Automatic && !HoldingBowl && CanGather;

        public OpeningQuote BatchOffer
        {
            get
            {
                if (Store.Automatic || Commission!=Bread.None) return default;
                if (HoldingBowl)
                {
                    if (!CanGather || CheckBatch(Store.Pinned,Store.Portions)!=BakeProblem.None) return default;
                    return new OpeningQuote(Store,new RefillPlan(Store.Pinned.Id,Store.Portions),true);
                }
                // Leave the first automatic invitation alone. After a visit,
                // offer an unpaid pickup for the next guest in line.
                if (Store.Day==1 && Store.Completed==0) return FirstOffer;
                if (CanGather) return Store.CounterBatch();
                // A partly filled bowl belongs to the player. Only revisit a
                // shortage for that same pinned recipe, while the cook is free.
                if (Store.InBowl==0 || !CanChangeOrder || Store.Step!=BakeStep.Empty ||
                    Store.Trial!=null || Store.Sample || Store.PreviousBatches!=0 ||
                    NextRecipe!=Bread.None || Store.Portions!=1 || !Fits(Store.Bowl,Store.Pinned.Ingredients))
                    return default;
                var order=Store.CounterBatch();
                return order.MissingGold>0 && order.Id==Store.Pinned.Id ? order : default;
            }
        }

        // A recommendation can be inspected without replacing the marked
        // recipe. Commit only on an explicit quantity or pantry tap. Never
        // apply a stale quote to the next guest or a newly occupied bowl.
        public bool SelectPortions(OpeningQuote shown,int count)
        {
            if (Commission!=Bread.None || count<1 || count>Store.BatchLimit || !shown.Matches(BatchOffer)) return false;
            var recipe=shown.Id!=Bread.None ? ShopMenu.Get(shown.Id) : Guide;
            if (recipe==null || count>Store.Space ||
                (Store.BatchCost(recipe,count)>Store.Cash &&
                    !(Store.Sample && recipe.Id==Bread.Cheese && count==1))) return false;
            if (shown.Id!=Bread.None && !Store.Mark(shown.Id)) return false;
            if (!Store.SetPortions(count)) return false;
            HoldBowl();
            return true;
        }

        // Deliberate scoops can be used for a different recipe. Keep the
        // ratio under the finger, including when only the cheaper bake fits.
        // The bowl is editable and Knead still checks the full cost.
        public bool PickIngredient(OpeningQuote shown,WorkPlace bin,bool measured)
        {
            if (!Pantry(bin) || !shown.Matches(BatchOffer)) return false;
            if (shown.Blocked || shown.Suggested)
            {
                var r=ShopMenu.Get(shown.Id);
                if (measured && Measure(r.Ingredients,Type(bin))<=Measure(Store.Bowl,Type(bin)))
                    return Deny("다른 조합은 짧게 눌러요");
                if (!Store.Mark(shown.Id) || !Store.SetPortions(Math.Max(1,shown.Count))) return false;
            }
            return measured ? MeasureBin(bin) : Queue(bin);
        }

        // A bread card always means "prepare this tray by hand". Only
        // the separate gold key may opt into automatic operation.
        public bool PickQuotedRecipe(OpeningQuote shown) =>
            (shown.Count>0 || shown.Match>0 && shown.MissingGold==0) && shown.Matches(BatchOffer) &&
            Prepare(shown.Id,shown.Id,Math.Max(1,shown.Count));

        public bool StartFromOffer(OpeningQuote shown)
        {
            if (shown.ByHand) return PickQuotedRecipe(shown);
            if (shown.Count==0 || !shown.Matches(BatchOffer)) return false;
            Automate(true);
            return true;
        }

        public void Automate(bool enabled)
        {
            if (enabled == Store.Automatic) return;
            TakeOver();
            if (autoStop) StopRoute();
            HoldingBowl = false;
            Store.SetAutomatic(enabled);
        }

        void Dispatch()
        {
            if (!Store.Automatic || Pending != 0 || Cook.Active) return;
            WorkPlace job;
            switch (Store.Step)
            {
                case BakeStep.InOven:
                    if (!HoldingBowl && NextRecipe == Bread.None) SideStarted = Store.FillSideOven();
                    return;
                case BakeStep.OnTray: job = WorkPlace.Display; break;
                case BakeStep.Ready:
                    if (Store.RunnerCanCollect) return;
                    goto case BakeStep.Dough;
                case BakeStep.Dough: job = WorkPlace.Oven; break;
                case BakeStep.Empty:
                    if (HoldingBowl || Store.Refill().Count == 0) return;
                    job = WorkPlace.Board;
                    break;
                default: return;
            }
            pending.Enqueue(job);
            Store.Collecting = job == WorkPlace.Oven;
            autoStop = true;
        }

        public int Actions { get; private set; }
        public bool SideStarted { get; private set; }
        public ShopRun(BakeryBusiness store)
        {
            Store = store;
            Cook.Expand(store.FloorLevel);
            Store.Collecting = false;
            Suggest();
        }

        public void Checkpoint(long utc, bool allowReturn = true)
        {
            Store.Stamp(utc, !allowReturn ? ShopAbsence.None : !Store.Automatic ? ShopAbsence.Off :
                HoldingBowl || Mixing || NextRecipe != Bread.None ? ShopAbsence.ManualWork : ShopAbsence.Auto);
        }

        // Only a mix the owner has started is left for them. A stroll across the floor, or a tap on
        // the oven or the counter, asks for nothing that the kitchen would not do alone.
        bool Mixing
        {
            get
            {
                if (!autoStop)
                    foreach (var job in pending)
                        if (Pantry(job) || job == WorkPlace.Board) return true;
                return false;
            }
        }

        public bool ResumeShop(long utc)
        {
            if (!Store.Settle(utc)) return false;
            // The virtual kitchen may already have completed the trip that was on screen.
            if (autoStop || Pending > 0 && Store.ReturnSlip.mode == ShopAbsence.Auto) StopRoute();
            Suggest();
            return true;
        }

        public static Ingredient Type(WorkPlace place) => (Ingredient)((int)place - 1);
        public static int Measure(Mix needed, Ingredient type) => type == Ingredient.Flour ?
            needed.flour : type == Ingredient.Milk ? needed.milk : needed.egg;
        public static bool Pantry(WorkPlace p) => p == WorkPlace.Flour || p == WorkPlace.Milk || p == WorkPlace.Egg;

        public Mix Plan
        {
            get
            {
                Mix mix = Store.Bowl;
                foreach (var job in pending)
                    if (Pantry(job)) mix.Change(Type(job),1);
                return mix;
            }
        }

        static bool Fits(Mix held,Mix goal) => held.flour<=goal.flour &&
            held.milk<=goal.milk && held.egg<=goal.egg;

        // Respect the owner's chosen recipe (a croissant can begin like a cheese roll).
        // After a detour only guide to a compatible, known recipe. Do not expose a
        // secret from one ingredient, or price an impossible mixture as a cheese roll.
        public Recipe Guide
        {
            get
            {
                var held=Plan;
                var target=Store.Target;
                if (Fits(held,target.Ingredients)) return target;
                if (Store.Trial!=null) return null;
                var match=Store.Match(held);
                if (match!=null) return match;
                for(int i=0; i<Recipe.All.Count; i++)
                {
                    var r=Recipe.All[i];
                    if (Store.Known(r.Id) && Fits(held,r.Ingredients)) return r;
                }
                return null;
            }
        }

        public WorkPlace Suggest()
        {
            Star = WorkPlace.Floor;
            if (!CanRoute || Store.Step==BakeStep.Kneading || Store.OnDisplay==Store.Capacity) return Star;
            var b = Store;
            if (b.Step == BakeStep.OnTray) return Star = WorkPlace.Display;
            if (b.Step == BakeStep.Dough || b.Step == BakeStep.Ready) return Star = WorkPlace.Oven;
            if (b.Automatic && !HoldingBowl && !ManualRoute && b.InBowl==0 && b.Trial==null) return Star;
            if (!b.Serving || b.Space <= 0 || b.PreviousBatches > 0 ||
                !HoldingBowl && b.InBowl==0 && Pending==0 && b.Trial==null && b.NextBake()==null) return Star;
            var goal=Guide;
            if (goal==null) return Star;
            var chosen=Plan;
            Mix recipe=goal.Ingredients;
            if (recipe.Matches(chosen))
                return Star = b.Step == BakeStep.Empty ? WorkPlace.Board : WorkPlace.Floor;
            if (chosen.flour < recipe.flour) return Star = WorkPlace.Flour;
            if (chosen.milk < recipe.milk) return Star = WorkPlace.Milk;
            if (chosen.egg < recipe.egg) return Star = WorkPlace.Egg;
            return Star;
        }

        // Return a planned pickup first, or an unpaid ingredient already in the bowl.
        // An edit invalidates any kneading instruction for that mixture. A baking
        // tray and the hops needed to take it to the counter are independent.
        public bool PutBack(Ingredient type)
        {
            if ((uint)type > 2 || Measure(Plan,type)==0) return false;
            int skip=-1, i=0;
            foreach (var job in pending)
            {
                if (Pantry(job) && Type(job)==type) skip=i;
                i++;
            }
            if (skip<0 && !Store.ReturnOne(type)) return false;
            bool mixing=pending.Contains(WorkPlace.Board);
            if (mixing)
            {
                millOrder=false;
                Commission=Bread.None;
            }
            var prior=Current;
            int size=Pending;
            for (i=0;i<size;i++)
            {
                var job=pending.Dequeue();
                if (i!=skip && (!mixing || Pantry(job))) pending.Enqueue(job);
            }
            Store.Collecting = pending.Contains(WorkPlace.Oven);
            if (Current!=prior)
            {
                Cook.Stop();
                waiting=false;
            }
            Suggest();
            return true;
        }

        void StopRoute()
        {
            Commission=Bread.None;
            Store.Collecting = false;
            millOrder = autoStop = false;
            pending.Clear();
            waiting = false;
            Cook.Stop();
        }
        public void Cancel()
        {
            CancelReservation();
            HoldingBowl = false;
            StopRoute();
            Suggest();
        }
        public void Walk(float x, float z)
        {
            if (!CanRoute || IsWorking) return;
            CancelReservation();
            HoldingBowl = false;
            Commission=Bread.None;
            Store.Collecting = millOrder = autoStop = waiting = false;
            pending.Clear();
            Cook.Expand(Store.FloorLevel);
            Cook.Walk(x,z);
        }

        // Only the ingredient under the finger, up to the visible recipe.
        // A selected clue lists its ingredients. Never infer the ratios of unselected secrets.
        public int Missing(WorkPlace bin)
        {
            if (!Pantry(bin) || !Store.CanMix) return 0;
            var recipe = Guide;
            if (recipe==null || (recipe!=Store.Trial && !Store.Known(recipe.Id))) return 0;
            var ingredient = Type(bin);
            return Math.Max(0, Measure(recipe.Ingredients,ingredient) - Measure(Plan,ingredient));
        }

        public bool MeasureBin(WorkPlace bin)
        {
            if (!Pantry(bin) || !CanRoute) return false;
            if (!Store.CanMix) return Queue(bin); // Reuse the current oven or tray prompt.
            int amount = Missing(bin);
            if (amount==0) return Deny("다른 조합은 짧게 눌러요");
            if (Pending+amount>MaxStops) return Deny("가는 길에 다시 담아요");
            for (int i=0; i<amount; i++)
                if (!Queue(bin)) return false;
            return true;
        }

        public bool Queue(WorkPlace job)
        {
            Notice = null;
            if (Commission!=Bread.None)
            {
                // A tap only takes over a step that can actually start. A
                // premature oven or shelf tap must leave the unpaid route
                // and its check at the board intact.
                bool oven=job==WorkPlace.Oven && (Store.Step==BakeStep.Dough ||
                    Store.Step==BakeStep.Kneading || Store.Step==BakeStep.InOven || Store.Step==BakeStep.Ready);
                bool display=job==WorkPlace.Display && Store.Step==BakeStep.OnTray;
                if (!CanRoute || !oven && !display)
                    return Deny(job==WorkPlace.Display ? "빵을 꺼낸 뒤 진열해요" :
                        job==WorkPlace.Oven ? "먼저 반죽을 만들어요" : "치즈가 한 개를 준비 중이에요");
                TakeOver();
            }
            // A scoop cannot interrupt a paid trip to the oven or the shelf.
            // Check the bowl before touching either route, including on a hold.
            if (Pantry(job) && !Store.CanMix)
                return Deny(Store.Step==BakeStep.Kneading ? "반죽하는 중이에요" :
                    Store.Step==BakeStep.Dough ? "반죽을 화덕에 넣어요" : "먼저 빵을 진열해요");
            if (autoStop)
            {
                if (job == Current)
                {
                    // Only the automatic board trip supplies its own ingredients.
                    if (job != WorkPlace.Board) autoStop = false;
                    return true;
                }
                // A manual request to display the ready bread needs the same pickup.
                if (job == WorkPlace.Display && Current == WorkPlace.Oven && Store.Step == BakeStep.Ready)
                    autoStop = false;
                else StopRoute();
            }
            if (!CanRoute || job == WorkPlace.Floor || pending.Count >= MaxStops) return false;
            if (Pantry(job))
            {
                if (waiting || Store.Step == BakeStep.InOven && pending.Contains(WorkPlace.Oven)
                    && !pending.Contains(WorkPlace.Display)) Cancel();
                var mix = Plan;
                if (!mix.Change(Type(job),1)) return Deny("이 재료는 충분해요");
                if (pending.Contains(WorkPlace.Board)) return Deny("반죽부터 마칠게요");
            }
            else if (job == WorkPlace.Board)
            {
                if (!Store.Serving) return Deny("오늘 주문은 모두 마쳤어요");
                if (Store.Step != BakeStep.Empty) return Deny("화덕의 빵부터 진열해요");
                if (pending.Contains(WorkPlace.Board)) return false;
                if (Store.Trial!=null && !Store.Trial.Ingredients.Matches(Plan))
                    return Deny("숨은 조합의 재료를 확인해요");
                if (Store.PreviousBatches > 0) return Deny("이전 화덕의 빵을 기다려요");
                if (Choices().Multiple) return Deny("만들 빵을 골라 주세요");
                if (Store.Match(Plan) == null) return Deny("레시피 노트에서 재료를 확인해요");
            }
            else if (job == WorkPlace.Oven)
            {
                if (Store.Step != BakeStep.Dough && Store.Step != BakeStep.Ready &&
                    Store.Step != BakeStep.Kneading && Store.Step != BakeStep.InOven &&
                    !pending.Contains(WorkPlace.Board)) return Deny("먼저 반죽을 만들어요");
                if (pending.Contains(WorkPlace.Oven)) return false;
            }
            else if (job == WorkPlace.Display)
            {
                if (Store.Step != BakeStep.OnTray && !(pending.Contains(WorkPlace.Oven) &&
                    (Store.Step == BakeStep.Ready || Store.Step == BakeStep.InOven))) return false;
                if (pending.Contains(WorkPlace.Display)) return false;
            }
            else return false;

            if (pending.Count == 0) Cook.Stop();
            if (Pantry(job))
            {
                CancelReservation();
                HoldingBowl = false;
            }
            pending.Enqueue(job);
            if (job == WorkPlace.Oven) Store.Collecting = true;
            Suggest();
            return true;
        }
        bool Deny(string reason) { Notice = reason; return false; }

        public static string Explain(BakeProblem problem)
        {
            switch (problem)
            {
                case BakeProblem.Locked: return "레시피를 먼저 배워요";
                case BakeProblem.NoRecipe: return "재료의 양을 다시 확인해요";
                case BakeProblem.Funds: return "재료비가 모자라요";
                case BakeProblem.Full: return "진열할 자리가 모자라요";
                default: return "먼저 굽던 빵을 진열해요";
            }
        }

        public void Tick(float seconds)
        {
            Reached = WorkPlace.Floor;
            SideStarted = false;
            Notice = null;
            if (seconds <= 0) return;
            if (!CanRoute)
            {
                if (Cook.Active || Pending > 0) Cancel();
                ReachTime = 0;
                return;
            }
            if (IsWorking)
            {
                ReachTime = Math.Max(0, ReachTime - seconds);
                return;
            }
            if (waiting)
            {
                if (Store.Step == BakeStep.InOven) return;
                waiting = false;
                if (Current == WorkPlace.Oven) Perform(Current);
                return;
            }
            StartReservedRecipe();
            ContinueCommission();
            Dispatch();
            if (Pending > 0 && !Cook.Active) Cook.Approach(Current);
            if (!Cook.Active) return;
            WorkPlace p = Cook.Advance(seconds);
            if (p == WorkPlace.Floor) return;
            if (Pending == 0 || p != Current) { Cancel(); return; }
            if (p == WorkPlace.Oven && Store.Step == BakeStep.InOven)
            {
                // Park at the hearth until done, but don't make a new path on every frame.
                waiting = true;
                return;
            }
            Perform(p);
        }

        bool waiting;
        void Perform(WorkPlace p)
        {
            pending.Dequeue();
            if (p == WorkPlace.Oven) Store.Collecting = false;
            if (p==WorkPlace.Board && millOrder)
            {
                millOrder=false;
                if (!Store.UsingSample)
                {
                    Cancel();
                    Deny("무료 재료 조건이 바뀌었어요. 반죽을 확인해요.");
                    return;
                }
            }
            if (Commission!=Bread.None && p==WorkPlace.Board && !SameCommission())
            {
                TakeOver();
                Deny("주문이 바뀌어 반죽을 멈췄어요");
                return;
            }
            bool refill = autoStop && p == WorkPlace.Board;
            autoStop = false;
            bool ok;
            if (Pantry(p)) ok = Store.Add(Type(p));
            else if (p == WorkPlace.Board) ok = refill ? Store.PrepareRefill() : Store.Knead();
            else if (p == WorkPlace.Oven)
            {
                // UseOven normally suggests a new manual recipe. Keep a deliberate
                // next-batch selection (and a hand-edited count) over that suggestion.
                int pieces = Store.Portions;
                ok = Store.UseOven();
                if (ok && NextRecipe != Bread.None)
                {
                    Store.Mark(NextRecipe);
                    Store.SetPortions(pieces);
                }
            }
            else ok = p == WorkPlace.Display && Store.Display();
            if (!ok)
            {
                if (refill) return; // The owner changed the policy while Cheese was walking.
                Deny(p == WorkPlace.Board ? Explain(Store.Problem) : "다시 골라 주세요");
                Cancel();
                return;
            }
            if (p==WorkPlace.Display) Commission=Bread.None;
            if (Pantry(p)) HoldingBowl = false;
            Reached = p;
            Actions++;
            ReachTime = (Pantry(p) ? TakeMs : ReachMs) / 1000f;
            Suggest();
        }
    }
}
