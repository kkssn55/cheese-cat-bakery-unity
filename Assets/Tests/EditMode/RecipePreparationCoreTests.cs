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

        static ShopRun ShortOrder(int tag=100,int left=6,int baked=1)
        {
            var run=AfterFirstLoaf(30+left+5*baked-10,baked,true);
            var s=run.Store;
            Assert.That(s.Improve(FitOut.Tables) && s.Cash==left);
            if (tag!=100) Assert.That(s.SetTag(Bread.Croissant,tag));
            return run;
        }

        [Test]
        public void APriceOverBudgetInvitesComparisonBeforeChangingTheTag()
        {
            var run=AfterFirstLoaf(40,1,true);
            var s=run.Store;
            Assert.That(s.SetTag(Bread.Croissant,160));
            var quote=run.BatchOffer;
            Assert.That(quote.Blocked && quote.Id==Bread.Croissant && quote.Count==0 && quote.Match==120);
            Assert.That(quote.Cost==7 && quote.UnitPrice==29 && quote.MissingGold==0 && quote.Limit==22);
            Assert.That(s.OrderPayment(quote,160)==0 && s.OrderPayment(quote,120)==22 &&
                s.OrderPayment(quote,100)==18 && s.OrderPayment(quote,61)==0);
            Assert.That(!run.StartFromOffer(quote) && run.Alternative(quote).Count==0 && !s.Automatic);
            Assert.That(s.Price(quote.Id)==29 && s.Cash==45 && s.LastSale==Bread.Cheese);
            s.Advance(BakeryBusiness.Exit+1);
            Assert.That(quote.Matches(run.BatchOffer) && s.SetTag(quote.Id,quote.Match));
            Assert.That(s.OrderPayment(quote,120)==0 && !run.PickQuotedRecipe(quote));
            var agreed=run.BatchOffer;
            Assert.That(agreed.Suggested && agreed.UnitPrice==22 && agreed.Count==1 && agreed.Cost==7);
            Assert.That(run.StartFromOffer(agreed) && run.Pending==3 && s.Materials==5 && s.Sales==10);
        }

        [Test]
        public void ExplicitManualRecipeCanBakeOneEvenIfTheWaitingGuestWouldRefuseIt()
        {
            var run=AfterFirstLoaf();
            var s=run.Store;
            Assert.That(s.SetTag(Bread.Croissant,160));
            var high=run.BatchOffer;
            Assert.That(s.SuggestedPortions(high.Id)>1 && run.PickQuotedRecipe(high));
            Assert.That(s.Pinned.Id==Bread.Croissant && s.Portions==1 && run.Pending==3);
            Assert.That(!run.PickQuotedRecipe(high) && s.Price(high.Id)==29 && !s.Automatic && s.Cash==45);
        }

        [Test]
        public void MatchingTheBudgetDoesNotRemoveAMaterialShortfall()
        {
            var run=ShortOrder(160);
            var s=run.Store;
            var quote=run.BatchOffer;
            Assert.That(quote.Blocked && quote.Match>0 && quote.MissingGold==1);
            var alt=run.Alternative(quote);
            Assert.That(alt.Count==1 && alt.Id==Bread.Cheese && alt.UnitPrice==10 && alt.Cost==5);
            Assert.That(!run.SelectPortions(quote,1) && !run.StartFromOffer(quote) && !run.PickQuotedRecipe(quote));
            Assert.That(s.SetTag(quote.Id,quote.Match) && !run.PrepareAlternative(quote,alt));
            Assert.That(run.BatchOffer.Match==0 && run.BatchOffer.MissingGold==1);
            Assert.That(s.Cash==6 && s.Materials==5 && run.Pending==0 && s.Served==1);
        }

        [Test]
        public void AnAlternativeRequiresFreshPaymentTermsAndAnIdleManualKitchen()
        {
            var run=ShortOrder();
            var s=run.Store;
            var quote=run.BatchOffer;
            var alt=run.Alternative(quote);
            Assert.That(alt.Count==1 && s.SetTag(alt.Id,90));
            Assert.That(!run.PrepareAlternative(quote,alt) && run.Alternative(quote).UnitPrice==9);
            Assert.That(s.SetTag(alt.Id,100) && run.Queue(WorkPlace.Flour));
            Assert.That(!run.PrepareAlternative(quote,alt) && run.Pending==1 && s.Cash==6);
            run=ShortOrder();
            run.Automate(true);
            Assert.That(run.Store.Automatic && !run.BatchOffer.Blocked && run.Alternative(quote).Count==0);
            Assert.That(!run.PrepareAlternative(quote,alt) && run.Store.Cash==6);
        }

        [Test]
        public void ExistingStockAndMillAssistanceTakePriorityOverAReplacementBatch()
        {
            var run=ShortOrder(baked:2);
            var s=run.Store;
            Assert.That(run.BatchOffer.MissingGold==1 && run.Alternative(run.BatchOffer).Count==0);
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit+1);
            Assert.That(s.Substitute==Bread.Cheese && s.Offer(s.Substitute) && s.Cash==16 && s.Materials==10);
            run=ShortOrder(left:4);
            Assert.That(run.Store.Sample && run.CanAskMill && !run.BatchOffer.Blocked &&
                run.Alternative(run.BatchOffer).Count==0);
        }

        [Test]
        public void AShortWalletStillMeasuresTheFlourOnTheVisibleOrder()
        {
            var run=ShortOrder();
            var s=run.Store;
            var shown=run.BatchOffer;
            Assert.That(s.Pinned.Id==Bread.Cheese && shown.Id==Bread.Croissant && shown.MissingGold==1);
            Assert.That(!run.PickIngredient(shown,WorkPlace.Egg,true) && s.Pinned.Id==Bread.Cheese);
            Assert.That(run.PickIngredient(shown,WorkPlace.Flour,true) && run.Pending==2);
            Assert.That(s.Pinned.Id==Bread.Croissant && s.Portions==1 && !s.Automatic);
            Assert.That(!run.PickIngredient(shown,WorkPlace.Milk,true) && run.Pending==2);
            Arrive(run);
            Assert.That(s.Bowl.flour==2 && s.Add(Ingredient.Milk) && s.Problem==BakeProblem.Funds);
            Assert.That(!s.Knead() && s.Cash==6 && s.Materials==5);
            Assert.That(s.ReturnOne(Ingredient.Flour) && s.MixResult.Id==Bread.Cheese && s.Knead());
            Assert.That(s.Cash==1 && s.Materials==10 && s.Served==1);
        }

        [Test]
        public void ARequestThatChangedDuringAHoldCannotPickUpAnotherRecipe()
        {
            var run=ShortOrder();
            var s=run.Store;
            var shown=run.BatchOffer;
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit+1);
            Assert.That(s.LetGo() && run.BatchOffer.Id==Bread.Cheese);
            Assert.That(!run.PickIngredient(shown,WorkPlace.Flour,true) && run.Pending==0);
            Assert.That(run.PickIngredient(run.BatchOffer,WorkPlace.Flour,false) && run.Pending==1);
            Assert.That(!s.Automatic && s.Cash==6);
        }

        [TestCase(1,0,1)]
        [TestCase(1,1,0)]
        [TestCase(2,1,0)]
        public void AReplacementReusesTheBowlWithoutSilentlyChangingIt(int flour,int milk,int pickups)
        {
            var run=ShortOrder();
            var s=run.Store;
            var order=run.BatchOffer;
            var alt=run.Alternative(order);
            int seconds=run.PreparationSeconds(alt.Id);
            Assert.That(s.Mark(order.Id) && s.SetPortions(1));
            for (int k=0;k<flour;k++) Assert.That(s.Add(Ingredient.Flour));
            if (milk==1) Assert.That(s.Add(Ingredient.Milk));
            var mix=s.Bowl;
            Assert.That(!run.PrepareAlternative(order,alt));
            order=run.BatchOffer;
            alt=run.Alternative(order);
            Assert.That(order.Blocked && order.MissingGold==1 && alt.Id==Bread.Cheese);
            Assert.That(run.PreparationSeconds(alt.Id)<=seconds && s.Bowl.Matches(mix));
            Assert.That(run.OfferSeconds(alt.Id)==run.PreparationSeconds(alt.Id)+(pickups>0 ? 10 : 8));
            Assert.That(s.Pinned.Id==Bread.Croissant && s.Cash==6 && run.Pending==0);
            Assert.That(run.PrepareAlternative(order,alt) && !run.PrepareAlternative(order,alt));
            Assert.That(run.Current==(pickups>0 ? WorkPlace.Milk : WorkPlace.Board) && run.Pending==1);
            Assert.That(s.Cash==6 && s.Bowl.flour==1 && s.Pinned.Id==Bread.Cheese);
            Arrive(run);
            if (pickups>0)
            {
                Assert.That(s.Cash==6 && s.InBowl==2 && run.Queue(WorkPlace.Board));
                Arrive(run);
            }
            Assert.That(s.Materials==10 && s.Cash==1 && s.InBowl==0 && s.Step==BakeStep.Kneading);
        }

        [Test]
        public void EditingTheMixtureInvalidatesTheOfferEvenWhenThePriceIsUnchanged()
        {
            var run=ShortOrder();
            var s=run.Store;
            Assert.That(s.Mark(Bread.Croissant) && s.SetPortions(1) && s.Add(Ingredient.Flour));
            var order=run.BatchOffer;
            var alt=run.Alternative(order);
            Assert.That(alt.Count==1 && s.Add(Ingredient.Milk));
            Assert.That(!order.Matches(run.BatchOffer) && !run.PrepareAlternative(order,alt));
            Assert.That(s.Add(Ingredient.Egg) && !run.BatchOffer.Blocked);
            Assert.That(s.Cash==6 && s.InBowl==3 && run.Pending==0);
        }

        [Test]
        public void TheOfferExpiresBeforeTheGuestLeavesIncludingTheHandOffTime()
        {
            var run=ShortOrder();
            var s=run.Store;
            var quote=run.BatchOffer;
            var alt=run.Alternative(quote);
            int seconds=run.OfferSeconds(alt.Id);
            Assert.That(seconds==run.PreparationSeconds(alt.Id)+10 && seconds<BakeryBusiness.Patience/1000);
            // The 50 ms tick that sold the first loaf may already have
            // moved the departing customer a few milliseconds into Exit.
            s.Advance(BakeryBusiness.Visit+BakeryBusiness.Patience-s.VisitTime-seconds*1000);
            Assert.That(run.OrderTimeLeft,Is.EqualTo(seconds));
            Assert.That(alt.Matches(run.Alternative(quote)));
            s.Advance(1);
            int single=run.OfferSeconds(alt.Id,true);
            Assert.That(run.OrderTimeLeft==seconds-1 && alt.Matches(run.Alternative(quote)));
            Assert.That(!run.PrepareAlternative(quote,alt) && run.Pending==0);
            s.Advance((seconds-single)*1000);
            Assert.That(run.OrderTimeLeft==single-1 && run.Alternative(quote).Count==0);
            Assert.That(!run.BakeAlternative(quote,alt) && run.Pending==0 && s.LetGo());
            Assert.That(!run.PrepareAlternative(quote,alt) && s.Cash==6 && s.Served==1);
        }

        static ShopRun OneLoaf()
        {
            var run=ShortOrder();
            var order=run.BatchOffer;
            var other=run.Alternative(order);
            Assert.That(run.BakeAlternative(order,other));
            Assert.That(!run.BakeAlternative(order,other) && !run.PrepareAlternative(order,other));
            Assert.That(!run.CanPrepare && !run.SelectPortions(default,2));
            Assert.That(run.Commission==Bread.Cheese && run.Pending==3 && run.Store.Cash==6);
            return run;
        }

        static void MoveUntil(ShopRun run,System.Func<bool> done)
        {
            for(int i=0;i<600 && !done();i++)
            {
                run.Store.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(done(),Is.True);
        }

        [Test]
        public void AnEarlyOrIrrelevantTapDoesNotAbandonThePaidOrUnpaidLoaf()
        {
            var run=OneLoaf();
            var s=run.Store;
            MoveUntil(run,()=>s.InBowl==1);
            int remaining=run.Pending;
            foreach(var wrong in new[]{WorkPlace.Oven,WorkPlace.Board,WorkPlace.Display,WorkPlace.Milk})
            {
                Assert.That(!run.Queue(wrong) && !string.IsNullOrEmpty(run.Notice));
                Assert.That(run.Pending==remaining && run.Commission==Bread.Cheese && s.Cash==6);
            }
            MoveUntil(run,()=>s.Step==BakeStep.InOven);
            Assert.That(!run.Queue(WorkPlace.Board) && !run.Queue(WorkPlace.Display));
            Assert.That(run.Commission==Bread.Cheese && s.Cash==1 && s.Materials==10);
            MoveUntil(run,()=>s.OnDisplay==1 && run.CanChangeOrder);
            Assert.That(run.Commission==Bread.None && s.Offer(Bread.Cheese) && s.Cash==11);
        }

        [Test]
        public void AOneLoafCommissionEndsOnTheShelfAndLeavesTheSaleToThePlayer()
        {
            var run=OneLoaf();
            var s=run.Store;
            int goal=s.Goal(Bread.Cheese);
            MoveUntil(run,()=>s.OnDisplay==1 && run.CanChangeOrder);
            Assert.That(run.Commission==Bread.None && s.Cash==1 && s.Materials==10);
            Assert.That(!s.Automatic && s.Goal(Bread.Cheese)==goal && s.Served==1 && s.Substitute==Bread.Cheese);
            Assert.That(s.Offer(Bread.Cheese) && s.Cash==11 && !s.Offer(Bread.Cheese));
            for(int i=0;i<120;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(run.Pending==0 && s.Step==BakeStep.Empty && s.Cash==11 && s.OnDisplay==0);
        }

        [Test]
        public void ChangedTermsOnTheWayToTheBoardKeepTheIngredientsAndTheCash()
        {
            var run=OneLoaf();
            var s=run.Store;
            MoveUntil(run,()=>run.Current==WorkPlace.Board);
            Assert.That(s.SetTag(Bread.Cheese,90));
            MoveUntil(run,()=>run.Commission==Bread.None);
            Assert.That(s.Step==BakeStep.Empty && s.InBowl==2 && s.Cash==6 && s.Materials==5);
            Assert.That(!s.Automatic && run.Pending==0 && s.Knead() && s.Cash==1);
        }

        [Test]
        public void ACustomerWhoLeftBeforeKneadingCannotAuthorizeThePurchase()
        {
            var run=OneLoaf();
            var s=run.Store;
            MoveUntil(run,()=>s.Customer==BuyerStep.Waiting);
            Assert.That(s.LetGo());
            MoveUntil(run,()=>run.Commission==Bread.None);
            Assert.That(s.Cash==6 && s.Materials==5 && s.Step==BakeStep.Empty);
        }

        [Test]
        public void TakingOverBeforePaymentLeavesNoQueuedKneadOrReservation()
        {
            var run=OneLoaf();
            MoveUntil(run,()=>run.Store.InBowl==1);
            run.TakeOver();
            run.TakeOver();
            Assert.That(run.Pending==0 && !run.Cook.Active && run.Commission==Bread.None);
            for(int i=0;i<80;i++) { run.Store.Advance(50); run.Tick(.05f); }
            Assert.That(run.Store.InBowl==1 && run.Store.Cash==6 && run.CanPrepare);
        }

        [Test]
        public void AManualInterruptionOrReloadOfPaidDoughCannotChargeForItAgain()
        {
            var run=OneLoaf();
            var s=run.Store;
            MoveUntil(run,()=>s.Step==BakeStep.Dough);
            Assert.That(s.Cash==1 && s.Materials==10 && !run.CanReserve);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var restored));
            var resume=new ShopRun(restored);
            Assert.That(resume.Commission==Bread.None && !restored.Automatic && resume.Pending==0);
            foreach(var session in new[]{run,resume})
            {
                var shop=session.Store;
                Assert.That(session.Queue(WorkPlace.Oven) && session.Commission==Bread.None);
                MoveUntil(session,()=>shop.Step==BakeStep.Ready);
                Assert.That(shop.Cash==1 && shop.Materials==10 && session.Pending==0 && !session.Cook.Active);
                Assert.That(session.Queue(WorkPlace.Oven));
                MoveUntil(session,()=>shop.Step==BakeStep.OnTray);
                Assert.That(session.Queue(WorkPlace.Display));
                MoveUntil(session,()=>shop.OnDisplay==1);
                Assert.That(shop.Cash==1 && shop.Materials==10 && shop.Offer(Bread.Cheese) && shop.Cash==11);
            }
        }

        [Test]
        public void AShorterManualOptionCanBeChosenWithoutSpendingOrChangingThePrice()
        {
            var book=Start(17,true).Store.Snapshot();
            book.day=2;
            book.ticket=book.featured=Bread.Cake;
            book.visitTime=BakeryBusiness.Visit+150;
            Assert.That(BakeryBusiness.TryRestore(book,out var s) && s.SetTag(Bread.Cake,160));
            var run=new ShopRun(s);
            var order=run.BatchOffer;
            var best=run.Alternative(order);
            var shorter=run.Alternative(order,true);
            Assert.That(order.Limit==120 && order.MissingGold==8 && order.UnitPrice==192);
            Assert.That(best.Id==Bread.Melon && best.UnitPrice-best.Cost==21);
            Assert.That(shorter.Id==Bread.Cheese && shorter.UnitPrice-shorter.Cost==6);
            Assert.That(run.OfferSeconds(best.Id)>run.OrderTimeLeft &&
                run.OfferSeconds(shorter.Id)<=run.OrderTimeLeft);
            Assert.That(!run.PrepareAlternative(order,best) && s.Cash==17 && run.Pending==0 && s.InBowl==0);
            Assert.That(run.PrepareAlternative(order,shorter) && !run.BakeAlternative(order,best));
            Assert.That(s.Cash==17 && s.Price(Bread.Cake)==192 && run.Pending==2 &&
                run.Replacement==Bread.Cheese && run.Commission==Bread.None);
        }

        [Test]
        public void TheDisplayBindsTheExactGuestAndPriceEvenWhileTheTicketIsHeld()
        {
            var run=OneLoaf();
            var s=run.Store;
            MoveUntil(run,()=>run.Replacement==Bread.Cheese && s.Step==BakeStep.InOven);
            Assert.That(run.ShelfOffer(run.BatchOffer).Count==0);
            MoveUntil(run,()=>s.OnDisplay==1 && run.CanChangeOrder);
            var order=run.BatchOffer;
            var loaf=run.ShelfOffer(order);
            Assert.That(run.Replacement==Bread.None && loaf.UnitPrice==10 && s.Cash==1);
            Assert.That(s.SetTag(Bread.Cheese,90) && !run.OfferFromShelf(order,loaf));
            var updated=run.ShelfOffer(order);
            Assert.That(updated.UnitPrice==9 && s.Cash==1 && s.OnDisplay==1 && s.Substituted==0);
            Assert.That(run.OfferFromShelf(order,updated) && !run.OfferFromShelf(order,updated));
            Assert.That(s.Cash==10 && s.Substituted==1 && s.Served==2 && s.OnDisplay==0);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var back));
            Assert.That(!new ShopRun(back).OfferFromShelf(order,updated) && back.Cash==10);
        }

        [Test]
        public void AWaitingCustomerCannotBeReplacedByTheNextBuyerUnderTheSameFinger()
        {
            var run=OneLoaf();
            var s=run.Store;
            MoveUntil(run,()=>s.OnDisplay==1 && run.CanChangeOrder);
            var quote=run.BatchOffer;
            var loaf=run.ShelfOffer(quote);
            Assert.That(loaf.Count==1 && s.LetGo() && !run.OfferFromShelf(quote,loaf));
            Assert.That(s.Served==1 && s.Cash==1 && s.OnDisplay==1 && run.Replacement==Bread.None);
        }

        [Test]
        public void EditingOrCancellingThePickupNeverTurnsIntoAnotherCharge()
        {
            var run=OneLoaf();
            Assert.That(run.PutBack(Ingredient.Milk) && run.Commission==Bread.None);
            MoveUntil(run,()=>run.CanChangeOrder);
            var s=run.Store;
            Assert.That(s.InBowl==1 && s.Bowl.flour==1 && s.Materials==5 && s.Cash==6);
            Assert.That(run.Pending==0 && !s.Automatic && run.Replacement==Bread.None);
            run=OneLoaf();
            run.Automate(true);
            Assert.That(run.Store.Automatic && run.Commission==Bread.None && run.Pending==0);
            run.Automate(false);
            Assert.That(run.Store.Cash==6 && !run.Store.Automatic);
        }

        [Test]
        public void TheOvenCannotContinueAOneLoafOrderAfterAnOffModeReload()
        {
            var run=OneLoaf();
            MoveUntil(run,()=>run.Store.Step==BakeStep.InOven);
            const long utc=2057000000;
            run.Checkpoint(utc);
            Assert.That(BakeryBusiness.TryRestore(run.Store.Snapshot(),out var saved));
            var loaded=new ShopRun(saved);
            Assert.That(loaded.ResumeShop(utc+1200) && saved.ReturnSlip.mode==ShopAbsence.Off);
            Assert.That(saved.Step==BakeStep.InOven && saved.Batch.Id==Bread.Cheese && saved.Cash==1);
            Assert.That(!loaded.ResumeShop(utc+1200) && loaded.Commission==Bread.None && saved.Materials==10);
            MoveUntil(loaded,()=>saved.Step==BakeStep.Ready);
            Assert.That(loaded.Pending==0 && saved.Served==1 && saved.Cash==1);
        }

        [Test]
        public void AReplacementWalksThroughTheRealKitchenAndChargesOnceAtKnead()
        {
            var run=ShortOrder();
            var s=run.Store;
            var quote=run.BatchOffer;
            var other=run.Alternative(quote);
            var cook=run.Cook;
            float x=cook.X, z=cook.Z, yaw=cook.Yaw;
            int estimate=run.PreparationSeconds(other.Id);
            Assert.That(run.PreparationSeconds(Bread.Cake)==0 && run.PreparationSeconds(other.Id)==estimate);
            Assert.That(!cook.Active && cook.X==x && cook.Z==z && cook.Yaw==yaw && run.Actions==0);
            Assert.That(run.PrepareAlternative(quote,other) && !run.PrepareAlternative(quote,other));
            Assert.That(run.Pending==2 && s.Cash==6 && s.Portions==1 && !s.Automatic);
            int elapsed=0;
            void Until(System.Func<bool> done)
            {
                while (!done() && elapsed<30000)
                {
                    s.Advance(50);
                    run.Tick(.05f);
                    elapsed+=50;
                }
                Assert.That(done(),$"{elapsed} ms {s.Step} {run.Pending}");
            }
            Until(()=>s.InBowl==2 && run.CanChangeOrder);
            Assert.That(s.Cash==6 && s.Materials==5 && run.Queue(WorkPlace.Board));
            Until(()=>s.Step==BakeStep.Dough);
            Assert.That(s.Cash==1 && s.Materials==10 && run.Queue(WorkPlace.Oven));
            Until(()=>s.Step==BakeStep.Ready);
            Assert.That(run.Queue(WorkPlace.Oven));
            Until(()=>s.Step==BakeStep.OnTray);
            Assert.That(run.Queue(WorkPlace.Display));
            Until(()=>s.OnDisplay==1);
            Assert.That(elapsed/1000f,Is.EqualTo(estimate).Within(1.5f));
            Assert.That(!s.CanServe && s.Substitute==other.Id && s.Served==1 && s.Cash==1);
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var loaded));
            Assert.That(loaded.Offer(other.Id) && !loaded.Offer(other.Id) && loaded.Cash==11 && loaded.Substituted==1);
            Assert.That(loaded.Sales==20 && loaded.LastPrice==10 && loaded.Materials==10 && loaded.OnDisplay==0);
            Assert.That(BakeryBusiness.TryRestore(loaded.Snapshot(),out var again));
            Assert.That(!again.Offer(other.Id) && again.Cash==11 && again.Served==2);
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

        [TestCase(BakeStep.Dough,WorkPlace.Oven,false)]
        [TestCase(BakeStep.Dough,WorkPlace.Oven,true)]
        [TestCase(BakeStep.OnTray,WorkPlace.Display,false)]
        [TestCase(BakeStep.OnTray,WorkPlace.Display,true)]
        public void AnUnavailableScoopCannotDiscardAPaidTrip(BakeStep step,WorkPlace stop,bool hold)
        {
            var run=Start();
            var s=run.Store;
            run.Automate(true);
            for (int i=0;i<600 && (s.Step!=step || run.Current!=stop);i++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(s.Step==step && run.Current==stop && !run.ManualRoute && run.Cook.Active);
            int cost=s.Materials;
            Assert.That(cost>0 && !run.PickIngredient(run.BatchOffer,WorkPlace.Flour,hold));
            Assert.That(run.Notice!=null && run.Current==stop && run.Cook.Active && !run.ManualRoute);
            Assert.That(s.Materials==cost && s.InBowl==0 && s.Automatic);
            for (int i=0;i<100 && s.Step==step;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Step!=step && s.Materials==cost && s.InBowl==0);
        }

        [Test]
        public void ResizingAnUnpaidTrayWhileAutomaticDoughTravelsKeepsBothOrders()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(s.SetPlan(Bread.Croissant));
            run.Automate(true);
            for (int i=0;i<300 && run.Current!=WorkPlace.Oven;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Step==BakeStep.Dough && run.Current==WorkPlace.Oven && s.Batch.Id==Bread.Cheese);
            Assert.That(run.Guide.Id==Bread.Croissant && run.SelectPortions(run.BatchOffer,1));
            Assert.That(s.Count==3 && s.Portions==1 && s.Materials==15 && s.Cash==25 && run.HoldingBowl);
            Assert.That(run.Current==WorkPlace.Oven && !run.ManualRoute && s.Automatic);
            for(int i=0;i<450 && s.Step!=BakeStep.Empty;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Step==BakeStep.Empty && s.Materials==15 && s.Portions==1 && run.HoldingBowl);
            Assert.That(s.Pinned.Id==Bread.Croissant && run.PickIngredient(run.BatchOffer,WorkPlace.Flour,true));
            Assert.That(run.ManualRoute && run.Pending==2 && s.Automatic);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AHandSizeInAnAutomaticShopCanBeCollectedOnceWithoutChangingTheGoal(bool fromBook)
        {
            var run=Start();
            var s=run.Store;
            run.Automate(true);
            run.Tick(.05f);
            Assert.That(run.SelectPortions(default,1) && run.HoldingBowl && s.Goal(Bread.Cheese)==3);
            var held=run.HeldPickup;
            Assert.That(held.ByHand && held.Count==1 && held.Cost==5 && run.BatchOffer.Count==0);
            Assert.That(!run.StartFromOffer(held) && run.Pending==0);
            Assert.That(fromBook ? run.Prepare(Bread.Cheese) : run.PickHeld(held));
            Assert.That(run.ManualRoute && run.Pending==2 && !run.HoldingBowl && !run.ReleaseBowl());
            Assert.That(!run.PickHeld(held) && run.Pending==2 && s.Portions==1 && s.Materials==0);
            Arrive(run);
            Assert.That(s.InBowl==2 && run.Queue(WorkPlace.Board));
            Arrive(run);
            Assert.That(s.Count==1 && s.Materials==5 && s.Cash==35 && s.Automatic && s.Goal(Bread.Cheese)==3);
        }

        [Test]
        public void ReleasingAHandSizeResumesRefillAndRejectsStaleTouches()
        {
            var run=Start();
            var s=run.Store;
            run.Automate(true);
            Assert.That(run.SelectPortions(default,2));
            var pair=run.HeldPickup;
            Assert.That(pair.Count==2 && run.SelectPortions(default,1) && !run.PickHeld(pair));
            var solo=run.HeldPickup;
            Assert.That(s.SetTag(Bread.Cheese,90) && !run.PickHeld(solo));
            var revised=run.HeldPickup;
            Assert.That(revised.Count==1 && revised.UnitPrice==9 && run.ReleaseBowl());
            Assert.That(!run.ReleaseBowl() && !run.PickHeld(revised) && !run.HoldingBowl);
            Assert.That(run.Pending==0 && s.Automatic && s.InBowl==0 && s.Cash==40);
            run.Tick(.05f);
            Assert.That(!run.ManualRoute && run.Current==WorkPlace.Board);
            Arrive(run);
            Assert.That(s.Count==3 && s.Portions==1 && s.Cash==25 && s.Materials==15);
        }

        [Test]
        public void AHandSizeBehindTheOvenNeverRepricesOrCancelsPaidWork()
        {
            var run=Start();
            var s=run.Store;
            run.Automate(true);
            for (int i=0;i<600 && run.Current!=WorkPlace.Oven;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Step==BakeStep.Dough && run.SelectPortions(default,1));
            Assert.That(run.HeldPickup.Count==0 && !run.PickHeld(default) && run.Current==WorkPlace.Oven);
            for (int i=0;i<100 && run.HeldPickup.Count==0;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Step==BakeStep.InOven && run.HeldPickup.Count==1 && run.PickHeld(run.HeldPickup));
            Assert.That(s.Step==BakeStep.InOven && s.Count==3 && s.Materials==15 && s.Portions==1);
            Assert.That(run.ManualRoute && run.Pending==2 && !run.ReleaseBowl() && s.Automatic);
        }

        [Test]
        public void AHandSizeCannotDisplaceAReservedRecipeOrResumeOverAStartedBowl()
        {
            var run=Start();
            var s=run.Store;
            run.Automate(true);
            for (int i=0;i<150 && s.Step!=BakeStep.Kneading;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Step==BakeStep.Kneading && run.Prepare(Bread.Croissant));
            Assert.That(run.SelectPortions(default,1) && !run.ReleaseBowl() && !run.PickHeld(default));
            Assert.That(run.NextRecipe==Bread.Croissant && s.Pinned.Id==Bread.Croissant);
            for (int i=0;i<350 && s.InBowl<3;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.InBowl==3 && s.Portions==1 && s.Materials==15 && !run.ReleaseBowl());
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

        [TestCase(Bread.Cheese,3,15,6)]
        [TestCase(Bread.Croissant,2,14,9)]
        public void EachRecipeShowsItsOwnTrayAndTheBoardChargesThatTrayOnce(Bread id,int count,int cost,int seconds)
        {
            var run=Start();
            var s=run.Store;
            var offer=run.BatchOffer;
            var tray=run.PreviewTray(id,id,offer);
            Assert.That(tray.Id==id && tray.Count==count && tray.Cost==cost && tray.Seconds==seconds);
            Assert.That(tray.Problem==BakeProblem.None && !tray.Sample && tray.MissingGold==0);
            Assert.That(tray.Matches(run.PreviewTray(id,id,offer)) && offer.Matches(run.BatchOffer));
            Assert.That(run.Pending==0 && s.Pinned.Id==Bread.Cheese && s.Cash==40 && s.Materials==0);
            Assert.That(id==offer.Id ? run.PickQuotedRecipe(offer) : run.Prepare(id));
            Arrive(run);
            Assert.That(s.Portions==count && s.Bill==cost && s.Materials==0 && s.Cash==40);
            Assert.That(run.Queue(WorkPlace.Board));
            Arrive(run);
            Assert.That(s.Count==count && s.Materials==cost && s.Cash==40-cost);
            Assert.That(!s.Knead() && s.Cash==40-cost && !s.Automatic);
        }

        [Test]
        public void AnAutomaticHandSizeAppliesOnlyToTheChosenBread()
        {
            var run=Start();
            var s=run.Store;
            run.Automate(true);
            run.Tick(.05f);
            var start=run.PreviewTray(Bread.Cheese,Bread.Cheese);
            Assert.That(run.SelectPortions(default,1));
            var one=run.PreviewTray(Bread.Cheese,Bread.Cheese);
            var other=run.PreviewTray(Bread.Croissant,Bread.Croissant);
            Assert.That(!one.Matches(start) && one.Count==1 && one.Cost==5 && run.HeldPickup.Count==1);
            Assert.That(other.Count==2 && other.Cost==14 && !one.Matches(other));
            Assert.That(run.HoldingBowl && run.Pending==0 && s.Materials==0 && s.Automatic);
            Assert.That(run.Prepare(Bread.Croissant) && s.Portions==other.Count && s.Goal(Bread.Cheese)==3);
            Arrive(run);
            Assert.That(s.Bill==other.Cost && s.Cash==40);
        }

        [Test]
        public void TheBowlAndAChangedRecipeHaveDifferentQuantitiesAndQuotes()
        {
            var run=Start();
            var s=run.Store;
            Assert.That(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk));
            Assert.That(run.Choices().Multiple && run.Choices(Bread.Cheese).Multiple);
            var atBoard=run.PreviewTray(Bread.None,Bread.Croissant);
            var different=run.PreviewTray(Bread.Cheese,Bread.Croissant);
            Assert.That(atBoard.Count==1 && atBoard.Cost==7 && different.Count==2 && different.Cost==14);
            Assert.That(s.Portions==1 && s.InBowl==3 && s.Materials==0 && run.Pending==0);
            Assert.That(run.Prepare(Bread.Cheese,Bread.Croissant) && s.Portions==2 && s.Bill==different.Cost);
        }

        [Test]
        public void ACardDistinguishesALessonASampleAndARealShortfall()
        {
            var run=Start(0);
            Assert.That(run.PreviewTray(Bread.Cake,Bread.Cake).Id==Bread.None);
            Assert.That(run.PreviewTray(Bread.Pudding,Bread.Pudding).Id==Bread.None);
            var gift=run.PreviewTray(Bread.Cheese,Bread.Cheese);
            var poor=run.PreviewTray(Bread.Croissant,Bread.Croissant);
            Assert.That(gift.Sample && gift.Cost==0 && gift.Count==1 && gift.Problem==BakeProblem.None);
            Assert.That(!poor.Sample && poor.MissingGold==7 && poor.Problem==BakeProblem.Funds);
            Assert.That(run.Store.Sample && run.CanAskMill && run.Store.Materials==0 && run.Pending==0);
            run=ShortOrder();
            var order=run.BatchOffer;
            var swap=run.Alternative(order);
            var blocked=run.PreviewTray(order.Id,order.Id,order);
            var possible=run.PreviewTray(swap.Id,swap.Id,swap);
            Assert.That(blocked.MissingGold==1 && blocked.Cost==7 && blocked.Problem==BakeProblem.Funds);
            Assert.That(possible.Count==1 && possible.Cost==5 && possible.Problem==BakeProblem.None);
            Assert.That(run.Store.Cash==6 && run.Store.Materials==5 && run.Pending==0);
        }

        [Test]
        public void APriceOverBudgetIsNeverPresentedAsTheBakersCost()
        {
            var run=AfterFirstLoaf(40,1,true);
            var s=run.Store;
            Assert.That(s.SetTag(Bread.Croissant,160));
            var order=run.BatchOffer;
            var tray=run.PreviewTray(Bread.Croissant,Bread.Croissant,order);
            Assert.That(order.Match>0 && order.Count==0 && tray.Count==1 && tray.Cost==7);
            Assert.That(run.PickQuotedRecipe(order));
            Arrive(run);
            Assert.That(s.Portions==1 && s.Bill==tray.Cost && s.Price(Bread.Croissant)==29 && s.Cash==45);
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
            var blocked=full.PreviewTray(Bread.Croissant,Bread.Croissant);
            Assert.That(blocked.Problem==BakeProblem.Full && s.Space==0);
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
