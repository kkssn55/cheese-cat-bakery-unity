using System;
using System.IO;
using CheeseCat;

// Same starting ledger on both sides. Price changes once before service.
// Only the listed recipe is sold. Reconcile stock paid for but not sold
// separately from the theoretical margin for all willing visitors.
static class BoardPricing
{
    static BakeryBusiness Restore(ShopBook book)
    {
        if (!BakeryBusiness.TryRestore(book.Copy(),out var shop))
            throw new InvalidDataException("Invalid comparison save");
        return shop;
    }

    static void Trial(TextWriter table,ShopBook seed,Bread id,int target,int bill,bool change)
    {
        var s=Restore(seed);
        int board=1<<(int)id;
        if (!s.SetTag(id,160) || !s.SetGoal(id,0) || !s.InspectMenuItem(board,out var quote) || !quote.CanCompare ||
            quote.Blocked(false) || quote.Blocked(true)!=(seed.cash<bill))
            throw new Exception($"No comparison for {id}");
        int refill=target==1 ? board : 0;
        if (!(change ? s.PostMenuPrice(quote,refill) : s.PostMenu(board,refill)))
            throw new Exception("Proposal rejected");
        if (target>1 && !s.SetGoal(id,target)) throw new Exception("Target rejected");
        s=Restore(s.Snapshot());
        var run=new ShopRun(s);
        var demand=s.Estimate(id,s.PricePercent(id));
        if (!s.Automatic || s.Goal(id)!=target || s.MenuSelection!=board ||
            s.PricePercent(id)!=(change ? quote.Match : 160) ||
            demand.Buyers!=(change ? quote.Plan.Buyers : 0) || s.Cash!=seed.cash)
            throw new Exception("Restored shop and comparison disagree");
        int elapsed=0,first=0;
        while (!s.PreviewTomorrow)
        {
            s.Advance(50);
            run.Tick(.05f);
            elapsed+=50;
            if (elapsed>900000 || s.Day!=seed.day || s.Space<0 || s.Cash<0 || s.Stock(id)<0)
                throw new Exception("Counter stalled or overspent");
            if (s.Sold(id)>0 && first==0) first=elapsed;
        }
        if (s.Cash!=seed.cash+s.Sales-s.Materials || s.Sold(id)>demand.Buyers ||
            s.Served!=s.Sold(id) || s.Sales>demand.Receipts ||
            (target==0 || seed.cash<bill) && s.Sold(id)>0)
            throw new Exception($"Revenue mismatch {id} {seed.day} {seed.cash} {target} {change}");
        Restore(s.Snapshot());
        table.WriteLine(string.Join("\t",id,seed.day,seed.floor,seed.cash,bill,target,
            s.PricePercent(id),s.Price(id),s.Guests,demand.Buyers,demand.Margin,s.Sold(id),s.Sales,
            s.Materials,s.Cash-seed.cash,s.Reserved(id),first,elapsed));
    }

    public static void Run()
    {
        using var table=File.CreateText("board.tsv");
        table.WriteLine("bread\tday\tfloor\tcash\tbill\tgoal\ttag\tprice\tguests\tbuyers\tmargin\tsold\tsales\tmaterials\tnet\treserved\tfirstMs\telapsedMs");
        int count=0;
        foreach (var r in Recipe.All)
        {
            if (r.Hidden) continue;
            foreach (int day in new[]{1,2,12})
            foreach (int floor in new[]{0,2})
            {
                var seed=new BakeryBusiness();
                seed.StartService();
                new ShopRun(seed).Automate(true);
                var b=seed.Snapshot();
                b.unlocked=120;
                b.day=day;
                b.floor=floor;
                int bill=Restore(b).BatchCost(r,1);
                foreach (int spare in new[]{0,bill-1,bill,3*bill,120})
                foreach (int goal in new[]{0,1,3})
                foreach (bool change in new[]{false,true})
                {
                    b.opening=b.cash=spare;
                    Trial(table,b,r.Id,goal,bill,change);
                    count++;
                }
            }
        }
        Console.WriteLine($"{count} single-menu runs including {count/2} price changes");
    }
}
