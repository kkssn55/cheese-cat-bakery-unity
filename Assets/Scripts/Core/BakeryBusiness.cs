using System;

namespace CheeseCat
{
    public enum ShopHours { Preparing, Open, Closed }
    public enum BakeStep { Empty, Kneading, Dough, InOven, Ready, OnTray }
    public enum FitOut { Showcase, Mixer, Oven, Floor, Staff, Branch, Tables, SideOven }
    public enum BuyerStep { None, Entering, Looking, Waiting, Leaving }
    public enum BakeProblem { None, Busy, NoRecipe, Locked, Full, Funds }

    // A separate till from the timed challenge. All monetary entries are posted exactly once,
    // alongside their inventory mutations. The arrays use the persisted Bread ids (0 = none).
    [Serializable]
    public sealed class ShopBook
    {
        public const int Version = 6;
        public int version = Version, day = 1, cash = Onboarding.OpeningGift, opening = Onboarding.OpeningGift;
        public int equipment, unlocked, known, regulars;
        public int materials, sales, purchases, completed, missed, substituted, priceLosses;
        public int[] stock = Row(), price = Row(), made = Row(), sold = Row();
        // Record the price actually paid. Changing a tag mid-day must not rewrite prior sales.
        public int[] takings = Row();
        internal static int[] Row() => new int[ShopMenu.Slots];
        public ShopHours hours;
        public BakeStep step;
        public Mix bowl;
        public Bread featured = Bread.Cheese, pinned = Bread.Cheese, batch, lastSale;
        // Optional, so older ledgers keep their pinned bread. A clue is not an unlock.
        public Bread hint;
        public int portions = 3, count, remaining, batchTime, visitTime, lastPrice;
        public bool assisted;
        // Optional v1 extension. Opening inventory includes a prepaid batch in transit.
        public bool continuous, automatic, hasSettlement;
        public int[] targets, carried;
        public Bread ticket;
        public int yesterdaySales, yesterdayMaterials, yesterdayPurchases;
        // Value fields default to an unclocked shop and its first mission on v1 saves.
        public long savedUtc;
        public ShopAbsence savedMode;
        public ReturnSummary returnSlip;
        public int missionId, missionProgress, missionGold;
        public MissionLevel missionLevel;

        public int floor, staff, branches, clerkSales, deliveries, readyAge, helperReturn;
        public int station, park, automaticBranches, yesterdayWages, yesterdayAdjustment;
        public bool expanded, widened;
        public Timecard[] team = new Timecard[2];
        public OvenLoad delivery;
        public int[] covered = Row();
        public TransferReport transfer;
        public OvenLoad[] previousOvens = new OvenLoad[2];
        public int transferredGold;
        // Optional value types. A v1, v5 or earlier v6 book opens with the original two tables.
        public DiningRoom dining;
        public OrderBook railOrder, parkOrder;
        public VisitBook visits;
        public int visitGold;
        // Zero in older books. Positive values are one plus a FitOut id, never a purchase.
        public int investment;
        public CounterSample change;
        public CounterReport report, previous;
        public int[] tags, cups;

        public ShopBook Copy()
        {
            var copy = (ShopBook)MemberwiseClone();
            copy.stock = (int[])stock.Clone();
            copy.price = (int[])price.Clone();
            copy.cups = (int[])cups?.Clone();
            copy.tags = (int[])tags?.Clone();
            copy.made = (int[])made.Clone();
            copy.sold = (int[])sold.Clone();
            copy.takings = (int[])takings.Clone();
            copy.targets = (int[])targets?.Clone();
            copy.carried = (int[])carried?.Clone();
            copy.covered = (int[])covered?.Clone();
            copy.team = (Timecard[])team?.Clone();
            copy.previousOvens = (OvenLoad[])previousOvens?.Clone();
            return copy;
        }
    }

    // A single guest's receipt. The bakery pays for the milk separately.
    // Any shipment triggered after this handoff belongs to the branch.
    public readonly struct CounterBill
    {
        public readonly int BreadPrice, Drink, Cost;
        internal readonly int Sign, Letter, Style;
        public int Tips => Sign+Letter+Style;
        public int Payment => BreadPrice+Drink+Tips;
        public int Net => Payment-Cost;

        internal CounterBill(int price,int drink,int cost,int sign,int letter,int style)
        {
            BreadPrice=price;
            Drink=drink;
            Cost=cost;
            Sign=sign;
            Letter=letter;
            Style=style;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public const int KneadTime = 1500, Arrival = 1920, Inspect = 1080, Exit = 2120;
        public const int Visit = Arrival + Inspect, Restock = 360;
        const int MaxCash = 999999999, MaxDay = 10000000;
        readonly ShopBook book;
        public BakeryBusiness() : this(new ShopBook()) {}
        BakeryBusiness(ShopBook data) { book = data; }
        public ShopBook Snapshot() => book.Copy();

        public int Day => book.day;
        public int Cash => book.cash;
        public int Opening => book.opening;
        // Keep v5 postings in today's report. New sales and expenses balance
        // independently against the cash in hand when the book was imported.
        public int Materials => book.materials + (Transfer.active ? Transfer.materials : 0);
        public int Sales => book.sales + (Transfer.active ? Transfer.sales : 0);
        public int Profit => Sales - Materials - Wages + (Transfer.active ? Transfer.adjustment : 0);
        public int Purchases => book.purchases + (Transfer.active ? Transfer.purchases : 0);
        public int Regulars => book.regulars;
        public int Completed => book.completed;
        public int Missed => book.missed;
        public int PriceLosses => book.priceLosses;
        public int Substituted => book.substituted;
        public int Served => Completed - Missed;
        public int RegularChange => Served * 5 >= Guests * 4 ? 1 : Served * 2 < Guests ? -1 : 0;
        public int NextRegulars => Math.Max(0, Math.Min(4, Regulars + RegularChange));
        public int Guests => (Day == 1 ? 5 : 7) + Regulars + 2 * (FloorLevel - (book.widened ? 1 : 0)) + TableGuests;
        public ShopHours Hours => book.hours;
        public BakeStep Step => book.step;
        public Mix Bowl => book.bowl;
        public int InBowl => Bowl.flour + Bowl.milk + Bowl.egg;
        public Recipe Match(Mix mix) => Known(Bread.Loaf) && ShopMenu.Loaf.Ingredients.Matches(mix)
            ? ShopMenu.Loaf : Recipe.Match(mix);
        public Recipe MixResult => Match(Bowl);
        public Recipe Pinned => ShopMenu.Get(book.pinned);
        public Recipe Trial => ShopMenu.Get(book.hint);
        public Recipe Target => Trial ?? Pinned;
        public Recipe Featured => ShopMenu.Get(book.featured);
        public Recipe Batch => ShopMenu.Get(book.batch);
        public int Remaining => book.remaining;
        public int BatchTime => book.batchTime;
        public int Count => book.count;
        public int Portions => book.portions;
        public bool Serving => Continuous || Hours != ShopHours.Closed && Completed < Guests;
        public bool CanMix => Serving &&
            (Step == BakeStep.Empty || Step == BakeStep.InOven || Step == BakeStep.Ready);
        public bool CanOpen => Hours == ShopHours.Preparing && OnDisplay > 0;
        public bool CanClose => !Continuous && Hours == ShopHours.Open && Completed == Guests &&
            Customer == BuyerStep.None && Step == BakeStep.Empty;
        public const int LargeCase=10;
        public int Capacity => Owns(FitOut.Showcase) ? LargeCase : 6;
        public int BatchLimit => Owns(FitOut.Mixer) ? 5 : 3;
        public int OnDisplay => Sum(book.stock);
        public int UnitsSold => Sum(book.sold);
        public int Stock(Bread bread) => book.stock[(int)bread];
        public int Sold(Bread bread) => book.sold[(int)bread];
        public int Made(Bread bread) => book.made[(int)bread];
        public int Revenue(Bread bread) => book.takings[(int)bread];
        public int Spent(Bread bread)
        {
            int paid = Sold(bread) + Reserved(bread) - (Continuous ? book.carried[(int)bread] : 0);
            if (bread==Bread.Cheese && book.assisted) paid--;
            return paid*Cost(ShopMenu.Get(bread)) + Cups(bread)*MilkCost - book.covered[(int)bread];
        }

        static int Sum(int[] values)
        {
            int total = 0;
            for (int i = 1; i < values.Length; i++) total += values[i];
            return total;
        }

        public int PriceLevel(Bread id) => book.price[(int)id];
        public int Price(Bread id) => TagPrice(id, PricePercent(id));
        public static int Quote(Bread id, int tier)
        {
            int regular = ShopMenu.Get(id).Price;
            return (regular * (tier < 0 ? 80 : tier > 0 ? 120 : 100) + 50) / 100;
        }

        // The highest price tier a budget covers, for the counter's "match the budget" button. A
        // budget below even the low price still gets the low tier; the sale itself then refuses it.
        public static int BudgetTier(Bread id, int budget) =>
            budget >= Quote(id, 1) ? 1 : budget >= Quote(id, 0) ? 0 : -1;

        // Ingredient quantities are per piece. A day has one special wholesale price.
        public int Unit(Ingredient ingredient) => UnitOn(ingredient,Day);

        static int UnitOn(Ingredient ingredient,int day)
        {
            int price = ingredient == Ingredient.Flour ? 2 : ingredient == Ingredient.Milk ? 3 : 4;
            return price - (day > 1 && (day - 2) % 3 == (int)ingredient ? 1 : 0);
        }

        public int Cost(Recipe recipe) => CostOn(recipe,Day);

        static int CostOn(Recipe recipe,int day)
        {
            Mix m = recipe.Ingredients;
            return UnitOn(Ingredient.Flour,day)*m.flour + UnitOn(Ingredient.Milk,day)*m.milk + UnitOn(Ingredient.Egg,day)*m.egg;
        }

        public int Seconds(Recipe recipe) => Owns(FitOut.Oven) ? (recipe.Seconds * 3 + 3) / 4 : recipe.Seconds;
        static int Bit(Bread id) => 1 << (int)id;
        public bool Available(Bread id)
        {
            if (id == Bread.Loaf) return FloorLevel > 0 || Transfer.day > 0;
            Recipe r = ShopMenu.Get(id);
            return r != null && (r.Menu == Bread.Cheese || r.Menu == Bread.Croissant ||
                (book.unlocked & Bit(r.Menu)) != 0);
        }
        public bool Known(Bread id) => Available(id) && (!ShopMenu.Get(id).Hidden || (book.known & Bit(id)) != 0);
        bool Undiscovered(Bread id) => Available(id) && ShopMenu.Get(id).Hidden && !Known(id);

        // Start with a single portion. Keep the contents of the bowl and any earlier sales.
        public bool FollowHint(Bread id)
        {
            if (!CanMix || !Undiscovered(id)) return false;
            if (book.hint != id) book.portions = 1;
            book.hint = id;
            return true;
        }

        public bool Mark(Bread bread)
        {
            if (Hours == ShopHours.Closed || !Known(bread)) return false;
            book.hint = Bread.None;
            book.pinned = bread;
            return true;
        }
        public bool Promote(Bread id)
        {
            if (!CanManage || !Listed(id)) return false;
            KeepTicket();
            bool removingTip = Special == id;
            book.featured = id;
            book.dining.special = book.dining.previousFeature = Bread.None;
            if (!removingTip && Step == BakeStep.Empty && InBowl == 0) SetPlan(id);
            return true;
        }
        public bool SetPrice(Bread id, int tier)
        {
            if (!Known(id) || tier < -1 || tier > 1 || Hours == ShopHours.Closed) return false;
            ObservePrice(id,100+20*tier);
            if (book.tags?.Length == ShopMenu.Slots) book.tags[(int)id] = 0;
            book.price[(int)id] = tier;
            return true;
        }

        // The sign attracts two customers. Other shoppers follow a deterministic daily menu.
        // Keep the ticket already shown when the sign or available recipes change.
        public Bread Request(int index)
        {
            if (index < 0 || index >= Guests) return Bread.None;
            if (index == Completed && WindowPick != Bread.None) return WindowPick;
            if (index == Completed && book.ticket != Bread.None) return book.ticket;
            if (index == 0 || index == Guests - 1) return book.featured;
            return MenuSelection==0 ? UsualOrder(index) : BoardOrder(MenuSelection,Day,index);
        }

        Bread UsualOrder(int index) =>
            Day == 1 ? index == 2 ? Bread.Cheese : Bread.Croissant : MenuFor(Day, index);

        Bread MenuFor(int day, int index)
        {
            int count = 0;
            var menu = Recipe.All;
            for (int j = 0; j < menu.Count; j++)
                if (!menu[j].Hidden && Available(menu[j].Id)) count++;
            int slot = (day * 3 + index - 1) % count;
            for (int j = 0; j < menu.Count; j++)
                if (!menu[j].Hidden && Available(menu[j].Id) && slot-- == 0) return menu[j].Id;
            return Bread.Cheese;
        }

        public int Budget(int index)
        {
            var id = Request(index);
            if (id == Bread.None) return 0;
            int band = (Day + index * 3) % 5;
            return Allowance(id, band, book.dining.special == id);
        }

        // Cost and budget apply to a single unsupplied order. Keep them
        // together so a price change cannot hide a shortage of ingredients.
        internal OpeningQuote CounterBatch()
        {
            // Payment advances Completed before the guest walks away.
            if (!Continuous || Automatic || Completed>=Guests || WindowPick!=Bread.None) return default;
            var id=Customer==BuyerStep.Leaving ? Upcoming(1) : Wanted;
            if (id==Bread.None || !Known(id) || Reserved(id)>0 || Space==0) return default;
            int limit=Budget(Completed);
            int match=WillPay(id,limit) ? 0 : MatchingTag(id,PricePercent(id),limit);
            var supply=SupplyAtCounter(id);
            if (match!=0 || supply.MissingGold>0)
                return new OpeningQuote(this,id,limit,match,supply.MissingGold);
            int buyers=Demand(id,true);
            int count=supply.FirstTray(buyers);
            return count>0 ? new OpeningQuote(this,new RefillPlan(id,count),true,buyers) : default;
        }

        // The price preview must describe this ticket separately from
        // total demand. Apply the same clerk rule as Estimate and Checkout.
        public int OrderPayment(OpeningQuote quote,int percent)
        {
            if (!quote.Blocked || !quote.Matches(CounterBatch())) return 0;
            int tag=TagPrice(quote.Id,percent);
            return tag>0 && WillPay(quote.Id,percent,quote.Limit) ? Math.Min(tag,quote.Limit) : 0;
        }

        public int Demand(Bread bread, bool affordable = false)
        {
            int result = 0;
            for (int i = Completed; i < Guests; i++)
                if (Request(i) == bread && (!affordable || WillPay(bread, Budget(i)))) result++;
            return result;
        }

        public int Reserved(Bread id) => Stock(id) + (book.batch == id ? Count : 0) + SideBatch.Pieces(id) +
            Delivery.Pieces(id) + book.previousOvens[0].Pieces(id) + book.previousOvens[1].Pieces(id);

        // Prefer an unsupplied ticket over a repeat of the last recipe. Use the marked recipe
        // for a custom batch. An unfamiliar recipe never auto-replaces the player's mix.
        public Recipe NextBake()
        {
            for (int i = Completed; i < Guests; i++)
            {
                Bread request = Request(i);
                if (Demand(request) > Reserved(request)) return ShopMenu.Get(request);
            }
            return null;
        }

        // The preview and confirmation use the same recommendation, without
        // pinning a different bread just to show its price on the chooser.
        public int SuggestedPortions(Bread id)
        {
            if (!Known(id)) return 0;
            int need = Demand(id) - Reserved(id);
            int space = Space;
            int affordable = Affordable(ShopMenu.Get(id));
            int target = Math.Min(need > 0 ? need : 1, Math.Min(space, affordable));
            return Math.Max(1, Math.Min(BatchLimit,target));
        }
        public bool SetPlan(Bread id) => Mark(id) && SetPortions(SuggestedPortions(id));

        public bool Add(Ingredient type)
        {
            if (!CanMix) return false;
            return book.bowl.Change(type, 1);
        }
        public bool ReturnOne(Ingredient type) =>
            Hours != ShopHours.Closed && book.bowl.Change(type,-1);

        public bool ReturnIngredients()
        {
            if (Hours == ShopHours.Closed || InBowl == 0) return false;
            book.bowl = default;
            return true;
        }
        public bool SetPortions(int n)
        {
            if (Hours == ShopHours.Closed || n < 1 || n > BatchLimit) return false;
            book.portions = n;
            return true;
        }

        // The mill supplies one sample bag only when there is no way to sell or bake.
        // This is a free batch of one, never a wallet top-up or a claim on each reload.
        public bool Sample => !book.assisted && !(Transfer.active && Transfer.usedSample) &&
            Space == Capacity && Step == BakeStep.Empty &&
            Affordable(Recipe.Get(Bread.Cheese)) == 0 && Completed < Guests;
        public bool UsingSample => Sample && MixResult?.Id == Bread.Cheese && Portions == 1;
        public int Bill => MixResult == null || UsingSample ? 0 : BatchCost(MixResult, Portions);
        public BakeProblem Problem
        {
            get
            {
                if (Step != BakeStep.Empty || PreviousBatches > 0 || !Serving) return BakeProblem.Busy;
                if (MixResult == null || (Trial != null && MixResult != Trial)) return BakeProblem.NoRecipe;
                if (!Available(MixResult.Id)) return BakeProblem.Locked;
                if (Portions > Space) return BakeProblem.Full;
                if (Bill > Cash) return BakeProblem.Funds;
                return BakeProblem.None;
            }
        }
        public bool Knead()
        {
            if (Problem != BakeProblem.None) return false;
            StartBatch(MixResult, Portions, UsingSample);
            return true;
        }

        // Both kinds of validated order pay and reserve space exactly once, on arrival.
        void StartBatch(Recipe recipe, int pieces, bool sample)
        {
            int cost = sample ? 0 : PayForBatch(recipe, pieces);
            if (sample) book.assisted = true;
            book.cash -= cost;
            book.materials += cost;
            RecordCost(cost);
            book.batch = recipe.Id;
            book.known |= Bit(recipe.Id);
            book.hint = Bread.None;
            book.bowl = default;
            book.count = pieces;
            book.step = BakeStep.Kneading;
            book.remaining = MixingTime;
            Effort(Baker, 4);
        }
        public bool UseOven()
        {
            if (Step == BakeStep.Dough)
            {
                book.step = BakeStep.InOven;
                book.remaining = book.batchTime = Seconds(Batch) * 1000;
                // The manual guide can suggest the next order. Automatic work must
                // leave the player's pinned recipe and portion selection alone.
                var next = Automatic ? null : NextBake();
                if (next != null && InBowl == 0) SetPlan(next.Id);
            }
            else if (Step == BakeStep.Ready)
            {
                book.readyAge = 0;
                book.step = BakeStep.OnTray;
            }
            else return false;
            return true;
        }
        public bool Display()
        {
            if (Step != BakeStep.OnTray) return false;
            PutOnShelf(book.batch, Count);
            ClearHands();
            return true;
        }

        void PutOnShelf(Bread id, int count)
        {
            // Give the tray time to land before a waiting customer takes a loaf.
            // Persist this short look at the fresh batch just like any other visit.
            if (Wanted == id && Stock(id) == 0 && VisitTime > Visit - Restock &&
                (!Continuous || WillPay(id, Limit)))
                book.visitTime = Visit-Restock;
            book.stock[(int)id] += count;
            book.made[(int)id] += count;
            if (settlingOffline) book.returnSlip.displayed += count;
            else if (Visits.date!=0) book.visits.displayed = Math.Min(VisitBook.Trays, Visits.displayed+count);
            Track(MissionKind.Display, count);
        }

        void ClearHands()
        {
            book.batch = Bread.None;
            book.count = book.batchTime = book.readyAge = 0;
            book.step = BakeStep.Empty;
        }

        public int VisitTime => book.visitTime;
        public Bread LastSale => book.lastSale;
        public int LastPrice => book.lastPrice;
        public BuyerStep Customer => Hours != ShopHours.Open ? BuyerStep.None :
            VisitTime < 0 ? BuyerStep.Leaving : Completed == Guests ? BuyerStep.None :
            VisitTime < Arrival ? BuyerStep.Entering : VisitTime < Visit ? BuyerStep.Looking : BuyerStep.Waiting;
        public Bread Wanted => Customer == BuyerStep.None || Customer == BuyerStep.Leaving ? Bread.None : Request(Completed);
        public int Limit => Wanted == Bread.None ? 0 : Budget(Completed);
        public bool CanTakePayment(int price) => price>0 && Cash<=MaxCash-price;
        public bool CanOffer(Bread id) => Customer == BuyerStep.Waiting && Known(id) &&
            Stock(id) > 0 && Price(id) <= Limit && CanTakePayment(Price(id));

        public bool Open()
        {
            if (!CanOpen) return false;
            book.hours = ShopHours.Open;
            return true;
        }

        // A single mutation for the till, a manual substitution and both outlets.
        void Sell(Bread id, int price)
        {
            book.stock[(int)id]--;
            book.sold[(int)id]++;
            book.takings[(int)id] += price;
            book.cash += price;
            book.sales += price;
            RecordSale(price);
            if (settlingOffline)
            {
                book.returnSlip.sold++;
                book.returnSlip.revenue += price;
            }
            else if (Visits.date!=0) book.visits.Sale(id,price);
            Track(MissionKind.Sell, 1);
            Track(MissionKind.Revenue, price);
        }

        public bool Offer(Bread id) => CanOffer(id) && AtRegister(id, Price(id));

        bool Checkout()
        {
            if (Cashier < 0) return Offer(Wanted);
            if (VisitTime < Visit + TillDelay || Stock(Wanted) == 0 || !WillPay(Wanted, Limit)) return false;
            // Match only this shopper's budget. The price tag remains the owner's.
            int quote = Math.Min(Price(Wanted), Limit);
            if (Cash > MaxCash - quote) return false;
            book.clerkSales++;
            Effort(Cashier, 4);
            return AtRegister(Wanted, quote);
        }

        // Read-only, including for the last sale promised in a letter. Called
        // by the live HUD without taking a snapshot or forecasting a whole day.
        public CounterBill CurrentBill()
        {
            int price=CanServe ? Price(Wanted) : Deal;
            return CanTakePayment(price) ? PriceTicket(Wanted,price) : default;
        }

        CounterBill PriceTicket(Bread id,int price)
        {
            int sign=SignTip(id,price);
            int letter=LetterTip(id,price+sign);
            int ticket=price+sign+letter;
            int drink=WindowOrder(id,price);
            // Check the cash limit in the same order as settlement. The
            // ingredient is paid for before the window tip is credited.
            if (drink>0 && Cash>MaxCash-ticket-drink+MilkCost) drink=0;
            int cost=drink>0 ? MilkCost : 0;
            int style=WindowTip(id,drink,ticket+drink,Cash-cost);
            return new CounterBill(price,drink,cost,sign,letter,style);
        }

        bool AtRegister(Bread id, int price)
        {
            if (id != Wanted) book.substituted++;
            var bill=PriceTicket(id,price);
            RecordCounter(id,price,bill.Sign);
            RecordLetter(bill.Letter);
            ServeMilk(id,bill.Drink);
            RecordStyle(bill.Drink,bill.Style);
            int paid=bill.Payment;
            if (book.change.Active)
                book.change.Observe(Wanted,id,Price(Wanted),price,paid,true,Limit,settlingOffline);
            Sell(id, paid);
            book.lastSale = id;
            book.lastPrice = paid;
            book.dining.windowPick = Bread.None;
            book.ticket = Bread.None;
            book.completed++;
            book.visitTime = -Exit;
            DispatchSurplus();
            return true;
        }
        public bool LetGo()
        {
            if (Customer != BuyerStep.Waiting) return false;
            if (book.change.Active)
                book.change.Observe(Wanted,Bread.None,Price(Wanted),0,0,Stock(Wanted)>0,Limit,settlingOffline);
            if (Stock(Wanted) > 0 && Price(Wanted) > Limit)
            {
                book.priceLosses++;
                book.report.tooDear++;
                book.report.priceMiss = Wanted;
                book.report.refusedTag = PricePercent(Wanted);
                book.report.refusedLimit = Limit;
                if (settlingOffline) book.returnSlip.overBudget = Wanted;
            }
            if (Stock(Wanted) == 0)
            {
                book.report.empty++;
                book.report.stockMiss = Wanted;
            }
            book.missed++;
            book.dining.windowPick = Bread.None;
            book.ticket = Bread.None;
            book.completed++;
            book.lastSale = Bread.None;
            book.lastPrice = 0;
            book.visitTime = -Exit;
            return true;
        }

        // Legacy scripted days wait indefinitely. Live and offline service share these transitions.
        public bool Advance(int milliseconds)
        {
            if (milliseconds <= 0 || Hours == ShopHours.Closed) return false;
            bool changed = false;
            while (milliseconds > 0)
            {
                // Split at the next event. In particular a large frame that crosses midnight
                // must not charge both days' work to the departing customer's shift.
                int old = VisitTime;
                bool visiting = Customer != BuyerStep.None;
                if (visiting && old >= Visit && Checkout()) { changed = true; continue; }
                if (visiting && old >= Visit && ShortenWait()) { changed = true; continue; }
                int dt = NextKitchenEvent(milliseconds);
                if (visiting && old < Visit) dt = Math.Min(dt, (old < 0 ? 0 : Visit) - old);
                else if (visiting && Continuous)
                {
                    int next = old < Visit + TillDelay ? Visit + TillDelay : Visit + Patience;
                    dt = Math.Min(dt, next - old);
                }
                if (visiting && (old < Visit || Continuous)) book.visitTime += dt;
                milliseconds -= dt;
                pulse?.Advance(dt);
                DeliverPost(dt);
                changed |= AdvanceKitchen(dt);
                if (old < 0 && VisitTime == 0)
                {
                    book.dining.handoff = 0;
                    if (Continuous && Completed == Guests) RollDay();
                    changed = true;
                }
                if (Customer == BuyerStep.Waiting)
                {
                    if (Checkout()) changed = true;
                    else if (VisitTime == Visit + Patience) { LetGo(); changed = true; }
                }
            }
            return changed;
        }

        public bool Close()
        {
            if (!CanClose) return false;
            book.hours = ShopHours.Closed;
            book.hint = Bread.None;
            book.bowl = default;
            return true;
        }
        public bool Tomorrow()
        {
            if (Hours != ShopHours.Closed) return false;
            // The closing stock is given to neighbours. Its ingredient cost was already paid.
            RollDay();
            book.hours = ShopHours.Preparing;
            Array.Clear(book.stock, 0, book.stock.Length);
            Array.Clear(book.made, 0, book.made.Length);
            SetPlan((NextBake() ?? Featured).Id);
            return true;
        }

        public bool Owns(FitOut item) => item == FitOut.Tables ? Tables == 4 :
            item == FitOut.SideOven ? book.dining.sideOven : (uint)item <= (uint)FitOut.Oven ?
            (book.equipment & (1 << (int)item)) != 0 : item == FitOut.Floor ? FloorLevel > 0 :
            item == FitOut.Staff ? Staff > 0 : item == FitOut.Branch && Branches > 0;
        public static int UpgradePrice(FitOut item) => item == FitOut.Showcase ? 45 : item == FitOut.Mixer ? 90 : 150;
        bool CanInvest(int price) => CanManage && Step == BakeStep.Empty && Cash >= price;
        public bool Improve(FitOut item)
        {
            if (!Buy(item)) return false;
            if (TrackedProject == item) book.investment = 0;
            return true;
        }

        bool Buy(FitOut item)
        {
            if (item == FitOut.Tables || item == FitOut.SideOven) return Install(item);
            if (item >= FitOut.Floor) return Expand(item);
            if ((uint)item > (uint)FitOut.Oven || Owns(item) || !CanInvest(UpgradePrice(item))) return false;
            book.equipment |= 1 << (int)item;
            book.cash -= UpgradePrice(item);
            book.purchases += UpgradePrice(item);
            if (Sample && InBowl==0) SetPlan(Bread.Cheese);
            return true;
        }
        public bool Learn(Bread id)
        {
            var r = Recipe.Get(id);
            if (r == null || r.Hidden || Available(id) || !CanInvest(r.UnlockCost)) return false;
            KeepTicket();
            book.unlocked |= Bit(id);
            book.cash -= r.UnlockCost;
            book.purchases += r.UnlockCost;
            if (Sample && InBowl==0) SetPlan(Bread.Cheese);
            return true;
        }

        // Validate before mutating or replacing a save. Corrupt or newer books must not be
        // overwritten by a fresh game, and a persisted departure must never cause a second sale.
        public static bool TryRestore(ShopBook record, out BakeryBusiness restored)
        {
            restored = null;
            if (record?.version == 1) record = ImportV1(record);
            if (record == null || record.version != ShopBook.Version || record.day < 1 || record.day > MaxDay ||
                record.regulars < 0 || record.regulars > 4 || record.equipment < 0 || record.equipment > 7 ||
                (record.unlocked & ~(Bit(Bread.Melon) | Bit(Bread.Baguette) | Bit(Bread.Donut) | Bit(Bread.Cake))) != 0 || (record.known & ~1022) != 0 ||
                !HasRows(record, ShopMenu.Slots) || record.covered?.Length != ShopMenu.Slots ||
                record.team?.Length != 2 || record.previousOvens?.Length != 2 || !record.bowl.Valid ||
                (uint)record.hours > (uint)ShopHours.Closed || (uint)record.step > (uint)BakeStep.OnTray)
                return false;
            var store = new BakeryBusiness(record);
            if (!store.ValidTransfer() || !store.ValidExpansion() || !store.ValidPolicy() ||
                !store.ValidMission() || !store.ValidReturn() || !store.ValidDining() || !store.ValidVisits() ||
                !store.ValidInvestment() || !store.ValidChange()) return false;
            if (record.hint != Bread.None &&
                (record.hours == ShopHours.Closed || !store.Undiscovered(record.hint))) return false;
            if (!store.Known(record.featured) || !store.Known(record.pinned) ||
                record.portions < 1 || record.portions > store.BatchLimit ||
                record.cash < 0 || record.cash > MaxCash || record.opening < 0 || record.opening > MaxCash ||
                record.materials < 0 || record.sales < 0 || record.purchases < 0 ||
                (long)record.opening + record.sales + record.missionGold + record.visitGold + record.transferredGold -
                    record.materials - record.purchases != record.cash ||
                record.completed < 0 || record.completed > store.Guests ||
                record.missed < 0 || record.missed > record.completed ||
                record.priceLosses < 0 || record.priceLosses > record.missed ||
                record.substituted < 0 || record.substituted > store.Served ||
                record.visitTime < -Exit || record.visitTime > Visit + (store.Continuous ? Patience - 1 : 0) ||
                (record.completed == store.Guests && record.visitTime > 0) ||
                (record.completed == 0 && record.visitTime < 0) ||
                (record.lastSale == Bread.None ? record.lastPrice != 0 :
                 !store.Known(record.lastSale) || record.lastPrice < 1 || record.sold[(int)record.lastSale] == 0) ||
                (record.hours != ShopHours.Open && record.visitTime != 0) ||
                (record.hours == ShopHours.Preparing && record.completed != 0) ||
                (record.hours == ShopHours.Closed && (record.completed != store.Guests || record.step != BakeStep.Empty)))
                return false;
            if (record.step == BakeStep.Empty)
            {
                if (record.batch != Bread.None || record.count != 0 || record.remaining != 0 || record.batchTime != 0)
                    return false;
            }
            else
            {
                if (!store.Known(record.batch) || record.count < 1 || record.count > store.BatchLimit) return false;
                int duration = (int)record.step < (int)BakeStep.InOven ? 0 : store.Seconds(store.Batch) * 1000;
                bool ticking = record.step == BakeStep.Kneading || record.step == BakeStep.InOven;
                if (record.batchTime != duration || record.remaining < 0 || ticking != (record.remaining > 0) ||
                    record.remaining > (record.step == BakeStep.Kneading ? KneadTime : duration))
                    return false;
            }
            int revenue=0, ingredients=0;
            for (int i = 0; i < record.stock.Length; i++)
            {
                if ((i == 0 && (record.stock[i] != 0 || record.sold[i] != 0 || record.price[i] != 0)) ||
                    record.price[i] < -1 || record.price[i] > 1 ||
                    (uint)record.stock[i] > store.Capacity || (uint)record.sold[i] > store.Guests + store.Shipped ||
                    record.covered[i] < 0 ||
                    record.made[i] != record.stock[i] + record.sold[i] ||
                    (record.made[i] != 0 && !store.Known((Bread)i))) return false;
                if (i==0)
                {
                    if (record.takings[i]!=0 || record.covered[i]!=0) return false;
                    continue;
                }
                var id=(Bread)i;
                int outlet = store.OutletCount(id);
                int counter = record.sold[i] - outlet;
                int cups=store.Cups(id);
                long breadRevenue=(long)record.takings[i]-cups*MilkPrice(id)-store.OutletRevenue(id);
                if (counter < cups || breadRevenue < (counter-cups)*TagPrice(id,70) + cups*Quote(id,0) ||
                    breadRevenue > counter*TagPrice(id,160) + Math.Min(counter,store.Report.tips) +
                        Math.Min(3*counter,store.Report.neighbour) +
                        2*Math.Min(counter-cups,store.Report.bouquets) + 3*Math.Min(cups,store.Report.teas)) return false;
                int spent=store.Spent(id);
                if (spent<0) return false;
                ingredients+=spent;
                revenue+=record.takings[i];
            }
            if (store.Space < 0 || store.Served + store.Shipped != store.UnitsSold ||
                record.sales!=revenue || record.materials!=ingredients) return false;
            restored = new BakeryBusiness(record.Copy());
            return true;
        }
    }
}
