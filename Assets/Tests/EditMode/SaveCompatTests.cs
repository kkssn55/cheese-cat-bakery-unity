using NUnit.Framework;
using UnityEngine;

namespace CheeseCat.Tests
{
    // PR #21 QA, follow-up 6. The shop's save is read with JsonUtility. These two strings are saves
    // as the game wrote them before the shop investments (main 54a070d): the rules of that commit
    // played a first day and its snapshots were written out field by field, in JsonUtility's order.
    // Neither has the `learned` and `fresh` fields. Today's game has to open them as they were left.
    public sealed class SaveCompatTests
    {
        // Day 1, the settlement card of round 2, 772 gold in the wallet.
        const string Settlement =
            "{\"version\":2,\"day\":1,\"round\":2,\"order\":2,\"hearts\":5,\"best\":0,\"phase\":10,\"elapsed\":0,\"nextFan\":0," +
            "\"grade\":2,\"clock\":60000,\"nextGuest\":-2,\"dice\":-719891090,\"arrivals\":5,\"combo\":5,\"gold\":772,\"queue\":[]," +
            "\"roundTally\":{\"served\":9,\"orders\":4,\"perfect\":4,\"normal\":0,\"raw\":0,\"burnt\":0,\"bestCombo\":5,\"tips\":89," +
            "\"gold\":755,\"score\":155,\"reputation\":0,\"left\":0},\"dayTally\":{\"served\":10,\"orders\":5,\"perfect\":5," +
            "\"normal\":0,\"raw\":0,\"burnt\":0,\"bestCombo\":5,\"tips\":91,\"gold\":772,\"score\":175,\"reputation\":0,\"left\":0}," +
            "\"x\":0.4,\"z\":1.3,\"yaw\":30.0}";

        // Day 1, round 3: a strawberry cake in the oven, its guest and one more waiting, the baker
        // away from where a day starts.
        const string Baking =
            "{\"version\":2,\"day\":1,\"round\":3,\"order\":2,\"hearts\":5,\"best\":0,\"phase\":3,\"elapsed\":27345,\"nextFan\":25475," +
            "\"grade\":2,\"clock\":8763,\"nextGuest\":22258,\"dice\":-1629292769,\"arrivals\":7,\"combo\":5,\"gold\":772," +
            "\"queue\":[{\"bread\":6,\"count\":1,\"patience\":31567,\"look\":2,\"taken\":true}," +
            "{\"bread\":2,\"count\":1,\"patience\":37964,\"look\":0,\"taken\":false}]," +
            "\"roundTally\":{\"served\":0,\"orders\":0,\"perfect\":0,\"normal\":0,\"raw\":0,\"burnt\":0,\"bestCombo\":0,\"tips\":0," +
            "\"gold\":0,\"score\":0,\"reputation\":0,\"left\":0},\"dayTally\":{\"served\":10,\"orders\":5,\"perfect\":5," +
            "\"normal\":0,\"raw\":0,\"burnt\":0,\"bestCombo\":5,\"tips\":91,\"gold\":772,\"score\":175,\"reputation\":0,\"left\":0}," +
            "\"x\":-0.6,\"z\":0.2,\"yaw\":-165.0}";

        static DaySave Read(string json)
        {
            Assert.That(json, Does.Not.Contain("learned"));
            Assert.That(json, Does.Not.Contain("fresh"));
            // The same call the game makes when it opens (WorkshopEntry.LoadDay).
            var saved = JsonUtility.FromJson<DaySave>(json);
            Assert.That(saved, Is.Not.Null);
            Assert.That(saved.version, Is.EqualTo(OvenDay.SaveVersion));
            // The fields the old save does not have read as nothing bought.
            Assert.That(saved.learned, Is.Zero);
            Assert.That(saved.fresh, Is.Zero);
            return saved;
        }

        [Test]
        public void ASaveFromBeforeInvestmentsOpensMidRoundAsItWasLeft()
        {
            var saved = Read(Baking);
            Assert.That(saved.queue.Length, Is.EqualTo(2));
            Assert.That(saved.queue[0].taken, Is.True);
            Assert.That(saved.queue[1].patience, Is.EqualTo(37964));
            Assert.That(saved.dayTally.gold, Is.EqualTo(772));
            var path = new BakerPath();
            var day = OvenDay.Restore(saved, path);
            // Not refused: a refused save starts a new day at round 1.
            Assert.That(day.Day, Is.EqualTo(1));
            Assert.That(day.Round, Is.EqualTo(3));
            Assert.That(day.Phase, Is.EqualTo(Service.Baking));
            Assert.That(day.Elapsed, Is.EqualTo(27345));
            Assert.That(day.Clock, Is.EqualTo(8763));
            Assert.That(day.Gold, Is.EqualTo(772));
            Assert.That(day.Combo, Is.EqualTo(5));
            Assert.That(day.Waiting, Is.EqualTo(2));
            Assert.That(day.Ticket.Id, Is.EqualTo(Bread.Cake));
            Assert.That(day.Count, Is.EqualTo(1));
            // 655 ms were left on the tray when the old game wrote this save.
            Assert.That(day.RemainingMs, Is.EqualTo(655));
            Assert.That(day.DayTally.gold, Is.EqualTo(772));
            Assert.That(day.DayTally.orders, Is.EqualTo(5));
            Assert.That(path.X, Is.EqualTo(-.6f).Within(.0001f));
            Assert.That(path.Z, Is.EqualTo(.2f).Within(.0001f));
            Assert.That(path.Yaw, Is.EqualTo(-165f).Within(.0001f));
            // Nothing bought: the opening menu, no bonus, nothing new on the card.
            Assert.That(day.MenuSize, Is.EqualTo(3));
            Assert.That(day.BonusPercent, Is.Zero);
            Assert.That(day.FreshMenu, Is.Empty);
            foreach (var item in OvenDay.Investments) Assert.That(day.Owns(item.Id), Is.False, item.Name);
            // Nothing can be bought in the middle of a round.
            Assert.That(day.CanInvest(Bread.Melon), Is.False);

            // The day plays on: the cake comes out in its perfect window and is handed over.
            day.Advance(655);
            Assert.That(day.Use(Station.Hearth), Is.True);
            Assert.That(day.Phase, Is.EqualTo(Service.Bread));
            Assert.That(day.Grade, Is.EqualTo(BakeGrade.Perfect));
            Assert.That(day.Use(Station.Counter), Is.True);
            Assert.That(day.Phase, Is.EqualTo(Service.Serving));

            // Written again, the save has the two new fields at 0 and reads back the same.
            var json = JsonUtility.ToJson(day.Snapshot(path));
            Assert.That(json, Does.Contain("\"learned\":0,\"fresh\":0"));
            var again = OvenDay.Restore(JsonUtility.FromJson<DaySave>(json), new BakerPath());
            Assert.That(again.Round, Is.EqualTo(3));
            Assert.That(again.Phase, Is.EqualTo(Service.Serving));
            Assert.That(again.Gold, Is.EqualTo(772));
            Assert.That(again.MenuSize, Is.EqualTo(3));
        }

        [Test]
        public void ASaveFromBeforeInvestmentsOpensOnItsSettlementCardAndCanInvest()
        {
            var path = new BakerPath();
            var day = OvenDay.Restore(Read(Settlement), path);
            Assert.That(day.Day, Is.EqualTo(1));
            Assert.That(day.Round, Is.EqualTo(2));
            Assert.That(day.Phase, Is.EqualTo(Service.Recess));
            Assert.That(day.Gold, Is.EqualTo(772));
            Assert.That(day.RoundTally.gold, Is.EqualTo(755));
            Assert.That(day.RoundTally.tips, Is.EqualTo(89));
            Assert.That(day.MenuSize, Is.EqualTo(3));
            Assert.That(day.BonusPercent, Is.Zero);
            Assert.That(path.X, Is.EqualTo(.4f).Within(.0001f));
            Assert.That(path.Z, Is.EqualTo(1.3f).Within(.0001f));
            Assert.That(path.Yaw, Is.EqualTo(30f).Within(.0001f));
            // The card offers what the old wallet can pay for.
            Assert.That(day.Candidate.Id, Is.EqualTo(Bread.Melon));
            Assert.That(day.CanInvest(Bread.Melon), Is.True);
            Assert.That(day.CanInvest(Bread.Baguette), Is.False);
            Assert.That(day.Invest(Bread.Melon), Is.True);
            Assert.That(day.Gold, Is.EqualTo(472));
            Assert.That(day.Owns(Bread.Melon), Is.True);
            Assert.That(day.Fresh(Bread.Melon), Is.True);

            // Saved with the purchase and opened again, then the next round.
            var json = JsonUtility.ToJson(day.Snapshot(path));
            int melon = 1 << (int)Bread.Melon;
            Assert.That(json, Does.Contain($"\"learned\":{melon},\"fresh\":{melon}"));
            var again = OvenDay.Restore(JsonUtility.FromJson<DaySave>(json), new BakerPath());
            Assert.That(again.Phase, Is.EqualTo(Service.Recess));
            Assert.That(again.Gold, Is.EqualTo(472));
            Assert.That(again.Owns(Bread.Melon), Is.True);
            Assert.That(again.Fresh(Bread.Melon), Is.True);
            Assert.That(again.NextRound(), Is.True);
            Assert.That(again.Round, Is.EqualTo(3));
            Assert.That(again.MenuSize, Is.EqualTo(4));
            Assert.That(again.BonusPercent, Is.EqualTo(OvenDay.MenuBonusPercent));
            Assert.That(again.Fresh(Bread.Melon), Is.False);
        }
    }
}
