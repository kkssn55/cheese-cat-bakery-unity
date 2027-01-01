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

    // Check both columns against the same restored opening. The quantity
    // is a ceiling while the sales columns come from actual service.
    static void Supply(TextWriter table,ShopBook seed,Bread id,bool change,bool refill)
    {
        var s=Restore(seed);
        int mask=1<<(int)id;
        if (!s.SetTag(id,160) || !s.SetGoal(id,0) || !s.InspectMenuItem(mask,out var price) ||
            !price.CanCompare || !s.CompareRefillChoice(mask,change ? price : (BoardPrice?)null,out var view) ||
            s.Cash!=seed.cash || s.MenuSelection!=0 || s.PricePercent(id)!=160 ||
            s.Goal(id)!=0 || s.Materials!=0 || s.Stock(id)!=0 || view.Tomorrow)
            throw new Exception("Preview changed the opening ledger");
        int goal=refill ? mask : 0;
        if (!(change ? s.PostMenuPrice(price,goal) : s.PostMenu(mask,goal)))
            throw new Exception("Could not apply the displayed proposal");
        s=Restore(s.Snapshot());
        var plan=refill ? view.Refilled : view.Manual;
        var bill=s.BatchCost(Recipe.Get(id),1);
        if (!s.EstimateBoard(mask).Equals(plan) || s.Cash!=seed.cash || s.Goal(id)!=(refill ? 1 : 0) ||
            view.Blocked!=(seed.cash<bill) || view.FirstCost!=(view.Sample ? 0 : bill) ||
            view.First.MissingGold!=Math.Max(0,bill-seed.cash) || view.First.Bill!=(view.Blocked ? 0 : bill))
            throw new Exception("Rendered comparison and applied board disagree");
        var run=new ShopRun(s);
        int elapsed=0,first=0;
        while (!s.PreviewTomorrow)
        {
            s.Advance(50);
            run.Tick(.05f);
            elapsed+=50;
            if (s.Sold(id)>0 && first==0) first=elapsed;
            if (s.Day!=seed.day || elapsed>900000 || s.Cash<0 || s.Space<0 || s.Stock(id)<0 ||
                s.Sold(id)>plan.Covered || s.Sales>plan.CoveredReceipts)
                throw new Exception("Oversold a projected board");
        }
        if (s.Cash!=seed.cash+s.Sales-s.Materials || s.Served!=s.Sold(id) ||
            (view.Blocked || !refill) && (s.Sold(id)>0 || s.Materials!=0) ||
            s.Reserved(id)>s.Goal(id) || s.Sales-s.Materials>plan.CoveredMargin)
            throw new Exception("First batch was duplicated or mispriced");
        Restore(s.Snapshot());
        table.WriteLine(string.Join("\t",id,seed.day,seed.equipment,seed.cash,bill,
            change,refill,view.Sample,view.Blocked,view.FirstCost,view.First.MissingGold,s.Price(id),
            plan.Buyers,plan.Covered,plan.CoveredMargin,s.Sold(id),s.Sales,s.Materials,s.Cash-seed.cash,
            s.Reserved(id),first,elapsed));
    }

    public static void Refill()
    {
        using var table=File.CreateText("refill.tsv");
        table.WriteLine("bread\tday\tgear\tcash\tbill\tchange\trefill\tsample\tblocked\tfirstCost\tmissing\tprice\tbuyers\tmaximum\tmargin\tsold\tsales\tmaterials\tnet\treserved\tfirstMs\telapsedMs");
        int n=0;
        foreach (var r in Recipe.All)
        {
            if (r.Hidden) continue;
            foreach (int day in new[]{1,2,12,20,41})
            foreach (int gear in new[]{0,7})
            {
                var s=new BakeryBusiness();
                s.StartService();
                new ShopRun(s).Automate(true);
                var opening=s.Snapshot();
                opening.unlocked=120;
                opening.day=day;
                opening.floor=gear>0 ? 2 : 0;
                opening.equipment=gear;
                int bill=Restore(opening).BatchCost(r,1);
                foreach (int cash in new[]{0,bill-1,bill,bill*3,120})
                foreach (bool trial in new[]{false,true})
                foreach (bool refill in new[]{false,true})
                {
                    opening.cash=opening.opening=cash;
                    Supply(table,opening,r.Id,trial,refill);
                    n++;
                }
            }
        }
        Console.WriteLine($"{n} refill decisions with matched prices and starting cash");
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
