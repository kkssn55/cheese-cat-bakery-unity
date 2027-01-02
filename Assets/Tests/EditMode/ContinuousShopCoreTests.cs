using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ContinuousShopCoreTests
    {
        static ShopRun Start(int cash = 40)
        {
            var book = new ShopBook { opening = cash, cash = cash };
            Assert.That(BakeryBusiness.TryRestore(book, out var store));
            store.StartService();
            var run = new ShopRun(store);
            run.Automate(true);
            return run;
        }

        static BakeryBusiness Reload(BakeryBusiness store)
        {
            Assert.That(BakeryBusiness.TryRestore(store.Snapshot(), out var restored));
            restored.StartService();
            return restored;
        }

        [TestCase(29,3,0)]
        [TestCase(30,3,0)]
        [TestCase(34,3,0)]
        [TestCase(35,3,1)]
        [TestCase(39,3,1)]
        [TestCase(40,3,2)]
        [TestCase(44,3,2)]
        [TestCase(45,3,3)]
        [TestCase(40,2,2)]
        [TestCase(39,2,1)]
        [TestCase(35,1,1)]
        public void TableAdviceMatchesTheNextAutomaticTrayWithoutBuyingIt(int cash,int goal,int after)
        {
            var run=Start(cash);
            run.Automate(false);
            var s=run.Store;
            Assert.That(s.SetGoal(Bread.Cheese,goal));
            var before=run.BatchOffer;
            var project=s.Project(FitOut.Tables);
            var change=run.FirstTrayAfterTables(project);
            Assert.That(change,Is.EqualTo(run.FirstTrayAfterTables()));
            Assert.That(!run.FirstTrayAfterTables(s.Project(FitOut.Mixer)).Reduced);
            if (after>0 && after<goal)
                Assert.That(change.Bread==Bread.Cheese && change.Count==goal && change.Affordable==after &&
                    change.Missing==goal*5-(cash-30) && !change.Manual && !change.Preparing);
            else Assert.That(change.Count,Is.Zero);
            Assert.That(new ShopRun(Reload(s)).FirstTrayAfterTables(),Is.EqualTo(change));
            Assert.That(s.Cash==cash && s.Purchases==0 && !s.Automatic && s.Materials==0 && s.Tables==2);
            Assert.That(s.Improve(FitOut.Tables),Is.EqualTo(cash>=30));
            if (cash<30) return;
            Assert.That(!run.FirstTrayAfterTables(project).Reduced && !run.FirstTrayAfterTables().Reduced &&
                run.TrayShortfall==0);
            var quote=run.FirstOffer;
            Assert.That(quote.Count,Is.EqualTo(after));
            Assert.That(new ShopRun(Reload(s)).FirstOffer.Matches(quote));
            if (after<goal) Assert.That(!run.StartFromOffer(before));
            if (after==0)
            {
                Assert.That(run.CanAskMill && s.Materials==0);
                return;
            }
            Assert.That(run.StartFromOffer(quote));
            for (int i=0;i<100 && s.Materials==0;i++) run.Tick(.05f);
            Assert.That(s.Materials==after*5 && s.Purchases==30 && s.Cash==cash-30-after*5);
        }

        [Test]
        public void PinningChangesTheWarningButNeverLetsAnInvestmentResizeTheRecipe()
        {
            var run=Start();
            run.Automate(false);
            var s=run.Store;
            var offer=run.BatchOffer;
            Assert.That(!run.FirstTrayAfterTables().Manual && run.FirstTrayAfterTables().Affordable==2);
            Assert.That(run.SelectPortions(offer,3));
            var hand=run.BatchOffer;
            Assert.That(run.FirstTrayAfterTables().Manual && run.FirstTrayAfterTables().Affordable==2);
            Assert.That(run.TrayShortfall==0 && s.Improve(FitOut.Tables));
            Assert.That(!run.StartFromOffer(hand) && !run.StartFromOffer(offer));
            Assert.That(run.TrayShortfall==5 && run.HoldingBowl && s.Portions==3);
            Assert.That(!run.SelectPortions(run.BatchOffer,3));
            Assert.That(run.TrayShortfall==5 && s.Portions==3 && s.Cash==10 && s.Materials==0);
            Assert.That(run.SelectPortions(run.BatchOffer,2));
            Assert.That(run.TrayShortfall==0 && s.Portions==2 && s.Cash==10 && !s.Automatic);
            var smaller=run.BatchOffer;
            Assert.That(smaller.ByHand && smaller.Cost==10 && run.StartFromOffer(smaller));
            Assert.That(s.Cash==10 && run.TrayShortfall==0 && !s.Automatic && s.Purchases==30);
        }

        [Test]
        public void ASingleLooseScoopIsNotACompleteTray()
        {
            var run=Start();
            Assert.That(run.FirstTrayAfterTables().Count==0);
            run.Automate(false);
            Assert.That(run.FirstTrayAfterTables().Affordable==2);
            Assert.That(run.Queue(WorkPlace.Flour));
            Assert.That(run.FirstTrayAfterTables().Count==0);
            for (int i=0;i<120 && run.Store.InBowl==0;i++) run.Tick(.05f);
            Assert.That(run.Store.InBowl>0 && run.FirstTrayAfterTables().Count==0 && run.TrayShortfall==0);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ACompleteRecipeReservesTheBillUntilKneadingEvenWhenPickedFirst(bool buy)
        {
            var run=Start();
            run.Automate(false);
            var s=run.Store;
            var shown=run.BatchOffer;
            Assert.That(run.PickQuotedRecipe(shown));
            for (int i=0;i<500;i++)
            {
                var route=run.FirstTrayAfterTables();
                Assert.That(route.Preparing && route.Manual && route.Missing==5 && route.Count==3 &&
                    route.Bread==Bread.Cheese && route.Affordable==2);
                if (run.CanChangeOrder) break;
                run.Tick(.05f);
            }
            Assert.That(run.Pending==0 && s.Cash==40 && s.Materials==0 && s.Bill==15);
            if (buy)
            {
                Assert.That(s.Improve(FitOut.Tables) && s.Portions==3 && s.Cash==10 && s.Bill==15);
                Assert.That(run.TrayShortfall==5 && !s.Knead() && !run.SelectPortions(run.BatchOffer,3));
                var mix=s.Bowl;
                Assert.That(run.SelectPortions(run.BatchOffer,2) && mix.Matches(s.Bowl) && s.Bill==10);
            }
            Assert.That(run.TrayShortfall==0 && run.Queue(WorkPlace.Board));
            for (int i=0;i<200 && s.Materials==0;i++) run.Tick(.05f);
            Assert.That(s.Materials==(buy ? 10 : 15) && s.Cash==(buy ? 0 : 25) && s.Purchases==(buy ? 30 : 0));
            Assert.That(!run.FirstTrayAfterTables().Reduced && !s.Automatic);
            Assert.That(Reload(s).Cash==s.Cash && s.Space>=0);
        }

        [Test]
        public void RepricingOrResizingDuringAPressCannotStartAReplacementBatch()
        {
            var run=Start();
            run.Automate(false);
            var s=run.Store;
            var three=run.FirstOffer;
            Assert.That(three.Id==Bread.Cheese && three.Count==3 && three.UnitPrice==10 && three.Cost==15);
            Assert.That(!run.StartFromOffer(default));
            Assert.That(s.SetGoal(Bread.Cheese,2) && !run.StartFromOffer(three));
            var two=run.FirstOffer;
            Assert.That(two.Count==2 && two.UnitPrice==10 && two.Cost==10);
            Assert.That(s.SetTag(Bread.Cheese,90) && !run.StartFromOffer(two));
            var updated=run.FirstOffer;
            Assert.That(updated.Count==2 && updated.UnitPrice==9 && updated.Cost==10);
            Assert.That(!s.Automatic && run.Pending==0 && s.Materials==0 && s.Cash==40);
            var loaded=new ShopRun(Reload(s));
            Assert.That(loaded.FirstOffer.Matches(updated));
            Assert.That(loaded.StartFromOffer(updated) && !loaded.StartFromOffer(updated));
            Assert.That(loaded.Store.Automatic && loaded.Store.Refill().Count==2 && loaded.Store.Cash==40);
        }

        [Test]
        public void ManualFlourPickupSupersedesTheQuoteWithoutEnablingAutomation()
        {
            var run=Start();
            run.Automate(false);
            var shown=run.FirstOffer;
            Assert.That(shown.Count==3 && run.Queue(WorkPlace.Flour));
            Assert.That(!run.StartFromOffer(shown) && run.Pending==1 && !run.Store.Automatic);
            Assert.That(run.Store.Materials==0 && run.Store.Cash==40);
        }

        [TestCase(40,3,15)]
        [TestCase(11,2,10)]
        [TestCase(5,1,5)]
        [TestCase(4,0,0)]
        public void AFirstBatchQuoteIsAReadOnlyPreviewOfTheNextRealDispatch(int cash,int count,int cost)
        {
            var run=Start(cash);
            var s=run.Store;
            run.Automate(false);
            var quote=run.OpeningBatch;
            Assert.That(quote.Count==count && s.Cash==cash && s.Materials==0);
            Assert.That(!s.Automatic && s.Refill().Count==0 && run.Pending==0);
            Assert.That(new ShopRun(Reload(s)).OpeningBatch.Equals(quote));
            if (count==0) return;
            Assert.That(quote.Id==Bread.Cheese && s.BatchCost(Recipe.Get(quote.Id),count)==cost);
            run.Automate(true);
            Assert.That(run.OpeningBatch.Count==0 && s.Refill().Equals(quote));
            for (int n=0; n<100 && s.Materials==0; n++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(s.Cash==cash-cost && s.Materials==cost && s.Count==count);
        }

        [Test]
        public void ManualIngredientsOrAnUnlistedFirstBatchHideTheShortcut()
        {
            var run=Start();
            run.Automate(false);
            var s=run.Store;
            Assert.That(s.SetGoal(Bread.Cheese,0) && run.OpeningBatch.Count==0);
            Assert.That(s.SetGoal(Bread.Cheese,2) && run.OpeningBatch.Count==2);
            Assert.That(run.Queue(WorkPlace.Flour) && run.OpeningBatch.Count==0);
            for (int n=0;n<100;n++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(s.InBowl==1 && s.Materials==0 && s.Cash==40 && !s.Automatic);
            Assert.That(new ShopRun(Reload(s)).OpeningBatch.Count==0);
        }

        [Test]
        public void TheQuoteDoesNotPromoteAnotherRecipeBehindThePriceRefusal()
        {
            var run=Start();
            run.Automate(false);
            var s=run.Store;
            Assert.That(s.SetTag(Bread.Cheese,160) && run.OpeningBatch.Count==0);
            run.Automate(true);
            Assert.That(s.Refill().Id==Bread.Croissant);
        }

        static void Play(ShopRun run, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                run.Store.Advance(50);
                run.Tick(.05f);
                Assert.That(run.Store.OnDisplay + run.Store.Count, Is.LessThanOrEqualTo(run.Store.Capacity));
            }
        }

        static void Until(ShopRun run, BakeStep step)
        {
            for (int i = 0; i < 800 && run.Store.Step != step; i++) Play(run, 1);
            Assert.That(run.Store.Step, Is.EqualTo(step));
        }

        const int LostVisit = BakeryBusiness.Visit + BakeryBusiness.Patience + BakeryBusiness.Exit;

        [Test]
        public void EmptyShopKeepsTakingOrdersEvenInManualMode()
        {
            var run = Start();
            run.Automate(false);
            var s = run.Store;
            s.Advance(BakeryBusiness.Visit + BakeryBusiness.Patience - 1);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
            s = Reload(s);
            s.Advance(1);
            Assert.That(s.Missed, Is.EqualTo(1));
            s.Advance(BakeryBusiness.Exit + 4 * LostVisit + 17);
            Assert.That(s.Day, Is.EqualTo(2));
            Assert.That(s.VisitTime, Is.EqualTo(17));
            Assert.That(s.Wanted, Is.Not.EqualTo(Bread.None));
            Assert.That(Reload(s).Automatic, Is.False);
        }

        [Test]
        public void BudgetAndTargetsDeterminePriorityWithoutChangingShownOrder()
        {
            var s = Start().Store;
            Assert.That(s.Refill().Id, Is.EqualTo(Bread.Cheese));
            s.Advance(BakeryBusiness.Visit);
            s.Promote(Bread.Croissant);
            s.SetPrice(Bread.Cheese, 1);
            Assert.That(s.Refill().Id, Is.EqualTo(Bread.Croissant));
            Assert.That(s.SetGoal(Bread.Croissant, 0));
            Assert.That(s.SetGoal(Bread.Cake, 1), Is.False);
            Assert.That(s.SetGoal(Bread.Cheese, 7), Is.False);
            s = Reload(s);
            Assert.That(s.Wanted, Is.EqualTo(Bread.Cheese));
            Assert.That(s.Refill().Id, Is.EqualTo(Bread.Cheese));
            s.SetGoal(Bread.Cheese, 0);
            Assert.That(s.Refill().Id, Is.EqualTo(Bread.None));
        }

        [Test]
        public void OnePaidBatchAndSaleSurviveTheDayBoundary()
        {
            var run = Start();
            var s = run.Store;
            s.SetGoal(Bread.Croissant, 0);
            s.SetGoal(Bread.Cheese, 1);
            Play(run, 340);
            Assert.That(s.Sales, Is.EqualTo(10));
            run.Automate(false);
            s.Advance(4 * LostVisit);
            Assert.That(s.Day, Is.EqualTo(2));
            Assert.That(s.HasSettlement);
            Assert.That(s.YesterdaySales, Is.EqualTo(10));
            Assert.That(s.Sales, Is.Zero);
            Assert.That(s.Opening, Is.EqualTo(s.Cash));
            Assert.That(Reload(s).Materials, Is.Zero);
        }

        [Test]
        public void PrepaidOvenAndManualBowlCrossWholesalePriceChange()
        {
            var run = Start();
            var s = run.Store;
            s.Advance(5 * LostVisit - 6000);
            Play(run, 110);
            Assert.That(s.Step, Is.EqualTo(BakeStep.InOven));
            Assert.That(s.Add(Ingredient.Egg));
            s.Advance(500);
            s = Reload(s);
            Assert.That(s.Day, Is.EqualTo(2));
            Assert.That(s.Materials, Is.Zero);
            Assert.That(s.Spent(Bread.Cheese), Is.Zero);
            Play(new ShopRun(s), 300);
            Assert.That(s.Sales, Is.EqualTo(10));
            Assert.That(Reload(s).Bowl.egg, Is.EqualTo(1));
        }

        [TestCase(4, 0)]
        [TestCase(12, 2)]
        [TestCase(40, 3)]
        public void ClipToFundsAndMixerWithoutRetryingBlockedJobs(int cash, int pieces)
        {
            var run = Start(cash);
            run.Store.SetGoal(Bread.Cheese, 6);
            var plan = run.Store.Refill();
            Assert.That(plan.Count, Is.EqualTo(pieces));
            Assert.That(plan.Problem, Is.EqualTo(pieces == 0 ? BakeProblem.Funds : BakeProblem.None));
            Play(run, 90);
            Assert.That(run.Store.Count, Is.EqualTo(pieces));
            Assert.That(run.Store.Materials, Is.EqualTo(5 * pieces));
            Assert.That(run.Store.Refill().Id, Is.EqualTo(Bread.None));
            Assert.That(run.Pending, Is.Zero);
            if (pieces == 0) Assert.That(run.Actions, Is.Zero);
        }

        [Test]
        public void ManualPickupReplacesUnpaidTripAndOffPreservesPaidDough()
        {
            var run = Start();
            Play(run, 1);
            Assert.That(run.Current, Is.EqualTo(WorkPlace.Board));
            Assert.That(run.Queue(WorkPlace.Egg));
            Play(run, 80);
            Assert.That(run.Store.Bowl.egg, Is.EqualTo(1));
            Assert.That(run.Store.Materials, Is.Zero);
            run.Store.ReturnIngredients();
            Play(run, 80);
            run.Automate(false);
            Play(run, 300);
            Assert.That(run.Store.Count, Is.EqualTo(3));
            Assert.That(run.Store.Materials, Is.EqualTo(15));
            Assert.That(run.Store.OnDisplay, Is.Zero);
            run.Automate(true);
            Play(run, 300);
            Assert.That(run.Store.Sales, Is.Positive);
        }

        [Test]
        public void FullDisplayStopsTripsUntilASale()
        {
            var run = Start(200);
            var s = run.Store;
            s.SetGoal(Bread.Cheese, 6);
            s.SetGoal(Bread.Croissant, 6);
            s.SetPrice(Bread.Cheese, 1);
            Play(run, 640);
            Assert.That(s.OnDisplay, Is.EqualTo(6));
            Assert.That(s.Refill().Problem, Is.EqualTo(BakeProblem.Full));
            int actions = run.Actions;
            Play(run, 40);
            Assert.That(run.Actions, Is.EqualTo(actions));
            Play(run, 450);
            Assert.That(s.Sales, Is.Positive);
            Assert.That(run.Actions, Is.GreaterThan(actions));
            Reload(s);
        }

        [Test]
        public void LegacyClosedBookRollsExactlyOnceAndInvalidExtensionIsRejected()
        {
            var legacy = new ShopBook { targets=new int[0], carried=new int[0], hours=ShopHours.Closed, completed=5, missed=5 };
            Assert.That(BakeryBusiness.TryRestore(legacy, out var s));
            s.StartService();
            Assert.That(Reload(s).Day, Is.EqualTo(2));
            var bad = s.Snapshot();
            bad.targets[1] = -1;
            Assert.That(BakeryBusiness.TryRestore(bad, out _), Is.False);
            Assert.That(s.Goal(Bread.Cheese), Is.EqualTo(3));
        }

        [Test]
        public void DisableBeforeTheBoardAndRecheckChangedTargetsOnArrival()
        {
            var run = Start();
            Play(run, 1);
            run.Automate(false);
            Assert.That(run.Pending, Is.Zero);
            Play(run, 60);
            Assert.That(run.Actions, Is.Zero);
            run.Automate(true);
            Play(run, 1);
            run.Store.SetGoal(Bread.Cheese, 0);
            run.Store.SetGoal(Bread.Croissant, 1);
            Play(run, 60);
            Assert.That(run.Store.Batch.Id, Is.EqualTo(Bread.Croissant));
            Assert.That(run.Store.Materials, Is.EqualTo(7));
        }

        [Test]
        public void ManualSelectionHoldsOnlyTheNextBowlAndKeepsItsQuantity()
        {
            var run = Start();
            var s = run.Store;
            Until(run, BakeStep.Dough);
            Assert.That(s.SetPlan(Bread.Croissant) && s.SetPortions(1));
            run.HoldBowl();
            Play(run, 400);
            Assert.That(s.Sales, Is.EqualTo(10));
            Assert.That(s.Step, Is.EqualTo(BakeStep.Empty));
            Assert.That(s.Pinned.Id, Is.EqualTo(Bread.Croissant));
            Assert.That(s.Portions, Is.EqualTo(1));
            Assert.That(run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Flour) &&
                run.Queue(WorkPlace.Milk) && run.Queue(WorkPlace.Board));
            Until(run, BakeStep.InOven);
            Assert.That(run.HoldingBowl, Is.False);
            Assert.That(s.Batch.Id, Is.EqualTo(Bread.Croissant));
            Assert.That(s.Count, Is.EqualTo(1));
            Assert.That(s.Materials, Is.EqualTo(15 + 7));
        }

        [Test]
        public void ManualSelectionCancelsTheUnpaidTripAndFloorReleasesIt()
        {
            var run = Start();
            Play(run, 1);
            run.HoldBowl();
            Play(run, 100);
            Assert.That(run.Actions, Is.Zero);
            Assert.That(run.Store.Materials, Is.Zero);
            run.Walk(ShopFloor.Left, ShopFloor.Back);
            Play(run, 1);
            Assert.That(run.ManualRoute && run.Pending == 0);
            Until(run, BakeStep.Kneading);
            Assert.That(run.Store.Materials, Is.EqualTo(15));
        }

        [Test]
        public void ExpensiveRestockDoesNotRestartThePatienceClock()
        {
            var run = Start();
            run.Automate(false);
            var s = run.Store;
            Assert.That(s.SetPrice(Bread.Cheese, 1));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(BakeryBusiness.Visit + BakeryBusiness.Patience - BakeryBusiness.KneadTime - 1);
            Assert.That(s.UseOven() && s.Display());
            s.Advance(1);
            Assert.That(s.PriceLosses, Is.EqualTo(1));
            Assert.That(s.Sales, Is.Zero);
            Assert.That(Reload(s).Customer, Is.EqualTo(BuyerStep.Leaving));
        }

        // Three cheese loaves in the case, tagged above the first guest's budget.
        static BakeryBusiness TooDear()
        {
            var run = Start();
            run.Automate(false);
            var s = run.Store;
            Assert.That(s.SetPrice(Bread.Cheese, 1));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.Stock(Bread.Cheese), Is.Positive);
            return s;
        }

        static void ToTheTill(BakeryBusiness s)
        {
            for (int i = 0; i < 8000 && s.Customer != BuyerStep.Waiting; i++) s.Advance(10);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
        }

        [Test]
        public void GuestOverBudgetWaitsForAnAnswerInsteadOfBlockingTheTill()
        {
            var s = TooDear();
            ToTheTill(s);
            s.Advance(10);
            int left = BakeryBusiness.Visit + BakeryBusiness.Patience - s.VisitTime;
            Assert.That(s.Deal, Is.EqualTo(s.Limit).And.Positive);
            Assert.That(left, Is.InRange(1, BakeryBusiness.PriceWait));
            s = Reload(s); // The shortened wait is part of the one visit clock in the book.
            s.Advance(left - 1);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
            s.Advance(1);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Leaving));
            Assert.That(s.PriceLosses, Is.EqualTo(1));
        }

        [Test]
        public void ShorterWaitNeverGivesTimeBack()
        {
            var run = Start();
            run.Automate(false);
            var s = run.Store;
            Assert.That(s.SetPrice(Bread.Cheese, 1));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(BakeryBusiness.Visit + BakeryBusiness.Patience - 5000 - s.VisitTime);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.Deal, Is.Positive);
            s.Advance(4999);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
            s.Advance(1);
            Assert.That(s.PriceLosses, Is.EqualTo(1));
        }

        [Test]
        public void GuestWithNothingInTheCaseStillWaitsForTheOven()
        {
            var run = Start();
            run.Automate(false);
            var s = run.Store;
            Assert.That(s.SetPrice(Bread.Cheese, 1));
            s.Advance(BakeryBusiness.Visit + BakeryBusiness.Patience - 1);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Waiting));
            Assert.That(s.Deal, Is.Zero);
            Assert.That(s.Haggle(), Is.False);
        }

        [Test]
        public void HaggleSellsOneLoafAtTheirPriceAndKeepsTheTag()
        {
            Assert.That(Start().Store.Haggle(), Is.False); // Nobody at the till yet.
            var s = TooDear();
            ToTheTill(s);
            int stock = s.Stock(Bread.Cheese), cash = s.Cash, tag = s.Price(Bread.Cheese), deal = s.Deal;
            Assert.That(deal, Is.InRange(1, tag - 1));
            Assert.That(s.Haggle());
            Assert.That(s.Haggle(), Is.False); // The second tap of a double tap.
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Leaving));
            Assert.That(s.Stock(Bread.Cheese), Is.EqualTo(stock - 1));
            Assert.That(s.Cash, Is.EqualTo(cash + deal));
            Assert.That(s.LastPrice, Is.EqualTo(deal));
            Assert.That(s.Price(Bread.Cheese), Is.EqualTo(tag));
            Assert.That(s.PriceLosses + s.Missed, Is.Zero);
            Assert.That(s.Mission.Progress, Is.EqualTo(1));
            Reload(s);
        }

        [Test]
        public void AffordableOrFullWalletLeavesNothingToHaggle()
        {
            const int full = 999999999;
            var s = TooDear();
            var book = s.Snapshot();
            book.opening = full;
            book.missionId = 1; // One prize already paid, so the wallet is nearly full again.
            book.missionGold = 8;
            book.cash = full - book.materials + 8;
            Assert.That(BakeryBusiness.TryRestore(book, out var rich));
            ToTheTill(rich);
            Assert.That(rich.Deal, Is.GreaterThan(full - rich.Cash));
            Assert.That(rich.Haggle(), Is.False);
            Assert.That(rich.Cash, Is.EqualTo(book.cash));
            ToTheTill(s);
            Assert.That(s.SetPrice(Bread.Cheese, -1));
            Assert.That(s.Deal, Is.Zero);
            Assert.That(s.Haggle(), Is.False);
        }

        // The line outside the till shows real orders: whoever is drawn next asks for that loaf.
        [Test]
        public void GuestsInLineLaterAskForTheBreadTheyShow()
        {
            var run = Start(400);
            var s = run.Store;
            Bread first = s.Upcoming(1), second = s.Upcoming(2);
            int seen = 0, day = s.Day;
            Assert.That(s.Upcoming(0), Is.EqualTo(Bread.None));
            for (int i = 0; i < 24000 && s.Day < day + 3; i++)
            {
                var before = s.Customer;
                Play(run, 1);
                if (s.Customer == BuyerStep.Entering && before != BuyerStep.Entering)
                {
                    Assert.That(s.Wanted, Is.EqualTo(first), $"Day {s.Day}, guest {s.Completed}");
                    Assert.That(s.Upcoming(1), Is.EqualTo(second), $"Day {s.Day}, guest {s.Completed}");
                    seen++;
                }
                first = s.Upcoming(1);
                second = s.Upcoming(2);
                // A tick on the card is a loaf nobody in front of them has a claim to.
                int free = s.Stock(first) - (s.Wanted == first ? 1 : 0);
                Assert.That(s.InCase(1), Is.EqualTo(free > 0));
                free = s.Stock(second) - (s.Wanted == second ? 1 : 0) - (first == second ? 1 : 0);
                Assert.That(s.InCase(2), Is.EqualTo(free > 0));
            }
            Assert.That(seen, Is.GreaterThan(10));
        }

        [Test]
        public void ManualDisplayKeepsItsOvenPickupAfterAutomationIsDisabled()
        {
            var run = Start();
            Until(run, BakeStep.InOven);
            // Leave the hearth so the pickup requires a trip instead of completing on the same tick.
            Play(run, 15);
            run.Walk(-.55f, 1.06f);
            Until(run, BakeStep.Ready);
            Assert.That(run.Current, Is.EqualTo(WorkPlace.Oven));
            Assert.That(run.Queue(WorkPlace.Display));
            run.Automate(false);
            Play(run, 100);
            Assert.That(run.Store.Made(Bread.Cheese), Is.EqualTo(3));
            Assert.That(run.Store.Sales, Is.EqualTo(10));
            Assert.That(run.Store.Materials, Is.EqualTo(15));
            Assert.That(run.Actions, Is.EqualTo(4));
        }

        [Test]
        public void LegacyDepartureDoesNotPayTwiceWhenLiveServiceStarts()
        {
            var s = new BakeryBusiness();
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display() && s.Open());
            s.Advance(BakeryBusiness.Visit);
            int paid = s.Cash;
            s = Reload(s);
            Assert.That(s.Automatic, Is.False);
            Assert.That(s.Customer, Is.EqualTo(BuyerStep.Leaving));
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Cash, Is.EqualTo(paid));
            Assert.That(s.Stock(Bread.Cheese), Is.EqualTo(2));
            Assert.That(s.Sales, Is.EqualTo(10));
            Assert.That(s.Wanted, Is.EqualTo(Bread.Croissant));
        }

        [Test]
        public void MultipleDaysWithFrequentReloadsKeepTrading()
        {
            var run = Start();
            int sales = 0;
            for (int i = 0; i < 120; i++)
            {
                Play(run, 100);
                if (run.Store.Sales > 0) sales++;
                run = new ShopRun(Reload(run.Store));
            }
            Assert.That(run.Store.Day, Is.GreaterThan(3));
            Assert.That(sales, Is.GreaterThan(60));
        }
    }
}
