using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopBoardCoreTests
    {
        const int Cheese=1<<(int)Bread.Cheese, Roll=1<<(int)Bread.Croissant, Melon=1<<(int)Bread.Melon;
        static BakeryBusiness Open(int floor=0)
        {
            var fresh=new BakeryBusiness();
            fresh.StartService();
            var b=fresh.Snapshot();
            b.floor=floor;
            b.unlocked=Melon|1<<(int)Bread.Baguette;
            Assert.That(BakeryBusiness.TryRestore(b,out var shop));
            shop.StartService();
            var run=new ShopRun(shop);
            run.Automate(true);
            return shop;
        }

        static BakeryBusiness Read(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var restored));
            Assert.That(s.MenuSelection,Is.EqualTo(restored.MenuSelection));
            Assert.That(restored.Wanted,Is.EqualTo(s.Wanted));
            return restored;
        }

        [TestCase(0,3)]
        [TestCase(1,5)]
        [TestCase(2,7)]
        public void SlotsIncreaseWithTheFloorAndOnlyListKnownRecipes(int floor,int slots)
        {
            var s=Open(floor);
            Assert.That(s.MenuCapacity,Is.EqualTo(slots));
            Assert.That(!s.CanList(1) && !s.PostMenu(-1) && !s.PostMenu(1<<20));
            Assert.That(!s.PostMenu(1<<(int)Bread.Pudding));
            Assert.That(s.PostMenu(Cheese|Roll|Melon));
            Assert.That(s.PostMenu(Cheese|Roll|Melon|1<<(int)Bread.Baguette),Is.EqualTo(floor>0));
            var saved=Read(s).Snapshot();
            saved.dining.menu|=1<<(int)Bread.Cookie;
            Assert.That(BakeryBusiness.TryRestore(saved,out _),Is.False);
            saved.dining.menu=Roll;
            Assert.That(BakeryBusiness.TryRestore(saved,out _),Is.False,"Missing sign");
        }

        [Test]
        public void PostingChangesFutureOrdersWithoutForgettingTheExistingTicketOrGoal()
        {
            var s=Open();
            int old=s.Goal(Bread.Cheese);
            s.Advance(BakeryBusiness.Visit);
            var preview=s.EstimateBoard(Roll);
            Assert.That(s.Wanted,Is.EqualTo(Bread.Cheese));
            Assert.That(s.MenuSelection==0 && s.PostMenu(Roll));
            s=Read(s);
            Assert.That(s.Wanted,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Upcoming(1)==Bread.Croissant && s.Request(s.Guests-1)==Bread.Croissant);
            Assert.That(s.Demand(Bread.Cheese)==1 && s.Demand(Bread.Croissant)==s.Guests-1);
            Assert.That(s.Refill().Id,Is.EqualTo(Bread.Cheese));
            Assert.That(preview,Is.EqualTo(s.EstimateBoard(s.MenuSelection)));
            Assert.That(!s.Promote(Bread.Cheese) && s.SuggestSpecial==Bread.Croissant);
            Assert.That(s.Goal(Bread.Cheese)==old && s.PostMenu(0));
            Assert.That(Read(s).Request(2),Is.EqualTo(Bread.Cheese));
        }

        [Test]
        public void UnlistedGoalsPauseWithoutRemovingPaidStockOrStoppingManualWork()
        {
            var s=Open();
            Assert.That(s.Recommend(Bread.Cheese) && s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            int cash=s.Cash, count=s.Count;
            Assert.That(s.PostMenu(Roll));
            s=Read(s);
            Assert.That(s.Special==Bread.None && s.Stock(Bread.Cheese)==0 && s.Cash==cash && s.Count==count);
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display() && s.Stock(Bread.Cheese)==count);
            Assert.That(s.SetGoal(Bread.Croissant,0));
            Assert.That(s.Refill().Count,Is.Zero);
            Assert.That(s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            Read(s);
        }

        [Test]
        public void PermanentOutletRemainsSuppliedEvenWhenBreadIsNotOnMenu()
        {
            var b=Open(1).Snapshot();
            b.branches=b.staff=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.PostMenu(Melon) && s.SetAutoShip(0,true) && s.SetGoal(Bread.Loaf,1));
            Assert.That(!s.Listed(Bread.Loaf) && s.Refill().Id==Bread.Loaf);
            Assert.That(Read(s).Refill().Count,Is.EqualTo(1));
        }

        [Test]
        public void ProjectedSpaceCountsAPaidBatchOnceAndKeepsOldTickets()
        {
            var s=Open();
            Assert.That(s.TargetSpace(Roll|Melon,Melon),Is.EqualTo(s.Capacity-3));
            Assert.That(s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            int count=s.Count;
            Assert.That(s.TargetSpace(Roll|Melon,Melon),Is.EqualTo(s.Capacity-3-count));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.TargetSpace(Roll|Melon,Melon),Is.EqualTo(s.Capacity-3-System.Math.Max(count,3)));
            int old=s.Cash;
            Assert.That(s.PostMenu(Roll|Melon,Melon));
            s=Read(s);
            Assert.That(s.Wanted==Bread.Cheese && s.Count==count && s.Cash==old);
            Assert.That(s.Goal(Bread.Cheese)==3 && s.Goal(Bread.Croissant)==2 && s.Goal(Bread.Melon)==1);
        }

        [Test]
        public void OptInLeavesOtherRecipesManualAndNeverManufacturesStock()
        {
            var s=Open();
            int baguette=1<<(int)Bread.Baguette, mask=Melon|baguette;
            int old=s.Cash;
            Assert.That(s.ManualItems(0),Is.Zero);
            Assert.That(s.ManualItems(mask|Roll),Is.EqualTo(mask));
            Assert.That(s.PostMenu(mask) && s.Refill().Count==0);
            Assert.That(s.PostMenu(mask,Melon));
            s=Read(s);
            Assert.That(s.ManualItems(mask)==baguette && s.Goal(Bread.Baguette)==0);
            Assert.That(s.Cash==old && s.Reserved(Bread.Melon)==0);
            Assert.That(s.Refill().Id==Bread.Melon && s.Refill().Count==1);
            Assert.That(!s.PostMenu(mask,Melon),"Replaying a stale edit");
            Assert.That(s.PostMenu(0) && Read(s).Goal(Bread.Melon)==1);
        }

        [TestCase(-1)]
        [TestCase(1)]
        [TestCase(Melon|Cheese)]
        [TestCase(Melon|Roll)]
        [TestCase(1<<(int)Bread.Baguette)]
        [TestCase(1<<(int)Bread.Cookie)]
        [TestCase(1<<28)]
        public void BadTargetDoesNotPartlyPostOrClearTheSign(int choices)
        {
            var s=Open();
            Assert.That(s.Recommend(Bread.Cheese));
            Assert.That(!s.PostMenu(Roll|Melon,choices));
            s=Read(s);
            Assert.That(s.MenuSelection==0 && s.Special==Bread.Cheese);
            Assert.That(s.Goal(Bread.Melon)==0 && s.Goal(Bread.Croissant)==2);
        }

        [Test]
        public void ManualPostCannotBeTurnedOnByAStalePrompt()
        {
            var s=Open();
            var run=new ShopRun(s);
            run.Automate(false);
            Assert.That(s.ManualItems(Melon),Is.Zero);
            Assert.That(!s.PostMenu(Melon,Melon) && s.PostMenu(Melon));
            Assert.That(!Read(s).Automatic && s.Goal(Bread.Melon)==0);
            run.Automate(true);
            Assert.That(s.ManualItems(Melon),Is.EqualTo(Melon));
            Assert.That(s.SetGoal(Bread.Melon,4) && !s.PostMenu(Melon,Melon));
            Assert.That(Read(s).Goal(Bread.Melon),Is.EqualTo(4));
        }

        [Test]
        public void MoreGoalsThanShelvesWarnButDoNotReserveOrIncreaseCapacity()
        {
            var s=Open();
            Assert.That(s.SetGoal(Bread.Cheese,s.Capacity));
            Assert.That(s.TargetSpace(Cheese|Roll|Melon,Melon),Is.EqualTo(-3));
            Assert.That(s.PostMenu(Cheese|Roll|Melon,Melon));
            s=Read(s);
            Assert.That(s.Space==s.Capacity && s.Refill().Count<=s.Space);
            var book=s.Snapshot();
            book.floor=book.staff=book.branches=1;
            Assert.That(BakeryBusiness.TryRestore(book,out s));
            Assert.That(s.SetAutoShip(0,true) && s.SetGoal(Bread.Loaf,2));
            Assert.That(s.TargetSpace(Melon,0),Is.EqualTo(s.Capacity-3));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LastGuestPreviewsTomorrowWithoutClosingOrPayingForAnything(bool moreTables)
        {
            var s=Open();
            Assert.That(!s.PreviewTomorrow && s.Recommend(Bread.Cheese));
            if (moreTables) Assert.That(s.Improve(FitOut.Tables));
            Assert.That(s.SetTag(Bread.Cheese,130));
            for (int i=0;i<180 && s.Completed<s.Guests;i++) s.Advance(1000);
            s=Read(s);
            Assert.That(s.Day==1 && s.Customer==BuyerStep.Leaving && s.PreviewTomorrow);
            var before=s.Snapshot();
            var board=s.EstimateBoard(Cheese);
            var tag=s.Estimate(Bread.Cheese,130);
            var supply=s.SupplyAtCounter(Bread.Cheese);
            var combo=s.EstimateBoard(Cheese,true);
            Assert.That(board.Requests,Is.EqualTo(7+s.NextRegulars+(moreTables ? 2 : 0)));
            var cheese=ShopMenu.Get(Bread.Cheese);
            Assert.That(s.Cost(cheese),Is.EqualTo(5));
            Assert.That(s.ForecastCost(cheese),Is.EqualTo(4));
            Assert.That(tag.Requests,Is.Positive);
            Assert.That(board.Buyers,Is.LessThan(board.Requests));
            Assert.That(s.Day==1 && s.VisitTime==before.visitTime && s.Cash==before.cash &&
                s.Special==Bread.Cheese && s.TableGuests==0 && s.MenuSelection==0 && s.Sales==before.sales);
            Assert.That(s.Snapshot().stock,Is.EqualTo(before.stock));
            Assert.That(s.Snapshot().made,Is.EqualTo(before.made));
            Assert.That(s.Snapshot().sold,Is.EqualTo(before.sold));
            Assert.That(s.Snapshot().change,Is.EqualTo(before.change));
            Assert.That(s.EstimateBoard(Cheese),Is.EqualTo(board));
            Assert.That(s.Advance(-s.VisitTime));
            Assert.That(!s.PreviewTomorrow && s.Day==2 && s.Special==Bread.None);
            Assert.That(s.Cost(cheese),Is.EqualTo(s.ForecastCost(cheese)));
            Assert.That(s.ForecastMilkCost,Is.EqualTo(s.MilkCost));
            Assert.That(s.Estimate(Bread.Cheese,130),Is.EqualTo(tag));
            Assert.That(s.SupplyAtCounter(Bread.Cheese),Is.EqualTo(supply));
            Assert.That(s.EstimateBoard(Cheese),Is.EqualTo(board));
            Assert.That(s.EstimateBoard(Cheese,true),Is.EqualTo(combo));
            Assert.That(s.PostMenu(Cheese));
            Assert.That(s.Estimate(Bread.Cheese,130),Is.EqualTo(board));
            Assert.That(Read(s).Guests,Is.EqualTo(board.Requests));
        }

        [TestCase(2,2)]
        [TestCase(3,3)]
        [TestCase(10000000,3)]
        public void SetForecastUsesTheMilkCostInEffectWhenTheNextGuestEnters(int day,int expected)
        {
            var book=Open().Snapshot();
            book.day=day;
            book.dining.moreTables=true;
            Assert.That(BakeryBusiness.TryRestore(book,out var s));
            for (int i=0;i<36*s.Guests && s.Completed<s.Guests;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow);
            var next=s.EstimateBoard(Cheese,true);
            Assert.That(next.Cups,Is.Positive);
            Assert.That(s.ForecastMilkCost,Is.EqualTo(expected));
            s.Advance(-s.VisitTime);
            Assert.That(s.Day,Is.EqualTo(System.Math.Min(day+1,10000000)));
            Assert.That(s.MilkCost,Is.EqualTo(expected));
            Assert.That(s.EstimateBoard(Cheese,true),Is.EqualTo(next));
        }

        [Test]
        public void SingleBreadEstimateAgreesWithEveryRemainingRequestAtEveryPrice()
        {
            var s=Open();
            foreach (var id in new[]{ Bread.Cheese,Bread.Croissant,Bread.Melon })
            for (int percent=70;percent<=160;percent+=10)
            {
                Assert.That(s.SetTag(id,percent));
                var from=s.EstimateBoard(1<<(int)id);
                Assert.That(s.PostMenu(1<<(int)id));
                Assert.That(s.Estimate(id,percent),Is.EqualTo(from));
                Assert.That(from.Buyers,Is.EqualTo(s.Demand(id,true)));
                Assert.That(s.PostMenu(0));
            }
        }
    }
}
