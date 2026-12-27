using System;

namespace CheeseCat
{
    public sealed partial class BakeryBusiness
    {
        // The two new tables open after today's last guest. An order can include
        // at most one cup. Never bill a drink separately from a successful sale.
        public bool OfferMilk => Tables==4 && !book.dining.breadOnly;
        public int MilkCost => Unit(Ingredient.Milk);
        public int Cups(Bread id) => book.cups?.Length==ShopMenu.Slots ? book.cups[(int)id] : 0;

        public static int MilkPrice(Bread id)
        {
            var recipe=ShopMenu.Get(id);
            return recipe==null ? 0 : Math.Max(4,(3*recipe.Price+5)/10);
        }

        public bool SetMilk(bool enabled)
        {
            if (!Continuous || Tables!=4 || OfferMilk==enabled) return false;
            book.dining.breadOnly=!enabled;
            return true;
        }

        // Some guests sit by the window and some take their bread away. Milk
        // has its own small allowance. A discount or a substitution is bread only.
        int MilkFor(int index,Bread id,int paid,bool enabled)
        {
            // While a player has reserved the bowl, the return can only
            // sell prepaid stock. Do not spend even a cup's cost on their behalf.
            if (settlingOffline && ReturnSlip.mode!=ShopAbsence.Auto) return 0;
            if (!enabled || TableGuests==0 || index>=Guests || (Day+index)%3==0 ||
                paid<ShopMenu.Get(id).Price || Cash<MilkCost) return 0;
            return MilkPrice(id);
        }

        public int WindowOrder(Bread id,int price) => id!=Bread.None && id==Wanted &&
            price<=Limit ? MilkFor(Completed,id,price,OfferMilk) : 0;

        int ServeMilk(Bread id,int breadPrice,int ticket)
        {
            int drink=WindowOrder(id,breadPrice);
            if (drink==0 || Cash>MaxCash-ticket-drink+MilkCost) return 0;
            if (book.cups==null || book.cups.Length==0) book.cups=ShopBook.Row();
            book.cups[(int)id]++;
            book.report.cups++;
            book.report.drinks+=drink;
            book.materials+=MilkCost;
            book.cash-=MilkCost;
            RecordCost(MilkCost);
            if (settlingOffline)
            {
                book.returnSlip.cups++;
                book.returnSlip.costs+=MilkCost;
            }
            return drink;
        }

        bool ValidCups()
        {
            if (Tables==2 && book.dining.breadOnly) return false;
            if (book.cups==null || book.cups.Length==0) return Report.cups==0 && Report.drinks==0;
            if (TableGuests==0 || book.cups.Length!=ShopMenu.Slots || book.cups[0]!=0) return false;
            int total=0,revenue=0;
            for (int i=1;i<book.cups.Length;i++)
            {
                int count=book.cups[i];
                if ((uint)count>17) return false;
                total+=count;
                revenue+=count*MilkPrice((Bread)i);
            }
            return total==Report.cups && revenue==Report.drinks;
        }
    }
}
