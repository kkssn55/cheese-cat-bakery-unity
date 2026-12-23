using System;

namespace CheeseCat
{
    // Thirty business days. The closing page of a season reads this until the next morning.
    [Serializable]
    public struct SeasonJournal
    {
        public long sales, profit;
        public int guests, days, best, praise, grade;
    }

    // Never reset. The rent, the achievements and the best season come from here.
    [Serializable]
    public struct CareerJournal
    {
        public long income, bestSales;
        public int served, golden, clean, praise, parties, rents, seasons, lastGrade, bestGrade, arrears;
    }

    public sealed partial class BakeryBusiness
    {
        public const int SeasonDays=30, OpeningWeek=7, MarketLimit=40, RentFloat=150;
        public const int GradeC=1, GradeB=2, GradeA=3, GradeS=4;

        // An older shop finishes the day it is in under the rules it opened with.
        // The first week of any shop has no calendar: learn the counter first.
        public bool Modern => Day>=book.since;
        public bool SeasonedOn(int day) => day>OpeningWeek && day>=book.since;
        public bool Seasoned => SeasonedOn(Day);

        public int Season => 1+(Day-1)/SeasonDays;
        public int SeasonDay => SeasonDayOn(Day);
        public bool Endless => Ledger.history.seasons>0;
        public SeasonJournal SeasonBook => Ledger.season;
        public CareerJournal Career => Ledger.history;
        public static int WeekDayOn(int day) => 1+(day-1)%7;
        static int SeasonDayOn(int day) => 1+(day-1)%SeasonDays;

        // Every date is a pure function of the day, so tomorrow can be printed
        // on the calendar and a reload can never deal a different one.
        public bool WeekendOn(int day) => SeasonedOn(day) && WeekDayOn(day)>=6;
        public bool CriticOn(int day) => SeasonedOn(day) && SeasonDayOn(day)%10==0;
        public bool RentOn(int day) => SeasonedOn(day) && SeasonDayOn(day)==SeasonDays;
        public bool PartyOn(int day) => SeasonedOn(day) && (LocalEvent)((day-1)%5)==LocalEvent.Picnic;
        public bool Weekend => WeekendOn(Day);
        public bool CriticDay => CriticOn(Day);
        public bool RentDay => RentOn(Day);

        // Monday is flour day, Wednesday milk day. On Friday milk runs short:
        // buy it on Thursday, it keeps for two days.
        public int MarketSlotOn(int day)
        {
            if (!SeasonedOn(day)) return -1;
            int weekday=WeekDayOn(day);
            return weekday==1 ? IngredientStock.Flour : weekday==3 || weekday==5 ? IngredientStock.Milk : -1;
        }
        public static int MarketDeltaOn(int day) => WeekDayOn(day)==5 ? 2 : -2;
        public int MarketSlot => MarketSlotOn(Day);
        public int MarketDelta => MarketDeltaOn(Day);
        public int MarketUnits => Ledger.marketUnits;
        // Forty units a day carry the discount. A surcharge has no such limit.
        public int MarketLeft => MarketSlot<0 || MarketDelta>0 ? 0 : MarketLimit-MarketUnits;
        // Stock stays in the books at its standard value. The difference paid at
        // the stall is an operating result of the day it was bought.
        public int MarketGap => MarketSlot<0 ? 0 : MarketUnits*MarketDelta;

        int MarketShare(int units) => MarketDelta>0 ? units : Math.Min(units,MarketLeft);
        int Adjustment(int slot,int units) => slot!=MarketSlot ? 0 : MarketShare(units)*MarketDelta;
        public int UnitPrice(int slot) => IngredientStock.Unit(slot)+Adjustment(slot,1);
        public int SupplyCost(int slot,int units) => IngredientStock.Unit(slot)*units+Adjustment(slot,units);
        public int KitPrice(Bread id) => BakeryMenu.Cost(id)+
            (MarketSlot<0 ? 0 : Adjustment(MarketSlot,IngredientStock.Need(id,MarketSlot)));

        // A worn element slows both ovens until it is replaced or the day ends.
        // A tray that is already baking keeps the time it was put in with.
        public bool AccidentDay => Seasoned && (SeasonDay+5*(Season-1))%13==0;
        public bool OvenTrouble => AccidentDay && Ledger.repair==0;
        public int RepairFee => 60+60*Math.Min(3,Ledger.history.seasons);
        public int RepairPaid => Ledger.repair;
        public bool CanRepair => OvenTrouble && Hours!=ShopHours.Closed && Cash>=RepairFee;
        public bool Repair()
        {
            if (!CanRepair) return false;
            Ledger.repair=RepairFee;
            book.cash-=Ledger.repair;
            return true;
        }
        static int SlowBake(int duration) => duration*13/10;

        // Milk refund, stall difference and repairs: the part of the profit that
        // is neither bread, ingredients, waste nor wages.
        public int Extras => FarmCredit-MarketGap-RepairPaid;
        // A table for two is two guests. A group order is one, however much it buys.
        public int Customers => Served+TableGuests;

        public int Rent => 2400+1200*Math.Min(3,Ledger.history.seasons);
        // What the landlord could take tonight if nothing more were sold: the milk refund comes in
        // first, whoever is on duty is paid until closing time, and the till keeps its float.
        public int RentPurse => Cash-RentFloat+(Hours==ShopHours.Closed ? 0 : FarmCredit-WagesByClosing);
        public int RentGap => Math.Max(0,Arrears+Rent-RentPurse);
        public int RentPaid => Ledger.rentPaid;
        public int Arrears => Ledger.history.arrears;
        public int RentIn => SeasonDays-SeasonDay;
        // The landlord asks nothing for a season that began before the update.
        public bool RentWaived => book.since>Day-SeasonDay+1;

        // Never empty the till: tomorrow's flour comes first. The rest stays on the
        // book, is collected at the following closes and holds up any extension.
        void PayRent()
        {
            bool due=RentDay && !RentWaived;
            ref var h=ref Ledger.history;
            int owed=h.arrears+(due ? Rent : 0);
            Ledger.rentPaid=Math.Max(0,Math.Min(owed,Cash-RentFloat));
            book.cash-=Ledger.rentPaid;
            h.arrears=owed-Ledger.rentPaid;
            if (due && h.arrears==0) h.rents++;
        }

        public int ReputationTier => TierOf(Reputation);
        public static int TierOf(int reputation) => reputation>=95 ? 4 : reputation>=80 ? 3 :
            reputation>=60 ? 2 : reputation>=40 ? 1 : 0;

        // Until the last close the forecast sets the rent aside.
        public long SeasonNet => Ledger.season.profit-
            (RentWaived || RentDay && Hours==ShopHours.Closed ? 0 : Rent);
        // What a season has to leave after the rent, counted in rents.
        public const int RentsForA=3, RentsForS=5;
        public int Grade => Arrears>0 ? GradeC :
            Reputation>=90 && SeasonNet>=(long)RentsForS*Rent && Ledger.season.praise>0 ? GradeS :
            Reputation>=70 && SeasonNet>=(long)RentsForA*Rent ? GradeA : GradeB;

        void CloseSeason()
        {
            if (!Modern) return;
            KeepTrail();
            ref var s=ref Ledger.season;
            ref var h=ref Ledger.history;
            s.sales+=Sales;
            s.profit+=Profit-RentPaid;
            s.guests+=Customers;
            s.best=Math.Max(s.best,Sales);
            s.days++;
            h.income+=Sales;
            h.served+=Customers;
            h.golden+=GoldenSales;
            // A day without a sale neither breaks nor extends the clean run.
            h.clean=WasteCount>0 ? 0 : h.clean+(UnitsSold>0 ? 1 : 0);
            if (CriticDay && Ledger.verdict==Verdict.Praise) { s.praise++; h.praise++; }
            if (Ledger.party==PartyOrder.Served) h.parties++;
            if (!RentDay) return;
            s.grade=Grade;
            h.lastGrade=s.grade;
            h.bestGrade=Math.Max(h.bestGrade,s.grade);
            h.bestSales=Math.Max(h.bestSales,s.sales);
        }

        public const int TrailDays=7;
        // From the oldest of the last seven closed days to the newest.
        public DayLine Trail(int i) => Ledger.trail[i];
        DayLine Today => new DayLine {day=Day,sales=Sales,profit=Profit,guests=Customers,missed=Missed+LeftLine,priceLosses=PriceLosses};
        void KeepTrail()
        {
            Array.Copy(Ledger.trail,1,Ledger.trail,0,TrailDays-1);
            Ledger.trail[TrailDays-1]=Today;
        }
        bool ValidTrail(int days)
        {
            var last=Ledger.trail[TrailDays-1];
            for(int i=0;i<TrailDays;i++)
            {
                var d=Ledger.trail[i];
                int day=days-(TrailDays-1-i);
                if (d.day==0 ? !d.Equals(default(DayLine)) || i>0 && Ledger.trail[i-1].day!=0 :
                    d.day!=day || day<book.since || (uint)d.sales>MaxCash || d.profit>d.sales+110 || d.profit< -MaxCash ||
                    (uint)d.guests>1000 || (uint)d.missed>100 || (uint)d.priceLosses>(uint)d.missed) return false;
            }
            return Hours!=ShopHours.Closed || last.day==0 || last.Equals(Today);
        }

        // Runs on the closed day, before the date moves on.
        void NewSeasonDay()
        {
            Ledger.marketUnits=Ledger.repair=Ledger.rentPaid=Ledger.vip=0;
            Ledger.verdict=Verdict.None;
            Ledger.party=PartyOrder.None;
            Ledger.bargain=Bread.None;
            Ledger.offer=0;
            if (!RentDay) return;
            Ledger.history.seasons++;
            Ledger.season=default;
        }

        void StartSeasonBook()
        {
            book.since=Day+1;
            Ledger.marketUnits=Ledger.repair=Ledger.rentPaid=Ledger.vip=0;
            Ledger.stood=Ledger.line=Ledger.lineNext=Ledger.strayed=0;
            Ledger.verdict=Verdict.None;
            Ledger.party=PartyOrder.None;
            Ledger.bargain=Bread.None;
            Ledger.offer=0;
            Ledger.gifted=false;
            Ledger.season=default;
            Ledger.history=default;
            Ledger.trail=new DayLine[TrailDays];
            Ledger.goals.gifts=0;
            Ledger.note.gift=0;
        }

        // Upper bounds only: a shop without any history is valid on every date.
        bool ValidSeason()
        {
            bool closed=Hours==ShopHours.Closed;
            int days=closed ? Day : Day-1;
            var s=Ledger.season;
            var h=Ledger.history;
            if (book.since<1 || book.since>Day+1 || !ValidTrail(days)) return false;
            if (MarketSlot<0 ? MarketUnits!=0 : MarketUnits<0 || MarketDelta<0 && MarketUnits>MarketLimit ||
                (long)MarketUnits*IngredientStock.Unit(MarketSlot)>Ordered) return false;
            if (RepairPaid!=0 && (!AccidentDay || RepairPaid!=RepairFee)) return false;
            if (RentPaid<0 || RentPaid>0 && (!closed || !Seasoned || days<SeasonDays) || RentPaid>6000L*Season ||
                Arrears<0 || Arrears>6000L*Season || Arrears>0 && days<SeasonDays ||
                closed && RentDay && !RentWaived && (long)RentPaid+Arrears<Rent) return false;
            if ((uint)s.days>(closed ? SeasonDay : SeasonDay-1) || s.sales<0 || (uint)s.best>s.sales ||
                s.profit>60000L*s.days || s.profit< -(long)MaxCash*s.days ||
                (uint)s.guests>(uint)h.served || (uint)s.praise>(uint)h.praise || s.praise>s.days ||
                s.sales>h.income || (uint)s.grade>GradeS ||
                s.grade!=0 && (!closed || !RentDay || s.grade!=Grade || s.grade!=h.lastGrade)) return false;
            return h.served>=0 && h.served<=1000L*days && h.golden>=0 && h.golden<=1000L*days &&
                h.income>=0 && h.income<=(long)MaxCash*days && h.bestSales>=0 && h.bestSales<=h.income &&
                (uint)h.clean<=Math.Max(0,days-book.since+1) && (uint)h.praise<=days && (uint)h.parties<=days &&
                (uint)h.seasons<Season && h.rents>=0 && h.rents<=h.seasons+(closed && RentDay ? 1 : 0) &&
                (uint)h.lastGrade<=(uint)h.bestGrade && (uint)h.bestGrade<=GradeS &&
                (h.lastGrade==0 || h.seasons>0 || closed && RentDay) &&
                (days>=SeasonDays || h.bestGrade==0 && h.bestSales==0);
        }
    }
}
