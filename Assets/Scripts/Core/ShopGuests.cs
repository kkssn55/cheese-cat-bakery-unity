using System;

namespace CheeseCat
{
    public enum CustomerKind { School, Commuter, Reader, Foodie, Neighbour }
    public enum LocalEvent { Morning, Picnic, Dairy, Fair, AfterSchool }

    public readonly struct Shopper
    {
        public readonly CustomerKind kind;
        public readonly Bread favourite;
        public readonly int budgetPercent, patienceMs;
        internal Shopper(CustomerKind kind,Bread favourite,int percent,int seconds)
        {
            this.kind=kind;
            this.favourite=favourite;
            budgetPercent=percent;
            patienceMs=seconds*1000;
        }
    }

    public sealed partial class BakeryBusiness
    {
        // Reproducible bookings. The preview, the price editor and the actual
        // visitor use the same identities and quotes, even after a save/load.
        public LocalEvent Event => (LocalEvent)((Day-1)%5);
        public Bread EventBread => Event==LocalEvent.Morning ? WeatherBread :
            Event==LocalEvent.Picnic ? Trend : Event==LocalEvent.Fair ? Featured.Id : Bread.Croissant;
        public int EventGuests => Ledger.eventGuests;
        public int EventSales => Ledger.eventReceipts;
        public const int MilkRebate=3, MilkLimit=10;
        public int MilkOrdered => Ledger.localMilk;
        public int FarmCredit => MilkOrdered*MilkRebate;
        public int Refunded => Hours==ShopHours.Closed ? FarmCredit : 0;
        public int Waited => Ledger.waited;
        public int Reputation => Ledger.reputation;
        public int ReputationChange => Ledger.reputationChange;
        public int OpeningRating => Reputation-ReputationChange;
        public int Referred => OpeningRating>=80 ? 2 : OpeningRating>=60 ? 1 : 0;
        public int Opinions => Ledger.opinions;
        public int Satisfaction => Opinions==0 ? 0 : (Ledger.happiness+Opinions/2)/Opinions;
        public int LastScore => Ledger.lastScore;
        public bool Overpriced => Wanted!=Bread.None && Price(Wanted)>Limit;
        // Let a baker finish an order. Only a loaf actually on the counter
        // and outside the wallet starts the price negotiation clock.
        public bool Negotiating => Customer==BuyerStep.Waiting && Overpriced && OrderReady && (Cashier<0 || ClerkQuote>Limit);
        public int NegotiationLeft => Negotiating ? Profile(Completed).patienceMs-Ledger.priceWait : 0;
        public bool Impatient => Customer==BuyerStep.Waiting && Waited>=Profile(Completed).patienceMs;

        public Bread BestSeller
        {
            get
            {
                Bread champion=Bread.None;
                foreach(var r in BakeryMenu.All)
                    if (Sold(r.Id)>Sold(champion) || Sold(r.Id)==Sold(champion) && Revenue(r.Id)>Revenue(champion))
                        champion=r.Id;
                return champion;
            }
        }

        // A real opening time per group, not a texture swap at the till. The
        // previous group always finishes first. Late customers still get served.
        public static int DoorTime(int visit) => visit<3 ? 0 : visit<6 ? 18000 :
            visit<9 ? 39000 : visit<12 ? 64000 : 84000;
        public int UntilNextGuest => Hours==ShopHours.Open && Completed<Guests ?
            Math.Max(0,DoorTime(Completed)-Elapsed) : 0;

        public Shopper Profile(int index)
        {
            var look=Look(index);
            int budget=look.budgetPercent, patience=look.patienceMs;
            switch(PatronAt(index))
            {
                case Patron.Regular: budget=Math.Max(100,budget); patience+=5000; break;
                case Patron.Vip: budget=Math.Max(120,budget); break;
                case Patron.Picky: budget=100; patience=12000; break;
                case Patron.Party: budget=120; patience=25000; break;
            }
            // Weekend visitors have come to treat themselves.
            if (Weekend && !EventVisit(index)) budget+=20;
            return new Shopper(look.kind,look.favourite,budget,(patience+Comfort)/1000);
        }

        Shopper Look(int index)
        {
            switch (KindAt(index))
            {
                case CustomerKind.Commuter: return new Shopper(CustomerKind.Commuter,Bread.Loaf,100,10);
                case CustomerKind.Reader: return new Shopper(CustomerKind.Reader,Trend,110,24);
                case CustomerKind.School: return new Shopper(CustomerKind.School,Bread.Croissant,index<6 ? 100 : 80,18);
                case CustomerKind.Foodie: return new Shopper(CustomerKind.Foodie,Bread.Cheese,120,30);
                default: return new Shopper(CustomerKind.Neighbour,Featured.Id,130,15);
            }
        }

        // Early regulars, a lunch table, then the school and afternoon crowds.
        // Keep neighbouring looks distinct for the exit/arrival animations.
        public static CustomerKind KindAt(int index)
        {
            switch(index)
            {
                case 0: case 5: case 10: return CustomerKind.Commuter;
                case 1: case 6: case 11: return CustomerKind.Neighbour;
                case 2: case 7: case 12: return CustomerKind.Reader;
                case 3: case 8: case 13: return CustomerKind.School;
                case 4: case 9: case 14: return CustomerKind.Foodie;
                default: return (CustomerKind)((index-15)%5);
            }
        }

        public bool EventVisit(int index)
        {
            switch(Event)
            {
                case LocalEvent.Morning: return index>=6 && index<9;
                case LocalEvent.Picnic: return index>=6 && index<9;
                case LocalEvent.Fair: return index>=9 && index<12;
                case LocalEvent.AfterSchool: return index>=9 && index<12;
                default: return false;
            }
        }

        int Wallet(int index,Bread id)
        {
            if (EventVisit(index) && (Event==LocalEvent.Picnic || Event==LocalEvent.Fair)) return Quote(id,1);
            if (EventVisit(index) && Event==LocalEvent.AfterSchool) return Quote(id,-1);
            int wallet=(BakeryMenu.Get(id).Price*Profile(index).budgetPercent+50)/100;
            // Whoever came for the tag on the door does not pay more than it said.
            return ComparesPrices(index) && id==Ledger.bargain ? Math.Min(wallet,Quote(id,Ledger.offer)) : wallet;
        }

        // A chance means the share of remaining visitors for this loaf who
        // will accept this sticker price, before optional staff discounts.
        public int Buyers(Bread id,int tier)
        {
            if (!Known(id) || tier< -1 || tier>1) return 0;
            int buyers=0, tag=Quote(id,tier);
            for(int i=Completed;i<Guests;i++)
                if (!Gone(i) && Request(i,id,tier)==id && Wallet(i,id)>=tag) buyers+=OrderSize(i);
            return buyers;
        }
        // What that tag really brings in from the visitors still to come. Whoever is at the till
        // now comes down for a smaller budget, so a clerk turns some of the lost orders into sales.
        public int Takings(Bread id,int tier,out int income)
        {
            int sold=income=0;
            if (!Known(id) || tier< -1 || tier>1) return 0;
            for(int i=Completed;i<Guests;i++)
            {
                if (Gone(i) || Request(i,id,tier)!=id) continue;
                int wallet=Wallet(i,id), price=Cashier<0 ? Quote(id,tier) : ClerkPrice(id,tier,wallet);
                if (price>wallet) continue;
                sold+=OrderSize(i);
                income+=price*OrderSize(i);
            }
            return sold;
        }
        // The orders for this loaf with that tag on the door. Before opening, a
        // lower tag draws the visitors who compare prices and a higher one loses them.
        public int Orders(Bread id,int tier)
        {
            if (!Known(id) || tier< -1 || tier>1) return 0;
            int orders=0;
            for(int i=Completed;i<Guests;i++)
                if (!Gone(i) && Request(i,id,tier)==id) orders+=OrderSize(i);
            return orders;
        }
        public int Chance(Bread id,int tier)
        {
            int demand=Orders(id,tier);
            return demand==0 ? 0 : (Buyers(id,tier)*100+demand/2)/demand;
        }
        public int Margin(Bread id,int tier) => Quote(id,tier)-BakeryMenu.Cost(id);
        // What the tag alone does to one guest's rating.
        public static int PriceMood(int tier) => tier<0 ? 8 : tier>0 ? -12 : 0;

        void Rate(int score)
        {
            Ledger.lastScore=Math.Max(0,Math.Min(100,score));
            Hear(LastScore);
        }
        // An opinion that nobody at the counter shows.
        void Hear(int score)
        {
            Ledger.opinions++;
            Ledger.happiness+=score;
        }
        void CounterRating(Bread id,int price,bool fresh,int paid)
        {
            int i=Completed;
            var p=Profile(i);
            int score=id==Request(i) ? 78 : 60;
            score+=id==p.favourite ? 8 : 0;
            score+=PriceMood(price.CompareTo(Quote(id,0)));
            score+=fresh ? 6 : 0;
            if (Waited>p.patienceMs) score-=Math.Min(32,10+(Waited-p.patienceMs)/1000);
            score-=LineCost(Stood,LineLimit(i));
            var patron=PatronAt(i);
            if (patron==Patron.Regular) score+=4;
            // Only a loaf straight from the oven will do.
            if (patron==Patron.Picky) score+=fresh ? 16 : -18;
            else switch(p.kind)
            {
                case CustomerKind.Commuter: if (Waited<=p.patienceMs) score+=6; break;
                case CustomerKind.School: if (price<Quote(id,0)) score+=5; break;
                case CustomerKind.Reader: if (id==Trend) score+=6; break;
                case CustomerKind.Foodie: score+=fresh ? 10 : -4; break;
                case CustomerKind.Neighbour: if (id==Featured.Id) score+=6; break;
            }
            if (EventVisit(i))
            {
                if (Event==LocalEvent.Morning && id==EventBread) score+=5;
                Ledger.eventGuests++;
                Ledger.eventReceipts+=paid;
            }
            Rate(score);
            Remember(i,true);
        }

        // A well-known shop is held to a higher standard from the second week,
        // and the more famous it is, the more a day must offer to keep the rating.
        int DayShift => Opinions==0 ? 0 : Seasoned && OpeningRating>=80 ?
            (Satisfaction>=92 ? 2 : Satisfaction>=85 ? 1 : Satisfaction>=75 ? 0 : Satisfaction>=65 ? -1 : -3)-
                (OpeningRating-80)/4 :
            Satisfaction>=85 ? 4 : Satisfaction>=75 ? 2 : Satisfaction>=65 ? 1 : Satisfaction>=50 ? -1 : -3;
        // OpeningRating does not move with the shift, so this reads the same
        // before and after the books are closed.
        int ClosingRating => Math.Max(0,Math.Min(100,OpeningRating+DayShift+Buzz));

        void CloseRatings()
        {
            int after=ClosingRating;
            Ledger.reputationChange=after-Reputation;
            Ledger.reputation=after;
            Ledger.waited=Ledger.priceWait=Ledger.stood=Ledger.line=Ledger.lineNext=0;
        }
        void NewRatings()
        {
            Ledger.happiness=Ledger.opinions=Ledger.lastScore=Ledger.reputationChange=0;
            Ledger.eventGuests=Ledger.eventReceipts=Ledger.localMilk=Ledger.strayed=0;
        }
        bool ValidRatings() => (uint)Reputation<=100 && (uint)OpeningRating<=100 &&
            (Hours==ShopHours.Closed ? Reputation==ClosingRating : ReputationChange==0) &&
            (uint)Opinions<=Completed-GoneBefore(Completed)+LeftLine+TableGuests && (uint)Ledger.happiness<=100*Opinions &&
            (uint)LastScore<=100 && LastScore<=Ledger.happiness && (uint)Waited<=Elapsed &&
            (Hours==ShopHours.Open || Waited==0) && (uint)Ledger.priceWait<=Waited &&
            (Ledger.priceWait==0 || Customer==BuyerStep.Waiting && Ledger.priceWait<Profile(Completed).patienceMs) &&
            (uint)EventGuests<=3 && EventGuests<=Served &&
            (uint)EventSales<=Sales && (EventGuests==0)==(EventSales==0) &&
            (uint)MilkOrdered<=MilkLimit && (MilkOrdered==0 || Event==LocalEvent.Dairy &&
                MilkOrdered*IngredientStock.Unit(IngredientStock.Milk)<=Ordered);
    }
}
