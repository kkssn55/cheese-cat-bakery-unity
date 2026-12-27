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
