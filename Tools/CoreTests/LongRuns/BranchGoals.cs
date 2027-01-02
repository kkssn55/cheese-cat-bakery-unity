using System;
using System.IO;
using CheeseCat;

// Each run starts from the same two staffed shops with an empty target
// for one of six contracts. Play the first three minutes without taps.
static class BranchGoals
{
    const int Opening=420;

    static void Play(TextWriter table,ShopBook start,int site,int option,bool single,bool enabled,int goal,
        int tag=100,bool extended=false)
    {
        if (!BakeryBusiness.TryRestore(start.Copy(),out var s) || !s.Order(site,option))
            throw new InvalidDataException("Branch fixture");
        var order=s.Contract(site);
        var id=order.Bread;
        if (!s.PostMenu(single ? 1<<(int)id : 0) || !s.SetGoal(id,0) || !s.SetAutoShip(site,enabled))
            throw new InvalidDataException("Dispatch policy");
        if (tag!=100 && !s.SetTag(id,tag)) throw new InvalidDataException("Price tag");
        if (s.DispatchWaiting(site)!=enabled || s.DispatchShortage(site)!=(enabled ? id : Bread.None))
            throw new Exception("Missing zero-target signal");
        int advice=s.DispatchGoal(id), demand=s.Demand(id,true);
        if (advice!=(single ? s.BatchLimit : demand>0 ? 2 : 1))
            throw new Exception("Dispatch suggestion and customer budgets disagree");
        if (!s.SetGoal(id,goal) || s.DispatchWaiting(site)!=(enabled && goal==0) ||
            s.DispatchShortage(site)!=(enabled && goal<advice ? id : Bread.None) ||
            s.CanSuggestDispatch(id)!=(enabled && goal<advice) ||
            s.Cash!=start.opening || s.Materials!=0 || s.Purchases!=0 || s.OnDisplay!=0 ||
            !BakeryBusiness.TryRestore(s.Snapshot(),out var copy) || copy.AutoShip(site)!=enabled ||
            copy.Goal(id)!=goal || copy.Contract(site).Bread!=id || copy.Cash!=start.opening ||
            copy.DispatchGoal(id)!=advice || copy.CanSuggestDispatch(id)!=s.CanSuggestDispatch(id))
            throw new Exception("Changing the target must only save a policy");
        var run=new ShopRun(s);
        int elapsed=0,first=0,shipped=0,served=0,lost=0,gross=0,bill=0,wages=0;
        while (elapsed<180000)
        {
            int day=s.Day,delivered=s.Shipped,paid=s.Served,missed=s.Missed,sales=s.Sales,cost=s.Materials;
            s.Advance(50);
            run.Tick(.05f);
            elapsed+=50;
            if (s.Day!=day)
            {
                wages+=s.YesterdayWages;
                gross+=s.YesterdaySales-sales;
                bill+=s.Snapshot().yesterdayMaterials-cost;
                delivered=paid=missed=sales=cost=0;
            }
            shipped+=s.Shipped-delivered;
            if (first==0 && shipped>0) first=elapsed;
            served+=s.Served-paid;
            lost+=s.Missed-missed;
            gross+=s.Sales-sales;
            bill+=s.Materials-cost;
            if (s.Cash<0 || s.Space<0 || s.Stock(id)<0 || s.Dispatches(1-site)!=0 ||
                s.Dispatches(site)>order.Pieces || s.BranchIncome!=s.Shipped*order.Price ||
                (elapsed%5000==0 && !BakeryBusiness.TryRestore(s.Snapshot(),out _)))
                throw new Exception("Inconsistent day or stock");
        }
        wages+=s.Wages;
        int net=s.Cash-start.opening-s.Wages;
        if (net!=gross-bill-wages || shipped>served || (!enabled || goal==0) && shipped!=0)
            throw new Exception("Dispatch ledger");
        table.Write($"{start.day}\t{start.dining.sideOven}\t{site}\t{option}\t{id}\t{single}\t{enabled}\t{advice}\t{goal}\t{served}\t{lost}\t{first}\t{shipped}\t{shipped*order.Price}\t{gross}\t{bill}\t{wages}\t{net}\t{s.OnDisplay}");
        if (extended) table.Write($"\t{start.equipment}\t{start.opening}\t{tag}\t{demand}");
        table.WriteLine();
    }

    public static void Run(bool extended=false)
    {
        using var log=File.CreateText(extended ? "dispatch-quotes.tsv" : "branch-goals.tsv");
        log.Write("day\tsideOven\tsite\toffer\tbread\tsingle\ton\tadvice\tgoal\tserved\tmissed\tfirstMs\tshipped\tbranch\tgross\tmaterials\twages\tnet\tstock");
        if (extended) log.Write("\tgear\topening\tpercent\tdemand");
        log.WriteLine();
        var s=new BakeryBusiness();
        s.StartService();
        new ShopRun(s).Automate(true);
        var b=s.Snapshot();
        b.floor=b.staff=b.branches=2;
        b.cash=b.opening=Opening;
        b.equipment=7;
        b.regulars=2;
        b.unlocked=1<<(int)Bread.Melon;
        b.dining.moreTables=true;
        int[] basic={12,18,24,30};
        int[] calendar={12,13,14,15,16,17,18,20,24,28,30,33,39,42,49,57};
        foreach (int day in extended ? calendar : basic)
        foreach (bool heat in new[]{false,true})
        for (int site=0;site<2;site++)
        for (int option=0;option<BakeryBusiness.OffersPerBranch;option++)
        foreach (bool single in new[]{false,true})
        {
            b.day=day;
            b.dining.sideOven=heat;
            // Compare matched saves with normal and premium labels, a tight
            // till and a funded one. The optional oven needs the fitted shop.
            if (extended)
            {
                foreach (int gear in new[]{0,7})
                foreach (int cash in new[]{16,Opening})
                foreach (int tag in new[]{100,150})
                {
                    if (gear==0 && heat) continue;
                    b.opening=b.cash=cash;
                    b.equipment=gear;
                    b.dining.moreTables=gear!=0;
                    for (int goal=1;goal<=3;goal++) Play(log,b,site,option,single,true,goal,tag,true);
                    if (single && gear!=0) Play(log,b,site,option,true,true,5,tag,true);
                }
                continue;
            }
            Play(log,b,site,option,single,true,0);
            Play(log,b,site,option,single,true,1);
            if (!BakeryBusiness.TryRestore(b.Copy(),out var baseline)) throw new Exception("Fixture");
            int target=single ? baseline.BatchLimit : 1;
            for (int extra=2;extra<=baseline.BatchLimit;extra++) Play(log,b,site,option,single,true,extra);
            Play(log,b,site,option,single,false,target);
        }
    }
}
