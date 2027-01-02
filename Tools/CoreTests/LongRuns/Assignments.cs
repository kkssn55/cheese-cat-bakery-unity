using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CheeseCat;

// The default hires are a cashier and a runner. Also measure player-selected
// jobs and rest, with zero, one or two active outlets. Cross all three kitchen
// setups with each team, then restore at every whole minute up to the cap.
static class Assignments
{
    const long Baseline = 2200000000L;
    const int Samples = BakeryBusiness.OfflineCap / 60 + 1;

    sealed class Scenario
    {
        public int Floor, Branches, Gear, DeliveryMask;
        public Duty First, Second;
        public bool Melon;
        public readonly int[][] Times = { new int[Samples], new int[Samples], new int[Samples] };

        ShopRun Start()
        {
            var shop = new BakeryBusiness();
            shop.StartService();
            var b = shop.Snapshot();
            b.floor = Floor;
            b.staff = First == Duty.Automatic ? 0 : Second == Duty.Automatic ? 1 : 2;
            b.branches = Branches;
            b.team[0].duty = First;
            b.team[1].duty = Second;
            b.equipment = Gear;
            b.day = 12;
            b.cash = b.opening = 420;
            b.regulars = 2;
            b.automatic = true;
            b.missionLevel = MissionLevel.Unset;
            if (Melon)
            {
                b.unlocked = 1 << (int)Bread.Melon;
                b.targets[(int)Bread.Croissant] = 3;
                b.targets[(int)Bread.Melon] = 2;
            }
            if (Branches > 0) b.targets[(int)Bread.Loaf] = 2;
            b.automaticBranches = DeliveryMask;
            if (!BakeryBusiness.TryRestore(b, out shop)) throw new Exception("setup");
            shop.StartService();
            var run = new ShopRun(shop);
            run.Checkpoint(Baseline);
            return run;
        }

        string Label => $"{Gear},{Melon},{Floor},{First},{Second},{Branches}," +
            $"{(DeliveryMask & 1) != 0},{(DeliveryMask & 2) != 0}";

        public void Measure()
        {
            for (int i = 0; i < Samples; i++)
            {
                var run = Start();
                var s = run.Store;
                run.ResumeShop(Baseline + 60*i);
                if (s.Cash != 420 + s.ReturnSlip.Net || s.Mission.Progress != 0) throw new Exception(Label);
                s.DismissReturn();
                foreach (int[] times in Times)
                {
                    int ms = 0;
                    while (!s.Mission.Ready && ms < 360000)
                    {
                        s.Advance(50);
                        run.Tick(.05f);
                        ms += 50;
                    }
                    times[i] = ms;
                    var card = s.Mission;
                    if (!s.ClaimMission(card.Id) || s.ClaimMission(card.Id) ||
                        !BakeryBusiness.TryRestore(s.Snapshot(), out _))
                        throw new Exception($"{Label} minute {i} {card.Kind}");
                }
            }
        }

        public void Write(TextWriter writer)
        {
            for (int i = 0; i < Samples; i++)
                writer.WriteLine($"{Label},{i},{Times[0][i]},{Times[1][i]},{Times[2][i]}");
        }
    }

    static IEnumerable<Scenario> Cases()
    {
        foreach (var (gear, melon) in new[] { (7, true), (0, false), (7, false) })
        {
            for (int floor = 1; floor <= 2; floor++)
                yield return new Scenario { Gear = gear, Melon = melon, Floor = floor };

            // At equal starting fatigue the two workers are interchangeable.
            // Only a break can be shared. Zero denotes an unfilled position.
            var teams = new List<(Duty, Duty)>();
            for (var a = Duty.Register; a <= Duty.Rest; a++)
            {
                teams.Add((a, Duty.Automatic));
                for (var b = a + 1; b <= Duty.Rest; b++) teams.Add((a, b));
            }
            teams.Add((Duty.Rest, Duty.Rest));
            foreach (var (first, second) in teams)
            {
                int staff = second == Duty.Automatic ? 1 : 2;
                for (int floor = staff; floor <= 2; floor++)
                for (int branches = 0; branches <= staff; branches++)
                for (int mask = 0; mask < (1 << branches); mask++)
                    yield return new Scenario { Gear = gear, Melon = melon, Floor = floor,
                        First = first, Second = second, Branches = branches, DeliveryMask = mask };
            }
        }
    }

    public static void Run()
    {
        var cases = Cases().ToArray();
        Parallel.ForEach(cases, new ParallelOptions { MaxDegreeOfParallelism = 3 }, c => c.Measure());
        using var file = File.CreateText("assignments.csv");
        file.WriteLine("gear,melon,floor,first,second,branches,stationAuto,parkAuto,minute,sellMs,displayMs,revenueMs");
        foreach (var entry in cases) entry.Write(file);
        int[] all = cases.SelectMany(c => c.Times).SelectMany(t => t).OrderBy(t => t).ToArray();
        int median = (all[(all.Length-1)/2] + all[all.Length/2]) / 2;
        Console.WriteLine($"profiles={cases.Length} cards={all.Length} minMs={all[0]} medianMs={median} " +
            $"maxMs={all[all.Length-1]} under60s={all.Count(t => t < 60000)} over180s={all.Count(t => t > 180000)}");
        if (all.Any(t => t < 60000 || t > 180000)) throw new Exception("Goal outside one to three minutes");
    }
}
