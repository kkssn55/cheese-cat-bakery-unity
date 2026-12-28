using System;
using System.Globalization;
using System.IO;
using CheeseCat;

// Compare only the guests inside the quote. Use the same saved book
// twice after four orders or just as the final guest leaves. Do not seed stock or give either run extra cash.
static class CounterQuotes
{
    const int Step=50;
    static int checks;

    static BakeryBusiness Restore(ShopBook book)
    {
        if (!BakeryBusiness.TryRestore(book.Copy(),out var s)) throw new Exception("Broken quote book");
        checks++;
        return s;
    }

    static void Tick(ShopRun run)
    {
        run.Store.Advance(Step);
        run.Tick(Step/1000f);
    }

    static void Play(TextWriter table,int pair,ShopBook save,bool undo,int refill=0)
    {
        var s=Restore(save);
        var change=s.RecentChange;
        if (!s.CompareChange(change,out var keep,out var other)) throw new Exception("Missing comparison");
        int wallet=s.Cash, sold=s.Served, free=s.Space;
        GoalEstimate plan=default;
        if (refill!=0)
        {
            // Re-use the very same decision point. A higher goal at the start
            // of the day would already have changed cash, stock and oven time.
            if (!s.CompareRefill(change,Bread.Croissant,refill,out keep,out other,out plan) ||
                !s.ApplyRefill(change,Bread.Croissant,refill) ||
                s.ApplyRefill(change,Bread.Croissant,refill) || s.MenuSelection!=save.dining.menu ||
                !s.RecentChange.Equals(change)) throw new Exception("Cannot test one single edit");
            s=Restore(s.Snapshot());
        }
        var quote=undo ? other : keep;
        if (undo && !s.RevertChange(change)) throw new Exception("Cannot restore policy");
        bool menu=change.kind==ChangeKind.Menu;
        var live=menu ? s.EstimateBoard(s.MenuSelection) : s.Estimate(change.bread,s.PricePercent(change.bread));
        if (!quote.Equals(live) || s.Served!=sold || s.Cash!=wallet || s.Space!=free ||
            s.Goal(Bread.Cheese)!=save.targets[1] || s.Goal(Bread.Croissant)!=(refill==0 ? save.targets[2] : refill))
            throw new Exception("Preview and actual decision disagree");
        var run=new ShopRun(s);
        bool tomorrow=s.PreviewTomorrow;
        if (tomorrow)
        {
            for (int i=0;i<100 && s.PreviewTomorrow;i++) Tick(run);
            if (s.Day!=save.day+1) throw new Exception("No next day");
        }
        int day=s.Day, orders=0, bought=0, receipts=0, restock=0, empty=0, dear=0;
        int open=s.Cash, sales=s.Sales, materials=s.Materials, duration=0;
        while (s.Completed<s.Guests)
        {
            var wanted=s.Wanted;
            int cups=s.Cups(wanted);
            int prev=s.Completed, paid=s.Sales, refused=s.PriceLosses, noStock=s.Report.empty;
            Tick(run);
            duration+=Step;
            if (duration>900000 || s.Day!=day || s.Cash<0 || s.Space<0)
                throw new Exception("Invalid order boundary");
            if (prev==s.Completed || !menu && change.bread!=wanted) continue;
            orders++;
            if (s.Sales==paid)
            {
                dear+=s.PriceLosses-refused;
                empty+=s.Report.empty-noStock;
                continue;
            }
            bought++;
            receipts+=s.Sales-paid;
            restock+=s.Cost(ShopMenu.Get(wanted))+s.MilkCost*(s.Cups(wanted)-cups);
        }
        int margin=receipts-restock;
        if (orders!=quote.Requests || bought+empty+dear!=orders || bought>quote.Covered ||
            s.Cash-open!=s.Sales-sales-(s.Materials-materials) ||
            bought==quote.Covered && margin!=quote.CoveredMargin ||
            bought==quote.Buyers && receipts!=quote.Receipts)
            throw new Exception($"Wrong forecast at pair {pair}, undo={undo} expected={quote.Requests}/{quote.Buyers}/{quote.Margin}, got={orders}/{bought}/{margin}");
        Restore(s.Snapshot());
        if (refill!=0)
        {
            table.WriteLine(string.Join("\t",pair,refill,undo?1:0,plan.Batch,plan.Bill,plan.CashAfter,plan.FreeSpace,
                plan.SpaceAtTargets,quote.Covered,quote.CoveredMargin,bought,margin,empty,dear,receipts,
                duration,s.Reserved(Bread.Cheese),s.Reserved(Bread.Croissant),s.Cash));
            return;
        }
        table.WriteLine(string.Join("\t",pair,change.kind,change.bread,change.before,change.after,
            menu ? s.PricePercent(Bread.Croissant) : change.after,
            save.day,save.completed,save.cash,save.targets[1],save.targets[2],save.staff,save.dining.moreTables?1:0,
            undo?1:0,day,orders,quote.Buyers,quote.Margin,bought,margin,empty,dear,receipts,duration,
            quote.Covered,quote.CoveredMargin,quote.FirstMissing));
    }

    // Serve the same customer on two copies, then count only requests
    // for this loaf in the quoted interval. The present ticket is separate.
    static void CheckDeal(TextWriter file,int pair,ShopBook saved,bool edit)
    {
        var s=Restore(saved);
        var run=new ShopRun(s);
        var prior=s.RecentChange;
        if (!s.CompareDeal(out var offer) || !s.CompareDeal(out var twice) || !offer.Equals(twice) ||
            !s.RecentChange.Equals(prior) || s.Cash!=saved.cash || s.Completed!=saved.completed ||
            s.VisitTime!=saved.visitTime || !s.AcceptDeal(offer,edit) || s.AcceptDeal(offer,!edit) || s.Haggle())
            throw new Exception("Non-atomic comparison");
        var id=offer.Bread;
        int tag=edit ? offer.Match : offer.Original;
        if (s.Stock(id)!=saved.stock[(int)id]-1 || s.Completed!=saved.completed+1 ||
            s.Sales-saved.sales!=offer.Payment || s.PricePercent(id)!=tag ||
            edit && (s.RecentChange.guests!=0 || s.RecentChange.skipTicket))
            throw new Exception("Unexpected price decision");
        Restore(s.Snapshot());
        var quote=edit ? offer.Change : offer.Keep;
        for (int i=0;i<100 && s.PreviewTomorrow;i++) Tick(run);
        if (s.Day!=saved.day+(offer.Tomorrow ? 1 : 0) || !s.Estimate(id,tag).Equals(quote))
            throw new Exception($"Changed order after checkout {pair}");
        int day=s.Day, cash=s.Cash, gross=s.Sales, cost=s.Materials, bought=0, lost=0, refused=0;
        int receipts=0, materials=0, ticks=0;
        while (s.Completed<s.Guests)
        {
            var wanted=s.Wanted;
            int done=s.Completed, sales=s.Sales, over=s.Report.tooDear, empty=s.Report.empty, cups=s.Cups(wanted);
            Tick(run);
            if (++ticks>18000 || s.Day!=day || s.Space<0 || s.Cash<0)
                throw new Exception("Checkout did not end");
            if (s.Completed==done || wanted!=id) continue;
            if (sales==s.Sales)
            {
                lost+=s.Report.empty-empty;
                refused+=s.Report.tooDear-over;
            }
            else
            {
                bought++;
                receipts+=s.Sales-sales;
                materials+=s.Cost(ShopMenu.Get(id))+s.MilkCost*(s.Cups(id)-cups);
            }
        }
        int profit=receipts-materials;
        if (s.Cash!=cash+s.Sales-gross-(s.Materials-cost) || bought+lost+refused!=quote.Requests ||
            bought>quote.Covered || bought==quote.Covered && profit!=quote.CoveredMargin)
            throw new Exception($"Mismatched follow-up {pair} {edit} {bought}/{quote.Covered} {profit}/{quote.CoveredMargin}");
        Restore(s.Snapshot());
        file.WriteLine(string.Join("\t",pair,id,saved.day,saved.completed,saved.dining.menu,saved.staff,
            saved.targets[(int)id],saved.stock[(int)id],offer.Original,offer.Match,offer.Payment,edit?1:0,tag,
            day,quote.Requests,quote.Buyers,quote.Covered,quote.CoveredMargin,bought,refused,lost,receipts,
            profit,cash,s.Cash,s.Reserved(id),ticks*Step));
    }

    public static void Discounts()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        int pairs=0;
        using var table=File.CreateText("discounts.tsv");
        table.WriteLine("pair\tbread\tday\tdone\tmenu\tclerk\ttarget\tstock\told\tmatch\tpayment\tchange\ttag\tquotedDay\trequests\tbuyers\tcovered\tmargin\tsold\trefused\tempty\treceipts\trealMargin\topening\tcash\tleft\tdurationMs");
        foreach (int day in new[]{1,4,12})
        foreach (var id in new[]{Bread.Cheese,Bread.Croissant})
        foreach (int tag in new[]{110,120,130,140,160})
        foreach (bool clerk in new[]{false,true})
        foreach (bool single in new[]{false,true})
        foreach (int goal in new[]{0,1,3})
        {
            var opened=new BakeryBusiness();
            opened.StartService();
            var b=opened.Snapshot();
            b.day=day;
            b.opening=b.cash=180;
            if (day>1) { b.dining.moreTables=true; b.regulars=2; }
            if (clerk) b.floor=b.staff=1;
            var s=Restore(b);
            var run=new ShopRun(s);
            run.Automate(true);
            if (!s.PostMenu(single ? 1<<(int)id : 0) || !s.SetTag(id,tag) || !s.SetGoal(id,goal==0 ? 3 : goal))
                throw new Exception("Cannot post test price");
            // First eligible guest and final guest, if the shop actually
            // reaches that choice. Do not manufacture tickets or inventory.
            int first=-1;
            for (int n=0;n<18000 && !s.PreviewTomorrow;n++)
            {
                Tick(run);
                if (s.Deal==0 || s.Wanted!=id || s.Completed==first ||
                    first>=0 && s.Completed<s.Guests-1) continue;
                first=s.Completed;
                var copy=Restore(s.Snapshot());
                if (!copy.SetGoal(id,goal)) throw new Exception("Invalid target");
                var save=copy.Snapshot();
                pairs++;
                CheckDeal(table,pairs,save,false);
                CheckDeal(table,pairs,save,true);
            }
            if (!s.PreviewTomorrow) throw new Exception("Incomplete price day");
        }
        Console.WriteLine($"discounts.tsv · {pairs} decisions, {checks} restores");
    }

    public static void Run()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        int pair=0;
        using var table=File.CreateText("quotes.tsv");
        table.WriteLine("pair\tkind\tbread\told\tcurrent\ttag\tday\tdone\tcash\tcheese\troll\tclerk\ttables\tundo\tquotedDay\torders\tforecast\tmargin\tbuyers\trealMargin\tempty\tover\tsales\telapsedMs\tcovered\tplanMargin\tfirstMissing");
        using var targets=File.CreateText("refills.tsv");
        targets.WriteLine("pair\tgoal\tundo\tbatch\tbill\tafterTray\tspace\tremaining\tcovered\tplanMargin\tbuyers\trealMargin\tempty\tover\tsales\telapsedMs\tcheeseLeft\trollLeft\tcash");
        int retries=0;
        foreach (int day in new[]{1,4,12})
        foreach (bool clerk in new[]{false,true})
        foreach (int target in new[]{1,3})
        foreach (int rolls in new[]{0,2})
        foreach (int category in new[]{1,2,3,4})
        foreach (int value in new[]{80,110,120,130,160})
        foreach (bool late in new[]{false,true})
        {
            var start=new BakeryBusiness();
            start.StartService();
            var b=start.Snapshot();
            b.day=day;
            bool bigger=day!=1;
            if (bigger)
            {
                b.opening=b.cash=180;
                b.dining.moreTables=true;
                b.regulars=2;
            }
            if (clerk) b.floor=b.staff=1;
            var s=Restore(b);
            var run=new ShopRun(s);
            run.Automate(true);
            if (!s.SetGoal(Bread.Cheese,target) || !s.SetGoal(Bread.Croissant,rolls))
                throw new Exception("Cannot change target");
            // Compare the final price change or the switch to a single bread.
            if (category<=2)
            {
                if (!s.SetTag((Bread)category,value)) throw new Exception("Cannot change price");
            }
            else if (!s.SetTag(Bread.Croissant,value) || !s.PostMenu(category==3 ? 2 : 4))
                throw new Exception("Cannot switch menu");
            for (int i=0;i<18000 && !(late ? s.PreviewTomorrow : s.RecentChange.Complete);i++) Tick(run);
            if (!s.RecentChange.Complete || late!=s.PreviewTomorrow || s.Day!=day)
                throw new Exception("Cannot reach the requested decision");
            var save=s.Snapshot();
            pair++;
            Play(table,pair,save,false);
            Play(table,pair,save,true);
            if (!s.CompareChange(s.RecentChange,out var current,out var previous)) throw new Exception("Lost note");
            if (current.FirstMissing==Bread.None && previous.FirstMissing==Bread.None) continue;
            for (int goal=1;goal<=s.Capacity;goal++)
            {
                Play(targets,pair,save,false,goal);
                Play(targets,pair,save,true,goal);
                retries++;
            }
        }
        Console.WriteLine($"quotes.tsv · {pair} pairs, refills.tsv · {retries} more pairs from {checks} restored books");
    }
}
