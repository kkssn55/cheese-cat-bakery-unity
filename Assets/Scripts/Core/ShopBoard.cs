using System;

namespace CheeseCat
{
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

        public bool PostMenu(int selection)
        {
            if (!CanList(selection)) return false;
            if (MenuSelection==selection) return true;
            KeepTicket();
            book.featured=Headliner(selection);
            if (book.featured!=Special) book.dining.special=Bread.None;
            book.dining.menu=selection;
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
            Goal(id)>0 && (Listed(id) || ForOutlet(id) || Wanted==id);

        bool ForOutlet(Bread id)
        {
            for (int i=0;i<Branches;i++)
                if (Contract(i).Bread==id && AutoShip(i) && Dispatches(i)<Contract(i).Pieces) return true;
            return false;
        }

        public MenuEstimate EstimateBoard(int selection,bool? milk=null)
        {
            if (!CanList(selection)) return default;
            int requested=0,buyers=0,receipts=0,materials=0,cups=0;
            var first=Headliner(selection);
            for (int i=Completed;i<Guests;i++)
            {
                var id=HasTicket(i) ? Wanted :
                    i==0 || i==Guests-1 ? first : selection!=0 ? BoardOrder(selection,Day,i) : UsualOrder(i);
                bool special=first==Special && id==Special;
                int budget=Allowance(id,(Day+i*3)%5,special);
                requested++;
                if (!WillPay(id,budget)) continue;
                buyers++;
                int paid=Math.Min(Price(id),budget);
                int drink=MilkFor(i,id,paid,milk ?? OfferMilk);
                if (drink>0) cups++;
                receipts+=paid+drink+(special ? 1 : 0);
                materials+=Cost(ShopMenu.Get(id));
            }
            return new MenuEstimate(requested,buyers,receipts,materials+MilkCost*cups,cups);
        }
    }
}
