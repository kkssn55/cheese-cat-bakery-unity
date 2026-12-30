using System;

namespace CheeseCat
{
    public enum Pressure { Clear, Busy, SoldOut, Full, ShortOfFunds, OffMenu, Price, Late, Ready }
    public enum Suggestion { Prepare, Goal, Price, Match, Offer, Ledger, Assign, Collect, Rest, EditMenu, Send, Serve, Introduce }

    // This observation makes no changes to the store, even while drawing previews.
    public readonly struct Advice
    {
        public readonly Pressure Problem;
        public readonly Suggestion Action;
        public readonly Bread Bread;
        // Queue counts only the line behind the visitor. Orders and Missing
        // count the same tickets, including the current order until checkout.
        public readonly int Queue, Orders, Seconds, Missing;
        public readonly FitOut? Project;
        // The left-hand shortcut changes a waiting order or addresses an
        // immediate blocker. Don't promote a passive ledger or a rest report.
        public bool CounterFirst => Action switch
        {
            Suggestion.Match or Suggestion.Price or Suggestion.Goal or Suggestion.Serve or
                Suggestion.Collect or Suggestion.Prepare or Suggestion.Introduce or Suggestion.Assign => true,
            Suggestion.Offer => Seconds>0,
            Suggestion.EditMenu => Problem==Pressure.Full || Problem==Pressure.ShortOfFunds,
            _ => false
        };

        public Advice(Pressure problem,Suggestion action,Bread bread,int queue,int seconds,int missing,FitOut? project,bool atCounter=false)
        {
            Problem=problem;
            Action=action;
            Bread=bread;
            Queue=queue;
            Orders=queue+(atCounter ? 1 : 0);
            Seconds=seconds;
            Missing=missing;
            Project=project;
        }
    }

    public readonly struct Investment
    {
        public readonly FitOut Item;
        public readonly int Cost, Shortfall, Balance;
        internal static bool InReach(int price,int shortfall) => price>0 && shortfall*10<=price*3;
        public bool Preview => InReach(Cost,Shortfall);
        public readonly bool Ready;
        internal Investment(FitOut item,int price,int cash,bool ready)
        {
            Item=item;
            Cost=price;
            Shortfall=Math.Max(0,price-cash);
            Balance=cash-price;
            Ready=ready;
        }
    }

    // Captured only when reading an open estimate. Keep the current till
    // and the next opening balance separate through the final guest's exit.
    public readonly struct InvestmentBudget
    {
        public readonly Investment Offer;
        public readonly Bread Bread;
        public readonly int Ingredient, Available, Wages;
        public readonly bool Tomorrow;
        public int Missing => Offer.Ready ? Math.Max(0,Ingredient-Available) : 0;

        internal InvestmentBudget(Investment offer, (Bread bread,int cost) piece,
            int available, int wages, bool tomorrow)
        {
            Offer=offer;
            Bread=piece.bread;
            Ingredient=piece.cost;
            Available=available;
            Wages=wages;
            Tomorrow=tomorrow;
        }
    }

    // The amount at the till can differ from the loaf's price tag. A
    // guest can leave a tip, buy milk, or trigger a paid dispatch.
    public readonly struct ProjectSale
    {
        public readonly int Day, Guest, Tag, Ticket, Counter, Outlet, Drink, Milk;
        public readonly Bread Bread;
        public readonly bool Discount;
        public readonly InvestmentBudget After;
        public int Net => Counter+Outlet-Milk;
        public int TagPrice => BakeryBusiness.TagPrice(Bread,Tag);
        public int Tips => Counter-Ticket-Drink;

        internal ProjectSale(BakeryBusiness shop,BakeryBusiness paid,FitOut item,bool discount)
        {
            Day=shop.Day;
            Guest=shop.Completed;
            Bread=shop.Wanted;
            Tag=shop.PricePercent(Bread);
            Discount=discount;
            Ticket=discount ? shop.Deal : shop.Price(Bread);
            Counter=paid.LastPrice;
            Drink=paid.Report.drinks-shop.Report.drinks;
            Outlet=paid.BranchIncome-shop.BranchIncome;
            Milk=paid.Materials-shop.Materials;
            After=paid.BudgetFor(item);
        }
    }

    public sealed partial class BakeryBusiness
    {
        public FitOut? TrackedProject => book.investment==0 ? null : (FitOut?)(book.investment-1);

        // Funds, an occupied oven and today's extension limit are temporary. A player
        // can save for that purchase, but not for a missing prerequisite or a sold-out tier.
        public bool CanTrack(FitOut item) =>
            Continuous && (uint)item<=(uint)FitOut.SideOven && (item<=FitOut.Oven ? !Owns(item) : RoomFor(item));

        bool ValidInvestment() => book.investment==0 ||
            book.investment>0 && book.investment<=(int)FitOut.SideOven+1 && CanTrack((FitOut)(book.investment-1));

        public bool TrackProject(FitOut? item)
        {
            if (!Continuous || item.HasValue && !CanTrack(item.Value)) return false;
            book.investment=item.HasValue ? (int)item.Value+1 : 0;
            return true;
        }

        public Investment Project(FitOut option)
        {
            if ((uint)option>(uint)FitOut.SideOven) throw new ArgumentOutOfRangeException(nameof(option));
            bool machine=option<=FitOut.Oven;
            int cost=machine ? UpgradePrice(option) : ExpansionPrice(option);
            return new Investment(option,cost,Cash,machine ? !Owns(option) && CanInvest(cost) : CanExpand(option));
        }

        // Price just one piece for the earliest ticket the paid trays cannot
        // cover. This estimate does not set a goal or promise a future sale.
        public (Bread bread,int cost) NextPiece() =>
            (PreviewTomorrow ? NextCounter() : this).UncoveredPiece();

        // For the calendar, not a quote. Only the open estimate may simulate
        // tomorrow's payroll on a copy. Never hint that a purchase is safe on
        // the last walk to the door, or when there is no offer to accept.
        public int? CounterReserveGap(Investment offer) =>
            offer.Ready ? ReserveAfter(offer.Balance) : null;

        int? ReserveAfter(int remaining)
        {
            if (!Continuous || PreviewTomorrow || remaining<0) return null;
            if (remaining>=CostCeiling) return 0;
            return Math.Max(0,UncoveredPiece().cost-remaining);
        }

        public InvestmentBudget BudgetFor(FitOut option)
        {
            var offer=Project(option);
            if (!PreviewTomorrow || !offer.Ready)
                return new InvestmentBudget(offer,NextPiece(),offer.Balance,0,PreviewTomorrow);

            // A new table can change tomorrow's orders, and pay is capped
            // by the cash left after the purchase. Run the same closing
            // tick on an isolated book. Never forecast a sale or a bonus.
            var store=new BakeryBusiness(Snapshot());
            if (!store.Improve(option)) throw new InvalidOperationException("Invalid investment preview");
            store.Advance(-VisitTime);
            return new InvestmentBudget(offer,store.UncoveredPiece(),store.Cash,store.YesterdayWages,true);
        }

        public bool WaitingForKitchen(FitOut item) => (uint)item<=(uint)FitOut.Oven && Step!=BakeStep.Empty;
        public bool WaitingForDay(FitOut item) => item>=FitOut.Floor && item<=FitOut.Branch && Expanded;

        // Only for an open price sheet, never the per-frame HUD. Use the
        // real till on a private book. A shipment may consume a loaf needed
        // later, and tomorrow's wages can still leave a material shortfall.
        public bool SaleBeforeProject(FitOut item,out ProjectSale quote)
        {
            quote=default;
            if (!CanTrack(item) || !CanServe && Deal==0) return false;
            var now=Project(item);
            if (now.Ready)
            {
                if (BudgetFor(item).Missing==0) return false;
            }
            else if (now.Shortfall==0 || WaitingForKitchen(item) || WaitingForDay(item)) return false;
            bool discount=!CanServe;
            var paid=new BakeryBusiness(Snapshot());
            if (discount ? !paid.Haggle() : !paid.Serve()) return false;
            quote=new ProjectSale(this,paid,item,discount);
            return true;
        }

        // Only the sale. A purchase always requires its own later action.
        public bool SellBeforeProject(ProjectSale shown)
        {
            if (!SaleBeforeProject(shown.After.Offer.Item,out var current) || !current.Equals(shown)) return false;
            return shown.Discount ? Haggle() : Serve();
        }

        (Bread bread,int cost) UncoveredPiece()
        {
            for (int i=Completed;i<Guests;i++)
            {
                var bread=Request(i);
                int alreadyClaimed=0;
                for (int earlier=Completed;earlier<i;earlier++)
                    if (Request(earlier)==bread) alreadyClaimed++;
                if (Reserved(bread)<=alreadyClaimed)
                    return (bread,BatchCost(ShopMenu.Get(bread),1));
            }
            return (Bread.None,0);
        }

        // Shelf tickets alone. A reference for the next purchase, not an
        // earnings forecast. Paid trays, tips and future costs stay out of it.
        public int ShelfValue
        {
            get
            {
                int total=0;
                for (int i=1;i<ShopMenu.Slots;i++)
                {
                    var id=(Bread)i;
                    if (Stock(id)>0) total+=Stock(id)*Price(id);
                }
                return total;
            }
        }

        public FitOut? NextProject
        {
            get
            {
                if (Tables==2) return FitOut.Tables;
                if (FloorLevel==0) return FitOut.Floor;
                if (Staff==0) return FitOut.Staff;
                if (!Owns(FitOut.Showcase)) return FitOut.Showcase;
                if (!Owns(FitOut.Oven)) return FitOut.Oven;
                if (!Owns(FitOut.SideOven)) return FitOut.SideOven;
                if (!Owns(FitOut.Mixer)) return FitOut.Mixer;
                if (Branches==0) return FitOut.Branch;
                if (FloorLevel==1) return FitOut.Floor;
                if (Staff==1) return FitOut.Staff;
                return Branches<2 ? FitOut.Branch : (FitOut?)null;
            }
        }

        public int WaitingBehind => !Continuous || Customer==BuyerStep.None ? 0 :
            GuestLine.At(2,VisitTime).Shown ? 2 : 1;

        public bool NeedsRestAt(int i) => (uint)i<Staff && Fatigue(i)>=80 && Efficiency(i)<100 &&
            Role(i)!=Duty.Rest && !AtWorkWithTray(i);

        public int NeedsRest
        {
            get
            {
                int tired=-1;
                for (int i=0;i<Staff;i++)
                    if (NeedsRestAt(i) && (tired<0 || Fatigue(i)>Fatigue(tired))) tired=i;
                return tired;
            }
        }

        // A rested cat can relieve a tired colleague. Keep a delivery
        // uninterrupted, and never change the roster just by reading the hint.
        public int ShiftReview
        {
            get
            {
                int resting=-1;
                for (int i=0;i<Staff;i++)
                    if (Role(i)==Duty.Rest && (resting<0 || RestMs(i)<RestMs(resting))) resting=i;
                if (resting>=0 && RestMs(resting)==0) return resting;
                int tired=NeedsRest;
                return tired>=0 ? tired : resting;
            }
        }

        // Offer the main oven before Cheese sets off. The side oven and a
        // tray in someone's hands never need another pickup. Prefer keeping
        // the till covered and don't interrupt a break that's still running.
        // In a hand-made batch leave the owner's pickup shortcut intact as
        // soon as the bell rings. Hiring a runner never turns automation on.
        public int RunnerCandidate
        {
            get
            {
                if (!Continuous || Staff==0 || Runner>=0 || Collecting ||
                    Step!=BakeStep.InOven && !(Automatic && Step==BakeStep.Ready) ||
                    Batch.Id!=Wanted) return -1;
                int backup=-1;
                for (int i=0;i<Staff;i++)
                {
                    if (!CanAssign(i,Duty.Serving) || Role(i)==Duty.Rest && RestMs(i)>0) continue;
                    if (Role(i)!=Duty.Register) return i;
                    backup=i;
                }
                return backup;
            }
        }

        public Advice InspectCounter()
        {
            var id=Wanted;
            int seconds=Customer==BuyerStep.Waiting ? (Visit+Patience-VisitTime+999)/1000 : 0;
            int queue=WaitingBehind, missing=0;
            for (int i=1;i<=queue;i++) if (!InCase(i)) missing++;
            if (id!=Bread.None && Stock(id)==0) missing++;
            FitOut? next=NextProject;
            Advice Tip(Pressure problem,Suggestion action,Bread bread) =>
                new Advice(problem,action,bread,queue,seconds,missing,TrackedProject ?? next,id!=Bread.None);

            if (id!=Bread.None && Reserved(id)==0)
            {
                bool full=Space==0;
                if (full || BatchCost(ShopMenu.Get(id),1)>Cash)
                {
                    if (full && !Owns(FitOut.Showcase)) next=FitOut.Showcase;
                    var blocked=full ? Pressure.Full : Pressure.ShortOfFunds;
                    var offer=Substitute;
                    if (offer!=Bread.None) return Tip(blocked,Suggestion.Offer,offer);
                    var pick=Stranded;
                    if (pick!=Bread.None) return Tip(blocked,Suggestion.Introduce,pick);
                    if (!full && Sample) return Tip(blocked,Suggestion.Prepare,Bread.Cheese);
                    return Tip(blocked,Suggestion.EditMenu,id);
                }
            }
            if (id!=Bread.None && !WillPay(id,Limit))
            {
                if (Staff==0 && Tables>2) next=FloorLevel==0 ? FitOut.Floor : FitOut.Staff;
                return Tip(Pressure.Price,CanTakePayment(Deal) ? Suggestion.Match : Suggestion.Price,id);
            }
            if (CanServe) return Tip(Pressure.Ready,Suggestion.Serve,id);
            if (id!=Bread.None && Stock(id)==0)
            {
                if (Automatic && Goal(id)==0 && Reserved(id)==0)
                    return Tip(Pressure.OffMenu,Suggestion.Goal,id);
                if (Step==BakeStep.Ready || Step==BakeStep.OnTray)
                    return Tip(Pressure.Late,RunnerCandidate>=0 ? Suggestion.Assign : Suggestion.Collect,id);
                if (Reserved(id)>0 || Step==BakeStep.InOven)
                {
                    if (Tables>2 && Staff>0 && !Owns(FitOut.SideOven))
                        next=Owns(FitOut.Oven) ? FitOut.SideOven : FitOut.Oven;
                    return Tip(Pressure.Busy,RunnerCandidate>=0 ? Suggestion.Assign :
                        next.HasValue ? Suggestion.Ledger : Suggestion.EditMenu,id);
                }
                return Tip(Pressure.SoldOut,Suggestion.Prepare,id);
            }
            if (Cashier<0 && Report.tooDear>0 && (CanAssign(0,Duty.Register) || CanAssign(1,Duty.Register)) && ClerkMatches>0)
                return Tip(Pressure.Price,Suggestion.Assign,Report.priceMiss);
            if (NeedsRest>=0) return Tip(Pressure.Late,Suggestion.Rest,id);
            for (int i=0;i<Branches;i++)
                if (!AutoShip(i) && CanShip(i)) return Tip(Pressure.Clear,Suggestion.Send,Contract(i).Bread);
            return Tip(Pressure.Clear,next.HasValue ? Suggestion.Ledger : Suggestion.EditMenu,SuggestSpecial);
        }
    }
}
