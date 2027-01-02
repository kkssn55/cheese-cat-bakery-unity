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
            !offer.Bill.Equals(s.CurrentBill()) ||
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
            bought>quote.Covered || bought==quote.Covered && (profit!=quote.CoveredMargin ||
                receipts!=quote.CoveredReceipts || materials!=quote.CoveredMaterials))
            throw new Exception($"Mismatched follow-up {pair} {edit} {bought}/{quote.Covered} {profit}/{quote.CoveredMargin}");
        Restore(s.Snapshot());
        file.WriteLine(string.Join("\t",pair,id,saved.day,saved.completed,saved.dining.menu,saved.staff,
            saved.targets[(int)id],saved.stock[(int)id],offer.Original,offer.Match,offer.Payment,edit?1:0,tag,
            day,quote.Requests,quote.Buyers,quote.Covered,quote.CoveredMargin,bought,refused,lost,receipts,
            profit,cash,s.Cash,s.Reserved(id),ticks*Step));
    }

    // Run the same counter twice from the exact preview. The first interval
    // measures forecast accuracy. The second lasts five minutes of normal
    // trading, without rushing, haggling by hand or changing the board again.
    static void MarketRun(TextWriter file,int pair,ShopBook save,bool change)
    {
        var s=Restore(save);
        if (!s.CompareFair(out var q) || !s.CompareFair(out var repeated) || !q.Equals(repeated) ||
            s.Cash!=save.cash || s.Visits.festival!=0 || s.VisitGold!=0 || s.Visits.Reward!=0 ||
            change && (!s.PostFair(q) || s.PostFair(q))) throw new Exception("Invalid market decision");
        var bread=q.Bread;
        var fair=change ? q.OtherBread : q.NowBread;
        var whole=change ? q.Other : q.Now;
        int tag=s.PricePercent(bread);
        if (!s.EstimateBoard(s.MenuSelection).Equals(whole) || !s.Estimate(bread,tag).Equals(fair) ||
            s.Automatic!=q.Automatic || s.Goal(bread)!=q.Goal || s.Cash!=save.cash || s.VisitTime!=save.visitTime)
            throw new Exception("Market choice changed an unrelated setting");
        s=Restore(s.Snapshot());
        var run=new ShopRun(s);
        int orders=0, sold=0, items=0, gross=0, margin=0;
        int units=0, rolls=0, receipts=0, ended=0, ready=0, first=0, collected=0;
        // Unfilled tickets can keep a large counter open for more than five
        // minutes. Freeze the five-minute result and finish measuring day one.
        int closing=-1;
        for (int ms=Step;ms<=300000 || ended==0;ms+=Step)
        {
            if (ms>900000) throw new Exception("Stalled market day");
            var wanted=s.Wanted;
            int day=s.Day, done=s.Completed, sales=s.Sales, cups=s.Report.cups;
            Tick(run);
            if (ms==300000) closing=s.Cash;
            if (s.Cash<0 || s.Space<0 || !s.Automatic || s.Goal(bread)!=q.Goal)
                throw new Exception("Invalid market state");
            if (s.Day!=day || s.Completed==done) continue;
            bool target=wanted==bread;
            if (day==save.day && target) orders++;
            if (sales<s.Sales)
            {
                if (ms<=300000)
                {
                    units++;
                    receipts+=s.Sales-sales;
                    if (target)
                    {
                        rolls++;
                        if (first==0) first=ms;
                    }
                }
                if (day==save.day)
                {
                    if (target) sold++;
                    items++;
                    gross+=s.Sales-sales;
                    margin+=s.Sales-sales-s.Cost(ShopMenu.Get(wanted))-s.MilkCost*(s.Report.cups-cups);
                }
            }
            if (day==save.day && s.Completed==s.Guests) ended=ms;
            if (ms>300000) continue;
            if (s.Visits.festival!=Math.Min(VisitBook.FestivalOrders,rolls))
                throw new Exception("Market counted an unpaid loaf");
            if (ready!=0 || !s.Visits.FairComplete) continue;
            ready=ms;
            collected=s.Visits.Reward;
            // A late weekly finish can coincide with a separate daily bonus.
            int cash=s.Cash, amount=s.Visits.Reward;
            if (ms==300000) closing+=amount;
            if (amount!=VisitBook.FestivalGold+(s.Visits.Complete ? s.Visits.Prize : 0) ||
                !s.CollectVisit(q.Date,amount) || s.Cash!=cash+amount || s.CollectVisit(q.Date,amount) ||
                s.CompareFair(out _) || Restore(s.Snapshot()).CollectVisit(q.Date,amount))
                throw new Exception("Invalid market reward");
        }
        int prize=ready>0 ? VisitBook.FestivalGold : 0;
        if (closing<0 || ended==0 || orders!=fair.Requests || sold>fair.Covered || items>whole.Covered ||
            (items==whole.Covered && margin!=whole.CoveredMargin) ||
            s.Visits.festivalPaid!=(ready>0) || collected<prize || s.MenuSelection!=(change ? q.Alternative : q.Current))
            throw new Exception($"Mismatched market {pair}/{change} {orders}/{fair.Requests}, {sold}/{fair.Covered}, {items}/{whole.Covered}, {margin}/{whole.CoveredMargin}");
        Restore(s.Snapshot());
        file.WriteLine(string.Join("\t",pair,bread,save.day,save.staff,q.Current,save.visitTime>0?1:0,
            q.Goal,tag,change?1:0,s.MenuSelection,fair.Requests,fair.Buyers,fair.Covered,whole.Covered,
            whole.CoveredMargin,sold,items,gross,margin,ended,first,ready,units,rolls,receipts,prize,
            collected-prize,save.cash,closing,closing-save.cash-collected));
    }

    public static void Markets()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        const long monday=1798383600;
        int pairs=0;
        using var table=File.CreateText("markets.tsv");
        using var focus=File.CreateText("market_choices.tsv");
        focus.WriteLine("pair\tneed\tremainingNow\tremainingOther\tprogressChange\tmarginChange\tsupplyBlocked\thighlight");
        table.WriteLine("pair\tbread\tday\tclerk\tbefore\tticket\tgoal\ttag\tchange\tmenu\torders\tbuyers\tfairMax\tallMax\tmarginMax\tfairSold\tallSold\tgross\tmargin\tendMs\tfirstMs\trewardMs\tunits\tweeklySales\treceipts\tprize\tdaily\topening\tcash\ttradeCash");
        foreach (long week in new[]{monday,monday+7*86400})
        foreach (int day in new[]{1,12})
        foreach (bool clerk in new[]{false,true})
        foreach (int menu in new[]{0,2,4})
        foreach (int goal in new[]{0,1,3})
        foreach (int tag in new[]{80,100,120,130})
        foreach (bool ticket in new[]{false,true})
        {
            var shop=new BakeryBusiness();
            shop.StartService();
            var b=shop.Snapshot();
            b.day=day;
            if (day>1) { b.dining.moreTables=true; b.regulars=2; b.opening=b.cash=180; }
            if (clerk) b.floor=b.staff=1;
            var s=Restore(b);
            if (!s.VisitDay(week) || !s.PostMenu(menu) || !s.SetGoal(s.Visits.Request,goal) ||
                !s.SetTag(s.Visits.Request,tag)) throw new Exception("Cannot set up market");
            if (ticket) s.Advance(BakeryBusiness.Visit);
            new ShopRun(s).Automate(true);
            var save=s.Snapshot();
            pairs++;
            if (!s.CompareFair(out var q)) throw new Exception("Missing comparison");
            focus.WriteLine(string.Join("\t",pairs,q.Need,q.RemainingNow,q.RemainingOther,
                q.ProgressChange,q.MarginChange,q.SupplyBlocked?1:0,q.Advantage));
            MarketRun(table,pairs,save,false);
            MarketRun(table,pairs,save,true);
        }
        Console.WriteLine($"markets.tsv · {pairs} weekly choices, {checks} restores");
    }

    // Carry the same genuine refusal into each branch of tomorrow's
    // counter. No manual discounts, cash injection or changes to the
    // customer's budget while playing either day.
    // Put up a recommendation once. Starting from the same ledger either leave
    // it up, remove only the tip, or restore the previous headliner. Never seed
    // inventory. The locked-order cases let the first guest read the old sign.
    public static void Signs()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        int pair=0;
        using var table=File.CreateText("signs.tsv");
        table.WriteLine("pair\tday\tstaff\tspecial\ttag\totherTag\tgoal\totherGoal\tlocked\tchoice\torders\tbuyers\tcovered\tmargin\tceiling\tsold\trefused\tempty\ttips\treceipts\trealMargin\topening\trestock\tclosing\tms");
        foreach (int day in new[]{1,2,5})
        foreach (bool staff in new[]{false,true})
        foreach (bool locked in new[]{false,true})
        foreach (int tag in new[]{80,100,120,130})
        foreach (int otherTag in new[]{80,100,120})
        foreach (int goal in new[]{0,1,3})
        foreach (int otherGoal in new[]{1,2})
        {
            var first=new BakeryBusiness();
            first.StartService();
            var b=first.Snapshot();
            b.day=day;
            if (day>1 || staff) b.cash=b.opening=180;
            if (day>1) { b.dining.moreTables=true; b.regulars=2; }
            if (staff) b.staff=b.floor=1;
            var s=Restore(b);
            var run=new ShopRun(s);
            run.Automate(true);
            var id=s.SuggestSpecial;
            var other=id==Bread.Cheese ? Bread.Croissant : Bread.Cheese;
            if (!s.Promote(other) || !s.SetTag(id,tag) || !s.SetTag(other,otherTag) ||
                !s.SetGoal(id,goal) || !s.SetGoal(other,otherGoal)) throw new Exception("Invalid sign fixture");
            if (locked)
                for (int i=0;i<BakeryBusiness.Arrival;i+=Step) Tick(run);
            if (!s.Recommend(id) || !s.CompareSpecial(out var offer) ||
                offer.Ticket!=(locked ? other : Bread.None)) throw new Exception("Wrong ticket at sign");
            var save=s.Snapshot();
            pair++;
            foreach (string choice in new[]{"keep","plain","restore"})
                SignDay(table,pair,save,choice,offer);
        }
        Console.WriteLine($"signs {pair} triples, {pair*3} paths, {checks} restores");
    }

    static void SignDay(TextWriter file,int pair,ShopBook save,string choice,SignChoice shown)
    {
        var s=Restore(save);
        bool restore=choice=="restore";
        if (!s.CompareSpecial(out var same) || !shown.Equals(same) ||
            choice!="keep" && (!s.EndSpecial(shown,restore) || s.EndSpecial(shown,!restore)))
            throw new Exception("Reusing a sign");
        var q=choice=="keep" ? shown.Keep : restore ? shown.Original : shown.Plain;
        // The card compares each alternative to *keeping* the recommendation,
        // with the same constraints even if only one side is short of stock.
        var change=shown.Remove(restore);
        if (choice!="keep" && (change.Before!=shown.Keep.CoveredMargin || change.After!=q.CoveredMargin ||
            change.Limited!=(shown.Keep.Uncovered>0 || q.Uncovered>0) || change.Tomorrow))
            throw new Exception($"Sign comparison mismatch {pair} {choice}");
        s=Restore(s.Snapshot());
        if (!s.EstimateBoard(s.MenuSelection).Equals(q) || s.Cash!=save.cash ||
            s.VisitTime!=save.visitTime || s.Pinned.Id!=save.pinned ||
            shown.Ticket!=Bread.None && s.Wanted!=shown.Ticket) throw new Exception("Quote changed on reload");
        int elapsed=0, bill=s.Materials;
        var run=new ShopRun(s);
        while (!s.PreviewTomorrow)
        {
            Tick(run);
            elapsed+=Step;
            if (elapsed>900000 || s.Day!=save.day || s.Space<0 || s.Cash<0) throw new Exception("Sign day overflow");
        }
        int costs=0;
        foreach (var recipe in ShopMenu.All)
            costs+=s.Sold(recipe.Id)*s.Cost(recipe)+s.Cups(recipe.Id)*s.MilkCost;
        if (s.Completed!=q.Requests || s.Served+s.PriceLosses+s.Report.empty!=s.Completed ||
            s.Served>q.Covered || s.Cash!=save.cash+s.Sales-(s.Materials-bill) ||
            choice!="keep" && s.Report.tips!=0 ||
            s.Served==q.Buyers && (s.Sales!=q.Receipts || s.Sales-costs!=q.Margin))
            throw new Exception($"Sign ledger mismatch {pair} {choice} {s.Sales} {q.Receipts}");
        Restore(s.Snapshot());
        file.WriteLine(string.Join("\t",pair,s.Day,save.staff,shown.Active,s.PricePercent(shown.Active),
            s.PricePercent(shown.Previous),s.Goal(shown.Active),s.Goal(shown.Previous),
            shown.Ticket==Bread.None?0:1,choice,q.Requests,q.Buyers,q.Covered,q.Margin,q.CoveredMargin,
            s.Served,s.PriceLosses,s.Report.empty,s.Report.tips,s.Sales,s.Sales-costs,
            save.cash,s.Materials-bill,s.Cash,elapsed));
    }

    // Same employee, starting stock, tag and guests. Only the assigned
    // duty changes. The owner never helps at checkout during these trials.
    public static void Register()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        int pair=0;
        using var table=File.CreateText("register.tsv");
        table.WriteLine("pair\tday\tbread\ttag\tseats\tgoal\tready\tfatigue\tduty\torders\tmatches\tdemand\tcovered\tquote\tmargin\tsold\trefused\tempty\treceipts\trealMargin\tpaid\topening\trestock\tclosing\twages\tms");
        foreach (int day in new[]{1,2,5})
        foreach (var id in new[]{Bread.Cheese,Bread.Croissant})
        foreach (int tag in new[]{80,100,110,120,130,160})
        foreach (bool seats in new[]{false,true})
        foreach (int goal in new[]{0,2})
        foreach (int ready in new[]{0,1,3})
        foreach (int fatigue in new[]{0,80})
        {
            var first=new BakeryBusiness();
            first.StartService();
            var b=first.Snapshot();
            b.day=day;
            b.staff=b.floor=1;
            b.dining.moreTables=seats;
            b.team[0].fatigue=fatigue*BakeryBusiness.WorkPerPoint;
            b.opening=b.cash=180;
            var s=Restore(b);
            b.stock[(int)id]=b.made[(int)id]=ready;
            b.cash-=b.materials=ready*s.Cost(ShopMenu.Get(id));
            s=Restore(b);
            var run=new ShopRun(s);
            run.Automate(true);
            if (!s.PostMenu(1<<(int)id) || !s.SetGoal(id,goal) || !s.SetTag(id,tag))
                throw new Exception("Invalid register fixture");
            var q=s.CompareRegister();
            var saved=s.Snapshot();
            pair++;
            foreach (var duty in new[]{Duty.Rest,Duty.Register})
                RegisterDay(table,pair,saved,id,duty,q);
        }
        Console.WriteLine($"register {pair} pairs, {pair*2} paths, {checks} restores");
    }

    static void RegisterDay(TextWriter table,int pair,ShopBook b,Bread id,Duty job,RegisterImpact offer)
    {
        var s=Restore(b);
        bool clerk=job==Duty.Register;
        if (!clerk && !s.Assign(0,job)) throw new Exception("No vacant till");
        var q=clerk ? offer.Staffed : offer.Alone;
        if (!s.QuoteRegister(0,out var shift) || shift.Current!=job || !shift.RestOption ||
            !shift.Sales.Equals(offer) || !s.EstimateBoard(s.MenuSelection).Equals(q) ||
            s.ClerkMatches!=offer.Matched || s.Materials!=b.materials || s.WageBill>0)
            throw new Exception("Roster forecast changed with the assignment");
        var run=new ShopRun(s);
        int elapsed=0;
        while (!s.PreviewTomorrow)
        {
            Tick(run);
            elapsed+=Step;
            if (elapsed>900000 || s.Day!=b.day || s.Space<0 || s.Cash<0) throw new Exception("Till day overflow");
        }
        int margin=s.Sales-s.Sold(id)*s.Cost(ShopMenu.Get(id))-s.Cups(id)*s.MilkCost;
        if (s.Completed!=q.Requests || s.Sold(id)!=s.Served || s.Served+s.PriceLosses+s.Report.empty!=s.Completed ||
            s.Served!=q.Covered || s.Sales!=q.CoveredReceipts || margin!=q.CoveredMargin ||
            s.Cash!=b.cash+s.Sales-(s.Materials-b.materials) || s.Staff!=1 || s.Role(0)!=job ||
            s.ClerkSales!=(clerk ? s.Served : 0) || !clerk && s.Wages!=0)
            throw new Exception($"Register mismatch {pair} {job} {s.Sales} {q.CoveredReceipts} {s.Served}/{q.Covered}");
        // The employee is still on the clock until the last guest exits.
        int closing=elapsed-s.VisitTime;
        int wages=clerk ? Math.Min(s.Cash,closing/BakeryBusiness.WageInterval) : 0;
        if (clerk && (Math.Min(s.Cash,shift.AdditionalWages(closing))!=wages || wages>shift.MaxExtraWages ||
            offer.Margin>0 && (offer.Margin<=wages)!=(shift.BreakEvenMs<=closing)))
            throw new Exception($"Pay comparison changed {pair} {wages} at {closing}ms");
        Restore(s.Snapshot());
        table.WriteLine(string.Join("\t",pair,b.day,id,s.PricePercent(id),s.Tables,s.Goal(id),b.stock[(int)id],
            b.team[0].fatigue/BakeryBusiness.WorkPerPoint,job,q.Requests,offer.Matched,q.Buyers,q.Covered,
            q.CoveredReceipts,q.CoveredMargin,s.Served,s.PriceLosses,s.Report.empty,s.Sales,margin,s.ClerkSales,
            b.cash,s.Materials-b.materials,s.Cash-wages,wages,closing));
        int cash=s.Cash;
        s.Advance(-s.VisitTime);
        if (s.YesterdayWages!=wages || s.Cash!=cash-wages || s.Day!=b.day+1)
            throw new Exception($"Closing payroll {pair} {job} cash={s.Cash}/{cash} wage={s.YesterdayWages}/{wages} at {closing}");
        Restore(s.Snapshot());
    }

    public static void Receipts()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        int pair=0,unchanged=0;
        using var table=File.CreateText("receipts.tsv");
        table.WriteLine("pair\tbread\tday\tmenu\tclerk\tgoal\told\tbudget\tdecision\ttag\tprice\torders\tbuyers\tstock\tmargin\tsold\trefused\tempty\treceipts\trealMargin\topening\tclosing\tleft\tms");
        foreach (int day in new[]{1,4,12})
        foreach (bool clerk in new[]{false,true})
        foreach (var bread in new[]{Bread.Cheese,Bread.Croissant})
        foreach (bool single in new[]{false,true})
        foreach (int high in new[]{110,120,130,140,150,160})
        foreach (int goal in new[]{1,2,3})
        {
            var first=new BakeryBusiness();
            first.StartService();
            var opening=first.Snapshot();
            opening.day=day;
            if (day>1 || clerk) opening.opening=opening.cash=180;
            if (day>1) { opening.dining.moreTables=true; opening.regulars=2; }
            if (clerk) opening.staff=opening.floor=1;
            var s=Restore(opening);
            var run=new ShopRun(s);
            run.Automate(true);
            if (!s.PostMenu(single ? 1<<(int)bread : 0) || !s.SetTag(bread,high) || !s.SetGoal(bread,goal))
                throw new Exception("Cannot prepare the first day");
            for (int n=0;n<18000 && s.Day==day;n++) Tick(run);
            if (s.Day!=day+1 || s.Completed!=0) throw new Exception("No closing report");
            var last=s.Yesterday;
            var at=Restore(s.Snapshot());
            if (last.priceMiss!=bread)
            {
                if (at.CompareLostOrder(bread,out _)) throw new Exception("Unrelated budget");
                unchanged++;
                continue;
            }
            if (!at.CompareLostOrder(bread,out var q) || q.Tomorrow || !at.Yesterday.Equals(last) ||
                q.Gold!=last.refusedLimit || q.Current!=high || q.Match>=high ||
                q.Gold!=BakeryBusiness.TagPrice(bread,q.Match) || q.Keep.Requests!=q.Change.Requests)
                throw new Exception("Not the original budget");
            pair++;
            var save=at.Snapshot();
            ReceiptDay(table,pair,save,bread,"keep",q.Current,q.Keep);
            ReceiptDay(table,pair,save,bread,"budget",q.Match,q.Change);
            if (at.FirstBuyerBelow(bread,q.Match,out var lower,out var plan))
            {
                int tag=q.Match-10;
                while (tag>BakeryBusiness.MinPercent && BakeryBusiness.TagPrice(bread,tag)>lower) tag-=10;
                if (q.Change.Buyers!=0 || plan.Buyers==0 || BakeryBusiness.TagPrice(bread,tag)!=lower ||
                    at.Estimate(bread,tag+10).Buyers>0) throw new Exception("Wrong alternative");
                ReceiptDay(table,pair,save,bread,"first",tag,plan);
            }
            else if (q.Change.Buyers==0) throw new Exception("No customer at minimum price");
        }
        Console.WriteLine($"receipts.tsv · {pair} comparisons, {unchanged} other reports, {checks} restores");
    }

    static void ReceiptDay(TextWriter file,int pair,ShopBook save,Bread bread,string action,int tag,MenuEstimate q)
    {
        var s=Restore(save);
        if (tag!=s.PricePercent(bread) && !s.SetTag(bread,tag)) throw new Exception("Cannot post");
        s=Restore(s.Snapshot());
        if (!q.Equals(s.Estimate(bread,tag)) || !s.Yesterday.Equals(save.previous) || s.Cash!=save.cash ||
            s.Goal(bread)!=save.targets[(int)bread] || s.VisitTime!=save.visitTime) throw new Exception("Stale preview");
        int opening=s.Cash, at=s.Day, elapsed=0, orders=0, sold=0, refused=0, empty=0;
        int gross=0, costs=0, available=s.Reserved(bread);
        var run=new ShopRun(s);
        while (!s.PreviewTomorrow)
        {
            var wanted=s.Wanted;
            int prev=s.Completed, till=s.Sales, over=s.PriceLosses, bare=s.Report.empty, cups=s.Cups(bread);
            Tick(run);
            elapsed+=Step;
            if (elapsed>900000 || s.Day!=at || s.Space<0 || s.Cash<0) throw new Exception("Quote day overflow");
            if (prev==s.Completed || wanted!=bread) continue;
            orders++;
            if (s.Sales>till)
            {
                sold++;
                gross+=s.Sales-till;
                costs+=s.Cost(ShopMenu.Get(bread))+s.MilkCost*(s.Cups(bread)-cups);
            }
            else
            {
                refused+=s.PriceLosses-over;
                empty+=s.Report.empty-bare;
            }
        }
        if (orders!=q.Requests || sold+empty+refused!=orders || sold!=s.Sold(bread) ||
            sold>q.Covered || !s.Yesterday.Equals(save.previous) ||
            s.Cash!=s.Opening+s.Sales-s.Materials || s.Purchases!=0 ||
            sold==q.Buyers && (gross!=q.Receipts || gross-costs!=q.Margin))
            throw new Exception($"Different order, money or forecast at {pair} {action}");
        Restore(s.Snapshot());
        file.WriteLine(string.Join("\t",pair,bread,at,s.MenuSelection,save.staff,s.Goal(bread),
            save.previous.refusedTag,save.previous.refusedLimit,action,tag,s.Price(bread),orders,q.Buyers,
            available,q.Margin,sold,refused,empty,gross,gross-costs,opening,s.Cash,s.Reserved(bread),elapsed));
    }

    // A zero goal can make a cheaper tag look unattractive. Compare both
    // tags again after a target edit on the same paused ticket. Do not preload
    // the newly promised bread. The live oven and the guests must play it out.
    static void CompareTargets(TextWriter rows,int pair,ShopBook save,CounterDeal quote)
    {
        if (quote.Supply.Target!=0 || !quote.CanRefill) return;
        int slot=(int)quote.Bread;
        var sample=Restore(save);
        foreach (int goal in new[]{0,1,3,sample.Capacity})
        {
            var test=Restore(save);
            if (!test.CompareDealRefill(quote,goal,out var trial) ||
                test.ApplyDealRefill(trial)!=(goal!=0) || test.ApplyDealRefill(trial) ||
                test.Completed!=save.completed || test.Sales!=save.sales || test.Cash!=save.cash ||
                test.Stock(quote.Bread)!=save.stock[slot] || test.VisitTime!=save.visitTime ||
                test.PricePercent(quote.Bread)!=quote.Original || test.Goal(quote.Bread)!=goal ||
                !test.CompareDeal(out var fresh) || !fresh.Equals(trial.After))
                throw new Exception($"Changed sale before confirming price at {pair}, goal {goal}");
            foreach (bool edit in new[]{false,true})
            {
                var plan=trial.First;
                var branch=Restore(test.Snapshot());
                if (!branch.AcceptDeal(trial.After,edit)) throw new Exception("Target invalidated a live deal");
                if (branch.PreviewTomorrow) branch.Advance(-branch.VisitTime);
                if (!branch.EstimateGoal(quote.Bread,goal).Equals(plan))
                    throw new Exception($"Changed first bill at {pair}, goal {goal}");
                rows.Write($"{trial.After.Following.Advantage}\t{plan.Stock}\t{plan.Making}\t{plan.Batch}\t{plan.Bill}\t{plan.CashAfter}\t");
                CheckDeal(rows,pair,test.Snapshot(),edit);
            }
        }
    }

    public static void Discounts()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        checks=0;
        int pairs=0;
        using var table=File.CreateText("discounts.tsv");
        using var focus=File.CreateText("discount_choices.tsv");
        focus.WriteLine("pair\tvolume\tmargin\thighlight");
        using var targets=File.CreateText("discount_targets.tsv");
        const string columns="pair\tbread\tday\tdone\tmenu\tclerk\ttarget\tstock\told\tmatch\tpayment\tchange\ttag\tquotedDay\trequests\tbuyers\tcovered\tmargin\tsold\trefused\tempty\treceipts\trealMargin\topening\tcash\tleft\tdurationMs";
        table.WriteLine(columns);
        targets.WriteLine("highlight\tready\tmaking\tbatch\tbill\tafterBill\t"+columns);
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
                if (!copy.CompareDeal(out var shown)) throw new Exception("No discount comparison");
                var delta=shown.Following;
                focus.WriteLine(string.Join("\t",pairs,delta.Buyers,delta.Margin,delta.Advantage));
                CheckDeal(table,pairs,save,false);
                CheckDeal(table,pairs,save,true);
                CompareTargets(targets,pairs,save,shown);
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
        using var focus=File.CreateText("quote_choices.tsv");
        focus.WriteLine("pair\tvolume\tmargin\thighlight");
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
            var delta=new SalesComparison(current,previous,s.Automatic);
            focus.WriteLine(string.Join("\t",pair,delta.Buyers,delta.Margin,delta.Advantage));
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
