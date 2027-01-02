using System;
using System.IO;
using CheeseCat;

// A lesson is a one-time purchase. Compare the unit-margin illustration with
// money actually earned by a single-item shop, including unsold batches.
// No opening stock, tips claimed by hand, other recipes, or new investments.
static class Lessons
{
    const int Step=50;
    const int Days=3;

    static BakeryBusiness Restore(ShopBook book)
    {
        if (!BakeryBusiness.TryRestore(book.Copy(),out var shop))
            throw new InvalidDataException("Lesson save is not playable");
        return shop;
    }

    static void Play(TextWriter table,Recipe r,ShopBook start,LessonEstimate q,int reserve,int tag,int target)
    {
        var s=Restore(start);
        var id=r.Id;
        if (!q.Equals(s.EstimateLesson(r)) || !s.Learn(id) || s.Cash!=reserve || s.Learn(id) ||
            !s.PostMenu(1<<(int)id) || !s.SetTag(id,tag) || !s.SetGoal(id,target) ||
            !s.SetGoal(Bread.Cheese,0) || !s.SetGoal(Bread.Croissant,0))
            throw new Exception("Cannot open the single-recipe bakery");
        new ShopRun(s).Automate(true);
        s=Restore(s.Snapshot());
        if (!s.Automatic || s.Goal(id)!=target || s.Cash!=reserve || s.PricePercent(id)!=tag ||
            s.Stock(id)!=0 || s.MenuSelection!=1<<(int)id || s.Learn(id))
            throw new Exception("Lost the new recipe or charged it twice");
        var run=new ShopRun(s);
        int elapsed=0,sold=0,receipts=0,costs=0,first=0,paid=0,customers=0;
        while (s.Day<start.day+Days)
        {
            int day=s.Day,previous=s.Sold(id),income=s.Sales,bill=s.Materials,visits=s.Completed;
            s.Advance(Step);
            run.Tick(Step/1000f);
            elapsed+=Step;
            if (elapsed>Days*900000 || s.Space<0 || s.Cash<0 || s.Stock(id)<0 || s.Day>day+1)
                throw new Exception("Bakery stalled or overspent");
            bool change=s.Day!=day;
            sold+=s.Sold(id)-(change?0:previous);
            receipts+=s.Sales-(change?0:income);
            costs+=s.Materials-(change?0:bill);
            customers+=s.Completed-(change?0:visits);
            if (sold>0 && first==0) first=elapsed;
            if (s.Cash>=start.cash && paid==0) paid=elapsed;
            if (change)
            {
                if (s.Cash!=reserve+receipts-costs || sold>customers)
                    throw new Exception("Cash or sales do not reconcile");
                Restore(s.Snapshot());
                table.WriteLine(string.Join("\t",id,start.day,start.floor,reserve,target,tag,
                    q.Price,q.Ingredients,q.FirstBill,q.FirstBatchGap,q.Tuition,q.Pieces,
                    day-start.day+1,elapsed,customers,sold,receipts,costs,s.Cash,s.Reserved(id),first,paid));
            }
        }
    }

    public static void Run()
    {
        using var table=File.CreateText("lessons.tsv");
        table.WriteLine("bread\tday\tfloor\treserve\tgoal\ttag\tbase\tcost\tfirstBill\tgap\tfee\tpieces\tdays\telapsedMs\tvisits\tsold\tsales\tmaterials\tcash\treserved\tfirstMs\tbreakEvenMs");
        int count=0;
        foreach (var r in Recipe.All)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            if (r.Hidden || seed.Available(r.Id)) continue;
            foreach (int day in new[]{1,2,12})
            foreach (int floor in new[]{0,2})
            {
                var book=seed.Snapshot();
                book.day=day;
                book.floor=floor;
                int bill=Restore(book).BatchCost(r,1);
                foreach (int spare in new[]{0,bill-1,bill,3*bill,120})
                {
                    book.opening=book.cash=r.UnlockCost+spare;
                    var q=Restore(book).EstimateLesson(r);
                    if (q.Available!=spare || q.FirstBill!=bill || q.FirstBatchGap!=Math.Max(0,bill-spare) ||
                        q.Pieces*q.Margin<q.Tuition || (q.Pieces-1)*q.Margin>=q.Tuition)
                        throw new Exception($"Incorrect lesson quote {r.Id} {day} {floor} {spare} bill {bill} q {q.Available} {q.FirstBill} {q.FirstBatchGap} {q.Pieces} {q.Margin} {q.Tuition}");
                    foreach (int tag in new[]{80,100,120,160})
                    foreach (int goal in new[]{1,3})
                    {
                        Play(table,r,book,q,spare,tag,goal);
                        count++;
                    }
                }
            }
        }
        Console.WriteLine($"{count} lesson starts, {count*Days} cash reconciliations");
    }
}
