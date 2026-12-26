using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using CheeseCat;

static class Routes
{
    static IEnumerable<FitOut[]> Orders(FitOut[] path, int depth)
    {
        if (depth == path.Length) { yield return (FitOut[])path.Clone(); yield break; }
        int Count(FitOut item) => path.Take(depth).Count(e => e == item);
        for (var item = FitOut.Showcase; item <= FitOut.Branch; item++)
        {
            int cap = item < FitOut.Floor ? 1 : item == FitOut.Floor ? 2 : Count(item - 1);
            if (Count(item) >= cap) continue;
            path[depth] = item;
            foreach (var route in Orders(path, depth + 1)) yield return route;
        }
    }

    static (int ms, int day, string line) Play(FitOut[] order, bool ship)
    {
        var s = new BakeryBusiness();
        s.StartService();
        var run = new ShopRun(s);
        run.Automate(true);
        int next = 0, paid = 0, rewards = 0, costs = 0, sales = 0, wages = 0, shipments = 0, guests = 0;
        for (int ms = 50; ms <= 3600000; ms += 50)
        {
            int today = s.Day, oldCosts = s.Materials, sent = s.Shipped, served = s.Served;
            s.Advance(50);
            run.Tick(.05f);
            if (today != s.Day)
            {
                wages += s.YesterdayWages;
                sales += s.YesterdaySales;
                costs += oldCosts;
                shipments += sent;
                guests += served;
            }
            if (s.CanClaimMission)
            {
                rewards += s.Mission.Reward;
                if (!s.ClaimMission(s.Mission.Id)) throw new Exception("claim");
            }
            var item = order[next];
            int price = item >= FitOut.Floor ? s.ExpansionPrice(item) : BakeryBusiness.UpgradePrice(item);
            if (s.Cash < price + 40 || !s.Improve(item)) continue;
            if (item == FitOut.Branch)
            {
                s.SetGoal(Bread.Loaf, 2);
                s.SetAutoShip(s.Branches - 1, ship);
            }
            paid += price;
            if (!BakeryBusiness.TryRestore(s.Snapshot(), out _)) throw new Exception("snapshot");
            if (++next < order.Length) continue;
            costs += s.Materials;
            sales += s.Sales;
            shipments += s.Shipped;
            guests += s.Served;
            if (paid != 1645 || s.MissionGold < 0 || s.Cash != 40 + rewards + sales - costs - wages - paid ||
                s.Space < 0 || s.Staff != 2 || s.Branches != 2 || s.FloorLevel != 2 || (!ship && shipments > 0))
                throw new Exception("unbalanced " + string.Join("-", order));
            return (ms, s.Day, $"{string.Join("-",order)},{ship},{ms},{s.Day},{guests},{shipments},{sales},{costs},{wages},{rewards},{paid},{s.Cash}");
        }
        throw new InvalidOperationException("Over 60 minutes " + string.Join("-", order));
    }

    public static void Run()
    {
        var routes = Orders(new FitOut[9], 0).ToArray();
        if (routes.Length != 2520) throw new Exception("missing orders " + routes.Length);
        var values = new (int ms, int day, string line)[2 * routes.Length];
        Parallel.For(0, values.Length, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            values[i] = Play(routes[i/2], i%2 == 0));
        using var output = File.CreateText("routes.csv");
        output.WriteLine("order,auto,ms,day,served,shipped,sales,materials,wages,missions,invested,cash");
        foreach (var row in values) output.WriteLine(row.line);
        for (int p = 0; p < 2; p++)
        {
            var group = values.Where((r, i) => i%2 == p);
            var times = group.Select(r => r.ms).OrderBy(t => t).ToArray();
            var days = group.Select(r => r.day).OrderBy(t => t).ToArray();
            Console.WriteLine($"auto={p == 0} n={times.Length} ms={times[0]}/{(times[1259]+times[1260])/2.0}/{times[2519]} days={days[0]}/{(days[1259]+days[1260])/2.0}/{days[2519]}");
        }
        int faster = 0, equal = 0;
        for (int i = 0; i < values.Length; i+=2)
        {
            if (values[i].ms < values[i+1].ms) faster++;
            if (values[i].ms == values[i+1].ms) equal++;
        }
        Console.WriteLine($"Auto compared with the same order faster={faster} equal={equal} slower={routes.Length-faster-equal}");
    }
}
