using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class CounterReportCoreTests
    {
        static BakeryBusiness Open(int n=2)
        {
            var book=new ShopBook { opening=40, cash=40-n*5, materials=n*5 };
            book.made[1]=book.stock[1]=n;
            Assert.That(BakeryBusiness.TryRestore(book,out var store));
            store.StartService();
            Assert.That(store.SetTag(Bread.Cheese,130));
            return store;
        }

        static BakeryBusiness Reload(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var copy));
            Assert.That(copy.Report,Is.EqualTo(s.Report));
            Assert.That(copy.Yesterday,Is.EqualTo(s.Yesterday));
            return copy;
        }

        static BakeryBusiness Counter(bool service=false,int cash=90,int price=0,bool stocked=true,int day=5)
        {
            var b=new ShopBook { day=day,hours=ShopHours.Open,featured=Bread.Croissant,
                visitTime=BakeryBusiness.Visit };
            Assert.That(BakeryBusiness.TryRestore(b,out var costs));
            void Add(Bread id)
            {
                b.made[(int)id]=b.stock[(int)id]=1;
                b.materials+=costs.BatchCost(ShopMenu.Get(id),1);
            }
            if (stocked) Add(Bread.Croissant);
            Add(Bread.Cheese);
            b.cash=cash;
            b.opening=b.cash+b.materials;
            Assert.That(BakeryBusiness.TryRestore(b,out var store));
            if (service) store.StartService();
            Assert.That(store.SetPrice(Bread.Croissant,price));
            Assert.That(store.Limit,Is.EqualTo(day%5==0 ? 14 : 18));
            return store;
        }

        [Test]
        public void PrintedMatchChangesAndSellsTogetherWithoutRaisingAnAffordableTag()
        {
            var s=Counter();
            var q=s.Choices;
            Assert.That(q.ChangeTag && q.Price==18 && q.Sale==14 && q.OtherPrice==10);
            Assert.That(s.AcceptOrder(q));
            Assert.That(s.Price(q.Order)==14 && s.Stock(q.Order)==0 && s.Stock(q.Other)==1);
            Assert.That(s.Cash==104 && s.Served==1 && s.LastPrice==14);
            Assert.That(!s.AcceptOrder(q) && !s.OfferInstead(q) && !s.DeclineOrder(q));
            Assert.That(Reload(s).Cash,Is.EqualTo(104));

            s=Counter(price:-1,day:2);
            Assert.That(s.Limit>14 && !s.Choices.ChangeTag && s.AcceptOrder(s.Choices));
            Assert.That(s.Price(Bread.Croissant)==14 && s.LastPrice==14);
        }

        [Test]
        public void StaleAnswerCannotWriteATagOrGiveUpAnotherSale()
        {
            var s=Counter();
            var q=s.Choices;
            Assert.That(s.SetPrice(q.Order,1));
            Assert.That(!s.AcceptOrder(q) && !s.OfferInstead(q) && !s.DeclineOrder(q));
            Assert.That(s.Price(q.Order)==22 && s.Completed==0 && s.Cash==90);
            Assert.That(s.SetPrice(q.Order,0) && s.DeclineOrder(q));
            Assert.That(!s.DeclineOrder(q) && !s.OfferInstead(q) && !s.AcceptOrder(q));
            Assert.That(s.Missed==1 && s.OnDisplay==2 && !s.DeclineOrder(default));
            Assert.That(Reload(s).Cash,Is.EqualTo(90));
        }

        [Test]
        public void FullTillCannotPartiallyRewriteTheNextPrice()
        {
            var s=Counter(cash:999999986);
            var q=s.Choices;
            Assert.That(q.Sale==14 && q.OtherPrice==10 && !s.AcceptOrder(q));
            Assert.That(s.Price(q.Order)==18 && s.Cash==999999986 && s.Completed==0);
            Assert.That(s.OfferInstead(q) && !s.OfferInstead(q));
            Assert.That(s.Substituted==1 && s.Stock(q.Order)==1 && s.Stock(q.Other)==0);
            Assert.That(Reload(s).Cash,Is.EqualTo(999999996));
        }

        [Test]
        public void ShelfPriceAndTicketMustStillBelongToThisGuest()
        {
            var s=Counter(true,stocked:false);
            var q=s.Choices;
            Assert.That(q.Other==Bread.Cheese && q.Stock==0 && q.Sale==0 && !s.AcceptOrder(q));
            Assert.That(s.SetTag(q.Other,90));
            Assert.That(!s.OfferInstead(q) && s.Cash==90 && s.OnDisplay==1);
            Assert.That(s.OfferInstead(s.Choices));
            Assert.That(s.Cash==99 && s.LastPrice==9 && s.Price(q.Order)==18);
            Assert.That(Reload(s).Substituted,Is.EqualTo(1));
        }

        [Test]
        public void ContinuousDiscountCannotBypassTheTwoPriceComparison()
        {
            var s=Counter(true);
            var q=s.Choices;
            Assert.That(!q.ChangeTag && q.Deal==14 && !s.AcceptOrder(q));
            Assert.That(s.CompareDeal(out var deal));
            Assert.That(s.AcceptDeal(deal,false) && !s.OfferInstead(q));
            Assert.That(s.Price(q.Order)==18 && s.LastPrice==14 && s.Cash==104);
            Assert.That(Reload(s).Stock(q.Other),Is.EqualTo(1));
        }

        [Test]
        public void ClerkHandlesTheBudgetWithoutChangingTheTagOrStartingADeal()
        {
            var s=Counter(true);
            var before=s.Choices;
            var b=s.Snapshot();
            b.floor=b.staff=1;
            b.team[0].duty=Duty.Register;
            b.team[0].fatigue=80*BakeryBusiness.WorkPerPoint;
            Assert.That(BakeryBusiness.TryRestore(b,out s));
            var clerk=s.Choices;
            Assert.That(clerk.WaitForClerk && clerk.Deal==0 && clerk.Sale==14);
            Assert.That(!s.StillWaiting(before) && !s.AcceptOrder(clerk));
            Assert.That(s.Completed==0 && s.Cash==90 && s.Price(clerk.Order)==18);
            s.Advance(1200);
            Assert.That(s.ClerkSales==1 && s.LastPrice==14 && !s.DeclineOrder(clerk));
            Assert.That(Reload(s).Price(clerk.Order),Is.EqualTo(18));
        }

        [Test]
        public void SameTicketNumbersOnAnotherDayDoNotAcceptAnOldAnswer()
        {
            var s=Counter();
            var q=s.Choices;
            var next=Counter(day:10);
            Assert.That(next.Choices.Price==q.Price && next.Choices.OtherPrice==q.OtherPrice && next.Limit==q.Limit);
            Assert.That(!next.DeclineOrder(q) && !next.OfferInstead(q) && !next.AcceptOrder(q));
            Assert.That(next.AcceptOrder(next.Choices) && next.Served==1);
        }

        [Test]
        public void ReadingBothAnswersDoesNotSellAnythingOrMoveTheQueue()
        {
            var s = Counter();
            var q = s.Choices;
            Assert.IsTrue(s.InspectSale(q, false, out var tag));
            Assert.AreEqual(Bread.Croissant, tag.Bread);
            Assert.AreEqual(14, tag.Price);
            Assert.AreEqual(0, tag.Stock);
            Assert.AreEqual(4, tag.Buyers);
            Assert.IsTrue(s.InspectSale(q, true, out var other));
            Assert.AreEqual(Bread.Cheese, other.Bread);
            Assert.AreEqual(10, other.Price);
            Assert.AreEqual(0, other.Stock);
            Assert.AreEqual(2, other.Buyers);
            Assert.AreEqual(q, s.Choices);
            Assert.AreEqual(90, s.Cash);
            Assert.AreEqual(1, s.Stock(Bread.Cheese));
            Assert.AreEqual(1, s.Stock(Bread.Croissant));
            Assert.AreEqual(18, s.Price(Bread.Croissant));
            Assert.IsTrue(s.OfferInstead(q));
            Assert.IsFalse(s.InspectSale(q, true, out _));
            Assert.AreEqual(other.Stock, s.Stock(other.Bread));
            Assert.AreEqual(other.Buyers, s.Demand(other.Bread, true));
        }

        [Test]
        public void NoReadForAStaleOrderOrASaleThatCannotFitInTheTill()
        {
            var s = Counter(cash: 999999986);
            var q = s.Choices;
            Assert.IsFalse(s.InspectSale(q, false, out _));
            Assert.IsTrue(s.InspectSale(q, true, out _));
            s.SetPrice(q.Other, -1);
            Assert.IsFalse(s.InspectSale(q, true, out _));
            Assert.IsFalse(s.InspectSale(default, true, out _));
            Assert.IsTrue(s.InspectSale(s.Choices, true, out var cheaper));
            Assert.AreEqual(s.Price(q.Other), cheaper.Price);
        }

        [Test]
        public void TheDealMustBeComparedBeforeItCanBeAccepted()
        {
            var s = Counter(true);
            var q = s.Choices;
            Assert.AreEqual(14, q.Deal);
            Assert.IsFalse(s.InspectSale(q, false, out _));
            Assert.IsTrue(s.InspectSale(q, true, out var alternate));
            Assert.AreEqual(10, alternate.Price);
            Assert.AreEqual(18, s.Price(q.Order));
            Assert.IsTrue(s.CompareDeal(out var deal));
            Assert.IsTrue(s.AcceptDeal(deal, false));
            Assert.AreEqual(18, s.Price(q.Order));
            Assert.IsFalse(s.InspectSale(q, true, out _));
        }

        [Test]
        public void LastGuestPreviewNeverAddsTheNextDay()
        {
            var s = Counter(true, stocked: false);
            var b = s.Snapshot();
            b.completed = b.missed = s.Guests - 1;
            b.ticket = Bread.Croissant;
            b.visitTime = BakeryBusiness.Visit;
            Assert.IsTrue(BakeryBusiness.TryRestore(b, out s));
            Assert.IsTrue(s.InspectSale(s.Choices, true, out var plan));
            Assert.AreEqual(0, plan.Buyers);
            Assert.AreEqual(5, s.Day);
            Assert.IsTrue(s.OfferInstead(s.Choices));
            Assert.IsTrue(s.PreviewTomorrow);
        }

        [Test]
        public void PreviewIncludesDispatchOfSurplusButDoesNotShip()
        {
            var shop = ExpansionCoreTests.Shop().Store;
            var b = shop.Snapshot();
            b.made[1] = b.stock[1] = 5;
            b.materials = 5 * shop.Cost(ShopMenu.Get(Bread.Cheese));
            b.cash = b.opening - b.materials;
            b.ticket = Bread.Croissant;
            b.visitTime = BakeryBusiness.Visit;
            Assert.IsTrue(BakeryBusiness.TryRestore(b, out var s));
            s.Order(0, 1);
            s.SetAutoShip(0, true);
            new ShopRun(s).Automate(true);
            var q = s.Choices;
            Assert.AreEqual(Bread.Cheese, q.Other);
            Assert.IsTrue(s.InspectSale(q, true, out var plan));
            Assert.AreEqual(0, s.Shipped);
            Assert.AreEqual(5, s.Stock(q.Other));
            Assert.IsTrue(s.OfferInstead(q));
            Assert.AreEqual(1, s.Shipped);
            Assert.AreEqual(3, plan.Stock);
            Assert.AreEqual(plan.Stock, s.Stock(q.Other));
            Assert.AreEqual(plan.Buyers, s.Demand(q.Other, true));
        }

        [Test]
        public void ReadShowsTheBreadPriceSeparatelyFromMilkAndTips()
        {
            var store = new BakeryBusiness();
            store.StartService();
            var b = store.Snapshot();
            b.dining.moreTables = true;
            b.day = 2;
            b.cash = 2000;
            b.stock[1] = b.made[1] = 2;
            b.materials = 8;
            b.opening = b.cash + b.materials;
            b.staff = b.floor = b.branches = 2;
            Assert.IsTrue(BakeryBusiness.TryRestore(b, out var s));
            Assert.IsTrue(s.Decorate(WindowStyle.TeaRoom, s.StyleCost(WindowStyle.TeaRoom)));
            b = s.Snapshot();
            b.ticket = Bread.Cheese;
            b.visitTime = BakeryBusiness.Visit;
            Assert.IsTrue(BakeryBusiness.TryRestore(b, out s));
            var q = s.Choices;
            Assert.IsTrue(s.InspectSale(q, false, out var plan));
            Assert.AreEqual(10, plan.Price);
            Assert.AreEqual(1, plan.Stock);
            Assert.AreEqual(0, s.Sales);
            Assert.AreEqual(0, s.Report.teas);
            Assert.IsTrue(s.AcceptOrder(q));
            Assert.AreEqual(17, s.LastPrice);
            Assert.AreEqual(plan.Stock, s.Stock(q.Order));
            Assert.AreEqual(plan.Buyers, s.Demand(q.Order, true));

            b.ticket = Bread.Croissant;
            Assert.IsTrue(BakeryBusiness.TryRestore(b, out s));
            q = s.Choices;
            Assert.IsTrue(s.InspectSale(q, true, out plan));
            Assert.AreEqual(10, plan.Price);
            Assert.IsTrue(s.OfferInstead(q));
            Assert.AreEqual(10, s.LastPrice);
            Assert.AreEqual(0, s.Report.teas);
        }

        static BakeryBusiness AfterMiss()
        {
            var s=Open();
            while (s.Day==1) s.Advance(500);
            Assert.That(s.Yesterday.priceMiss==Bread.Cheese && s.Yesterday.refusedTag==130 &&
                s.Yesterday.refusedLimit==12);
            return Reload(s);
        }

        [Test]
        public void ImportedLedgerDoesNotTurnAnExtremeLossIntoIncome()
        {
            var book=AfterMiss().Snapshot();
            book.previous=default;
            book.yesterdaySales=0;
            book.yesterdayMaterials=int.MaxValue;
            book.yesterdayWages=200;
            book.yesterdayAdjustment=-1000000;
            Assert.That(BakeryBusiness.TryRestore(book,out var s));
            var copy=Reload(s);
            Assert.That(copy.YesterdayExpenses==2147483847L && copy.YesterdayProfit==-2148483847L);
            book.yesterdaySales=int.MaxValue;
            book.yesterdayWages=book.yesterdayMaterials=0;
            book.yesterdayAdjustment=1000000;
            Assert.That(BakeryBusiness.TryRestore(book,out s));
            Assert.That(Reload(s).YesterdayProfit==2148483647L);
        }

        [Test]
        public void ReadThePostedIngredientsWithoutChargingForTheBatchTwice()
        {
            var s=Open(0);
            for (int i=0;i<s.Guests;i++)
            {
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                Assert.That(s.LetGo());
            }
            Assert.That(s.PreviewTomorrow && s.Cash==40 && s.OpeningLoaves==0);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.SetPortions(1) && s.Knead());
            Assert.That(s.Cash==35 && s.Materials==5 && s.Reserved(Bread.Cheese)==1);
            s.Advance(-s.VisitTime);
            s=Reload(s);
            Assert.That(s.YesterdayMaterials==5 && s.YesterdayProfit==-5 && s.YesterdayAdjustment==0 &&
                s.YesterdaySales==0 && s.YesterdayPurchases==0 && s.YesterdayWages==0);
            Assert.That(s.Day==2 && s.Cash==35 && s.Materials==0 && s.ReviewOrders(Bread.Cheese).Ready==1);
            s=Reload(s);
            Assert.That(s.Cash==s.Opening && s.Reserved(Bread.Cheese)==1 && s.Materials==0);
            Assert.That(s.OpeningLoaves,Is.EqualTo(1));
        }

        [Test]
        public void SellingAnOpeningLoafDoesNotRewriteTheHandoff()
        {
            var s=AfterMiss();
            Assert.That(s.OpeningLoaves==2 && s.Stock(Bread.Cheese)==2 && s.SetTag(Bread.Cheese,100));
            while (s.Day==2 && s.Stock(Bread.Cheese)==2) s.Advance(500);
            Assert.That(s.Day==2 && s.Stock(Bread.Cheese)==1 && s.Materials==0);
            Assert.That(Reload(s).OpeningLoaves,Is.EqualTo(2));
            while (s.Day==2) s.Advance(500);
            Assert.That(Reload(s).OpeningLoaves,Is.EqualTo(s.Stock(Bread.Cheese)));
        }

        [Test]
        public void LastShiftComparesThePresentPriceWithoutChangingTheOriginalBudget()
        {
            var s=AfterMiss();
            var receipt=s.Yesterday;
            var old=s.ReviewOrders(Bread.Cheese);
            Assert.That(!old.Tomorrow && old.Listed && old.Requests>0 && old.Buyers==0);
            Assert.That(old.OverBudget,Is.EqualTo(old.Requests));
            Assert.That(s.SetTag(Bread.Cheese,100));
            var today=Reload(s).ReviewOrders(Bread.Cheese);
            Assert.That(today.Requests==old.Requests && today.Buyers>0 && today.OverBudget<old.OverBudget);
            Assert.That(today.Buyers,Is.EqualTo(s.Estimate(Bread.Cheese,100).Buyers));
            Assert.That(s.Yesterday.Equals(receipt) && s.Sales==0);
            Assert.That(s.ReviewOrders(Bread.None),Is.EqualTo(default(OrderReview)));
            Assert.That(s.ReviewOrders(Bread.Cake),Is.EqualTo(default(OrderReview)));
            Assert.That(Open().ReviewOrders(Bread.Cheese),Is.EqualTo(default(OrderReview)));
        }

        [Test]
        public void LastShiftSeesPaidDoughAndDoesNotCountAnEmptyTargetAsAFullShelf()
        {
            var s=AfterMiss();
            const Bread id=Bread.Croissant;
            Assert.That(s.Yesterday.stockMiss==id && s.SetTag(id,80) && s.SetGoal(id,0));
            var manual=s.ReviewOrders(id);
            Assert.That(manual.Requests>0 && manual.Short==manual.Buyers && !manual.CanRestart);
            var run=new ShopRun(s);
            run.Automate(true);
            var awake=Reload(s).ReviewOrders(id);
            Assert.That(awake.CanRestart && awake.Short>0);
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk));
            Assert.That(s.SetPortions(1) && s.Knead());
            int cash=s.Cash;
            var paid=Reload(s).ReviewOrders(id);
            Assert.That(!paid.CanRestart && paid.Ready==1 && s.Stock(id)==0 &&
                paid.Short==awake.Short-1 && paid.Target==0 && cash==s.Cash);
            Assert.That(s.SetGoal(id,3) && s.ReviewOrders(id).Short==paid.Short);
        }

        [Test]
        public void LastShiftCannotPromoteRestockingAnUnlistedUnaffordableOrFullCounter()
        {
            const Bread id=Bread.Croissant;
            var seed=AfterMiss().Snapshot();
            seed.automatic=true;
            seed.targets[(int)id]=0;
            foreach (var problem in new[] { "off menu", "no cash", "full shelf", "no buyer" })
            {
                var record=seed.Copy();
                if (problem=="no cash") record.cash=record.opening=0;
                if (problem=="full shelf") record.stock[1]=record.made[1]=record.carried[1]=6;
                Assert.That(BakeryBusiness.TryRestore(record,out var s),problem);
                Assert.That(s.SetTag(id,problem=="no buyer" ? 160 : 80));
                if (problem=="off menu") Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
                var r=Reload(s).ReviewOrders(id);
                Assert.That(!r.CanRestart,problem);
                if (problem=="off menu") Assert.That(!r.Listed && r.Requests==0);
                if (problem=="no buyer") Assert.That(r.Requests>0 && r.Buyers==0 && r.Short==0);
            }
        }

        [Test]
        public void OnTheLastExitTheReviewMatchesTheNextMorningAndDoesNotAdvanceTime()
        {
            var s=AfterMiss();
            for (int i=s.Completed, total=s.Guests;i<total;i++)
            {
                int before=s.Completed;
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo());
                Assert.That(s.Completed,Is.EqualTo(before+1));
            }
            Assert.That(s.PreviewTomorrow && s.Day==2);
            int time=s.VisitTime,cash=s.Cash;
            var next=s.ReviewOrders(Bread.Cheese);
            Assert.That(next.Tomorrow && next.Requests>0 && s.Cash==cash && s.Day==2 && s.VisitTime==time);
            s.Advance(-time);
            Assert.That(s.Day==3 && s.Demand(Bread.Cheese)==next.Requests &&
                s.Demand(Bread.Cheese,true)==next.Buyers && s.Reserved(Bread.Cheese)==next.Ready);
        }

        [Test]
        public void LedgerSeparatesPostedPriceReceiptsAndRemainingOrders()
        {
            var s=Open();
            const Bread id=Bread.Cheese;
            var initial=s.SalesFor(id);
            Assert.That(initial.Stock==2 && initial.Price==13 && initial.Counter==0 && initial.Shipped==0 &&
                        initial.Receipts==0 && initial.Orders==3);
            Assert.That(s.SalesFor(Bread.None),Is.EqualTo(default(BreadSales)));
            Assert.That(s.SalesFor(Bread.Cake),Is.EqualTo(default(BreadSales)));
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Limit==10 && s.SalesFor(id).Orders==3 && s.Haggle());
            var after=Reload(s).SalesFor(id);
            Assert.That(after.Price==13 && after.Receipts==10 && after.Stock==1 &&
                        after.Counter==1 && after.Shipped==0 && after.Orders==2);
            int cash=s.Cash;
            Assert.That(s.SetTag(id,160));
            var repriced=Reload(s).SalesFor(id);
            Assert.That(repriced.Price==16 && repriced.Receipts==10 && repriced.Counter==1 && s.Cash==cash);
            Assert.That(initial.Price==13 && initial.Stock==2 && initial.Receipts==0);
        }

        [Test]
        public void LedgerReportsTheActualLoafAfterASubstitutionAndClearsAtRollover()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
            Assert.That(s.Wanted==Bread.Croissant && s.Offer(Bread.Cheese));
            s=Reload(s);
            Assert.That(s.Substituted==1 && s.SalesFor(Bread.Croissant).Counter==0 &&
                        s.SalesFor(Bread.Croissant).Receipts==0 && s.SalesFor(Bread.Croissant).Orders==1);
            Assert.That(s.SalesFor(Bread.Cheese).Counter==1 && s.SalesFor(Bread.Cheese).Receipts==13);
            for (int i=s.Completed;i<s.Guests;i++)
            {
                s.Advance(BakeryBusiness.Visit-s.VisitTime);
                if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo());
                Assert.That(s.Completed,Is.EqualTo(i+1));
            }
            s=Reload(s);
            var closing=s.SalesFor(Bread.Cheese);
            Assert.That(s.PreviewTomorrow && closing.Orders==0 && closing.Counter==1 && closing.Receipts==13);
            s.Advance(BakeryBusiness.Exit);
            var next=Reload(s).SalesFor(Bread.Cheese);
            Assert.That(s.Day==2 && next.Stock==1 && next.Receipts==0 && next.Counter==0 && next.Orders>0);
        }

        [Test]
        public void YesterdayIsOnlyAnExampleUntilThePriceIsConfirmed()
        {
            var s=AfterMiss();
            var closed=s.Yesterday;
            var current=s.RecentChange;
            s.Advance(BakeryBusiness.Arrival);
            int cash=s.Cash, stock=s.Stock(Bread.Cheese), at=s.VisitTime;
            Assert.That(s.CompareLostOrder(Bread.Cheese,out var q));
            Assert.That((q.Tomorrow,q.Current,q.Gold,q.Match),Is.EqualTo((false,130,12,120)));
            Assert.That(q.Change.Requests,Is.EqualTo(q.Keep.Requests));
            Assert.That(q.Change,Is.EqualTo(s.Estimate(Bread.Cheese,120)));
            Assert.That(q.Keep,Is.EqualTo(s.Estimate(Bread.Cheese,130)));
            // No day-two cheese customer has the high day-one budget.
            Assert.That(q.Keep.Buyers==0 && q.Change.Buyers==0);
            Assert.That(s.FirstBuyerBelow(Bread.Cheese,q.Match,out var next,out var lower));
            Assert.That(next==10 && lower.Buyers>0 && lower.Equals(s.Estimate(Bread.Cheese,100)));
            Assert.That(lower.Covered==System.Math.Min(stock,lower.Buyers));
            Assert.That(Reload(s).CompareLostOrder(Bread.Cheese,out var again) && again.Equals(q));
            Assert.That(s.Yesterday.Equals(closed) && s.RecentChange.Equals(current) && s.VisitTime==at &&
                s.Cash==cash && s.Stock(Bread.Cheese)==stock && s.Price(Bread.Cheese)==13);
            Assert.That(s.SetTag(Bread.Cheese,q.Match) && !s.CompareLostOrder(Bread.Cheese,out _));
            s=Reload(s);
            Assert.That(s.Price(Bread.Cheese)==12 && s.Yesterday.Equals(closed) &&
                s.RecentChange.before==130 && s.RecentChange.after==120 && s.RecentChange.skipTicket);
        }

        [TestCase(false,110,14,20,40,30,42,27)]
        [TestCase(true,130,18,23,44,34,50,35)]
        public void MoreCustomersCanLowerMarginAndClerkCanMatchOnlySomeBudgets(bool clerk,int tag,
            int budget,int gold,int keepSales,int keepMargin,int changeSales,int changeMargin)
        {
            const Bread roll=Bread.Croissant;
            var first=new BakeryBusiness();
            first.StartService();
            var opening=first.Snapshot();
            if (clerk)
            {
                opening.staff=opening.floor=1;
                opening.opening=opening.cash=180;
            }
            Assert.That(BakeryBusiness.TryRestore(opening,out var s));
            var run=new ShopRun(s);
            run.Automate(true);
            Assert.That(s.PostMenu(0) && s.SetTag(roll,tag) && s.SetGoal(roll,2));
            for (int i=0;i<3600 && s.Day==1;i++)
            {
                s.Advance(50);
                run.Tick(.05f);
            }
            Assert.That(s.Day==2 && s.Completed==0 && s.Yesterday.priceMiss==roll);
            s=Reload(s);
            Assert.That(s.CompareLostOrder(roll,out var quote));
            Assert.That((s.Price(roll),quote.Gold,quote.Change.Requests),Is.EqualTo((gold,budget,3)));
            Assert.That((quote.Keep.Buyers,quote.Keep.Receipts,quote.Keep.Margin),
                Is.EqualTo((2,keepSales,keepMargin)));
            Assert.That((quote.Change.Buyers,quote.Change.Receipts,quote.Change.Margin),
                Is.EqualTo((3,changeSales,changeMargin)));
            Assert.That(!s.FirstBuyerBelow(roll,tag,out _,out _));
            Assert.That(s.PricePercent(roll)==tag && s.Sales==0 && s.Completed==0);
        }

        [Test]
        public void NoBudgetGuessForUnknownLegacyOrAlreadyFilledOrder()
        {
            Assert.That(!Open().CompareLostOrder(Bread.Cheese,out _));
            var s=AfterMiss();
            Assert.That(!s.CompareLostOrder(Bread.Croissant,out _) && !s.CompareLostOrder(Bread.None,out _) &&
                !s.CompareLostOrder((Bread)92,out _));
            var legacy=s.Snapshot();
            legacy.previous.priceMiss=Bread.None;
            legacy.previous.refusedTag=legacy.previous.refusedLimit=0;
            Assert.That(BakeryBusiness.TryRestore(legacy,out var earlier) && earlier.Yesterday.tooDear>0 &&
                !earlier.CompareLostOrder(Bread.Cheese,out _));
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(!s.CompareLostOrder(Bread.Cheese,out _));
        }

        [TestCase(70)]
        [TestCase(80)]
        [TestCase(90)]
        [TestCase(100)]
        [TestCase(110)]
        [TestCase(120)]
        [TestCase(130)]
        [TestCase(140)]
        [TestCase(150)]
        [TestCase(160)]
        public void OnlyTheClosestPriceWithNewDemandIsShownWhenNobodyCanPay(int start)
        {
            var s=AfterMiss();
            foreach (var id in new[]{Bread.Cheese,Bread.Croissant})
            {
                var old=s.Estimate(id,start);
                int expected=0;
                if (old.Buyers==0)
                    for (int step=70;step<start;step+=10)
                        if (s.Estimate(id,step).Buyers>0) expected=step;
                Assert.That(s.FirstBuyerBelow(id,start,out var price,out var next),Is.EqualTo(expected>0));
                Assert.That(s.FirstBuyerStep(id,start,out int tick,out var offer),Is.EqualTo(expected>0));
                Assert.That(tick,Is.EqualTo(expected));
                Assert.That(offer,Is.EqualTo(next));
                Assert.That(price,Is.EqualTo(BakeryBusiness.TagPrice(id,expected)));
                Assert.That(next,Is.EqualTo(expected>0 ? s.Estimate(id,expected) : default));
                if (expected>0) Assert.That(next.Requests==old.Requests &&
                    next.Covered==System.Math.Min(s.Reserved(id),next.Buyers));
            }
            Assert.That(s.Price(Bread.Cheese)==13 && s.Price(Bread.Croissant)==18);
        }

        [Test]
        public void NoDemandOnTheNewMenuAndInvalidStepsDoNotInviteAnotherDiscount()
        {
            var s=AfterMiss();
            Assert.That(s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(!s.FirstBuyerBelow(Bread.Cheese,130,out _,out _));
            foreach (var id in new[]{Bread.None,Bread.Cake,(Bread)99})
                Assert.That(!s.FirstBuyerBelow(id,130,out _,out _));
            foreach (int tag in new[]{-10,0,65,69,131,170,999})
                Assert.That(!s.FirstBuyerBelow(Bread.Croissant,tag,out _,out _));
        }

        [TestCase(70)]
        [TestCase(80)]
        [TestCase(90)]
        [TestCase(100)]
        [TestCase(110)]
        [TestCase(120)]
        [TestCase(130)]
        [TestCase(140)]
        [TestCase(150)]
        [TestCase(160)]
        public void TheComparisonFollowsTodaysPriceEvenBelowTheOldBudget(int tag)
        {
            var s=AfterMiss();
            Assert.That(s.SetTag(Bread.Cheese,tag));
            if (tag==120) { Assert.That(!s.CompareLostOrder(Bread.Cheese,out _)); return; }
            Assert.That(s.CompareLostOrder(Bread.Cheese,out var q));
            Assert.That(q.Current==tag && q.Keep.Equals(s.Estimate(Bread.Cheese,tag)) &&
                q.Change.Equals(s.Estimate(Bread.Cheese,120)) && q.Gold==12);
            Assert.That(s.PricePercent(Bread.Cheese)==tag && s.Yesterday.refusedTag==130);
        }

        [Test]
        public void TheLastExitPreviewsTheNextCustomerListButDoesNotReplaceYesterday()
        {
            var s=AfterMiss();
            while (s.Day==2 && !s.PreviewTomorrow) s.Advance(50);
            var before=s.Yesterday;
            Assert.That(s.PreviewTomorrow && s.CompareLostOrder(Bread.Cheese,out _));
            Assert.That(s.CompareLostOrder(Bread.Cheese,out var q) && q.Tomorrow);
            Assert.That(s.Day==2 && s.Yesterday.Equals(before) && s.VisitTime<0);
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==3 && q.Keep.Equals(s.Estimate(Bread.Cheese,q.Current)) &&
                q.Change.Equals(s.Estimate(Bread.Cheese,q.Match)));
        }

        [Test]
        public void TwoReasonsRetainOnlyTheLastExampleUntilTheNextSettlement()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            Assert.That(s.Report.priceMiss,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Report.refusedLimit,Is.EqualTo(10));
            Assert.That(s.Report.refusedTag,Is.EqualTo(130));
            Assert.That(s.SetTag(Bread.Cheese,160));
            s=Reload(s);
            Assert.That(s.Report.refusedTag,Is.EqualTo(130));
            for(int i=1;i<5;i++)
            {
                s.Advance(BakeryBusiness.Exit+BakeryBusiness.Visit);
                Assert.That(s.LetGo());
            }
            s=Reload(s);
            Assert.That(s.Report.stockMiss,Is.EqualTo(Bread.Croissant));
            Assert.That(s.Report.empty,Is.EqualTo(2));
            Assert.That(s.Report.tooDear,Is.EqualTo(3));
            Assert.That(s.Report.refusedTag,Is.EqualTo(160));
            Assert.That(s.Report.refusedLimit,Is.EqualTo(12));
            var last=s.Report;
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Day,Is.EqualTo(2));
            Assert.That(s.SetTag(Bread.Cheese,70));
            s=Reload(s);
            Assert.That(s.Yesterday,Is.EqualTo(last));
            Assert.That(s.Report,Is.EqualTo(default(CounterReport)));
            Assert.That(s.Stock(Bread.Cheese),Is.EqualTo(2));
            Assert.That(s.Cash,Is.EqualTo(30));
            while (s.Day==2) s.Advance(1000);
            s=Reload(s);
            Assert.That(s.Yesterday.priceMiss,Is.EqualTo(Bread.None));
            Assert.That(s.Yesterday.refusedLimit,Is.Zero);
        }

        [Test]
        public void AHighPriceWithNoStockOnlyCountsAsAStockout()
        {
            var s=Open(0);
            s.Advance(BakeryBusiness.Visit+BakeryBusiness.Patience);
            s=Reload(s);
            Assert.That(s.Report.stockMiss,Is.EqualTo(Bread.Cheese));
            Assert.That(s.Report.empty,Is.EqualTo(1));
            Assert.That(s.Report.tooDear,Is.Zero);
            Assert.That(s.Report.priceMiss,Is.EqualTo(Bread.None));
        }

        [Test]
        public void OneOffDiscountDoesNotLogARejection()
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Haggle() && !s.LetGo());
            Assert.That(Reload(s).Report,Is.EqualTo(default(CounterReport)));
            Assert.That(s.Price(Bread.Cheese),Is.EqualTo(13));
        }

        [Test]
        public void TotalsFromOlderBooksDoNotInventMissingExamples()
        {
            var s=Open(0);
            s.Advance(BakeryBusiness.Visit+BakeryBusiness.Patience);
            var book=s.Snapshot();
            book.report.stockMiss=Bread.None;
            Assert.That(BakeryBusiness.TryRestore(book,out var mid));
            Assert.That(mid.Report.empty,Is.EqualTo(1));
            s=Open();
            while(s.Day==1) s.Advance(1000);
            book=s.Snapshot();
            book.previous=new CounterReport { empty=2, tooDear=3 };
            Assert.That(BakeryBusiness.TryRestore(book,out var t));
            Assert.That(t.Yesterday.priceMiss,Is.EqualTo(Bread.None));
            Assert.That(t.Yesterday.stockMiss,Is.EqualTo(Bread.None));
            Assert.That(t.Yesterday.tooDear,Is.EqualTo(3));
        }

        [TestCase(-1,130,10)]
        [TestCase(200,130,10)]
        [TestCase(0,130,10)]
        [TestCase(1,131,10)]
        [TestCase(1,180,10)]
        [TestCase(1,130,-1)]
        [TestCase(1,130,9)]
        [TestCase(1,130,13)]
        [TestCase(1,100,10)]
        [TestCase(3,130,10)]
        public void ImpossibleExamplesAreRejectedInEitherColumn(int id,int tag,int limit)
        {
            var s=Open();
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.LetGo());
            var b=s.Snapshot();
            b.report.priceMiss=(Bread)id;
            b.report.refusedTag=tag;
            b.report.refusedLimit=limit;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            var bad=b.report;
            while (s.Day==1) s.Advance(1000);
            b=s.Snapshot();
            b.previous=bad;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void AnExampleNeedsACountAndAnUnlockedBread()
        {
            var s=Open();
            while (s.Day==1) s.Advance(1000);
            var b=s.Snapshot();
            b.previous.empty=0;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.previous.empty=2;
            b.previous.stockMiss=(Bread)int.MinValue;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b=s.Snapshot();
            b.previous.tooDear=0;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
