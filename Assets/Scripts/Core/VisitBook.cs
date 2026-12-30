using System;

namespace CheeseCat
{
    public enum Familiar { Calico, Milk, Choco, Spectacles, Cookie, Pepper }

    // Calendar days are separate from short trading days. All fields default
    // to zero for older books. No device clock access in the simulation.
    [Serializable]
    public struct VisitBook
    {
        public const int Trays=12, Orders=10, Earnings=210, FestivalOrders=4, FestivalGold=5;
        public int date, stamps, displayed, sold, revenue, festival, faces;
        public bool collected, festivalPaid;

        public int Week => (date+2)/7+1; // 1970-01-01 was a Thursday. Monday starts a new fair.
        public Bread Request => Week%2==0 ? Bread.Cheese : Bread.Croissant;
        public int DaysLeft => 7-(date+2)%7;
        public int Prize => (sold==0 ? stamps%7+1 : stamps)==7 ? 14 : 7;
        public bool Complete => sold==Orders && displayed==Trays && revenue==Earnings;
        public bool FairComplete => festival==FestivalOrders;
        public int Reward => (Complete && !collected ? Prize : 0) +
            (FairComplete && !festivalPaid ? FestivalGold : 0);

        internal static int At(long utc) => (int)((utc+9*3600)/86400)+1; // midnight in Korea

        internal void Start(int today)
        {
            int lastWeek=Week;
            date=today;
            displayed=sold=revenue=0;
            collected=false;
            if (lastWeek==Week) return;
            festival=0;
            festivalPaid=false;
        }

        internal void Sale(Bread id,int price)
        {
            if (sold==0) stamps=stamps%7+1;
            sold=Math.Min(Orders,sold+1);
            revenue=Math.Min(Earnings,revenue+price);
            if (id==Request) festival=Math.Min(FestivalOrders,festival+1);
        }
    }

    public enum FairChoice { Neither, Keep, Change }

    // Compare the active board with one featuring only the requested
    // loaf. If already on that board, compare going back to rotation.
    // None of these counts can award a stamp or book the weekly bonus.
    public readonly struct FairPlan
    {
        public readonly Bread Bread;
        public readonly int Date,Day,Guest,Need,Current,Alternative,Price,Goal,Stock,Preparing;
        public readonly bool Automatic,Tomorrow;
        public readonly int Cost;
        public readonly GoalEstimate Supply;
        public readonly MenuEstimate Now,Other,NowBread,OtherBread;

        // Count progress only up to the remaining weekly goal. When both
        // boards can finish it, a fifth sale only affects the bakery margin.
        // Never add the collectible prize to a forecast or assume a sale.
        public int RemainingNow => Math.Max(0,Need-NowBread.Covered);
        public int RemainingOther => Math.Max(0,Need-OtherBread.Covered);
        public int ProgressChange => RemainingNow-RemainingOther;
        public int MarginChange => Other.CoveredMargin-Now.CoveredMargin;
        public bool SupplyBlocked => Supply.Missing>0 && Supply.Batch==0 || Supply.SpaceAtTargets<0;

        // Leave both actions neutral if the player must decide which
        // outcome matters more, or the next batch needs their attention.
        public FairChoice Advantage
        {
            get
            {
                if (!Automatic || Goal==0 || SupplyBlocked ||
                    OtherBread.Requests==0 || OtherBread.Buyers==0) return FairChoice.Neither;
                int margin=MarginChange, progress=ProgressChange;
                if (margin==0 && progress==0) return FairChoice.Neither;
                if (margin>=0 && progress>=0) return FairChoice.Change;
                if (margin<=0 && progress<=0) return FairChoice.Keep;
                return FairChoice.Neither;
            }
        }

        internal FairPlan(BakeryBusiness store,BakeryBusiness trial,bool tomorrow,MenuEstimate now,
            MenuEstimate other,MenuEstimate nowBread,MenuEstimate otherBread)
        {
            var v=store.Visits;
            Bread=v.Request;
            Date=v.date;
            Day=store.Day;
            Guest=store.Completed;
            Need=VisitBook.FestivalOrders-v.festival;
            Current=store.MenuSelection;
            Alternative=trial.MenuSelection;
            Cost=trial.BatchCost(ShopMenu.Get(Bread),1);
            Supply=trial.EstimateGoal(Bread,store.Goal(Bread));
            Price=store.Price(Bread);
            Goal=store.Goal(Bread);
            Stock=Supply.Stock;
            Preparing=Supply.Making;
            Automatic=store.Automatic;
            Tomorrow=tomorrow;
            Now=now;
            Other=other;
            NowBread=nowBread;
            OtherBread=otherBread;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public VisitBook Visits => book.visits;
        public int VisitGold => book.visitGold;

        public bool CompareFair(out FairPlan plan)
        {
            plan=default;
            var v=Visits;
            if (!Continuous || v.date==0 || v.FairComplete || !Known(v.Request)) return false;
            int selected=Bit(v.Request);
            if (MenuSelection==selected) selected=0;
            var now=PreviewTomorrow ? NextCounter() : this;
            var trial=new BakeryBusiness(now.Snapshot());
            if (!trial.PostMenu(selected)) return false;
            int tag=now.PricePercent(v.Request);
            plan=new FairPlan(this,trial,PreviewTomorrow,
                now.EstimateBoard(MenuSelection),trial.EstimateBoard(selected),
                now.Estimate(v.Request,tag),trial.Estimate(v.Request,tag));
            return true;
        }

        // Keep the promised loaf and hand-picked goals. The caller must
        // return to the calendar to collect after the actual payments.
        public bool PostFair(FairPlan shown) =>
            CompareFair(out var current) && current.Equals(shown) && PostMenu(shown.Alternative);

        public bool VisitDay(long utc)
        {
            if (!Continuous || utc<=0 || utc<SavedUtc || utc>MaxUtc) return false;
            int date=VisitBook.At(utc);
            if (date<=Visits.date) return false;
            book.visits.Start(date);
            return true;
        }

        public bool Recognise(Familiar cat)
        {
            if (cat==Familiar.Cookie || cat==Familiar.Pepper)
                return Staff>(int)cat-(int)Familiar.Cookie;
            return (uint)cat<4 && (Visits.faces & (1<<(int)cat))!=0;
        }

        public bool Meet(Familiar cat)
        {
            if (Visits.date==0 || (uint)cat>=4 || Recognise(cat)) return false;
            book.visits.faces|=1<<(int)cat;
            return true;
        }

        public int AlbumSize
        {
            get
            {
                int count=Staff;
                for (int i=0;i<4;i++) if (Recognise((Familiar)i)) count++;
                return count;
            }
        }

        public bool CanCollectVisit => Visits.Reward>0 && Cash<=MaxCash-Visits.Reward;

        // The open page names both the date and the exact payout. A stale tap
        // can't collect a different prize, or a second copy of this one.
        public bool CollectVisit(int date,int expected)
        {
            if (!CanCollectVisit || date!=Visits.date || expected!=Visits.Reward) return false;
            book.visits.collected=Visits.Complete;
            book.visits.festivalPaid=Visits.FairComplete;
            book.cash+=expected;
            book.visitGold+=expected;
            return true;
        }

        bool ValidVisits()
        {
            var v=Visits;
            // At most one carried claim plus today's sales. A single award
            // requires real play, even if the calendar jumps multiple days.
            if ((uint)VisitGold>(Guests+1)*(14+VisitBook.FestivalGold)) return false;
            if (v.date==0) return VisitGold==0 && v.Equals(default(VisitBook));
            return Continuous && v.date>0 && v.date<=VisitBook.At(MaxUtc) &&
                (uint)v.stamps<=7 && (uint)v.faces<=15 && (uint)v.sold<=VisitBook.Orders &&
                (uint)v.revenue<=VisitBook.Earnings && (uint)v.displayed<=VisitBook.Trays &&
                (uint)v.festival<=VisitBook.FestivalOrders &&
                (v.sold==0 ? v.revenue==0 : v.stamps>0 && v.revenue>=v.sold) &&
                (v.festival==0 || v.stamps>0) && (!v.collected || v.Complete) &&
                (!v.festivalPaid || v.FairComplete);
        }
    }
}
