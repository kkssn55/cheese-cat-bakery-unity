using System;
using NUnit.Framework;
using UnityEngine;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    // The shop's save as text. Four version 4 saves were written by the rules of commit 7caccc8,
    // field by field in JsonUtility's order. None of them has a field of version 5. Today's game
    // has to open them as they were left and finish their day under the rules they opened with.
    public sealed class SeasonSaveTests
    {
        // Day 3, open. Three pieces of furniture, two staff, and a guest at the counter for a roll that is not baked yet.
        const string Waiting =
            "{\"ledger\":{\"bins\":[0,0,0,0,4,0,2,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,2,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0," +
            "0,0,0,0,0,0,0,0,0,0,0,0,0,0],\"discarded\":[0,0,0,0,0,0,0,0,0,0,0,0],\"lastSeen\":0,\"mayTrade\":false," +
            "\"noConsignment\":false,\"away\":[0,0,0,0,0,0,0,0,0,0],\"awayMoney\":[0,0,0,0,0,0,0,0,0,0],\"note\":{\"seconds\":0," +
            "\"sold\":0,\"baked\":0,\"income\":0,\"ingredients\":0,\"recovery\":0,\"capped\":false},\"owned\":7,\"places\":[3,2," +
            "1],\"goals\":{\"today\":0,\"weekSales\":0,\"weekTrends\":0,\"weekMask\":0,\"career\":0,\"pending\":0," +
            "\"collected\":0,\"earnedToday\":0,\"saleDays\":0,\"trendDays\":0,\"profitDays\":0,\"volumeWeeks\":0," +
            "\"trendWeeks\":0,\"paidTotal\":0,\"lifetimeSales\":0,\"bestRating\":0},\"chilled\":0,\"coldTime\":0,\"wages\":0," +
            "\"team\":[{\"duty\":0,\"fatigue\":6000,\"worked\":6000,\"breaks\":0,\"tasks\":0},{\"duty\":0,\"fatigue\":6000," +
            "\"worked\":6000,\"breaks\":0,\"tasks\":0}],\"eventGuests\":0,\"eventReceipts\":0,\"localMilk\":2,\"reputation\":50," +
            "\"reputationChange\":0,\"happiness\":0,\"opinions\":0,\"lastScore\":0,\"waited\":3000,\"priceWait\":0}," +
            "\"version\":4,\"day\":3,\"cash\":1340,\"opening\":2000,\"equipment\":0,\"unlocked\":0,\"known\":0,\"regulars\":0," +
            "\"materials\":0,\"sales\":0,\"purchases\":580,\"completed\":0,\"missed\":0,\"substituted\":0,\"priceLosses\":0," +
            "\"stock\":[0,0,0,0,0,0,0,0,0,0],\"price\":[0,0,0,0,0,0,0,0,0,0],\"made\":[0,0,0,0,0,0,0,0,0,0],\"sold\":[0,0,0,0,0," +
            "0,0,0,0,0],\"takings\":[0,0,0,0,0,0,0,0,0,0],\"hours\":1,\"step\":0,\"bowl\":{\"flour\":0,\"milk\":0,\"egg\":0}," +
            "\"featured\":2,\"pinned\":2,\"batch\":0,\"lastSale\":0,\"hint\":0,\"portions\":2,\"count\":0,\"remaining\":0," +
            "\"batchTime\":0,\"visitTime\":3000,\"lastPrice\":0,\"assisted\":false,\"elapsed\":6000,\"ordered\":80," +
            "\"openingPantry\":0,\"snacks\":0,\"goldenSales\":0,\"premium\":0,\"floor\":2,\"staff\":2,\"branches\":0," +
            "\"station\":0,\"park\":0,\"stationSales\":0,\"parkSales\":0,\"clerkSales\":0,\"deliveries\":0," +
            "\"window\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0,\"snack\":false," +
            "\"golden\":false},\"garden\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0," +
            "\"snack\":false,\"golden\":false},\"corner\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0," +
            "\"flags\":0,\"snack\":false,\"golden\":false},\"tableTrip\":0,\"collected\":false,\"addSnack\":false," +
            "\"delivery\":{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0},\"helperReturn\":0,\"expanded\":false," +
            "\"trayGolden\":false,\"lastGolden\":false,\"packs\":[0,0,2,0,0,0,0,0,0,0],\"golden\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"soldGolden\":[0,0,0,0,0,0,0,0,0,0],\"ovens\":[{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}," +
            "{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}],\"carriedCost\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"carriedRevenue\":[0,0,0,0,0,0,0,0,0,0],\"carriedSales\":[0,0,0,0,0,0,0,0,0,0]}";

        // Day 1, closed. Three golden loaves sold, 10G of prizes not yet claimed.
        const string FirstDay =
            "{\"ledger\":{\"bins\":[0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0," +
            "0,0,0,0,0,0,0,0,0,0,0,0,0,0],\"discarded\":[0,0,0,0,0,0,0,0,0,0,0,0],\"lastSeen\":0,\"mayTrade\":false," +
            "\"noConsignment\":false,\"away\":[0,0,0,0,0,0,0,0,0,0],\"awayMoney\":[0,0,0,0,0,0,0,0,0,0],\"note\":{\"seconds\":0," +
            "\"sold\":0,\"baked\":0,\"income\":0,\"ingredients\":0,\"recovery\":0,\"capped\":false},\"owned\":0,\"places\":[0,0," +
            "0],\"goals\":{\"today\":1,\"weekSales\":3,\"weekTrends\":0,\"weekMask\":0,\"career\":0,\"pending\":10," +
            "\"collected\":0,\"earnedToday\":10,\"saleDays\":1,\"trendDays\":0,\"profitDays\":0,\"volumeWeeks\":0," +
            "\"trendWeeks\":0,\"paidTotal\":0,\"lifetimeSales\":3,\"bestRating\":54},\"chilled\":0,\"coldTime\":0,\"wages\":0," +
            "\"team\":[{\"duty\":0,\"fatigue\":0,\"worked\":0,\"breaks\":0,\"tasks\":0},{\"duty\":0,\"fatigue\":0,\"worked\":0," +
            "\"breaks\":0,\"tasks\":0}],\"eventGuests\":0,\"eventReceipts\":0,\"localMilk\":0,\"reputation\":54," +
            "\"reputationChange\":4,\"happiness\":280,\"opinions\":3,\"lastScore\":84,\"waited\":0,\"priceWait\":0}," +
            "\"version\":4,\"day\":1,\"cash\":557,\"opening\":500,\"equipment\":0,\"unlocked\":0,\"known\":512,\"regulars\":0," +
            "\"materials\":150,\"sales\":207,\"purchases\":0,\"completed\":3,\"missed\":0,\"substituted\":0,\"priceLosses\":0," +
            "\"stock\":[0,0,0,0,0,0,0,0,0,0],\"price\":[0,0,0,0,0,0,0,0,0,0],\"made\":[0,0,0,0,0,0,0,0,0,6],\"sold\":[0,0,0,0,0," +
            "0,0,0,0,3],\"takings\":[0,0,0,0,0,0,0,0,0,207],\"hours\":2,\"step\":0,\"bowl\":{\"flour\":0,\"milk\":0,\"egg\":0}," +
            "\"featured\":9,\"pinned\":9,\"batch\":0,\"lastSale\":9,\"hint\":0,\"portions\":3,\"count\":0,\"remaining\":0," +
            "\"batchTime\":0,\"visitTime\":0,\"lastPrice\":69,\"assisted\":false,\"elapsed\":150000,\"ordered\":150," +
            "\"openingPantry\":0,\"snacks\":3,\"goldenSales\":3,\"premium\":42,\"floor\":0,\"staff\":0,\"branches\":0," +
            "\"station\":0,\"park\":0,\"stationSales\":0,\"parkSales\":0,\"clerkSales\":0,\"deliveries\":0," +
            "\"window\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0,\"snack\":false," +
            "\"golden\":false},\"garden\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0," +
            "\"snack\":false,\"golden\":false},\"corner\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0," +
            "\"flags\":0,\"snack\":false,\"golden\":false},\"tableTrip\":0,\"collected\":false,\"addSnack\":false," +
            "\"delivery\":{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0},\"helperReturn\":0,\"expanded\":false," +
            "\"trayGolden\":false,\"lastGolden\":true,\"packs\":[0,0,0,0,0,0,0,0,0,0],\"golden\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"soldGolden\":[0,0,0,0,0,0,0,0,0,3],\"ovens\":[{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}," +
            "{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}],\"carriedCost\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"carriedRevenue\":[0,0,0,0,0,0,0,0,0,0],\"carriedSales\":[0,0,0,0,0,0,0,0,0,0]}";

        // The morning of day 12: an aged pantry, two regulars, a tired clerk, 150G of prizes.
        const string Friday =
            "{\"ledger\":{\"bins\":[0,0,0,9,0,3,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,3,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0," +
            "0,0,0,0,0,0,0,0,0,0,0,0,3,0],\"discarded\":[0,0,0,0,0,0,0,0,0,0,0,0],\"lastSeen\":0,\"mayTrade\":false," +
            "\"noConsignment\":false,\"away\":[0,0,0,0,0,0,0,0,0,0],\"awayMoney\":[0,0,0,0,0,0,0,0,0,0],\"note\":{\"seconds\":0," +
            "\"sold\":0,\"baked\":0,\"income\":0,\"ingredients\":0,\"recovery\":0,\"capped\":false},\"owned\":0,\"places\":[0,0," +
            "0],\"goals\":{\"today\":0,\"weekSales\":3,\"weekTrends\":1,\"weekMask\":0,\"career\":3,\"pending\":150," +
            "\"collected\":0,\"earnedToday\":0,\"saleDays\":1,\"trendDays\":1,\"profitDays\":0,\"volumeWeeks\":0," +
            "\"trendWeeks\":0,\"paidTotal\":0,\"lifetimeSales\":3,\"bestRating\":54},\"chilled\":0,\"coldTime\":0,\"wages\":0," +
            "\"team\":[{\"duty\":0,\"fatigue\":118000,\"worked\":0,\"breaks\":0,\"tasks\":0},{\"duty\":0,\"fatigue\":0," +
            "\"worked\":0,\"breaks\":0,\"tasks\":0}],\"eventGuests\":0,\"eventReceipts\":0,\"localMilk\":0,\"reputation\":54," +
            "\"reputationChange\":0,\"happiness\":0,\"opinions\":0,\"lastScore\":0,\"waited\":0,\"priceWait\":0},\"version\":4," +
            "\"day\":12,\"cash\":2865,\"opening\":2865,\"equipment\":0,\"unlocked\":0,\"known\":512,\"regulars\":2," +
            "\"materials\":0,\"sales\":0,\"purchases\":0,\"completed\":0,\"missed\":0,\"substituted\":0,\"priceLosses\":0," +
            "\"stock\":[0,0,0,0,0,0,0,0,0,0],\"price\":[0,0,0,0,0,0,0,0,0,0],\"made\":[0,0,0,0,0,0,0,0,0,0],\"sold\":[0,0,0,0,0," +
            "0,0,0,0,0],\"takings\":[0,0,0,0,0,0,0,0,0,0],\"hours\":0,\"step\":0,\"bowl\":{\"flour\":0,\"milk\":0,\"egg\":0}," +
            "\"featured\":2,\"pinned\":2,\"batch\":0,\"lastSale\":0,\"hint\":0,\"portions\":3,\"count\":0,\"remaining\":0," +
            "\"batchTime\":0,\"visitTime\":0,\"lastPrice\":0,\"assisted\":false,\"elapsed\":0,\"ordered\":0," +
            "\"openingPantry\":195,\"snacks\":0,\"goldenSales\":0,\"premium\":0,\"floor\":1,\"staff\":1,\"branches\":0," +
            "\"station\":0,\"park\":0,\"stationSales\":0,\"parkSales\":0,\"clerkSales\":0,\"deliveries\":0," +
            "\"window\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0,\"snack\":false," +
            "\"golden\":false},\"garden\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0," +
            "\"snack\":false,\"golden\":false},\"corner\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0," +
            "\"flags\":0,\"snack\":false,\"golden\":false},\"tableTrip\":0,\"collected\":false,\"addSnack\":false," +
            "\"delivery\":{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0},\"helperReturn\":0,\"expanded\":false," +
            "\"trayGolden\":false,\"lastGolden\":false,\"packs\":[0,0,3,0,0,0,0,0,0,3],\"golden\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"soldGolden\":[0,0,0,0,0,0,0,0,0,0],\"ovens\":[{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}," +
            "{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}],\"carriedCost\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"carriedRevenue\":[0,0,0,0,0,0,0,0,0,0],\"carriedSales\":[0,0,0,0,0,0,0,0,0,0]}";

        // Day 1, open, with the note of an hour away still on the counter: two loaves consigned.
        const string Returned =
            "{\"ledger\":{\"bins\":[0,0,0,0,3,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0," +
            "0,0,0,0,0,0,0,0,0,0,0,0,0,3],\"discarded\":[0,0,0,0,0,0,0,0,0,0,0,0],\"lastSeen\":1700003600,\"mayTrade\":false," +
            "\"noConsignment\":false,\"away\":[0,0,0,0,0,0,0,0,0,2],\"awayMoney\":[0,0,0,0,0,0,0,0,0,88]," +
            "\"note\":{\"seconds\":3600,\"sold\":2,\"baked\":0,\"income\":88,\"ingredients\":0,\"recovery\":0,\"capped\":false}," +
            "\"owned\":0,\"places\":[0,0,0],\"goals\":{\"today\":0,\"weekSales\":0,\"weekTrends\":0,\"weekMask\":0,\"career\":0," +
            "\"pending\":0,\"collected\":0,\"earnedToday\":0,\"saleDays\":0,\"trendDays\":0,\"profitDays\":0,\"volumeWeeks\":0," +
            "\"trendWeeks\":0,\"paidTotal\":0,\"lifetimeSales\":0,\"bestRating\":0},\"chilled\":0,\"coldTime\":0,\"wages\":0," +
            "\"team\":[{\"duty\":0,\"fatigue\":0,\"worked\":0,\"breaks\":0,\"tasks\":0},{\"duty\":0,\"fatigue\":0,\"worked\":0," +
            "\"breaks\":0,\"tasks\":0}],\"eventGuests\":0,\"eventReceipts\":0,\"localMilk\":0,\"reputation\":50," +
            "\"reputationChange\":0,\"happiness\":0,\"opinions\":0,\"lastScore\":0,\"waited\":4500,\"priceWait\":0}," +
            "\"version\":4,\"day\":1,\"cash\":438,\"opening\":500,\"equipment\":0,\"unlocked\":0,\"known\":512,\"regulars\":0," +
            "\"materials\":75,\"sales\":88,\"purchases\":0,\"completed\":0,\"missed\":0,\"substituted\":0,\"priceLosses\":0," +
            "\"stock\":[0,0,0,0,0,0,0,0,0,1],\"price\":[0,0,0,0,0,0,0,0,0,0],\"made\":[0,0,0,0,0,0,0,0,0,3],\"sold\":[0,0,0,0,0," +
            "0,0,0,0,2],\"takings\":[0,0,0,0,0,0,0,0,0,88],\"hours\":1,\"step\":0,\"bowl\":{\"flour\":0,\"milk\":0,\"egg\":0}," +
            "\"featured\":9,\"pinned\":9,\"batch\":0,\"lastSale\":0,\"hint\":0,\"portions\":3,\"count\":0,\"remaining\":0," +
            "\"batchTime\":0,\"visitTime\":2640,\"lastPrice\":0,\"assisted\":false,\"elapsed\":7500,\"ordered\":150," +
            "\"openingPantry\":0,\"snacks\":0,\"goldenSales\":0,\"premium\":0,\"floor\":0,\"staff\":0,\"branches\":0," +
            "\"station\":0,\"park\":0,\"stationSales\":0,\"parkSales\":0,\"clerkSales\":0,\"deliveries\":0," +
            "\"window\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0,\"snack\":false," +
            "\"golden\":false},\"garden\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0,\"flags\":0," +
            "\"snack\":false,\"golden\":false},\"corner\":{\"menu\":0,\"paid\":0,\"total\":0,\"served\":0,\"readyAt\":0," +
            "\"flags\":0,\"snack\":false,\"golden\":false},\"tableTrip\":0,\"collected\":false,\"addSnack\":false," +
            "\"delivery\":{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0},\"helperReturn\":0,\"expanded\":false," +
            "\"trayGolden\":false,\"lastGolden\":false,\"packs\":[0,0,0,0,0,0,0,0,0,3],\"golden\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"soldGolden\":[0,0,0,0,0,0,0,0,0,0],\"ovens\":[{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}," +
            "{\"bread\":0,\"count\":0,\"left\":0,\"duration\":0,\"age\":0}],\"carriedCost\":[0,0,0,0,0,0,0,0,0,0]," +
            "\"carriedRevenue\":[0,0,0,0,0,0,0,0,0,0],\"carriedSales\":[0,0,0,0,0,0,0,0,0,0]}";

        // The text the game stores holds the shop inside the place of the owner.
        [Serializable]
        sealed class Stored
        {
            public ShopBook book;
            public float x,z,yaw;
        }

        static BakeryBusiness Load(string json)
        {
            foreach(string field in new[] {"since","marketUnits","rentPaid","verdict","bargain","gifted","season","history","gifts","gift"})
                Assert.That(json,Does.Not.Contain("\""+field+"\""));
            var stored=JsonUtility.FromJson<Stored>("{\"book\":"+json+",\"x\":0.5,\"z\":0.25,\"yaw\":90.0}");
            Assert.That(stored.book.version,Is.EqualTo(4));
            Assert.That(JsonUtility.ToJson(JsonUtility.FromJson<ShopBook>(json)),Is.EqualTo(JsonUtility.ToJson(stored.book)));
            string before=JsonUtility.ToJson(stored.book);
            var s=Resume(stored.book);
            Assert.That(JsonUtility.ToJson(stored.book),Is.EqualTo(before),"The import wrote into the loaded record");
            var b=s.Snapshot();
            Assert.That(b.version==5 && b.since==b.day+1 && !s.Modern && !s.Seasoned);
            // As text, a new ledger and this one agree on everything that version 5 added.
            var fresh=new OwnerLedger();
            Assert.That(JsonUtility.ToJson(b.ledger.season),Is.EqualTo(JsonUtility.ToJson(fresh.season)));
            Assert.That(JsonUtility.ToJson(b.ledger.history),Is.EqualTo(JsonUtility.ToJson(fresh.history)));
            Assert.That(b.ledger.marketUnits==0 && b.ledger.repair==0 && b.ledger.rentPaid==0 && b.ledger.vip==0);
            Assert.That(b.ledger.verdict==Verdict.None && b.ledger.party==PartyOrder.None && b.ledger.bargain==Bread.None);
            Assert.That(!b.ledger.gifted && b.ledger.goals.gifts==0 && b.ledger.note.gift==0);
            return RoundTrip(s);
        }

        // Out to text and back must not change a single byte, or every autosave would drift.
        static BakeryBusiness RoundTrip(BakeryBusiness s)
        {
            string json=JsonUtility.ToJson(s.Snapshot());
            var read=JsonUtility.FromJson<ShopBook>(json);
            Assert.That(JsonUtility.ToJson(read),Is.EqualTo(json));
            var again=Resume(read);
            Assert.That(JsonUtility.ToJson(again.Snapshot()),Is.EqualTo(json));
            string stored=JsonUtility.ToJson(new Stored {book=s.Snapshot(),x=.4f,z=1.3f,yaw=-165});
            Assert.That(JsonUtility.ToJson(JsonUtility.FromJson<Stored>(stored)),Is.EqualTo(stored));
            return again;
        }

        [Test]
        public void AGuestWaitingInAFurnishedShopIsServedUnderTheOldRules()
        {
            var s=Load(Waiting);
            Assert.That(s.Day==3 && s.Hours==ShopHours.Open && s.Cash==1340 && s.Purchases==580 && s.Seats==4);
            Assert.That(s.At(0)==Furniture.Lamp && s.At(1)==Furniture.Flowers && s.At(2)==Furniture.Bench);
            Assert.That(s.Customer==BuyerStep.Waiting && s.VisitTime==3000 && s.Waited==3000 && s.Wanted==Bread.Croissant);
            // The set is worth nothing yet: no tip, no patience, no shorter visit.
            Assert.That(s.SetTip==0 && s.Comfort==0 && s.VisitMs==BakeryBusiness.Visit && s.TotalPacks==2);
            Assert.That(s.SetPortions(2) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven(0,s.Elapsed) && s.Display());
            s=RoundTrip(s);
            s.Advance(BakeryBusiness.ServiceMs);
            // The rules of that commit end the same day with these figures.
            Assert.That(s.Cash==1512 && s.Sales==226 && s.Profit==92 && s.Reputation==54 && s.Rewards==135);
            Assert.That(s.Served==2 && s.Missed==0 && s.ClerkSales==2 && s.GoldenSales==2 && s.Wages==60);
            s=RoundTrip(s);
            Assert.That(s.Tomorrow() && s.Modern && !s.Seasoned);
        }

        [Test]
        public void TheClosedFirstDayKeepsItsPrizeAndTurnsThePage()
        {
            var s=Load(FirstDay);
            Assert.That(s.Day==1 && s.Hours==ShopHours.Closed && s.Cash==557 && s.Sales==207 && s.Profit==57);
            Assert.That(s.UnitsSold==3 && s.GoldenSales==3 && s.Reputation==54 && s.ReputationChange==4 && s.Rewards==10);
            Assert.That(s.CollectRewards() && !s.CollectRewards() && s.Cash==567);
            // Days before the update are not counted again.
            Assert.That(s.Career.golden==0 && s.SeasonBook.days==0);
            s=RoundTrip(s);
            Assert.That(s.Tomorrow() && s.Day==2 && s.Modern && s.Opening==567);
            RoundTrip(s);
        }

        [Test]
        public void AFridayMorningFinishesWithoutTheMarketAndSaturdayBringsTheCalendar()
        {
            var s=Load(Friday);
            Assert.That(s.Day==12 && s.Hours==ShopHours.Preparing && s.Cash==2865 && s.Regulars==2 && s.TotalPacks==6);
            Assert.That(s.PantryValue==195 && s.Reputation==54 && s.Rewards==150 && s.WeeklySales==3);
            // Under the new calendar this would be a dear Friday with a picnic.
            Assert.That(s.MarketSlot<0 && !s.PartyOffered && !s.BookParty(true));
            Assert.That(s.UnitPrice(IngredientStock.Milk)==9 && s.PatronAt(0)==Patron.Casual);
            Assert.That(s.Open());
            s.Advance(BakeryBusiness.ServiceMs);
            Assert.That(s.Cash==2835 && s.Profit==-57 && s.WasteCost==27 && s.Wages==30 && s.Reputation==54 && s.Rewards==150);
            s=RoundTrip(s);
            Assert.That(s.Tomorrow() && s.Seasoned && s.Weekend && s.OvenTrouble && s.PatronAt(0)==Patron.Regular);
            RoundTrip(s);
        }

        [Test]
        public void AnUnreadReturnNoteIsStillThereAndIsNotPaidAgain()
        {
            var s=Load(Returned);
            Assert.That(s.Day==1 && s.Hours==ShopHours.Open && s.Cash==438 && s.AwaySold==2 && s.AwayIncome==88);
            Assert.That(s.ReturnNote.Pending && s.ReturnNote.sold==2 && s.ReturnNote.gift==0 && s.OnDisplay==1);
            Assert.That(s.LastSeen==1700003600 && !s.ReturnAt(1700003600));
            s.DismissReturn();
            // The day of the update still knows no return gift, however long the absence.
            s.ReturnAt(1700003600+80*3600);
            Assert.That(s.ReturnNote.gift==0 && s.Rewards==0 && s.AwaySold==2);
            s=RoundTrip(s);
            s.Advance(BakeryBusiness.ServiceMs);
            Assert.That(s.Cash==493 && s.Sales==143 && s.Profit==68 && s.Reputation==54 && s.Served==1 && s.Rewards==10);
            Assert.That(s.Tomorrow() && s.Stamp(1700400000,false) && s.ReturnAt(1700400000+80*3600));
            Assert.That(s.ReturnNote.gift==120 && s.Snapshot().ledger.gifted);
            RoundTrip(s);
        }

        [Test]
        public void EveryFieldOfTheSeasonSurvivesTheTextOfVersionFive()
        {
            // Friday, a picnic day: dear milk, a booked party and three days away.
            var b=new ShopBook {day=12,cash=4000,opening=4000};
            b.ledger.reputation=84;
            var s=Resume(b);
            Assert.That(s.BuySupply(IngredientStock.Milk,7) && s.BookParty(true) && s.Stamp(1000,false) && s.ReturnAt(1000+80*3600));
            Assert.That(s.Buy(Packs(Bread.Loaf,3)) && s.SetPrice(Bread.Croissant,-1) && s.Open());
            string json=JsonUtility.ToJson(s.Snapshot());
            foreach(string part in new[] {"\"marketUnits\":7,","\"party\":1,","\"bargain\":2,","\"gifted\":true,","\"gifts\":240",
                "\"gift\":240,","\"version\":5,","\"since\":1,"}) Assert.That(json,Does.Contain(part));
            RoundTrip(s);

            // The worn element of the second season, after one season of trade.
            b=new ShopBook {day=38,cash=4000,opening=4000};
            b.ledger.history=new CareerJournal {income=9000000000,bestSales=8000000000,served=900,golden=80,clean=3,praise=2,
                parties=4,rents=1,seasons=1,lastGrade=3,bestGrade=4};
            b.ledger.season=new SeasonJournal {sales=7000000000,profit=-5000000000,guests=200,days=7,best=2000000000};
            s=Resume(b);
            Assert.That(s.Repair());
            json=JsonUtility.ToJson(s.Snapshot());
            foreach(string part in new[] {"\"repair\":120,","\"income\":9000000000,","\"profit\":-5000000000,","\"bestGrade\":4,"})
                Assert.That(json,Does.Contain(part));
            RoundTrip(s);

            // A season that ends with half of the rent unpaid.
            s=Resume(new ShopBook {day=30,cash=1000,opening=1000});
            Assert.That(s.Buy(Packs(Bread.Loaf,3)) && s.Open());
            s.Advance(BakeryBusiness.ServiceMs);
            json=JsonUtility.ToJson(s.Snapshot());
            foreach(string part in new[] {"\"rentPaid\":775,","\"arrears\":1625}","\"grade\":1}","\"lastGrade\":1,"})
                Assert.That(json,Does.Contain(part));
            s=RoundTrip(s);
            Assert.That(s.Tomorrow() && RoundTrip(s).Endless && s.Arrears==1625);
        }

        [Test]
        public void ANewerSaveIsRefusedAndItsTextStaysAsItWas()
        {
            string json=JsonUtility.ToJson(new BakeryBusiness().Snapshot()).Replace("\"version\":5,","\"version\":6,");
            var b=JsonUtility.FromJson<ShopBook>(json);
            Assert.That(b.version>ShopBook.Version && !BakeryBusiness.TryRestore(b,out var s) && s==null);
            Assert.That(JsonUtility.ToJson(b),Is.EqualTo(json));
        }
    }
}
