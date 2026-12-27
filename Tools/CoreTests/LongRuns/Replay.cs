using System;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using CheeseCat;

static class Replay
{
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        { IncludeFields = true, IgnoreReadOnlyProperties = true };
    static string Write(ShopBook b) => JsonSerializer.Serialize(b, Json);

    public static int Run()
    {
        int failures = 0;
        foreach (int id in new[] { 31, 32 })
        {
            int count = 0, invalid = 0, reload = 0, errors = 0, closed = 0, inProgress = 0;
            int rewards = 0, claims = 0, reports = 0, guests = 0, wages = 0;
            using var log = File.CreateText($"bad{id}.txt");
            using var raw = File.OpenRead($"out{id}/states.jsonl.gz");
            using var data = new GZipStream(raw, CompressionMode.Decompress);
            using var reader = new StreamReader(data);
            void Fault(string message) { errors++; log.WriteLine(count + " " + message); }
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                count++;
                using var state = JsonDocument.Parse(line);
                var input = state.RootElement;
                int Value(string key) => input.GetProperty(key).GetInt32();
                var book = input.GetProperty("book");
                BakeryBusiness s;
                bool accepted = id == 31 ?
                    BakeryBusiness.TryImportV5(book.Deserialize<V5Book>(Json), out s) :
                    BakeryBusiness.TryRestore(book.Deserialize<ShopBook>(Json), out s);
                if (!accepted) { invalid++; log.WriteLine(count + " invalid"); continue; }
                s.StartService();
                var run = new ShopRun(s);
                int wallet = book.GetProperty("cash").GetInt32();
                if (s.Cash != wallet) Fault("money");
                if (id == 31)
                {
                    if (s.Transfer.supplies != Value("supply") || s.Transfer.awayIncome != Value("away") ||
                        s.Transfer.pending != Value("rewards")) Fault("inventory/award");
                    if (s.FloorLevel != book.GetProperty("floor").GetInt32() ||
                        s.Staff != book.GetProperty("staff").GetInt32() ||
                        s.Branches != book.GetProperty("branches").GetInt32()) Fault("levels");
                    if (s.Transfer.active && s.Sales != book.GetProperty("sales").GetInt32() ||
                        !s.Transfer.active && s.YesterdayProfit != Value("profit")) reports++;
                    if (!s.Transfer.active && s.Regulars != Value("regulars")) guests++;
                    if (!s.Transfer.active && s.YesterdayWages != Value("wages")) wages++;
                    if (s.Transfer.pending > 0) rewards++;
                    if (s.PreviousBatches + s.Delivery.count > 0 || s.Step != BakeStep.Empty) inProgress++;
                    if (!s.Transfer.active) closed++;
                    if (s.ClaimTransfer()) claims++;
                    if (s.Cash != wallet + Value("rewards") || s.ClaimTransfer()) Fault("reward");
                    if (run.ResumeShop(2400000000L)) Fault("paid-gap");
                }
                string serialized = Write(s.Snapshot());
                if (!BakeryBusiness.TryRestore(JsonSerializer.Deserialize<ShopBook>(serialized, Json), out var next) ||
                    serialized != Write(next.Snapshot()))
                {
                    reload++;
                    log.WriteLine(count + " reload");
                    continue;
                }
                run = new ShopRun(next);
                run.Automate(true);
                long start = Math.Max(2400000000L, next.SavedUtc);
                run.Checkpoint(start);
                int before = next.Cash, stock = next.OnDisplay;
                long back = start + BakeryBusiness.OfflineCap;
                if (!run.ResumeShop(back)) Fault("missing");
                var slip = next.ReturnSlip;
                if (slip.Limit != BakeryBusiness.OfflineCap || slip.elapsed != BakeryBusiness.OfflineCap ||
                    run.ResumeShop(back) || run.ResumeShop(start - 1) || next.Cash != before + slip.Net ||
                    stock + slip.displayed - slip.sold != next.OnDisplay || next.Space < 0 ||
                    next.ClaimTransfer() || !BakeryBusiness.TryRestore(next.Snapshot(), out _)) Fault("replay");
                if (count % 100000 == 0) Console.WriteLine($"Checked #{id} {count} states");
            }
            Console.WriteLine($"#{id} count={count} invalid={invalid} reloadFail={reload} errors={errors} " +
                $"closed={closed} inProgress={inProgress} rewards={rewards} paid={claims} " +
                $"diffReport={reports} diffRegulars={guests} diffWages={wages}");
            failures += invalid + reload + errors + reports + guests + wages;
            if (count == 0 || claims != rewards) failures++;
        }
        return failures == 0 ? 0 : 1;
    }
}
