using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class RecipePreparationCoreTests
    {
        static ShopRun Start(int cash=40,bool all=false)
        {
            var seed=new BakeryBusiness();
            seed.StartService();
            var book=seed.Snapshot();
            book.cash=book.opening=cash;
            if (all)
            {
                book.floor=1;
                foreach (var r in Recipe.All)
                {
                    if (r.Hidden) book.known|=1<<(int)r.Id;
                    else if (r.Id>=Bread.Melon) book.unlocked|=1<<(int)r.Id;
                }
            }
            Assert.That(BakeryBusiness.TryRestore(book,out var shop));
            return new ShopRun(shop);
        }

        static void Arrive(ShopRun run)
        {
            for (int i=0;i<600 && run.Pending>0;i++) run.Tick(.05f);
            Assert.That(run.Pending,Is.Zero);
        }

        static ShopRun AfterFirstLoaf(int cash=40,int count=1,bool duringExit=false)
        {
            var run=Start(cash);
            var s=run.Store;
            Assert.That(s.SetPortions(count) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.Step==BakeStep.Dough && s.UseOven());
            s.Advance(s.Remaining);
            Assert.That(s.Step==BakeStep.Ready && s.UseOven() && s.Display());
            for(int i=0;i<160 && s.Completed==0;i++) s.Advance(50);
            Assert.That(s.Served==1 && s.Customer==BuyerStep.Leaving && !s.Automatic);
            if (duringExit) return run;
            for(int i=0;i<80 && s.Wanted==Bread.None;i++) s.Advance(50);
            Assert.That(s.Served==1 && s.Wanted==Bread.Croissant && !s.Automatic);
            return run;
        }

        [Test]
        public void LeavingCustomerKeepsTheReceiptAndPreviewsOnlyTheNextUnpaidTray()
        {
            var run=AfterFirstLoaf(40,1,true);
            var s=run.Store;
            Assert.That(s.Customer==BuyerStep.Leaving && s.Wanted==Bread.None && s.Limit==0);
            var recipe=s.Pinned.Id;
            var now=run.BatchOffer;
            Assert.That(now.Suggested && now.ByHand && now.Id==Bread.Croissant && now.Count==1 &&
                now.Buyers==1 && now.Cost==7 && now.UnitPrice==18);
            Assert.That(s.Pinned.Id==recipe && s.Materials==5 && s.Cash==45 && s.Sales==10);
            Assert.That(s.LastSale==Bread.Cheese && s.LastPrice==10 && !s.CanServe);
            Assert.That(!s.Serve() && !s.Haggle() && !s.LetGo());
            s.Advance(BakeryBusiness.Exit+1);
            Assert.That(s.Wanted==Bread.Croissant && now.Matches(run.BatchOffer));
            Assert.That(run.StartFromOffer(now) && run.Pending==3 && s.Cash==45 && !s.Automatic);
            Assert.That(!run.StartFromOffer(now) && s.Materials==5 && s.Served==1);
        }

        [Test]
        public void TapDuringDepartureStartsOnePickupWithoutReusingThePayment()
        {
            var run=AfterFirstLoaf(40,1,true);
            var s=run.Store;
            var suggestion=run.BatchOffer;
            Assert.That(run.PickQuotedRecipe(suggestion) && s.Customer==BuyerStep.Leaving && run.Pending==3);
            Assert.That(!run.PickQuotedRecipe(suggestion) && !run.SelectPortions(suggestion,1));
            Assert.That(run.BatchOffer.Count==0 && !run.BetweenGuests);
            Arrive(run);
            Assert.That(s.Cash==45 && s.Materials==5 && s.Completed==1 && !s.Automatic);
            Assert.That(s.Pinned.Id==Bread.Croissant && s.MixResult.Id==Bread.Croissant && s.Portions==1);
        }

        [Test]
        public void PriceOrPolicyChangeWhileLeavingCannotChargeForTheOldForecast()
        {
            var run=AfterFirstLoaf(40,1,true);
            var s=run.Store;
            var before=run.BatchOffer;
            Assert.That(before.Suggested && s.SetTag(before.Id,160));
            Assert.That(run.BatchOffer.Count==0 && !run.PickQuotedRecipe(before));
            Assert.That(s.SetTag(before.Id,100) && run.BatchOffer.Suggested);
            run.Automate(true);
            Assert.That(!run.BetweenGuests && !run.StartFromOffer(before));
            Assert.That(s.Cash==45 && s.Materials==5 && s.Served==1);
        }

        [Test]
        public void HoldingAnAmountOrHavingStockWinsOverTheNextGuest()
        {
            var run=AfterFirstLoaf(40,2,true);
            var s=run.Store;
            Assert.That(run.SelectPortions(run.BatchOffer,2));
            Assert.That(!run.BetweenGuests && run.BatchOffer.ByHand && !run.BatchOffer.Suggested);
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(s.LetGo() && s.Upcoming(1)==Bread.Cheese && s.InCase(1));
            Assert.That(run.BatchOffer.Id==Bread.Croissant && run.BatchOffer.Count==2);
            run.Walk(0,0);
            Assert.That(run.BatchOffer.Count==0 && s.Cash==40 && s.Stock(Bread.Cheese)==1);
        }

        [Test]
        public void LastReceiptNeverUsesTodaysTermsToOfferTomorrowsFirstBatch()
        {
            var run=AfterFirstLoaf(40,1,true);
            var s=run.Store;
            for (int i=1;i<s.Guests;i++)
            {
                s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
                Assert.That(s.LetGo(), Is.True, "missed guest "+i);
            }
            Assert.That(s.Customer==BuyerStep.Leaving && s.Completed==s.Guests && run.BatchOffer.Count==0);
            Assert.That(s.Upcoming(1)==Bread.Cheese && s.Day==1);
            s.Advance(BakeryBusiness.Exit+1);
            Assert.That(s.Day==2 && run.BatchOffer.Suggested && run.BatchOffer.Id==s.Wanted);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AHandSizedFirstTrayKeepsItsCountAndPaysOnlyAtTheBoard(int n)
        {
            var run=Start();
            var s=run.Store;
            var auto=run.BatchOffer;
            Assert.That(!auto.ByHand && auto.Count==3 && auto.Matches(run.FirstOffer));
            Assert.That(run.SelectPortions(auto,n));
            var hand=run.BatchOffer;
            Assert.That(hand.ByHand && !hand.Suggested && hand.Count==n && hand.Cost==5*n);
            Assert.That(run.FirstOffer.Count==0 && !auto.Matches(hand) && !run.StartFromOffer(auto));
            Assert.That(run.StartFromOffer(hand) && !run.StartFromOffer(hand));
            Assert.That(run.Pending==2 && !run.HoldingBowl && !s.Automatic && s.Goal(Bread.Cheese)==3);
            Arrive(run);
            Assert.That(s.Cash==40 && s.InBowl==2 && s.Portions==n && s.Materials==0 && s.Bill==hand.Cost);
            Assert.That(run.Queue(WorkPlace.Board) && !run.Queue(WorkPlace.Board));
            Arrive(run);
            Assert.That(s.Count==n && s.Step==BakeStep.Kneading && s.Materials==5*n && s.Cash==40-5*n);
            Assert.That(!s.Automatic && s.InBowl==0 && !run.StartFromOffer(hand));
        }

        [TestCase(0)]
        [TestCase(4)]
        public void AQuantityNeverConvertsMillSupportToACharge(int cash)
        {
            var run=Start(cash);
            var s=run.Store;
            Assert.That(run.CanAskMill && run.BatchOffer.Count==0);
            Assert.That(!run.SelectPortions(default,2) && !run.HoldingBowl);
            Assert.That(run.SelectPortions(default,1) && run.CanAskMill && !run.HoldingBowl);
            Assert.That(run.AskMill(s.Day,s.Completed));
            Arrive(run);
            Assert.That(s.Snapshot().assisted && s.Cash==cash && s.Count==1 && s.Materials==0);
        }

        [Test]
        public void SelectingAQuantityCannotTurnOnAutomationOrSpendBeyondTheWallet()
        {
            var run=Start(7);
            var s=run.Store;
            var first=run.BatchOffer;
            Assert.That(first.Count==1 && first.Cost==5);
            foreach (int n in new[]{0,2,3,4})
                Assert.That(!run.SelectPortions(first,n) && !run.HoldingBowl && run.BatchOffer.Matches(first));
            Assert.That(run.SelectPortions(first,1));
            var hand=run.BatchOffer;
            Assert.That(!run.SelectPortions(first,1));
            run.Cancel();
            Assert.That(!run.StartFromOffer(hand) && !s.Automatic && run.StartFromOffer(first));
            Assert.That(s.Automatic && run.BatchOffer.Count==0 && run.Pending==0 && s.Cash==7);
        }

        [TestCase(7,1)]
        [TestCase(11,2)]
        [TestCase(40,3)]
        public void AnOpeningQuoteAndTheMatchingRecipeCardStartTheSameManualTray(int cash,int count)
        {
            var run=Start(cash);
            var s=run.Store;
            Assert.That(s.Mark(Bread.Croissant) && s.SetPortions(3));
            var quote=run.BatchOffer;
            Assert.That(quote.Id==Bread.Cheese && quote.Count==count && !quote.ByHand);
            Assert.That(s.Pinned.Id==Bread.Croissant && s.Portions==3 && s.Cash==cash);
            Assert.That(run.PickQuotedRecipe(quote) && !run.PickQuotedRecipe(quote));
            Assert.That(!s.Automatic && s.Pinned.Id==Bread.Cheese && s.Portions==count && run.Pending==2);
            Arrive(run);
            Assert.That(s.Materials==0 && s.Cash==cash && s.Bill==quote.Cost);
        }

        [Test]
        public void ExplicitQuantityUsesTheDisplayedBreadAndIgnoresStaleQuotes()
        {
            var run=Start(11);
            var s=run.Store;
            Assert.That(s.Mark(Bread.Croissant));
            var first=run.BatchOffer;
            Assert.That(first.Id==Bread.Cheese && first.Count==2 && s.Goal(first.Id)==3);
            Assert.That(s.SetGoal(Bread.Cheese,1) && !run.PickQuotedRecipe(first));
            Assert.That(!run.SelectPortions(first,2) && s.Pinned.Id==Bread.Croissant);
            Assert.That(run.SelectPortions(run.BatchOffer,2) && s.Pinned.Id==Bread.Cheese && s.Portions==2);
            Assert.That(run.HoldingBowl && run.BatchOffer.Cost==10 && s.Cash==11 && s.Goal(Bread.Cheese)==1);
        }

        [Test]
        public void FirstCustomerOfALaterDayCanAlsoPromptManualPreparation()
        {
            var book=Start().Store.Snapshot();
            book.day=2;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            var run=new ShopRun(store);
            var q=run.BatchOffer;
            Assert.That(q.Suggested && q.ByHand && q.Id==store.Wanted && q.Count>0 && run.FirstOffer.Count==0);
            Assert.That(q.Cost==4*q.Count && run.StartFromOffer(q));
            Arrive(run);
            Assert.That(store.Bill==q.Cost && store.Cash==40 && !store.Automatic);
        }

        [Test]
        public void NextHandTrayIsOnlyAPreviewUntilACountOrPickupIsChosen()
        {
            var run=AfterFirstLoaf();
            var s=run.Store;
            var pinned=s.Pinned.Id;
            int amount=s.Portions;
            var q=run.BatchOffer;
            Assert.That(q.Suggested && q.ByHand && q.Id==Bread.Croissant && q.Buyers==1 && q.Count==1 && q.Cost==7);
            Assert.That(s.Demand(q.Id)==2 && s.Demand(q.Id,true)==1 && s.Cash==45);
            Assert.That(run.BatchOffer.Matches(q) && run.Pending==0 && s.Pinned.Id==pinned && s.Portions==amount);
            Assert.That(run.StartFromOffer(q) && !run.StartFromOffer(q) && run.Pending==3 && !s.Automatic);
            Arrive(run);
            Assert.That(s.MixResult.Id==Bread.Croissant && s.Portions==q.Count && s.Bill==q.Cost);
            Assert.That(s.Materials==5 && s.Cash==45 && s.Sales==10 && s.Served==1);
        }

        [TestCase(1)]
        [TestCase(3)]
        public void ChoosingAnAmountOnARecommendationCommitsExactlyThatRecipe(int n)
        {
            var run=AfterFirstLoaf();
            var s=run.Store;
            var q=run.BatchOffer;
            Assert.That(q.Suggested && run.SelectPortions(q,n));
            var hand=run.BatchOffer;
            Assert.That(hand.Id==q.Id && hand.ByHand && !hand.Suggested && hand.Count==n && hand.Cost==7*n);
            Assert.That(!run.StartFromOffer(q) && s.Pinned.Id==Bread.Croissant && s.Portions==n);
            Assert.That(run.StartFromOffer(hand) && run.Pending==3 && s.Cash==45 && s.Materials==5);
            Assert.That(s.Portions==n && !s.Automatic);
        }

        [Test]
        public void AnotherGuestOrPriceCannotAcceptThePreviousGuestsRecipe()
        {
            var run=AfterFirstLoaf();
            var s=run.Store;
            var q=run.BatchOffer;
            Assert.That(q.Suggested && s.SetTag(q.Id,160) && run.BatchOffer.Count==0);
            Assert.That(!run.SelectPortions(q,1) && !run.StartFromOffer(q) && s.Pinned.Id==Bread.Cheese);
            Assert.That(s.SetTag(q.Id,90));
            var sameDemand=run.BatchOffer;
            Assert.That(sameDemand.UnitPrice==16 && sameDemand.Buyers==1 && !run.StartFromOffer(q));
            // The second visitor can spend 14, still below the 90% tag.
            Assert.That(s.SetTag(q.Id,80));
            var cheaper=run.BatchOffer;
            Assert.That(cheaper.UnitPrice==14 && cheaper.Count==2 && cheaper.Buyers==2 && !run.StartFromOffer(sameDemand));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Customer==BuyerStep.Waiting && s.LetGo());
            s.Advance(BakeryBusiness.Exit);
            Assert.That(!run.StartFromOffer(cheaper) && !run.SelectPortions(cheaper,1));
            Assert.That(run.Pending==0 && s.Cash==45 && s.Materials==5 && !s.Automatic);
        }

        [Test]
        public void APaidLoafAndAnUnpaidManualStopBothTakePriorityOverARecommendation()
        {
            var run=AfterFirstLoaf(40,2);
            var s=run.Store;
            var q=run.BatchOffer;
            Assert.That(q.Suggested && run.Queue(WorkPlace.Milk));
            Assert.That(!run.StartFromOffer(q) && !run.SelectPortions(q,2) && run.Pending==1);
            Arrive(run);
            Assert.That(run.BatchOffer.Count==0 && s.InBowl==1 && !s.Automatic);
            Assert.That(s.ReturnIngredients());
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Arrival);
            Assert.That(s.Stock(Bread.Cheese)==1 && s.Wanted==Bread.Cheese && s.CanServe && run.BatchOffer.Count==0);
            Assert.That(s.Serve() && s.Sales==20 && s.Cash==50);
        }

        [Test]
        public void AManualPickupRestoresTheUnchargedBowlAndNeverEarnsOffline()
        {
            var run=AfterFirstLoaf();
            Assert.That(run.StartFromOffer(run.BatchOffer));
            Arrive(run);
            run.Checkpoint(1700000000);
            var book=run.Store.Snapshot();
            Assert.That(book.savedMode==ShopAbsence.Off);
            Assert.That(BakeryBusiness.TryRestore(book,out var restored));
            var back=new ShopRun(restored);
            Assert.That(back.ResumeShop(1700000300) && !back.ResumeShop(1700000300));
            Assert.That(!restored.Automatic && restored.Cash==45 && restored.Materials==5 && restored.Sales==10);
            Assert.That(restored.MixResult?.Id==Bread.Croissant && restored.Portions==1 && restored.Bill==7);
            Assert.That(back.BatchOffer.Count==0 && back.Queue(WorkPlace.Board));
            Arrive(back);
            Assert.That(restored.Count==1 && restored.Cash==38 && restored.Materials==12);
        }

        [Test]
        public void AnImpossibleBowlSuggestsOnlyAUniqueKnownCorrectionWithoutEditingIt()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Milk) && run.Queue(WorkPlace.Egg));
            Assert.That(run.TryBowlFix(out var extra,out var id));
            Assert.That(extra==Ingredient.Egg && id==Bread.Cheese);
            Assert.That(run.Pending==3 && s.InBowl==0 && s.Cash==40 && s.Materials==0 && !s.Known(Bread.Pudding));
            Arrive(run);
            Assert.That(run.TryBowlFix(out extra,out id) && extra==Ingredient.Egg && id==Bread.Cheese);
            Assert.That(run.PutBack(extra) && !run.TryBowlFix(out _,out _) && s.MixResult.Id==id);
            Assert.That(s.Cash==40 && !s.Automatic);
        }

        [Test]
        public void AHiddenRecipeNeverSuppliesAnIngredientRemovalHint()
        {
            var run=Start();
            Assert.That(run.Queue(WorkPlace.Milk) && run.Queue(WorkPlace.Egg) && run.Queue(WorkPlace.Egg));
            Assert.That(run.Guide==null && !run.TryBowlFix(out _,out var id) && id==Bread.None);
            Assert.That(run.Pending==3 && !run.Store.Known(Bread.Pudding));
            Assert.That(run.PutBack(Ingredient.Egg) && !run.TryBowlFix(out _,out _));
        }

        [Test]
        public void AHandSizedOrderCannotRunOverAnAutomaticHoldOrThePantry()
        {
            var run=Start();
            var s=run.Store;
            var stale=run.BatchOffer;
            run.Automate(true);
            run.Tick(.01f);
            Assert.That(s.Automatic && !run.SelectPortions(stale,1) && !run.StartFromOffer(stale));
            Assert.That(run.SelectPortions(default,1) && run.HoldingBowl && run.Pending==0);
            for(int i=0;i<100;i++) run.Tick(.05f);
            Assert.That(s.Automatic && s.Cash==40 && run.BatchOffer.Count==0);
            Assert.That(run.Queue(WorkPlace.Milk) && run.Queue(WorkPlace.Flour));
            Arrive(run);
            Assert.That(s.Portions==1 && s.InBowl==2 && !run.HoldingBowl && s.Materials==0);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyAnExplicitRequestSchedulesTheSingleFreeLoaf(bool automatic)
        {
            var run=Start(0);
            var s=run.Store;
            run.Automate(automatic);
            for (int i=0;i<50;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(run.CanAskMill && run.Pending==0 && run.Actions==0 && s.Cash==0);
            Assert.That(!run.AskMill(s.Day+1,s.Completed) && !run.AskMill(s.Day,s.Completed+1));
            Assert.That(run.AskMill(s.Day,s.Completed) && !run.CanAskMill && !run.AskMill(s.Day,s.Completed));
            Assert.That(run.Pending==3 && s.InBowl==0 && s.Step==BakeStep.Empty && s.Portions==1);
            run.Checkpoint(1700000000);
            Assert.That(s.Snapshot().savedMode==(automatic ? ShopAbsence.ManualWork : ShopAbsence.Off));
            Arrive(run);
            Assert.That(s.Step==BakeStep.Kneading && s.Count==1 && s.Batch.Id==Bread.Cheese);
            Assert.That(s.Materials==0 && s.Cash==0 && s.Automatic==automatic && s.Snapshot().assisted);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var restored));
            Assert.That(!restored.Sample && !new ShopRun(restored).CanAskMill && restored.Reserved(Bread.Cheese)==1);
            if (!automatic) return;
            for (int i=0;i<600 && s.Completed==0;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Completed==1 && s.Served==1 && s.Cash==10 && s.Sales==10 && s.Materials==0 && !s.Sample);
        }

        [Test]
        public void InvestingAfterPickingASizeCannotHideTheLastCoinRecovery()
        {
            var run=AfterFirstLoaf();
            var s=run.Store;
            Assert.That(run.SelectPortions(run.BatchOffer,2) && run.HoldingBowl && s.Pinned.Id==Bread.Croissant);
            var before=run.BatchOffer;
            Assert.That(s.Improve(FitOut.Showcase) && s.Cash==0 && s.Sample && !s.Automatic);
            Assert.That(!run.StartFromOffer(before) && run.Pending==0 && run.BatchOffer.Count==0);
            Assert.That(run.CanAskMill,"An empty manual bowl hid mill assistance");
            Assert.That(s.Pinned.Id==Bread.Cheese && s.Portions==1 && s.Materials==5);
            Assert.That(run.AskMill(1,1) && !run.HoldingBowl && !run.AskMill(1,1));
            Arrive(run);
            Assert.That(s.Batch.Id==Bread.Cheese && s.Count==1 && s.Materials==5 && s.Cash==0);
            Assert.That(s.Snapshot().assisted && !s.Automatic && s.Goal(Bread.Croissant)==2);
        }

        [Test]
        public void AnEditedBowlOrWalkDoesNotReceiveAnotherFreeLoaf()
        {
            var run=Start(4);
            var s=run.Store;
            run.Automate(true);
            run.HoldBowl();
            Assert.That(s.Sample && !run.CanAskMill && !run.AskMill(1,0));
            run.Cancel();
            Assert.That(run.AskMill(1,0));
            run.Cancel();
            Assert.That(s.Sample && !s.Snapshot().assisted && run.AskMill(1,0));
            Assert.That(run.PutBack(Ingredient.Milk) && !run.CanAskMill);
            Arrive(run);
            Assert.That(s.InBowl==1 && s.Cash==4 && s.Sample && s.Step==BakeStep.Empty && !run.CanAskMill);
            Assert.That(!run.AskMill(1,0) && s.InBowl==1 && !s.Snapshot().assisted);
            Assert.That(!Start(5).CanAskMill);
        }

        [Test]
        public void CollectingGoldOnTheWayCannotConvertFreeIngredientsIntoAPaidBatch()
        {
            var seed=Start(0).Store;
            var book=seed.Snapshot();
            book.missionProgress=seed.Mission.Target;
            Assert.That(BakeryBusiness.TryRestore(book,out var s));
            var run=new ShopRun(s);
            run.Automate(true);
            Assert.That(run.AskMill(1,0) && s.ClaimMission(s.Mission.Id));
            int reward=s.Cash;
            Arrive(run);
            Assert.That(reward>=5 && s.Cash==reward && s.Materials==0 && !s.Snapshot().assisted);
            Assert.That(s.Step==BakeStep.Empty && s.InBowl==2 && s.MixResult.Id==Bread.Cheese && !s.Sample);
            Assert.That(!run.CanAskMill && !run.AskMill(1,0) && run.Notice!=null);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out _));
        }

        [Test]
        public void FreeLoafAtTheCounterSurvivesARealSettlementOnlyOnce()
        {
            var run=Start(0);
            var s=run.Store;
            run.Automate(true);
            Assert.That(run.AskMill(1,0));
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700000120) && s.ReturnSlip.mode==ShopAbsence.ManualWork);
            Assert.That(s.ReturnSlip.sold==0 && s.ReturnSlip.costs==0 && s.Cash==0 && !s.Snapshot().assisted);
            Assert.That(!run.ResumeShop(1700000120) && s.Cash==0 && s.Materials==0);
            Arrive(run);
            Assert.That(s.Count==1 && s.Snapshot().assisted && s.Materials==0 && !run.CanAskMill);
        }

        static ShopRun EmptyTicket(int gold=40,bool auto=true)
        {
            var run=Start(gold);
            var s=run.Store;
            Assert.That(s.SetGoal(Bread.Cheese,0));
            run.Automate(auto);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Customer==BuyerStep.Waiting && s.Wanted==Bread.Cheese && s.Goal(Bread.Cheese)==0);
            return run;
        }

        [Test]
        public void AWaitingBuyerCanReopenOneGoalWithoutPayingBeforeTheKnead()
        {
            var run=EmptyTicket();
            var s=run.Store;
            int roll=s.Goal(Bread.Croissant), time=s.VisitTime;
            Assert.That(run.CanRefillTicket && s.InspectCounter().Action==Suggestion.Goal);
            Assert.That(!run.SetTicketGoal(s.Day,s.Completed,Bread.Cheese,0));
            Assert.That(!run.SetTicketGoal(s.Day,s.Completed,Bread.Cheese,s.Capacity+1));
            Assert.That(!run.SetTicketGoal(s.Day,s.Completed,Bread.Croissant,1));
            Assert.That(!run.SetTicketGoal(s.Day+1,s.Completed,Bread.Cheese,1));
            Assert.That(!run.SetTicketGoal(s.Day,s.Completed+1,Bread.Cheese,1));
            Assert.That(run.SetTicketGoal(s.Day,s.Completed,Bread.Cheese,1));
            Assert.That(!run.CanRefillTicket && !run.SetTicketGoal(s.Day,s.Completed,Bread.Cheese,2));
            Assert.That(s.Goal(Bread.Croissant)==roll && s.MenuSelection==0 && s.Price(Bread.Cheese)==10 &&
                s.Goal(Bread.Cheese)==1 && s.Cash==40 && s.VisitTime==time && s.Materials==0 && run.Pending==0);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var copy));
            Assert.That(copy.Goal(Bread.Cheese)==1 && copy.Customer==BuyerStep.Waiting);
            for (int i=0;i<700 && s.Completed==0;i++)
            {
                s.Advance(50);
                run.Tick(.05f);
                Assert.That(!run.CanRefillTicket);
            }
            Assert.That(s.Served==1 && s.Sales==10 && s.Materials==5 && s.Cash==45);
        }

        [Test]
        public void NeitherAHeldBowlNorAnUnrelatedManualWalkIsAnOfferToChangeTargets()
        {
            var run=EmptyTicket();
            run.HoldBowl();
            Assert.That(!run.CanRefillTicket && !run.SetTicketGoal(1,0,Bread.Cheese,1));
            run=EmptyTicket();
            Assert.That(run.Prepare(Bread.Croissant) && run.ManualRoute && run.Ticket==TicketPrep.Missing);
            Assert.That(!run.CanRefillTicket && !run.SetTicketGoal(1,0,Bread.Cheese,1));
            Arrive(run);
            Assert.That(!run.CanRefillTicket && run.Store.InBowl==3 && run.Store.Cash==40);
            Assert.That(run.Store.Goal(Bread.Cheese)==0 && run.Choices(Bread.Cheese).Multiple);
        }

        [Test]
        public void TheCustomerShortcutCannotEnableAutomationRepriceOrReplaceAnOrder()
        {
            var run=EmptyTicket(auto:false);
            Assert.That(!run.SetTicketGoal(1,0,Bread.Cheese,1) && !run.Store.Automatic);
            run=EmptyTicket(0);
            Assert.That(!run.CanRefillTicket && !run.SetTicketGoal(1,0,Bread.Cheese,1));
            run=EmptyTicket();
            var s=run.Store;
            Assert.That(s.SetTag(Bread.Cheese,160));
            Assert.That(!run.CanRefillTicket && !run.SetTicketGoal(1,0,Bread.Cheese,1));
            Assert.That(s.SetTag(Bread.Cheese,100) && s.LetGo());
            Assert.That(!run.CanRefillTicket && !run.SetTicketGoal(1,0,Bread.Cheese,1));
            Assert.That(s.Goal(Bread.Cheese)==0 && s.Cash==40 && s.Sales==0);
        }

        [Test]
        public void OneTicketCanFollowEachStationWithoutStartingASecondBatch()
        {
            var run=Start();
            var s=run.Store;
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Customer==BuyerStep.Waiting && s.Wanted==Bread.Cheese);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Missing));
            Assert.That(run.Prepare(Bread.Cheese) && s.SetPortions(2));
            Assert.That(run.Ticket==TicketPrep.Picking && run.TicketStop==WorkPlace.Floor);
            Arrive(run);
            Assert.That(run.Ticket==TicketPrep.Bowl && s.Materials==0);
            void Next(WorkPlace stop)
            {
                Assert.That(run.TicketStop==stop && run.Queue(run.TicketStop),stop.ToString());
                Assert.That(run.TicketStop,Is.EqualTo(WorkPlace.Floor));
                Arrive(run);
                Assert.That(s.Materials,Is.EqualTo(10));
            }
            Next(WorkPlace.Board);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Kneading));
            s.Advance(s.Remaining);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Dough));
            Next(WorkPlace.Oven);
            Assert.That(run.Ticket==TicketPrep.Baking && run.TicketStop==WorkPlace.Floor);
            s.Advance(s.Remaining);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Ready));
            Next(WorkPlace.Oven);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Tray));
            Next(WorkPlace.Display);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Shelf));
            s.Advance(1000);
            Assert.That(s.Served==1 && s.Stock(Bread.Cheese)==1 && run.Ticket==TicketPrep.None);
        }

        [Test]
        public void AnUnrelatedPlanOrExtraFlourStillOffersTheRecipePicker()
        {
            var run=Start();
            var s=run.Store;
            s.Advance(BakeryBusiness.Visit);
            Assert.That(run.Prepare(Bread.Croissant));
            Arrive(run);
            Assert.That(run.Ticket==TicketPrep.Missing && run.Choices(Bread.Cheese).Multiple);
            Assert.That(!run.Prepare(Bread.Cheese) && s.InBowl==3 && s.Materials==0);
            Assert.That(run.Queue(WorkPlace.Board));
            Arrive(run);
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Missing));
            int bill=s.Materials;
            Assert.That(run.Prepare(Bread.Cheese));
            Assert.That(run.Ticket==TicketPrep.Reserved && run.TicketStop==WorkPlace.Floor);
            run.CancelReservation();
            Assert.That(run.Ticket==TicketPrep.Missing && s.Materials==bill && s.Batch.Id==Bread.Croissant);
        }

        [Test]
        public void ADeliveryIsCoveredEvenAfterReloadAndCannotRequestAnotherPickup()
        {
            var run=ExpansionCoreTests.Shop(2,2,0,day:1);
            var s=run.Store;
            ExpansionCoreTests.Bake(s,Bread.Cheese,1);
            s.Advance(BakeryBusiness.PickupWindow);
            var copy=new ShopRun(ExpansionCoreTests.Reload(s));
            Assert.That(copy.Ticket,Is.EqualTo(TicketPrep.Delivery));
            Assert.That(copy.TicketStop==WorkPlace.Floor && copy.Store.Reserved(Bread.Cheese)==1);
            copy.Store.Advance(copy.Store.Delivery.left+1000);
            Assert.That(copy.Store.Served==1 && copy.Store.AssistantBatches==1 &&
                copy.Store.Materials==s.Materials && copy.Store.Reserved(Bread.Cheese)==0);
        }

        [Test]
        public void TheSecondOvenCoversTheTicketWithoutRedirectingTheMainOven()
        {
            var run=ExpansionCoreTests.Shop(1,0,0,day:1);
            var s=run.Store;
            Assert.That(s.Improve(FitOut.SideOven) && run.Prepare(Bread.Croissant));
            Arrive(run);
            Assert.That(s.SetPortions(1) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven());
            run.Automate(true);
            for (int i=0;i<20 && s.SideBatch.Empty;i++) run.Tick(.05f);
            Assert.That(s.SideBatch.Pieces(Bread.Cheese),Is.GreaterThan(0));
            Assert.That(run.Ticket==TicketPrep.Baking && run.TicketStop==WorkPlace.Floor);
            Assert.That(new ShopRun(ExpansionCoreTests.Reload(s)).Ticket,Is.EqualTo(TicketPrep.Baking));
            Assert.That(s.Batch.Id==Bread.Croissant && s.Materials==7+5*s.Reserved(Bread.Cheese));
        }

        [Test]
        public void AutomaticPickupTracksTheLivePlanAndYieldsToAManualChoice()
        {
            var run=Start();
            var s=run.Store;
            s.Advance(BakeryBusiness.Visit);
            run.Automate(true);
            run.Tick(.01f);
            Assert.That(run.Ticket==TicketPrep.Picking && run.TicketStop==WorkPlace.Floor);
            Assert.That(s.SetGoal(Bread.Cheese,0));
            Assert.That(run.Ticket,Is.EqualTo(TicketPrep.Missing));
            Assert.That(s.SetGoal(Bread.Cheese,2));
            Assert.That(run.Ticket==TicketPrep.Picking && s.Materials==0);
            Assert.That(run.Prepare(Bread.Croissant) && run.ManualRoute);
            Assert.That(run.Ticket==TicketPrep.Missing && run.Choices(Bread.Cheese).Multiple);
            Arrive(run);
            Assert.That(s.InBowl==3 && s.Materials==0 && s.Cash==40);
        }

        [Test]
        public void APartiallyEditedBowlIsNotMistakenForThePaidOrCompleteOrder()
        {
            var run=Start();
            var s=run.Store;
            s.Advance(BakeryBusiness.Visit);
            Assert.That(run.Prepare(Bread.Cheese));
            Arrive(run);
            Assert.That(run.TicketStop,Is.EqualTo(WorkPlace.Board));
            Assert.That(run.PutBack(Ingredient.Milk));
            Assert.That(run.Ticket==TicketPrep.Missing && run.TicketStop==WorkPlace.Floor);
            Assert.That(run.Prepare(Bread.Cheese) && run.Pending==1 && run.Current==WorkPlace.Milk);
            Arrive(run);
            Assert.That(run.Ticket==TicketPrep.Bowl && s.Add(Ingredient.Flour));
            Assert.That(run.Ticket==TicketPrep.Missing && run.Choices(Bread.Cheese).Multiple);
            Assert.That(s.InBowl==3 && s.Materials==0);
        }

        [Test]
        public void CollectOnlyTheMissingStopsAndChargeOnceAtTheBoard()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(s.Add(Ingredient.Flour) && run.Queue(WorkPlace.Milk));
            run.Tick(.01f);
            Assert.That(run.Prepare(Bread.Croissant) && run.Prepare(Bread.Croissant));
            Assert.That(run.Cook.Active && run.Current==WorkPlace.Milk && run.Pending==2);
            Assert.That(run.Plan.Matches(new Mix(2,1,0)) && s.InBowl==1);
            Arrive(run);
            Assert.That(s.InBowl==3 && s.Materials==0 && s.MixResult.Id==Bread.Croissant);
            Assert.That(!run.Choices().Multiple && run.Queue(WorkPlace.Board));
            Assert.That(!run.Prepare(Bread.Cheese) && s.Materials==0);
            Arrive(run);
            Assert.That(s.Step==BakeStep.Kneading && s.Batch.Id==Bread.Croissant);
            Assert.That(s.Materials,Is.EqualTo(7*s.Count));
            Assert.That(s.Cash+s.Materials,Is.EqualTo(40));
        }

        [TestCase(Bread.Cheese,1)]
        [TestCase(Bread.Croissant,2)]
        public void UnansweredSurplusKeepsTheWalkAndConfirmationReturnsOnlyExcess(Bread answer,int flour)
        {
            var run=Start();
            var s=run.Store;
            Assert.That(s.Add(Ingredient.Flour) && run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Egg));
            run.Tick(.01f);
            var choices=run.Choices(Bread.Cheese);
            Assert.That(choices.Multiple && choices.Count==2 && choices.Includes(Bread.Croissant));
            Assert.That(!choices.Includes(Bread.Melon) && !choices.Includes(Bread.Pudding) &&
                !choices.Includes(Bread.Cookie) && !choices.Includes(Bread.Loaf));
            Assert.That(!run.Prepare(Bread.Cheese) && !run.Prepare(Bread.Cheese,Bread.Pudding));
            Assert.That(run.Cook.Active && run.Current==WorkPlace.Flour && run.Pending==2 &&
                s.Bowl.Matches(new Mix(1,0,0)) && s.Materials==0);
            Assert.That(run.Prepare(Bread.Cheese,answer));
            Arrive(run);
            Assert.That(s.Pinned.Id==answer && s.Bowl.Matches(new Mix(flour,1,0)));
            Assert.That(!run.Choices().Multiple && s.Cash==40);
        }

        [Test]
        public void ExtraIngredientAtTheBoardPromptsOnceAndKeepsManualQuantity()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(run.Prepare(Bread.Cheese) && s.SetPortions(1) && run.Queue(WorkPlace.Flour));
            Assert.That(run.Choices().Multiple && !run.Queue(WorkPlace.Board));
            Assert.That(run.Choices().Includes(Bread.Cheese));
            Arrive(run);
            Assert.That(run.Prepare(Bread.None,Bread.Cheese));
            Assert.That(s.InBowl==2 && s.Materials==0 && run.Pending==1);
            Assert.That(!run.Prepare(Bread.None,Bread.Cheese));
            Arrive(run);
            Assert.That(s.Batch.Id==Bread.Cheese && s.Count==1 && s.Materials==5);
        }

        [Test]
        public void AnExactSecretAndAHintRemainManualDiscoveries()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(!run.Prepare(Bread.Pudding) && !run.Prepare(Bread.Cake));
            Assert.That(s.FollowHint(Bread.Pudding));
            Assert.That(run.Queue(WorkPlace.Milk) && run.Queue(WorkPlace.Egg));
            Assert.That(!run.Choices().Multiple && !s.Known(Bread.Pudding));
            Assert.That(run.Queue(WorkPlace.Board));
            Arrive(run);
            Assert.That(s.Known(Bread.Pudding) && s.Batch.Id==Bread.Pudding);
        }

        [Test]
        public void ManualSelectionReplacesOnlyAnUnpaidAutomaticTripAndSurvivesAReceipt()
        {
            var run=Start();
            run.Automate(true);
            run.Tick(.01f);
            Assert.That(run.Current==WorkPlace.Board && !run.ManualRoute);
            Assert.That(run.Prepare(Bread.Croissant) && run.ManualRoute);
            run.Checkpoint(1700000000);
            Assert.That(run.Store.Snapshot().savedMode,Is.EqualTo(ShopAbsence.ManualWork));
            Arrive(run);
            var s=run.Store;
            Assert.That(s.InBowl==3 && s.Materials==0 && s.Automatic);
            run.Checkpoint(1700000001);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var restored));
            var cold=new ShopRun(restored);
            Assert.That(cold.ResumeShop(1700000901) && !cold.ResumeShop(1700000901));
            Assert.That(restored.Cash==40 && restored.MixResult.Id==Bread.Croissant);
            Assert.That(cold.Prepare(Bread.Croissant) && cold.Pending==0 && !cold.Choices().Multiple);
        }

        [Test]
        public void PrepareNextBowlWhileBakingWithoutReplacingAnOvenPickup()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(run.Prepare(Bread.Cheese) && run.Queue(WorkPlace.Board));
            Arrive(run);
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven() && run.Prepare(Bread.Croissant));
            Arrive(run);
            Assert.That(s.Batch.Id==Bread.Cheese && s.MixResult.Id==Bread.Croissant);
            Assert.That(run.Queue(WorkPlace.Oven) && !run.Prepare(Bread.Cheese));
            Assert.That(run.Current==WorkPlace.Oven && s.Materials==15 && s.InBowl==3);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReserveOneRecipeWithBusyPawsAndKeepThePaidTrayAndChosenCount(bool automatic)
        {
            var run=Start();
            var s=run.Store;
            Assert.That(run.Prepare(Bread.Cheese) && run.Queue(WorkPlace.Board));
            Arrive(run);
            run.Automate(automatic);
            Assert.That(run.CanReserve && run.Prepare(Bread.Cheese) && run.Prepare(Bread.Croissant));
            Assert.That(s.SetPortions(1));
            Assert.That(s.Batch.Id==Bread.Cheese && s.Count==3 && s.Materials==15 && run.Pending==0);
            if (!automatic) Assert.That(run.Queue(WorkPlace.Oven));
            for (int i=0;i<200 && s.InBowl<3;i++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(run.NextRecipe==Bread.None && s.Batch.Id==Bread.Cheese && s.Materials==15);
            Assert.That(s.MixResult==Recipe.Get(Bread.Croissant) && s.Portions==1);
        }

        [Test]
        public void CancelReservationLeavesCurrentWorkAlone()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(run.Prepare(Bread.Cheese) && run.Queue(WorkPlace.Board) && run.Queue(WorkPlace.Oven));
            for (int i=0;i<400 && s.Step!=BakeStep.Kneading;i++) run.Tick(.05f);
            Assert.That(run.Prepare(Bread.Croissant));
            run.CancelReservation();
            Assert.That(run.Current==WorkPlace.Oven && run.NextRecipe==Bread.None);
            s.Advance(s.Remaining);
            Arrive(run);
            for (int i=0;i<100;i++) run.Tick(.05f);
            Assert.That(s.Step==BakeStep.InOven && s.InBowl==0 && run.Pending==0 && s.Materials==15);
        }

        [Test]
        public void InsufficientFundsAndFullCaseDoNotConsumeIngredientsOrInterruptTheWalk()
        {
            var run=Start(6);
            Assert.That(run.Queue(WorkPlace.Milk) && !run.Prepare(Bread.Croissant));
            Assert.That(run.Pending==1 && run.Store.Cash==6 && run.Store.Pinned.Id==Bread.Cheese);
            Assert.That(run.Prepare(Bread.Cheese) && run.Store.Portions==1);
            // Fill the case before the first guest. In continuous service a sale
            // during the second bake legitimately frees a slot.
            var full=new ShopRun(new BakeryBusiness());
            var s=full.Store;
            for (int i=0;i<2;i++)
            {
                Assert.That(full.Prepare(Bread.Cheese) && s.SetPortions(3));
                Arrive(full);
                Assert.That(s.Knead());
                s.Advance(BakeryBusiness.KneadTime);
                Assert.That(s.UseOven());
                s.Advance(s.BatchTime);
                Assert.That(s.UseOven() && s.Display());
            }
            Assert.That(s.Space,Is.Zero);
            Assert.That(!full.Prepare(Bread.Croissant) && full.Pending==0 && s.Materials==30);
        }

        [Test]
        public void NoChoiceForAnUnaffordableLoafOrAPartialRecipe()
        {
            var run=Start(6);
            Assert.That(run.Queue(WorkPlace.Flour) && run.Queue(WorkPlace.Flour));
            Assert.That(!run.Choices(Bread.Cheese).Multiple && run.Prepare(Bread.Cheese));
            Arrive(run);
            Assert.That(run.Store.InBowl==2 && run.Store.Cash==6);
            var large=Start(1000,true);
            Assert.That(large.Store.SetPlan(Bread.Cake) && large.Queue(WorkPlace.Flour) &&
                large.Queue(WorkPlace.Flour) && large.Queue(WorkPlace.Milk));
            Assert.That(!large.Choices().Multiple && large.Prepare(Bread.Cake));
            Assert.That(large.Pending,Is.EqualTo(10));
        }

        [Test]
        public void AFreeCheeseSampleStillRequiresTheBoardAndCannotBeTakenTwice()
        {
            var run=Start(0);
            Assert.That(!run.Prepare(Bread.Croissant) && run.Prepare(Bread.Cheese));
            Arrive(run);
            Assert.That(run.Store.UsingSample && run.Store.Cash==0);
            Assert.That(run.Queue(WorkPlace.Board));
            Arrive(run);
            Assert.That(run.Store.Count==1 && run.Store.Materials==0 && !run.Prepare(Bread.Cheese));
        }

        [Test]
        public void EveryUnlockedRecipeAndBowlHasABoundedPlanWithoutDuplicatePickups()
        {
            int previews=0, confirmations=0;
            foreach (var r in ShopMenu.All)
            for (int f=0;f<=4;f++)
            for (int m=0;m<=3;m++)
            for (int e=0;e<=3;e++)
            {
                var run=Start(1000,true);
                for (int i=0;i<f;i++) run.Store.Add(Ingredient.Flour);
                for (int i=0;i<m;i++) run.Store.Add(Ingredient.Milk);
                for (int i=0;i<e;i++) run.Store.Add(Ingredient.Egg);
                var choices=run.Choices(r.Id);
                Assert.That(choices.Includes(r.Id) && choices.Count>=1 && choices.Count<=9);
                if (choices.Multiple) { confirmations++; Assert.That(!run.Prepare(r.Id)); }
                Assert.That(run.Prepare(r.Id,r.Id) && run.Plan.Matches(r.Ingredients));
                Assert.That(run.Pending+run.Store.InBowl,Is.LessThanOrEqualTo(10));
                Arrive(run);
                Assert.That(run.Store.MixResult==r && run.Store.Cash==1000 && !run.Choices().Multiple);
                previews++;
            }
            Assert.That(previews,Is.EqualTo(720));
            TestContext.Progress.WriteLine($"Bakery preparation bowls={previews} multiple={confirmations}");
        }
    }
}
