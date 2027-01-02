using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopFloorCoreTests
    {
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void ArrivalAtTheBoardHasTheExactSamePoseAsResumingADoughSave(int fps)
        {
            var cook=new ShopFloor();
            cook.Place(ShopFloor.East,ShopFloor.BoardZ,-89.997f);
            cook.Approach(WorkPlace.Board);
            Assert.That(cook.Advance(1f/fps),Is.EqualTo(WorkPlace.Board));
            Assert.That(cook.Yaw,Is.EqualTo(-90f));
        }

        [Test]
        public void EveryStationAndRerouteStaysInTheAisle()
        {
            const int seed=4208, rounds=3000;
            var r = new Random(seed);
            var cook = new ShopFloor();
            float maxError=0, longest=0;
            int steps=0;
            for (int i=0; i<rounds; i++)
            {
                float dt = 1f / new[] {24,30,60,90,120}[i%5];
                if (i%3 == 0)
                {
                    cook.Walk((float)r.NextDouble()*9-6,(float)r.NextDouble()*5-1);
                    for(int k=0;k<7;k++) cook.Advance(dt);
                }
                var place=(WorkPlace)(1+r.Next(6));
                cook.Approach(place);
                float endX=cook.TargetX, endZ=cook.TargetZ;
                int reached=0;
                for (int j=0; j<1000 && cook.Active;j++)
                {
                    float x=cook.X, z=cook.Z;
                    var arrived=cook.Advance(dt);
                    if (arrived != WorkPlace.Floor)
                    {
                        Assert.That(arrived,Is.EqualTo(place));
                        reached++;
                        longest=Math.Max(longest,j*dt);
                    }
                    if (!ShopFloor.Inside(cook.X,cook.Z) || !ShopFloor.Clear(x,z,cook.X,cook.Z))
                        Assert.Fail($"Collision on route {i} from {x},{z} to {cook.X},{cook.Z}");
                    if (!cook.Moving) continue;
                    float heading=BakerPath.Heading(cook.X-x,cook.Z-z);
                    float error=Math.Abs(BakerPath.Delta(heading,cook.Yaw));
                    maxError=Math.Max(maxError,error);
                    if (!Acceptance.HeadingMatches(error)) Assert.Fail($"Wrong heading on {i} step {j} by {error}");
                    steps++;
                }
                Assert.That(reached,Is.EqualTo(1), $"Stalled approaching {place} on route {i}");
                Assert.That(cook.X,Is.EqualTo(endX));
                Assert.That(cook.Z,Is.EqualTo(endZ));
                float finalAngle=place==WorkPlace.Board?-90:place==WorkPlace.Display?90:180;
                Assert.That(cook.Yaw,Is.EqualTo(BakerPath.Delta(0,finalAngle)));
            }
            TestContext.Progress.WriteLine($"Shop floor seed={seed} routes={rounds} steps={steps} maxDeg={maxError:F3} maxSeconds={longest:F3}");
        }

        [Test]
        public void FixJustOneWrongIngredientBeforeOrAfterThePickup()
        {
            var s=new BakeryBusiness();
            var run=new ShopRun(s);
            Assert.That(run.Queue(WorkPlace.Egg));
            Assert.That(run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Flour));
            Assert.That(run.Queue(WorkPlace.Board) && run.Queue(WorkPlace.Oven));
            run.Tick(.01f);
            Assert.That(run.PutBack(Ingredient.Egg));
            Assert.That(!run.PutBack(Ingredient.Egg) && run.Pending==2);
            Assert.That(run.Queue(WorkPlace.Milk));
            for(int i=0;i<600 && run.Pending!=0;i++) run.Tick(1f/60);
            Assert.That(s.MixResult.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(run.PutBack(Ingredient.Flour));
            Assert.That(s.MixResult.Id,Is.EqualTo(Bread.Cheese));
            Assert.That(!run.PutBack((Ingredient)42));
            Assert.That(s.Cash==s.Opening && s.Knead());
            Assert.That(!run.PutBack(Ingredient.Milk) && s.Count==3);
        }

        [Test]
        public void PlannedRecipeNeverPricesAnImpossibleMixAndDoesNotSpoilSecrets()
        {
            var run = new ShopRun(new BakeryBusiness());
            Assert.That(run.Queue(WorkPlace.Egg));
            Assert.That(run.Guide,Is.Null);
            Assert.That(run.Queue(WorkPlace.Milk));
            Assert.That(run.Guide.Id, Is.EqualTo(Bread.Pudding));
            Assert.That(!run.Store.Known(Bread.Pudding));
            Assert.That(run.Queue(WorkPlace.Flour));
            Assert.That(run.Guide,Is.Null);
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Floor));
            Assert.That(!run.Queue(WorkPlace.Board));
            Assert.That(run.PutBack(Ingredient.Egg));
            Assert.That(run.Guide.Id, Is.EqualTo(Bread.Cheese));
            Assert.That(run.Store.SetPlan(Bread.Croissant));
            Assert.That(run.Guide.Id, Is.EqualTo(Bread.Croissant));
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Flour));
            Assert.That(run.Store.Cash, Is.EqualTo(run.Store.Opening));
        }

        [Test]
        public void ACompleteMixShowsKneadImmediatelyOnLastPickup()
        {
            var run=new ShopRun(new BakeryBusiness());
            Assert.That(run.Queue(WorkPlace.Flour)&&run.Queue(WorkPlace.Milk));
            for (int i=0;i<180 && run.Store.InBowl<2;i++) run.Tick(1f/30);
            Assert.That(run.ReachTime,Is.GreaterThan(0));
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Board));
            Assert.That(run.Queue(WorkPlace.Board));
            Assert.That(run.Store.Materials,Is.Zero);
        }

        [Test]
        public void OneHoldMeasuresOnlyTheMissingPartAndDoesNotChargeAhead()
        {
            var snapshot=new ShopBook {cash=14000,opening=14000};
            Assert.That(BakeryBusiness.TryRestore(snapshot,out var s));
            Assert.That(s.Learn(Bread.Cake) && s.SetPlan(Bread.Cake));
            var run=new ShopRun(s);
            Assert.That(!run.MeasureBin(WorkPlace.Board));
            Assert.That(run.Queue(WorkPlace.Flour)); // A scoop is already on the way.
            Assert.That(run.Missing(WorkPlace.Flour),Is.EqualTo(3));
            Assert.That(run.MeasureBin(WorkPlace.Flour) && !run.MeasureBin(WorkPlace.Flour));
            Assert.That(run.Pending,Is.EqualTo(4));
            Assert.That(run.PutBack(Ingredient.Flour) && run.MeasureBin(WorkPlace.Flour));
            Assert.That(run.MeasureBin(WorkPlace.Milk) && run.MeasureBin(WorkPlace.Egg));
            Assert.That(run.Plan.Matches(Recipe.Get(Bread.Cake).Ingredients));
            Assert.That(run.Pending,Is.EqualTo(10));
            Assert.That(s.InBowl+s.Materials,Is.Zero);
            Assert.That(run.Queue(WorkPlace.Board) && run.Queue(WorkPlace.Oven));
            Assert.That(run.Pending,Is.EqualTo(12));
            for(int i=0;i<450 && s.InBowl<10;i++) run.Tick(1f/30);
            Assert.That(s.InBowl,Is.EqualTo(10));
            Assert.That(s.Materials,Is.Zero);
            for(int i=0;i<150 && s.Step==BakeStep.Empty;i++) run.Tick(1f/30);
            Assert.That(s.Materials,Is.EqualTo(29));
            Assert.That(s.Step,Is.EqualTo(BakeStep.Kneading));
            for(int i=0;i<250 && s.Step!=BakeStep.InOven;i++)
            {
                s.Advance(33);
                run.Tick(.033f);
            }
            Assert.That(s.Step,Is.EqualTo(BakeStep.InOven));
            Assert.That(run.Pending,Is.Zero);
            Assert.That(s.Materials,Is.EqualTo(29));
        }

        [Test]
        public void ALongPressCannotInferHiddenMixesOrBypassCancellations()
        {
            var run=new ShopRun(new BakeryBusiness());
            Assert.That(run.Store.SetPlan(Bread.Croissant));
            Assert.That(run.MeasureBin(WorkPlace.Flour));
            Assert.That(run.Pending,Is.EqualTo(2));
            run.Walk(0,1);
            Assert.That(run.Pending,Is.Zero);
            Assert.That(!run.MeasureBin(WorkPlace.Egg));
            Assert.That(run.Queue(WorkPlace.Egg) && run.Queue(WorkPlace.Milk));
            Assert.That(run.Plan.Matches(Recipe.Get(Bread.Pudding).Ingredients));
            Assert.That(!run.MeasureBin(WorkPlace.Egg));
            Assert.That(!run.Store.Known(Bread.Pudding));
            Assert.That(run.Pending,Is.EqualTo(2));
        }

        [TestCase(Bread.Pudding,WorkPlace.Milk)]
        [TestCase(Bread.Cookie,WorkPlace.Flour)]
        public void ChosenClueFollowsTheBowlButOnlyKneadingEarnsTheRecipe(Bread id,WorkPlace first)
        {
            var store=new BakeryBusiness();
            var recipe=Recipe.Get(id);
            Assert.That(store.FollowHint(id));
            Assert.That(store.Portions,Is.EqualTo(1));
            Assert.That(!store.Known(id) && !store.SetPlan(id) && !store.Promote(id));
            var run=new ShopRun(store);
            Assert.That(run.Suggest(),Is.EqualTo(first));
            Assert.That(run.MeasureBin(first));
            Assert.That(run.Pending,Is.EqualTo(ShopRun.Measure(recipe.Ingredients,ShopRun.Type(first))));
            for(int i=0; i<400 && run.Pending>0; i++) run.Tick(.033f);
            Assert.That(run.Pending,Is.Zero);
            Assert.That(BakeryBusiness.TryRestore(store.Snapshot(),out var saved));
            run=new ShopRun(saved);
            Assert.That(run.Guide,Is.SameAs(recipe));
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Egg));
            Assert.That(run.MeasureBin(WorkPlace.Egg));
            Assert.That(!run.MeasureBin(WorkPlace.Egg));
            for(int i=0; i<400 && run.Pending>0; i++) run.Tick(.033f);
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Board));
            Assert.That(!saved.Known(id) && saved.Materials==0 && saved.Bowl.Matches(recipe.Ingredients));
            Assert.That(saved.Knead());
            Assert.That(saved.Trial,Is.Null);
            Assert.That(saved.Materials,Is.EqualTo(saved.Cost(recipe)));
            Assert.That(saved.Known(id) && !saved.FollowHint(id));
            Assert.That(BakeryBusiness.TryRestore(saved.Snapshot(),out var learned) && learned.Known(id));
        }

        [Test]
        public void ChoosingAClueNeverDiscardsOrBuysThePreviousRecipe()
        {
            var store=new BakeryBusiness();
            Assert.That(store.Add(Ingredient.Flour) && store.Add(Ingredient.Milk));
            Assert.That(store.FollowHint(Bread.Pudding));
            var run=new ShopRun(store);
            Assert.That(run.Guide,Is.Null);
            Assert.That(!run.Queue(WorkPlace.Board) && !store.Knead());
            Assert.That(store.InBowl==2 && store.Materials==0);
            Assert.That(run.PutBack(Ingredient.Flour));
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Egg));
            Assert.That(store.SetPlan(Bread.Croissant));
            Assert.That(store.Trial,Is.Null);
            Assert.That(run.Guide.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(store.InBowl==1 && store.Materials==0 && !store.Known(Bread.Pudding));
        }

        [Test]
        public void AClueCannotMarkAnUnknownBreadAsLearnedOrReplaceAValidPin()
        {
            var legacy=new ShopBook { pinned=Bread.Croissant };
            Assert.That(BakeryBusiness.TryRestore(legacy,out var s));
            Assert.That(s.Target.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(!s.FollowHint(Bread.Cake) && !s.FollowHint(Bread.Cheese));
            Assert.That(s.FollowHint(Bread.Cookie));
            Assert.That(s.Pinned.Id,Is.EqualTo(Bread.Croissant));
            var saved=s.Snapshot();
            saved.hint=Bread.Melon;
            Assert.That(!BakeryBusiness.TryRestore(saved,out _));
            saved.hint=(Bread)999;
            Assert.That(!BakeryBusiness.TryRestore(saved,out _));
            saved.hint=Bread.Cookie;
            saved.pinned=Bread.Cookie;
            Assert.That(!BakeryBusiness.TryRestore(saved,out _));
        }

        [Test]
        public void NoPickupUntilArrivalAndTouchingFloorCancelsPlan()
        {
            var run=new ShopRun(new BakeryBusiness());
            Assert.That(!run.Queue(WorkPlace.Oven) && !run.Queue(WorkPlace.Board));
            Assert.That(run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Milk));
            run.Tick(.016f);
            Assert.That(run.Store.InBowl,Is.Zero);
            Assert.That(run.Plan.Matches(Recipe.Get(Bread.Cheese).Ingredients));
            run.Walk(ShopFloor.Board,ShopFloor.BoardZ);
            for (int i=0;i<240;i++) run.Tick(1f/30);
            Assert.That(run.Pending+run.Store.InBowl+run.Actions,Is.Zero);
            Assert.That(!run.Cook.Active && ShopFloor.Inside(run.Cook.X,run.Cook.Z));
        }

        [TestCase(16)]
        [TestCase(33)]
        [TestCase(41)]
        public void QuickTapsAreExecutedInOrderAndAnEarlyOvenTouchTakesOnlyOnce(int step)
        {
            var s=new BakeryBusiness();
            var run=new ShopRun(s);
            void Until(Func<bool> test)
            {
                for(int i=0;i<3000;i++)
                {
                    if(test()) return;
                    s.Advance(step);
                    run.Tick(step*.001f);
                }
                Assert.Fail($"Stopped at {s.Step} going to {run.Current}");
            }
            Assert.That(run.Suggest(),Is.EqualTo(WorkPlace.Flour));
            Assert.That(run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Milk));
            Assert.That(run.Suggest(), Is.EqualTo(WorkPlace.Board));
            Assert.That(run.Queue(WorkPlace.Board) && !run.Queue(WorkPlace.Board));
            Assert.That(run.Queue(WorkPlace.Oven) && !run.Queue(WorkPlace.Oven));
            Until(()=>s.Step==BakeStep.InOven);
            Assert.That(s.Cash,Is.EqualTo(s.Opening-15));
            Assert.That(run.Queue(WorkPlace.Oven) && run.Queue(WorkPlace.Display));
            Until(()=>s.CanOpen);
            Assert.That(!run.Queue(WorkPlace.Display));
            Assert.That(s.OnDisplay,Is.EqualTo(3));
            Assert.That(run.Actions,Is.EqualTo(6));
            Assert.That(run.Pending,Is.Zero);
        }
    }
}
