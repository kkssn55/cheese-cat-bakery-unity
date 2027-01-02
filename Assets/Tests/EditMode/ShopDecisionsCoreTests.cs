using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopDecisionsCoreTests
    {
        static ShopRun Open(int cash=40, int ready=0, bool automatic=true)
        {
            var b=new ShopBook { cash=cash, opening=cash };
            b.made[1]=b.stock[1]=ready;
            b.opening+=b.materials=5*ready;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            s.StartService();
            var run=new ShopRun(s);
            run.Automate(automatic);
            return run;
        }

        static MenuAlternative CompareLoaves(ShopRun run,Bread blocked=Bread.Croissant)
        {
            Assert.That(run.Store.InspectMenuItem(1<<(int)blocked,out var quote));
            Assert.That(quote.Blocked(false) && quote.Current.Buyers>0);
            Assert.That(run.TryAlternative(quote,out var option),"A usable alternative was hidden");
            Assert.That(option.Original.Equals(quote) && option.Replacement.Id!=blocked);
            Assert.That(option.Replacement.Current.Buyers,Is.Positive);
            return option;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyConfirmationCanRequestTheFreeBatchFromTheBoard(bool automatic)
        {
            var run=Open(0,0,automatic);
            var s=run.Store;
            var offer=CompareLoaves(run);
            Assert.That(offer.Mill && !offer.Paid && offer.FirstBill==0 && offer.Replacement.Id==Bread.Cheese);
            Assert.That(offer.Equals(CompareLoaves(run)) && s.Sample && s.MenuSelection==0 &&
                s.Cash==0 && run.Pending==0 && s.InBowl==0);
            Assert.That(!run.ApplyMenuChoice(default) && !run.ApplyMenuChoice(offer,2));
            Assert.That(s.Sample && run.Pending==0 && s.MenuSelection==0);
            Assert.That(run.ApplyMenuChoice(offer) && !run.ApplyMenuChoice(offer));
            Assert.That(s.MenuSelection==2 && run.Pending==3 && s.Cash==0 && s.InBowl==0);
            for (int i=0;i<200 && s.Step==BakeStep.Empty;i++) { s.Advance(50); run.Tick(.05f); }
            Assert.That(s.Snapshot().assisted && s.Step==BakeStep.Kneading && s.Count==1 && s.Materials==0);
            var saved=Check(s);
            Assert.That(!saved.Sample && !new ShopRun(saved).ApplyMenuChoice(offer) && saved.MenuSelection==2 &&
                saved.Reserved(Bread.Cheese)==1 && saved.Automatic==automatic);
            if (!automatic) return;
            for (int i=0;i<600 && s.Completed==0;i++) { s.Advance(50);run.Tick(.05f); }
            Assert.That(s.Served==1 && s.Sales==10 && s.Cash==10 && s.Materials==0 && !s.Sample);
        }

        [TestCase(0,1)]
        [TestCase(0,6)]
        [TestCase(40,6)]
        public void SellWhatIsInTheCaseBeforeBuyingAnExpansionOrStartingTheOven(int cash,int ready)
        {
            var run=Open(cash,ready);
            var s=run.Store;
            s.Advance(BakeryBusiness.Arrival);
            var offer=CompareLoaves(run);
            Assert.That(offer.OnShelf==ready && offer.Paid && !offer.Mill && offer.FirstBill==0);
            Assert.That(s.CanServe && !run.ApplyMenuChoice(offer,4) && s.MenuSelection==0);
            Assert.That(run.ApplyMenuChoice(offer) && !run.ApplyMenuChoice(offer));
            Assert.That(s.Wanted==Bread.Cheese && s.CanServe && s.OnDisplay==ready && s.Cash==cash &&
                s.Materials==5*ready && run.Pending==0 && s.Purchases==0);
            Assert.That(s.Serve() && s.Cash==cash+10 && !run.ApplyMenuChoice(offer));
            var saved=Check(s);
            Assert.That(saved.Served==1 && saved.OnDisplay==ready-1 && saved.MenuSelection==2);
        }

        [TestCase(5,true,true)]
        [TestCase(6,true,false)]
        [TestCase(6,false,false)]
        public void QuoteTheExactFirstBillWithoutGrantingAnotherGoalOrAutomaticPlay(int cash,bool auto,bool topUp)
        {
            var run=Open(cash,0,auto);
            var s=run.Store;
            Assert.That(s.SetGoal(Bread.Cheese,0));
            var offer=CompareLoaves(run);
            Assert.That(offer.FirstBill==5 && !offer.Paid && !offer.Mill && s.Cash==cash && s.MenuSelection==0);
            Assert.That(!run.ApplyMenuChoice(offer,auto ? 4 : 2) && s.MenuSelection==0);
            Assert.That(run.ApplyMenuChoice(offer,topUp ? 2 : 0) && !run.ApplyMenuChoice(offer));
            s=Check(s);
            Assert.That(s.MenuSelection==2 && s.Goal(Bread.Cheese)==(topUp ? 1 : 0) &&
                s.Automatic==auto && s.Cash==cash && s.Materials==0 && s.Purchases==0);
        }

        [Test]
        public void CountTheWorkingOvenExactlyOnceWithoutTakingTheBowl()
        {
            var run=Open(5,0,false);
            var s=run.Store;
            Assert.That(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Step==BakeStep.InOven);
            int remaining=s.Remaining;
            var offer=CompareLoaves(run);
            Assert.That(offer.Paid && !offer.Mill && offer.OnShelf==0 && offer.FirstBill==0 &&
                offer.Replacement.Supply.Ready==1);
            Assert.That(run.ApplyMenuChoice(offer));
            s=Check(s);
            Assert.That(s.Reserved(Bread.Cheese)==1 && s.Step==BakeStep.InOven && s.Remaining==remaining && s.Materials==5 &&
                s.Cash==0 && s.MenuSelection==2 && run.Pending==0);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void AStaleAlternativeNeverOverwritesTheOwnersChanges(int edit)
        {
            var run=Open(0);
            var s=run.Store;
            var offer=CompareLoaves(run);
            switch (edit)
            {
                case 0: s.Advance(1); break;
                case 1: Assert.That(s.SetTag(Bread.Cheese,160)); break;
                case 2: Assert.That(s.PostMenu(4)); break;
                case 3: Assert.That(s.SetGoal(Bread.Croissant,0)); break;
                case 4: Assert.That(run.Queue(WorkPlace.Milk)); break;
            }
            int pending=run.Pending, menu=s.MenuSelection;
            Assert.That(!run.ApplyMenuChoice(offer) && run.Pending==pending && s.MenuSelection==menu &&
                s.Sample && s.Materials==0 && s.Sales==0 && s.Cash==0);
            if (edit==1 || edit==4)
            {
                Assert.That(s.InspectMenuItem(4,out var q));
                Assert.That(!run.TryAlternative(q,out _));
            }
        }

        [Test]
        public void NeverAdvertiseAPromisedDispatchOrAnAlreadyFundedListing()
        {
            var b=Open(0,2).Store.Snapshot();
            b.floor=b.staff=b.branches=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Order(0,1) && s.SetAutoShip(0,true));
            var run=new ShopRun(s);
            Assert.That(s.InspectMenuItem(4,out var q));
            Assert.That(!run.TryAlternative(q,out _) && !run.TryAlternative(default,out _));
            Assert.That(s.SetAutoShip(0,false));
            var option=CompareLoaves(run);
            Assert.That(s.SetAutoShip(0,true) && !run.ApplyMenuChoice(option) && s.Shipped==0 && s.OnDisplay==2);
            run=Open();
            Assert.That(run.Store.InspectMenuItem(4,out q) && !run.TryAlternative(q,out _));
            run=Open(0);
            Assert.That(run.Store.InspectMenuItem(2,out q) && !run.TryAlternative(q,out _));
        }

        [TestCase(0)]
        [TestCase(6)]
        public void ThePriceTrialCanOfferAReplacementWithoutPostingTheDiscount(int stock)
        {
            var run=Open(stock==0 ? 0 : 30,stock);
            var s=run.Store;
            Assert.That(s.SetTag(Bread.Croissant,160));
            Assert.That(s.InspectMenuItem(4,out var proposed));
            Assert.That(!proposed.Blocked(false) && proposed.CanCompare && proposed.Blocked(true));
            Assert.That(run.TryAlternative(proposed,out var offer));
            Assert.That(offer.Mill==(stock==0) && s.PricePercent(Bread.Croissant)==160 && s.MenuSelection==0);
            Assert.That(run.ApplyMenuChoice(offer) && s.MenuSelection==2);
            Assert.That(s.PricePercent(Bread.Croissant)==160 && s.OnDisplay==stock && s.Sales==0);
            Assert.That(!s.PostMenuPrice(proposed) && !run.ApplyMenuChoice(offer));
        }

        [Test]
        public void OnlyTheCheaperNewMenuGetsTheConfirmedRefill()
        {
            var b=Open(25).Store.Snapshot();
            b.day=12;
            b.floor=2;
            b.equipment=7;
            b.unlocked=120;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.SetGoal(Bread.Cake,1) && s.SetGoal(Bread.Donut,0));
            var run=new ShopRun(s);
            s.Advance(BakeryBusiness.Arrival);
            var original=s.Wanted;
            var choice=CompareLoaves(run,Bread.Cake);
            Assert.That(choice.Replacement.Id==Bread.Donut && choice.FirstBill==18 && !choice.Paid && !choice.Mill);
            Assert.That(s.ManualItems(choice.Replacement.Selection)==1<<(int)Bread.Donut);
            Assert.That(!run.ApplyMenuChoice(choice,1<<(int)Bread.Cake) && s.Goal(Bread.Donut)==0);
            Assert.That(run.ApplyMenuChoice(choice,1<<(int)Bread.Donut));
            var resumed=Check(s);
            Assert.That(resumed.Goal(Bread.Cake)==1 && resumed.Goal(Bread.Donut)==1 && resumed.MenuSelection==1<<(int)Bread.Donut &&
                resumed.Wanted==original && resumed.Cash==25 && resumed.Materials==0);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void TheLastDepartureNeverConsumesTomorrowsSample(int onShelf)
        {
            var run=Open(0,onShelf);
            var s=run.Store;
            // Keep today’s stock out of the active menu through the last exit.
            Assert.That(s.PostMenu(4));
            for (int i=0;i<500 && !s.PreviewTomorrow;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow && s.Day==1);
            Assert.That(s.InspectMenuItem(4,out var q));
            Assert.That(q.Tomorrow && q.Blocked(false));
            Assert.That(run.TryAlternative(q,out var offer)==(onShelf>0));
            if (onShelf>0)
            {
                Assert.That(offer.Paid && offer.Replacement.Tomorrow && offer.OnShelf==1);
                Assert.That(run.ApplyMenuChoice(offer) && s.OnDisplay==1);
            }
            Assert.That(s.Cash==0 && s.Sales==0 && !s.Snapshot().assisted && s.Day==1 && run.Pending==0);
        }

        [Test]
        public void MenuPriceOfferIsForOneKnownOverpricedBreadOnly()
        {
            var s=Open().Store;
            int only=1<<(int)Bread.Croissant;
            Assert.That(s.InspectMenuItem(only,out var standard));
            Assert.That(!standard.CanCompare && !s.PostMenuPrice(standard));
            Assert.That(s.SetTag(Bread.Croissant,160));
            foreach (int mask in new[]{0,1,-1,1<<(int)Bread.Cake,only|2,only|1,only|1<<24})
                Assert.That(!s.InspectMenuItem(mask,out _),mask.ToString());
            Assert.That(s.InspectMenuItem(only,out var q));
            Assert.That(q.CanCompare && q.Current.Buyers==0 && q.Id==Bread.Croissant && q.Match<160 && q.Plan.Buyers>0);
            Assert.That(s.PricePercent(q.Id)==160 && s.MenuSelection==0 && s.Cash==40);
            Assert.That(!s.PostMenuPrice(default));
        }

        [TestCase(false,false)]
        [TestCase(true,false)]
        [TestCase(true,true)]
        public void PostingOnePriceAndAnOptionalGoalPreservesTheActiveOrder(bool automatic,bool replenish)
        {
            var s=Open(40,1,automatic).Store;
            const Bread id=Bread.Croissant;
            int only=1<<(int)id;
            Assert.That(s.SetTag(id,160) && s.SetGoal(id,0));
            s.Advance(BakeryBusiness.Arrival);
            var wanted=s.Wanted;
            Assert.That(wanted==Bread.Cheese);
            Assert.That(s.InspectMenuItem(only,out var q));
            Assert.That(q.Supply.Target==0 && q.Plan.Requests==s.Guests-1);
            Assert.That(!s.PostMenuPrice(q,only|2));
            Assert.That(s.MenuSelection==0 && s.PricePercent(id)==160 && s.Goal(id)==0);
            Assert.That(s.PostMenuPrice(q,replenish ? only : 0));
            Assert.That(s.MenuSelection==only && s.Price(id)==q.Price && s.PricePercent(id)==q.Match);
            Assert.That(s.Wanted==wanted && s.Cash==40 && s.Reserved(wanted)==1);
            Assert.That(s.Estimate(id,q.Match).Buyers,Is.EqualTo(q.Plan.Buyers));
            Assert.That(s.Estimate(id,q.Match+10).Buyers,Is.Zero);
            Assert.That(!s.PostMenuPrice(q));
            var restored=Check(s);
            Assert.That(restored.Goal(id)==(replenish ? 1 : 0) && restored.Price(id)==q.Price &&
                restored.MenuSelection==only && restored.Wanted==wanted && restored.Automatic==automatic);
        }

        [TestCase("time")]
        [TestCase("price")]
        [TestCase("goal")]
        [TestCase("menu")]
        [TestCase("mode")]
        public void AnOldComparisonCannotPostEitherPartOfTheBoard(string change)
        {
            var run=Open();
            var s=run.Store;
            int only=1<<(int)Bread.Croissant;
            Assert.That(s.SetTag(Bread.Croissant,160) && s.SetGoal(Bread.Croissant,0));
            Assert.That(s.InspectMenuItem(only,out var q));
            if (change=="time") s.Advance(1);
            if (change=="price") Assert.That(s.SetTag(q.Id,150));
            if (change=="goal") Assert.That(s.SetGoal(q.Id,2));
            if (change=="menu") Assert.That(s.PostMenu(2));
            if (change=="mode") run.Automate(false);
            int tag=s.PricePercent(q.Id),goal=s.Goal(q.Id),menu=s.MenuSelection;
            Assert.That(!s.PostMenuPrice(q));
            Assert.That(s.PricePercent(q.Id)==tag && s.Goal(q.Id)==goal && s.MenuSelection==menu);
        }

        [Test]
        public void MenuOfferAtClosingQuotesTomorrowWithoutAdvancingBusiness()
        {
            var s=Open(0).Store;
            int only=1<<(int)Bread.Croissant;
            for (int i=0;i<36*s.Guests && s.Completed<s.Guests;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow && s.SetTag(Bread.Croissant,160));
            Assert.That(s.InspectMenuItem(only,out var q));
            Assert.That(q.Tomorrow && q.Supply.MissingGold>0 && q.Supply.Ready==0);
            Assert.That(s.Day==1 && s.Cash==0 && s.PostMenuPrice(q));
            Assert.That(s.Day==1 && s.PreviewTomorrow);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==2 && s.Cash==0 && !s.PostMenuPrice(q));
            Assert.That(s.Estimate(q.Id,q.Match),Is.EqualTo(q.Plan));
        }

        [TestCase(0,0,true)]
        [TestCase(0,1,false)]
        [TestCase(0,6,false)]
        [TestCase(20,0,false)]
        public void PaidPiecesAndFreeDoughChangeTheFirstBakeWarning(int cash,int ready,bool sample)
        {
            var s=Open(cash,ready).Store;
            Assert.That(s.InspectMenuItem(2,out var bread));
            Assert.That(!bread.CanCompare && bread.Supply.FreeSample==sample);
            Assert.That(bread.Blocked(false)==sample && bread.Supply.Ready==ready);
            Assert.That(bread.ToPrepare(false),Is.EqualTo(Math.Max(0,bread.Current.Buyers-ready)));
            Assert.That(s.SetTag(Bread.Cheese,160));
            Assert.That(s.InspectMenuItem(2,out var lower));
            Assert.That(lower.CanCompare && !lower.Blocked(false) && lower.Blocked(true)==sample);
        }

        [TestCase(0,0)]
        [TestCase(0,6)]
        [TestCase(40,6)]
        [TestCase(40,0)]
        public void AnAcceptedPriceDoesNotPayForMissingIngredientsOrClearTheCase(int cash,int ready)
        {
            var s=Open(cash,ready).Store;
            int only=1<<(int)Bread.Croissant;
            Assert.That(s.InspectMenuItem(only,out var q));
            Assert.That(q.Current.Buyers>0 && !q.CanCompare && q.Blocked(false)==(cash==0 || ready==6));
            Assert.That(q.Supply.FreeSpace==6-ready && q.Supply.FreeSample==false);
            Assert.That((q.Supply.MissingGold>0)==(cash==0));
            Assert.That(!s.PostMenuPrice(q) && s.MenuSelection==0 && s.OnDisplay==ready && s.Cash==cash);
        }

        static BakeryBusiness AtDiscount(bool automatic=true,int pieces=2,int percent=130)
        {
            var s=Open(40,pieces,automatic).Store;
            Assert.That(s.SetTag(Bread.Cheese,percent));
            s.Advance(BakeryBusiness.Visit+400);
            Assert.That(s.Deal==10 && s.PricePercent(Bread.Cheese)==percent);
            return s;
        }

        [TestCase(false,false,1)]
        [TestCase(false,true,1)]
        [TestCase(true,false,2)]
        [TestCase(true,true,2)]
        [TestCase(false,true,4)]
        public void DiscountComparisonOnlyLooksPastTheWaitingGuest(bool auto,bool edit,int pieces)
        {
            var s=AtDiscount(auto,pieces);
            var time=s.VisitTime;
            var sample=s.RecentChange;
            Assert.That(s.CompareDeal(out var q) && s.CompareDeal(out var again) && again.Equals(q));
            Assert.That(q.Day==1 && q.Guest==0 && q.Bread==Bread.Cheese && !q.Tomorrow);
            Assert.That(q.Original==130 && q.Match==100 && q.Payment==10);
            Assert.That(q.Change.Requests==s.Demand(Bread.Cheese)-1 && q.Change.Buyers>0);
            Assert.That(q.Keep.Buyers==0 && q.Keep.Requests==q.Change.Requests);
            if (auto) Assert.That(q.Change.Covered==q.Change.Buyers);
            else Assert.That(q.Change.Covered,Is.EqualTo(Math.Min(pieces-1,q.Change.Buyers)));
            Assert.That(s.Sales==0 && s.Cash==40 && s.VisitTime==time && s.RecentChange.Equals(sample) &&
                s.Price(Bread.Cheese)==13 && s.Stock(Bread.Cheese)==pieces);
            s=Check(s);
            Assert.That(s.AcceptDeal(q,edit) && !s.AcceptDeal(q,!edit) && !s.Haggle() && !s.CompareDeal(out _));
            s=Check(s);
            Assert.That(s.Sales==q.Payment && s.Stock(Bread.Cheese)==pieces-1 && s.Cash==40+q.Payment);
            Assert.That(s.Price(Bread.Cheese)==(edit ? 10 : 13));
            Assert.That(s.Estimate(Bread.Cheese,s.PricePercent(Bread.Cheese)),
                Is.EqualTo(edit ? q.Change : q.Keep));
            if (edit)
            {
                var change=s.RecentChange;
                Assert.That(change.before==130 && change.after==100 && !change.skipTicket &&
                    change.guests==0 && change.receipts==0);
            }
            else Assert.That(s.RecentChange.guests==1 && s.RecentChange.cheaper==1);
        }

        [Test]
        public void APriceComparisonCannotStartOrCancelAnotherGuestOrOverrideAnEdit()
        {
            var s=Open(40,1).Store;
            Assert.That(!s.CompareDeal(out _) && !s.AcceptDeal(default,true));
            Assert.That(s.SetTag(Bread.Cheese,130));
            s.Advance(BakeryBusiness.Visit-1);
            Assert.That(!s.CompareDeal(out _));
            s.Advance(1);
            Assert.That(s.CompareDeal(out var q));
            Assert.That(s.SetTag(Bread.Cheese,150));
            Assert.That(!s.AcceptDeal(q,true) && !s.AcceptDeal(q,false) && s.Price(Bread.Cheese)==15);
            Assert.That(s.CompareDeal(out var next) && s.LetGo());
            Assert.That(!s.AcceptDeal(next,true) && s.Cash==40 && s.Stock(Bread.Cheese)==1);
            Check(s);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MoreCustomersCanEarnLessThanOneNegotiatedCroissant(bool edit)
        {
            // The clerk can sell one 23-gold croissant for 22, or two for 14 each.
            var b=Open(180).Store.Snapshot();
            b.staff=b.floor=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            var run=new ShopRun(s);
            run.Automate(true);
            const Bread id=Bread.Croissant;
            Assert.That(s.PostMenu(0) && s.SetTag(id,130) && s.SetGoal(id,1));
            for (int i=0;i<4000 && !(s.Wanted==id && s.Deal>0);i++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }

            s=Check(s);
            Assert.That(s.Price(id)==23 && s.CompareDeal(out _));
            Assert.That(s.CompareDeal(out var q));
            Assert.That(q.Bill,Is.EqualTo(s.CurrentBill()));
            Assert.That(q.Bill.BreadPrice==14 && q.Payment==14);
            Assert.That((q.Keep.Covered,q.Keep.CoveredReceipts,q.Keep.CoveredMaterials,q.Keep.CoveredMargin),
                Is.EqualTo((1,22,7,15)));
            Assert.That((q.Change.Covered,q.Change.CoveredReceipts,q.Change.CoveredMaterials,q.Change.CoveredMargin),
                Is.EqualTo((2,28,14,14)));
            Assert.That(q.Following.MoreSalesForLessProfit && q.Following.Advantage==MenuChoice.Neither);
            int before=s.Sales;
            Assert.That(s.AcceptDeal(q,edit) && !s.AcceptDeal(q,!edit));
            Assert.That(s.Sales-before==14 && s.Price(id)==(edit ? 14 : 23));
            Assert.That(Check(s).Estimate(id,s.PricePercent(id)),Is.EqualTo(edit ? q.Change : q.Keep));
        }

        [Test]
        public void UnmetDemandDoesNotAddToTheDiscountsDisplayedSalesOrCosts()
        {
            var s=Open(40,3,false).Store;
            Assert.That(s.PostMenu(2) && s.SetTag(Bread.Cheese,110));
            s.Advance(BakeryBusiness.Visit+100);
            Assert.That(s.CompareDeal(out var q));
            Assert.That(q.Keep.Buyers==2 && q.Change.Buyers==3);
            Assert.That(q.Change.Covered==2 && q.Change.CoveredReceipts==20 &&
                q.Change.CoveredMaterials==10 && q.Change.CoveredMargin==10);
            Assert.That(q.Following.Buyers==0 && q.Following.Margin==-2 &&
                q.Following.Advantage==MenuChoice.Keep);
            Assert.That(s.Stock(Bread.Cheese)==3 && s.Sales==0);
        }

        [Test]
        public void AChangedRefillPolicyInvalidatesAQuoteWithDifferentCoverage()
        {
            var s=AtDiscount(true,1);
            Assert.That(s.CompareDeal(out var q) && q.Change.Covered>0);
            Assert.That(s.SetGoal(Bread.Cheese,0) && !s.AcceptDeal(q,true));
            Assert.That(s.CompareDeal(out var now) && now.Change.Covered==0);
            Assert.That(s.AcceptDeal(now,true) && !s.Haggle());
            Assert.That(Check(s).Cash==50);
        }

        static BakeryBusiness WaitingForRefill(int pieces=1,bool last=false)
        {
            var s=Open(40,pieces,true).Store;
            Assert.That(s.PostMenu(2) && s.SetTag(Bread.Cheese,last ? 160 : 110) && s.SetGoal(Bread.Cheese,0));
            while (last && s.Completed<s.Guests-1)
            {
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                Assert.That(s.LetGo());
            }
            s.Advance(BakeryBusiness.Visit-s.VisitTime+100);
            return Check(s);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChangingOnlyTheRestockTargetCanReverseTheBetterPrice(bool changeTag)
        {
            var s=WaitingForRefill(3);
            const Bread id=Bread.Cheese;
            var prior=s.RecentChange;
            int clock=s.VisitTime;
            Assert.That(s.CompareDeal(out var offer));
            Assert.That(offer.CanRefill && offer.Supply.Ready==2 && offer.Following.Advantage==MenuChoice.Keep);
            Assert.That(s.CompareDealRefill(offer,1,out var next));
            Assert.That(next.First.Paid==2 && next.First.Bill==0 && next.First.Batch==0);
            Assert.That(next.After.Keep.CoveredMargin==12 && next.After.Change.CoveredMargin==15 &&
                next.After.Following.Advantage==MenuChoice.Change);
            Assert.That(s.CompareDealRefill(offer,0,out var same) && !s.ApplyDealRefill(same));
            Assert.That(s.Cash==40 && s.Sales==0 && s.Completed==0 && s.Stock(id)==3 && s.Goal(id)==0);
            Assert.That(s.ApplyDealRefill(next) && !s.ApplyDealRefill(next));
            Assert.That(s.RecentChange.Equals(prior) && s.Price(id)==11 && s.Goal(id)==1);
            Assert.That(s.VisitTime==clock && s.Cash==40 && s.Sales==0 && s.Stock(id)==3);
            Assert.That(!s.AcceptDeal(offer,changeTag));
            s=Check(s);
            Assert.That(s.CompareDeal(out var fresh) && fresh.Equals(next.After) && fresh.CanRefill);
            Assert.That(s.AcceptDeal(next.After,changeTag) && !s.AcceptDeal(next.After,!changeTag));
            Assert.That(s.Completed==1 && s.Sales==10 && s.Cash==50 && s.Goal(id)==1);
            Assert.That(s.Price(id)==(changeTag ? 10 : 11) && s.Stock(id)==2);
            Assert.That(Check(s).Estimate(id,s.PricePercent(id)),Is.EqualTo(changeTag ? next.After.Change : next.After.Keep));
        }

        [Test]
        public void TheFirstTrayUsesTheShelfAndCashAfterTheOrderNotTheLiveBook()
        {
            var s=WaitingForRefill();
            Assert.That(s.CompareDeal(out var first));
            Assert.That(s.CompareDealRefill(first,1,out var one));
            Assert.That(one.First.Paid==0 && one.First.FreeSpace==6 && one.First.Batch==1);
            Assert.That(one.First.Bill==5 && one.First.CashAfter==45);
            Assert.That(s.Stock(Bread.Cheese)==1 && s.Cash==40 && s.Space==5);
            Assert.That(s.ApplyDealRefill(one));
            Assert.That(s.CompareDealRefill(one.After,0,out var stop));
            Assert.That(stop.After.Equals(first) && stop.First.Batch==0);
            Assert.That(s.ApplyDealRefill(stop) && !s.ApplyDealRefill(stop));
            Assert.That(s.Goal(Bread.Cheese)==0 && s.Sales==0 && s.Cash==40 && s.Step==BakeStep.Empty);
            Assert.That(Check(s).CompareDeal(out var again) && again.Equals(first));
        }

        [Test]
        public void ARefillCannotReviveAnOldOrderOrTurnAutomationOn()
        {
            var s=WaitingForRefill();
            Assert.That(s.CompareDeal(out var original));
            Assert.That(!s.CompareDealRefill(original,-1,out _) && !s.CompareDealRefill(original,s.Capacity+1,out _));
            Assert.That(!s.CompareDealRefill(default,1,out _) && !s.ApplyDealRefill(default));
            Assert.That(s.CompareDealRefill(original,2,out var more));
            new ShopRun(s).Automate(false);
            Assert.That(s.CompareDeal(out var manual) && !manual.CanRefill && !s.CompareDealRefill(manual,1,out _));
            Assert.That(!s.ApplyDealRefill(more) && !s.Automatic && s.Goal(Bread.Cheese)==0);
            new ShopRun(s).Automate(true);
            Assert.That(s.SetTag(Bread.Cheese,160) && !s.ApplyDealRefill(more));
            Assert.That(s.CompareDeal(out var changed) && changed.CanRefill);
            Assert.That(s.CompareDealRefill(changed,2,out var trial));
            Assert.That(s.LetGo() && !s.ApplyDealRefill(trial));
            Assert.That(Check(s).Goal(Bread.Cheese)==0 && s.Stock(Bread.Cheese)==1 && s.Sales==0);
        }

        [Test]
        public void QuotingARefillAccountsForASharedTrayWithoutShippingAnything()
        {
            var b=Open(180,3).Store.Snapshot();
            b.floor=b.staff=b.branches=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            const Bread id=Bread.Cheese;
            Assert.That(s.PostMenu(2) && s.SetTag(id,160) && s.SetGoal(id,0));
            Assert.That(s.Order(0,1) && s.SetAutoShip(0,true));
            s.Advance(BakeryBusiness.Visit+100);
            Assert.That(s.CompareDeal(out var offer) && offer.CanRefill);
            Assert.That(s.CompareDealRefill(offer,2,out var refill));
            Assert.That(refill.First.Paid==1 && refill.First.Batch==1);
            Assert.That(s.Stock(id)==3 && s.Dispatches(0)==0 && s.Cash==180);
            Assert.That(s.ApplyDealRefill(refill) && s.Sales==0 && s.Cash==180 && s.Stock(id)==3);
            Assert.That(s.AcceptDeal(refill.After,true));
            Assert.That(s.Stock(id)==1 && s.Dispatches(0)==1 && s.Sales==offer.Payment+11);
            Assert.That(Check(s).EstimateGoal(id,2),Is.EqualTo(refill.First));
        }

        [Test]
        public void LastCustomerUsesTomorrowForBothThePriceAndTheFirstBake()
        {
            var s=WaitingForRefill(2,true);
            Assert.That(s.CompareDeal(out var last));
            Assert.That(last.Tomorrow && last.Payment==12);
            Assert.That(s.CompareDealRefill(last,2,out var next));
            Assert.That(next.After.Tomorrow && next.First.Paid==1 && next.First.Batch==1);
            Assert.That(s.Day==1 && s.Sales==0 && s.ApplyDealRefill(next) && s.Sales==0);
            Assert.That(s.AcceptDeal(next.After,true) && s.PreviewTomorrow);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==2 && s.YesterdaySales==last.Payment && s.Sales==0);
            Assert.That(s.EstimateGoal(Bread.Cheese,2),Is.EqualTo(next.First));
            Assert.That(Check(s).Estimate(Bread.Cheese,last.Match),Is.EqualTo(next.After.Change));
        }

        [Test]
        public void TheHigherBudgetAtTheWindowIsNotRoundedDownToAnOldPriceBand()
        {
            var b=Open(40,3).Store.Snapshot();
            b.dining.moreTables=true;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.PostMenu(2) && s.SetTag(Bread.Cheese,160));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Haggle());
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(s.Limit==14 && s.CompareDeal(out _));
            Assert.That(s.CompareDeal(out var q));
            Assert.That(q.Match==140 && q.Payment>=14);
            Assert.That(s.AcceptDeal(q,true) && Check(s).Price(Bread.Cheese)==14 && s.LastPrice==q.Payment);
        }

        [Test]
        public void FinalTicketForecastUsesTomorrowsOrdersWithoutRollingTheLiveClock()
        {
            var s=Open(40,2).Store;
            Assert.That(s.PostMenu(2) && s.SetTag(Bread.Cheese,160));
            while (s.Completed<s.Guests-1)
            {
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                Assert.That(s.LetGo());
            }
            s.Advance(BakeryBusiness.Visit-s.VisitTime);
            Assert.That(s.CompareDeal(out var q));
            Assert.That(q.Tomorrow && q.Keep.Requests>0 && s.Day==1 && s.Sales==0);
            Assert.That(s.AcceptDeal(q,true) && s.PreviewTomorrow && s.Day==1);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==2 && Check(s).Estimate(q.Bread,q.Match).Equals(q.Change));
        }

        [TestCase(120, true)]
        [TestCase(130, false)]
        [TestCase(160, false)]
        public void CashierCannotTurnAnyPriceIntoAGuaranteedSale(int percent,bool matches)
        {
            var b=Open(40,1).Store.Snapshot();
            b.staff=b.floor=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Cashier==0 && s.SetTag(Bread.Cheese,percent));
            var plan=s.Estimate(Bread.Cheese,percent);
            Assert.That(plan.Buyers,Is.EqualTo(s.Demand(Bread.Cheese,true)));
            Assert.That(plan.Buyers==plan.Requests,Is.EqualTo(matches));
            s.Advance(BakeryBusiness.Visit+2000);
            s=Check(s);
            Assert.That(s.ClerkSales,Is.EqualTo(matches ? 1 : 0));
            Assert.That(s.Haggle(),Is.EqualTo(!matches));
            Assert.That(s.Sales,Is.EqualTo(10));
            Assert.That(!s.Haggle() && !s.Serve() && s.PricePercent(Bread.Cheese)==percent);
            Check(s);
        }

        static BakeryBusiness Check(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var copy),Is.True,"day "+s.Day);
            Assert.That(copy.Space,Is.EqualTo(s.Space));
            Assert.That(copy.Cash,Is.EqualTo(s.Cash));
            Assert.That(copy.Report,Is.EqualTo(s.Report));
            Assert.That(copy.SideBatch,Is.EqualTo(s.SideBatch));
            return copy;
        }

        [Test]
        public void PricePreviewAndActualReceiptsUseTheSameBudgetWithoutChargingAnything()
        {
            var s=Open(40,3).Store;
            var low=s.Estimate(Bread.Cheese,70);
            var fair=s.Estimate(Bread.Cheese,100);
            var high=s.Estimate(Bread.Cheese,120);
            var premium=s.Estimate(Bread.Cheese,130);
            Assert.That((low.Requests,low.Buyers,low.Margin),Is.EqualTo((3,3,6)));
            Assert.That((fair.Buyers,fair.Receipts,fair.Margin),Is.EqualTo((3,30,15)));
            Assert.That((high.Buyers,premium.Buyers),Is.EqualTo((1,0)));
            Assert.That(s.Cash==40 && s.Sales==0 && s.Price(Bread.Cheese)==10);
            Assert.That(s.SetTag(Bread.Cheese,130));
            s.Advance(BakeryBusiness.Visit+1);
            Assert.That(s.InspectCounter().Problem==Pressure.Price && s.Deal==10 && !s.Serve());
            s.Advance(BakeryBusiness.PriceWait);
            Assert.That(s.Report.tooDear==1 && s.Missed==1 && s.Stock(Bread.Cheese)==3);
            Assert.That(Check(s).Price(Bread.Cheese)==13);
        }

        [Test]
        public void ExtendedPricesAreReversibleAndOldPresetsClearTheOverride()
        {
            var s=Open().Store;
            Assert.That(!s.SetTag(Bread.None,100) && !s.SetTag(Bread.Cake,100));
            Assert.That(!s.SetTag(Bread.Cheese,75) && !s.SetTag(Bread.Cheese,60) && !s.SetTag(Bread.Cheese,170));
            for (int p=70;p<=160;p+=10)
            {
                Assert.That(s.SetTag(Bread.Croissant,p));
                s=Check(s);
                Assert.That(s.PricePercent(Bread.Croissant)==p);
                Assert.That(s.Price(Bread.Croissant)==(18*p+50)/100);
            }
            var b=s.Snapshot();
            b.tags[2]=-10;
            Assert.That(s.PricePercent(Bread.Croissant)==160 && !BakeryBusiness.TryRestore(b,out _));
            Assert.That(s.SetPrice(Bread.Croissant,0));
            Assert.That(Check(s).Price(Bread.Croissant)==18);
        }

        [TestCase(70,7,3)]
        [TestCase(100,10,0)]
        public void TapWhileLookingHandsOverOneLoafEarlyAndNeverDiscountsOnItsOwn(int percent,int paid,int discount)
        {
            var s=Open(40,2).Store;
            Assert.That(s.SetTag(Bread.Cheese,percent) && !s.Serve());
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.InspectCounter().Action,Is.EqualTo(Suggestion.Serve));
            Assert.That(s.Serve() && !s.Serve() && !s.Haggle() && !s.Offer(Bread.Cheese));
            Assert.That(s.Report.assists==1 && s.LastPrice==paid && s.PerMinute==paid && s.Report.discounted==discount);
            Assert.That(Check(s).Report.assists==1 && s.Sold(Bread.Cheese)==1);
            s.Advance(BakeryBusiness.Exit+100);
            Assert.That(s.Completed==1 && s.Sales==paid && s.Stock(Bread.Cheese)==1);
        }

        [Test]
        public void EarlyServiceKeepsIncomingFeetInMotionAcrossReload()
        {
            var s=Open(40,2).Store;
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.Serve());
            s=Check(s);
            Assert.That(s.LineTime==BakeryBusiness.Arrival);
            s.Advance(300);
            Assert.That(Check(s).LineTime==BakeryBusiness.Arrival+300);
            s.Advance(BakeryBusiness.Exit-300);
            Assert.That(Check(s).LineTime==0);
        }

        [Test]
        public void ANewRecipeDoesNotDisplaceTodaysSignedLoaf()
        {
            var b=Open(400).Store.Snapshot();
            b.day=3;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.SuggestSpecial==Bread.Cheese && s.Recommend(Bread.Cheese));
            Assert.That(s.Learn(Bread.Melon));
            s=Check(s);
            Assert.That(s.SuggestSpecial==Bread.Cheese && s.Recommend(Bread.Cheese));
            Assert.That(s.Estimate(Bread.Cheese,100,true).Requests,Is.EqualTo(s.Demand(Bread.Cheese,false)));
        }

        [Test]
        public void SignPreviewIncludesTheNextGuestUntilATicketIsShown()
        {
            var s=Open(40,1,false).Store;
            Assert.That(s.Promote(Bread.Croissant));
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.Estimate(Bread.Cheese,100,true).Requests,Is.EqualTo(2));
            Assert.That(s.Recommend(Bread.Cheese) && s.Wanted==Bread.Croissant);
            Assert.That(s.Demand(Bread.Cheese,false),Is.EqualTo(2));
            s.Advance(BakeryBusiness.Visit-BakeryBusiness.Arrival);
            Assert.That(s.Offer(Bread.Cheese));
            Assert.That(Check(s).Customer,Is.EqualTo(BuyerStep.Leaving));
        }

        [TestCase(true,true)]
        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(false,false)]
        public void SignComparisonSurvivesReloadAndAppliesOnlyTheChosenAlternative(bool automatic,bool restore)
        {
            var s=Open(40,1,automatic).Store;
            Assert.That(s.Promote(Bread.Croissant) && s.SetPlan(Bread.Croissant));
            Assert.That(s.Recommend(Bread.Cheese) && s.Recommend(Bread.Cheese));
            Assert.That(s.CompareSpecial(out var choice));
            Assert.That((choice.Keep.Margin,choice.Plain.Margin,choice.Original.Margin),Is.EqualTo((29,26,38)));
            Assert.That(choice.Active==Bread.Cheese && choice.Previous==Bread.Croissant && choice.Automatic==automatic);
            if (!automatic) Assert.That(choice.Keep.Covered==1 && choice.Original.Covered==1);
            s=Check(s);
            Assert.That(s.CompareSpecial(out var saved) && saved.Equals(choice) && s.Target.Id==Bread.Croissant);
            var change=saved.Remove(restore);
            Assert.That(change,Is.EqualTo(choice.Remove(restore)));
            Assert.That(change.Before,Is.EqualTo(automatic ? choice.Keep.CoveredMargin : 29));
            if (!automatic) Assert.That(change.Difference,Is.EqualTo(restore ? 9 : -3));
            Assert.That(s.EndSpecial(choice,restore));
            var actual=s.EstimateBoard(s.MenuSelection);
            Assert.That(actual,Is.EqualTo(restore ? choice.Original : choice.Plain));
            Assert.That(change.Limited,Is.EqualTo(automatic && (choice.Keep.Uncovered>0 || actual.Uncovered>0)));
            Assert.That(change.Tomorrow,Is.False);
            Assert.That(change.After,Is.EqualTo(automatic ? actual.CoveredMargin : actual.Margin));
            Assert.That(s.Featured.Id==(restore ? Bread.Croissant : Bread.Cheese));
            Assert.That(s.Target.Id==Bread.Croissant && s.Special==Bread.None && s.Cash==40 && s.Sales==0);
            Assert.That(!s.EndSpecial(choice,!restore) && !Check(s).CompareSpecial(out _));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SignChoiceProtectsTheNewOrderAndTheHandsInTheBowl(bool restore)
        {
            var s=Open(40,1,false).Store;
            Assert.That(s.Promote(Bread.Croissant) && s.Add(Ingredient.Flour) && s.Recommend(Bread.Cheese));
            Assert.That(s.CompareSpecial(out var early) && early.Ticket==Bread.None);
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(!s.EndSpecial(early,restore) && s.Wanted==Bread.Cheese && s.Special==Bread.Cheese);
            Assert.That(s.CompareSpecial(out var fresh) && fresh.Ticket==Bread.Cheese);
            var bowl=s.Bowl;
            Assert.That(s.EndSpecial(fresh,restore));
            s=Check(s);
            Assert.That(s.Wanted==Bread.Cheese && s.Bowl.Equals(bowl) && s.Target.Id==Bread.Croissant);
            Assert.That(s.EstimateBoard(s.MenuSelection),Is.EqualTo(restore ? fresh.Original : fresh.Plain));
            s.Advance(BakeryBusiness.Visit-BakeryBusiness.Arrival);
            Assert.That(s.Sales==10 && s.Report.tips==0 && s.Cash==50);
            Check(s);
        }

        [Test]
        public void RemovingTheSignDoesNotTakeBackPaidTipsOrRestoreRemovedItems()
        {
            var s=Open(40,1).Store;
            Assert.That(s.Promote(Bread.Croissant) && s.Recommend(Bread.Cheese));
            Assert.That(s.CompareSpecial(out var early));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(!s.EndSpecial(early,true) && s.Sales==11);
            Assert.That(s.CompareSpecial(out var after) && s.EndSpecial(after,true));
            Assert.That(s.Report.tips==1 && s.Cash==51 && s.Sales==11);
            Assert.That(s.Recommend(Bread.Cheese) && s.PostMenu(1<<(int)Bread.Cheese));
            Assert.That(!Check(s).CompareSpecial(out _) && s.PostMenu(0) && !s.CompareSpecial(out _));
            Assert.That(s.Featured.Id==Bread.Cheese && s.Special==Bread.Cheese);
            Assert.That(s.Promote(Bread.Cheese) && s.Special==Bread.None);
            Assert.That(Check(s).Report.tips==1 && s.Sales==11);
        }

        [Test]
        public void SignComparisonExpiresOnPriceChangeOrDayRollover()
        {
            var s=Open(40,2).Store;
            Assert.That(s.Promote(Bread.Croissant) && s.Recommend(Bread.Cheese));
            Assert.That(s.CompareSpecial(out var shown));
            Assert.That(s.SetTag(Bread.Cheese,130) && !s.EndSpecial(shown,true) && s.Special==Bread.Cheese);
            for (int i=0;i<180 && !s.PreviewTomorrow;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow && !s.Recommend(Bread.Cheese) && !s.CompareSpecial(out _));
            for (int i=0;i<12 && s.Day==1;i++) s.Advance(1000);
            Assert.That(s.Day==2 && s.Special==Bread.None && !s.EndSpecial(shown,true));
            Assert.That(Check(s).Snapshot().dining.previousFeature==Bread.None);
        }

        [Test]
        public void SignHistoryIsOptionalAndMustPointToAnotherListedLoaf()
        {
            var s=Open().Store;
            Assert.That(!s.EndSpecial(default,true));
            var b=s.Snapshot();
            b.dining.previousFeature=Bread.Croissant;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            Assert.That(s.Recommend(Bread.Cheese) && !s.CompareSpecial(out _));
            b=s.Snapshot();
            Assert.That(b.dining.previousFeature==Bread.None && Check(s).Special==Bread.Cheese);
            foreach (var id in new[]{ Bread.Cheese,Bread.Cake,(Bread)999 })
            {
                b.dining.previousFeature=id;
                Assert.That(!BakeryBusiness.TryRestore(b,out _));
            }
            b.dining.previousFeature=Bread.Croissant;
            b.dining.menu=1<<(int)Bread.Cheese;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [TestCase(false,0)]
        [TestCase(false,1)]
        [TestCase(true,0)]
        [TestCase(true,1)]
        public void SignChangeUsesTheSameStockPolicyOnBothSides(bool automatic,int ready)
        {
            var s=Open(40,ready,automatic).Store;
            Assert.That(s.SetGoal(Bread.Cheese,0) && s.Promote(Bread.Croissant));
            var before=s.EstimateBoard(s.MenuSelection);
            var q=s.CompareSign(Bread.Cheese,true);
            Assert.That(q.Limited,Is.EqualTo(automatic));
            Assert.That(q.Tomorrow,Is.False);
            Assert.That(q.Before,Is.EqualTo(automatic ? before.CoveredMargin : before.Margin));
            Assert.That(s.Cash==40 && s.Sales==0 && s.Stock(Bread.Cheese)==ready && s.Special==Bread.None);
            Assert.That(Check(s).CompareSign(Bread.Cheese,true),Is.EqualTo(q));
            Assert.That(s.Recommend(Bread.Cheese));
            var after=s.EstimateBoard(s.MenuSelection);
            Assert.That(q.After,Is.EqualTo(automatic ? after.CoveredMargin : after.Margin));
            Assert.That(q.Difference,Is.EqualTo(q.After-q.Before));
            Assert.That(s.Cash==40 && s.Sales==0 && s.Stock(Bread.Cheese)==ready);
        }

        [Test]
        public void SignChangeShowsGainNoChangeAndAnUnavailableComparison()
        {
            var s=Open().Store;
            var first=s.CompareSign(Bread.Cheese,true);
            Assert.That((first.Before,first.After,first.Difference),Is.EqualTo((26,29,3)));
            Assert.That(s.Recommend(Bread.Cheese));
            Assert.That(s.CompareSign(Bread.Cheese,true).Difference,Is.Zero);
            Assert.That(s.CompareSign(Bread.Cheese,false).Difference,Is.EqualTo(-3));
            Assert.That(s.CompareSign(Bread.None,true),Is.EqualTo(default(SignImpact)));
            Assert.That(s.CompareSign(Bread.Croissant,true),Is.EqualTo(default(SignImpact)));
            Assert.That(Check(s).Cash==40 && s.Report.tips==0);
        }

        [Test]
        public void AOneGoldTipCanDisplaceTwoMoreProfitableOrders()
        {
            var s=Open().Store;
            Assert.That(s.Promote(Bread.Croissant));
            var before=s.EstimateBoard(s.MenuSelection);
            var after=s.EstimateSign(Bread.Cheese,true);
            Assert.That((before.Buyers,before.Margin,after.Buyers,after.Margin),Is.EqualTo((4,38,4,29)));
            var impact=s.CompareSign(Bread.Cheese,true);
            Assert.That((impact.Before,impact.After,impact.Difference),Is.EqualTo((38,29,-9)));
            Assert.That(s.Featured.Id==Bread.Croissant && s.Special==Bread.None && s.Wanted==Bread.Croissant);
            Assert.That(s.Target.Id==Bread.Croissant && s.Cash==40 && s.Report.tips==0);
            Assert.That(s.Recommend(Bread.Cheese));
            s=Check(s);
            Assert.That(s.EstimateBoard(s.MenuSelection),Is.EqualTo(after));
            // Removing the tip leaves cheese in the window, not the previous croissant.
            var plain=s.EstimateSign(Bread.Cheese,false);
            Assert.That(plain.Margin,Is.EqualTo(26));
            Assert.That(s.Special==Bread.Cheese && s.Promote(Bread.Cheese));
            Assert.That(s.EstimateBoard(s.MenuSelection),Is.EqualTo(plain));
        }

        [TestCase(0,100,false)]
        [TestCase(BakeryBusiness.Arrival,100,false)]
        [TestCase(BakeryBusiness.Visit,120,true)]
        [TestCase(BakeryBusiness.Visit,130,false)]
        public void SignQuoteUsesTheSameTicketsTablesAndClerkAsTheChangedBoard(int time,int tag,bool clerk)
        {
            var b=Open().Store.Snapshot();
            if (clerk) b.floor=b.staff=1;
            b.dining.moreTables=true;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Promote(Bread.Croissant) && s.SetTag(Bread.Cheese,tag));
            s.Advance(time);
            var order=s.Wanted;
            var estimate=s.EstimateSign(Bread.Cheese,true);
            Assert.That(s.Special==Bread.None && s.Wanted==order && s.Sales==0 && s.Cash==40);
            Assert.That(s.Recommend(Bread.Cheese));
            Assert.That(s.Wanted,Is.EqualTo(time>=BakeryBusiness.Arrival ? order : Bread.Cheese));
            Assert.That(estimate,Is.EqualTo(Check(s).EstimateBoard(s.MenuSelection)));
            if (tag==100) Assert.That(estimate.Cups,Is.Positive);
        }

        [Test]
        public void OnlyTodaysListedCandidateCanBeQuotedWithATip()
        {
            var s=Open().Store;
            Assert.That(s.EstimateSign(Bread.None,true),Is.EqualTo(default(MenuEstimate)));
            Assert.That(s.EstimateSign(Bread.Croissant,true),Is.EqualTo(default(MenuEstimate)));
            Assert.That(s.EstimateSign(Bread.Croissant,false).Requests,Is.Positive);
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(s.EstimateSign(Bread.Cheese,false),Is.EqualTo(default(MenuEstimate)));
            Assert.That(s.EstimateSign(Bread.Croissant,true).Requests,Is.EqualTo(s.Guests));
        }

        [Test]
        public void LastExitQuotesTomorrowsWindowWithoutAWrongDayTip()
        {
            var s=Open().Store;
            for (int i=0;i<36*s.Guests && s.Completed<s.Guests;i++) s.Advance(1000);
            Assert.That(s.PreviewTomorrow);
            var quote=s.EstimateSign(Bread.Croissant,false);
            var impact=s.CompareSign(Bread.Croissant,false);
            Assert.That(impact.Tomorrow && impact.After==(impact.Limited ? quote.CoveredMargin : quote.Margin));
            Assert.That(s.EstimateSign(Bread.Cheese,true),Is.EqualTo(default(MenuEstimate)));
            Assert.That(s.Featured.Id==Bread.Cheese && s.Day==1 && s.Special==Bread.None);
            Assert.That(s.Promote(Bread.Croissant));
            s.Advance(-s.VisitTime);
            Assert.That(s.Day,Is.EqualTo(2));
            Assert.That(Check(s).EstimateBoard(s.MenuSelection),Is.EqualTo(quote));
        }

        [Test]
        public void SpecialPaysOnlyOnTheNextSaleAndCannotBeCollectedByChangingTheSign()
        {
            var s=Open(40,2).Store;
            Assert.That(!s.Recommend(Bread.Cake) && !s.Recommend(Bread.Croissant));
            Assert.That(s.Recommend(s.SuggestSpecial) && s.Recommend(s.SuggestSpecial));
            Assert.That(s.Sales==0 && s.Estimate(Bread.Cheese,100,true).Receipts==33);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Sales==11 && s.Report.tips==1 && s.LastPrice==11);
            s=Check(s);
            Assert.That(s.Promote(Bread.Croissant) && s.Special==Bread.None && s.Sales==11);
            while (s.Day==1) s.Advance(1000);
            Assert.That(s.Yesterday.tips==1 && s.Report.tips==0 && s.SuggestSpecial==Bread.Croissant);
            Assert.That(Check(s).Yesterday.tips==1);
        }

        [Test]
        public void AFullWalletNeverOverflowsFromATip()
        {
            var s=Open(999999989,1).Store;
            Assert.That(s.Recommend(Bread.Cheese));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Sales==10 && s.Cash==999999999 && s.Report.tips==0);
            Check(s);
        }

        [Test]
        public void ExactMinuteIncludesActualServiceOnlyAndExpiresOnTheBoundary()
        {
            var s=Open(40,1).Store;
            Assert.That(s.Improve(FitOut.Tables) && s.PerMinute==0);
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.PerMinute==10);
            s.Advance(59999);
            Assert.That(s.PerMinute==10 && Check(s).PerMinute==0);
            s.Advance(1);
            Assert.That(s.PerMinute==0);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            Assert.That(s.PerMinute==-15);
        }

        [Test]
        public void ASeatedShopKeepsItsLastTicketAndAddsTwoGuestsOnlyTomorrow()
        {
            var s=Open(45).Store;
            int original=s.Guests;
            Assert.That(s.NextProject,Is.EqualTo(FitOut.Tables));
            Assert.That(s.Tables==2 && s.Improve(FitOut.Tables) && !s.Improve(FitOut.Tables));
            Assert.That(s.Tables==4 && s.Cash==15 && s.Guests==original && s.Purchases==30);
            s=Check(s);
            while (s.Day==1) s.Advance(1000);
            Assert.That(s.Guests==9 && Check(s).TableGuests==2 && s.NextProject==FitOut.Floor);
        }

        [Test]
        public void CalendarTracksOnePlanWithoutReservingMoneyOrChangingTheQueue()
        {
            var s=Open(40).Store;
            var first=s.InspectCounter();
            Assert.That(s.TrackedProject,Is.Null);
            Assert.That(s.TrackProject(FitOut.Showcase) && s.Project(FitOut.Showcase).Shortfall==5);
            Assert.That(!s.Improve(FitOut.Showcase) && !s.TrackProject(FitOut.Staff) &&
                !s.TrackProject(FitOut.SideOven) && !s.TrackProject((FitOut)(-1)) && !s.TrackProject((FitOut)8));
            s=Check(s);
            Assert.That(s.NextProject==FitOut.Tables && s.InspectCounter().Project==FitOut.Showcase &&
                s.InspectCounter().Action==first.Action && s.InspectCounter().Problem==first.Problem);
            Assert.That(s.Cash==40 && s.Purchases==0 && s.Improve(FitOut.Tables));
            s=Check(s);
            Assert.That(!s.TrackProject(FitOut.Tables) && s.TrackedProject==FitOut.Showcase &&
                s.Project(FitOut.Showcase).Shortfall==35 && s.Cash==10);
            Assert.That(s.TrackProject(null) && Check(s).InspectCounter().Project==FitOut.Floor);
        }

        [Test]
        public void CompletingOneTierReleasesThatPinAndALaterTierCanBeSavedForToday()
        {
            var s=Open(520).Store;
            Assert.That(s.TrackProject(FitOut.Showcase) && s.Improve(FitOut.Showcase) &&
                !s.TrackedProject.HasValue && !s.CanTrack(FitOut.Showcase));
            Assert.That(s.TrackProject(FitOut.Floor) && s.Improve(FitOut.Floor) && !s.TrackedProject.HasValue);
            Assert.That(s.TrackProject(FitOut.Floor) && !s.Improve(FitOut.Floor) &&
                s.Project(FitOut.Floor).Shortfall==0 && !s.Project(FitOut.Floor).Ready);
            s=Check(s);
            while (s.Day==1) s.Advance(1000);
            Assert.That(s.InspectCounter().Project==FitOut.Floor && s.Improve(FitOut.Floor));
            Assert.That(Check(s).TrackedProject,Is.Null);
            Assert.That(!s.TrackProject(FitOut.Floor) && s.TrackProject(FitOut.Staff));
            Assert.That(Check(s).Cash==95);
        }

        [Test]
        public void ReturnCanFundAnInvestmentButCannotBuyItOrPayTwice()
        {
            const long utc=1785000000;
            var run=Open();
            Assert.That(run.Store.TrackProject(FitOut.Showcase));
            run.Checkpoint(utc);
            var returned=new ShopRun(Check(run.Store));
            Assert.That(returned.ResumeShop(utc+BakeryBusiness.OfflineCap));
            var s=returned.Store;
            Assert.That(s.Cash>45 && s.ReturnSlip.Pending && s.ReturnSlip.Net==s.Cash-40 &&
                !s.Owns(FitOut.Showcase) && s.TrackedProject==FitOut.Showcase);
            returned=new ShopRun(Check(s));
            Assert.That(!returned.ResumeShop(utc+BakeryBusiness.OfflineCap) && returned.Store.Cash==s.Cash &&
                returned.Store.TrackedProject==FitOut.Showcase && returned.Store.Purchases==0);
        }

        [Test]
        public void ShelfComparisonIsOnlyTheTicketsOnTheCounter()
        {
            var s=Open(47,3,false).Store;
            Assert.That(s.Cash==47 && s.ShelfValue==30);
            Assert.That(s.TrackProject(FitOut.Mixer) && s.SetTag(Bread.Cheese,130));
            Assert.That(s.ShelfValue==39 && s.Project(FitOut.Mixer).Shortfall==43 &&
                s.Cash==47 && s.Sales==0 && s.PerMinute==0);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            Assert.That(s.ShelfValue==39 && s.Cash==32 && !s.Project(FitOut.Mixer).Ready);
            Assert.That(Check(s).ShelfValue==39);
        }

        [TestCase(int.MinValue)]
        [TestCase(-1)]
        [TestCase(9)]
        [TestCase(int.MaxValue)]
        [TestCase(1+(int)FitOut.Staff)]
        [TestCase(1+(int)FitOut.SideOven)]
        public void ImpossibleCalendarTargetsCannotCreateAnInvalidQuote(int value)
        {
            var b=Open().Store.Snapshot();
            b.investment=value;
            Assert.That(BakeryBusiness.TryRestore(b,out _),Is.False);
            b.investment=0;
            Assert.That(BakeryBusiness.TryRestore(b,out var s) && s.TrackedProject==null);
        }

        [TestCase(299,1,0)]
        [TestCase(300,0,11)]
        [TestCase(310,0,1)]
        [TestCase(311,0,0)]
        [TestCase(999999999,0,0)]
        public void LessonRevenueIsNotCashAndBreakEvenRoundsUp(int gold,int missing,int first)
        {
            var s=Open(gold).Store;
            var recipe=Recipe.Get(Bread.Melon);
            var q=s.EstimateLesson(recipe);
            Assert.That(q.Tuition==300 && q.Remaining==gold-300 && q.Price==30);
            Assert.That(q.Shortfall==missing && q.FirstBill==11 && q.FirstBatchGap==first);
            Assert.That(q.Ingredients==11 && q.Margin==19 && q.Pieces==16);
            Assert.That((q.Pieces-1)*q.Margin<q.Tuition && q.Pieces*q.Margin>=q.Tuition);
            Assert.That(s.EstimateLesson(recipe).Equals(q) && s.Cash==gold && s.Purchases==0);
            Assert.That(s.Learn(Bread.Melon),Is.EqualTo(missing==0));
            Assert.That(s.Cash==gold-s.Purchases && s.Cash==(missing==0 ? q.Remaining : gold));
            var after=ExpansionCoreTests.Reload(s);
            Assert.That(!after.Learn(Bread.Melon) && after.Cash==s.Cash);
            Assert.That(after.EstimateLesson(recipe).Tuition,Is.EqualTo(missing==0 ? 0 : 300));
        }

        [TestCase(Bread.Melon,300,11,16)]
        [TestCase(Bread.Baguette,1200,12,34)]
        [TestCase(Bread.Donut,4000,20,73)]
        [TestCase(Bread.Cake,12000,29,132)]
        public void LessonEstimateUsesTheRecipeAndNeverUnlocksASecret(Bread bread,int tuition,int firstBill,int pieces)
        {
            var s=Open(tuition).Store;
            var q=s.EstimateLesson(Recipe.Get(bread));
            Assert.That(q.FirstBatchGap==firstBill && q.Tuition==tuition && q.Pieces==pieces);
            Assert.That(s.EstimateLesson(Recipe.Get(Bread.Cheese)).Tuition,Is.Zero);
            Assert.That(s.EstimateLesson(Recipe.Get(Bread.Pudding)).Tuition,Is.Zero);
            Assert.That(s.EstimateLesson(null).Tuition,Is.Zero);
            Assert.That(!s.Available(bread) && s.Cash==tuition && !s.Known(Bread.Pudding));
        }

        [Test]
        public void AHelperCanMakeTheFirstLoafAffordableButCannotPayForTheLesson()
        {
            var s=ExpansionCoreTests.Shop(1,1,0,310,1).Store;
            Assert.That(s.Assign(0,Duty.Pantry));
            var r=Recipe.Get(Bread.Melon);
            var q=s.EstimateLesson(r);
            Assert.That(q.Ingredients==11 && q.FirstBill==10 && q.FirstBatchGap==0 && q.Pieces==16);
            Assert.That(s.Learn(Bread.Melon) && s.Cash==s.BatchCost(r,1));
            Assert.That(ExpansionCoreTests.Reload(s).Cash,Is.EqualTo(10));
        }

        [TestCase(300,false)]
        [TestCase(309,true)]
        [TestCase(350,true)]
        public void LessonNearCloseChargesOnceBeforePayrollAndTomorrowsFlour(int gold,bool hire)
        {
            var s=LastExit(gold,hire);
            var r=Recipe.Get(Bread.Melon);
            var q=s.EstimateLesson(r);
            Assert.That(q.Price==30 && q.Ingredients==9 && q.Margin==21 && q.Pieces==15);
            Assert.That(s.Day==1 && s.Cash==gold && !s.Available(r.Id) && s.Purchases==0);
            Assert.That(q.Equals(ExpansionCoreTests.Reload(s).EstimateLesson(r)));
            Assert.That(s.Learn(r.Id) && s.Cash==gold-300);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==2 && q.Available==s.Cash && q.Wages==s.YesterdayWages);
            Assert.That(q.FirstBatchGap,Is.EqualTo(Math.Max(0,s.BatchCost(r,1)-s.Cash)));
            Assert.That(!s.Learn(r.Id) && s.Cash==q.Available);
        }

        static BakeryBusiness LastExit(int gold=34,bool hire=false)
        {
            var b=Open(gold,0,false).Store.Snapshot();
            if (hire) b.floor=b.staff=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            for (int i=0;i<5000 && !s.PreviewTomorrow;i++) s.Advance(100);
            Assert.That(s.PreviewTomorrow && s.Day==1 && s.Cash==gold);
            return s;
        }

        [TestCase(30)]
        [TestCase(31)]
        [TestCase(33)]
        [TestCase(34)]
        [TestCase(100)]
        public void LastExitDoesNotTreatTomorrowAsAnEmptyQueue(int gold)
        {
            var s=LastExit(gold);
            int wait=s.VisitTime;
            Assert.That(s.NextPiece(),Is.EqualTo((Bread.Cheese,4)));
            var q=s.BudgetFor(FitOut.Tables);
            Assert.That(q.Tomorrow && q.Offer.Ready && q.Offer.Balance==gold-30 &&
                q.Missing==Math.Max(0,34-gold) && q.Wages==0 && q.Bread==Bread.Cheese);
            Assert.That(s.Day==1 && s.VisitTime==wait && s.Purchases==0 && s.Tables==2 && s.Cash==gold);
            s=Check(s);
            Assert.That(s.BudgetFor(FitOut.Tables),Is.EqualTo(q));
            Assert.That(s.Improve(FitOut.Tables) && s.Advance(-wait) && s.Day==2);
            Assert.That((s.NextPiece(),s.Cash),Is.EqualTo(((q.Bread,q.Ingredient),q.Available)));
            Assert.That(s.Guests>5 && !s.PreviewTomorrow);
            Check(s);
        }

        [TestCase(30)]
        [TestCase(31)]
        [TestCase(35)]
        [TestCase(70)]
        public void WagesAtTheLastExitUseOnlyTheCashLeftAfterPaying(int gold)
        {
            var s=LastExit(gold,true);
            int due=s.WageBill;
            Assert.That(due,Is.GreaterThan(5));
            var q=s.BudgetFor(FitOut.Tables);
            Assert.That(q.Wages==Math.Min(due,gold-30) && q.Available==gold-30-q.Wages &&
                q.Missing==Math.Max(0,q.Ingredient-q.Available));
            Assert.That(s.PreviewTomorrow && s.Cash==gold && s.WageBill==due && s.YesterdayWages==0);
            Assert.That(s.Improve(FitOut.Tables) && s.Advance(-s.VisitTime));
            Assert.That((s.Cash,s.YesterdayWages,s.NextPiece()),
                Is.EqualTo((q.Available,q.Wages,(q.Bread,q.Ingredient))));
            Check(s);
        }

        [Test]
        public void AnUnaffordableQuotationNeverShowsASpuriousIngredientWarning()
        {
            var s=LastExit(18);
            var q=s.BudgetFor(FitOut.Tables);
            Assert.That(!q.Offer.Ready && q.Offer.Shortfall==12 && q.Missing==0 && q.Tomorrow);
            Assert.Throws<ArgumentOutOfRangeException>(()=>s.BudgetFor((FitOut)int.MaxValue));
            Assert.That(Check(s).Day==1 && s.Cash==18);
        }

        [TestCase(7,false)]
        [TestCase(19,false)]
        [TestCase(20,false)]
        [TestCase(20,true)]
        [TestCase(24,true)]
        [TestCase(29,false)]
        [TestCase(30,true)]
        [TestCase(34,false)]
        [TestCase(36,true)]
        public void OneTicketCanPayForTablesAndStillLeaveIngredientsShort(int gold,bool discount)
        {
            var s=Open(gold,1,false).Store;
            Assert.That(s.TrackProject(FitOut.Tables));
            if (discount) Assert.That(s.SetTag(Bread.Cheese,130));
            Assert.That(!s.SaleBeforeProject(FitOut.Tables,out _));
            s.Advance(discount ? BakeryBusiness.Visit : BakeryBusiness.Arrival);
            int waiting=s.VisitTime;
            var receipt=s.Report;
            var sample=s.RecentChange;
            Assert.That(s.SaleBeforeProject(FitOut.Tables,out var q));
            Assert.That(q.Ticket==10 && q.TagPrice==(discount ? 13 : 10));
            Assert.That(q.Discount==discount && q.Counter==10 && q.Outlet==0 && q.Milk==0 && q.Net==10);
            Assert.That(q.After.Offer.Ready==(gold>=20) && q.After.Offer.Shortfall==Math.Max(0,20-gold) &&
                q.After.Missing==(gold>=20 ? Math.Max(27-gold,0) : 0));
            Assert.That(s.Cash==gold && s.Stock(Bread.Cheese)==1 && s.Sales==0 && s.VisitTime==waiting &&
                s.Report.Equals(receipt) && s.RecentChange.Equals(sample) && s.PerMinute==0);
            s=Check(s);
            Assert.That(s.SaleBeforeProject(FitOut.Tables,out var same) && same.Equals(q));
            Assert.That(s.SellBeforeProject(q) && !s.SellBeforeProject(q));
            Assert.That(s.BudgetFor(FitOut.Tables),Is.EqualTo(q.After));
            Assert.That(s.Cash==gold+10 && s.Sales==10 && s.Stock(Bread.Cheese)==0 &&
                s.Purchases==0 && s.TrackedProject==FitOut.Tables && s.PerMinute==10 && !s.Owns(FitOut.Tables));
            Assert.That(s.Report.assists==(discount ? 0 : 1) && s.PricePercent(Bread.Cheese)==(discount ? 130 : 100));
            s=Check(s);
            Assert.That(!s.SellBeforeProject(q) && s.Improve(FitOut.Tables)==(gold>=20));
            Assert.That(Check(s).Cash==gold+10-(gold>=20 ? 30 : 0));
        }

        [Test]
        public void LastTicketQuotesNewOrdersAndLeavesTomorrowUnspent()
        {
            var s=Open(20,1,false).Store;
            Assert.That(s.PostMenu(2) && s.SetTag(Bread.Cheese,160));
            while (s.Completed<s.Guests-1)
            {
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                Assert.That(s.LetGo());
            }
            Assert.That(s.SetTag(Bread.Cheese,100));
            s.Advance(BakeryBusiness.Arrival-s.VisitTime);
            Assert.That(s.SaleBeforeProject(FitOut.Tables,out var q));
            Assert.That(q.Net==10 && q.After.Tomorrow && q.After.Offer.Ready && q.After.Available==0 &&
                q.After.Missing==4 && q.After.Bread==Bread.Cheese && s.Cash==20 && !s.PreviewTomorrow);
            s=Check(s);
            Assert.That(s.SellBeforeProject(q) && !s.SellBeforeProject(q) && s.Tables==2 &&
                s.Cash==30 && s.Day==1 && s.PreviewTomorrow && s.Purchases==0);
            Assert.That(s.Improve(FitOut.Tables));
            s.Advance(-s.VisitTime);
            Assert.That(Check(s).Day==2 && s.Tables==4 && s.Cash==0 && s.NextPiece()==(Bread.Cheese,4));
        }

        [Test]
        public void ASecondExpansionStillHasToWaitAfterThisSale()
        {
            var s=Open(129,1,false).Store;
            Assert.That(s.Improve(FitOut.Floor));
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.CanServe && s.Cash==9 && s.Expanded && s.WaitingForDay(FitOut.Staff));
            Assert.That(!s.SaleBeforeProject(FitOut.Staff,out _) && s.SaleBeforeProject(FitOut.Tables,out _));
            Assert.That(s.Cash==9 && s.OnDisplay==1 && Check(s).Sales==0);
        }

        static BakeryBusiness WindowTill(bool send,bool set,bool special,int pieces=3)
        {
            var b=Open(23,pieces).Store.Snapshot();
            b.floor=b.staff=b.branches=1;
            b.dining.moreTables=true;
            b.dining.breadOnly=!set;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Order(0,1) && s.SetAutoShip(0,send) && s.TrackProject(FitOut.Showcase));
            if (special) Assert.That(s.Recommend(Bread.Cheese));
            s.Advance(BakeryBusiness.Arrival);
            return s;
        }

        [TestCase(false,false,false)]
        [TestCase(false,true,false)]
        [TestCase(false,true,true)]
        [TestCase(true,false,true)]
        [TestCase(true,true,false)]
        [TestCase(true,true,true)]
        public void QuoteIncludesOneSetOneTipAndOnlyTheDispatchThatCanLeave(bool send,bool milk,bool sign)
        {
            var s=WindowTill(send,milk,sign);
            int materials=s.Materials;
            int pay=10+(milk ? 4 : 0)+(sign ? 1 : 0),branch=send ? 11 : 0, cost=milk ? s.MilkCost : 0;
            Assert.That(s.SaleBeforeProject(FitOut.Showcase,out var q) && !q.Discount);
            Assert.That(q.Ticket==10 && q.TagPrice==10 && q.Tips==(sign ? 1 : 0) && q.Drink==(milk ? 4 : 0));
            Assert.That((q.Counter,q.Outlet,q.Milk),Is.EqualTo((pay,branch,cost)));
            Assert.That(s.Cash==23 && s.Sales==0 && s.Shipped==0 && s.Report.AllTips==0 &&
                s.Materials==materials && s.Stock(Bread.Cheese)==3);
            s=Check(s);
            Assert.That(s.SellBeforeProject(q) && !s.SellBeforeProject(q));
            Assert.That(s.LastPrice==pay && s.Sales==pay+branch && s.BranchIncome==branch &&
                s.Cash==23+q.Net && s.Cash==23+pay+branch-cost && s.Materials==materials+cost &&
                s.CheckoutBranch==(send ? 0 : -1) && s.Purchases==0);
            Assert.That(Check(s).BudgetFor(FitOut.Showcase),Is.EqualTo(q.After));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DiscountForAMilkOrderSeparatesGrossFromTipsAndTheTill(bool sign)
        {
            var s=WindowTill(true,true,sign);
            Assert.That(s.SetTag(Bread.Cheese,130));
            s.Advance(BakeryBusiness.Inspect);
            Assert.That(s.SaleBeforeProject(FitOut.Showcase,out var q) && q.Discount);
            Assert.That(q.Ticket==10 && q.TagPrice==13 && q.Drink==4 && q.Milk==3 &&
                q.Tips==(sign ? 1 : 0) && q.Counter==14+q.Tips && q.Net==22+q.Tips && q.Outlet==11);
            Assert.That(s.SellBeforeProject(q) && !s.SellBeforeProject(q) && s.Purchases==0);
            Assert.That(Check(s).Cash==23+q.Net && s.Cups(Bread.Cheese)==1 && s.Price(Bread.Cheese)==13);
        }

        [Test]
        public void AnObsoleteGuestOrContractCannotBeServedFromThePriceSheet()
        {
            var s=WindowTill(true,true,false);
            Assert.That(s.SaleBeforeProject(FitOut.Showcase,out var q));
            Assert.That(s.SetAutoShip(0,false) && !s.SellBeforeProject(q));
            Assert.That(s.SetAutoShip(0,true) && s.SetMilk(false) && !s.SellBeforeProject(q));
            Assert.That(s.SetMilk(true) && s.SetTag(Bread.Cheese,80) && !s.SellBeforeProject(q));
            Assert.That(s.Sales==0 && s.Cash==23 && s.Completed==0);
            Assert.That(s.SetTag(Bread.Cheese,100) && s.Serve() && !s.SellBeforeProject(q));
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Arrival);
            Assert.That(!s.SellBeforeProject(q) && Check(s).Completed==1 && s.Purchases==0);
        }

        [Test]
        public void NoPromiseWhenLockedOrThereIsNothingToSellOrFundsAlreadyCoverBoth()
        {
            var s=Open(37,1,false).Store;
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.CanServe && !s.SaleBeforeProject(FitOut.Tables,out _));
            foreach (var item in new[]{FitOut.Staff,FitOut.Branch,FitOut.SideOven,(FitOut)(-1),(FitOut)99})
                Assert.That(!s.SaleBeforeProject(item,out _));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead() && s.CanServe);
            Assert.That(s.WaitingForKitchen(FitOut.Showcase) && !s.SaleBeforeProject(FitOut.Showcase,out _));
            Assert.That(!s.SellBeforeProject(default) && s.Purchases==0);
            s=Open(17,0,false).Store;
            s.Advance(BakeryBusiness.Visit+200);
            Assert.That(!s.SaleBeforeProject(FitOut.Tables,out _) && !s.SellBeforeProject(default));
            s=WindowTill(true,true,false,1);
            Assert.That(s.SaleBeforeProject(FitOut.Showcase,out var q) && q.Outlet==0 && !q.After.Offer.Ready);
            Assert.That(s.SellBeforeProject(q) && s.Shipped==0 && Check(s).Purchases==0);
        }

        [TestCase(29,0,-1)]
        [TestCase(30,0,5)]
        [TestCase(34,1,3)]
        [TestCase(37,1,0)]
        [TestCase(500,2,0)]
        public void CalendarMatchesTheQuoteWithoutSpending(int gold,int stock,int expected)
        {
            var s=Open(gold,stock,false).Store;
            var offer=s.Project(FitOut.Tables);
            for (int i=0;i<3;i++)
            {
                var gap=s.CounterReserveGap(offer);
                Assert.That(gap??-1,Is.EqualTo(expected));
                if (gap.HasValue) Assert.That(gap.Value,Is.EqualTo(s.BudgetFor(offer.Item).Missing));
            }
            Assert.That(s.Cash==gold && s.Stock(Bread.Cheese)==stock && s.Purchases==0 && s.Tables==2);
            Assert.That(Check(s).CounterReserveGap(offer),Is.EqualTo(s.CounterReserveGap(offer)));
        }

        [Test]
        public void CalendarDefersTheLastExitToTheFullQuote()
        {
            var s=LastExit(35,true);
            var offer=s.Project(FitOut.Tables);
            Assert.That(offer.Ready && s.PreviewTomorrow && s.CounterReserveGap(offer)==null);
            Assert.That(s.BudgetFor(offer.Item).Missing,Is.Positive);
            Assert.That(s.Cash==35 && s.Tables==2 && s.YesterdayWages==0);
        }

        [Test]
        public void AServedTicketRestoresTheInvestmentBudgetWithoutBuying()
        {
            var s=Open(34,1,false).Store;
            s.Advance(BakeryBusiness.Arrival);
            var before=s.BudgetFor(FitOut.Tables);
            Assert.That(s.CounterReserveGap(before.Offer),Is.EqualTo(3));
            Assert.That(before.Missing==3 && before.Bread==Bread.Croissant && before.Available==4 &&
                !before.Tomorrow && s.InspectCounter().CounterFirst);
            Assert.That(s.Serve() && !s.Serve());
            s=Check(s);
            var funded=s.BudgetFor(FitOut.Tables);
            Assert.That(s.CounterReserveGap(funded.Offer),Is.EqualTo(0));
            Assert.That(funded.Missing==0 && funded.Available==14 && funded.Ingredient==7 &&
                !s.InspectCounter().CounterFirst && s.Purchases==0 && s.Tables==2);
        }

        [Test]
        public void ATrackedProjectNeverDisplacesAnUnservedCustomer()
        {
            var s=AtDiscount();
            Assert.That(s.TrackProject(FitOut.Mixer));
            var advice=Check(s).InspectCounter();
            Assert.That(advice.CounterFirst && advice.Action==Suggestion.Match && advice.Project==FitOut.Mixer);
            Assert.That(s.Haggle() && !s.InspectCounter().CounterFirst && s.TrackedProject==FitOut.Mixer);
            s=Open().Store;
            Assert.That(s.InspectCounter().CounterFirst && s.SetGoal(Bread.Cheese,0));
            Assert.That(s.InspectCounter().CounterFirst && s.InspectCounter().Action==Suggestion.Goal);
            Assert.That(Open(0).Store.InspectCounter().CounterFirst);
        }

        [Test]
        public void QuoteTheFirstOrderNotCoveredByStockEvenWhenTheFirstBreadRepeats()
        {
            var s=Open(34,1,false).Store;
            Assert.That(s.Request(0)==Bread.Cheese && s.Request(1)==Bread.Croissant &&
                s.Request(2)==Bread.Cheese);
            Assert.That(s.NextPiece(),Is.EqualTo((Bread.Croissant,7)));
            Assert.That(s.Project(FitOut.Tables).Balance==4 && s.OnDisplay==1 && s.Sales==0);
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.CanServe && s.NextPiece().cost==7);
            Assert.That(s.Serve() && !s.Serve() && s.Cash==44 && s.Tables==2 && s.Purchases==0);
            Assert.That(Check(s).NextPiece(),Is.EqualTo((Bread.Croissant,7)));
        }

        [Test]
        public void CaseExplainsTheActualShortfallAndCanSaveAnUnneededPurchase()
        {
            var s=Open(70).Store;
            Assert.That(s.TrackProject(FitOut.Showcase));
            var plan=s.InspectShelf();
            Assert.That(plan.Capacity==6 && plan.Used==0 && plan.Needed==5 && plan.Remaining==1 &&
                plan.AfterUpgrade==5 && !plan.CanTrim);
            Assert.That(s.SetGoal(Bread.Croissant,5) && s.SetGoal(Bread.Cheese,4));
            plan=s.InspectShelf();
            Assert.That(plan.Needed==9 && plan.Remaining==-3 && plan.AfterUpgrade==1);
            Assert.That(plan.Choice==Bread.Croissant && plan.Current==5 && plan.Minimum==2 && plan.Suggested==2);
            Assert.That(s.EstimateGoal(plan.Choice,2).SpaceAtTargets==0);
            Assert.That(s.Cash==70 && s.Capacity==6 && s.Materials==0 && s.Purchases==0);
            Assert.That(!s.TrimShelf(plan,1) && !s.TrimShelf(plan,5) && !s.TrimShelf(default,2));
            Assert.That(s.TrimShelf(plan,2) && !s.TrimShelf(plan,3));
            s=Check(s);
            Assert.That(s.InspectShelf().Remaining==0 && !s.InspectShelf().CanTrim);
            Assert.That(s.Goal(Bread.Cheese)==4 && s.Goal(Bread.Croissant)==2 && s.TrackedProject==FitOut.Showcase &&
                s.Cash==70 && s.Purchases==0 && s.Materials==0 && s.Automatic && s.MenuSelection==0);
            Assert.That(s.Improve(FitOut.Showcase) && !s.TrimShelf(plan,3));
            s=Check(s);
            Assert.That(s.Capacity==10 && s.InspectShelf().Remaining==4 && s.Purchases==45 && s.Cash==25);
        }

        [Test]
        public void CountPaidLoavesAndUnlistedBreadExactlyOnceInTheCase()
        {
            var s=Open(100,2).Store;
            Assert.That(s.SetGoal(Bread.Cheese,6) && s.SetGoal(Bread.Croissant,5));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            Assert.That(s.Reserved(Bread.Cheese)==5 && s.OnDisplay==2);
            var before=s.InspectShelf();
            Assert.That(before.Capacity==6 && before.Used==5 && before.Needed==11 && before.AfterUpgrade==-1);
            Assert.That(before.Choice==Bread.Croissant && before.Suggested==2);
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant) && !s.TrimShelf(before,2));
            var next=Check(s).InspectShelf();
            Assert.That(next.Used==5 && next.Needed==10 && next.AfterUpgrade==0);
            Assert.That(!next.CanTrim && s.Demand(Bread.Croissant)==5);
            Assert.That(s.Reserved(Bread.Cheese)==5 && s.Goal(Bread.Cheese)==6 && s.Goal(Bread.Croissant)==5);
        }

        [Test]
        public void AvoidCuttingAutoDispatchOrInactiveOrManualTargets()
        {
            var b=Open().Store.Snapshot();
            b.staff=b.floor=b.branches=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Order(0,2) && s.SetAutoShip(0,true));
            Assert.That(s.SetGoal(Bread.Croissant,6));
            var pressure=s.InspectShelf();
            Assert.That(!pressure.CanTrim && pressure.Needed==9);
            Assert.That(s.PostMenu(2) && s.InspectShelf().Needed==9 && !s.InspectShelf().CanTrim);
            Assert.That(s.SetAutoShip(0,false) && s.InspectShelf().Needed==3);
            Assert.That(s.PostMenu(0));
            var offer=s.InspectShelf();
            Assert.That(offer.CanTrim);
            Assert.That(s.SetAutoShip(0,true) && !s.TrimShelf(offer,2));
            Assert.That(s.SetAutoShip(0,false) && s.InspectShelf().CanTrim);
            var run=new ShopRun(s);
            run.Automate(false);
            Assert.That(!s.InspectShelf().CanTrim && !s.TrimShelf(offer,2));
            Assert.That(Check(s).Goal(Bread.Croissant)==6 && !s.Automatic && s.Shipped==0);
        }

        [Test]
        public void GoalReductionNeverErasesAWaitingTicketOrTrimsBelowOne()
        {
            var s=Open().Store;
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Wanted==Bread.Cheese);
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant) && s.SetGoal(Bread.Cheese,6));
            var plan=s.InspectShelf();
            Assert.That(s.Demand(Bread.Cheese)==1 && plan.Choice==Bread.Cheese && plan.Needed==8 &&
                plan.Minimum==1 && plan.Suggested==4);
            Assert.That(!s.TrimShelf(plan,0) && s.TrimShelf(plan,1));
            var copy=Check(s);
            Assert.That(copy.Wanted==Bread.Cheese && copy.Goal(Bread.Cheese)==1 && copy.Completed==0 &&
                copy.VisitTime==BakeryBusiness.Visit && copy.InspectShelf().Needed==3);
        }

        [Test]
        public void PrioritizeTheMostFreeableSlotsAndRespectSupplyAlreadyInTheCase()
        {
            var s=Open(110,4).Store;
            Assert.That(s.SetGoal(Bread.Cheese,6) && s.SetGoal(Bread.Croissant,6));
            var plan=s.InspectShelf();
            Assert.That(plan.Remaining==-6 && plan.AfterUpgrade==-2 && plan.Choice==Bread.Croissant &&
                plan.Suggested==2);
            Assert.That(s.TrimShelf(plan,2));
            plan=s.InspectShelf();
            Assert.That(plan.Remaining==-2 && plan.Choice==Bread.Cheese && plan.Minimum==4 && plan.Suggested==4);
            Assert.That(!s.TrimShelf(plan,3) && s.TrimShelf(plan,4));
            s=Check(s);
            Assert.That(s.Stock(Bread.Cheese)==4 && s.InspectShelf().Remaining==0 && s.Materials==20 && s.Cash==110);
        }

        [Test]
        public void PurchaseQuoteCountsEveryPaidPieceOnlyOnceAndIncludesPantrySavings()
        {
            var s=Open(34,2,false).Store;
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.NextPiece().cost==5);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Knead());
            Assert.That(s.Reserved(Bread.Cheese)==5 && s.OnDisplay==2);
            Assert.That(Check(s).NextPiece(),Is.EqualTo((Bread.None,0)));
            var b=Open(34,1).Store.Snapshot();
            b.staff=b.floor=1;
            Assert.That(BakeryBusiness.TryRestore(b,out s) && s.Assign(0,Duty.Pantry));
            Assert.That(s.NextPiece(),Is.EqualTo((Bread.Croissant,6)));
            Assert.That(Check(s).Cash==34 && s.Materials==5 && s.OnDisplay==1);
        }

        [TestCase(20,false)]
        [TestCase(21,true)]
        [TestCase(30,true)]
        public void ShowThePriceTagAtExactlySeventyPercent(int gold,bool preview)
        {
            var s=Open(gold).Store;
            var p=s.Project(FitOut.Tables);
            Assert.That(p.Preview,Is.EqualTo(preview));
            Assert.That(p.Shortfall==30-gold && p.Balance==gold-30 && p.Ready==(gold==30));
        }

        [Test]
        public void MoveSwapReloadAndRearrangeWithoutLosingFurniture()
        {
            var s=Open().Store;
            Assert.That(!s.Arrange(2,1) && !s.Arrange(-1,0) && !s.Arrange(1,4));
            Assert.That(s.Arrange(0,3) && s.TableAt(3)==0 && s.TableAt(0)==-1);
            s=Check(s);
            Assert.That(s.Improve(FitOut.Tables) && s.TableAt(3)==0);
            for (int i=0;i<24;i++)
            {
                var b=s.Snapshot();
                b.dining.layout=i;
                Assert.That(BakeryBusiness.TryRestore(b,out s));
                int slots=0;
                for (int j=0;j<4;j++) slots|=1<<s.TableAt(j);
                Assert.That(slots,Is.EqualTo(15));
                int a=s.TableAt(2),c=s.TableAt(3);
                Assert.That(s.Arrange(2,3) && s.TableAt(2)==c && s.TableAt(3)==a);
                Check(s);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        public void TheQueueAndTheTillUseTheSameOrderCountUntilPayment(int stocked)
        {
            var shop=Open(40,stocked,false).Store;
            void Inspect()
            {
                var a=shop.InspectCounter();
                Assert.That(a.Queue,Is.EqualTo(shop.WaitingBehind));
                Assert.That(a.Orders,Is.EqualTo(a.Queue+(shop.Wanted==Bread.None ? 0 : 1)));
                int missing=shop.Wanted!=Bread.None && shop.Stock(shop.Wanted)==0 ? 1 : 0;
                for (int i=1;i<=a.Queue;i++) if (!shop.InCase(i)) missing++;
                Assert.That(a.Missing,Is.EqualTo(missing));
                Assert.That(a.Missing,Is.InRange(0,a.Orders));
            }
            Inspect();
            shop.Advance(BakeryBusiness.Arrival);
            Inspect();
            if (stocked==0)
            {
                shop.Advance(BakeryBusiness.Inspect);
                Assert.That(shop.InspectCounter().Orders,Is.EqualTo(3));
                Assert.That(shop.InspectCounter().Missing,Is.EqualTo(3));
                Assert.That(shop.LetGo());
            }
            else Assert.That(shop.Serve());
            Assert.That(shop.Customer,Is.EqualTo(BuyerStep.Leaving));
            Inspect();
            Assert.That(shop.InspectCounter().Orders,Is.EqualTo(shop.WaitingBehind));
            shop.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Inspect();
        }

        [Test]
        public void AdviceSeparatesPhysicalShortagePriceAndManualPriority()
        {
            var s=Open().Store;
            Assert.That(s.InspectCounter().Problem==Pressure.SoldOut);
            s.Advance(BakeryBusiness.Visit);
            var line=s.InspectCounter();
            Assert.That(line.Queue==2 && line.Seconds==30 && line.Missing==3);
            s.SetGoal(Bread.Cheese,0);
            Assert.That(s.InspectCounter().Action==Suggestion.Goal);
            Assert.That(Open(0).Store.InspectCounter().Problem,Is.EqualTo(Pressure.ShortOfFunds));
            var full=Open(40,6).Store;
            full.Promote(Bread.Croissant);
            var help=full.InspectCounter();
            Assert.That(help.Problem==Pressure.Full && help.Project==FitOut.Showcase);
            Assert.That(full.TrackProject(FitOut.Mixer));
            var pinned=Check(full).InspectCounter();
            Assert.That(pinned.Project==FitOut.Mixer && pinned.Problem==help.Problem &&
                pinned.Action==help.Action && pinned.Bread==help.Bread);
            Assert.That(full.TrackProject(null) && full.InspectCounter().Project==FitOut.Showcase);
        }
    }
}
