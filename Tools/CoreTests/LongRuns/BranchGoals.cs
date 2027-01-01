using System;
using System.IO;
using CheeseCat;

// Each run starts from the same two staffed shops with an empty target
// for one of six contracts. Play the first three minutes without taps.
static class BranchGoals
{
    const int Opening=420;

    static void Play(TextWriter table,ShopBook start,int site,int option,bool single,bool enabled,int goal)
    {
        if (!BakeryBusiness.TryRestore(start.Copy(),out var s) || !s.Order(site,option))
            throw new InvalidDataException("Branch fixture");
        var order=s.Contract(site);
        var id=order.Bread;
        if (!s.PostMenu(single ? 1<<(int)id : 0) || !s.SetGoal(id,0) || !s.SetAutoShip(site,enabled))
            throw new InvalidDataException("Dispatch policy");
        if (s.DispatchWaiting(site)!=enabled || s.DispatchShortage(site)!=(enabled ? id : Bread.None))
            throw new Exception("Missing zero-target signal");
        int advice=s.DispatchGoal(id);
        if (!s.SetGoal(id,goal) || s.DispatchWaiting(site)!=(enabled && goal==0) ||
            s.DispatchShortage(site)!=(enabled && goal<advice ? id : Bread.None) ||
            s.Cash!=Opening || s.Materials!=0 || s.Purchases!=0 || s.OnDisplay!=0 ||
            !BakeryBusiness.TryRestore(s.Snapshot(),out var copy) || copy.AutoShip(site)!=enabled ||
            copy.Goal(id)!=goal || copy.Contract(site).Bread!=id || copy.Cash!=Opening)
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
        int net=s.Cash-Opening-s.Wages;
        if (net!=gross-bill-wages || shipped>served || (!enabled || goal==0) && shipped!=0)
            throw new Exception("Dispatch ledger");
        table.WriteLine($"{start.day}\t{start.dining.sideOven}\t{site}\t{option}\t{id}\t{single}\t{enabled}\t{advice}\t{goal}\t{served}\t{lost}\t{first}\t{shipped}\t{shipped*order.Price}\t{gross}\t{bill}\t{wages}\t{net}\t{s.OnDisplay}");
    }

    public static void Run()
    {
        using var log=File.CreateText("branch-goals.tsv");
        log.WriteLine("day\tsideOven\tsite\toffer\tbread\tsingle\ton\tadvice\tgoal\tserved\tmissed\tfirstMs\tshipped\tbranch\tgross\tmaterials\twages\tnet\tstock");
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
        foreach (int day in new[]{12,18,24,30})
        foreach (bool heat in new[]{false,true})
        for (int site=0;site<2;site++)
        for (int option=0;option<BakeryBusiness.OffersPerBranch;option++)
        foreach (bool single in new[]{false,true})
        {
            b.day=day;
            b.dining.sideOven=heat;
            Play(log,b,site,option,single,true,0);
            Play(log,b,site,option,single,true,1);
            if (!BakeryBusiness.TryRestore(b.Copy(),out var baseline)) throw new Exception("Fixture");
            int target=single ? baseline.BatchLimit : 1;
            for (int extra=2;extra<=baseline.BatchLimit;extra++) Play(log,b,site,option,single,true,extra);
            Play(log,b,site,option,single,false,target);
        }
    }
}
