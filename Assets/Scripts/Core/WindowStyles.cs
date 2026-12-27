namespace CheeseCat
{
    // Saved by name's numeric value. Zero is the original dining room, including v1/v5.
    public enum WindowStyle { Original, FlowerShop, TeaRoom }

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

        int ServeInStyle(Bread id,int drink,int total)
        {
            if (id!=Wanted || settlingOffline && ReturnSlip.mode!=ShopAbsence.Auto) return 0;
            int tip=StyleTip(Decor,drink);
            if (tip==0 || Cash>MaxCash-total-tip) return 0;
            if (drink==0) book.report.bouquets++;
            else book.report.teas++;
            if (settlingOffline) book.returnSlip.styleTips+=tip;
            return tip;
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
