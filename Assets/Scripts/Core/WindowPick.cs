namespace CheeseCat
{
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
