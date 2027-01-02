using System;
using System.Collections.Generic;
using System.IO;
using CheeseCat;

// Cross all ratios with a walk, an actual bowl and two partial pickups. Confirm
// every eligible answer from a fresh copy, not just the initially requested bread.
static class Preparation
{
    const int Cash = 500, StepMs = 50;
    enum Split { Pending, Held, Half, MilkFirst }

    static ShopRun Start(Mix mix, Split split, bool automatic)
    {
        var seed = new BakeryBusiness();
        seed.StartService();
        var book = seed.Snapshot();
        book.day = 2;
        book.floor = 1;
        book.cash = book.opening = Cash;
        book.automatic = automatic;
        foreach (var r in Recipe.All)
        {
            if (r.Hidden) book.known |= 1 << (int)r.Id;
            else if (r.Id >= Bread.Melon) book.unlocked |= 1 << (int)r.Id;
        }
        if (!BakeryBusiness.TryRestore(book,out var store)) throw new Exception("Preparation fixture");
        var run = new ShopRun(store);
        for (int i = 0; i < 3; i++)
        {
            var item = (Ingredient)i;
            int n = ShopRun.Measure(mix,item);
            int held = split == Split.Held || split == Split.MilkFirst && item == Ingredient.Milk
                ? n : split == Split.Half ? n/2 : 0;
            for (int j = 0; j < held; j++) store.Add(item);
            for (int j = held; j < n; j++) run.Queue(WorkPlace.Flour + i);
        }
        run.Tick(.001f);
        if (!run.Plan.Matches(mix)) throw new Exception("Fixture lost ingredients");
        return run;
    }

    static bool Fits(Mix a, Mix b) => a.flour <= b.flour && a.milk <= b.milk && a.egg <= b.egg;

    public static void Run()
    {
        var times = new List<int>();
        using var rows = File.CreateText("preparation.csv");
        rows.WriteLine("automatic,split,flour,milk,egg,request,choices,answer,readyMs,portions,cost");
        int previews = 0, questions = 0, reloads = 0;
        foreach (bool automatic in new[] { false, true })
        foreach (Split split in Enum.GetValues<Split>())
        foreach (var request in ShopMenu.All)
        for (int f = 0; f <= 4; f++)
        for (int m = 0; m <= 3; m++)
        for (int e = 0; e <= 3; e++)
        {
            var mix = new Mix(f,m,e);
            var trial = Start(mix,split,automatic);
            var choices = trial.Choices(request.Id);
            var a = request.Ingredients;
            var available = new Mix(Math.Max(f,a.flour),Math.Max(m,a.milk),Math.Max(e,a.egg));
            void Check(bool ok, string label, Bread answer = Bread.None)
            {
                if (!ok) throw new Exception(
                    $"{label} auto={automatic} split={split} bowl={f},{m},{e} request={request.Id} answer={answer}");
            }
            previews++;
            if (choices.Multiple)
            {
                questions++;
                var dest = trial.Current;
                var held = trial.Store.Bowl;
                int pending = trial.Pending;
                Check(!trial.Prepare(request.Id) && trial.Pending == pending && trial.Current == dest &&
                    trial.Store.Bowl.Matches(held) && trial.Plan.Matches(mix) && trial.Store.Cash == Cash,"Unanswered");
            }
            int count = 0;
            foreach (var answer in ShopMenu.All)
            {
                bool fits = answer == request || !Fits(mix,a) && Fits(answer.Ingredients,available);
                Check(choices.Includes(answer.Id) == fits,"Menu",answer.Id);
                if (!fits) continue;
                count++;
                var run = Start(mix,split,automatic);
                var shop = run.Store;
                int expected = shop.SuggestedPortions(answer.Id);
                Check(run.Prepare(request.Id,answer.Id) && run.Plan.Matches(answer.Ingredients) &&
                    shop.Portions == expected && run.Pending <= 10,"Selection",answer.Id);
                int ms = 0;
                void Tick()
                {
                    shop.Advance(StepMs);
                    run.Tick(StepMs/1000f);
                    ms += StepMs;
                    Check(ms <= 30000,"Route did not finish",answer.Id);
                }
                while (run.Pending > 0)
                {
                    Tick();
                    Check(run.Plan.Matches(answer.Ingredients) && shop.Cash == Cash,"Pickup",answer.Id);
                }
                Check(shop.MixResult == answer && !run.Choices().Multiple && shop.Materials == 0,"Bowl",answer.Id);
                int ready = ms;
                times.Add(ready);
                Check(BakeryBusiness.TryRestore(shop.Snapshot(),out var restored) && restored.MixResult == answer &&
                    restored.Pinned == answer && restored.Cash == Cash,"Restore",answer.Id);
                reloads++;
                Check(run.Queue(WorkPlace.Board) && !run.Queue(WorkPlace.Board),"Repeated tap",answer.Id);
                int cost = shop.BatchCost(answer,expected);
                while (run.Pending > 0) Tick();
                Check(shop.Step == BakeStep.Kneading && shop.Batch == answer && shop.Count == expected &&
                    shop.Materials == cost && shop.Cash == Cash-cost,"Payment",answer.Id);
                rows.WriteLine($"{automatic},{split},{f},{m},{e},{request.Id},{choices.Count},{answer.Id},{ready},{expected},{cost}");
            }
            Check(count == choices.Count && count > 0,"Choice count");
        }
        times.Sort();
        int n = times.Count;
        Console.WriteLine($"previews={previews} questions={questions} confirmations={n} reloads={reloads} " +
            $"medianMs={times[n/2]} p95Ms={times[n*95/100]} maxMs={times[n-1]} PASS");
    }
}
