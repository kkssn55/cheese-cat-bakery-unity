using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class BakeryBusinessCoreTests
    {
        static BakeryBusiness Reload(BakeryBusiness store)
        {
            var copy = store.Snapshot();
            Assert.That(BakeryBusiness.TryRestore(copy, out var clean), Is.True);
            Assert.That(clean.Cash, Is.EqualTo(store.Opening + store.Profit - store.Purchases));
            Assert.That(clean.Served, Is.EqualTo(store.UnitsSold));
            return clean;
        }

        static void Fill(BakeryBusiness store, Bread id)
        {
            Mix m = Recipe.Get(id).Ingredients;
            for (int i = 0; i < m.flour; i++) Assert.That(store.Add(Ingredient.Flour));
            for (int i = 0; i < m.milk; i++) Assert.That(store.Add(Ingredient.Milk));
            for (int i = 0; i < m.egg; i++) Assert.That(store.Add(Ingredient.Egg));
            Assert.That(store.MixResult.Id, Is.EqualTo(id));
        }

        static void Stock(BakeryBusiness store, Bread id, int n)
        {
            Fill(store,id);
            Assert.That(store.SetPortions(n) && store.Knead(), $"Cannot make {n} of {id} ({store.Problem})");
            store.Advance(BakeryBusiness.KneadTime);
            Assert.That(store.UseOven());
            store.Advance(store.BatchTime);
            Assert.That(store.UseOven() && store.Display());
        }

        [TestCase(Bread.Cheese,5,6)]
        [TestCase(Bread.Croissant,7,9)]
        [TestCase(Bread.Pudding,7,6)]
        [TestCase(Bread.Cookie,8,9)]
        public void DifferentMixesAndOneChargeSurviveReloadsAtEveryStage(Bread id,int cost,int time)
        {
            var shop = new BakeryBusiness();
            Assert.That(shop.Open(), Is.False);
            Assert.That(shop.Known(id), Is.EqualTo(!Recipe.Get(id).Hidden));
            Fill(shop,id);
            shop = Reload(shop);
            Assert.That(shop.Bill, Is.EqualTo(3 * cost));
            Assert.That(shop.Knead());
            shop = Reload(shop);
            Assert.That(shop.Known(id));
            Assert.That(shop.Knead() || shop.UseOven() || shop.Display(), Is.False);
            Assert.That(shop.Materials, Is.EqualTo(3 * cost));
            shop.Advance(BakeryBusiness.KneadTime-1);
            Assert.That(shop.UseOven(),Is.False);
            shop.Advance(1);
            shop = Reload(shop);
            Assert.That(shop.UseOven());
            shop.Advance(time*1000 - 1);
            Assert.That(shop.Remaining, Is.EqualTo(1));
            Assert.That(shop.UseOven(), Is.False);
            shop = Reload(shop);
            shop.Advance(1);
            Assert.That(shop.Step, Is.EqualTo(BakeStep.Ready));
            shop.Advance(900000);
            Assert.That(shop.UseOven());
            shop = Reload(shop);
            Assert.That(shop.Display());
            Assert.That(shop.Display(), Is.False);
            Assert.That(shop.Stock(id), Is.EqualTo(3));
            Assert.That(Reload(shop).Materials, Is.EqualTo(cost*3));
        }

        [Test]
        public void MatchingABudgetPicksTheHighestPriceItCovers()
        {
            // The counter's "match the budget" button (PR #27 review): a budget at the high price
            // must be charged the high price, not the middle one.
            foreach (var r in Recipe.All)
            {
                for (int tier = -1; tier <= 1; tier++)
                    Assert.That(BakeryBusiness.BudgetTier(r.Id, BakeryBusiness.Quote(r.Id, tier)), Is.EqualTo(tier), r.Name);
                Assert.That(BakeryBusiness.BudgetTier(r.Id, BakeryBusiness.Quote(r.Id, 1) - 1), Is.EqualTo(0), r.Name);
                Assert.That(BakeryBusiness.BudgetTier(r.Id, BakeryBusiness.Quote(r.Id, 0) - 1), Is.EqualTo(-1), r.Name);
                Assert.That(BakeryBusiness.BudgetTier(r.Id, 0), Is.EqualTo(-1), r.Name);
                Assert.That(BakeryBusiness.BudgetTier(r.Id, int.MaxValue), Is.EqualTo(1), r.Name);
            }
        }

        [Test]
        public void InvalidAndUnlearnedMixNeverSpendOrLoseIngredients()
        {
            var s = new BakeryBusiness();
            Assert.That(s.Add(Ingredient.Egg));
            Assert.That(s.Problem, Is.EqualTo(BakeProblem.NoRecipe));
            Assert.That(!s.Knead() && s.InBowl==1 && s.ReturnIngredients());
            Fill(s,Bread.Cake);
            Assert.That(s.Problem, Is.EqualTo(BakeProblem.Locked));
            Assert.That(!s.Knead() && !s.Learn(Bread.Cake) && s.InBowl==10);
            Assert.That(s.Materials+s.Purchases, Is.Zero);
            Assert.That(!s.SetPortions(0) && !s.SetPortions(4));
            Assert.That(!s.Add(Ingredient.Flour));
        }

        [Test]
        public void PlanTodaySellChangePriceThenBuyEquipmentTomorrow()
        {
            var s = new BakeryBusiness();
            Assert.That(s.Demand(Bread.Cheese), Is.EqualTo(3));
            Assert.That(s.Demand(Bread.Croissant), Is.EqualTo(2));
            Stock(s,Bread.Cheese,3);
            Assert.That(s.Pinned.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(s.Portions,Is.EqualTo(2));
            Stock(s,Bread.Croissant,2);
            Assert.That(s.Materials,Is.EqualTo(29));
            Assert.That(s.Open() && !s.Open() && !s.Close());
            Assert.That(!s.Promote(Bread.Croissant));
            s.Advance(BakeryBusiness.Visit-1);
            Assert.That(s.Completed, Is.Zero);
            s.Advance(1);
            Assert.That(s.Completed, Is.EqualTo(1));
            Assert.That(s.Stock(Bread.Cheese), Is.EqualTo(2));
            s=Reload(s);
            Assert.That(!s.Offer(Bread.Cheese) && !s.LetGo());
            s.Advance(60000);
            Assert.That(s.Completed,Is.EqualTo(3));
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
            Assert.That(s.Limit, Is.EqualTo(14));
            Assert.That(s.Wanted,Is.EqualTo(Bread.Croissant));
            Assert.That(!s.Offer(s.Wanted) && s.SetPrice(s.Wanted,-1));
            s=Reload(s);
            s.Advance(1);
            Assert.That(s.LastPrice, Is.EqualTo(14));
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Leaving));
            s.Advance(2*BakeryBusiness.Exit + BakeryBusiness.Visit - 2);
            Assert.That(s.CanClose,Is.False);
            s.Advance(1);
            Assert.That(s.CanClose && !s.Add(Ingredient.Milk));
            Assert.That(s.Sales, Is.EqualTo(62));
            Assert.That(s.Profit, Is.EqualTo(33));
            Assert.That(s.Revenue(Bread.Croissant),Is.EqualTo(18+14));
            Assert.That(s.Spent(Bread.Croissant),Is.EqualTo(14));
            var tampered=s.Snapshot();
            tampered.takings[(int)Bread.Croissant]=28;
            Assert.That(!BakeryBusiness.TryRestore(tampered,out _));
            Assert.That(Reload(s).Revenue(Bread.Croissant),Is.EqualTo(32));
            Assert.That(s.OnDisplay, Is.Zero);
            Assert.That(s.Close() && !s.Close());
            s=Reload(s);
            Assert.That(s.Tomorrow() && !s.Tomorrow());
            Assert.That(s.Opening,Is.EqualTo(Onboarding.OpeningGift+33));
            Assert.That(s.Regulars, Is.EqualTo(1));
            Assert.That(s.Cost(Recipe.Get(Bread.Cheese)),Is.EqualTo(4));
            Assert.That(s.Improve(FitOut.Showcase) && !s.Improve(FitOut.Showcase));
            Assert.That(Reload(s).Capacity,Is.EqualTo(10));
            Assert.That(s.Purchases, Is.EqualTo(45));
            Assert.That(s.Price(Bread.Croissant), Is.EqualTo(14));
        }

        [Test]
        public void AlternativesWalkawaysAndUnsoldStockAreAccountedOnce()
        {
            var s = new BakeryBusiness();
            Stock(s,Bread.Cheese,3);
            Assert.That(s.Promote(Bread.Croissant) && s.Request(0)==Bread.Croissant);
            Assert.That(s.Open());
            s.Advance(BakeryBusiness.Visit);
            Assert.That(!s.Offer(Bread.Croissant) && s.Offer(Bread.Cheese));
            Assert.That(!s.Offer(Bread.Cheese) && !s.LetGo() && s.Substituted==1);
            Assert.That(s.SetPrice(Bread.Cheese,1));
            while (!s.CanClose)
            {
                s.Advance(10000);
                if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo() && !s.LetGo());
            }
            Assert.That(s.PriceLosses,Is.EqualTo(1));
            Assert.That(s.Missed,Is.EqualTo(4));
            Assert.That(s.OnDisplay,Is.EqualTo(2));
            Assert.That(s.Profit,Is.EqualTo(-5));
            int atClose=s.Cash;
            Assert.That(s.Close() && s.Tomorrow());
            Assert.That(s.Cash, Is.EqualTo(atClose));
            Assert.That(s.OnDisplay+s.UnitsSold,Is.Zero);
            Assert.That(Reload(s).Profit,Is.Zero);
        }

        [Test]
        public void PlanNextBowlWhileBreadBakesWithoutSellingItOrChangingMyChosenQuantity()
        {
            var s = new BakeryBusiness();
            Fill(s,Bread.Cheese);
            Assert.That(s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            Assert.That(s.Pinned.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(s.Portions,Is.EqualTo(2));
            Assert.That(s.Reserved(Bread.Cheese),Is.EqualTo(3));
            Assert.That(s.OnDisplay,Is.Zero);
            Assert.That(!s.Open());
            Assert.That(s.SetPortions(1));
            Fill(s,Bread.Croissant);
            s=Reload(s);
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.OnDisplay,Is.EqualTo(3));
            Assert.That(s.Portions,Is.EqualTo(1));
            Assert.That(s.MixResult.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(s.Cash,Is.EqualTo(s.Opening - 15));
            Assert.That(s.Knead() && s.Count==1);
        }

        [Test]
        public void PartialTrayStillHasDemandAndFinalSaleDoesNotRecommendOverproduction()
        {
            var s = new BakeryBusiness();
            Stock(s,Bread.Cheese,1);
            Assert.That(s.NextBake().Id,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Portions,Is.EqualTo(2));
            Stock(s,Bread.Cheese,2);
            Fill(s,Bread.Croissant);
            Assert.That(s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            Assert.That(s.NextBake(),Is.Null);
            Assert.That(s.Demand(Bread.Croissant,true),Is.EqualTo(1));
            Assert.That(s.SetPrice(Bread.Croissant,-1));
            Assert.That(s.Demand(Bread.Croissant,true),Is.EqualTo(2));
        }

        [Test]
        public void NeverOverstockAndReserveSpaceForTrayWhileMixingAhead()
        {
            var s = new BakeryBusiness();
            Stock(s,Bread.Cheese,3);
            Fill(s,Bread.Cheese);
            s.SetPortions(3);
            Assert.That(s.Knead());
            s.Advance(2000);
            Assert.That(s.UseOven());
            Fill(s,Bread.Croissant);
            Assert.That(!s.Knead() && s.SetPortions(1));
            s.Advance(6001);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.MixResult.Id, Is.EqualTo(Bread.Croissant));
            Assert.That(s.Problem,Is.EqualTo(BakeProblem.Full));
            Assert.That(!s.Knead() && s.Open());
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Knead());
            Assert.That(Reload(s).Count, Is.EqualTo(1));
        }

        [Test]
        public void ASignChangesDemandAndAPriceTagTradesMarginForRepeatCustomers()
        {
            BakeryBusiness Trade(Bread sign, int level)
            {
                var s = new BakeryBusiness();
                Assert.That(s.Promote(sign));
                Assert.That(s.SetPrice(Bread.Cheese,level)&&s.SetPrice(Bread.Croissant,level));
                Assert.That(s.Demand(Bread.Cheese),Is.EqualTo(sign==Bread.Cheese ? 3 : 1));
                for (var id=Bread.Cheese;id<=Bread.Croissant;id++)
                {
                    int count=s.Demand(id);
                    while (count>0)
                    {
                        int batch=Math.Min(count,s.BatchLimit);
                        Stock(s,id,batch);
                        count-=batch;
                    }
                }
                Assert.That(s.Open());
                for(int i=0;i<=s.Guests && !s.CanClose;i++)
                {
                    s.Advance(60000);
                    if (!s.CanClose) Assert.That(s.LetGo());
                }
                Assert.That(s.Close());
                return Reload(s);
            }
            var rolls=Trade(Bread.Cheese,-1);
            var pastry=Trade(Bread.Croissant,-1);
            Assert.That(rolls.Profit,Is.EqualTo(23));
            Assert.That(pastry.Profit,Is.EqualTo(31));
            Assert.That(pastry.NextRegulars, Is.EqualTo(1));
            var overpriced=Trade(Bread.Croissant,1);
            Assert.That(overpriced.Served, Is.EqualTo(2));
            Assert.That(overpriced.PriceLosses, Is.EqualTo(3));
            Assert.That(overpriced.NextRegulars,Is.Zero);
            Assert.That(overpriced.Profit,Is.EqualTo(11));
        }

        [Test]
        public void ACustomerCanOnlyTakeARealLoafOnceItIsSetDown()
        {
            var s=new BakeryBusiness();
            Stock(s,Bread.Cheese,1);
            Assert.That(s.Open());
            s.Advance(30000);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
            Assert.That(s.Wanted, Is.EqualTo(Bread.Croissant));
            Stock(s,Bread.Croissant,2);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Looking));
            s.Advance(BakeryBusiness.Restock-1);
            Assert.That(s.Sales, Is.EqualTo(10));
            Assert.That(!s.Offer(Bread.Croissant));
            s=Reload(s);
            s.Advance(1);
            Assert.That(s.Sales, Is.EqualTo(28));
            Assert.That(s.Stock(Bread.Croissant), Is.EqualTo(1));
            s=Reload(s);
            s.Advance(1);
            Assert.That(Reload(s).Completed, Is.EqualTo(2));
        }

        [Test]
        public void AnEmptyTillAfterInvestingPointsToAnAffordableFirstTray()
        {
            int price=BakeryBusiness.UpgradePrice(FitOut.Showcase);
            var record = new ShopBook { cash=price, opening=price };
            Assert.That(BakeryBusiness.TryRestore(record,out var s));
            Assert.That(s.SetPlan(Bread.Croissant)&&s.Improve(FitOut.Showcase));
            Assert.That(s.Sample && s.Pinned.Id==Bread.Cheese && s.Portions==1);
            Fill(s,s.Pinned.Id);
            Assert.That(s.Knead() && s.Materials==0);
        }

        [Test]
        public void ClosingCountsEverythingBakedEvenIfDonatedAndClearsOnlyTodaysEntries()
        {
            var s=new BakeryBusiness();
            Stock(s,Bread.Cheese,3);
            Stock(s,Bread.Croissant,3);
            Assert.That(s.SetPrice(Bread.Croissant,-1) && s.Open());
            s.Advance(60000);
            Assert.That(s.Close());
            s=Reload(s);
            Assert.That(s.Revenue(Bread.Croissant),Is.EqualTo(28));
            Assert.That(s.Spent(Bread.Croissant),Is.EqualTo(21));
            Assert.That(s.Stock(Bread.Croissant),Is.EqualTo(1));
            Assert.That(s.Profit,Is.EqualTo(22));
            Assert.That(s.Tomorrow());
            s=Reload(s);
            Assert.That(s.Revenue(Bread.Croissant)+s.Spent(Bread.Croissant),Is.Zero);
            Assert.That(s.Cash,Is.EqualTo(62));
        }

        [Test]
        public void EmptyTillHasOneRealWayBackWithoutTopUps()
        {
            var record = new ShopBook { cash=0, opening=0 };
            Assert.That(BakeryBusiness.TryRestore(record,out var s));
            Assert.That(s.Sample && !s.UsingSample);
            Fill(s,Bread.Cheese);
            Assert.That(s.Problem,Is.EqualTo(BakeProblem.Funds));
            Assert.That(!s.Knead() && s.SetPortions(1) && s.UsingSample);
            Assert.That(s.Knead());
            s=Reload(s);
            Assert.That(s.Cash+s.Materials, Is.Zero);
            s.Advance(2000);
            Assert.That(s.UseOven());
            s.Advance(6000);
            Assert.That(s.UseOven() && s.Display() && s.Open());
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Cash,Is.EqualTo(10));
            Assert.That(!Reload(s).Sample);
        }

        [Test]
        public void SeveralWeeksFollowForecastAndMaintainCashAndStock()
        {
            var s = new BakeryBusiness();
            for (int i=0; i<35; i++)
            {
                if (s.Cash > 120 && !s.Owns(FitOut.Mixer)) Assert.That(s.Improve(FitOut.Mixer));
                if (s.Cash > 180 && !s.Owns(FitOut.Oven)) Assert.That(s.Improve(FitOut.Oven));
                if (s.Cash > 360 && !s.Available(Bread.Melon)) Assert.That(s.Learn(Bread.Melon));
                if (s.Cash > 1300 && !s.Available(Bread.Baguette)) Assert.That(s.Learn(Bread.Baguette));
                Bread feature=s.Available(Bread.Melon) ? Bread.Melon : Bread.Cheese;
                Assert.That(s.Promote(feature));
                Stock(s,feature,1);
                Assert.That(s.Open());
                for (int step=0;!s.CanClose && step<40;step++)
                {
                    s.Advance(60000);
                    if(s.Customer==BuyerStep.Waiting)
                    {
                        var id=s.Wanted;
                        if (s.Stock(id)>0) Assert.That(s.SetPrice(id,-1));
                        else Stock(s,id,1);
                    }
                    s=Reload(s);
                }
                Assert.That(s.Completed,Is.EqualTo(s.Guests));
                Assert.That(s.Close() && s.Tomorrow());
                Assert.That(Reload(s).Day, Is.EqualTo(i+2));
            }
            Assert.That(s.Owns(FitOut.Oven) && s.Owns(FitOut.Mixer) && s.Available(Bread.Melon));
            Assert.That(s.Regulars, Is.EqualTo(4));
        }

        [Test]
        public void RejectMalformedSnapshotsAndNeverAliasAnArray()
        {
            var s = new BakeryBusiness();
            var record=s.Snapshot();
            record.stock[1]=10;
            Assert.That(s.OnDisplay,Is.Zero);
            foreach (var bad in new[] {record, new ShopBook { version=2 }, new ShopBook { sold=null },
                new ShopBook { price=new int[1] }, new ShopBook { day=-1 },new ShopBook { completed=6 },
                new ShopBook { pinned=(Bread)999 }, new ShopBook { lastSale=(Bread)(-1) },
                new ShopBook { batch=Bread.Croissant }, new ShopBook { visitTime=-1 },
                new ShopBook { materials=42 }, new ShopBook { step=BakeStep.Ready },
                new ShopBook { bowl=new Mix(5,0,0) }, new ShopBook { priceLosses=1 },
                new ShopBook { hours=ShopHours.Closed }})
            {
                Assert.That(!BakeryBusiness.TryRestore(bad,out _));
            }
        }
    }
}
