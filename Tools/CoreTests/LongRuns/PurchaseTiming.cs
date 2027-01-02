using System;
using System.Globalization;
using System.IO;
using CheeseCat;

// Decision tests at the ordinary opening balance. No seed customers, grants,
// orders outside the board, mission rewards or changes to the player's save.
static class PurchaseTiming
{
    const int Step=50, Duration=300000;
    enum Policy { Start, Sale, Quote, Seven, Minute, Skip }
    static int checks;

    static void Verify(BakeryBusiness s,int time)
    {
        checks++;
        if (!BakeryBusiness.TryRestore(s.Snapshot(),out var restored) || s.Cash<0 || s.Space<0 ||
            s.Space+s.Reserved(Bread.Cheese)+s.Reserved(Bread.Croissant)!=s.Capacity ||
            s.Cash!=restored.Cash || s.Space!=restored.Space || s.Tables!=restored.Tables ||
            s.NextPiece()!=restored.NextPiece() || s.Step!=restored.Step ||
            !s.RecentChange.Equals(restored.RecentChange) || !s.Report.Equals(restored.Report))
            throw new InvalidOperationException($"Inconsistent shop after {time} ms, day {s.Day}");
    }

    static ShopRun Open(int board,int tag,int cheese,int croissant,Bread last=Bread.Croissant)
    {
        var s=new BakeryBusiness();
        s.StartService();
        var run=new ShopRun(s);
        run.Automate(true);
        Bread other=last==Bread.Cheese ? Bread.Croissant : Bread.Cheese;
        if (!s.PostMenu(board) || !s.SetTag(other,tag) || !s.SetTag(last,tag) ||
            !s.SetGoal(Bread.Cheese,cheese) || !s.SetGoal(Bread.Croissant,croissant))
            throw new InvalidOperationException("Cannot set opening policy");
        Verify(s,0);
        return run;
    }

    sealed class Ledger
    {
        public int First=-1, Paid, Missed, Empty, Expensive, CashFlow, FundsMs, Served, Deals;

        public bool Advance(ShopRun run,int time,bool help)
        {
            var s=run.Store;
            int day=s.Day, cash=s.Cash, missed=s.Missed, served=s.Served;
            int expensive=s.PriceLosses, empty=s.Report.empty;
            s.Advance(Step);
            run.Tick(Step/1000f);
            if (help && time%500==0)
            {
                if (s.Serve()) Served++;
                else if (s.Haggle()) Deals++;
            }
            CashFlow+=s.Cash-cash;
            if (s.Step==BakeStep.Empty && s.Refill().Problem==BakeProblem.Funds)
                FundsMs+=Step;
            // A day rolls after the last guest has walked out. This sample
            // interval cannot contain both the final sale and the reset.
            if (day!=s.Day)
            {
                if (s.Served+s.Missed!=0) throw new Exception("Missed the first guest");
                return false;
            }
            Missed+=s.Missed-missed;
            Empty+=s.Report.empty-empty;
            Expensive+=s.PriceLosses-expensive;
            if (s.Served==served) return false;
            Paid+=s.Served-served;
            if (First<0) First=time;
            return true;
        }
    }

    static bool Buy(Policy policy,int time,int first,int remaining,int cost)
    {
        switch (policy)
        {
            case Policy.Start: return true;
            case Policy.Sale: return first>=0;
            case Policy.Quote: return first>=0 && remaining>=cost;
            case Policy.Seven: return first>=0 && remaining>=7;
            case Policy.Minute: return time>=60000;
            case Policy.Skip: return false;
            default: throw new ArgumentOutOfRangeException(nameof(policy));
        }
    }

    static void Tables(TextWriter output,int board,int tag,int cheese,int croissant,
        bool help,int cadence,Policy policy)
    {
        var run=Open(board,tag,cheese,croissant);
        var s=run.Store;
        var log=new Ledger();
        int start=s.Cash, timeBought=-1, paid=0, after=-1, cost=0, nextSale=-1, stock=0;
        Bread bread=Bread.None;
        for (int t=0;t<=Duration;t+=Step)
        {
            if (t>0 && log.Advance(run,t,help) && timeBought>=0 && nextSale<0) nextSale=t;
            if (t%cadence==0 && timeBought<0)
            {
                var next=s.BudgetFor(FitOut.Tables);
                var p=next.Offer;
                if (p.Ready && Buy(policy,t,log.First,next.Available,next.Ingredient))
                {
                    stock=s.Capacity-s.Space;
                    timeBought=t;
                    paid=p.Cost;
                    bread=next.Bread;
                    cost=next.Ingredient;
                    if (!s.Improve(FitOut.Tables) || s.Cash!=p.Balance || s.Tables!=4 ||
                        s.Improve(FitOut.Tables))
                        throw new InvalidOperationException("Invalid table purchase");
                    after=s.Cash;
                    if (next.Wages!=0 || after!=next.Available || s.NextPiece()!=(bread,cost))
                        throw new InvalidOperationException("Displayed quote changed after paying");
                    Verify(s,t);
                }
            }
            if (t%10000==0) Verify(s,t);
        }
        if (s.Cash!=start+log.CashFlow-paid) throw new Exception("Table cost paid twice");
        output.WriteLine(string.Join("\t",board,tag,cheese,croissant,help?1:0,cadence,policy,
            log.First,timeBought,after,cost,bread,stock,nextSale,log.Paid,log.Served,log.Deals,
            log.Missed,log.Empty,log.Expensive,log.CashFlow,s.Cash,log.FundsMs,s.OnDisplay,s.Day));
    }

    // Both tags start high. Only the most recently edited product is
    // eligible for undo, and only after the displayed sample is complete.
    static void Reaction(TextWriter output,int board,Bread last,int tag,int cheese,
        int croissant,bool undo)
    {
        var run=Open(board,tag,cheese,croissant,last);
        var s=run.Store;
        int start=s.Cash, seen=-1, reverted=-1;
        var log=new Ledger();
        var sample=default(CounterSample);
        for (int t=Step;t<=Duration;t+=Step)
        {
            log.Advance(run,t,false);
            if (seen<0 && s.RecentChange.Complete)
            {
                sample=s.RecentChange;
                seen=t;
                if (sample.kind!=ChangeKind.Price || sample.bread!=last || sample.before!=100 ||
                    sample.after!=tag) throw new Exception("Wrong sample");
                if (undo && sample.tooDear>0)
                {
                    var other=last==Bread.Cheese ? Bread.Croissant : Bread.Cheese;
                    int cash=s.Cash, stock=s.Space, sold=s.Served;
                    if (!s.RevertChange(sample) || s.RevertChange(sample) || s.Cash!=cash ||
                        s.Space!=stock || s.Served!=sold || s.PricePercent(last)!=100 ||
                        s.PricePercent(other)!=tag || s.RecentChange.guests!=0)
                        throw new Exception("Undo touched another price, stock, or the ledger");
                    reverted=t;
                }
                Verify(s,t);
            }
            if (t%10000==0) Verify(s,t);
        }
        if (seen<0 || start+log.CashFlow!=s.Cash) throw new Exception("Incomplete price comparison");
        output.WriteLine(string.Join("\t",board,last,tag,cheese,croissant,undo?1:0,seen,
            sample.orders,sample.bought,sample.tooDear,sample.empty,reverted,log.First,log.Paid,
            log.Missed,log.Empty,log.Expensive,log.CashFlow,s.Cash,log.FundsMs,s.OnDisplay,s.Day));
    }

    // Inspect the same first eligible live ticket on two fresh walks.
    // Keep the cook on the floor. Rebuilding only from a save would reset
    // her position and could change the next batch and the price of waiting.
    static void Ticket(TextWriter output,int pair,int board,int tag,int cheese,int roll,FitOut item,bool sell)
    {
        var run=Open(board,tag,cheese,roll);
        var s=run.Store;
        if (!s.TrackProject(item)) throw new Exception("Invalid project");
        var log=new Ledger();
        int time=-1, start=0, before=0, raw=0, change=0, next=0, buy=-1, after=-1, cost=0;
        int revisit=-1, due=-1, reserve=-1, bought=0, soldByRevisit=-1;
        ProjectSale quote=default;
        for (int t=Step;t<=180000;t+=Step)
        {
            log.Advance(run,t,false);
            if (t%500!=0) continue;
            if (time<0 && t<=120000 && s.SaleBeforeProject(item,out quote))
            {
                time=t;
                start=s.Cash;
                before=log.Paid;
                var previous=s.BudgetFor(item);
                raw=previous.Offer.Cost;
                next=previous.Missing;
                if (quote.After.Offer.Balance!=start+quote.Net-raw || quote.Net<=0 ||
                    !BakeryBusiness.TryRestore(s.Snapshot(),out var copy) ||
                    !copy.SaleBeforeProject(item,out var restored) || !quote.Equals(restored) ||
                    !copy.SellBeforeProject(restored) || copy.SellBeforeProject(restored) ||
                    copy.Cash!=start+quote.Net || !copy.BudgetFor(item).Equals(quote.After) ||
                    copy.TrackedProject!=item || copy.Purchases!=0)
                    throw new Exception("Selling from the saved quote did not match the ticket");
                Verify(s,t);
                Verify(copy,t);
                if (sell)
                {
                    if (!s.SellBeforeProject(quote) || s.SellBeforeProject(quote) ||
                        s.Cash!=copy.Cash || !s.BudgetFor(item).Equals(quote.After) || s.Owns(item))
                        throw new Exception("Selling altered the price or paid for the expansion");
                    log.Paid++;
                    if (log.First<0) log.First=t;
                    change=quote.Net;
                }
                else if (s.Cash!=start || !previous.Equals(s.BudgetFor(item)))
                    throw new Exception("Preview changed the store");
                Verify(s,t);
            }
            // The store can start a new batch while we go back to the
            // calendar. Read its current price again. Never auto-accept.
            if (time>=0 && t>=time+2000 && buy<0)
            {
                var q=s.BudgetFor(item);
                if (revisit<0)
                {
                    revisit=s.Cash;
                    due=q.Offer.Shortfall;
                    reserve=q.Missing;
                    soldByRevisit=log.Paid-before;
                }
                if (q.Offer.Ready && q.Missing==0)
                {
                    buy=t;
                    bought=q.Offer.Cost;
                    cost=q.Ingredient;
                    if (!s.Improve(item) || s.Improve(item) || s.TrackedProject.HasValue ||
                        s.Cash!=q.Offer.Balance || !s.Owns(item))
                        throw new Exception("Expansion cost changed or was charged twice");
                    after=s.Cash;
                    Verify(s,t);
                }
            }
        }
        if (s.Cash!=40+change+log.CashFlow-bought)
            throw new Exception("Final cash does not reconcile");
        Verify(s,180000);
        if (time<0 && sell) return;
        output.WriteLine(string.Join("\t",pair,board,tag,cheese,roll,item,time,time<0?"None":sell?"Sell":"Wait",
            quote.Day,quote.Guest,quote.Bread,quote.Discount?1:0,start,raw,next,quote.Net,
            quote.After.Offer.Shortfall,quote.After.Missing,quote.After.Tomorrow?1:0,revisit,due,reserve,soldByRevisit,
            buy,after,cost,log.Paid,log.Missed,log.Empty,log.Expensive,s.Cash,log.FundsMs));
    }

    public static void Tickets()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        using var output=new StreamWriter("tickets.tsv");
        output.WriteLine("id\tboard\ttag\tg1\tg2\tproject\tms\tchoice\tday\tguest\tbread\tdiscount\tstart\tprice"+
            "\tmissing\tnet\tshort\treserve\ttomorrow\trevisit\tdue\tlow\tsoldByRevisit\tpurchase\tafter"+
            "\tneeded\tpaid\tmissed\tempty\tover\tcash\tfundsMs");
        int id=0;
        int onlyCheese=1<<(int)Bread.Cheese, onlyRoll=1<<(int)Bread.Croissant;
        foreach (int board in new[]{0,onlyCheese,onlyRoll})
        foreach (int tag in new[]{70,80,90,100,110,120,130,140,150,160})
        foreach (int cheese in board==onlyRoll ? new[]{3} : new[]{1,2,3,5})
        foreach (int roll in board==onlyCheese ? new[]{2} : new[]{1,2,3,5})
        foreach (var item in new[]{FitOut.Tables,FitOut.Showcase})
        {
            id++;
            Ticket(output,id,board,tag,cheese,roll,item,false);
            Ticket(output,id,board,tag,cheese,roll,item,true);
        }
        Console.WriteLine($"tickets.tsv · {id} opening policies · {checks:N0} books checked");
    }

    // Use both buttons from the same saved state. The bread key only
    // reserves pickups. Both paths knead when ready and switch to the
    // same automatic refill policy after the first batch is paid.
    public static void OpeningTables()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        using var output=new StreamWriter("opening_tables.tsv");
        output.WriteLine("cash\tgoal\ttag\tpinned\thelp\ttablesFirst\tbefore\tafter\tgap\tbatch\tbill\tbalance"+
            "\tpaidAt\tfirstSale\tboughtAt\tsales60\tcash60\tsales180\tcash180\tmissed\tstarvedMs\ttables\tday");
        int pairs=0;
        foreach (int cash in new[]{35,39,40,44,45})
        foreach (int goal in new[]{2,3})
        foreach (int tag in new[]{90,100,110,120})
        foreach (bool pinned in new[]{false,true})
        foreach (bool help in new[]{false,true})
        {
            var book=new ShopBook{cash=cash,opening=cash};
            int? expected=null;
            for (int tables=0;tables<=1;tables++)
            {
                if (!BakeryBusiness.TryRestore(book.Copy(),out var s)) throw new Exception("Bad new shop");
                s.StartService();
                var run=new ShopRun(s);
                if (!s.SetGoal(Bread.Cheese,goal) || !s.SetTag(Bread.Cheese,tag) ||
                    !s.SetTag(Bread.Croissant,tag)) throw new Exception("Bad price or stock");
                if (run.BatchOffer.Id!=Bread.Cheese) break;
                if (pinned && !run.SelectPortions(run.BatchOffer,goal)) throw new Exception("No quantity");
                var quote=run.FirstTrayAfterTables();
                if (!quote.Reduced) break;
                if (quote.Count!=goal || quote.Bread!=Bread.Cheese || quote.Manual!=pinned ||
                    quote.Preparing || s.Materials!=0 || s.Purchases!=0 || s.Cash!=cash)
                    throw new Exception("Wrong opening tray");
                if (expected.HasValue && quote.Affordable!=expected) throw new Exception("Replay differed");
                expected=quote.Affordable;
                int batch=tables==1 ? quote.Affordable : quote.Count;
                int invoice=s.BatchCost(Recipe.Get(quote.Bread),batch);
                int price=s.Project(FitOut.Tables).Cost;
                var log=new Ledger();
                var before=run.BatchOffer;
                int paidAt=-1,boughtAt=-1,firstBalance=-1,sales60=-1,cash60=-1;
                if (tables==1)
                {
                    if (!s.Improve(FitOut.Tables) || s.Improve(FitOut.Tables) ||
                        run.StartFromOffer(before) || s.Cash!=cash-price) throw new Exception("Paid twice");
                    boughtAt=0;
                    if (pinned && (run.TrayShortfall!=quote.Missing || s.Portions!=goal ||
                        !run.SelectPortions(run.BatchOffer,batch))) throw new Exception("Manual order changed");
                }
                if (run.BatchOffer.Count!=batch || !run.PickQuotedRecipe(run.BatchOffer) ||
                    s.Cash!=cash-price*tables || s.Materials!=0 || s.Automatic)
                    throw new Exception("Wrong pickup");
                Verify(s,0);
                for (int ms=Step;ms<=180000;ms+=Step)
                {
                    log.Advance(run,ms,help);
                    if (paidAt<0)
                    {
                        if (s.Materials>0)
                        {
                            firstBalance=s.Cash;
                            if (s.Count!=batch || s.Materials!=invoice || firstBalance!=cash-price*tables-invoice)
                                throw new Exception("Knead receipt differs from first tray");
                            paidAt=ms;
                            run.Automate(true);
                        }
                        else if (run.CanChangeOrder && !run.Queue(WorkPlace.Board))
                            throw new Exception("Failed to knead");
                    }
                    // Check at the same cadence as the ordinary table walkthrough.
                    if (boughtAt<0 && log.First>=0 && ms%5000==0)
                    {
                        var p=s.Project(FitOut.Tables);
                        if (p.Ready && s.CounterReserveGap(p)==0)
                        {
                            if (!s.Improve(FitOut.Tables)) throw new Exception("Cannot add seats");
                            boughtAt=ms;
                        }
                    }
                    if (ms==60000) { sales60=log.Paid; cash60=s.Cash; }
                    if (ms%10000==0) Verify(s,ms);
                }
                if (paidAt<=0 || s.Cash!=cash+log.CashFlow-(boughtAt<0 ? 0 : price))
                    throw new Exception("Balance leaked");
                if (tables==1) pairs++;
                output.WriteLine(string.Join("\t",cash,goal,tag,pinned?1:0,help?1:0,tables,
                    quote.Count,quote.Affordable,quote.Missing,batch,invoice,firstBalance,
                    paidAt,log.First,boughtAt,sales60,cash60,log.Paid,s.Cash,log.Missed,log.FundsMs,s.Tables,s.Day));
            }
        }
        if (pairs==0) throw new Exception("No comparable openings");
        Console.WriteLine($"opening_tables.tsv · {pairs} pairs · {checks} snapshots restored");
    }

    public static void Run()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        var goals=new[]{1,2,3,4};
        var policies=(Policy[])Enum.GetValues(typeof(Policy));
        using var timing=new StreamWriter("timing.tsv");
        using var reactions=new StreamWriter("recovery.tsv");
        string fields="first\tpaid\tmissed\tempty\tover\tnet\tcash\tfundsMs\tleft\tday";
        timing.WriteLine("board\ttag\tg1\tg2\thelp\tcadence\tpolicy\tfirst\tpurchase\tafter\tneeded"+
            "\tbread\tstock\tnextSale\tpaid\thanded\tdeals\tmissed\tempty\tover\tnet\tcash\tfundsMs\tleft\tday");
        reactions.WriteLine("board\tlast\ttag\tg1\tg2\tundo\tseen\torders\tbought\tpricedOut\toutOfStock\treverted\t"+fields);
        int onlyCheese=1<<(int)Bread.Cheese, onlyCroissant=1<<(int)Bread.Croissant;
        foreach (int board in new[]{0,onlyCheese,onlyCroissant})
        foreach (int cheese in board==onlyCroissant ? new[]{3} : goals)
        foreach (int croissant in board==onlyCheese ? new[]{2} : goals)
        {
            foreach (int tag in new[]{70,80,90,100,110,120,130,160})
            foreach (bool help in new[]{false,true})
            foreach (int cadence in new[]{1000,5000,10000})
            foreach (var policy in policies)
                Tables(timing,board,tag,cheese,croissant,help,cadence,policy);

            foreach (var last in new[]{Bread.Cheese,Bread.Croissant})
            {
                if (board!=0 && (board & (1<<(int)last))==0) continue;
                foreach (int tag in new[]{110,120,130,140,150,160})
                foreach (bool undo in new[]{false,true})
                    Reaction(reactions,board,last,tag,cheese,croissant,undo);
            }
        }
        Console.WriteLine($"timing.tsv, recovery.tsv · {checks:N0} snapshots restored");
    }
}
