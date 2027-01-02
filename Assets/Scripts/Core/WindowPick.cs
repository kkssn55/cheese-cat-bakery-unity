namespace CheeseCat
{
    // A choice belongs to one conversation. Keep the receipt and the
    // shelf alternative together, even when both labels round to the same coin.
    public readonly struct CounterChoice
    {
        public readonly Bread Order,Other;
        public readonly int Price,Limit,Stock,OtherPrice,Deal;
        public readonly int Sale;
        public readonly bool ChangeTag,WaitForClerk;
        readonly int day,guest,tag,otherTag,otherStock;
        readonly bool continuous;

        internal CounterChoice(BakeryBusiness store)
        {
            day=store.Day;
            guest=store.Completed;
            continuous=store.Continuous;
            Order=store.Wanted;
            tag=store.PricePercent(Order);
            Limit=store.Limit;
            Price=store.Price(Order);
            Stock=store.Stock(Order);
            Other=store.Substitute;
            otherStock=Other==Bread.None ? 0 : store.Stock(Other);
            otherTag=Other==Bread.None ? 0 : store.PricePercent(Other);
            OtherPrice=Other==Bread.None ? 0 : store.Price(Other);
            Deal=store.Deal;
            ChangeTag=!continuous && Stock>0 && Price>Limit;
            WaitForClerk=continuous && Stock>0 && Price>Limit && Deal==0;
            Sale=Stock==0 ? 0 : ChangeTag ?
                BakeryBusiness.Quote(Order,BakeryBusiness.BudgetTier(Order,Limit)) :
                System.Math.Min(Price,Limit);
        }
    }

    // Snapshot immediately after checkout, before another frame of
    // baking. Buyers are later affordable orders, not guaranteed sales.
    public readonly struct CounterRemainder
    {
        public readonly Bread Bread;
        public readonly int Stock, Buyers, Price;

        internal CounterRemainder(BakeryBusiness after,Bread id)
        {
            Bread=id;
            Stock=after.Stock(id);
            Buyers=after.Demand(id,true);
            Price=after.Price(id);
        }
    }

    public sealed partial class BakeryBusiness
    {
        // First try to keep today's sale at an affordable posted price.
        public Bread Substitute
        {
            get
            {
                if (Customer!=BuyerStep.Waiting) return Bread.None;
                Bread other=Bread.None;
                foreach (var r in ShopMenu.All)
                    if (r.Id!=Wanted && CanOffer(r.Id) && (other==Bread.None || Price(r.Id)>Price(other)))
                        other=r.Id;
                return other;
            }
        }

        public CounterChoice Choices => Customer==BuyerStep.Waiting ? new CounterChoice(this) : default;

        public bool StillWaiting(CounterChoice shown) =>
            shown.Order!=Bread.None && shown.Equals(Choices);

        public bool OfferInstead(CounterChoice shown) =>
            shown.Other!=Bread.None && StillWaiting(shown) && Offer(shown.Other);

        // Use the same payment, sign, price change and surplus dispatch as
        // a tap, but leave the live queue and the save untouched. The last
        // guest has no followers today, even in an always-open shop.
        public bool InspectSale(CounterChoice shown,bool instead,out CounterRemainder result)
        {
            result=default;
            if (!StillWaiting(shown)) return false;
            var after=new BakeryBusiness(Snapshot());
            if (!(instead ? after.OfferInstead(shown) : after.AcceptOrder(shown))) return false;
            result=new CounterRemainder(after,after.LastSale);
            return true;
        }

        public bool DeclineOrder(CounterChoice shown) => StillWaiting(shown) && LetGo();

        // Continuous service keeps its one-off negotiation and any authorised
        // cashier match. Only a manual shift may lower a printed price here.
        public bool AcceptOrder(CounterChoice shown)
        {
            if (shown.Deal!=0 || shown.WaitForClerk || !StillWaiting(shown) ||
                !CanTakePayment(shown.Sale) || shown.Sale>shown.Limit) return false;
            if (!shown.ChangeTag) return Offer(shown.Order);
            // The customer, tag, stock and till have all been checked. After
            // SetPrice, finish with the same checkout as a normal transaction.
            return SetPrice(shown.Order,BudgetTier(shown.Order,shown.Limit)) &&
                AtRegister(shown.Order,shown.Sale);
        }

        // An explicit, one-guest window display. It cannot change the budget band,
        // charge another customer, or add a guest. The sale still uses Checkout.
        public Bread WindowPick => book.dining.windowPick;
        bool ValidPick => WindowPick==Bread.None || Continuous && Known(WindowPick) &&
            Stock(WindowPick)>0 && (book.ticket==Bread.None || book.ticket==WindowPick);

        public int NextBudget(Bread id)
        {
            if (!Known(id)) return 0;
            int index=Completed+1;
            if (index<Guests) return Allowance(id,(Day+index*3)%5,id==Special);
            return TomorrowBudget(id,0);
        }

        int TomorrowBudget(Bread id,int index)
        {
            // Tomorrow's seats are open and today's recommendation has ended.
            int tomorrow=System.Math.Min(MaxDay,Day+1);
            return AllowanceOn(id,(tomorrow+index*3)%5,false,tomorrow,Tables-2);
        }

        // Only suggest losing a ticket when no other stock fits the budget
        // and the order cannot be made. Never siphon a tray still being baked.
        public Bread Stranded
        {
            get
            {
                if (!Continuous || Customer!=BuyerStep.Waiting || Reserved(Wanted)!=0 ||
                    Space>0 && BatchCost(ShopMenu.Get(Wanted),1)<=Cash || Substitute!=Bread.None) return Bread.None;
                Bread best=Bread.None;
                foreach (var r in ShopMenu.All)
                {
                    var id=r.Id;
                    if (Stock(id)==0 || id==Wanted) continue;
                    if (best==Bread.None || PreferPick(id,best)) best=id;
                }
                return best;
            }
        }

        bool PreferPick(Bread id,Bread best)
        {
            bool fits=WillPay(id,NextBudget(id)),other=WillPay(best,NextBudget(best));
            if (fits!=other) return fits;
            if (Listed(id)!=Listed(best)) return !Listed(id);
            return Stock(id)>Stock(best);
        }

        public bool PickInBudget(Bread id) => Known(id) && WillPay(id,NextBudget(id));

        public bool ShowNext(Bread id)
        {
            if (id==Bread.None || id!=Stranded || !LetGo()) return false;
            book.dining.windowPick=id;
            return true;
        }
    }
}
