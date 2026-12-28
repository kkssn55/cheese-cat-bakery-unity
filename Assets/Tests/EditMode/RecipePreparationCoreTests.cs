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
