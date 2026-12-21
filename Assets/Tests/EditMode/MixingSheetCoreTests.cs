using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class MixingSheetCoreTests
    {
        static ShopRun Open(Bread id=Bread.Loaf, int count=3)
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(BakeryBusinessCoreTests.Packs(id,count)) && s.SetPlan(id) && s.Open());
            Assert.That(s.Mark(id) && s.SetPortions(count));
            return new ShopRun(s);
        }

        [Test]
        public void OnlyExtraScoopsInterruptAndACancelKeepsTheOriginalRoute()
        {
            var run=Open();
            var s=run.Store;
            Assert.That(MixingSheet.WouldExceed(run,WorkPlace.Flour),Is.False);
            Assert.That(MixingSheet.WouldExceed(run,WorkPlace.Egg));
            Assert.That(run.Queue(WorkPlace.Flour));
            Assert.That(MixingSheet.WouldExceed(run,WorkPlace.Flour));
            var wrong=new MixingSheet(run,WorkPlace.Milk);
            Assert.That(wrong.Excess);
            Assert.That(wrong.Alternative.Id,Is.EqualTo(Bread.Cheese));
            Assert.That(wrong.Recipe.Id,Is.EqualTo(Bread.Loaf));
            Assert.That(wrong.Apply(),Is.False);
            wrong.Fit();
            Assert.That(wrong.Exact);
            Assert.That(wrong.Adjust(Ingredient.Milk,-1),Is.False);
            Assert.That(run.Pending,Is.EqualTo(1));
            Assert.That(run.Plan.Matches(new Mix(1,0,0)));
            Assert.That(s.Pinned.Id,Is.EqualTo(Bread.Loaf));
            Assert.That(s.Cash,Is.EqualTo(425));
            Assert.That(s.InBowl+s.Materials,Is.Zero);
        }

        [Test]
        public void RepairActualAndQueuedOverfillThenChargeOnceAtTheBench()
        {
            var run=Open(Bread.Croissant);
            var s=run.Store;
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Egg));
            Assert.That(run.Queue(WorkPlace.Egg) && run.Queue(WorkPlace.Milk));
            var sheet=new MixingSheet(run,WorkPlace.Flour);
            Assert.That(sheet.Difference(Ingredient.Egg),Is.EqualTo(2));
            sheet.Fit();
            Assert.That(sheet.Portions(0) || sheet.Portions(4),Is.False);
            Assert.That(sheet.Portions(2) && sheet.Apply());
            Assert.That(s.Bowl.Matches(new Mix(1,0,0)));
            Assert.That(run.Plan.Matches(new Mix(2,1,0)));
            Assert.That(run.Pending,Is.EqualTo(4));
            Assert.That(s.Packs(Bread.Croissant),Is.EqualTo(3));
            for(int i=0;i<1500 && s.Step!=BakeStep.InOven;i++)
            {
                s.Advance(16);
                run.Tick(.016f);
            }
            Assert.That(s.Step,Is.EqualTo(BakeStep.InOven));
            Assert.That(s.Packs(Bread.Croissant),Is.EqualTo(1));
            Assert.That(s.Materials,Is.EqualTo(80));
            Assert.That(s.Cash,Is.EqualTo(380));
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var saved));
            Assert.That(saved.Batch.Id,Is.EqualTo(Bread.Croissant));
        }

        [Test]
        public void ChangingRecipeRequiresAChoiceAndRestockingDoesNotMoveThePin()
        {
            var run=Open();
            var s=run.Store;
            Assert.That(run.PrepareBatch());
            var sheet=new MixingSheet(run,WorkPlace.Milk);
            Assert.That(sheet.Choose(sheet.Alternative));
            Assert.That(sheet.Exact && sheet.Shortage==3);
            int stops=run.Pending;
            Assert.That(sheet.Restock(new int[1]) || sheet.Apply(),Is.False);
            Assert.That(run.Pending,Is.EqualTo(stops));
            Assert.That(sheet.Restock(BakeryBusinessCoreTests.Packs(Bread.Cheese,2)));
            Assert.That(sheet.Shortage,Is.EqualTo(1));
            Assert.That(s.Pinned.Id,Is.EqualTo(Bread.Loaf));
            Assert.That(sheet.Portions(2) && sheet.Apply());
            Assert.That(s.Pinned.Id,Is.EqualTo(Bread.Cheese));
            Assert.That(run.Plan.Matches(s.Target.Ingredients));
            Assert.That(s.Cash,Is.EqualTo(325));
            Assert.That(s.TotalPacks,Is.EqualTo(5));
        }

        [Test]
        public void DoNotSpoilSecretOrBypassIngredientLimits()
        {
            var run=Open();
            var sheet=new MixingSheet(run);
            Assert.That(sheet.Adjust(Ingredient.Milk,1) && sheet.Adjust(Ingredient.Egg,1));
            Assert.That(sheet.Alternative,Is.Null);
            Assert.That(sheet.Choose(BakeryMenu.Get(Bread.Pudding)),Is.False);
            Assert.That(sheet.Choose(BakeryMenu.Get(Bread.Cake)),Is.False);
            for(int i=0;i<4;i++) Assert.That(sheet.Adjust(Ingredient.Flour,1));
            Assert.That(sheet.Adjust(Ingredient.Flour,1) || sheet.Adjust(Ingredient.Milk,2),Is.False);
            Assert.That(run.Store.FollowHint(Bread.Pudding));
            sheet=new MixingSheet(run);
            sheet.Fit();
            Assert.That(sheet.Restock(BakeryBusinessCoreTests.Packs(Bread.Pudding,1)));
            Assert.That(sheet.Apply());
            Assert.That(run.Store.Trial.Id,Is.EqualTo(Bread.Pudding));
            Assert.That(run.Store.Known(Bread.Pudding),Is.False);
        }

        [Test]
        public void AnOvenPickupIsNeverReplacedByAnEdit()
        {
            var run=Open();
            var s=run.Store;
            Assert.That(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            var sheet=new MixingSheet(run);
            sheet.Fit();
            Assert.That(sheet.Apply() && run.Pending==1);
            run.Cancel();
            Assert.That(run.Queue(WorkPlace.Oven));
            Assert.That(MixingSheet.Editable(run) || sheet.Apply(),Is.False);
            Assert.That(run.Current,Is.EqualTo(WorkPlace.Oven));
        }
    }
}
