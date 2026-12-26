using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CheeseCat;
using NUnitLite;

// Called only after TryRestore accepted a save in the original game.
internal static class Archive
{
    static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        { IncludeFields = true, IgnoreReadOnlyProperties = true };
    static readonly HashSet<string> Seen = new HashSet<string>();
    static StreamWriter file;
    static int visits;

    internal static void Store(BakeryBusiness s)
    {
        visits++;
        string book = JsonSerializer.Serialize(s.Snapshot(), Json);
        if (!Seen.Add(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(book))))) return;
        file.WriteLine("{\"profit\":" + s.Profit + ",\"regulars\":" + s.NextRegulars +
#if V5
            ",\"supply\":" + s.PantryValue + ",\"wages\":" + s.Wages + ",\"away\":" + s.AwayIncome +
            ",\"rewards\":" + s.Rewards + ",\"guests\":" + s.Guests +
#endif
            ",\"book\":" + book + "}");
        if (Seen.Count % 100000 == 0) Console.WriteLine("Exported " + Seen.Count + " distinct snapshots.");
    }

    public static int Main(string[] args)
    {
        using var raw = File.Create("states.jsonl.gz");
        using var archive = new GZipStream(raw, CompressionLevel.Fastest);
        using (file = new StreamWriter(archive))
        {
            int result = new AutoRun().Execute(args);
            Console.WriteLine($"Successful restores {visits}, distinct books {Seen.Count}");
            return result;
        }
    }
}
