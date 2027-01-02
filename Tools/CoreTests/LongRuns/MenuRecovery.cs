using System;
using System.IO;
using CheeseCat;

// Same visitors, prices and supplies. Either keep a blocked single-item
// board or confirm the alternative and, where needed, one explicit refill.
// Capture money spent on unsold bread too, including the final refill.
static class MenuRecovery
{
    static BakeryBusiness Restore(ShopBook b)
    {
        if (!BakeryBusiness.TryRestore(b.Copy(),out var s)) throw new InvalidDataException("Menu start");
        return s;
    }

    static void Play(TextWriter table,ShopBook b,Bread blocked,string mode,bool swap)
    {
        var s=Restore(b);
        var run=new ShopRun(s);
        int listed=1<<(int)blocked;
        if (!s.SetGoal(blocked,1) || !s.InspectMenuItem(listed,out var proposal) ||
            !proposal.Blocked(false) || proposal.Current.Buyers==0)
            throw new Exception($"No shortage in {blocked} {mode} {b.day} {b.floor} {b.cash}");
        bool found=run.TryAlternative(proposal,out var choice);
        if (!found || !run.TryAlternative(proposal,out var same) || !choice.Equals(same) ||
            s.Cash!=b.cash || s.Materials!=b.materials || run.Pending!=0 || s.MenuSelection!=0)
            throw new Exception($"No safe alternative for {blocked} {mode} {b.day} {b.floor} {b.cash}");
        var item=choice.Replacement;
        int refill=choice.Mill ? 0 : s.ManualItems(item.Selection);
        if (swap)
        {
            if (!run.ApplyMenuChoice(choice,refill) || run.ApplyMenuChoice(choice,refill))
                throw new Exception("Replacement did not commit exactly once");
        }
        else if (!s.PostMenu(listed)) throw new Exception("Could not post original");
        if (s.Cash!=b.cash || s.Materials!=b.materials || s.OnDisplay!=b.stock[1] ||
            s.Purchases!=0 || s.MenuSelection!=(swap ? item.Selection : listed))
            throw new Exception("Applying a board charged or moved stock");
        int first=0,ms=0;
        var id=swap ? item.Id : blocked;
        var expected=swap ? item.Current : proposal.Current;
        while (!s.PreviewTomorrow)
        {
            s.Advance(50);
            run.Tick(.05f);
            ms+=50;
            if (ms>900000 || s.Day!=b.day || s.Space<0 || s.Cash<0 || s.Stock(id)<0)
                throw new Exception("Stock or clock");
            if (first==0 && s.Served>0) first=ms;
        }
        int cost=s.Materials-b.materials, net=s.Cash-b.cash;
        if (net!=s.Sales-cost || s.Sold(id)!=s.Served || s.Served>expected.Buyers ||
            s.Sales>expected.Receipts || s.Shipped!=0 || s.Purchases!=0 ||
            s.Snapshot().assisted!=(swap && choice.Mill) || !swap && s.Served!=0 ||
            (swap && s.Served==0))
            throw new Exception($"Unexpected {blocked} {mode} d{b.day} L{b.floor} {id} {swap} {s.Served} {cost} {s.Sales}");
        Restore(s.Snapshot());
        table.WriteLine(string.Join("\t",blocked,mode,b.day,b.floor,b.cash,b.stock[1],swap ? 1 : 0,
            id,choice.FirstBill,choice.Mill ? 1 : 0,s.Goal(id),s.Price(id),s.Guests,expected.Buyers,
            s.Served,s.Sales,cost,net,s.Reserved(id),first,ms));
    }

    public static void Run()
    {
        using var table=File.CreateText("recovery.tsv");
        table.WriteLine("blocked\tmode\tday\tfloor\tcash\tstock\tswap\tlisted\tbill\tmill\tgoal\tprice\tguests\tbuyers\tsold\tsales\tmaterials\tnet\tleft\tfirstMs\telapsedMs");
        int count=0;
        foreach (var id in new[]{Bread.Croissant,Bread.Melon,Bread.Baguette,Bread.Donut,Bread.Cake})
        foreach (int day in new[]{1,2,3,12})
        foreach (int floor in new[]{0,2})
        foreach (string mode in new[]{"empty","one","spare","stock","full"})
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            new ShopRun(seed).Automate(true);
            var b=seed.Snapshot();
            if (id!=Bread.Croissant) b.unlocked=120;
            b.equipment=floor>0 ? 7 : 0;
            b.day=day;
            b.floor=floor;
            var s=Restore(b);
            int cheese=s.BatchCost(Recipe.Get(Bread.Cheese),1);
            int bill=s.BatchCost(Recipe.Get(id),1);
            b.cash=mode=="full" ? 120 : mode=="one" ? cheese : mode=="spare" ? bill-1 : 0;
            b.made[1]=b.stock[1]=mode=="full" ? s.Capacity : mode=="stock" ? 1 : 0;
            b.materials=b.stock[1]*cheese;
            b.opening=b.cash+b.materials;
            foreach (bool change in new[]{false,true})
            {
                Play(table,b,id,mode,change);
                count++;
            }
        }
        Console.WriteLine($"{count} shifts with {count/2} matched pairs");
    }
}
