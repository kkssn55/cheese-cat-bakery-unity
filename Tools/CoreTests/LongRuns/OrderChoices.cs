using System;
using System.IO;
using CheeseCat;

// Play one unpaid order from the same book, including walking, actual oven
// timers and the final offer. No inventory or revenue is added between paths.
static class OrderChoices
{
    const int Step=50;
    static int cases,served;

    static void Check(bool test,string what)
    {
        if (!test) throw new InvalidOperationException(what);
    }

    static BakeryBusiness Restore(ShopBook book)
    {
        Check(BakeryBusiness.TryRestore(book,out var s),"Unreadable order");
        return s;
    }

    // Follow the first counter sale with an optional seating purchase.
    static ShopBook Second(int cash,int tag)
    {
        var fresh=new BakeryBusiness();
        fresh.StartService();
        var b=fresh.Snapshot();
        b.cash=b.opening=cash;
        var s=Restore(b);
        Check(s.SetTag(Bread.Croissant,tag) && s.SetPortions(1) && s.Add(Ingredient.Flour) &&
            s.Add(Ingredient.Milk) && s.Knead(),"First bowl");
        s.Advance(s.Remaining);
        Check(s.UseOven(),"First bake");
        s.Advance(s.Remaining);
        Check(s.UseOven() && s.Display(),"First tray");
        while (s.Completed==0 && s.VisitTime<BakeryBusiness.Visit+1000) s.Advance(Step);
        Check(s.Served==1 && s.LastPrice==10,"First sale");
        if (cash==31) Check(s.Improve(FitOut.Tables),"Tables");
        return s.Snapshot();
    }

    // A mid-game book. All regular recipes are unlocked. No clerk, milk
    // or signage bonuses, so a single sale can be reconciled in full.
    static ShopBook Counter(int day,Bread id,int cash,int seconds)
    {
        var shop=new BakeryBusiness();
        shop.StartService();
        var b=shop.Snapshot();
        b.day=day;
        b.floor=1;
        b.unlocked=120;
        b.featured=b.ticket=id;
        b.cash=b.opening=cash;
        b.visitTime=BakeryBusiness.Visit+BakeryBusiness.Patience-seconds*1000;
        shop=Restore(b);
        Check(shop.SetTag(id,160),"Setting a premium price");
        return shop.Snapshot();
    }

    enum Decision { Wait, Match, Regular, Keep, Swap, Delegate, Rushed, Faster }
    static void Play(StreamWriter log,string scenario,ShopBook source,int pose,int delay,Decision decision)
    {
        var s=Restore(source);
        var run=new ShopRun(s);
        if (pose==1) run.Cook.Place(ShopFloor.Flour,ShopFloor.Back,180);
        if (pose==2) run.Cook.Place(ShopFloor.Right,ShopFloor.Front,90);
        var first=run.BatchOffer;
        var other=run.Alternative(first,decision==Decision.Faster);
        Check(first.Blocked && !s.Automatic,"Expected a blocked order");
        int elapsed=0, display=0,quoted=0, oldPrice=first.UnitPrice, limit=first.Limit;
        int buyer=s.Completed, sales=s.Sales, fees=s.Materials, start=s.Cash;
        int left=run.OrderTimeLeft;
        Bread loaf=Bread.None;
        void Tick()
        {
            Check(elapsed<60000,"Stalled counter");
            s.Advance(Step);
            run.Tick(Step*.001f);
            elapsed+=Step;
            Check(s.Cash>=0 && s.Space>=0 && s.Sales>=sales,"Invalid till");
        }
        void Until(Func<bool> done)
        {
            while (!done() && s.Completed==buyer) Tick();
        }
        void Pause()
        {
            int stop=elapsed+delay;
            Until(()=>elapsed>=stop);
        }
        bool assist=decision==Decision.Delegate;
        // The control group follows the old timing assumption of one
        // two-second allowance, using normal recipe taps without a timer
        // guard. The new manual route budgets the remaining four taps too.
        bool rush=decision==Decision.Rushed;
        bool swap=assist || rush || decision==Decision.Swap || decision==Decision.Faster;
        int allowance=swap ? run.OfferSeconds(other.Id,assist || rush) : 0;
        if (swap && left<allowance)
        {
            Check(!run.PrepareAlternative(first,other),"Manual shortcut under time pressure");
            other=default;
        }
        if (decision!=Decision.Wait && (!swap || other.Count>0))
        {
            if (swap)
            {
                loaf=other.Id;
                quoted=run.PreparationSeconds(loaf);
                bool Start()=>assist ? run.BakeAlternative(first,other) : run.PrepareAlternative(first,other);
                if (rush) Check(run.Prepare(loaf,loaf) && s.SetPortions(1),"Old manual path");
                else Check(Start() && !Start(),"Duplicate start");
            }
            else
            {
                loaf=first.Id;
                int tag=decision==Decision.Match ? first.Match : decision==Decision.Regular ? 100 : 160;
                Check(s.SetTag(loaf,tag) && run.SelectPortions(run.BatchOffer,1) &&
                    run.StartFromOffer(run.BatchOffer),"Manual pickup");
            }
            if (!assist) Until(()=>s.InBowl>0 && run.CanChangeOrder);
            void Take(WorkPlace stop,Func<bool> done)
            {
                Pause();
                if (s.Completed!=buyer) return;
                Check(run.Queue(stop),"Stopped at "+stop);
                Until(done);
            }
            if (assist) Until(()=>s.Stock(loaf)>0);
            else
            {
                Take(WorkPlace.Board,()=>s.Step==BakeStep.Dough);
                Take(WorkPlace.Oven,()=>s.Step==BakeStep.Ready);
                Take(WorkPlace.Oven,()=>s.Step==BakeStep.OnTray);
                Take(WorkPlace.Display,()=>s.Stock(loaf)>0);
            }
            if (s.Stock(loaf)>0)
            {
                display=elapsed;
                if (swap)
                {
                    Until(()=>s.Substitute==loaf);
                    Pause();
                    if (s.Completed==buyer)
                    {
                        var order=run.BatchOffer;
                        var ready=run.ShelfOffer(order);
                        bool Sell()=>ready.Count==0 ? s.Offer(loaf) : run.OfferFromShelf(order,ready);
                        Check(Sell() && !Sell(),"Substitution");
                    }
                }
            }
        }
        Until(()=>s.Completed!=buyer);
        int revenue=s.Sales-sales, cost=s.Materials-fees;
        bool sold=revenue!=0;
        Check(s.Completed==buyer+1 && s.Cash==start+revenue-cost &&
            s.Materials==fees+cost && !s.Automatic,"Reconcile");
        if (sold)
        {
            Check(loaf==s.LastSale && s.Price(loaf)==revenue && revenue<=limit &&
                s.LastPrice==revenue && s.OnDisplay==0 && s.Materials-fees==s.BatchCost(ShopMenu.Get(loaf),1),
                "Wrong sale");
            served++;
        }
        if (swap && !rush && other.Count>0)
            Check(sold && display<=quoted*1000+1000+(assist ? 0 : 4*delay),
                $"Missed {scenario} {decision} left={left} day={s.Day} loaf={loaf} pose={pose} delay={delay} eta={quoted} shelf={display} sold={sold}");
        var copy=Restore(s.Snapshot());
        Check(copy.Cash==s.Cash && copy.Completed==s.Completed && !copy.Offer(loaf),"Duplicate checkout");
        cases++;
        log.WriteLine(string.Join("\t",scenario,s.Day,pose,delay,left,first.Id,limit,oldPrice,first.Cost,start,
            decision,loaf,quoted,allowance,display,elapsed,revenue,cost,revenue-cost,s.Cash,s.OnDisplay,s.Step));
    }

    public static void Run()
    {
        using var log=new StreamWriter("order_choices.tsv");
        log.NewLine="\n";
        log.WriteLine("case\tday\tpose\tdelayMs\tleftSec\torder\tlimit\tposted\tcost\tstart\tdecision\tbread\tetaSec\tbudgetSec\tshelfMs\tendMs\trevenue\tpaid\tgain\tcash\tstock\tstep");
        var high=Second(40,160);
        var shortfall=Second(31,100);
        foreach (int pose in new[]{0,1,2})
        foreach (int delay in new[]{0,350,900,1800})
        {
            foreach (var choice in new[]{Decision.Wait,Decision.Keep,Decision.Regular,Decision.Match})
                Play(log,"price",high,pose,delay,choice);
            foreach (var choice in new[]{Decision.Wait,Decision.Swap,Decision.Delegate})
                Play(log,"tables",shortfall,pose,delay,choice);
            foreach (int day in new[]{2,3,4})
            foreach (int left in new[]{12,18,20,23,26,29,30})
            foreach (int cash in new[]{6,10,17})
            foreach (var choice in new[]{Decision.Rushed,Decision.Swap,Decision.Faster,Decision.Delegate})
                Play(log,"cake",Counter(day,Bread.Cake,cash,left),pose,delay,choice);
        }
        Console.WriteLine($"orders={cases} sold={served} restored={cases}");
    }
}
