using System;

namespace CheeseCat
{
    public enum ShopHours { Preparing, Open, Closed }
    public enum BakeStep { Empty, Kneading, Dough, InOven, Ready, OnTray }
    public enum FitOut { Showcase, Mixer, Oven, Floor, Staff, Branch }
    public enum BuyerStep { None, Entering, Looking, Waiting, Leaving }
    public enum BakeProblem { None, Busy, NoRecipe, Locked, Full, Supplies }
    public enum Forecast { Sunny, Rain, Chilly }

    [Serializable]
    public struct OvenLoad
    {
        public Bread bread;
        public int count, left, duration, age;
        public bool Empty => bread == Bread.None;
        public bool Ready => !Empty && left == 0;
        public bool Golden => Ready && age < BakeryBusiness.GoldenMs;
    }

    [Serializable]
    public sealed class ShopBook
    {
        public const int Version = 5;
        public OwnerLedger ledger=new OwnerLedger();
        // The first day played with the calendar, the patrons and the season book.
        public int since = 1;
        public int version = Version, day = 1, cash = BakeryBusiness.StartingCash, opening = BakeryBusiness.StartingCash;
        public int equipment, unlocked, known, regulars;
        public int materials, sales, purchases, completed, missed, substituted, priceLosses;
        public int[] stock = Row(), price = Row(), made = Row(), sold = Row(), takings = Row();
        public ShopHours hours;
        public BakeStep step;
        public Mix bowl;
        public Bread featured = Bread.Loaf, pinned = Bread.Loaf, batch, lastSale, hint;
        public int portions = 3, count, remaining, batchTime, visitTime, lastPrice;
        public bool assisted;

        // The book distinguishes money spent on provisions from the cost of bread made.
        public int elapsed, ordered, openingPantry, snacks, goldenSales, premium;
        public int floor, staff, branches, station, park, stationSales, parkSales, clerkSales, deliveries;
        public TableTicket window, garden, corner;
        public int tableTrip;
        public bool collected, addSnack;
        public OvenLoad delivery;
        public int helperReturn;
        public bool expanded, widened, trayGolden, lastGolden;
        public int[] packs = Row(), golden = Row(), soldGolden = Row();
        public OvenLoad[] ovens = new OvenLoad[2];
        // V1 receipts keep the price and cost already posted before the update.
        public int[] carriedCost = Row(), carriedRevenue = Row(), carriedSales = Row();
        static int[] Row() => new int[BakeryMenu.Slots];
        public ShopBook Copy()
        {
            var copy = (ShopBook)MemberwiseClone();
            copy.ledger=version>=4 ? ledger.Copy() : new OwnerLedger();
            copy.stock = (int[])stock.Clone();
            copy.price = (int[])price.Clone();
            copy.made = (int[])made.Clone();
            copy.sold = (int[])sold.Clone();
            copy.takings = (int[])takings.Clone();
            copy.packs = (int[])packs.Clone();
            copy.golden = (int[])golden.Clone();
            copy.soldGolden = (int[])soldGolden.Clone();
            copy.carriedCost = (int[])carriedCost.Clone();
            copy.carriedRevenue = (int[])carriedRevenue.Clone();
            copy.carriedSales = (int[])carriedSales.Clone();
            copy.ovens = (OvenLoad[])ovens.Clone();
            return copy;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public const int StartingCash = 500, ServiceMs = 150000, GoldenMs = 2000, MaxPacks = 30;
        public const int KneadTime = 1500, Arrival = 1920, Inspect = 1080, Exit = 2120;
        public const int Visit = Arrival + Inspect, Restock = 360;
        const int MaxCash = 999999999;
        readonly ShopBook book;
        public BakeryBusiness() : this(new ShopBook()) {}
        BakeryBusiness(ShopBook data) { book = data; }
        public ShopBook Snapshot() => book.Copy();

        public int Day => book.day;
        public int Cash => book.cash;
        public int Opening => book.opening;
        public int Materials => book.materials;
        public int Ordered => book.ordered;
        public int Sales => book.sales;
        public int Profit => Sales + Extras - Materials - WasteCost - Wages;
        public int Purchases => book.purchases;
        public int Regulars => book.regulars;
        public int Completed => book.completed;
        public int Missed => book.missed;
        public int PriceLosses => book.priceLosses;
        public int Substituted => book.substituted;
        public int Served => Completed - Missed - GoneBefore(Completed);
        // An extension bought tonight brings its two guests tomorrow. Today's receipt keeps its count.
        public int Guests => 15 + Regulars + 2*(FloorLevel-(book.widened ? 1 : 0)) + Referred;
        public int Elapsed => book.elapsed;
        public int TimeLeft => ServiceMs - Elapsed;
        public ShopHours Hours => book.hours;
        public Mix Bowl => book.bowl;
        public int InBowl => Bowl.flour + Bowl.milk + Bowl.egg;
        public Recipe MixResult => BakeryMenu.Match(Bowl);
        public Recipe Pinned => BakeryMenu.Get(book.pinned);
        public Recipe Trial => BakeryMenu.Get(book.hint);
        public Recipe Target => Trial ?? Pinned;
        public Recipe Featured => BakeryMenu.Get(book.featured);
        public int Portions => book.portions;
        public int OvenCount => Owns(FitOut.Oven) ? 2 : 1;
        public OvenLoad Oven(int index) => book.ovens[index];
        public int FreeOven => Oven(0).Empty ? 0 : OvenCount==2 && Oven(1).Empty ? 1 : -1;
        // Reach the first finished tray first; when both are baking, follow the next bell.
        public int Focus
        {
            get
            {
                var a = Oven(0);
                var b = Oven(1);
                if (b.Empty) return a.Empty ? -1 : 0;
                if (a.Empty) return 1;
                if (a.Golden!=b.Golden) return a.Golden ? 0 : 1;
                return a.left-a.age <= b.left-b.age ? 0 : 1;
            }
        }
        public bool HandsFree => book.step == BakeStep.Empty;
        public BakeStep Step => !HandsFree ? book.step : Focus<0 ? BakeStep.Empty :
            Oven(Focus).Ready ? BakeStep.Ready : BakeStep.InOven;
        public Recipe Batch => BakeryMenu.Get(HandsFree && Focus>=0 ? Oven(Focus).bread : book.batch);
        public int Remaining => HandsFree && Focus>=0 ? Oven(Focus).left : book.remaining;
        public int BatchTime => HandsFree && Focus>=0 ? Oven(Focus).duration : 0;
        public int Count => HandsFree && Focus>=0 ? Oven(Focus).count : book.count;
        public int InProgress => book.count + Oven(0).count + Oven(1).count + Delivery.count;
        public bool TrayGolden => book.trayGolden;
        public bool LastGolden => book.lastGolden;
        public int GoldenSales => book.goldenSales;
        public int Premium => book.premium;
        public bool Serving => Hours==ShopHours.Open && (Completed<Guests || HasDispatchesLeft || HasTablesLeft);
        public bool CanMix => Hours != ShopHours.Closed && (Hours == ShopHours.Preparing || Serving) && HandsFree;
        public bool CanOpen => Hours == ShopHours.Preparing && (TotalPacks>0 || Sample || OnDisplay+InProgress>0);
        public int Capacity => Owns(FitOut.Showcase) ? 10 : 6;
        public int BatchLimit => Owns(FitOut.Mixer) ? 5 : 3;
        public int Space => Capacity - OnDisplay - InProgress;
        public int OnDisplay => Sum(book.stock);
        public int UnitsSold => Sum(book.sold);
        public int TotalPacks => BasketYield();
        public int Snacks => book.snacks;
        public int TodaySnacks => Hours==ShopHours.Closed ? Sum(book.made)-UnitsSold : 0;
        public bool Expanded => book.expanded;
        public int Packs(Bread id) => AvailablePieces(id);
        public int Stock(Bread bread) => book.stock[(int)bread];
        public int GoldenStock(Bread id) => book.golden[(int)id];
        public int Sold(Bread bread) => book.sold[(int)bread];
        public int Made(Bread bread) => book.made[(int)bread];
        public int Revenue(Bread bread) => book.takings[(int)bread];
        public int Reserved(Bread id)
        {
            int n = Stock(id) + (book.batch==id ? book.count : 0);
            for (int i=0; i<OvenCount; i++) if (Oven(i).bread==id) n+=Oven(i).count;
            if (Delivery.bread==id) n+=Delivery.count;
            return n;
        }

        public int Spent(Bread id)
        {
            int paid = Made(id) + Reserved(id) - Stock(id);
            if (id==Bread.Loaf && book.assisted) paid--;
            return paid * BakeryMenu.Cost(id) - book.carriedCost[(int)id];
        }

        static int Sum(int[] values)
        {
            int total = 0;
            for (int i=1; i<values.Length; i++) total+=values[i];
            return total;
        }

        public int PriceLevel(Bread id) => book.price[(int)id];
        public int Price(Bread id) => Quote(id,PriceLevel(id));
        public static int Quote(Bread id, int tier)
        {
            int regular = BakeryMenu.Get(id).Price;
            return (regular * (tier < 0 ? 80 : tier > 0 ? 120 : 100) + 50) / 100;
        }
        public static int GoldenPrice(int price) => (price*5+2)/4;
        public static int BudgetTier(Bread id, int budget) =>
            budget >= Quote(id, 1) ? 1 : budget >= Quote(id, 0) ? 0 : -1;

        public int Cost(Recipe recipe) => BakeryMenu.Cost(recipe.Id);
        public int Seconds(Recipe recipe) => BakeryMenu.Get(recipe.Id).Seconds;
        static int Bit(Bread id) => 1 << (int)id;
        public bool Available(Bread id)
        {
            Recipe r = BakeryMenu.Get(id);
            return r != null && (r.UnlockCost==0 || (book.unlocked & Bit(r.Menu))!=0);
        }
        public bool Known(Bread id) => Available(id) && (!BakeryMenu.Get(id).Hidden || (book.known & Bit(id)) != 0);
        bool Undiscovered(Bread id) => Available(id) && BakeryMenu.Get(id).Hidden && !Known(id);

        // The weather and the trend change demand independently of the sign.
        // Set the first tray from the sign; groups make the value of batch size visible.
        public Forecast Weather => (Forecast)((Day-1)%3);
        public Bread WeatherBread => Weather==Forecast.Sunny ? Bread.Loaf :
            Weather==Forecast.Rain ? Bread.Croissant : Bread.Cheese;
        public Bread Trend
        {
            get
            {
                int offset = (Day-1)/3%2==0 ? 1 : 2;
                return Staple(((int)Weather+offset)%3);
            }
        }
        static Bread Staple(int i) => i==0 ? Bread.Loaf : i==1 ? Bread.Croissant : Bread.Cheese;
        Bread Third => Staple(3-(int)Weather-(Trend==Bread.Loaf ? 0 : Trend==Bread.Croissant ? 1 : 2));
        public Bread Request(int index) => Request(index,Bread.None,0);
        // With one tag changed on trial, for the price editor.
        Bread Request(int index,Bread changed,int tier)
        {
            if (index<0 || index>=Guests) return Bread.None;
            if (EventVisit(index)) return EventBread;
            if (index>=15) return Profile(index).favourite;
            if (index<3) return Featured.Id;
            if (index<6) return Trend;
            if (index<12) return ComparesPrices(index) ? Cheapest(Usual(index),changed,tier) : Usual(index);
            if (index==12) return Trend;
            if (index==13) return WeatherBread;
            return Featured.Id;
        }

        public int Budget(int index)
        {
            var id = Request(index);
            if (id == Bread.None) return 0;
            return Wallet(index,id);
        }

        public int Demand(Bread bread, bool affordable = false)
        {
            int result = 0;
            for (int i=Completed; i<Guests; i++)
                if (!Gone(i) && Request(i)==bread && (!affordable || Budget(i)>=Price(bread))) result+=OrderSize(i);
            return result;
        }

        public int TargetProfit => 150 + Regulars * 50;
        public bool Goal(int index) => index==0 ? UnitsSold>=1 :
            index==1 ? Sold(Trend)>=2 : index==2 && Profit>=TargetProfit;
        public int Goals => (Goal(0)?1:0)+(Goal(1)?1:0)+(Goal(2)?1:0);
        public int NextRegulars => Math.Min(4,Regulars+(Goals==3 ? 1 : 0));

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
            if (Hours != ShopHours.Preparing || !Known(id)) return false;
            book.featured = id;
            if (Step == BakeStep.Empty && InBowl == 0) SetPlan(id);
            return true;
        }
        public bool SetPrice(Bread id, int tier)
        {
            if (!Known(id) || tier < -1 || tier > 1 || Hours == ShopHours.Closed) return false;
            book.price[(int)id] = tier;
            if (Wanted==id && !Overpriced) Ledger.priceWait=0;
            return true;
        }

        // Price and validate the whole order before taking any money. An unused pack
        // keeps its original value overnight; fetching ingredients never buys a pack.
        public bool CanOrder(Bread id) => Hours!=ShopHours.Closed && (Known(id) || Trial?.Id==id);
        public int BasketCost(int[] order)
        {
            if (order?.Length!=BakeryMenu.Slots || order[0]!=0 || Hours==ShopHours.Closed) return -1;
            int amount=0,special=0;
            for (int i=1; i<order.Length; i++)
            {
                var id=(Bread)i;
                if (order[i]==0) continue;
                if (!CanOrder(id) || order[i]<0 || order[i]>MaxPacks-book.packs[i]) return -1;
                amount+=order[i]*BakeryMenu.Cost(id);
                if (MarketSlot>=0) special+=order[i]*IngredientStock.Need(id,MarketSlot);
            }
            return FitsStorage(order) ? amount+Adjustment(MarketSlot,special) : -1;
        }

        public bool Buy(int[] order) => Buy(order,true);

        // Restocking from a paused mixing sheet must not retarget an in-flight recipe.
        internal bool Buy(int[] order,bool suggest)
        {
            int cost=BasketCost(order);
            if (cost<=0 || cost>Cash) return false;
            for (int i=1; i<order.Length; i++)
            {
                if (order[i]==0) continue;
                book.ordered+=order[i]*BakeryMenu.Cost((Bread)i);
                DepositKit((Bread)i,order[i]);
            }
            book.cash-=cost;
            if (!suggest) return true;
            if (InBowl==0 && Trial==null && HandsFree && Packs(Pinned.Id)==0)
            {
                // A different first bread is a valid bet. Put it on the sign so
                // the first guest actually wants the loaf the owner just chose.
                var next=NextBake();
                if (next==null)
                    for (int i=1;i<order.Length;i++)
                        if(order[i]>0 && Known((Bread)i)) { next=BakeryMenu.Get((Bread)i); break; }
                if (next!=null)
                {
                    if (Hours==ShopHours.Preparing && OnDisplay==0) book.featured=next.Id;
                    SetPlan(next.Id);
                }
            }
            else if (InBowl==0 && Trial==null && HandsFree)
                SetPlan(Pinned.Id);
            return true;
        }

        public Recipe NextBake()
        {
            // Count unfilled tickets in arrival order. Three loaves already in
            // the oven cover the first three buyers even if eight want one today.
            for (int i=Completed; i<Guests; i++)
            {
                Bread request=Request(i);
                if (Gone(i) || Packs(request)==0) continue;
                int covered=Reserved(request);
                for(int j=Completed;j<i;j++)
                    if (!Gone(j) && Request(j)==request) covered-=OrderSize(j);
                if (covered<OrderSize(i)) return BakeryMenu.Get(request);
            }
            for(int i=0;i<Branches;i++)
            {
                var id=BranchBread(i);
                if (Packs(id)>0 && Dispatches(i)+Reserved(id)<BranchLimit(i)) return BakeryMenu.Get(id);
            }
            return Sample ? BakeryMenu.Get(Bread.Loaf) : null;
        }

        public bool SetPlan(Bread id)
        {
            if (!Mark(id)) return false;
            int need = Demand(id) - Reserved(id);
            if (need<=0)
                for(int i=0;i<Branches;i++)
                    if (BranchBread(i)==id) need+=BranchLimit(i)-Dispatches(i);
            int n = Math.Min(need>0 ? need : 1,Math.Min(Space,BatchLimit));
            if (Packs(id)>0) n=Math.Min(n,Packs(id));
            if (Sample && id==Bread.Loaf) n=1;
            return SetPortions(Math.Max(1,n));
        }

        public bool Add(Ingredient type) => CanMix && book.bowl.Change(type,1);
        public bool ReturnOne(Ingredient type) => Hours!=ShopHours.Closed && book.bowl.Change(type,-1);
        public bool ReturnIngredients()
        {
            if (Hours == ShopHours.Closed || InBowl == 0) return false;
            book.bowl = default;
            return true;
        }
        public bool SetPortions(int n)
        {
            if (Hours == ShopHours.Closed || n<1 || n>BatchLimit) return false;
            book.portions=n;
            return true;
        }

        // A sample can always restart an empty shop. It is bread, never a cash grant.
        public bool Sample => !book.assisted && Hours!=ShopHours.Closed && OnDisplay+InProgress+TotalPacks==0 &&
            Cash < KitPrice(Bread.Loaf) && Completed < Guests;
        public bool FreePortion(Bread id, int n) => Sample && id==Bread.Loaf && n==1;
        public bool UsingSample => MixResult!=null && FreePortion(MixResult.Id,Portions);
        public bool Supplied(Bread id,int n) => n>0 && (Packs(id)>=n || FreePortion(id,n));
        public int Bill => MixResult==null || UsingSample ? 0 : Cost(MixResult)*Portions;
        public BakeProblem Problem
        {
            get
            {
                if (!HandsFree || FreeOven<0 || !Serving) return BakeProblem.Busy;
                if (MixResult==null || Trial!=null && MixResult!=Trial) return BakeProblem.NoRecipe;
                if (!Available(MixResult.Id)) return BakeProblem.Locked;
                if (Portions>Space) return BakeProblem.Full;
                if (!Supplied(MixResult.Id,Portions)) return BakeProblem.Supplies;
                return BakeProblem.None;
            }
        }
        public bool Knead()
        {
            if (Problem!=BakeProblem.None) return false;
            var recipe=MixResult;
            book.materials+=Bill;
            if (UsingSample) book.assisted=true;
            else Consume(recipe.Id,Portions);
            book.batch=recipe.Id;
            book.known|=Bit(recipe.Id);
            book.hint=Bread.None;
            book.bowl=default;
            book.count=Portions;
            book.step=BakeStep.Kneading;
            book.remaining=MixingTime;
            Effort(Baker,5);
            return true;
        }

        void ClearHands()
        {
            book.step=BakeStep.Empty;
            book.tableTrip=0;
            book.addSnack=book.collected=false;
            book.batch=Bread.None;
            book.trayGolden=false;
            book.remaining=book.count=0;
        }
        void Heat(int slot,Bread id,int n)
        {
            int duration=BakeryMenu.Get(id).Seconds*1000;
            if (OvenTrouble) duration=SlowBake(duration);
            book.ovens[slot]=new OvenLoad { bread=id, count=n, left=duration, duration=duration };
        }

        public bool UseOven(int picked=-1, int tapped=-1)
        {
            if (Hours!=ShopHours.Open) return false;
            if (Step==BakeStep.Dough)
            {
                int slot=FreeOven;
                if (slot<0) return false;
                Heat(slot,book.batch,book.count);
                ClearHands();
                var next=NextBake();
                if (next!=null && InBowl==0) SetPlan(next.Id);
                return true;
            }
            if (Step!=BakeStep.Ready) return false;
            int which=picked<0 ? Focus : picked;
            if (which>=OvenCount || !Oven(which).Ready) return false;
            var load=Oven(which);
            book.batch=load.bread;
            book.count=load.count;
            book.step=BakeStep.OnTray;
            // Reward the tap, independent of walking distance. An early
            // queued visit still gets ordinary bread without any loss.
            int delay=tapped-(Elapsed-load.age);
            book.trayGolden=tapped>=0 && tapped<=Elapsed && delay>=0 && delay<GoldenMs;
            book.ovens[which]=default;
            return true;
        }
        public bool Display()
        {
            if (Step!=BakeStep.OnTray || TableRun>=0) return false;
            PutOnShelf(book.batch,Count,book.trayGolden);
            ClearHands();
            if (InBowl==0 && Trial==null && Packs(Pinned.Id)==0)
            {
                var next=NextBake();
                if (next!=null) SetPlan(next.Id);
            }
            return true;
        }

        void PutOnShelf(Bread id,int n,bool golden)
        {
            // The guest looks up again as soon as the whole order is there.
            if (Wanted==id && !OrderReady && Stock(id)+n>=OrderSize(Completed) && VisitTime>VisitMs-Restock)
            {
                book.visitTime=VisitMs-Restock;
                Ledger.priceWait=0;
            }
            book.stock[(int)id]+=n;
            book.made[(int)id]+=n;
            if (golden) book.golden[(int)id]+=n;
        }

        public int VisitTime => book.visitTime;
        public Bread LastSale => book.lastSale;
        public int LastPrice => book.lastPrice;
        public BuyerStep Customer => Hours!=ShopHours.Open ? BuyerStep.None :
            VisitTime<0 ? BuyerStep.Leaving : Completed==Guests || UntilNextGuest>0 ? BuyerStep.None :
            VisitTime<Arrival ? BuyerStep.Entering : VisitTime<VisitMs ? BuyerStep.Looking : BuyerStep.Waiting;
        public Bread Wanted => Customer==BuyerStep.None || Customer==BuyerStep.Leaving ? Bread.None : Request(Completed);
        public int Limit => Wanted==Bread.None ? 0 : Budget(Completed);
        public bool CanOffer(Bread id) => Customer==BuyerStep.Waiting && Known(id) && Price(id)<=Limit &&
            (id==Wanted ? OrderReady : Stock(id)>0 && !Choosy(Completed));

        public bool Open()
        {
            if (!CanOpen) return false;
            if (Sample) { book.featured=Bread.Loaf; SetPlan(Bread.Loaf); }
            PostTags();
            book.hours=ShopHours.Open;
            return true;
        }

        // The customer pays the agreed price. Freshness is a separate 25% premium,
        // never a reason to turn away a buyer who can afford the price on the tag.
        int Sell(Bread id,int price)
        {
            int i=(int)id;
            book.stock[i]--;
            book.sold[i]++;
            int paid=price;
            if (GoldenStock(id)>0)
            {
                book.golden[i]--;
                book.soldGolden[i]++;
                book.goldenSales++;
                paid=GoldenPrice(price);
                book.premium+=paid-price;
            }
            book.takings[i]+=paid;
            book.cash+=paid;
            book.sales+=paid;
            return paid;
        }

        public bool Offer(Bread id)
        {
            if (!CanOffer(id)) return false;
            return AtRegister(id,Price(id));
        }
        bool AtRegister(Bread id,int price)
        {
            if (id!=Wanted) book.substituted++;
            int pieces=OrderSize(Completed),paid=0,fresh=0;
            for(int i=0;i<pieces;i++)
            {
                if (GoldenStock(id)>0) fresh++;
                paid+=Sell(id,price);
            }
            book.lastSale=id;
            book.lastGolden=fresh>0;
            book.lastPrice=paid;
            CounterRating(id,price,fresh==pieces,paid);
            NextVisit();
            book.visitTime=-Exit;
            return true;
        }
        // The clerk meets a smaller budget, from the second week by one step below
        // the tag at most. A high tag costs customers with or without a clerk.
        int ClerkQuote => ClerkPrice(Wanted,PriceLevel(Wanted),Limit);
        int ClerkPrice(Bread id,int tag,int wallet)
        {
            int tier=BudgetTier(id,wallet);
            if (Seasoned) tier=Math.Max(tier,tag-1);
            return Math.Min(Quote(id,tag),Quote(id,tier));
        }
        bool SellToVisitor()
        {
            if (Cashier<0 || !OrderReady) return Offer(Wanted);
            // Match this guest only. Never silently edit tomorrow's price tag.
            int quote=ClerkQuote;
            if (quote>Limit) return false;
            book.clerkSales++;
            Effort(Cashier,4);
            return AtRegister(Wanted,quote);
        }
        public bool LetGo()
        {
            if (Customer!=BuyerStep.Waiting) return false;
            if (OrderReady && Overpriced) book.priceLosses++;
            Rate(Overpriced ? 20 : 35);
            Remember(Completed,false);
            book.missed++;
            NextVisit();
            book.lastSale=Bread.None;
            book.lastGolden=false;
            book.lastPrice=0;
            book.visitTime=-Exit;
            return true;
        }

        // Simulation time advances only with the shop open and the floor active.
        // Split at closing time so a long frame cannot produce an extra sale.
        public bool Advance(int milliseconds)
        {
            if (milliseconds<=0 || Hours!=ShopHours.Open) return false;
            int remaining=Math.Min(milliseconds,TimeLeft);
            bool changed=false;
            while (remaining>0)
            {
                // An assistant cannot start before a bell or stock the shelf
                // retroactively. Split at actual boundaries, including long frames.
                int dt=remaining;
                if (Runner>=0)
                {
                    if (!Delivery.Empty) dt=Math.Min(dt,Delivery.left);
                    if (HelperReturn>0) dt=Math.Min(dt,HelperReturn);
                    for (int i=0;i<OvenCount;i++)
                    {
                        var pan=Oven(i);
                        if (pan.Empty) continue;
                        int untilPickup=pan.left+GoldenMs-pan.age;
                        if (untilPickup>0) dt=Math.Min(dt,untilPickup);
                    }
                }
                if (AdvanceSlice(dt)) changed=true;
                remaining-=dt;
            }
            return changed;
        }

        bool AdvanceSlice(int dt)
        {
            bool changed=false;
            book.elapsed+=dt;
            WorkFor(dt);
            if (TurnTables()) changed=true;
            if (book.step==BakeStep.Kneading)
            {
                book.remaining=Math.Max(0,book.remaining-dt);
                if (book.remaining==0) { book.step=BakeStep.Dough; changed=true; }
            }
            for(int i=0; i<OvenCount; i++)
            {
                var load=Oven(i);
                if (load.Empty) continue;
                int baked=Math.Min(dt,load.left);
                bool fresh=load.Golden;
                load.left-=baked;
                load.age+=dt-baked;
                if (baked>0 && load.Ready || fresh!=load.Golden) changed=true;
                book.ovens[i]=load;
            }
            int elapsed=dt;
            // Process arrivals at their actual point in this frame. A long
            // update cannot sell to someone before their booked visit.
            while (dt>0 && (VisitTime<0 || Completed<Guests))
            {
                int old=VisitTime;
                if (old>=0 && Elapsed-dt<DoorTime(Completed))
                {
                    dt=Math.Max(0,Elapsed-DoorTime(Completed));
                    if (dt==0) break;
                }
                int t=Math.Min(dt,(old<0 ? 0 : VisitMs)-old);
                if (StandInLine(Elapsed-dt,t,old<0)) changed=true;
                book.visitTime+=t;
                dt-=t;
                if (old<0 && VisitTime==0) { StepUp(Elapsed-dt); changed=true; continue; }
                if (VisitTime<VisitMs) continue;
                if (Cashier>=0 && OrderReady && Waited<TillDelay)
                {
                    int checking=Math.Min(dt,TillDelay-Waited);
                    if (StandInLine(Elapsed-dt,checking,false)) changed=true;
                    dt-=checking;
                    Ledger.waited+=checking;
                    if (Waited<TillDelay) break;
                }
                if (!SellToVisitor())
                {
                    bool late=Impatient;
                    if (Negotiating)
                    {
                        int reply=Math.Min(dt,NegotiationLeft);
                        if (StandInLine(Elapsed-dt,reply,false)) changed=true;
                        Ledger.waited+=reply;
                        Ledger.priceWait+=reply;
                        dt-=reply;
                        if (NegotiationLeft==0)
                        {
                            // Finish the walk to the exit within this same step
                            // when resuming a long frame, just as on a sale.
                            LetGo();
                            changed=true;
                            continue;
                        }
                    }
                    else if (WillLeave)
                    {
                        int left=LeavesIn,wait=Math.Min(dt,left);
                        if (StandInLine(Elapsed-dt,wait,false)) changed=true;
                        Ledger.waited+=wait;
                        Ledger.priceWait=0;
                        dt-=wait;
                        if (wait==left)
                        {
                            LetGo();
                            changed=true;
                            continue;
                        }
                    }
                    else
                    {
                        if (StandInLine(Elapsed-dt,dt,false)) changed=true;
                        Ledger.waited+=dt;
                        Ledger.priceWait=0;
                    }
                    if (late!=Impatient) changed=true;
                    break;
                }
                changed=true;
            }
            if (Deliver(elapsed)) changed=true;
            if (TimeLeft==0) { Settle(); return true; }
            return changed;
        }

        void Settle()
        {
            // Finish paid dough after hours for the cats, never sell it. Unopened
            // packs stay in the pantry. This transition cannot run on a closed book.
            bool atCounter=Customer==BuyerStep.Waiting || Customer==BuyerStep.Looking && Waited>0;
            if (!Delivery.Empty) book.made[(int)Delivery.bread]+=Delivery.count;
            book.delivery=default;
            book.helperReturn=0;
            if (book.count>0) book.made[(int)book.batch]+=book.count;
            for(int i=0; i<OvenCount; i++)
            {
                var load=Oven(i);
                if (!load.Empty) book.made[(int)load.bread]+=load.count;
                book.ovens[i]=default;
            }
            ClearHands();
            book.hours=ShopHours.Closed;
            book.hint=Bread.None;
            book.bowl=default;
            book.visitTime=0;
            book.snacks+=TodaySnacks;
            CloseBooks(atCounter);
            Array.Clear(book.golden,0,book.golden.Length);
            Array.Clear(book.stock,0,book.stock.Length);
        }

        public bool Tomorrow()
        {
            if (Hours!=ShopHours.Closed) return false;
            book.regulars=NextRegulars;
            OpenBooks();
            book.day++;
            book.opening=Cash;
            book.openingPantry=PantryValue;
            book.hours=ShopHours.Preparing;
            book.elapsed=book.ordered=book.materials=book.purchases=book.sales=0;
            book.completed=book.missed=book.substituted=book.priceLosses=0;
            book.goldenSales=book.premium=0;
            book.window=book.garden=book.corner=default;
            book.station=book.park=book.stationSales=book.parkSales=book.clerkSales=book.deliveries=0;
            book.lastSale=Bread.None;
            book.lastPrice=0;
            book.assisted=book.expanded=book.widened=book.lastGolden=false;
            foreach(var row in new[] { book.sold,book.takings,book.made,book.carriedCost,
                book.carriedRevenue,book.carriedSales,book.soldGolden })
                Array.Clear(row,0,row.Length);
            book.featured=WeatherBread;
            // Plan the first visit around paid stock when the forecast tray
            // is out of reach. Include less common recipes and unused samples.
            if (Packs(Featured.Id)==0)
            {
                var next=NextBake();
                if (next!=null) book.featured=next.Id;
                else if (TotalPacks>0)
                {
                    // The only thing left may be a paid, undiscovered recipe.
                    // Point to its hint without revealing the bread on the sign.
                    foreach (var recipe in BakeryMenu.All)
                    {
                        if (Packs(recipe.Id)==0) continue;
                        if (Known(recipe.Id)) { book.featured=recipe.Id; break; }
                        if (Undiscovered(recipe.Id)) { FollowHint(recipe.Id); return true; }
                    }
                }
                else if (Cash<KitPrice(Featured.Id)) book.featured=Bread.Loaf;
            }
            SetPlan(Featured.Id);
            return true;
        }

        public int PantryValue
        {
            get
            {
                int total=0;
                for(int i=0;i<IngredientStock.Count;i++) total+=Inventory(i)*IngredientStock.Unit(i);
                return total;
            }
        }

        public bool Learn(Bread id)
        {
            var r=BakeryMenu.Get(id);
            if (r==null || r.Hidden || Available(id) || Hours!=ShopHours.Preparing ||
                Step!=BakeStep.Empty || Cash<r.UnlockCost) return false;
            book.unlocked|=Bit(id);
            book.cash-=r.UnlockCost;
            book.purchases+=r.UnlockCost;
            if (Sample && InBowl==0) SetPlan(Bread.Loaf);
            return true;
        }
    }
}
