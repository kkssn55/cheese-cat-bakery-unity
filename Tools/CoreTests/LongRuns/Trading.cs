using System;
using System.Globalization;
using System.IO;
using CheeseCat;

// Starts at the ordinary till. No time skips, seed cash, grants, free refills,
// or mission farming. Each decision sees only fields available to the player.
static partial class Trading
{
    const int Step=50;
    static int checks;
    static void Check(BakeryBusiness store,int ms)
    {
        checks++;
        if (store.Space<0 || store.Cash<0 || !BakeryBusiness.TryRestore(store.Snapshot(),out var reread) ||
            reread.Cash!=store.Cash || reread.Space!=store.Space || reread.NextProject!=store.NextProject ||
                !reread.RecentChange.Equals(store.RecentChange) || reread.TrackedProject!=store.TrackedProject ||
            !reread.Record(0).Equals(store.Record(0)) || !reread.Record(1).Equals(store.Record(1)) ||
            reread.Decor!=store.Decor || reread.NextStyle!=store.NextStyle ||
            !reread.Report.Equals(store.Report) || reread.Mission.Id!=store.Mission.Id)
            throw new Exception($"Invalid snapshot at {ms} ms day={store.Day} sales={store.Sales} purchases={store.Purchases} chairs={store.Tables} staff={store.Staff} space={store.Space} step={store.Step} earnings={store.Profit}");
    }

    static ShopRun Start()
    {
        var s=new BakeryBusiness();
        s.StartService();
        var run=new ShopRun(s);
        run.Automate(true);
        return run;
    }

    static void Ladder(TextWriter output,bool help,bool sign,int interval,bool post,
        TextWriter shifts=null,ShiftPolicy policy=ShiftPolicy.Keep)
    {
        var run=Start();
        var s=run.Store;
        string profile=(help ? "help" : "auto")+(sign ? "+sign" : "")+(post ? "+post" : "");
        int lastDecision=0;
        int day=0,first=0,total=0,counter=0,last=0,both=0,claims=0,assists=0,discounts=0;
        int maxGap=0,maxInvestment=0,letters=0,postIncome=0,secondPicks=0;
        var comparison=shifts==null ? null : new ShiftComparison(s,policy);
        bool bought=false;
        void Decision(int at)
        {
            maxGap=Math.Max(maxGap,at-lastDecision);
            lastDecision=at;
            comparison?.Opportunity(at);
        }
        for (int t=Step;t<=7200000;t+=Step)
        {
            if (day!=s.Day)
            {
                if (sign && !s.Recommend(s.SuggestSpecial)) throw new Exception("sign");
                day=s.Day;
                if (sign) Decision(t);
            }
            int before=s.Cash;
            int served=s.Served,refused=s.Report.tooDear,unhappy=s.Missed,gross=s.Sales;
            int initialTips=s.Report.neighbour;
            s.Advance(Step);
            if (s.Day==day) postIncome+=s.Report.neighbour-initialTips;
            run.Tick(Step*.001f);
            if (!s.SideBatch.Empty && s.Step==BakeStep.InOven) both+=Step;
            if (help && s.Cashier<0 && t%500==0)
            {
                if (s.Serve()) assists++;
                else if (s.Haggle()) discounts++;
            }
            comparison?.Record(t,day,served,refused,unhappy,gross);
            if (s.Cash>before)
            {
                counter++;
                if (first==0) first=t;
            }
            if (t%interval==0 && s.CanClaimMission)
            {
                int id=s.Mission.Id;
                if (!s.ClaimMission(id) || s.ClaimMission(id)) throw new Exception("claim");
                Decision(t);
                claims++;
            }
            if (t%interval==0) comparison?.Observe(t,total,sign,post);
            if (post && t%interval==0 && s.HasLetter)
            {
                var often=s.ReadLetter(false);
                var rare=s.ReadLetter(true);
                int Estimate(Invitation invite)
                {
                    int n=invite.InLine;
                    if (invite.Bread!=Bread.None)
                        n=Math.Min(n,s.Reserved(invite.Bread)+(s.Goal(invite.Bread)>0 ? 1 : 0));
                    return n*invite.Tip;
                }
                bool second=Estimate(rare)>Estimate(often);
                if (second) secondPicks++;
                int issue=s.Letter.issue, cash=s.Cash;
                if (!s.Answer(issue,second) || s.Answer(issue,!second) || cash!=s.Cash)
                    throw new Exception("letter");
                letters++;
                Decision(t);
            }
            if (t%interval==0) comparison?.Review(t,Decision);
            if (t%1000==0) Check(s,t);
            if (first==0 || t%interval!=0) continue;
            var item=s.NextProject;
            if (!item.HasValue)
            {
                var style=s.NextStyle;
                if (style==WindowStyle.Original) break;
                int cost=s.StyleCost(style), cash=s.Cash;
                if (cash<cost+7) continue;
                if (!s.Decorate(style,cost) || s.Cash!=cash-cost) throw new Exception("install");
                Check(s,t);
                maxInvestment=Math.Max(maxInvestment,t-last);
                total+=cost;
                output.WriteLine($"{profile}\t{interval}\t{style}\t1\t{t/1000.0:F2}\t{(t-last)/1000.0:F2}\t{cash}\t{cost}\t{s.Cash}\t{s.Day}\t{assists}\t{discounts}\t{claims}");
                last=t;
                Decision(t);
                continue;
            }
            var p=s.Project(item.Value);
            if (!p.Ready || p.Balance<7) continue;
            int bill=s.Cash;
            if (!s.Improve(p.Item) || s.Cash!=bill-p.Cost) throw new Exception("purchase");
            run.Cook.Expand(s.FloorLevel);
            if (p.Item==FitOut.Branch) s.SetAutoShip(s.Branches-1,true);
            Check(s,t);
            maxInvestment=Math.Max(maxInvestment,t-last);
            total+=p.Cost;
            output.WriteLine($"{profile}\t{interval}\t{p.Item}\t{s.Level(p.Item)}\t{t/1000.0:F2}\t{(t-last)/1000.0:F2}\t{bill}\t{p.Cost}\t{s.Cash}\t{s.Day}\t{assists}\t{discounts}\t{claims}");
            Decision(t);
            if (!bought && (t>60000 || p.Item!=FitOut.Tables)) throw new Exception("first order");
            if ((p.Item==FitOut.Staff && s.Staff==1 && t>900000) || p.Item==FitOut.SideOven && t>1800000)
                throw new Exception("late "+p.Item);
            last=t;
            bought=true;
        }
        if (comparison!=null) comparison.Write(shifts,profile,interval,last,maxGap,total,claims,postIncome,day);
        else Console.WriteLine($"{profile} check={interval}ms first={first/1000.0:F2}s end={last/1000.0:F2}s maxGap={maxGap/1000.0:F2}s largestWait={maxInvestment/1000.0:F2}s signs={day} claims={claims} letters={letters} wild={secondPicks} tips={postIncome} purchases={total} salesFrames={counter} assisted={assists}+{discounts} jointBaking={both/1000.0:F2}s");
        if (post && (letters==0 || postIncome==0 || maxGap>120000)) throw new Exception("missing decisions");
        if (s.NextStyle!=WindowStyle.Original || s.NextProject!=null || both==0 || first<=0 || first>=60000 || maxInvestment>1800000)
            throw new Exception("Unfinished ladder");
    }

    static void Prices(TextWriter output,int tag,int promotion,bool cashier)
    {
        var run=Start();
        var s=run.Store;
        if (cashier)
        {
            // Matched observation with a staffed checkout. No grants or fresh inventory.
            var b=s.Snapshot();
            b.floor=b.staff=1;
            if (!BakeryBusiness.TryRestore(b,out s)) throw new Exception("staff");
            run=new ShopRun(s);
        }
        foreach (var r in ShopMenu.All) if (s.Known(r.Id)) s.SetTag(r.Id,tag);
        int day=0,served=0,priced=0,noBread=0,tips=0,revenue=0,clerk=0,wages=0,opening=s.Cash;
        for (int t=Step;t<=600000;t+=Step)
        {
            if (s.Day!=day)
            {
                day=s.Day;
                if (promotion==1) s.Promote(Bread.Croissant);
                if (promotion==2) s.Recommend(s.SuggestSpecial);
            }
            int sales=s.Sales,count=s.Served,matched=s.ClerkSales,expensive=s.PriceLosses,empty=s.Report.empty,extra=s.Report.tips;
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (s.Day!=day) wages+=s.YesterdayWages;
            else
            {
                served+=s.Served-count;
                revenue+=s.Sales-sales;
                clerk+=s.ClerkSales-matched;
                priced+=s.PriceLosses-expensive;
                noBread+=s.Report.empty-empty;
                tips+=s.Report.tips-extra;
            }
            if (t%1000==0) Check(s,t);
        }
        output.WriteLine($"{tag}\t{promotion}\t{(cashier ? 1 : 0)}\t{served}\t{priced}\t{noBread}\t{revenue}\t{tips}\t{clerk}\t{wages+s.Wages}\t{s.Cash-opening-s.Wages}\t{s.OnDisplay}");
    }

    // Hold the starting shop, cash and unlocked recipes constant. These are
    // operating comparisons after purchase, not extra opening money on the ladder.
    static void Operation(TextWriter output,int board,bool tables,bool second,Duty role,bool post,bool sets)
    {
        const int opening=420;
        var book=Start().Store.Snapshot();
        book.cash=book.opening=opening;
        book.day=12;
        book.floor=1;
        book.regulars=2;
        book.equipment=7;
        book.unlocked=1<<(int)Bread.Melon;
        book.targets[(int)Bread.Cheese]=3;
        book.targets[(int)Bread.Croissant]=3;
        book.targets[(int)Bread.Melon]=2;
        book.targets[(int)Bread.Loaf]=2;
        book.dining.moreTables=tables;
        book.dining.sideOven=second;
        if (role!=Duty.Automatic)
        {
            book.staff=1;
            book.team[0].duty=role;
        }
        if (!BakeryBusiness.TryRestore(book,out var s) || !s.PostMenu(board)) throw new Exception("operation");
        var run=new ShopRun(s);
        if (tables && !sets && !s.SetMilk(false)) throw new Exception("disable milk");
        int served=0,missed=0,noBread=0,over=0,clerk=0,earned=0,wages=0,letters=0,bonus=0,both=0;
        int cups=0,milkMargin=0;
        int low=s.Cash,high=s.OnDisplay;
        for (int t=Step;t<=1200000;t+=Step)
        {
            int day=s.Day,count=s.Served,losses=s.Missed,clerkSales=s.ClerkSales,sales=s.Sales;
            var report=s.Report;
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (s.Day!=day) wages+=s.YesterdayWages;
            else
            {
                served+=s.Served-count;
                missed+=s.Missed-losses;
                clerk+=s.ClerkSales-clerkSales;
                earned+=s.Sales-sales;
                bonus+=s.Report.neighbour-report.neighbour;
                cups+=s.Report.cups-report.cups;
                milkMargin+=s.Report.drinks-report.drinks-s.MilkCost*(s.Report.cups-report.cups);
                noBread+=s.Report.empty-report.empty;
                over+=s.Report.tooDear-report.tooDear;
            }
            if (!s.SideBatch.Empty && s.Step==BakeStep.InOven) both+=Step;
            if (post && s.HasLetter && t%5000==0)
            {
                if (!s.Answer(s.Letter.issue,false)) throw new Exception("no reply");
                letters++;
            }
            low=Math.Min(low,s.Cash);
            high=Math.Max(high,s.OnDisplay);
            if (s.Space<0 || s.Cash<0 || s.OnDisplay>s.Capacity) throw new Exception("capacity");
            if (t%5000==0) Check(s,t);
        }
        int pay=wages+s.Wages, net=s.Cash-opening-s.Wages;
        if (noBread+over!=missed || earned<bonus || !post && bonus>0 ||
            !second && both>0 || role!=Duty.Register && clerk!=0 || clerk>served)
            throw new Exception("operating totals");
        output.WriteLine($"{board}\t{tables}\t{second}\t{role}\t{post}\t{served}\t{clerk}\t{missed}\t{noBread}\t{over}\t{earned}\t{pay}\t{net}\t{letters}\t{bonus}\t{low}\t{high}\t{both/1000.0:F2}\t{sets}\t{cups}\t{milkMargin}");
    }

    // Use identical opening inventory, money, floor and price policies. An active
    // baker offers bread and handles unaffordable tickets. With a cashier those
    // two interactions are delegated, while automatic refills stay the same.
    static void CounterWork(TextWriter output,int tag,bool staffed,bool hands,int week)
    {
        var b=Start().Store.Snapshot();
        b.floor=1;
        b.staff=staffed ? 1 : 0;
        if (!BakeryBusiness.TryRestore(b,out var s)) throw new Exception("matched opening");
        const long monday=1798383600;
        long utc=monday+week*604800;
        s.VisitDay(utc);
        var run=new ShopRun(s);
        foreach (var r in ShopMenu.All) if (s.Known(r.Id)) s.SetTag(r.Id,tag);
        int opening=s.Cash,taps=0,deals=0,served=0,miss=0,clerk=0,day=0,weekGoal=0,wages=0;
        for (int t=Step;t<=600000;t+=Step)
        {
            int last=s.Day,paid=s.Served,walk=s.Missed,checkedOut=s.ClerkSales;
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (s.Day!=last) wages+=s.YesterdayWages;
            if (hands && !staffed && t%500==0)
            {
                if (s.Serve()) taps++;
                else if (s.Haggle()) deals++;
            }
            served+=s.Served-(last==s.Day ? paid : 0);
            miss+=s.Missed-(last==s.Day ? walk : 0);
            clerk+=s.ClerkSales-(last==s.Day ? checkedOut : 0);
            if (day==0 && s.Visits.Complete) day=t;
            if (weekGoal==0 && s.Visits.FairComplete) weekGoal=t;
            if (t%5000==0)
            {
                run.Checkpoint(utc+t/1000);
                Check(s,t);
            }
        }
        if (tag==100 && (day<=0 || weekGoal<=0 || s.Visits.stamps!=1 || s.Visits.Reward!=12 ||
            staffed && clerk==0 || !staffed && hands && taps==0)) throw new Exception("unreachable daily card");
        int wage=wages+s.Wages;
        output.WriteLine($"{s.Visits.Request}\t{tag}\t{staffed}\t{hands}\t{taps}\t{deals}\t{clerk}\t{served}\t{miss}\t{wage}\t{s.Cash-opening-s.Wages}\t{day/1000.0:F2}\t{weekGoal/1000.0:F2}");
    }

    // Both branches are already open here. Compare policies from the same
    // workday, kitchen and cash. No counter taps or extra income from goals.
    static void Outlets(TextWriter output,int menu,int rail,int park,bool heat,bool adopt=false)
    {
        const int opening=420;
        var b=Start().Store.Snapshot();
        b.day=12;
        b.floor=b.staff=b.branches=2;
        b.cash=b.opening=opening;
        b.equipment=7;
        b.regulars=2;
        b.unlocked=1<<(int)Bread.Melon;
        b.dining.moreTables=true;
        b.dining.sideOven=heat;
        if (!BakeryBusiness.TryRestore(b,out var s) || !s.PostMenu(menu)) throw new Exception("outlets");
        var run=new ShopRun(s);
        s.SetGoal(Bread.Loaf,2);
        s.SetGoal(Bread.Melon,2);
        bool enabled=rail>=0;
        if (enabled && !(s.Order(0,rail) && s.Order(1,park) && s.SetAutoShip(0,true) && s.SetAutoShip(1,true)))
            throw new Exception("contract offer");
        if (adopt)
            for (int i=0;i<2;i++)
            {
                var id=s.Contract(i).Bread;
                if (s.Goal(id)<s.DispatchGoal(id) && !s.SetGoal(id,s.DispatchGoal(id))) throw new Exception("dispatch goal");
            }
        int station=0,picnic=0,income=0,served=0,missed=0,gross=0,wages=0,bill=0;
        for (int t=Step;t<=1200000;t+=Step)
        {
            int day=s.Day,paid=s.Served,lost=s.Missed,takings=s.Sales,cost=s.Materials;
            int a=s.Dispatches(0),baskets=s.Dispatches(1),outlet=s.BranchIncome;
            s.Advance(Step);
            run.Tick(Step*.001f);
            bool rollover=s.Day!=day;
            if (rollover)
            {
                wages+=s.YesterdayWages;
                gross+=s.YesterdaySales-takings;
                bill+=s.Snapshot().yesterdayMaterials-cost;
            }
            station+=s.Dispatches(0)-(rollover ? 0 : a);
            picnic+=s.Dispatches(1)-(rollover ? 0 : baskets);
            income+=s.BranchIncome-(rollover ? 0 : outlet);
            served+=s.Served-(rollover ? 0 : paid);
            missed+=s.Missed-(rollover ? 0 : lost);
            gross+=s.Sales-(rollover ? 0 : takings);
            bill+=s.Materials-(rollover ? 0 : cost);
            if (t%5000==0) Check(s,t);
        }
        int net=s.Cash-opening-s.Wages;
        if (net!=gross-bill-wages-s.Wages || station*s.Contract(0).Price+picnic*s.Contract(1).Price!=income ||
            (station+picnic==0)!=(income==0) || !enabled && income>0 || adopt && (station==0 || picnic==0)) throw new Exception($"outlet ledger menu={menu} side={heat} rail={rail} park={park} sent={station}/{picnic} income={income} net={net} gross={gross} paid={bill} wages={wages+s.Wages} onDisplay={s.OnDisplay} store={served}");
        output.WriteLine($"{menu}\t{heat}\t{rail}\t{park}\t{station}\t{picnic}\t{income}\t{served}\t{missed}\t{gross}\t{bill}\t{wages+s.Wages}\t{net}\t{s.OnDisplay}\t{adopt}");
    }

    // Three minutes after taking a high-value recipe off a full display.
    // Always start with the same paid stock. No upgrades, bonuses or extra visits.
    static void ReopenCase(TextWriter output,Bread id,int day,int percent,string choice)
    {
        var model=Start().Store.Snapshot();
        model.day=day;
        model.unlocked=1<<(int)Bread.Melon;
        model.dining.menu=1<<(int)Bread.Cheese;
        model.targets[(int)id]=0;
        if (!BakeryBusiness.TryRestore(model,out var shell)) throw new Exception("window date");
        model.made[(int)id]=model.stock[(int)id]=shell.Capacity;
        model.materials=shell.Cost(ShopMenu.Get(id))*shell.Capacity;
        model.opening=model.cash+model.materials;
        if (!BakeryBusiness.TryRestore(model,out var s) || !s.SetTag(id,percent)) throw new Exception("window stock");
        var run=new ShopRun(s);
        int first=0,picks=0,offers=0,deals=0,paid=0,lost=0,opening=s.Cash,excess=0;
        int previous=0;
        for (int t=Step;t<=180000;t+=Step)
        {
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (choice!="wait" && s.Customer==BuyerStep.Waiting && t%500==0)
            {
                if (s.Substitute!=Bread.None && s.Offer(s.Substitute)) offers++;
                else if (s.Stranded==id)
                {
                    if (choice=="relist")
                    {
                        if (!s.PostMenu((1<<(int)id)|(1<<(int)Bread.Cheese))) throw new Exception("post leftovers");
                    }
                    else
                    {
                        if (!s.ShowNext(id)) throw new Exception("next refused");
                        picks++;
                        Check(s,t);
                    }
                }
                else if (choice=="next+deal" && s.Haggle()) deals++;
            }
            if (s.Completed>previous)
            {
                if (s.LastSale==Bread.None) lost++;
                else { paid++; if (s.LastSale==id) excess++; }
            }
            if (first==0 && paid>0) first=t;
            previous=s.Completed;
            if (t%5000==0) Check(s,t);
        }
        if (choice=="wait" && (paid!=0 || s.Cash!=opening) ||
            choice=="next+deal" && (first==0 || first>45000 || excess==0) ||
            choice!="relist" && (s.MenuSelection!=2 || s.Goal(id)!=0 || s.PricePercent(id)!=percent))
            throw new Exception($"Blocked case {choice} {id} day={day} tag={percent} first={first} stock={s.Stock(id)}");
        output.WriteLine($"{id}\t{day}\t{percent}\t{choice}\t{first*.001:F2}\t{picks}\t{offers}\t{deals}\t{paid}\t{lost}\t{excess}\t{s.Stock(id)}\t{s.Cash-opening}");
    }

    // Keep the starting wallet, roster and recipes identical. Only the menu,
    // tag, milk policy and owned interior change. Exclude the once-only purchase
    // from cash flow, record it separately as the investment to earn back.
    static void Rooms(TextWriter output,int board,int percent,bool milk,WindowStyle style)
    {
        const int opening=1200;
        var b=Start().Store.Snapshot();
        b.cash=b.opening=opening;
        b.day=12;
        b.floor=b.staff=b.branches=2;
        b.regulars=2;
        b.equipment=7;
        b.unlocked=1<<(int)Bread.Melon;
        b.targets[(int)Bread.Cheese]=b.targets[(int)Bread.Melon]=4;
        b.dining.moreTables=b.dining.sideOven=true;
        b.dining.breadOnly=!milk;
        if (!BakeryBusiness.TryRestore(b,out var s) || !s.PostMenu(board)) throw new Exception("decorated shop");
        foreach (var id in new[]{Bread.Cheese,Bread.Melon})
            if (!s.SetTag(id,percent)) throw new Exception("room price");
        var estimate=s.QuoteWindow(style);
        int cost=s.StyleCost(style);
        if (s.Cash!=opening || s.Decor!=WindowStyle.Original || s.Purchases!=0 ||
            estimate.Price!=cost || estimate.Balance!=opening-cost || estimate.Wages!=0 || estimate.Missing!=0)
            throw new Exception("Window preview changed the shop or showed an incorrect debit");
        if (style!=WindowStyle.Original && !s.Decorate(style,cost)) throw new Exception("fitting");
        if (!s.EstimateBoard(s.MenuSelection).Equals(estimate.Sales) || s.Cash!=estimate.Available)
            throw new Exception("Installed shop differs from its preview");
        var run=new ShopRun(s);
        int served=0,cups=0,tips=0,earned=0,paid=0;
        for (int t=Step;t<=1200000;t+=Step)
        {
            var report=s.Report;
            int day=s.Day,n=s.Served,sales=s.Sales;
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (s.Day==day)
            {
                served+=s.Served-n;
                cups+=s.Report.cups-report.cups;
                tips+=s.Report.StyleTips-report.StyleTips;
                earned+=s.Sales-sales;
            }
            else paid+=s.YesterdayWages;
            if (t%5000==0) Check(s,t);
        }
        int expected=style==WindowStyle.FlowerShop ? 2*(served-cups) : style==WindowStyle.TeaRoom ? 3*cups : 0;
        if (expected!=tips || !milk && cups!=0 || earned<tips || s.Decor!=style)
            throw new Exception("seat tip counted twice");
        int net=s.Cash-opening+cost-s.Wages;
        output.WriteLine($"{board}\t{percent}\t{milk}\t{style}\t{cost}\t{served}\t{cups}\t{tips}\t{earned}\t{paid+s.Wages}\t{net}");
    }

    // Same shop, initial roster and clock. Record what changes when the player
    // puts on an earned pin or swaps the clerk and the runner's specialities.
    static void Training(TextWriter output,int board,int price,bool swap,bool wear)
    {
        const int opening=420;
        var b=Start().Store.Snapshot();
        b.cash=b.opening=opening;
        b.day=12;
        b.floor=b.staff=2;
        b.regulars=2;
        b.equipment=7;
        b.unlocked=1<<(int)Bread.Melon;
        b.targets[(int)Bread.Cheese]=b.targets[(int)Bread.Melon]=4;
        b.dining.moreTables=b.dining.sideOven=true;
        if (!BakeryBusiness.TryRestore(b,out var s) || !s.PostMenu(board) ||
            swap && !s.Assign(1,Duty.Register)) throw new Exception("training roster");
        foreach (var id in new[]{Bread.Cheese,Bread.Melon})
            if (!s.SetTag(id,price)) throw new Exception("training prices");
        var run=new ShopRun(s);
        int served=0,trays=0,clerk=0,wages=0;
        var novice=new int[2];
        var expert=new int[2];
        var tired=new int[2];
        for (int t=Step;t<=1200000;t+=Step)
        {
            int day=s.Day,n=s.Served,d=s.AssistantBatches,c=s.ClerkSales;
            s.Advance(Step);
            run.Tick(Step*.001f);
            if (s.Day==day)
            {
                served+=s.Served-n;
                trays+=s.AssistantBatches-d;
                clerk+=s.ClerkSales-c;
            }
            else wages+=s.YesterdayWages;
            for (int i=0;i<2;i++)
            {
                int j=i==s.Cashier ? 0 : 1;
                var role=s.Role(i);
                int rank=s.Record(i).Rank(role);
                if (rank>=1 && novice[j]==0) novice[j]=t;
                if (rank==2 && expert[j]==0) expert[j]=t;
                if (s.Efficiency(i)<100) tired[j]+=Step;
                if (wear && rank>0 && s.Record(i).Pin==0 && t%5000==0 && !s.AtWorkWithTray(i))
                {
                    int cash=s.Cash;
                    if (!s.WearPin(i,role) || s.WearPin(i,role) || cash!=s.Cash) throw new Exception("pin");
                }
            }
            if (t%5000==0) Check(s,t);
        }
        if (served!=clerk || s.Record(s.Cashier).register!=Math.Min(Practice.GoldPin,clerk*BakeryBusiness.MarksPerTask(s.Cashier,Duty.Register)) ||
            s.Record(s.Runner).shelf!=Math.Min(Practice.GoldPin,trays*BakeryBusiness.MarksPerTask(s.Runner,Duty.Serving)))
            throw new Exception("lost stamps");
        int net=s.Cash-opening-s.Wages;
        output.WriteLine($"{board}\t{price}\t{swap}\t{wear}\t{clerk}\t{trays}\t{novice[0]}\t{expert[0]}\t{novice[1]}\t{expert[1]}\t{tired[0]}\t{tired[1]}\t{wages+s.Wages}\t{net}");
    }

    public static void Run()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var output=File.CreateText("ladder.tsv");
        output.AutoFlush=true;
        output.WriteLine("profile\tcheckMs\titem\tlevel\ttimeSec\tgapSec\tbefore\tcost\tafter\tday\tassists\tdeals\tclaims");
        using var price=File.CreateText("responses.tsv");
        price.AutoFlush=true;
        price.WriteLine("tag\tpromotion\tstaff\tserved\tpriceLosses\tempty\trevenue\ttips\tclerk\twages\tnet\tstock");
        for (int tag=70;tag<=160;tag+=10)
            for (int promotion=0;promotion<3;promotion++)
                foreach (bool cashier in new[]{false,true}) Prices(price,tag,promotion,cashier);
        foreach (bool help in new[]{false,true})
            foreach (bool sign in new[]{false,true})
                foreach (int interval in new[]{1000,5000,10000})
                    foreach (bool post in new[]{false,true}) Ladder(output,help,sign,interval,post);
        using var operations=File.CreateText("operations.tsv");
        operations.WriteLine("board\ttables\tside\trole\tletters\tserved\tclerk\tlost\tempty\tover\trevenue\twages\tnet\taccepted\ttips\tminCash\tpeakStock\tjointBaking\tsets\tcups\tmilkMargin");
        foreach (int menu in new[]{0,1<<(int)Bread.Cheese,1<<(int)Bread.Melon,(1<<(int)Bread.Cheese)|(1<<(int)Bread.Melon)})
            foreach (bool tables in new[]{false,true})
                foreach (bool second in new[]{false,true})
                    foreach (Duty role in new[]{Duty.Automatic,Duty.Register,Duty.Serving,Duty.Pantry,Duty.Baking})
                        foreach (bool letters in new[]{false,true})
                            for (int set=0;set<=(tables ? 1 : 0);set++)
                                Operation(operations,menu,tables,second,role,letters,set==1);
        using var counter=File.CreateText("counter.tsv");
        counter.WriteLine("fair\ttag\tstaffed\thelp\thandoffs\tdeals\tclerk\tserved\tmissed\twages\tnet\tdailySec\tfairSec");
        foreach (int week in new[]{0,1})
            foreach (int tag in new[]{80,100,120,130})
            {
                CounterWork(counter,tag,false,false,week);
                CounterWork(counter,tag,false,true,week);
                CounterWork(counter,tag,true,false,week);
            }
        using var outlets=File.CreateText("contracts.tsv");
        outlets.AutoFlush=true;
        outlets.WriteLine("menu\theat\trail\tpark\tcommute\tpicnic\toutletSales\tserved\tmissed\tgross\tmaterials\twages\tnet\tstock\tadopt");
        foreach (int menu in new[]{0,1<<(int)Bread.Cheese,1<<(int)Bread.Melon,1<<(int)Bread.Croissant})
        foreach (bool heat in new[]{false,true})
        {
            Outlets(outlets,menu,-1,-1,heat);
            for (int rail=0;rail<3;rail++)
            for (int park=0;park<3;park++)
            {
                Outlets(outlets,menu,rail,park,heat);
                Outlets(outlets,menu,rail,park,heat,true);
            }
        }
        using var school=File.CreateText("training.tsv");
        school.WriteLine("menu\ttag\tswap\twear\tclerk\ttrays\tregisterMs\tregisterGoldMs\tshelfMs\tshelfGoldMs\tclerkSlowMs\trunnerSlowMs\twages\tnet");
        foreach (int menu in new[]{1<<(int)Bread.Cheese,1<<(int)Bread.Melon,(1<<(int)Bread.Cheese)|(1<<(int)Bread.Melon)})
            foreach (int tag in new[]{80,100,120,130})
                foreach (bool swap in new[]{false,true})
                    foreach (bool wear in new[]{false,true}) Training(school,menu,tag,swap,wear);
        using var rooms=File.CreateText("interiors.tsv");
        rooms.WriteLine("menu\ttag\tmilk\tstyle\tprice\tserved\tcups\ttips\tgross\twages\tnet");
        foreach (int menu in new[]{1<<(int)Bread.Cheese,1<<(int)Bread.Melon,(1<<(int)Bread.Cheese)|(1<<(int)Bread.Melon)})
            foreach (int tag in new[]{80,100,120,130})
                foreach (bool milk in new[]{false,true})
                    foreach (WindowStyle style in Enum.GetValues(typeof(WindowStyle))) Rooms(rooms,menu,tag,milk,style);
        using var cases=File.CreateText("leftovers.tsv");
        cases.WriteLine("bread\tday\tprice\tchoice\tfirstSec\tintroductions\toffers\tdeals\tserved\tmissed\toldSales\toldStock\tcashChange");
        foreach (var id in new[]{ Bread.Melon,Bread.Croissant })
            for (int day=1;day<=5;day++)
                foreach (var tag in new[]{80,100,120,160})
                    foreach (var action in new[]{"wait","relist","next","next+deal"})
                        ReopenCase(cases,id,day,tag,action);
        Console.WriteLine($"Snapshots checked={checks}");
    }
}
