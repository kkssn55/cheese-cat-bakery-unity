namespace CheeseCat
{
    // Saved by name's numeric value. Zero is the original dining room, including v1/v5.
    public enum WindowStyle { Original, FlowerShop, TeaRoom }

    // An open quote may test the next day's payroll. The live calendar uses
    // only the cheap checks below and never copies a save every frame.
    public readonly struct WindowQuote
    {
        public readonly int Price, Balance, Wages, Missing;
        public readonly bool Tomorrow;
        public readonly MenuEstimate Sales;
        public int Available => Balance-Wages;
        internal WindowQuote(int price,int balance,int wages,int missing,bool tomorrow,MenuEstimate sales)
        {
            Price=price;
            Balance=balance;
            Wages=wages;
            Missing=missing;
            Tomorrow=tomorrow;
            Sales=sales;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public WindowStyle Decor => book.dining.style;
        public bool CanDecorate => Continuous && Tables==4 && Branches==2;

        public bool OwnsStyle(WindowStyle style) => style==WindowStyle.Original ||
            style==WindowStyle.FlowerShop && book.dining.flowers ||
            style==WindowStyle.TeaRoom && book.dining.tea;

        public WindowStyle NextStyle => !CanDecorate ? WindowStyle.Original :
            !book.dining.flowers ? WindowStyle.FlowerShop :
            !book.dining.tea ? WindowStyle.TeaRoom : WindowStyle.Original;

        public int StyleCost(WindowStyle style)
        {
            if (OwnsStyle(style)) return 0;
            return style==WindowStyle.FlowerShop ? 650 : style==WindowStyle.TeaRoom ? 850 : -1;
        }

        public bool PreviewStyle(WindowStyle style)
        {
            int cost=StyleCost(style);
            return CanDecorate && Investment.InReach(cost,System.Math.Max(0,cost-Cash));
        }

        public int? StyleReserveGap(WindowStyle style)
        {
            int cost=StyleCost(style);
            return CanDecorate && cost>0 ? ReserveAfter(Cash-cost) : null;
        }

        // Charge only on a copy. With an unaffordable style we can still show
        // its possible tips for the current orders, never a negative till.
        public WindowQuote QuoteWindow(WindowStyle style)
        {
            int cost=StyleCost(style);
            if (!CanDecorate || cost<0) return default;
            var counter=this;
            int balance=Cash-cost;
            if (cost>0 && balance>=0)
            {
                counter=new BakeryBusiness(Snapshot());
                if (!counter.Decorate(style,cost)) throw new System.InvalidOperationException("Invalid window preview");
            }
            bool tomorrow=PreviewTomorrow;
            if (tomorrow) counter=counter.NextCounter();
            int wages=tomorrow ? counter.YesterdayWages : 0;
            int missing=cost>0 && balance>=0 ?
                System.Math.Max(0,counter.UncoveredPiece().cost-counter.Cash) : 0;
            var sales=counter.EstimateBoard(counter.MenuSelection,style:style);
            return new WindowQuote(cost,balance,wages,missing,tomorrow,sales);
        }

        // A free switch cannot turn into a paid purchase after a save/load.
        // Selecting the previous room, even on the same day, never refunds it.
        public bool Decorate(WindowStyle style,int quoted)
        {
            if (!CanDecorate || style==Decor || quoted<0 || quoted!=StyleCost(style) || Cash<quoted) return false;
            book.cash-=quoted;
            book.purchases+=quoted;
            if (style==WindowStyle.FlowerShop) book.dining.flowers=true;
            if (style==WindowStyle.TeaRoom) book.dining.tea=true;
            book.dining.style=style;
            return true;
        }

        // Both preview and settlement price a single actual ticket. A cup
        // cannot also earn the bread-only tip. Outlets do not seat guests.
        static int StyleTip(WindowStyle style,int drink) =>
            drink==0 ? (style==WindowStyle.FlowerShop ? 2 : 0) : (style==WindowStyle.TeaRoom ? 3 : 0);

        int WindowTip(Bread id,int drink,int total,int available)
        {
            if (id!=Wanted || settlingOffline && ReturnSlip.mode!=ShopAbsence.Auto) return 0;
            int tip=StyleTip(Decor,drink);
            return available>MaxCash-total-tip ? 0 : tip;
        }

        void RecordStyle(int drink,int tip)
        {
            if (tip==0) return;
            if (drink==0) book.report.bouquets++;
            else book.report.teas++;
            if (settlingOffline) book.returnSlip.styleTips+=tip;
        }

        bool ValidStyle() => OwnsStyle(Decor) &&
            (CanDecorate || !book.dining.flowers && !book.dining.tea);

        bool ValidStyleTips(CounterReport r,int served) =>
            (uint)r.teas<=r.cups && (uint)r.bouquets<=served-r.cups &&
            (r.teas==0 || book.dining.tea) && (r.bouquets==0 || book.dining.flowers);

        // The room cannot change during a single absence, even when it
        // spans several reports. It can change after the slip was issued.
        bool ValidStyleSlip(ReturnSummary r,int counter)
        {
            int tips=r.styleTips;
            if (tips==0) return true;
            if (r.mode!=ShopAbsence.Auto || tips<0 || r.limit==0) return false;
            return book.dining.tea && tips%3==0 && tips<=3*r.cups ||
                book.dining.flowers && tips%2==0 && tips<=2*(counter-r.cups);
        }
    }
}
