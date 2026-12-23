using System.Collections.Generic;
using NUnit.Framework;
using static CheeseCat.Tests.BakeryBusinessCoreTests;
using static CheeseCat.Tests.IngredientStockCoreTests;

namespace CheeseCat.Tests
{
    public sealed class ShopGuestsCoreTests
    {
        static BakeryBusiness Counter(int tier,int wait)
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Bread.Loaf,1)) && s.Open() && s.SetPrice(Bread.Loaf,tier));
            Assert.That(s.Add(Ingredient.Flour) && s.SetPortions(1) && s.Knead());
            s.Advance(1500);
            Assert.That(s.UseOven());
            s.Advance(6000+wait);
            Assert.That(s.UseOven() && s.Display());
            s.Advance(BakeryBusiness.Restock);
            return Resume(s.Snapshot());
        }

        [Test]
        public void HigherMarginsLoseBuyersAndCoolingDownAPriceRescuesThisOrder()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Chance(Bread.Loaf,-1)==100 && s.Chance(Bread.Loaf,0)<100,"Pricing sensitivity");
            Assert.That(s.Promote(Bread.Cheese));
            Assert.That(s.Chance(Bread.Cheese,0),Is.EqualTo(100));
            Assert.That(s.Buyers(Bread.Cheese,1)==4 && s.Chance(Bread.Cheese,1)==57);
            Assert.That(s.Margin(Bread.Cheese,-1)==46 && s.Margin(Bread.Cheese,1)==94);
            var dear=Counter(1,0);
            Assert.That(dear.Overpriced && dear.Customer==BuyerStep.Waiting && dear.Stock(Bread.Loaf)==1);
            Assert.That(dear.Sales==0 && dear.SetPrice(Bread.Loaf,0) && dear.Offer(Bread.Loaf));
            Assert.That(dear.Sales==55 && dear.Opinions==1 && dear.Satisfaction==92,$"Matched at {dear.Sales}, rating {dear.Satisfaction}");
            var cheap=Counter(-1,0);
            Assert.That(cheap.Sales==44 && cheap.Satisfaction>dear.Satisfaction);
            var missed=Counter(1,0);
            Assert.That(missed.LetGo() && missed.PriceLosses==1 && missed.Opinions==1);
            missed.Advance(150000);
            // The neighbour behind the first buyer can still afford that same loaf.
            Assert.That(missed.Sales,Is.EqualTo(66));
            Assert.That(missed.Satisfaction,Is.EqualTo(50));
            Assert.That(missed.ReputationChange==-1 && Resume(missed.Snapshot()).Reputation==49);
        }

        [TestCase(-1,44,8,3,57,95,54)]
        [TestCase( 0,55,6,3,90,87,54)]
        [TestCase( 1,66,3,1,-9,40,47)]
        public void SameThreeLoavesPriceThroughToTheNextMorning(int tier,int tag,int willing,
            int sold,int profit,int satisfaction,int reputation)
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Bread.Loaf,3)) && s.SetPrice(Bread.Loaf,tier) && s.Promote(Bread.Loaf));
            Assert.That(s.Price(Bread.Loaf)==tag && s.Margin(Bread.Loaf,tier)==tag-25);
            Assert.That(s.Demand(Bread.Loaf)==8 && s.Buyers(Bread.Loaf,tier)==willing);
            Assert.That(s.Open() && s.SetPlan(Bread.Loaf) && s.SetPortions(3));
            Assert.That(s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(6000+BakeryBusiness.GoldenMs+1);
            Assert.That(s.UseOven() && s.Display());
            s=Resume(s.Snapshot());
            // Leave the price unchanged. Don't send anyone away by hand.
            s.Advance(s.TimeLeft);
            Assert.That(s.UnitsSold==sold && s.Sales==sold*tag && s.Materials==75);
            Assert.That(s.PriceLosses==3-sold && s.TodaySnacks==3-sold);
            Assert.That(s.Profit==profit && s.Satisfaction==satisfaction);
            s=Resume(s.Snapshot());
            Assert.That(s.Tomorrow() && s.Snacks==3-sold && s.Reputation==reputation);
            Assert.That(s.Price(Bread.Loaf)==tag && s.Cash==500+profit);
        }

        [Test]
        public void BakingIsSafeButAnUnaffordableLoafCannotBlockTheWholeLine()
        {
            var s=Counter(1,17000);
            Assert.That(s.Impatient && s.Negotiating && s.NegotiationLeft==10000);
            s.Advance(9999);
            var one=Resume(s.Snapshot());
            Assert.That(one.NegotiationLeft==1 && one.PriceLosses==0);
            Assert.That(s.SetPrice(Bread.Loaf,0) && s.Offer(Bread.Loaf));
            Assert.That(s.Sales==55 && s.PriceLosses==0 && !s.Negotiating);
            one.Advance(1);
            Assert.That(one.Customer==BuyerStep.Leaving && one.PriceLosses==1 && one.Missed==1);
            Assert.That(one.Stock(Bread.Loaf)==1 && one.Opinions==1 && one.Satisfaction==20);
            one.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            var combined=Counter(1,17000);
            combined.Advance(10000+BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(one.Sales==66 && one.Sales==combined.Sales && one.Completed==combined.Completed);
            Assert.That(Resume(one.Snapshot()).Satisfaction==combined.Satisfaction);
        }

        [Test]
        public void PatienceChangesRatingsEvenWhenCashIsEqual()
        {
            var quick=Counter(0,0);
            var slow=Counter(0,20000);
            Assert.That(quick.Sales==slow.Sales && quick.Satisfaction>slow.Satisfaction && slow.Satisfaction<65);
            slow.Advance(150000);
            quick.Advance(150000);
            Assert.That(quick.BestSeller==Bread.Loaf && quick.ReputationChange==4 && quick.Reputation==54);
            Assert.That(!quick.Advance(1) && quick.Tomorrow() && quick.Reputation==54 && quick.Opinions==0);
            Assert.That(slow.Reputation<50);
        }

        [Test]
        public void FiveKindsHaveDifferentBudgetsPatienceAndScheduledPreferences()
        {
            var s=new BakeryBusiness();
            var kinds=new HashSet<CustomerKind>();
            var bands=new HashSet<int>();
            var patience=new HashSet<int>();
            for(int i=0;i<s.Guests;i++)
            {
                var p=s.Profile(i);
                kinds.Add(p.kind);
                bands.Add(s.Profile(i).budgetPercent);
                patience.Add(p.patienceMs);
                Assert.That(s.Known(p.favourite));
                if (i>0) Assert.That(p.kind!=s.Profile(i-1).kind);
            }
            Assert.That(kinds.Count==5 && bands.Count==5 && patience.Count==5);
            Assert.That(s.Buy(Packs(Bread.Loaf,1)) && s.Open());
            s.Advance(3000);
            for(int i=0;i<3;i++)
            {
                Assert.That(s.LetGo());
                s.Advance(i<2 ? 5120 : 2120);
            }
            Assert.That(s.Customer==BuyerStep.None && s.UntilNextGuest==2640);
            s.Advance(2639);
            Assert.That(s.Customer==BuyerStep.None);
            s.Advance(1);
            Assert.That(s.Customer==BuyerStep.Entering && s.Wanted==Bread.Croissant);
        }

        [Test]
        public void GroupOrdersAndACommunityFairChangeTheShoppingListAndBudget()
        {
            var lunch=Resume(new ShopBook {day=2});
            Assert.That(lunch.Event==LocalEvent.Picnic && lunch.Trend!=lunch.WeatherBread);
            Assert.That(lunch.Request(6)==lunch.Trend && lunch.Budget(6)==BakeryBusiness.Quote(lunch.Trend,1));
            var fair=Resume(new ShopBook {day=4});
            Assert.That(fair.Promote(Bread.Croissant) && fair.Request(10)==Bread.Croissant);
            var school=Resume(new ShopBook {day=5});
            Assert.That(school.Request(9)==Bread.Croissant && school.Budget(9)==72);
            var famous=Resume(new ShopBook {ledger=new OwnerLedger {reputation=80}});
            Assert.That(famous.Referred==2 && famous.Guests==17 && famous.Request(16)==famous.Profile(16).favourite);
        }

        [Test]
        public void FarmCreditPaysOnlyForNewMilkOnceAndDoesNotInflateSales()
        {
            var old=new ShopBook {day=3,version=3,openingPantry=40};
            old.packs[(int)Bread.Croissant]=1;
            var s=Resume(old);
            Assert.That(s.FarmCredit==0 && s.BuySupply(IngredientStock.Milk,11));
            Assert.That(s.FarmCredit==30 && s.Refunded==0 && s.Cash==401);
            Assert.That(s.Open());
            s.Advance(150000);
            Assert.That(Resume(s.Snapshot()).Cash==431 && s.Profit==30 && s.Sales==0);
            Assert.That(!s.Advance(1) && s.Tomorrow() && s.Cash==431 && s.FarmCredit==0);
        }
    }
}
