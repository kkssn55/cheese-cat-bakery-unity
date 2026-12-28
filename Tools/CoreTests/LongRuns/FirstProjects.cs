using System;
using System.Globalization;
using System.IO;
using CheeseCat;

// At the first investment choice the player can keep the suggested tables
// or pin the display case instead. Start every branch at the same 40 gold.
static class FirstProjects
{
    const int Step=50, Duration=600000;
    enum Order { Leave, Seats, Shelf, SeatsFirst, ShelfFirst }
    enum Reply { None, Popular, Other, Estimate, Budget }
    static int checks;

    static void Verify(BakeryBusiness s)
    {
        checks++;
        if (!BakeryBusiness.TryRestore(s.Snapshot(),out var stored) ||
            s.TrackedProject!=stored.TrackedProject || s.Cash!=stored.Cash || s.Day!=stored.Day ||
            s.Space<0 || s.Space!=stored.Space || s.Missed!=stored.Missed || s.Sales!=stored.Sales ||
            s.Tables!=stored.Tables || s.Capacity!=stored.Capacity || s.Step!=stored.Step ||
            !s.Letter.Equals(stored.Letter) || !s.Report.Equals(stored.Report) ||
            !s.ReadLetter(true).Equals(stored.ReadLetter(true)) || !s.ReadLetter(false).Equals(stored.ReadLetter(false)) ||
            s.Space+s.Reserved(Bread.Cheese)+s.Reserved(Bread.Croissant)!=s.Capacity)
            throw new InvalidOperationException("Stale quotation, inventory or letter");
    }

    static void Pin(BakeryBusiness s,FitOut? item)
    {
        int cash=s.Cash, sales=s.Sales, purchases=s.Purchases;
        if (!s.TrackProject(item) || s.TrackedProject!=item || s.Cash!=cash || s.Sales!=sales ||
            s.Purchases!=purchases || item.HasValue && s.InspectCounter().Project!=item)
            throw new InvalidOperationException("An investment target must only change advice");
        Verify(s);
    }

    static int Estimate(BakeryBusiness s,Invitation offer,bool budget)
    {
        // Same stock heuristic in both branches. Change only whether
        // the suggested buyer count or all four tickets drive the reply.
        int pieces=offer.OnShelf+offer.Preparing;
        int orders=budget ? offer.Buyers : offer.InLine;
        if (offer.InLine<offer.Buyers || offer.Buyers<0 || pieces>s.Capacity)
            throw new Exception("Impossible invitation");
        if (offer.Bread!=Bread.None)
        {
            if (pieces!=s.Reserved(offer.Bread) || offer.OnShelf!=s.Stock(offer.Bread))
                throw new Exception("Incorrect tray count");
            orders=Math.Min(orders,pieces+(s.Goal(offer.Bread)>0 ? 1 : 0));
        }
        return orders*offer.Tip;
    }

    static void Play(TextWriter output,int board,int tag,int cheese,int croissant,bool assist,Order order,Reply reply)
    {
        var s=new BakeryBusiness();
        s.StartService();
        var run=new ShopRun(s);
        if (!s.PostMenu(board) || !s.SetTag(Bread.Cheese,tag) || !s.SetTag(Bread.Croissant,tag) ||
            !s.SetGoal(Bread.Cheese,cheese) || !s.SetGoal(Bread.Croissant,croissant))
            throw new Exception("Unavailable opening policy");
        if (order!=Order.Leave) Pin(s,order==Order.Shelf || order==Order.ShelfFirst ? FitOut.Showcase : FitOut.Tables);
        run.Automate(true);
        int first=0, second=0, paid=0, served=0, missed=0, empty=0, expensive=0, gross=0, materials=0;
        int letters=0, rare=0, tips=0, offered=0, milk=0, full=0, starved=0, high=0;
        for (int t=Step;t<=Duration;t+=Step)
        {
            int day=s.Day, guests=s.Served, lost=s.Missed, stockMiss=s.Report.empty, priced=s.Report.tooDear;
            int sales=s.Sales, costs=s.Materials, priorTips=s.Report.neighbour, cups=s.Report.cups;
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (s.Day!=day)
            {
                if (s.Completed!=0 || s.Sales!=0) throw new Exception("Missed an order during settlement");
                sales=costs=priorTips=cups=guests=lost=stockMiss=priced=0;
            }
            if (assist && t%500==0 && !s.Serve()) s.Haggle();
            gross+=s.Sales-sales;
            materials+=s.Materials-costs;
            served+=s.Served-guests;
            missed+=s.Missed-lost;
            empty+=s.Report.empty-stockMiss;
            expensive+=s.Report.tooDear-priced;
            tips+=s.Report.neighbour-priorTips;
            milk+=s.Report.cups-cups;
            high=Math.Max(high,s.Capacity-s.Space);
            if (s.Space==0) full+=Step;
            if (s.Step==BakeStep.Empty && s.Refill().Problem==BakeProblem.Funds) starved+=Step;
            if (s.Cash!=40+gross-materials-paid || s.Cash<0 || s.Space<0) throw new Exception("Till drift");
            if (t%1000!=0) continue;
            if (t%10000==0) Verify(s);
            if (reply!=Reply.None && s.HasLetter)
            {
                Verify(s);
                var a=s.ReadLetter(false);
                var b=s.ReadLetter(true);
                bool budget=reply==Reply.Budget;
                bool other=reply==Reply.Other || (budget || reply==Reply.Estimate) &&
                    Estimate(s,b,budget)>Estimate(s,a,budget);
                int issue=s.Letter.issue,before=s.Cash;
                if (!s.Answer(issue,other) || s.Answer(issue,!other) || s.Cash!=before ||
                    s.Letter.left!=BakeryBusiness.PostSales) throw new Exception("Replayed or prepaid letter");
                letters++;
                if (other) rare++;
                offered+=s.Letter.left*s.Letter.tip;
                Verify(s);
            }
            // One-second polling. Wait until at least one sale and keep
            // the seven-gold opening cost of a croissant, even on sale days.
            if (served==0 || !s.TrackedProject.HasValue) continue;
            var plan=s.Project(s.TrackedProject.Value);
            if (!plan.Ready || plan.Balance<7) continue;
            if (!s.Improve(plan.Item) || s.Cash!=plan.Balance || s.TrackedProject.HasValue || s.Improve(plan.Item))
                throw new Exception("Duplicate purchase or stale investment target");
            Verify(s);
            paid+=plan.Cost;
            if (first==0)
            {
                first=t;
                if (order==Order.SeatsFirst) Pin(s,FitOut.Showcase);
                if (order==Order.ShelfFirst) Pin(s,FitOut.Tables);
            }
            else second=t;
        }
        Verify(s);
        if (missed!=empty+expensive || tips>offered || (reply==Reply.None && tips!=0) || (reply!=Reply.None && letters!=6))
            throw new Exception("Letter payments or cadence");
        output.WriteLine(string.Join("\t",board,tag,cheese,croissant,assist?1:0,order,reply,first,second,paid,
            letters,rare,tips,milk,served,missed,empty,expensive,gross,materials,gross-materials,s.Cash,high,full,starved));
    }

    static (int,int)[] Goals(int board)
    {
        // Vary only the listed bread on a single-item board. Otherwise two
        // identical policies with different hidden goals would count twice.
        if (board==1<<(int)Bread.Cheese) return new[]{(1,2),(2,2),(3,2),(4,2),(6,2)};
        if (board==1<<(int)Bread.Croissant) return new[]{(3,1),(3,2),(3,3),(3,4),(3,6)};
        return new[]{(1,1),(3,2),(5,4),(6,1),(1,6)};
    }

    public static void Run()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        using var output=new StreamWriter("projects.tsv");
        output.WriteLine("board\ttag\tg1\tg2\thelp\torder\treply\tfirstMs\tsecondMs\tpaid\tletters\tother\ttips"+
            "\tcups\tserved\tmissed\tempty\tover\tsales\tcosts\tnet\tcash\tpeak\tfullMs\tfundsMs");
        foreach (var board in new[]{0,1<<(int)Bread.Cheese,1<<(int)Bread.Croissant})
        foreach (var tag in new[]{80,100,110,120})
        foreach (var (cheese,croissant) in Goals(board))
        foreach (bool assist in new[]{false,true})
        foreach (Order order in Enum.GetValues(typeof(Order)))
        foreach (Reply reply in Enum.GetValues(typeof(Reply)))
            Play(output,board,tag,cheese,croissant,assist,order,reply);
        Console.WriteLine($"projects.tsv · {checks:N0} snapshots restored");
    }
}
