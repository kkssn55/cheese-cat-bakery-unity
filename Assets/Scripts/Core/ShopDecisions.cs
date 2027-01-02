using System;
using System.Collections.Generic;

namespace CheeseCat
{
    [Serializable]
    public struct CounterReport
    {
        // At the counter only. Counts are actual outcomes, never attributed to an
        // unobserved alternative. An unstaffed till can miss for either reason.
        public int tooDear, empty, premium, discounted, tips, assists, neighbour, cups, drinks, bouquets, teas;
        public int StyleTips => 2*bouquets+3*teas;
        public int AllTips => tips+neighbour+StyleTips;

        // Most recent example per cause. Old saves contain only totals.
        // Remember yesterday's tag, even if the player immediately changes today's.
        public Bread priceMiss, stockMiss;
        public int refusedTag, refusedLimit;
    }

    // A read of the current book. Keep tags separate from payments (discounts,
    // sets, tips and delivery prices). Old v5 totals have no per-recipe sales
    // in this book and stay on the shop-wide transfer receipt.
    public readonly struct BreadSales
    {
        public readonly int Price, Counter, Shipped, Receipts, Stock, Orders;

        internal BreadSales(BakeryBusiness shop,Bread id)
        {
            Price=shop.Price(id);
            Shipped=shop.OutletCount(id);
            Counter=shop.Sold(id)-Shipped;
            Receipts=shop.Revenue(id);
            Stock=shop.Stock(id);
            Orders=shop.Demand(id);
        }
    }

    // A missed sale records the last example for a reason. Compare it with
    // orders still open now. A positive refill target can cover more than
    // one batch, so it isn't an upper bound on the number sold today.
    public readonly struct OrderReview
    {
        public readonly bool Tomorrow, Listed, CanRestart;
        public readonly int Requests, Buyers, Ready, Target;
        public int OverBudget => Requests-Buyers;
        public int Short => Math.Max(0,Buyers-Ready);

        internal OrderReview(BakeryBusiness counter,Bread id,bool tomorrow)
        {
            Tomorrow=tomorrow;
            Listed=counter.Listed(id);
            Requests=counter.Demand(id);
            Buyers=counter.Demand(id,true);
            Ready=counter.Reserved(id);
            Target=counter.Goal(id);
            CanRestart=counter.Automatic && Listed && Target==0 && Ready==0 && Buyers>0 &&
                counter.EstimateGoal(id,1).Batch>0;
        }
    }

    // A price preview includes paid dough, the oven and delivery in Ready.
    // Limits are for this recipe alone, not a promise about the cook's queue.
    public readonly struct PriceSupply
    {
        public readonly int Ready, FreeSpace, TrayLimit, Affordable, MissingGold, Target;
        public readonly bool FreeSample, Automatic;
        // A positive target limits the first refill, not the whole day.
        // A free sample is a separate manual request, even in automatic mode.
        public int Batch => Math.Min(FreeSpace,FreeSample ? 1 : Affordable);

        internal PriceSupply(int ready,int space,int limit,int affordable,int missingGold,bool sample,
            bool automatic,int target)
        {
            Ready=ready;
            FreeSpace=space;
            TrayLimit=limit;
            Affordable=affordable;
            MissingGold=missingGold;
            FreeSample=sample;
            Automatic=automatic;
            Target=target;
        }

        public int Short(int buyers) => Math.Max(0,buyers-Ready);
        public int ToTarget => Math.Max(0,Target-Ready);

        public int FirstTray(int buyers)
        {
            int quantity=Math.Min(Short(buyers),Batch);
            return Automatic && !FreeSample ? Math.Min(quantity,ToTarget) : quantity;
        }
    }

    public enum MenuChoice { Neither, Keep, Change }

    // A positive difference always favours the alternative. A yellow key may
    // recommend it only if the player gives up neither margin nor volume.
    public readonly struct SalesComparison
    {
        public readonly int Buyers, Margin, Receipts;
        public readonly bool Limited;
        public int Materials => Receipts-Margin;
        public bool MoreSalesForLessProfit => Buyers>0 && Margin<0;
        public MenuChoice Advantage => Prefer(Buyers,Margin);

        public SalesComparison(MenuEstimate current,MenuEstimate other,bool automatic)
        {
            Limited=automatic && (current.Uncovered>0 || other.Uncovered>0);
            Buyers=Limited ? other.Covered-current.Covered : other.Buyers-current.Buyers;
            Margin=Limited ? other.CoveredMargin-current.CoveredMargin : other.Margin-current.Margin;
            Receipts=Limited ? other.CoveredReceipts-current.CoveredReceipts : other.Receipts-current.Receipts;
        }

        internal static MenuChoice Prefer(int progress,int profit)
        {
            if (profit==0 && progress==0) return MenuChoice.Neither;
            if (profit>=0 && progress>=0) return MenuChoice.Change;
            if (profit<=0 && progress<=0) return MenuChoice.Keep;
            return MenuChoice.Neither;
        }
    }

    public readonly struct MenuEstimate
    {
        public readonly int Requests, Buyers, Receipts, Margin, Cups, StyleTips;
        // Demand ignores supply. Covered counts only buyers reachable without
        // starting a manual batch. This is a ceiling, not a sale guarantee:
        // time, wages, available cash, deliveries and shelf space may bind too.
        public readonly int Uncovered, UncoveredMargin, UncoveredReceipts, UncoveredStyleTips;
        public readonly Bread FirstMissing;
        public int Covered => Buyers-Uncovered;
        public int CoveredMargin => Margin-UncoveredMargin;
        public int CoveredReceipts => Receipts-UncoveredReceipts;
        public int CoveredMaterials => CoveredReceipts-CoveredMargin;
        public int CoveredStyleTips => StyleTips-UncoveredStyleTips;

        public MenuEstimate(int requests,int buyers,int receipts,int materials,int cups=0,int styleTips=0,
            int uncovered=0,int uncoveredMargin=0,Bread firstMissing=Bread.None,int uncoveredReceipts=0,
            int uncoveredStyleTips=0)
        {
            Uncovered=uncovered;
            UncoveredMargin=uncoveredMargin;
            UncoveredReceipts=uncoveredReceipts;
            UncoveredStyleTips=uncoveredStyleTips;
            FirstMissing=firstMissing;
            Cups=cups;
            StyleTips=styleTips;
            Requests=requests;
            Buyers=buyers;
            Receipts=receipts;
            Margin=receipts-materials;
        }
    }

    // Live service only. Acquisition/mission cash, a v5 transfer, offline service
    // and a cold start never appear as a sudden jump in the last minute's yield.
    internal sealed class MinuteLedger
    {
        readonly Queue<(long when,int amount)> events = new Queue<(long,int)>();
        long elapsed;
        public int Balance { get; private set; }

        internal void Record(int amount)
        {
            if (amount==0) return;
            events.Enqueue((elapsed,amount));
            Balance+=amount;
        }

        internal void Advance(int ms)
        {
            elapsed+=ms;
            while (events.Count>0 && elapsed-events.Peek().when>=60000) Balance-=events.Dequeue().amount;
        }
    }

    public readonly struct BudgetChoice
    {
        public readonly int Current, Match, Gold;
        public readonly bool Tomorrow;
        public readonly MenuEstimate Keep, Change;

        internal BudgetChoice(int current,int match,int gold,bool tomorrow,MenuEstimate keep,MenuEstimate change)
        {
            Current=current;
            Match=match;
            Gold=gold;
            Tomorrow=tomorrow;
            Keep=keep;
            Change=change;
        }
    }

    // Both prices settle the same guest. A refill is a separate decision,
    // quoted from the resulting till and shelf, including a change of day.
    public readonly struct DealRefill
    {
        public readonly CounterDeal Before, After;
        public readonly GoalEstimate First;
        public int Target => After.Supply.Target;

        internal DealRefill(CounterDeal before,CounterDeal after,GoalEstimate first)
        {
            Before=before;
            After=after;
            First=first;
        }
    }

    public readonly struct CounterDeal
    {
        public readonly int Day,Guest,Original,Match;
        public readonly CounterBill Bill;
        public readonly PriceSupply Supply;
        public int Payment => Bill.Payment;
        public bool CanRefill => Supply.Automatic &&
            Math.Max(Keep.Buyers,Change.Buyers)>Supply.Ready;
        public readonly Bread Bread;
        public readonly bool Tomorrow;
        public readonly MenuEstimate Keep,Change;

        // The current sale is identical. This comparison covers later
        // orders only, with bread actually available under each price.
        public SalesComparison Following => new SalesComparison(Keep,Change,true);

        internal CounterDeal(int day,int guest,Bread bread,int original,int match,CounterBill bill,
            bool tomorrow,MenuEstimate keep,MenuEstimate change,PriceSupply supply)
        {
            Supply=supply;
            Day=day;
            Guest=guest;
            Bread=bread;
            Original=original;
            Match=match;
            Bill=bill;
            Tomorrow=tomorrow;
            Keep=keep;
            Change=change;
        }
    }

    // Three forecasts from the same point in service. Both exit choices remove
    // the tip. Neither should change the recipe, reprice a sale or replay a day.
    public readonly struct SignChoice
    {
        public readonly int Day,Guest,Menu;
        public readonly Bread Active,Previous,Ticket;
        public readonly bool Automatic;
        public readonly MenuEstimate Keep,Plain,Original;

        // Keep the same point in time and the same supply policy in all
        // three columns, even if an old order is still on the counter.
        public SignImpact Remove(bool restore) =>
            new SignImpact(Keep,restore ? Original : Plain,Automatic,false);

        internal SignChoice(BakeryBusiness shop,Bread ticket,Bread previous)
        {
            Day=shop.Day;
            Guest=shop.Completed;
            Menu=shop.MenuSelection;
            Active=shop.Special;
            Previous=previous;
            Ticket=ticket;
            Automatic=shop.Automatic;
            Keep=shop.EstimateBoard(Menu);
            Plain=shop.EstimateSign(Active,false);
            Original=shop.EstimateSign(previous,false);
        }
    }

    // Compare the same remaining guests, including displaced orders.
    // A manual baker can still fill the display. In automatic service a
    // zero target can make a demanded loaf unavailable on either board.
    public readonly struct SignImpact
    {
        public readonly int Before, After;
        public readonly bool Limited, Tomorrow;
        public int Difference => After-Before;

        internal SignImpact(MenuEstimate before,MenuEstimate after,bool automatic,bool tomorrow)
        {
            Tomorrow=tomorrow;
            Limited=automatic && (before.Uncovered>0 || after.Uncovered>0);
            Before=Limited ? before.CoveredMargin : before.Margin;
            After=Limited ? after.CoveredMargin : after.Margin;
        }
    }

    public sealed partial class BakeryBusiness
    {
        MinuteLedger pulse;
        public int PerMinute => pulse?.Balance ?? 0;
        void RecordCost(int cost) => RecordSale(-cost);
        void RecordWages(int wages) => RecordSale(-wages);
        void RecordSale(int amount)
        {
            if (!settlingOffline && amount!=0) (pulse ??= new MinuteLedger()).Record(amount);
        }

        public BreadSales SalesFor(Bread id) => id!=Bread.None && Known(id) ? new BreadSales(this,id) : default;
        public CounterReport Report => book.report;
        public CounterReport Yesterday => book.previous;
        public const int MinPercent=70, MaxPercent=160;

        public int PricePercent(Bread id)
        {
            if (book.tags?.Length==ShopMenu.Slots && book.tags[(int)id]!=0) return book.tags[(int)id];
            return 100 + PriceLevel(id)*20;
        }

        public static int TagPrice(Bread id,int percent)
        {
            if (percent<MinPercent || percent>MaxPercent || ShopMenu.Get(id)==null) return 0;
            return (ShopMenu.Get(id).Price*percent+50)/100;
        }

        // The old buttons and v1/v5 price bands remain exact. Only intermediate
        // or extended tags need an extra field, absent from a previous v6 save.
        public bool SetTag(Bread id,int percent)
        {
            if (!Continuous || !Known(id) || percent<MinPercent || percent>MaxPercent || percent%10!=0) return false;
            if (percent==80 || percent==100 || percent==120) return SetPrice(id,(percent-100)/20);
            ObservePrice(id,percent);
            if (book.tags==null || book.tags.Length==0) book.tags=ShopBook.Row();
            book.tags[(int)id]=percent;
            book.price[(int)id]=Math.Sign(percent-100);
            return true;
        }

        public OrderReview ReviewOrders(Bread id)
        {
            if (!Continuous || !HasSettlement || id==Bread.None ||
                (id!=Yesterday.priceMiss && id!=Yesterday.stockMiss) || !Known(id)) return default;
            return new OrderReview(PreviewTomorrow ? NextCounter() : this,id,PreviewTomorrow);
        }

        // A receipt is evidence of a lost sale, not a promise that the
        // next guest has the same budget. Compare both prices against
        // the same remaining orders. This action only moves a slider.
        public bool CompareLostOrder(Bread id,out BudgetChoice choice)
        {
            choice=default;
            var r=Yesterday;
            if (!Continuous || !HasSettlement || id==Bread.None || id!=r.priceMiss ||
                !Known(id) || r.refusedLimit<=0) return false;
            int current=PricePercent(id);
            int match=MatchingTag(id,r.refusedTag,r.refusedLimit);
            if (match==0 || TagPrice(id,current)==r.refusedLimit) return false;
            bool tomorrow=PreviewTomorrow;
            var counter=tomorrow ? NextCounter() : this;
            var keep=counter.Estimate(id,current);
            if (keep.Requests==0) return false;
            choice=new BudgetChoice(current,match,r.refusedLimit,tomorrow,keep,counter.Estimate(id,match));
            return true;
        }

        // When yesterday's budget still attracts nobody, show the first
        // lower tick that changes that. Count demand separately from the
        // loaves already prepared or eligible for automatic replenishment.
        public bool FirstBuyerBelow(Bread id,int percent,out int price,out MenuEstimate plan)
        {
            bool found=FirstBuyerStep(id,percent,out int step,out plan);
            price=found ? TagPrice(id,step) : 0;
            return found;
        }

        // Move the UI thumb to the actual tick. Going backwards from a
        // rounded amount could pick another tag with the same gold value.
        public bool FirstBuyerStep(Bread id,int percent,out int matchingPercent,out MenuEstimate plan)
        {
            matchingPercent=0;
            plan=default;
            if (!Continuous || !Known(id) || percent<=MinPercent || percent>MaxPercent || percent%10!=0)
                return false;
            var counter=PreviewTomorrow ? NextCounter() : this;
            var current=counter.Estimate(id,percent);
            if (current.Requests==0 || current.Buyers>0) return false;
            for (int step=percent-10;step>=MinPercent;step-=10)
            {
                var lower=counter.Estimate(id,step);
                if (lower.Buyers==0) continue;
                matchingPercent=step;
                plan=lower;
                return true;
            }
            return false;
        }

        static int MatchingTag(Bread id,int original,int amount)
        {
            int match=original-10;
            while (match>=MinPercent && TagPrice(id,match)>amount) match-=10;
            return match>=MinPercent && TagPrice(id,match)==amount ? match : 0;
        }

        // A discount at the counter and a new price tag can settle the
        // same ticket, but only one of them changes the next orders.
        // All offered budgets come from the existing 10% price grid.
        public bool CompareDeal(out CounterDeal offer) => QuoteDeal(null,out offer,out _);

        bool QuoteDeal(int? target,out CounterDeal offer,out GoalEstimate first)
        {
            first=default;
            offer=default;
            int amount=Deal;
            if (!CanTakePayment(amount)) return false;
            var id=Wanted;
            int tag=PricePercent(id);
            int match=MatchingTag(id,tag,amount);
            if (match==0) return false;

            // Use the real checkout, including extras, reservations and
            // dispatch, on a copy. Both alternatives pay the same amount
            // now. Count the *following* tickets only, on the same day.
            var bill=PriceTicket(id,amount);
            var after=new BakeryBusiness(Snapshot());
            if (target.HasValue && !after.SetGoal(id,target.Value)) return false;
            if (!after.Haggle() || after.LastPrice!=bill.Payment) return false;
            bool tomorrow=after.PreviewTomorrow;
            if (tomorrow) after=after.NextCounter();
            offer=new CounterDeal(Day,Completed,id,tag,match,bill,tomorrow,
                after.Estimate(id,tag),after.Estimate(id,match),after.SupplyAtCounter(id));
            if (target.HasValue) first=after.EstimateGoal(id,target.Value);
            return true;
        }

        public bool CompareDealRefill(CounterDeal shown,int target,out DealRefill preview)
        {
            preview=default;
            if (!shown.CanRefill || !Listed(shown.Bread) || (uint)target>Capacity || !CompareDeal(out var current) ||
                !shown.Equals(current) || !QuoteDeal(target,out var next,out var first) || !first.Active)
                return false;
            preview=new DealRefill(shown,next,first);
            return true;
        }

        // The owner is still talking to the same customer. Do not bake, take
        // payment, edit a tag or start a price sample when saving the target.
        public bool ApplyDealRefill(DealRefill shown) => shown.Target!=shown.Before.Supply.Target &&
            CompareDealRefill(shown.Before,shown.Target,out var current) && current.Equals(shown) &&
            SetGoal(shown.Before.Bread,shown.Target);

        public bool AcceptDeal(CounterDeal shown,bool changeTag)
        {
            // Revalidate the ticket, price and forecast on release. In
            // particular a held click must not reach a second guest.
            if (!CompareDeal(out var now) || !now.Equals(shown)) return false;
            if (!changeTag) return Haggle();
            // CompareDeal has checked stock, price and cash. SetTag records
            // a new four-guest sample excluding the current ticket.
            if (!SetTag(now.Bread,now.Match)) return false;
            return Offer(now.Bread);
        }

        public Bread SuggestSpecial
        {
            get
            {
                // Alternate the spotlight among known recipes only. Day-based so the
                // offer stays the same after a reload or a clock adjustment.
                // Unlocking another loaf mid-day shouldn't displace a signed special.
                if (Special!=Bread.None) return Special;
                var menu=ShopMenu.All;
                int count=0;
                for (int i=0;i<menu.Count;i++)
                    if (Listed(menu[i].Id)) count++;
                int pick=(Day-1)%Math.Max(1,count);
                for (int i=0;i<menu.Count;i++)
                    if (Listed(menu[i].Id) && pick--==0) return menu[i].Id;
                return Bread.Cheese;
            }
        }

        public Bread Special => book.dining.special;
        public bool Recommend(Bread id)
        {
            if (!Continuous || PreviewTomorrow || id!=SuggestSpecial || !Listed(id)) return false;
            if (Special==id) return true;
            KeepTicket();
            book.dining.previousFeature=book.featured==id ? Bread.None : book.featured;
            book.featured=book.dining.special=id;
            return true;
        }

        public bool CompareSpecial(out SignChoice offer)
        {
            offer=default;
            var previous=book.dining.previousFeature;
            if (!Continuous || PreviewTomorrow || Special==Bread.None || previous==Bread.None ||
                !Listed(previous)) return false;
            offer=new SignChoice(this,HasTicket(Completed) ? Wanted : Bread.None,previous);
            return true;
        }

        public bool EndSpecial(SignChoice shown,bool restore)
        {
            if (!CompareSpecial(out var live) || !live.Equals(shown)) return false;
            KeepTicket();
            book.featured=restore ? live.Previous : live.Active;
            book.dining.special=book.dining.previousFeature=Bread.None;
            return true;
        }

        int Allowance(Bread id,int band,bool special) => AllowanceOn(id,band,special,Day,TableGuests);

        static int AllowanceOn(Bread id,int band,bool special,int day,int tables)
        {
            // Most guests pay the ordinary price. Only one band will go past 120%
            // after the seating upgrade, and the premium varies by trading day.
            if (tables>0 && band==4) return TagPrice(id,130+10*(day%4));
            return Quote(id,band==0 && !special ? -1 : band>=3 ? 1 : 0);
        }

        // A clerk is authorised to meet a budget on regular tags. With a
        // premium label (130%+) they may only negotiate with a premium buyer.
        // The player can always make a one-off exception at the counter.
        static bool CanMatch(Bread id,int percent,int budget) => percent<=120 || budget>=Quote(id,1);

        static bool WillPay(Bread id,int percent,int budget,bool clerk) =>
            TagPrice(id,percent)<=budget || clerk && CanMatch(id,percent,budget);

        bool WillPay(Bread id,int percent,int budget) => WillPay(id,percent,budget,Cashier>=0);

        bool WillPay(Bread id,int budget) => WillPay(id,PricePercent(id),budget);

        int SignTip(Bread id,int price) =>
            id==Special && id==Wanted && price<=Limit && Cash<MaxCash-price ? 1 : 0;

        bool HasTicket(int index) => index==Completed && (WindowPick!=Bread.None || Customer==BuyerStep.Looking || Customer==BuyerStep.Waiting);

        // Use the same side of closing time as Estimate. Moving the price
        // slider doesn't change these constraints, so quote only on entry.
        public PriceSupply SupplyAtCounter(Bread id)
        {
            if (!Continuous || !Known(id)) return default;
            if (PreviewTomorrow) return NextCounter().SupplyAtCounter(id);
            var recipe=ShopMenu.Get(id);
            bool sample=id==Bread.Cheese && Sample;
            int shortage=sample ? 0 : Math.Max(0,BatchCost(recipe,1)-Cash);
            return new PriceSupply(Reserved(id),Space,BatchLimit,Affordable(recipe),shortage,sample,
                Automatic,Goal(id));
        }

        public MenuEstimate Estimate(Bread id,int percent,bool recommend=false) =>
            EstimateItem(id,percent,recommend,out _);

        // The replacement sign and the price card must agree on guest
        // budgets, protected tickets and the cashier's negotiated payment.
        MenuEstimate EstimateItem(Bread id,int percent,bool recommend,out int leastPayment)
        {
            leastPayment=0;
            if (PreviewTomorrow) return NextCounter().EstimateItem(id,percent,recommend,out leastPayment);
            if (!Known(id) || TagPrice(id,percent)==0 || recommend && id!=SuggestSpecial) return default;
            int requested=0,buyers=0,total=0,cups=0,styleTips=0,tag=TagPrice(id,percent);
            bool special=recommend || Special==id;
            int ready=Automatic && Goal(id)>0 ? int.MaxValue : Reserved(id);
            int cost=Cost(ShopMenu.Get(id)), missed=0, missingMargin=0, missingIncome=0, missingTips=0;
            for (int i=Completed;i<Guests;i++)
            {
                // The ticket in a customer's paws cannot be rewritten by a preview.
                bool sign=recommend && (i==0 || i==Guests-1) && !HasTicket(i);
                if (!sign && Request(i)!=id) continue;
                requested++;
                int limit=Allowance(id,(Day+i*3)%5,special);
                if (!WillPay(id,percent,limit)) continue;
                buyers++;
                int paid=Math.Min(limit,tag);
                if (buyers==1 || paid<leastPayment) leastPayment=paid;
                int drink=MilkFor(i,id,paid,OfferMilk);
                if (drink>0) cups++;
                int tip=StyleTip(Decor,drink), income=paid+drink+(special ? 1 : 0);
                styleTips+=tip;
                total+=income;
                if (buyers>ready)
                {
                    missed++;
                    missingIncome+=income+tip;
                    missingTips+=tip;
                    missingMargin+=income+tip-cost-(drink>0 ? MilkCost : 0);
                }
            }
            // A forecast of a fresh batch at today's unit price. Existing stock,
            // donated supplies, wages and dispatches are outside this comparison.
            return new MenuEstimate(requested,buyers,total+styleTips,cost*buyers+MilkCost*cups,cups,styleTips,
                missed,missingMargin,missed==0 ? Bread.None : id,missingIncome,missingTips);
        }

        void RecordCounter(Bread id,int price,int extra)
        {
            if (!Continuous) return;
            int fair=ShopMenu.Get(id).Price;
            if (price>fair) book.report.premium+=price-fair;
            if (price<fair) book.report.discounted+=fair-price;
            book.report.tips+=extra;
        }

        bool ValidReport(CounterReport r,int served)
        {
            if (r.stockMiss!=Bread.None && (r.empty==0 || !Known(r.stockMiss))) return false;
            if (r.priceMiss==Bread.None)
            {
                if (r.refusedTag!=0 || r.refusedLimit!=0) return false;
            }
            else
            {
                var id=r.priceMiss;
                if (r.tooDear==0 || !Known(id) || r.refusedTag%10!=0 || r.refusedLimit>=TagPrice(id,r.refusedTag))
                    return false;
                // The seats or sign may have changed. Check against every possible budget.
                int cap=r.refusedLimit;
                if (cap!=Quote(id,-1) && cap!=Quote(id,0) && cap!=Quote(id,1) &&
                    cap!=TagPrice(id,130) && cap!=TagPrice(id,140) && cap!=TagPrice(id,150)) return false;
            }
            return (uint)r.cups<=served && ValidStyleTips(r,served) && r.drinks>=4*r.cups && r.drinks<=36*r.cups &&
                (uint)r.tooDear<=17 && (uint)r.empty<=17-r.tooDear && (uint)r.assists<=served &&
                (uint)r.tips<=served && (uint)r.neighbour<=3*served && (uint)r.premium<=72*served && (uint)r.discounted<=36*served;
        }

        bool ValidTags()
        {
            if (book.tags==null || book.tags.Length==0) return true;
            if (!Continuous || book.tags.Length!=ShopMenu.Slots || book.tags[0]!=0) return false;
            for (int i=1;i<ShopMenu.Slots;i++)
            {
                int percent=book.tags[i];
                if (percent!=0 && (percent<MinPercent || percent>MaxPercent || percent%10!=0 ||
                    !Known((Bread)i) || PriceLevel((Bread)i)!=Math.Sign(percent-100))) return false;
            }
            return true;
        }

        public bool CanServe => Continuous && Customer==BuyerStep.Looking && Stock(Wanted)>0 &&
            Price(Wanted)<=Limit && CanTakePayment(Price(Wanted));

        // If the baker served early, the cat coming in from the door gets to
        // finish walking while the previous guest turns to leave.
        public int LineTime => VisitTime<0 && book.dining.handoff>0 ?
            book.dining.handoff+Exit+VisitTime : VisitTime;

        // Tap during the inspection to hand over the order before self-service.
        // Never consent to a discount, take a different bread or fire the sale twice.
        public bool Serve()
        {
            if (!CanServe) return false;
            book.report.assists++;
            if (VisitTime<GuestLine.InLine) book.dining.handoff=VisitTime;
            return AtRegister(Wanted,Price(Wanted));
        }
    }
}
