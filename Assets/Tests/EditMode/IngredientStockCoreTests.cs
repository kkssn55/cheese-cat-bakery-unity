using System;
using NUnit.Framework;
using static CheeseCat.IngredientStock;

namespace CheeseCat.Tests
{
    public class IngredientStockCoreTests
    {
        internal static BakeryBusiness Resume(ShopBook b)
        {
            Assert.That(BakeryBusiness.TryRestore(b,out var s),$"Unbalanced day {b.day} {b.hours}");
            Assert.That(s.PantryValue+s.Materials+s.WasteCost,Is.EqualTo(b.openingPantry+s.Ordered));
            return s;
        }
        // Time passes while the clocks of the line are held back, so that nobody there gets tired. For
        // every rule but the one about the line itself, which has its own tests (ShopQueueCoreTests).
        internal static BakeryBusiness Rested(BakeryBusiness s)
        {
            var b=s.Snapshot();
            b.ledger.line=b.ledger.lineNext=b.ledger.stood=0;
            return Resume(b);
        }
        internal static BakeryBusiness Patiently(BakeryBusiness s,int time)
        {
            while (time>0 && s.Hours==ShopHours.Open)
            {
                int step=Math.Min(time,4000);
                s.Advance(step);
                time-=step;
                s=Rested(s);
            }
            return s;
        }

        [TestCase(2)]
        [TestCase(3)]
        public void AlreadyPaidKitsAreOpenedIntoFreshBinsWithoutChangingCash(int version)
        {
            var b=new ShopBook {version=version,ledger=null,openingPantry=130,cash=77,opening=77};
            b.packs[(int)Bread.Cheese]=1;
            b.packs[(int)Bread.Croissant]=2;
            var s=Resume(b);
            Assert.That(s.Cash==77 && s.TotalPacks==3 && s.Inventory(Flour)==5 && s.Inventory(Milk)==3);
            Assert.That(s.Inventory(Special(Bread.Cheese))==1 && s.Inventory(Special(Bread.Croissant))==2);
            Assert.That(s.ExpiresIn(Milk)==2 && s.ExpiresIn(Flour)==5 && s.Snapshot().version==ShopBook.Version);
            Assert.That(Resume(s.Snapshot()).PantryValue==130 && b.version==version && b.ledger==null);
        }

        [Test]
        public void DecomposingEveryKitPreservesItsUnitCostAndAllIngredientsHaveValue()
        {
            foreach (var r in BakeryMenu.All)
            {
                int cost=0;
                for(int i=0;i<Count;i++)
                {
                    Assert.That(Unit(i)>0 && Life(i)>=2 && Life(i)<=Shelf);
                    cost+=Need(r.Id,i)*Unit(i);
                }
                Assert.That(cost,Is.EqualTo(BakeryMenu.Cost(r.Id)),r.Name);
            }
        }

        [Test]
        public void RefillChargesOnlyMissingIngredientsAndDeductsAtDoughTime()
        {
            var s=new BakeryBusiness();
            Assert.That(!s.BuySupply(-1,1) && !s.BuySupply(Count,1) && !s.BuySupply(0,int.MaxValue));
            Assert.That(!s.BuySupply(Special(Bread.Cake),1) && !s.BuySupply(0,0));
            Assert.That(s.BuySupply(Milk,1) && s.BuySupply(Flour,1) && !s.CanOpen);
            Assert.That(s.TopUpCost(Bread.Cheese,1)==33 && s.Refill(Bread.Cheese,1));
            Assert.That(!s.Refill(Bread.Cheese,1) && s.Cash==450 && s.Materials==0 && s.Ordered==50);
            Assert.That(s.Open() && s.SetPortions(1) && s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour));
            Assert.That(s.Knead() && s.WasteCost==0 && s.TotalPacks==0 && s.PantryValue==0 && s.Materials==50);
            Assert.That(Resume(s.Snapshot()).Cash==450 && !s.Knead());
        }

        [Test]
        public void SeparatePurchasesSuggestTheOneReadyRollWithoutBuyingAWholeKit()
        {
            var s=new BakeryBusiness();
            Assert.That(s.BuySupply(Special(Bread.Croissant),1) && s.BuySupply(Milk,1) && !s.CanOpen);
            s=Resume(s.Snapshot());
            Assert.That(s.BuySupply(Flour,2) && s.Cash==460 && s.Open());
            Assert.That(s.Pinned.Id==Bread.Croissant && s.Portions==1 && s.PantryValue==40);
            Assert.That(new ShopRun(s).PrepareBatch());
        }

        [Test]
        public void SameMilkCannotFillBothOvensEvenIfEachRecipeIsAvailableAlone()
        {
            var s=Resume(new ShopBook {equipment=4});
            Assert.That(s.Refill(Bread.Cheese,1) && s.Refill(Bread.Croissant,1));
            Assert.That(s.Packs(Bread.Cheese)==1 && s.Packs(Bread.Croissant)==1 && s.TotalPacks==1);
            Assert.That(!s.OpenWithTrays(Bread.Croissant,1,Bread.Cheese,1) && s.Elapsed==0 && !s.CanPlanTrays);
            Assert.That(s.BuySupply(Flour,1) && s.BuySupply(Milk,1) && s.CanPlanTrays);
            Assert.That(s.OpenWithTrays(Bread.Croissant,1,Bread.Cheese,1));
            Assert.That(Resume(s.Snapshot()).Materials==90 && s.TotalPacks==0 && s.PantryValue==0);
        }

        [Test]
        public void UseOldestFirstAndPostOnlyUnsoldRawIngredientsOnceAtTheBoundary()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Refill(Bread.Croissant,2) && s.Open());
            s.Advance(150000);
            Assert.That(s.WasteCost==0 && s.Tomorrow() && s.UseToday(Milk)==2);
            Assert.That(s.BuySupply(Milk,1) && s.Open() && s.SetPortions(1));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            Assert.That(s.UseToday(Milk)==1 && s.Inventory(Milk)==2);
            s.Advance(149999);
            Assert.That(s.DisposalRisk==9 && s.WasteCount==0);
            s=Resume(s.Snapshot());
            s.Advance(1);
            Assert.That(s.WasteCount==1 && s.WasteCost==9 && s.Discarded(Milk)==1);
            Assert.That(s.Packs(Bread.Croissant)==1 && s.Materials==40 && s.Profit==-49);
            Assert.That(s.Cash==411 && s.TodaySnacks==1 && !s.Advance(1));
            Assert.That(Resume(s.Snapshot()).WasteCost==9 && s.Tomorrow());
            Assert.That(s.Opening==411 && s.WasteCost==0 && s.PantryValue==40);
        }

        [Test]
        public void BadAgeOrDuplicateKitCannotMintValueAndSnapshotsDoNotAlias()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Refill(Bread.Loaf,3));
            var b=s.Snapshot();
            b.ledger.bins[Flour*Shelf+4]++;
            Assert.That(s.Inventory(Flour)==3 && !BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.ledger.bins[Milk*Shelf+3]=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.ledger.bins=null;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.ledger=null;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.packs[(int)Bread.Loaf]++;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
