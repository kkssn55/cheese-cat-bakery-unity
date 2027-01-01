using System;

namespace CheeseCat
{
    // Price and ingredients are held constant for this simple break-even
    // comparison. It says nothing about how fast the counter can sell them.
    public readonly struct LessonEstimate
    {
        public readonly int Price, Ingredients, Tuition, Remaining, Margin, Pieces;
        public readonly int FirstBill, Available, Wages;
        public int Shortfall => Math.Max(0,-Remaining);
        public int FirstBatchGap => Remaining<0 ? 0 : Math.Max(0,FirstBill-Available);

        internal LessonEstimate(Recipe recipe,int cash,BakeryBusiness counter,bool tomorrow)
        {
            Price=recipe.Price;
            Tuition=recipe.UnlockCost;
            Remaining=cash-Tuition;
            Ingredients=counter.Cost(recipe);
            FirstBill=counter.BatchCost(recipe,1);
            Wages=tomorrow ? counter.YesterdayWages : 0;
            Available=tomorrow ? counter.Cash : Math.Max(0,Remaining);
            Margin=Price-Ingredients;
            Pieces=Margin>0 ? Tuition/Margin+(Tuition%Margin==0 ? 0 : 1) : 0;
        }
    }

    // Both columns use the same proposed menu, prices and unserved tickets.
    // Margins use the usual ingredient basis. Cash for the first tray may be
    // lower thanks to paid stock, a pantry worker or a migrated supply credit.
    public readonly struct RefillChoice
    {
        public readonly Bread Id;
        public readonly MenuEstimate Manual, Refilled;
        public readonly GoalEstimate First;
        public readonly int FirstCost;
        public readonly bool Tomorrow, Sample;
        public bool Blocked => First.Paid==0 && First.Batch==0;

        internal RefillChoice(BakeryBusiness shop,int selection,Bread id,bool tomorrow)
        {
            Id=id;
            Tomorrow=tomorrow;
            Manual=shop.EstimateBoard(selection);
            Refilled=shop.EstimateBoard(selection,refill:1<<(int)id);
            First=shop.EstimateGoal(id,1);
            Sample=id==Bread.Cheese && shop.Sample;
            FirstCost=First.Paid>0 || Sample ? 0 : shop.BatchCost(ShopMenu.Get(id),1);
        }
    }

    // A comparison belongs to a particular draft and queue. Never persist
    // the draft or treat the projected buyers as orders already received.
    public readonly struct BoardPrice
    {
        public readonly Bread Id;
        public readonly int Selection, OriginalMenu, Day, Guest, VisitTime;
        public readonly int Original, Match, Price;
        public readonly bool Tomorrow;
        public readonly PriceSupply Supply;
        public readonly MenuEstimate Current, Plan;
        public bool CanCompare => Match>0;

        // Paid pieces include the oven. Reuse them before asking the owner
        // to find more room or money, even if the new goal is zero.
        public int ToPrepare(bool compare) => Supply.Short((compare ? Plan : Current).Buyers);
        public bool Blocked(bool compare) => Supply.Ready==0 && ToPrepare(compare)>0 &&
            (Supply.FreeSpace==0 || Supply.MissingGold>0 || Supply.FreeSample);

        internal BoardPrice(BakeryBusiness shop,int selection,Bread id,int match,
            int price,PriceSupply supply,MenuEstimate current,MenuEstimate plan)
        {
            Id=id;
            Selection=selection;
            OriginalMenu=shop.MenuSelection;
            Day=shop.Day;
            Guest=shop.Completed;
            VisitTime=shop.VisitTime;
            Original=shop.PricePercent(id);
            Match=match;
            Price=price;
            Tomorrow=shop.PreviewTomorrow;
            Supply=supply;
            Current=current;
            Plan=plan;
        }
    }

    // One possible replacement when the listed bread has buyers but no
    // way to start the first batch. Never spend or consume the mill sample.
    public readonly struct MenuAlternative
    {
        public readonly BoardPrice Original, Replacement;
        public readonly int OnShelf, FirstBill;
        public bool Mill => OnShelf==0 && Replacement.Supply.FreeSample;
        public bool Paid => Replacement.Supply.Ready>0;

        internal MenuAlternative(BoardPrice original,BoardPrice replacement,int stock,int cost)
        {
            Original=original;
            Replacement=replacement;
            OnShelf=stock;
            FirstBill=cost;
        }
    }

    // One footprint for today's paid pieces plus any still missing at
    // the owner's goals. A smaller target never discards prepaid dough.
    public readonly struct ShelfPlan
    {
        public readonly int Capacity, Used, Needed;
        public readonly Bread Choice;
        public readonly int Current, Minimum;
        public int Remaining => Capacity-Needed;
        public int AfterUpgrade => BakeryBusiness.LargeCase-Needed;
        public int Suggested => Math.Max(Minimum,Current+Math.Min(0,Remaining));
        public bool CanTrim => Choice!=Bread.None;

        internal ShelfPlan(int capacity,int used,int needed,Bread id,int current,int minimum)
        {
            Capacity=capacity;
            Used=used;
            Needed=needed;
            Choice=id;
            Current=current;
            Minimum=minimum;
        }
    }

    // A single prospective edit. No mixing, new reservations or automatic
    // work begin until the player confirms a different saved goal.
    public readonly struct GoalEstimate
    {
        public readonly bool Active;
        public readonly int Stock, Making, Missing, FreeSpace, SpaceAtTargets, Batch, Bill, CashAfter;
        // Extra cash needed to add one more loaf to this batch. Zero
        // when the target, oven or available display space is the limit.
        public readonly int MissingGold;
        public int Paid => Stock+Making;

        internal GoalEstimate(bool active,int stock,int making,int missing,int free,int space,int batch,int bill,int cash,int missingGold)
        {
            Active=active;
            Stock=stock;
            Making=making;
            Missing=missing;
            FreeSpace=free;
            SpaceAtTargets=space;
            Batch=batch;
            Bill=bill;
            CashAfter=cash-bill;
            MissingGold=missingGold;
        }
    }

    // Zero keeps the rotating menu of legacy stores. A curated counter affects
    // future requests and automatic surplus only, never an order already shown,
    // the player's mix, a paid oven, or a standing delivery to another shop.
    public sealed partial class BakeryBusiness
    {
        public int MenuCapacity => 3+2*FloorLevel;
        public int MenuSelection => book.dining.menu;
        public bool Listed(Bread id) => Known(id) &&
            (MenuSelection==0 || (MenuSelection & Bit(id))!=0);

        public static int MenuCount(int selection)
        {
            int count=0;
            for (int i=1;i<ShopMenu.Slots;i++)
                if ((selection & (1<<i))!=0) count++;
            return count;
        }

        public bool CanList(int selection)
        {
            if (!Continuous || (selection&1)!=0 || (uint)selection>=(1<<ShopMenu.Slots) ||
                MenuCount(selection)>MenuCapacity) return false;
            for (int i=1;i<ShopMenu.Slots;i++)
                if ((selection & (1<<i))!=0 && !Known((Bread)i)) return false;
            return true;
        }

        Bread Headliner(int selection)
        {
            if (selection==0 || (selection & Bit(book.featured))!=0) return book.featured;
            for (int i=1;i<ShopMenu.Slots;i++)
                if ((selection & (1<<i))!=0) return (Bread)i;
            return Bread.None;
        }

        // The rotating board (zero) is the original recipe book. Never turn its
        // intentionally manual recipes into production targets by opening a preview.
        public int ManualItems(int selection)
        {
            if (!Automatic || selection==0 || !CanList(selection)) return 0;
            int mask=0;
            for (int i=1;i<ShopMenu.Slots;i++)
                if ((selection & (1<<i))!=0 && Goal((Bread)i)==0) mask|=1<<i;
            return mask;
        }

        // Count paid pieces even if the recipe is leaving the menu. A target is a
        // desired level, so a piece already in the oven occupies its slot only once.
        public int TargetSpace(int selection,int refill) => SpaceWith(selection,refill,Bread.None,0);

        bool Planned(int selection,Bread id) => selection==0 || (selection & Bit(id))!=0 ||
            WindowPick==Bread.None && HasTicket(Completed) && Request(Completed)==id || ForOutlet(id);

        int SpaceWith(int selection,int refill,Bread edit,int target)
        {
            int remaining=Capacity;
            for (int i=1;i<ShopMenu.Slots;i++)
            {
                var id=(Bread)i;
                int goal=edit==id ? target : (refill & (1<<i))!=0 ? 1 : Goal(id);
                remaining-=Math.Max(Reserved(id),Planned(selection,id) ? goal : 0);
            }
            return remaining;
        }

        // Keep every pending ticket, every paid item and at least one
        // piece of each active recipe. Do not trim a supplier's standing
        // order. A goal is a level, not another order for that many loaves.
        public ShelfPlan InspectShelf()
        {
            if (!Continuous) return default;
            int room=TargetSpace(MenuSelection,0);
            Bread choice=Bread.None;
            int most=0, minimum=0;
            if (Automatic && room<0 && !Owns(FitOut.Showcase))
                for (int i=1;i<ShopMenu.Slots;i++)
                {
                    var id=(Bread)i;
                    if (Goal(id)<=1 || !Planned(MenuSelection,id) || ForOutlet(id)) continue;
                    int keep=Math.Max(1,Math.Max(Reserved(id),Demand(id)));
                    int spare=Goal(id)-keep;
                    if (spare<=most) continue;
                    most=spare;
                    minimum=keep;
                    choice=id;
                }
            return new ShelfPlan(Capacity,Capacity-Space,Capacity-room,choice,Goal(choice),minimum);
        }

        // The offer is valid only for the figures that the owner saw.
        // Even after agreeing, buying a new case is a separate decision.
        public bool TrimShelf(ShelfPlan shown,int target) =>
            shown.CanTrim && target>=shown.Minimum && target<shown.Current &&
            shown.Equals(InspectShelf()) && SetGoal(shown.Choice,target);

        public GoalEstimate EstimateGoal(Bread id,int target)
        {
            if (!Continuous || (uint)target>Capacity || !Known(id)) return default;
            int paid=Reserved(id);
            bool active=Planned(MenuSelection,id);
            int missing=active ? Math.Max(0,target-paid) : 0;
            var recipe=ShopMenu.Get(id);
            int room=Math.Min(Math.Min(missing,Space),BatchLimit);
            int batch=Math.Min(room,Affordable(recipe));
            int shortfall=batch<room ? BatchCost(recipe,batch+1)-Cash : 0;
            return new GoalEstimate(active,Stock(id),paid-Stock(id),missing,Space,
                SpaceWith(MenuSelection,0,id,target),batch,batch==0 ? 0 : BatchCost(recipe,batch),Cash,shortfall);
        }

        // Evaluate the proposed sign, including the order already in a
        // visitor's paws. Comparing on the live menu can miss a new listing.
        public bool InspectMenuItem(int selection,out BoardPrice offer) =>
            InspectMenuItem(selection,out offer,out _);

        bool InspectMenuItem(int selection,out BoardPrice offer,out int leastPayment)
        {
            leastPayment=0;
            offer=default;
            if (Hours==ShopHours.Closed || MenuCount(selection)!=1 || !CanList(selection)) return false;
            var id=Headliner(selection);
            var draft=new BakeryBusiness(Snapshot());
            if (!draft.PostMenu(selection)) return false;
            var counter=draft.PreviewTomorrow ? draft.NextCounter() : draft;
            int tag=PricePercent(id);
            var current=counter.EstimateItem(id,tag,false,out leastPayment);
            counter.FirstBuyerStep(id,tag,out int match,out var plan);
            offer=new BoardPrice(this,selection,id,match,TagPrice(id,match),
                counter.SupplyAtCounter(id),current,plan);
            return true;
        }

        // Paid stock takes precedence over another bill. Exclude pieces
        // promised to an automatic delivery and budgets that reject the tag.
        // The alternative is a different sign, never an edit to an old order.
        internal bool CompareReplacement(BoardPrice shown,bool mill,out MenuAlternative choice)
        {
            choice=default;
            if (!shown.Blocked(shown.CanCompare) || shown.Supply.FreeSample ||
                !InspectMenuItem(shown.Selection,out var current) || !current.Equals(shown)) return false;
            var shop=PreviewTomorrow ? NextCounter() : this;
            int bestRank=0, bestNet=0;
            foreach (var r in ShopMenu.All)
            {
                var id=r.Id;
                if (id==shown.Id || !Known(id) || shop.ForOutlet(id)) continue;
                int stock=shop.Stock(id);
                int paid=shop.Reserved(id);
                bool free=paid==0 && id==Bread.Cheese && shop.Sample;
                int cost=paid>0 || free ? 0 : shop.BatchCost(r,1);
                if (paid==0 && (shop.Space==0 || cost>shop.Cash || free && (!mill || PreviewTomorrow))) continue;
                if (!InspectMenuItem(Bit(id),out var alternative,out int low) || alternative.Current.Buyers==0) continue;
                // Do not promise to free space using a loaf with no net
                // proceeds. A cashier may sell at less than the posted tag.
                if (low<=cost || !shop.CanTakePayment(shop.Price(id))) continue;
                int rank=stock>0 ? 4 : paid>0 ? 3 : free ? 2 : 1;
                int net=low-cost;
                if (rank<bestRank || rank==bestRank && net<=bestNet) continue;
                bestRank=rank;
                bestNet=net;
                choice=new MenuAlternative(shown,alternative,stock,cost);
            }
            return bestRank>0;
        }

        // The owner has just one zero-target line left to decide. Preview
        // the same opt-in as PostMenu without posting a sign or paying a bill.
        public bool CompareRefillChoice(int selection,BoardPrice? price,out RefillChoice choice)
        {
            choice=default;
            int mask=ManualItems(selection);
            if (!Continuous || !CanList(selection) || MenuCount(mask)!=1) return false;
            var draft=new BakeryBusiness(Snapshot());
            if (price.HasValue)
            {
                if (price.Value.Selection!=selection || !draft.PostMenuPrice(price.Value)) return false;
            }
            else if (!draft.PostMenu(selection)) return false;
            var shop=draft.PreviewTomorrow ? draft.NextCounter() : draft;
            choice=new RefillChoice(shop,selection,Headliner(mask),PreviewTomorrow);
            return true;
        }

        public bool PostMenuPrice(BoardPrice shown,int refill=0)
        {
            // Recheck every precondition before the first write. The matched
            // step was just validated for a known item in an open store.
            if (!shown.CanCompare || !InspectMenuItem(shown.Selection,out var current) ||
                !shown.Equals(current) ||
                !PostMenu(shown.Selection,refill)) return false;
            return SetTag(shown.Id,shown.Match);
        }

        public bool PostMenu(int selection,int refill=0)
        {
            // Validate the whole edit first. Stale previews cannot overwrite a goal,
            // opt the owner into automation, or partly change a sign or a ticket.
            if (!CanList(selection) || (refill & ~ManualItems(selection))!=0) return false;
            if (MenuSelection!=selection)
            {
                ObserveMenu(selection);
                KeepTicket();
                book.featured=Headliner(selection);
                if (book.featured!=Special) book.dining.special=Bread.None;
                book.dining.menu=selection;
                if (Special==Bread.None || !Listed(book.dining.previousFeature))
                    book.dining.previousFeature=Bread.None;
            }
            for (int i=1;i<ShopMenu.Slots;i++)
                if ((refill & (1<<i))!=0) book.targets[i]=1;
            return true;
        }

        Bread BoardOrder(int selection,int day,int index)
        {
            int slot=(day*3+index-1)%MenuCount(selection);
            for (int i=1;i<ShopMenu.Slots;i++)
                if ((selection & (1<<i))!=0 && slot--==0) return (Bread)i;
            return Bread.None;
        }

        public bool ActiveTarget(Bread id) =>
            Goal(id)>0 && (Listed(id) || ForOutlet(id) || WindowPick==Bread.None && Wanted==id);

        bool ForOutlet(Bread id)
        {
            for (int i=0;i<Branches;i++)
                if (Contract(i).Bread==id && AutoShip(i) && Dispatches(i)<Contract(i).Pieces) return true;
            return false;
        }

        // The final guest can still be on the way out when a player pauses to
        // edit the board. Use the same clock boundary as live service, including
        // seating, regulars and shift changes. Never close the player's day here.
        public bool PreviewTomorrow => Continuous && Completed==Guests && VisitTime<0;

        int ForecastDay => PreviewTomorrow ? Math.Min(MaxDay,Day+1) : Day;
        public int ForecastCost(Recipe recipe) => CostOn(recipe,ForecastDay);
        public int ForecastMilkCost => UnitOn(Ingredient.Milk,ForecastDay);

        // Recurring margin uses the base material price. For the first
        // loaf the pantry worker and carried v5 supplies can lower cash due.
        // During closing, pay for the lesson before settling wages, as the
        // real player would. Do not change today's orders, money or credit.
        public LessonEstimate EstimateLesson(Recipe recipe)
        {
            if (recipe==null || recipe.Hidden || Available(recipe.Id)) return default;
            if (!PreviewTomorrow) return new LessonEstimate(recipe,Cash,this,false);
            var next=new BakeryBusiness(Snapshot());
            next.Learn(recipe.Id);
            next.Advance(-VisitTime);
            return new LessonEstimate(recipe,Cash,next,true);
        }

        BakeryBusiness NextCounter()
        {
            var next=new BakeryBusiness(Snapshot());
            next.Advance(-VisitTime);
            return next;
        }

        public MenuEstimate EstimateBoard(int selection,bool? milk=null,WindowStyle? style=null,int refill=0)
        {
            if (PreviewTomorrow) return NextCounter().EstimateBoard(selection,milk,style,refill);
            if (!CanList(selection) || (refill & ~ManualItems(selection))!=0) return default;
            var first=Headliner(selection);
            return EstimateOrders(selection,first,first==Special,milk ?? OfferMilk,style ?? Decor,Cashier>=0,refill);
        }

        // Forecast the whole counter. A new sign can displace a more profitable
        // loaf, even if every buyer of the special leaves a tip. Never Promote on
        // the shop being viewed: that would also pick a recipe for an empty bowl.
        public MenuEstimate EstimateSign(Bread id,bool recommend)
        {
            if (!Continuous || !Listed(id)) return default;
            if (PreviewTomorrow) return recommend ? default : NextCounter().EstimateSign(id,false);
            if (recommend && id!=SuggestSpecial) return default;
            return EstimateOrders(MenuSelection,id,recommend,OfferMilk,Decor,Cashier>=0);
        }

        public SignImpact CompareSign(Bread id,bool recommend)
        {
            var after=EstimateSign(id,recommend);
            if (after.Requests==0) return default;
            return new SignImpact(EstimateBoard(MenuSelection),after,Automatic,PreviewTomorrow);
        }

        // Simulate the same sequence twice. Matching the first low budget can
        // consume the only loaf that a later guest would buy at the full price.
        // No order, wage, fatigue or staff member is changed by a preview.
        public RegisterImpact CompareRegister()
        {
            if (!Continuous || Staff==0 || PreviewTomorrow) return default;
            var first=Headliner(MenuSelection);
            MenuEstimate With(bool clerk) =>
                EstimateOrders(MenuSelection,first,first==Special,OfferMilk,Decor,clerk);
            return new RegisterImpact(With(false),With(true));
        }

        MenuEstimate EstimateOrders(int selection,Bread first,bool signed,bool milk,WindowStyle style,bool clerk,int refill=0)
        {
            int requested=0,buyers=0,receipts=0,materials=0,cups=0,styleTips=0;
            int missed=0, missingMargin=0, missingIncome=0, missingTips=0;
            Bread firstMissing=Bread.None;
            // Consume each already paid piece at most once, in ticket order.
            // A buyer who refuses a price leaves the piece for the next guest.
            int[] claimed=null;
            for (int i=Completed;i<Guests;i++)
            {
                var id=HasTicket(i) ? Request(i) :
                    i==0 || i==Guests-1 ? first : selection!=0 ? BoardOrder(selection,Day,i) : UsualOrder(i);
                bool special=signed && id==first;
                int budget=Allowance(id,(Day+i*3)%5,special);
                requested++;
                if (!WillPay(id,PricePercent(id),budget,clerk)) continue;
                buyers++;
                int paid=Math.Min(Price(id),budget);
                int drink=MilkFor(i,id,paid,milk);
                if (drink>0) cups++;
                int tip=StyleTip(style,drink), income=paid+drink+(special ? 1 : 0);
                int cost=Cost(ShopMenu.Get(id));
                styleTips+=tip;
                receipts+=income;
                materials+=cost;
                if (Automatic && (Goal(id)>0 || (refill & Bit(id))!=0)) continue;
                if (claimed==null) claimed=new int[ShopMenu.Slots];
                if (++claimed[(int)id]<=Reserved(id)) continue;
                if (missed==0) firstMissing=id;
                missed++;
                missingIncome+=income+tip;
                missingTips+=tip;
                missingMargin+=income+tip-cost-(drink>0 ? MilkCost : 0);
            }
            return new MenuEstimate(requested,buyers,receipts+styleTips,materials+MilkCost*cups,cups,styleTips,
                missed,missingMargin,firstMissing,missingIncome,missingTips);
        }
    }
}
