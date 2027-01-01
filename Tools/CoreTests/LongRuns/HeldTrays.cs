using System;
using System.IO;
using CheeseCat;

// Hold production goals fixed. Vary the price, the sign, the time a
// player needs for a tap, and how they take back the first empty bowl.
static class HeldTrays
{
    const int Step=50, Duration=180000;
    enum Action { Automatic, Resume, Gather, Recipe, Jars }
    static int rows, restores;

    static void Check(bool good,string message)
    {
        if (!good) throw new InvalidOperationException(message);
    }

    static void Verify(BakeryBusiness s)
    {
        Check(BakeryBusiness.TryRestore(s.Snapshot(),out var copy) && copy.Cash==s.Cash &&
            copy.Space==s.Space && copy.Report.Equals(s.Report) && copy.Step==s.Step &&
            copy.Automatic && copy.Portions==s.Portions && copy.Pinned.Id==s.Pinned.Id &&
            copy.MenuSelection==s.MenuSelection && copy.Goal(Bread.Cheese)==3 &&
            copy.Goal(Bread.Croissant)==2,"Different restore");
        restores++;
    }

    static void RunOne(TextWriter output,Action action,int pose,int delay,int count,int board,int price)
    {
        var s=new BakeryBusiness();
        s.StartService();
        var run=new ShopRun(s);
        if (pose==1) run.Cook.Place(ShopFloor.Flour,ShopFloor.Back,180);
        if (pose==2) run.Cook.Place(ShopFloor.Right,ShopFloor.Front,90);
        Check(s.PostMenu(board) && s.SetTag(Bread.Cheese,price) && s.SetGoal(Bread.Cheese,3) &&
            s.SetGoal(Bread.Croissant,2) && s.Mark(Bread.Cheese) && s.Cash==40,"Cannot set opening");
        run.Automate(true);
        run.Tick(.01f);
        Check(run.Current==WorkPlace.Board && !run.ManualRoute,"No refill to interrupt");
        int t=0, cash=40, paid=0, sales=0, sold=0, missed=0, first=-1, firstBill=-1, firstAmount=0,
            firstCost=0, tables=-1, tableCash=-1, taps=0, free=0;
        void Tick()
        {
            Check(t<Duration,"No time left");
            int day=s.Day, done=s.Served, lost=s.Missed, oldCost=s.Materials, oldSales=s.Sales;
            s.Advance(Step);
            run.Tick(Step*.001f);
            t+=Step;
            if (s.Day!=day)
            {
                Check(s.Served+s.Missed==0,"New day already traded");
                done=lost=oldCost=oldSales=0;
            }
            paid+=s.Materials-oldCost;
            sales+=s.Sales-oldSales;
            sold+=s.Served-done;
            missed+=s.Missed-lost;
            if (paid>0 && firstBill<0) { firstBill=t; firstAmount=s.Count; firstCost=paid; }
            if (sold>0 && first<0) first=t;
            if (t%1000==0 && first>=0 && tables<0)
            {
                var offer=s.Project(FitOut.Tables);
                if (offer.Ready && offer.Balance>=7) { tables=t; tableCash=offer.Balance; }
            }
            if (s.Step==BakeStep.Empty && s.InBowl==0 && run.Pending==0) free+=Step;
            Check(s.Cash>=0 && s.Automatic && s.Space>=0 && cash+sales-paid==s.Cash &&
                s.Space+s.Reserved(Bread.Cheese)+s.Reserved(Bread.Croissant)==s.Capacity,"Bad ledger");
        }
        void Tap()
        {
            taps++;
            for(int i=0;i<delay;i+=Step) Tick();
        }
        if (action!=Action.Automatic)
        {
            Check(run.SelectPortions(default,count) && run.HoldingBowl,"Manual size failed");
            var held=run.HeldPickup;
            Check(held.Count==count && held.Cost==count*5 && s.Materials==0 && run.Pending==0,"No quote");
            Tap();
            Check(run.HeldPickup.Matches(held),"Released while choosing");
            if (action==Action.Resume)
                Check(run.ReleaseBowl() && !run.PickHeld(held) && s.Cash==40,"Lost release");
            else
            {
                if (action==Action.Gather) Check(run.PickHeld(held) && !run.PickHeld(held),"Repeated scoop");
                if (action==Action.Recipe) Check(run.Prepare(Bread.Cheese),"Cannot prepare recipe");
                if (action==Action.Jars)
                {
                    Check(run.Queue(WorkPlace.Flour),"Missing flour");
                    Tap();
                    Check(run.Queue(WorkPlace.Milk),"Missing milk");
                }
                while (run.Pending>0 || run.IsWorking) Tick();
                Check(s.InBowl==2 && !run.HoldingBowl && s.Portions==count && s.Materials==0,"Bad bowl");
                Tap();
                Check(run.Queue(WorkPlace.Board),"No board");
            }
        }
        // A price change can put cheese beyond the first guest's budget.
        // Only the hand tray always contains cheese. Automatic selection
        // follows the first affordable ticket on the actual sign.
        bool manual=action!=Action.Automatic && action!=Action.Resume;
        var forecast=s.Refill();
        Bread expected=manual ? Bread.Cheese : forecast.Id;
        int quantity=manual ? count : forecast.Count;
        Check(quantity>0 && s.Known(expected),"No first order");
        int cost=s.BatchCost(ShopMenu.Get(expected),quantity);
        while (firstBill<0) Tick();
        Check(s.Batch.Id==expected && firstAmount==quantity && firstCost==cost,
            $"Wrong tray {action} board={board} count={count} price={price} {s.Batch.Id} {firstAmount} for {firstCost}");
        Verify(s);
        while (t<Duration) Tick();
        Verify(s);
        output.WriteLine(string.Join("\t",board,price,pose,delay,count,action,taps,firstBill,expected,firstAmount,
            firstCost,first,tables,tableCash,sold,missed,sales,paid,s.Cash,s.OnDisplay,free));
        rows++;
    }

    public static void Run()
    {
        using var output=new StreamWriter("held_trays.tsv");
        output.NewLine="\n";
        output.WriteLine("menu\tcheesePct\tpose\tresponseMs\tsize\taction\tdecisions\tpaidMs\tloaf\tloaves\tfirstCost"+
            "\tfirstSaleMs\ttablesMs\tafterTables\tsold\tmissed\trevenue\tcost\tcash\tonDisplay\tidleMs");
        foreach (int board in new[]{0,1<<(int)Bread.Cheese})
        foreach (int tag in new[]{90,100,110,120})
        foreach (int pose in new[]{0,1,2})
        foreach (int delay in new[]{0,350,900,1800})
        foreach (int n in new[]{1,2,3})
        foreach (Action action in Enum.GetValues(typeof(Action)))
            RunOne(output,action,pose,delay,n,board,tag);
        Console.WriteLine($"held trays={rows} restored={restores}");
    }
}
