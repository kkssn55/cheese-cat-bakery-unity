using System;
using System.IO;
using System.Globalization;
using CheeseCat;

// Ten minutes of actual kitchen travel, staff duties and counter payments
// from the same operating shop. Compare daily labour, not the cost to hire.
static partial class Trading
{
    enum ServiceMode { Watch, Counter, Kitchen, Both }

    // Each action below is one successful instruction available in the UI.
    // Do not count navigating to a recipe or a failed click as work saved.
    static bool ByHand(ShopRun run,ref int mixes,ref int ovens,ref int trips)
    {
        var s=run.Store;
        if (!run.CanChangeOrder) return false;
        switch (s.Step)
        {
            case BakeStep.Empty:
                if (s.InBowl>0)
                {
                    if (!run.Queue(WorkPlace.Board)) throw new Exception(run.Notice);
                    mixes++;
                    return true;
                }
                var recipe=s.NextBake();
                if (recipe==null || !run.Choices(recipe.Id).Includes(recipe.Id)) return false;
                if (!run.Prepare(recipe.Id)) throw new Exception(run.Notice);
                mixes++;
                return true;
            case BakeStep.Dough:
                if (!run.Queue(WorkPlace.Oven)) throw new Exception(run.Notice);
                ovens++;
                return true;
            case BakeStep.Ready:
                if (s.Runner>=0) return false;
                if (!run.Queue(WorkPlace.Oven)) throw new Exception(run.Notice);
                trips++;
                return true;
            case BakeStep.OnTray:
                if (!run.Queue(WorkPlace.Display)) throw new Exception(run.Notice);
                trips++;
                return true;
        }
        return false;
    }

    static void HandOff(TextWriter output,int menu,int tag,ServiceMode mode,Duty partner,bool clerk)
    {
        bool kitchen=mode==ServiceMode.Kitchen || mode==ServiceMode.Both;
        bool counter=mode==ServiceMode.Counter || mode==ServiceMode.Both;
        const int starting=420;
        var b=Start().Store.Snapshot();
        b.cash=b.opening=starting;
        b.day=12;
        b.floor=2;
        b.regulars=2;
        b.equipment=7;
        b.unlocked=1<<(int)Bread.Melon;
        b.targets[(int)Bread.Cheese]=3;
        b.targets[(int)Bread.Croissant]=3;
        b.targets[(int)Bread.Melon]=2;
        b.targets[(int)Bread.Loaf]=2;
        b.dining.moreTables=true;
        if (clerk) b.team[b.staff++].duty=Duty.Register;
        if (partner!=Duty.Automatic) b.team[b.staff++].duty=partner;
        if (!BakeryBusiness.TryRestore(b,out var s) || !s.PostMenu(menu))
            throw new Exception("unmatched shop");
        var run=new ShopRun(s);
        run.Automate(!kitchen);
        foreach (var r in ShopMenu.All)
            if (s.Known(r.Id) && !s.SetTag(r.Id,tag)) throw new Exception("price");
        int served=0,empty=0,dear=0,sales=0,wages=0,clerkSales=0,carried=0,discounts=0,early=0;
        int mix=0,oven=0,trips=0,actions=0,least=s.Cash,costs=0,guests=0;
        for (int t=Step;t<=600000;t+=Step)
        {
            int day=s.Day,paid=s.Served,invalid=s.Report.empty,price=s.Report.tooDear;
            int materials=s.Materials,completed=s.Completed;
            int till=s.ClerkSales,revenue=s.Sales,trays=s.AssistantBatches;
            s.Advance(Step);
            run.Tick(Step*.001f);
            bool next=s.Day!=day;
            if (next) wages+=s.YesterdayWages;
            if (t%500==0)
            {
                // Defer ordinary handoffs to a clerk. A premium price above
                // their mandate still needs the owner's one-off approval.
                if (counter && !clerk && s.Serve()) early++;
                else if (counter && s.Haggle()) discounts++;
                else if (kitchen && ByHand(run,ref mix,ref oven,ref trips)) actions++;
            }
            costs+=s.Materials-(next ? 0 : materials);
            guests+=s.Completed-(next ? 0 : completed);
            served+=s.Served-(next ? 0 : paid);
            empty+=s.Report.empty-(next ? 0 : invalid);
            dear+=s.Report.tooDear-(next ? 0 : price);
            clerkSales+=s.ClerkSales-(next ? 0 : till);
            sales+=s.Sales-(next ? 0 : revenue);
            carried+=s.AssistantBatches-(next ? 0 : trays);
            if (s.AssistantBatches!=s.Worker(s.Runner).tasks)
                throw new Exception("Delivery credited to the wrong worker");
            least=Math.Min(least,s.Cash);
            if (t%5000==0) Check(s,t);
        }
        int net=s.Cash-starting-s.Wages, pay=wages+s.Wages;
        if (least<0 || net!=sales-costs-pay || guests!=served+empty+dear || clerkSales+early+discounts>served ||
            (clerk ? early!=0 || tag<=120 && discounts!=0 : clerkSales!=0) || actions!=mix+oven+trips ||
            !counter && early+discounts!=0 || !kitchen && actions!=0 ||
            (partner==Duty.Serving ? trips!=0 : carried!=0) || trips>oven*2 ||
            kitchen && (mix==0 || oven==0 || mix<2*oven || mix>2*oven+2)) throw new Exception("inconsistent hand-off");
        output.WriteLine($"{menu}\t{tag}\t{mode}\t{clerk}\t{(partner==Duty.Automatic ? "None" : partner)}\t{mix}\t{oven}\t{trips}\t{early}\t{discounts}\t{actions+early+discounts}\t{clerkSales}\t{carried}\t{served}\t{empty}\t{dear}\t{sales}\t{pay}\t{net}\t{least}\t{costs}\t{guests}");
    }

    public static void Service()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var rows=File.CreateText("service.tsv");
        rows.WriteLine("menu\tpercent\tmode\tclerk\tpartner\tprep\toven\tcarry\tassist\tdeal\tactions\tchecks\ttrays\tserved\tempty\tdear\tsales\twages\tnet\tlow\tmaterials\tguests");
        foreach (int menu in new[]{0,2,8,10})
            foreach (int percent in new[]{80,100,120,130})
                foreach (ServiceMode mode in Enum.GetValues(typeof(ServiceMode)))
                    foreach (bool clerk in new[]{false,true})
                        foreach (var partner in new[]{Duty.Automatic,Duty.Serving,Duty.Pantry,Duty.Baking})
                            HandOff(rows,menu,percent,mode,partner,clerk);
        Console.WriteLine($"service.tsv · {checks:N0} snapshots restored");
    }
}
