using System;
using System.Text.Json;
using CheeseCat;

// Mix cold and warm resumes with manual input, staff changes, backdated
// checkpoints, near-full wallets, interrupted bakes, and live mission claims.
static class Soak
{
    const int Seed = 313206, Shops = 400, Returns = 120;
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        { IncludeFields = true, IgnoreReadOnlyProperties = true };
    static readonly Random Random = new Random(Seed);
    static readonly int[] Wallets = { 0, 1, 4, 7, 13, 40, 150, 500, 26000, 999999999 };
    static readonly long[] Gaps = {
        -600, -1, 0, 1, 29, 30, 31, 60, 149, 179, 180, 181, 299, 300, 510, 1799,
        1800, 3600, 10799, 10800, 10801, 28799, 28800, 28801, 86400, 172800
    };
    static int saves, claims, posts, backwards, capped, ticks, sold, prepaid, days, shipped, wages;
    static int shop, visit, swaps, dateClaims;
    static ShopRun run;
    static readonly int[] Modes = new int[4];

    static string Serialize() => JsonSerializer.Serialize(run.Store.Snapshot(), Json);
    static bool Chance(int oneIn) => Random.Next(oneIn) == 0;

    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception($"{label} shop={shop} visit={visit} {Serialize()}");
    }

    static void Reload()
    {
        string before = Serialize();
        var book = JsonSerializer.Deserialize<ShopBook>(before, Json);
        Check(BakeryBusiness.TryRestore(book, out var restored), "restore");
        Check(before == JsonSerializer.Serialize(restored.Snapshot(), Json), "round trip");
        if (Chance(2)) run = new ShopRun(restored);
        saves++;
    }

    static ShopRun Start()
    {
        int money = Wallets[shop % Wallets.Length];
        var initial = new ShopBook
        {
            day = shop % 10 == 0 ? 1 : Random.Next(2, 100), cash = money, opening = money,
            regulars = Random.Next(5), equipment = Random.Next(8),
            unlocked = shop % 3 == 0 ? 0 : 120, known = shop % 2 == 0 ? 384 : 0
        };
        if (!BakeryBusiness.TryRestore(initial, out var s)) throw new Exception("seed");
        s.StartService();
        var setup = s.Snapshot();
        setup.floor = setup.staff = setup.branches = 1 + shop % 2;
        if (!BakeryBusiness.TryRestore(setup, out s)) throw new Exception("growth");
        s.SetAutoShip(0, true);
        s.SetAutoShip(1, true);
        s.SetGoal(Bread.Loaf, 2);
        var owner = new ShopRun(s);
        owner.Automate(true);
        return owner;
    }

    static int Live()
    {
        var s = run.Store;
        if (Chance(3)) run.Automate(!Chance(5));
        if (Chance(8)) run.Cancel();
        if (Chance(8)) s.ReturnIngredients();
        if (Chance(3)) s.Promote((Bread)Random.Next(1, ShopMenu.Slots));
        if (Chance(4)) s.Improve((FitOut)Random.Next(8));
        if (Chance(3)) s.SetTag((Bread)Random.Next(1,ShopMenu.Slots),Random.Next(7,17)*10);
        if (Chance(6)) s.Recommend(s.SuggestSpecial);
        if (Chance(4)) s.PostMenu(Chance(3) ? 0 : 1<<Random.Next(1,ShopMenu.Slots));
        if (Chance(5)) s.Arrange(Random.Next(4),Random.Next(4));
        if (s.Tables==4 && Chance(6)) s.SetMilk(!s.OfferMilk);
        if (s.HasLetter && Chance(2)) s.Answer(s.Letter.issue,Chance(2));
        if (Chance(3)) s.Assign(Random.Next(2), (Duty)Random.Next(1, 6));
        if (Chance(3)) s.Ship(Random.Next(2));
        if (Chance(4) && s.Order(Random.Next(2),Random.Next(3))) swaps++;
        if (Chance(4)) s.SetAutoShip(Random.Next(2), Chance(2));
        if (Chance(5)) s.Learn((Bread)Random.Next(3, 7));
        if (Chance(7)) run.HoldBowl();
        if (Chance(8)) run.Queue((WorkPlace)Random.Next(1, 4));
        if (Chance(12)) s.FollowHint(Bread.Cookie);
        for (int id = 1; id < ShopMenu.Slots; id++)
        {
            if (Chance(6)) s.SetPrice((Bread)id, Random.Next(-1, 2));
            if (Chance(8)) s.SetGoal((Bread)id, Random.Next(s.Capacity + 1));
        }
        if (Chance(10) && s.Step == BakeStep.Empty)
        {
            run.Cancel();
            s.ReturnIngredients();
            s.Mark(Bread.Cheese);
            s.SetPortions(1);
            s.Add(Ingredient.Flour);
            s.Add(Ingredient.Milk);
            s.Knead();
        }
        int frames = Random.Next(1, 450);
        for (int f = 0; f < frames; f++)
        {
            s.Advance(50);
            run.Tick(.05f);
            ticks++;
            Check(s.Cash >= 0 && s.Space >= 0 && s.Count <= s.BatchLimit, "live bounds");
            if (!s.CanClaimMission || !Chance(80)) continue;
            var card = s.Mission;
            int before = s.Cash;
            Check(s.ClaimMission(card.Id) && !s.ClaimMission(card.Id) && s.Cash == before + card.Reward, "claim");
            claims++;
        }
        return frames / 20;
    }

    static void Resume(ref long utc)
    {
        long gap = Gaps[Random.Next(Gaps.Length)];
        bool allow = !Chance(10);
        run.Checkpoint(utc, allow);
        Reload();
        var s = run.Store;
        var before = s.Snapshot();
        int wallet = s.Cash, stock = s.OnDisplay, progress = s.Mission.Progress, day = s.Day;
        if (s.Step != BakeStep.Empty) prepaid++;
        if (gap < 0) backwards++;
        utc += gap;
        bool posted = run.ResumeShop(utc);
        Check(posted == (allow && utc - before.savedUtc >= BakeryBusiness.OfflineInterval), "time");
        Check(s.SavedUtc >= before.savedUtc && s.Day >= day, "backwards");
        Check(s.Cash >= 0 && s.Space >= 0 && s.Count <= s.BatchLimit, "bounds");
        Check(s.Letter.Equals(before.dining.post), "offline post");
        Check(s.Visits.Equals(before.visits), "offline stamps");
        Check(s.Mission.Progress == progress && s.Mission.Id == before.missionId, "offline mission");
        Check(s.Cash == s.Opening + s.Sales + s.MissionGold + s.VisitGold - s.Materials - s.Purchases, "till");
        if (posted)
        {
            var r = s.ReturnSlip;
            posts++;
            sold += r.sold;
            Check(r.mode == before.savedMode && r.elapsed == utc - before.savedUtc, "mode");
            Modes[(int)r.mode]++;
            if (r.Capped) capped++;
            Check(s.Cash == wallet + r.Net && stock + r.displayed - r.sold == s.OnDisplay, "receipt");
            Check(r.Automatic || (s.Day == day && r.sold == 0 && r.costs == 0 && r.displayed == 0 &&
                r.revenue == 0 && r.wages == 0), "auto-off");
            Check(before.step != BakeStep.Empty || s.Step == BakeStep.Empty, "unfinished charge");
            Check(r.mode == ShopAbsence.Auto || (r.costs == 0 && r.displayed <= before.delivery.count+before.dining.batch.count &&
                r.shipped == 0), "intervention");
            Check(before.delivery.count > 0 || s.Delivery.Empty || before.step != BakeStep.Empty, "carrying");
            Check(r.sold >= 2*r.shipped && r.branchRevenue >= 8*r.shipped && r.branchRevenue <= 30*r.shipped, "branch");
            Check(s.Dispatches(0) <= s.Contract(0).Pieces && s.Dispatches(1) <= s.Contract(1).Pieces, "quota");
            shipped += r.shipped;
            wages += r.wages;
        }
        else Check(s.Cash == wallet && s.OnDisplay == stock && s.Day == day, "short or rollback");
        days += s.Day - day;
        run.Checkpoint(utc);
        Reload();
        string saved = Serialize();
        Check(!run.ResumeShop(utc) && saved == Serialize(), "replay");
        run.Store.DismissReturn();
    }

    public static void Run()
    {
        for (shop = 0; shop < Shops; shop++)
        {
            run = Start();
            long utc = 2200000000L;
            run.Store.VisitDay(utc);
            for (visit = 0; visit < Returns; visit++)
            {
                utc += Live();
                Resume(ref utc);
                var s=run.Store;
                s.VisitDay(utc);
                if (!s.CanCollectVisit) continue;
                var stamp=s.Visits;
                int before=s.Cash;
                Check(s.CollectVisit(stamp.date,stamp.Reward) && s.Cash==before+stamp.Reward &&
                    !s.CollectVisit(stamp.date,stamp.Reward), "calendar prize");
                dateClaims++;
                Reload();
            }
        }
        Console.WriteLine($"seed={Seed} sessions={Shops*Returns} ticks={ticks} saves={saves} receipts={posts} " +
            $"auto={Modes[(int)ShopAbsence.Auto]} manual={Modes[(int)ShopAbsence.ManualWork]} " +
            $"off={Modes[(int)ShopAbsence.Off]} capped={capped} backwards={backwards} prepaid={prepaid} " +
            $"offlineDays={days} sold={sold} shipped={shipped} wages={wages} claims={claims} contracts={swaps} dateClaims={dateClaims} PASS");
    }
}
