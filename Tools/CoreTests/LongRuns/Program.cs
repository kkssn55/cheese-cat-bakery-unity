using System;
using System.IO;

// Optional long-running checks use a separate project so GameCI and the fast
// core suite require neither the old PR refs nor a writable source checkout.
static class Program
{
    static int Main(string[] args)
    {
        if (args.Length != 2 || args[1].Length == 0)
        {
            Console.Error.WriteLine("Usage: dotnet run --project Tools/CoreTests/LongRuns -c Release -- <routes|assignments|soak|replay|preparation|trading|shifts|service|quotes|markets|discounts|opening-tables|timing|projects|cases|receipts|tickets|signs|register|orders|shelves|held|lessons|board|refill|recovery|branches|dispatch> <scratch-dir>");
            return 2;
        }
        Directory.SetCurrentDirectory(Directory.CreateDirectory(args[1]).FullName);
        switch (args[0])
        {
            case "assignments": Assignments.Run(); return 0;
            case "routes": Routes.Run(); return 0;
            case "soak": Soak.Run(); return 0;
            case "replay": return Replay.Run();
            case "markets": CounterQuotes.Markets(); return 0;
            case "receipts": CounterQuotes.Receipts(); return 0;
            case "discounts": CounterQuotes.Discounts(); return 0;
            case "quotes": CounterQuotes.Run(); return 0;
            case "service": Trading.Service(); return 0;
            case "shifts": Trading.Shifts(); return 0;
            case "tickets": PurchaseTiming.Tickets(); return 0;
            case "signs": CounterQuotes.Signs(); return 0;
            case "orders": OrderChoices.Run(); return 0;
            case "shelves": OrderChoices.Shelves(); return 0;
            case "branches": BranchGoals.Run(); return 0;
            case "dispatch": BranchGoals.Run(extended:true); return 0;
            case "board": BoardPricing.Run(); return 0;
            case "refill": BoardPricing.Refill(); return 0;
            case "recovery": MenuRecovery.Run(); return 0;
            case "lessons": Lessons.Run(); return 0;
            case "held": HeldTrays.Run(); return 0;
            case "register": CounterQuotes.Register(); return 0;
            case "opening-tables": PurchaseTiming.OpeningTables(); return 0;
            case "timing": PurchaseTiming.Run(); return 0;
            case "trading": Trading.Run(); return 0;
            case "projects": FirstProjects.Run(); return 0;
            case "cases": FirstProjects.Cases(); return 0;
            case "preparation": Preparation.Run(); return 0;
            default: return 2;
        }
    }
}
