using System;

namespace CheeseCat
{
    // Saved as bits. Append only.
    public enum Milestone
    {
        WiderShop, FirstHire, WellLoved, Branch,
        FirstGolden, Golden200, Guests300, Guests1500, Income50k, Clean14, Rating95, Praise,
        Party5, FurnitureSet, RentPaid, SeasonA, SeasonS, Rent3, Praise5, Season60k
    }

    [Serializable]
    public struct GoalJournal
    {
        public int today, weekSales, weekTrends, weekMask, career, pending, collected, earnedToday;
        public int saleDays, trendDays, profitDays, volumeWeeks, trendWeeks;
        public long paidTotal;
        public int lifetimeSales, bestRating;
        public int gifts;
    }

    public sealed partial class BakeryBusiness
    {
        public const int WeekTarget=35, WeekTrendDays=3, RatingTarget=60;
        public const int VolumeReward=100, TrendReward=75;
        static readonly int[] DailyReward={10,15,25};
        static readonly int[] CareerReward={50,75,100,150,
            20,120,60,200,150,100,150,100, 120,70,200,150,300,300,200,300};
        public static int DayPrize(int i) => DailyReward[i];
        public static int CareerPrize(Milestone milestone) => CareerReward[(int)milestone];
        public int Week => 1+(Day-1)/7;
        public int WeekDay => 1+(Day-1)%7;
        public int WeeklySales => Ledger.goals.weekSales+(Hours==ShopHours.Closed ? 0 : UnitsSold);
        public int WeeklyTrends => Ledger.goals.weekTrends+(Hours!=ShopHours.Closed && Goal(1) ? 1 : 0);
        public int LifetimeSales => Ledger.goals.lifetimeSales+(Hours==ShopHours.Closed ? 0 : UnitsSold);
        public int BestRating => Math.Max(Reputation,Ledger.goals.bestRating);
        public bool EarnedDaily(int i) => (Ledger.goals.today & (1<<i))!=0;
        public bool EarnedWeekly(int i) => (Ledger.goals.weekMask & (1<<i))!=0;
        public bool Earned(Milestone milestone) => (Ledger.goals.career & (1<<(int)milestone))!=0;
        public int Rewards => Ledger.goals.pending;
        public int Collected => Ledger.goals.collected;
        public int EarnedToday => Ledger.goals.earnedToday;

        void Earn(int amount)
        {
            Ledger.goals.pending+=amount;
            Ledger.goals.earnedToday+=amount;
        }

        void CheckCareer()
        {
            void Award(Milestone item,bool met)
            {
                if (!met || Earned(item)) return;
                Ledger.goals.career|=1<<(int)item;
                Earn(CareerPrize(item));
            }
            Award(Milestone.WiderShop,FloorLevel>0);
            Award(Milestone.FirstHire,Staff>0);
            Award(Milestone.WellLoved,BestRating>=RatingTarget);
            Award(Milestone.Branch,Branches>0);
            // The achievements count from the first day but are handed out from
            // the second week, together with everything else on the calendar.
            if (!Seasoned) return;
            var h=Career;
            Award(Milestone.FirstGolden,h.golden>=1);
            Award(Milestone.Golden200,h.golden>=200);
            Award(Milestone.Guests300,h.served>=300);
            Award(Milestone.Guests1500,h.served>=1500);
            Award(Milestone.Income50k,h.income>=50000);
            Award(Milestone.Clean14,h.clean>=14);
            Award(Milestone.Rating95,BestRating>=95);
            Award(Milestone.Praise,h.praise>=1);
            Award(Milestone.Party5,h.parties>=5);
            Award(Milestone.FurnitureSet,FurnitureSet>=3);
            Award(Milestone.RentPaid,h.rents>=1);
            Award(Milestone.SeasonA,h.bestGrade>=GradeA);
            Award(Milestone.SeasonS,h.bestGrade>=GradeS);
            Award(Milestone.Rent3,h.rents>=3);
            Award(Milestone.Praise5,h.praise>=5);
            Award(Milestone.Season60k,h.bestSales>=60000);
        }

        // An award has to be backed by a total that never goes down again.
        bool ValidCareer(int days)
        {
            var h=Career;
            bool Backed(Milestone item,bool met) => !Earned(item) || met && SeasonedOn(days);
            return Backed(Milestone.FirstGolden,h.golden>=1) && Backed(Milestone.Golden200,h.golden>=200) &&
                Backed(Milestone.Guests300,h.served>=300) && Backed(Milestone.Guests1500,h.served>=1500) &&
                Backed(Milestone.Income50k,h.income>=50000) && Backed(Milestone.Clean14,days-book.since+1>=14) &&
                Backed(Milestone.Rating95,BestRating>=95) && Backed(Milestone.Praise,h.praise>=1) &&
                Backed(Milestone.Party5,h.parties>=5) && Backed(Milestone.FurnitureSet,Ledger.owned==7) &&
                Backed(Milestone.RentPaid,h.rents>=1) && Backed(Milestone.SeasonA,h.bestGrade>=GradeA) &&
                Backed(Milestone.SeasonS,h.bestGrade>=GradeS) && Backed(Milestone.Rent3,h.rents>=3) &&
                Backed(Milestone.Praise5,h.praise>=5) && Backed(Milestone.Season60k,h.bestSales>=60000);
        }
        // Every daily, weekly and lifetime prize falling due at one close.
        static int MostInOneDay
        {
            get
            {
                int sum=VolumeReward+TrendReward;
                foreach(int n in DailyReward) sum+=n;
                foreach(int n in CareerReward) sum+=n;
                return sum;
            }
        }

        // Awards are posted exactly once by the Open -> Closed transition.
        // Their purse survives both the weekly reset and an app restart.
        void CloseGoals()
        {
            ref var g=ref Ledger.goals;
            g.bestRating=BestRating;
            g.lifetimeSales+=UnitsSold;
            g.weekSales+=UnitsSold;
            if (Goal(0)) g.saleDays++;
            if (Goal(1)) { g.weekTrends++; g.trendDays++; }
            if (Goal(2)) g.profitDays++;
            for(int i=0;i<3;i++)
            {
                if (!Goal(i)) continue;
                g.today|=1<<i;
                Earn(DayPrize(i));
            }
            if (!EarnedWeekly(0) && g.weekSales>=WeekTarget)
            {
                g.weekMask|=1;
                g.volumeWeeks++;
                Earn(VolumeReward);
            }
            if (!EarnedWeekly(1) && g.weekTrends>=WeekTrendDays)
            {
                g.weekMask|=2;
                g.trendWeeks++;
                Earn(TrendReward);
            }
            CheckCareer();
        }

        void NewGoals()
        {
            ref var g=ref Ledger.goals;
            if (WeekDay==7) g.weekSales=g.weekTrends=g.weekMask=0;
            g.today=g.earnedToday=g.collected=0;
        }

        // Credit is never an operating sale, and cannot unlock a profit goal.
        public bool CollectRewards()
        {
            int credit=Math.Min(Rewards,MaxCash-Cash);
            if (credit<=0) return false;
            book.cash+=credit;
            Ledger.goals.collected+=credit;
            Ledger.goals.paidTotal+=credit;
            Ledger.goals.pending-=credit;
            return true;
        }

        bool ValidGoals()
        {
            var g=Ledger.goals;
            int days=Hours==ShopHours.Closed ? Day : Day-1;
            if ((uint)g.saleDays>days || (uint)g.trendDays>g.saleDays || (uint)g.profitDays>g.saleDays ||
                (uint)g.volumeWeeks>Week || (uint)g.trendWeeks>Week || (uint)g.weekSales>7*100 ||
                (uint)g.weekTrends>WeekDay || (uint)g.weekMask>3 || (uint)g.today>7 || (uint)g.career>=1u<<CareerReward.Length ||
                (uint)g.bestRating>100 || g.lifetimeSales<g.weekSales || g.pending<0 || g.paidTotal<0 ||
                g.collected<0 || g.collected>g.paidTotal || (uint)g.earnedToday>MostInOneDay ||
                g.gifts<0 || g.gifts%20!=0 ||
                g.gifts>300L*Math.Max(0,Day-book.since+(Ledger.gifted ? 1 : 0)) || !ValidCareer(days) ||
                Hours!=ShopHours.Closed && (g.today!=0 || g.earnedToday!=0) ||
                EarnedWeekly(0)!=(g.weekSales>=WeekTarget) || EarnedWeekly(1)!=(g.weekTrends>=WeekTrendDays) ||
                Earned(Milestone.WiderShop) && FloorLevel==0 || Earned(Milestone.FirstHire) && Staff==0 ||
                Earned(Milestone.Branch) && Branches==0 || Earned(Milestone.WellLoved) && BestRating<RatingTarget)
                return false;
            long earned=(long)g.saleDays*DailyReward[0]+(long)g.trendDays*DailyReward[1]+
                (long)g.profitDays*DailyReward[2]+(long)g.volumeWeeks*VolumeReward+(long)g.trendWeeks*TrendReward+g.gifts;
            for(int i=0;i<CareerReward.Length;i++) if (Earned((Milestone)i)) earned+=CareerReward[i];
            return earned==g.paidTotal+g.pending;
        }
    }
}
