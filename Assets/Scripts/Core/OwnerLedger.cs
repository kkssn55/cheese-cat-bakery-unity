using System;

namespace CheeseCat
{
    // One closed day of the last seven, for the chart on the receipt. Day 0 is an empty line.
    [Serializable]
    public struct DayLine { public int day, sales, profit, guests, missed, priceLosses; }

    // Version 5. All of these fields travel with the same cash, stock, service
    // and oven snapshot. No separate PlayerPrefs transaction can duplicate a sale.
    [Serializable]
    public sealed class OwnerLedger
    {
        public int[] bins=new int[IngredientStock.Count*IngredientStock.Shelf];
        public int[] discarded=new int[IngredientStock.Count];
        public long lastSeen;
        public bool mayTrade, noConsignment;
        public int[] away=new int[BakeryMenu.Slots], awayMoney=new int[BakeryMenu.Slots];
        public AwayNote note;
        public int owned;
        public Furniture[] places=new Furniture[3];
        public GoalJournal goals;
        public int chilled, coldTime, wages;
        public Timecard[] team=new Timecard[2];
        public int eventGuests, eventReceipts, localMilk;
        public int reputation=50, reputationChange, happiness, opinions, lastScore, waited, priceWait;
        // Since version 5. Zero means that nothing has happened yet.
        public int marketUnits, repair, rentPaid, vip;
        public Verdict verdict;
        public PartyOrder party;
        public Bread bargain;
        public int offer;
        public bool gifted;
        // The clocks of the guest at the counter and of the two in line, and who gave up there.
        public int stood, line, lineNext, strayed;
        public SeasonJournal season;
        public CareerJournal history;
        public DayLine[] trail=new DayLine[BakeryBusiness.TrailDays];

        internal bool HasShape() => bins?.Length==IngredientStock.Count*IngredientStock.Shelf &&
            discarded?.Length==IngredientStock.Count && team?.Length==2 &&
            away?.Length==BakeryMenu.Slots && awayMoney?.Length==BakeryMenu.Slots && places?.Length==3;

        internal OwnerLedger Copy()
        {
            var snapshot=(OwnerLedger)MemberwiseClone();
            snapshot.bins=(int[])bins.Clone();
            snapshot.discarded=(int[])discarded.Clone();
            snapshot.team=(Timecard[])team.Clone();
            snapshot.away=(int[])away.Clone();
            snapshot.awayMoney=(int[])awayMoney.Clone();
            snapshot.places=(Furniture[])places.Clone();
            snapshot.trail=(DayLine[])trail?.Clone();
            return snapshot;
        }
    }

    public sealed partial class BakeryBusiness
    {
        OwnerLedger Ledger => book.ledger;

        bool ImportOwnerBook()
        {
            for(int i=0;i<3;i++)
            {
                var t=Table(i);
                if (t.paid<=0) continue;
                t.served=1;
                t.total=t.paid;
                t.flags=(t.golden ? 1 : 0)+(t.snack ? 2 : 0);
                WriteTable(i,t);
            }
            // The former packs were paid in full and never aged. Start their
            // shelf life now, without rebilling or awarding a fresh opening float.
            for(int i=1;i<book.packs.Length;i++)
            {
                if ((uint)book.packs[i]>MaxPacks) return false;
                int count=book.packs[i];
                book.packs[i]=0;
                DepositKit((Bread)i,count,false);
            }
            return true;
        }

        // Wages come before the rent, and the rent before what people say about it.
        // The season is written before the goals that are read from it.
        void CloseBooks(bool atCounter)
        {
            AgeStock(StockProtection);
            CloseVisits(atCounter);
            book.cash+=FarmCredit;
            PayStaff();
            PayRent();
            CloseRatings();
            CloseSeason();
            CloseGoals();
        }

        void OpenBooks()
        {
            Array.Clear(Ledger.discarded,0,Ledger.discarded.Length);
            Ledger.chilled=0;
            NewRatings();
            NewShift();
            NewGoals();
            NewAwayDay();
            NewSeasonDay();
        }
    }
}
