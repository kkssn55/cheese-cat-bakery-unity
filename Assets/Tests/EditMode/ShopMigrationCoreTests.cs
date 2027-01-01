using System;
using System.IO;
using NUnit.Framework;
#if UNITY_EDITOR
using CheeseCat.Atelier;
using UnityEngine;
#else
using System.Text.Json;
#endif

namespace CheeseCat.Tests
{
    // Whole envelopes exported by the original v1 and v5 assemblies, including
    // posted receipts. The Unity run also exercises the production JSON loader.
    public sealed class ShopMigrationCoreTests
    {
        const long Start = 2200000000L;
        const long Posted = Start + 86400;

        static string Source(string name)
        {
#if UNITY_EDITOR
            string root = Path.GetDirectoryName(Application.dataPath);
#else
            string root = Directory.GetCurrentDirectory();
#endif
            return File.ReadAllText(Path.Combine(root, "Tools", "CoreTests", "Fixtures", name + ".json"));
        }

#if !UNITY_EDITOR
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions
            { IncludeFields = true, IgnoreReadOnlyProperties = true };
#endif

        static ShopRun Read(string name)
        {
            var raw = Source(name);
#if UNITY_EDITOR
            var run = WorkshopEntry.ReadShop(raw, out bool future);
            Assert.That(!future && run != null);
            return run;
#else
            using var file = JsonDocument.Parse(raw);
            var text = file.RootElement.GetProperty("book").GetRawText();
            BakeryBusiness s;
            bool loaded = name.StartsWith("V1", StringComparison.Ordinal) ?
                BakeryBusiness.TryRestore(JsonSerializer.Deserialize<ShopBook>(text, Options), out s) :
                BakeryBusiness.TryImportV5(JsonSerializer.Deserialize<V5Book>(text, Options), out s);
            Assert.That(loaded, name);
            return new ShopRun(s);
#endif
        }

        static ShopRun Reload(ShopRun before)
        {
            Assert.That(before.Store.Snapshot().version, Is.EqualTo(6));
#if UNITY_EDITOR
            string save = WorkshopEntry.Serialize(before);
            var run = WorkshopEntry.ReadShop(save, out bool future);
            Assert.That(!future && run != null);
            Assert.That(WorkshopEntry.Serialize(run), Is.EqualTo(save));
            return run;
#else
            var json = JsonSerializer.Serialize(before.Store.Snapshot(), Options);
            Assert.That(BakeryBusiness.TryRestore(JsonSerializer.Deserialize<ShopBook>(json, Options), out var store));
            return new ShopRun(store);
#endif
        }

        [Test]
        public void V1KeepsThePostedReturnAndOnlySettlesNewTime()
        {
            var run = Read("V1Posted");
            var s = run.Store;
            Assert.That(s.Automatic && s.Continuous && s.ReturnSlip.Pending);
            Assert.That(s.Day == 2 && s.Cash == 61 && s.Sales == 28 && s.ReturnSlip.Net == 21);
            Assert.That(s.Goal(Bread.Cheese) == 3 && s.Goal(Bread.Croissant) == 2 && s.OnDisplay == 4);
            Assert.That(s.OpeningLoaves, Is.EqualTo(5));
            Assert.That(s.YesterdaySales == 48 && s.YesterdayMaterials == 51 && s.YesterdayWages == 0 &&
                s.YesterdayAdjustment == 0 && s.YesterdayProfit == -3);
            Assert.That(s.ReviewOrders(Bread.Cheese), Is.EqualTo(default(OrderReview)));
            Assert.That(s.LastSale == Bread.Croissant && s.Customer == BuyerStep.Leaving);
            Assert.That(!run.ResumeShop(Start + 1800) && !run.ResumeShop(Start));
            Assert.That(s.Cash, Is.EqualTo(61));
            run = Reload(run);
            Assert.That(run.ResumeShop(Start + 3600));
            int after = 61 + run.Store.ReturnSlip.Net;
            run = Reload(run);
            Assert.That(!run.ResumeShop(Start + 3600) && run.Store.Cash == after);
        }

#if UNITY_EDITOR
        [TestCase("{}")]
        [TestCase("{\"book\":{}}")]
        [TestCase("{\"book\":{\"version\":6}}")]
        [TestCase("{\"book\":{\"version\":6,\"day\":1,\"portions\":3}}")]
        public void MissingWireFieldsCannotCreateAValidNewShop(string truncated)
        {
            Assert.That(WorkshopEntry.ReadShop(truncated, out bool future), Is.Null);
            Assert.That(future, Is.False);
        }

        // Exercise the same Unity preference store as a cold boot, with a disposable
        // key. A rollout can be interrupted between writing the two copies.
        [TestCase("V1Posted", true)]
        [TestCase("V1Posted", false)]
        [TestCase("V5Posted", true)]
        [TestCase("V5Posted", false)]
        public void NewestMirrorWinsEvenWhenBothTransactionsHaveTheSameUtc(string fixture, bool stalePrimary)
        {
            string key = "cheesecat.test." + Guid.NewGuid().ToString("N");
            string backup = key + ".backup";
            bool v5 = fixture == "V5Posted";
            string archive = key + (v5 ? ".source.v5" : ".source.v1");
            long now = v5 ? Posted : Start + 1800;
            try
            {
                var original = Source(fixture);
                PlayerPrefs.SetString(key, original);
                var disk = new WorkshopEntry.ShopStorage(key);
                var run = disk.Load();
                Assert.That(!disk.ReadOnly && !run.ResumeShop(now));
                disk.Save(run, now, true);
                string first = PlayerPrefs.GetString(key);
                Assert.That(PlayerPrefs.GetString(archive), Is.EqualTo(original));
                Assert.That(first != original && first == PlayerPrefs.GetString(backup));
                if (v5) Assert.That(run.Store.ClaimTransfer() && run.Store.Cash == 5225);
                else run.Store.DismissReturn();
                disk.Save(run, now, true);
                var latest = PlayerPrefs.GetString(key);
                Assert.That(latest != first && latest == PlayerPrefs.GetString(backup));
                PlayerPrefs.SetString(stalePrimary ? key : backup, first);
                disk = new WorkshopEntry.ShopStorage(key);
                run = disk.Load();
                int balance = v5 ? 5225 : 61;
                Assert.That(!disk.ReadOnly && !run.ResumeShop(now) && !run.Store.ClaimTransfer());
                Assert.That(run.Store.Cash == balance && !run.Store.ReturnSlip.Pending);
                run.Automate(true);
                disk.Save(run, now, true);
                Assert.That(run.ResumeShop(now + 10800));
                balance += run.Store.ReturnSlip.Net;
                disk.Save(run, now + 10800, true);
                PlayerPrefs.SetString(key, "{}");
                disk = new WorkshopEntry.ShopStorage(key);
                run = disk.Load();
                Assert.That(!disk.ReadOnly && !run.ResumeShop(now + 10800) && !run.ResumeShop(now));
                Assert.That(!run.Store.ClaimTransfer() && run.Store.Cash == balance && run.Store.ReturnSlip.Pending);
                disk.Save(run, now + 10800, true);
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(PlayerPrefs.GetString(backup)));
                Assert.That(PlayerPrefs.GetString(archive), Is.EqualTo(original));
                // Neither a future book nor two broken copies may be replaced by
                // the pre-claim archive or a fresh opening gift.
                foreach (string bad in new[] { "{\"book\":{\"version\":7}}", "{}" })
                {
                    PlayerPrefs.SetString(key, bad);
                    if (bad == "{}") PlayerPrefs.SetString(backup, bad);
                    disk = new WorkshopEntry.ShopStorage(key);
                    var temporary = disk.Load();
                    Assert.That(disk.ReadOnly, Is.True, bad);
                    disk.Save(temporary, now + 21600, true);
                    Assert.That(PlayerPrefs.GetString(key), Is.EqualTo(bad));
                    Assert.That(PlayerPrefs.GetString(archive), Is.EqualTo(original));
                }
            }
            finally
            {
                foreach (string name in new[] { key, backup, archive }) PlayerPrefs.DeleteKey(name);
                PlayerPrefs.Save();
            }
        }
#endif

        [Test]
        public void ArchivedSalesAreNotInferredFromTodaysBreadOrOutletPrices()
        {
            var shop=Read("V5Posted").Store;
            Assert.That(shop.Transfer.active && shop.Sales==545 && shop.BranchIncome==210 &&
                        shop.Dispatches(0)+shop.Dispatches(1)==2);
            foreach (var recipe in ShopMenu.All)
            {
                var line=shop.SalesFor(recipe.Id);
                Assert.That(line.Shipped==0 && line.Counter==0 && line.Receipts==0,recipe.Name);
            }
            Assert.That(shop.Cash==5145 && shop.Sales==545 && shop.ClaimTransfer() &&
                        shop.Cash==5225 && !shop.ClaimTransfer());
        }

        [TestCase("V5Posted")]
        [TestCase("V5Closed")]
        public void PriceSupplyPreviewLeavesTransferredMaterialsInThePantry(string source)
        {
            var s=Read(source).Store;
            int cash=s.Cash, supplies=s.Transfer.supplies;
            var tray=s.SupplyAtCounter(Bread.Cheese);
            var recipe=Recipe.Get(Bread.Cake);
            var study=s.EstimateLesson(recipe);
            Assert.That(study.Tuition==12000 && study.Ingredients>0 && study.FirstBill==0);
            Assert.That(supplies>0 && s.Transfer.supplies==supplies && s.Cash==cash && !s.Available(recipe.Id));
            Assert.That(tray.Ready==s.Reserved(Bread.Cheese) && tray.FreeSpace==s.Space);
            Assert.That(tray.MissingGold==0 && !tray.FreeSample);
            Assert.That(tray.Batch==System.Math.Min(s.Space,s.BatchLimit));
            Assert.That(s.Transfer.supplies==supplies && supplies==150 && s.Cash==cash);
        }

        [TestCase("V5Posted", 5145, 80, 1)]
        [TestCase("V5Closed", 5085, 390, 2)]
        [TestCase("V5Collected", 5475, 0, 2)]
        public void V5NeverPaysTheConsignmentOrWelcomeGiftAgain(string source, int cash, int purse, int day)
        {
            var run = Read(source);
            var s = run.Store;
            Assert.That(s.Continuous && !s.Automatic && s.Day == day && s.Cash == cash);
            Assert.That(s.FloorLevel == 2 && s.Staff == 2 && s.Branches == 2);
            Assert.That(s.Role(0) == Duty.Register && s.Role(1) == Duty.Serving);
            Assert.That(s.Transfer.notice && s.Transfer.day == 1 && s.Transfer.awayIncome == 280);
            Assert.That(s.Transfer.sales == 545 && s.Transfer.pending == purse && s.Transfer.supplies == 150);
            Assert.That(s.Transfer.branchIncome, Is.EqualTo(210));
            Assert.That(s.Wages, Is.EqualTo(day == 1 ? 6 : 0));
            Assert.That(s.Dispatches(0) == (day == 1 ? 1 : 0) && s.Dispatches(1) == (day == 1 ? 1 : 0));
            Assert.That(s.SavedUtc == Posted && !run.ResumeShop(Posted - 100) && !run.ResumeShop(Posted));
            Assert.That(!run.ResumeShop(Posted + 86400) && s.Cash == cash);
            s.DismissTransfer();
            Assert.That(s.ClaimTransfer(), Is.EqualTo(purse > 0));
            Assert.That(!s.ClaimTransfer() && s.Cash == cash + purse && s.Sales == (day == 1 ? 545 : 0));
            Assert.That(day == 1 ? s.BranchIncome == 210 && s.Materials == 250 : s.YesterdaySales == 545);
            run.Checkpoint(Posted + 86400);
            run = Reload(run);
            Assert.That(!run.Store.Transfer.notice && !run.Store.ClaimTransfer());
            Assert.That(run.Store.OpeningLoaves, Is.Zero);
            Assert.That(run.ResumeShop(Posted + 90000) && !run.Store.ReturnSlip.Automatic);
            Assert.That(run.Store.Cash, Is.EqualTo(cash + purse));
            run.Automate(true);
            run.Checkpoint(Posted + 90000);
            Assert.That(run.ResumeShop(Posted + 93600));
            int total = cash + purse + run.Store.ReturnSlip.Net;
            Assert.That(run.Store.Transfer.supplies, Is.LessThan(150));
            run = Reload(run);
            Assert.That(!run.ResumeShop(Posted + 93600) && !run.ResumeShop(Posted));
            Assert.That(!run.Store.ClaimTransfer() && run.Store.Cash == total && run.Store.Transfer.pending == 0);
        }

        [Test]
        public void PartlyCollectedV5GiftKeepsOnlyTheUnpaidBalanceAtTheWalletLimit()
        {
            // The old till could credit only 27 of an 80-gold welcome gift.
            const int full = 999999999;
            var run = Read("V5Partial");
            var s = run.Store;
            Assert.That(s.Cash == full && s.Transfer.pending == 53 && s.Transfer.awayIncome == 280);
            Assert.That(!run.ResumeShop(Posted + 86400) && !s.ClaimTransfer() && s.Cash == full);
            s.DismissTransfer();
            run = Reload(run);
            s = run.Store;
            Assert.That(!s.CanClaimTransfer && s.Transfer.pending == 53);
            Assert.That(s.Learn(Bread.Melon) && s.Cash == full - 300);
            Assert.That(s.ClaimTransfer() && s.Cash == full - 300 + 53 && s.Sales == 545);
            run.Checkpoint(Posted + 86400);
            run = Reload(run);
            Assert.That(!run.ResumeShop(Posted + 86400) && !run.ResumeShop(Posted) && !run.Store.ClaimTransfer());
            Assert.That(run.Store.Cash == full - 247 && run.Store.Transfer.pending == 0);
        }

        [TestCase("V5Ovens", 5300, 7, 0)]
        [TestCase("V5Delivery", 1700, 3, 4)]
        public void PaidTraysFinishOnceWithReservedShelfSpace(string source, int wait, int inOvens, int carrying)
        {
            var run = Read(source);
            var s = run.Store;
            Assert.That(s.PreviousBatches == inOvens && s.Delivery.count == carrying);
            Assert.That(s.Reserved(Bread.Loaf) == 4 && s.Reserved(Bread.Cheese) == 3 && s.Space == 3);
            Assert.That(!s.Automatic && s.Goal(Bread.Loaf) == 2);
            if (carrying > 0) Assert.That(!s.Assign(1, Duty.Rest) && !s.Assign(0, Duty.Serving));
            s.Advance(wait-1);
            run = Reload(run);
            s = run.Store;
            s.Advance(1);
            Assert.That(s.PreviousBatches == 0 && s.Delivery.Empty && s.Materials == s.Transfer.materials);
            Assert.That(s.OnDisplay + s.UnitsSold, Is.EqualTo(7));
            Assert.That(s.Cash, Is.EqualTo(4600 + s.Sales));
            run = Reload(run);
            run.Store.Advance(3500);
            Assert.That(run.Store.OnDisplay + run.Store.UnitsSold, Is.EqualTo(7));
            Assert.That(run.Store.Transfer.supplies, Is.EqualTo(150));
            Reload(run);
        }

        [Test]
        public void TrayWithoutAnOldOvenDurationStillLandsExactlyOnce()
        {
            var run = Reload(Read("V5Tray"));
            var s = run.Store;
            Assert.That(s.Step == BakeStep.OnTray && s.Count == 3 && s.Reserved(Bread.Loaf) == 3);
            Assert.That(s.Cash == 425 && s.Materials == 75 && s.Profit == -75);
            Assert.That(s.Display() && !s.Display() && s.Stock(Bread.Loaf) == 3);
            s = Reload(run).Store;
            Assert.That(s.Space == 3 && s.Materials == 75 && s.Cash == 425 && !s.Display());
        }

        [Test]
        public void OldFreeLoafIsCarriedWithoutChargingOrGrantingAnotherSample()
        {
            var run = Reload(Read("V5Sample"));
            var s = run.Store;
            Assert.That(s.Cash == 0 && s.Transfer.usedSample && s.Batch.Id == Bread.Loaf);
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.Stock(Bread.Loaf) == 1 && s.Cash == 0 && s.Materials == 0 && !s.Sample);
            s.Advance(500);
            Assert.That(s.Served == 1 && s.Cash == s.LastPrice && s.Materials == 0);
            Reload(run);
        }

        [Test]
        public void ClosedShiftKeepsMarketWastePayAndNextRegularWithoutRepeatingClosing()
        {
            var run = Reload(Read("V5Shift"));
            var s = run.Store;
            Assert.That(s.Day == 13 && s.Regulars == 1 && s.Cash == 2423);
            Assert.That(s.YesterdaySales == 1238 && s.YesterdayMaterials == 570 && s.YesterdayWages == 30 &&
                s.YesterdayAdjustment == -60 && s.YesterdayProfit == 578);
            Assert.That(s.ReviewOrders(Bread.Croissant), Is.EqualTo(default(OrderReview)));
            Assert.That(s.Sales == 0 && s.WageBill == 0 && s.Transfer.supplies == 1155);
            Assert.That(s.ClaimTransfer() && s.Cash == 2598);
            s = Reload(run).Store;
            Assert.That(!s.ClaimTransfer() && s.Cash == 2598 && s.Regulars == 1 && s.Day == 13);
        }

        [Test]
        public void DelayedLegacyClaimSurvivesTwoRolloversAndCannotBeRepeated()
        {
            var run = Read("V5Posted");
            var s = run.Store;
            s.DismissTransfer();
            for (int day = 1; day <= 2; day++)
            {
                for (int t = 0; t < 600 && s.Day == day; t++) s.Advance(1000);
                run = Reload(run);
                s = run.Store;
                Assert.That(s.Day == day+1 && !s.Transfer.active && !s.Transfer.notice);
                Assert.That(s.Sales == 0 && s.BranchIncome == 0 && s.Transfer.awayIncome == 280);
                int before = s.Cash;
                Assert.That(s.ClaimTransfer(), Is.EqualTo(day == 1));
                run = Reload(run);
                s = run.Store;
                Assert.That(!s.ClaimTransfer() && s.Cash == before + (day == 1 ? 80 : 0));
            }
        }

        [Test]
        public void RejectForgedPurseImbalancedBinsAndCorruptClocks()
        {
            var text = Source("V5Posted");
#if UNITY_EDITOR
            foreach (string broken in new[] { text.Replace("\"pending\":80", "\"pending\":81"),
                text.Replace("\"lastSeen\":2200086400", "\"lastSeen\":-1"),
                text.Replace("\"ordered\":400", "\"ordered\":401"), text.Replace("\"cash\":5145", "\"cash\":5700") })
                Assert.That(WorkshopEntry.ReadShop(broken, out _), Is.Null);
            Assert.That(WorkshopEntry.ReadShop(text.Replace("\"version\":5", "\"version\":7"), out bool future), Is.Null);
            Assert.That(future);
#else
            using var doc = JsonDocument.Parse(text);
            string raw = doc.RootElement.GetProperty("book").GetRawText();
            V5Book Record() => JsonSerializer.Deserialize<V5Book>(raw, Options);
            var b = Record(); b.ledger.goals.pending++;
            Assert.That(!BakeryBusiness.TryImportV5(b, out _));
            b = Record(); b.ledger.lastSeen = -1;
            Assert.That(!BakeryBusiness.TryImportV5(b, out _));
            b = Record(); b.ledger.bins[0]++;
            Assert.That(!BakeryBusiness.TryImportV5(b, out _));
            b = Record(); b.cash++;
            Assert.That(!BakeryBusiness.TryImportV5(b, out _));
#endif
        }
    }
}
