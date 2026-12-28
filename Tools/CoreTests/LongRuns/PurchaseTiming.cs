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
