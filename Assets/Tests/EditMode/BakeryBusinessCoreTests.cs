using System;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class BakeryBusinessCoreTests
    {
        const Bread Plain=Bread.Loaf, Roll=Bread.Croissant, Cheese=Bread.Cheese;

        static BakeryBusiness Reload(BakeryBusiness s)
        {
            var copy=s.Snapshot();
            Assert.That(BakeryBusiness.TryRestore(copy,out var saved), $"Rejected day {s.Day}, {s.Hours}, {s.Step}");
            Assert.That(saved.Cash,Is.EqualTo(s.Opening+s.Sales+s.Refunded+s.Collected-s.Ordered-s.Purchases-copy.ledger.wages
                -s.MarketGap-s.RepairPaid-s.RentPaid));
            Assert.That(saved.PantryValue,Is.EqualTo(copy.openingPantry+s.Ordered-s.Materials-s.WasteCost));
            Assert.That(saved.Served+saved.Shipped,Is.EqualTo(s.UnitsSold));
            Assert.That(saved.TimeLeft,Is.EqualTo(s.TimeLeft));
            return saved;
        }

        internal static int[] Packs(Bread id,int n)
        {
            var order=new int[BakeryMenu.Slots];
            order[(int)id]=n;
            return order;
        }

        static void Fill(BakeryBusiness s,Bread id)
        {
            Mix m=BakeryMenu.Get(id).Ingredients;
            for (int i=0;i<m.flour;i++) Assert.That(s.Add(Ingredient.Flour));
            for (int i=0;i<m.milk;i++) Assert.That(s.Add(Ingredient.Milk));
            for (int i=0;i<m.egg;i++) Assert.That(s.Add(Ingredient.Egg));
            Assert.That(s.MixResult.Id,Is.EqualTo(id));
        }

        static void Bake(BakeryBusiness s,Bread id,int n)
        {
            Fill(s,id);
            Assert.That(s.SetPortions(n) && s.Knead(),$"Cannot make {n} {id} ({s.Problem})");
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
        }
        static void Stock(BakeryBusiness s,Bread id,int n,bool gold=false)
        {
            Bake(s,id,n);
            s.Advance(s.Remaining);
            Assert.That(s.UseOven(s.Focus,gold?s.Elapsed:-1) && s.Display());
        }

        [TestCase(Plain,25,55,6)]
        [TestCase(Roll,40,90,8)]
        [TestCase(Cheese,50,120,10)]
        [TestCase(Bread.Pudding,50,120,10)]
        [TestCase(Bread.Cookie,40,90,8)]
        public void DifferentMixesAndOneChargeSurviveReloadsAtEveryStage(Bread id,int cost,int price,int time)
        {
            var s=new BakeryBusiness();
            Assert.That(s.Cash,Is.EqualTo(500));
            Assert.That(!s.Open() && !s.Advance(int.MaxValue) && s.Elapsed==0);
            if (BakeryMenu.Get(id).Hidden) Assert.That(!s.Known(id) && s.FollowHint(id));
            Assert.That(s.Price(id),Is.EqualTo(price));
            Assert.That(s.Buy(Packs(id,3)));
            Assert.That(s.Cash,Is.EqualTo(500-3*cost));
            Assert.That(s.Materials==0 && s.Packs(id)==3 && !s.Advance(150000));
            s=Reload(s);
            Assert.That(s.Open() && !s.Open());
            Fill(s,id);
            s=Reload(s);
            Assert.That(s.SetPortions(3) && s.Bill==3*cost);
            Assert.That(s.Knead() && s.Known(id) && s.Packs(id)==0);
            s=Reload(s);
            Assert.That(s.Knead() || s.UseOven() || s.Display(),Is.False);
            Assert.That(s.Materials,Is.EqualTo(3*cost));
            Assert.That(s.Cash,Is.EqualTo(500-3*cost));
            s.Advance(BakeryBusiness.KneadTime-1);
            Assert.That(!s.UseOven());
            s.Advance(1);
            s=Reload(s);
            Assert.That(s.UseOven());
            s.Advance(time*1000-1);
            Assert.That(s.Remaining,Is.EqualTo(1));
            Assert.That(!s.UseOven());
            s=Reload(s);
            s.Advance(1);
            Assert.That(s.Step,Is.EqualTo(BakeStep.Ready));
            s.Advance(9000);
            Assert.That(s.UseOven() && !s.TrayGolden);
            s=Reload(s);
            Assert.That(s.Display() && !s.Display());
            Assert.That(s.Stock(id),Is.EqualTo(3));
            Assert.That(Reload(s).Spent(id),Is.EqualTo(3*cost));
        }

        [Test]
        public void MatchingABudgetPicksTheHighestPriceItCovers()
        {
            foreach (var r in BakeryMenu.All)
            {
                for(int tier=-1;tier<=1;tier++)
                    Assert.That(BakeryBusiness.BudgetTier(r.Id,BakeryBusiness.Quote(r.Id,tier)),Is.EqualTo(tier),r.Name);
                Assert.That(BakeryBusiness.BudgetTier(r.Id,BakeryBusiness.Quote(r.Id,1)-1),Is.EqualTo(0));
                Assert.That(BakeryBusiness.BudgetTier(r.Id,BakeryBusiness.Quote(r.Id,0)-1),Is.EqualTo(-1));
                Assert.That(BakeryBusiness.BudgetTier(r.Id,0),Is.EqualTo(-1),r.Name);
                Assert.That(BakeryBusiness.BudgetTier(r.Id,int.MaxValue),Is.EqualTo(1),r.Name);
            }
        }

        [Test]
        public void MarketRejectsInvalidAndUnaffordableBasketsAtomically()
        {
            var s=new BakeryBusiness();
            foreach(var order in new[]{null,new int[2],new int[BakeryMenu.Slots],Packs(Plain,21),
                Packs(Plain,int.MaxValue),Packs(Cheese,-1),Packs(Bread.None,1),Packs(Bread.Cookie,1)})
                Assert.That(!s.Buy(order));
            var bad=Packs(Plain,1);
            bad[(int)Bread.Cake]=1;
            Assert.That(!s.Buy(bad) && s.TotalPacks+s.Ordered==0 && s.Cash==500);
            Assert.That(s.Buy(Packs(Plain,20)) && s.Cash==0 && !s.Sample);
            Assert.That(!s.Buy(Packs(Plain,1)) && s.Open());
            Assert.That(s.Advance(150000) && !s.Buy(Packs(Roll,1)) && s.Tomorrow());
            Assert.That(Reload(s).Packs(Plain)==20 && s.Materials+s.Ordered+s.Cash==0 && s.CanOpen);
            Assert.That(s.WeatherBread==Roll && s.Featured.Id==Plain && s.Pinned.Id==Plain);
            Assert.That(s.Request(0)==Plain && s.Open() && s.Portions==3);
            Fill(s,Plain);
            Assert.That(s.Knead() && Reload(s).Packs(Plain)==17);
        }

        [Test]
        public void InvalidAndUnlearnedMixNeverSpendOrLoseIngredients()
        {
            var s=new BakeryBusiness();
            Assert.That(!s.Add((Ingredient)92) && !s.ReturnIngredients());
            Assert.That(s.Buy(Packs(Plain,1)) && s.Open());
            Assert.That(s.Add(Ingredient.Egg) && s.Problem==BakeProblem.NoRecipe);
            Assert.That(!s.Knead() && s.InBowl==1 && s.ReturnIngredients());
            Fill(s,Bread.Cake);
            Assert.That(s.Problem,Is.EqualTo(BakeProblem.Locked));
            Assert.That(!s.Knead() && !s.Learn(Bread.Cake) && s.InBowl==10);
            Assert.That(s.Materials+s.Purchases,Is.Zero);
            Assert.That(!s.SetPortions(0) && !s.SetPortions(4) && !s.Add(Ingredient.Flour));
            Assert.That(s.ReturnIngredients());
            Fill(s,Cheese);
            Assert.That(s.Problem==BakeProblem.Supplies && !s.Knead() && s.InBowl==2);
            Assert.That(s.Buy(Packs(Cheese,1)) && s.SetPortions(1) && s.Knead());
            Assert.That(s.Cash==425 && s.Materials==50);
        }

        [Test]
        public void PlanTodaySellChangePriceThenBuyEquipmentAtClose()
        {
            var s=new BakeryBusiness();
            Assert.That(s.WeatherBread==Plain && s.Trend==Roll && s.Demand(Plain)==8 && s.Demand(Roll)==4);
            var order=Packs(Plain,3);
            order[(int)Roll]=3;
            Assert.That(s.Buy(order) && !s.Improve(FitOut.Showcase) && s.Open());
            Assert.That(!s.Promote(Roll));
            Stock(s,Plain,3);
            Assert.That(s.Pinned.Id==Roll && s.Portions==3 && s.Materials==75);
            s.Advance(BakeryBusiness.Restock-1);
            Assert.That(s.Completed,Is.Zero);
            s.Advance(1);
            Assert.That(s.Goals==1 && s.Stock(Plain)==2);
            s=Reload(s);
            Assert.That(!s.Offer(Plain) && !s.LetGo());
            Stock(s,Roll,3);
            s.Advance(40000);
            Assert.That(s.Served==6 && s.Goals==3);
            Assert.That(s.Sales==435 && s.Profit==240 && s.Cash==740);
            Assert.That(s.Revenue(Roll)==270 && s.Spent(Roll)==120 && s.NextRegulars==1);
            Assert.That(s.SetPrice(Roll,-1) && s.Revenue(Roll)==270);
            var tampered=s.Snapshot();
            tampered.takings[(int)Roll]=28;
            Assert.That(!BakeryBusiness.TryRestore(tampered,out _));
            s.Advance(s.TimeLeft-1);
            Assert.That(s.Elapsed==149999 && s.Hours==ShopHours.Open && !s.Tomorrow());
            s=Reload(s);
            Assert.That(s.Advance(1) && s.Hours==ShopHours.Closed && !s.Advance(1));
            Assert.That(s.UpgradePrice(FitOut.Oven)==600 && s.Improve(FitOut.Oven));
            Assert.That(s.Cash==140 && s.Purchases==600 && s.Profit==240 && s.OvenCount==2);
            s=Reload(s);
            Assert.That(!s.Improve(FitOut.Oven) && !s.Improve(FitOut.Mixer) && s.Tomorrow() && !s.Tomorrow());
            Assert.That(s.Regulars==1 && s.OvenCount==2 && s.Price(Roll)==72);
            Assert.That(Reload(s).TimeLeft==150000 && s.Opening==140 && s.Ordered+s.Materials+s.Sales+s.Goals==0);
        }

        [TestCase(-1,false)]
        [TestCase(0,true)]
        [TestCase(1999,true)]
        [TestCase(2000,false)]
        [TestCase(10000,false)]
        public void GoldenWindowUsesTapNotTravelTime(int offset,bool good)
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Plain,1)) && s.Open());
            Bake(s,Plain,1);
            int bell=s.Elapsed+s.Remaining;
            s.Advance(s.Remaining+Math.Max(0,offset));
            Assert.That(s.Oven(0).Golden,Is.EqualTo(offset<2000));
            s=Reload(s);
            s.Advance(3400);
            Assert.That(s.UseOven(0,bell+offset) && s.TrayGolden==good);
            s=Reload(s);
            Assert.That(s.Display() && s.GoldenStock(Plain)==(good ? 1 : 0));
            s.Advance(BakeryBusiness.Restock);
            Assert.That(s.LastPrice==(good?69:55) && s.LastGolden==good);
            Assert.That(s.Premium==(good?14:0) && s.GoldenSales==(good?1:0));
            s=Reload(s);
            Assert.That(!s.Offer(Plain) && s.Sales==s.LastPrice && s.Stock(Plain)==0);
        }
        [TestCase(55,69)]
        [TestCase(90,113)]
        [TestCase(120,150)]
        public void FreshPremiumRoundsOncePerPiece(int price,int expected) =>
            Assert.That(BakeryBusiness.GoldenPrice(price),Is.EqualTo(expected));

        [Test]
        public void BothOvensCookAndCanBeCollectedIndependently()
        {
            var b=new ShopBook { equipment=4 };
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Buy(Packs(Cheese,2)) && s.Buy(Packs(Plain,3)) && s.Open());
            Bake(s,Cheese,2);
            Bake(s,Plain,3);
            Assert.That(s.FreeOven==-1 && s.Oven(0).left==8500 && s.Oven(1).left==6000);
            Assert.That(s.Space==1 && s.OnDisplay==0 && s.InProgress==5 && s.Focus==1);
            s.Advance(6000);
            s=Reload(s);
            Assert.That(s.Step==BakeStep.Ready && s.Oven(0).left==2500 && s.Batch.Id==Plain);
            Assert.That(s.UseOven(1,s.Elapsed) && !s.UseOven(0,s.Elapsed) && s.Display());
            Assert.That(s.FreeOven==1 && s.Oven(0).bread==Cheese && s.GoldenStock(Plain)==3);
            s.Advance(2500);
            Assert.That(s.UseOven() && s.Display() && s.InProgress==0);
            Assert.That(s.Sold(Cheese)==0 && s.Stock(Cheese)==2);
            s.Advance(BakeryBusiness.Restock);
            Assert.That(Reload(s).Materials==175 && s.Sold(Cheese)==1);
        }

        [Test]
        public void AlternativesWalkawaysAndUnsoldStockAreAccountedOnce()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Plain,3)) && s.Promote(Roll) && s.Open());
            Stock(s,Plain,3);
            Assert.That(!s.Offer(Roll) && s.Offer(Plain));
            Assert.That(!s.Offer(Plain) && !s.LetGo() && s.Substituted==1);
            s.Advance(13000);
            Assert.That(s.LetGo() && !s.LetGo());
            s.Advance(int.MaxValue);
            Assert.That(s.Missed==1 && s.OnDisplay==0 && s.Profit==-20);
            Assert.That(s.TodaySnacks==2 && s.Snacks==2 && s.Stock(Plain)==0);
            s=Reload(s);
            int atClose=s.Cash;
            Assert.That(!s.Advance(1000) && s.Tomorrow() && s.Snacks==2 && s.TodaySnacks==0);
            Assert.That(s.Cash==atClose && s.OnDisplay+s.UnitsSold==0);
            Assert.That(Reload(s).Profit,Is.Zero);
        }

        [Test]
        public void PlanNextBowlWhileBreadBakesWithoutSellingItOrChangingMyChosenQuantity()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Cheese,3)) && s.Buy(Packs(Roll,2)) && s.Open());
            Bake(s,Cheese,3);
            Assert.That(s.Pinned.Id==Roll && s.Portions==2 && s.Reserved(Cheese)==3);
            Assert.That(s.OnDisplay==0 && !s.Open() && s.SetPortions(1));
            Fill(s,Roll);
            s=Reload(s);
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.OnDisplay==3 && s.Portions==1 && s.MixResult.Id==Roll);
            Assert.That(s.Cash==s.Opening-230 && s.Knead() && s.Count==1);
        }

        [Test]
        public void PartialTrayStillHasDemandAndReservedPiecesAreNeverCountedTwice()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Cheese,3)) && s.Open());
            Stock(s,Cheese,1);
            Assert.That(s.NextBake().Id==Cheese && s.Portions==2);
            Bake(s,Cheese,2);
            Assert.That(s.NextBake(),Is.Null);
            Assert.That(s.Packs(Cheese)==0 && s.Reserved(Cheese)==2 && s.Sold(Cheese)==1);
            Assert.That(s.SetPrice(Cheese,-1));
            Assert.That(s.Demand(Cheese,true),Is.EqualTo(s.Demand(Cheese)));
        }

        [Test]
        public void NeverOverstockAndReserveSpaceForTrayWhileMixingAhead()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Cheese,6)) && s.Buy(Packs(Roll,1)) && s.Promote(Roll) && s.Open());
            Stock(s,Cheese,3);
            Bake(s,Cheese,3);
            Fill(s,Roll);
            Assert.That(!s.Knead() && s.SetPortions(1));
            s.Advance(s.Remaining);
            Assert.That(s.UseOven() && s.Display());
            Assert.That(s.MixResult.Id==Roll && s.Problem==BakeProblem.Full && !s.Knead());
            Assert.That(s.SetPrice(Cheese,-1) && s.LetGo());
            s.Advance(12000);
            Assert.That(s.Offer(Cheese) && s.Knead());
            Assert.That(Reload(s).Count,Is.EqualTo(1));
        }

        [Test]
        public void ASignChangesDemandAndAPriceTagTradesVolumeForMargin()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Demand(Cheese)==3 && s.Promote(Cheese) && s.Demand(Cheese)==7);
            int normal=s.Demand(Cheese,true);
            Assert.That(s.SetPrice(Cheese,1) && s.Demand(Cheese,true)<normal);
            Assert.That(s.Buy(Packs(Cheese,3)) && s.Open());
            Stock(s,Cheese,3);
            s.Advance(BakeryBusiness.Restock);
            Assert.That(s.Stock(Cheese)==3 && s.Customer==BuyerStep.Waiting && s.Limit==120);
            Assert.That(!s.Offer(Cheese) && s.LetGo() && s.PriceLosses==1);
            s.Advance(12000);
            Assert.That(s.Sales==144 && s.Stock(Cheese)==2);
            Assert.That(s.SetPrice(Cheese,BakeryBusiness.BudgetTier(Cheese,s.Limit)) && s.Offer(Cheese));
            Assert.That(Reload(s).Revenue(Cheese)==264 && s.Stock(Cheese)==1);
        }

        [Test]
        public void ACustomerCanOnlyTakeARealLoafOnceItIsSetDown()
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Plain,3)) && s.Open());
            s.Advance(30000);
            Assert.That(s.Customer==BuyerStep.Waiting && s.Wanted==Plain);
            Stock(s,Plain,2);
            Assert.That(s.Customer==BuyerStep.Looking);
            s.Advance(BakeryBusiness.Restock-1);
            Assert.That(s.Sales==0 && !s.Offer(Plain));
            s=Reload(s);
            s.Advance(1);
            Assert.That(s.Sales==55 && s.Stock(Plain)==1);
            s=Reload(s);
            s.Advance(1);
            Assert.That(Reload(s).Completed,Is.EqualTo(1));
        }

        [Test]
        public void AnEmptyTillAfterInvestingPointsToAnAffordableFirstTray()
        {
            int price=new BakeryBusiness().UpgradePrice(FitOut.Showcase);
            var record=new ShopBook { cash=price, opening=price, hours=ShopHours.Closed, elapsed=150000 };
            Assert.That(BakeryBusiness.TryRestore(record,out var s));
            Assert.That(s.Improve(FitOut.Showcase) && !s.Improve(FitOut.Showcase) && s.Tomorrow());
            Assert.That(s.Capacity==10 && s.Sample && s.Open() && s.Pinned.Id==Plain && s.Portions==1);
            Fill(s,s.Pinned.Id);
            Assert.That(s.Knead() && s.Materials==0);
        }

        [TestCase(0)]
        [TestCase(1500)]
        [TestCase(4000)]
        [TestCase(12000)]
        [TestCase(14000)]
        public void ClosingCountsEachPaidBatchOnceEvenInFlight(int runFor)
        {
            var s=new BakeryBusiness();
            Assert.That(s.Buy(Packs(Cheese,3)) && s.Open());
            s.Advance(150000-runFor-1);
            Fill(s,Cheese);
            Assert.That(s.SetPortions(2) && s.Knead());
            s.Advance(Math.Min(runFor,1500));
            if (runFor>1500)
            {
                Assert.That(s.UseOven());
                s.Advance(runFor-1500);
                if (runFor==14000) Assert.That(s.UseOven());
            }
            Assert.That(Reload(s).TimeLeft==1);
            s.Advance(4000);
            s=Reload(s);
            Assert.That(s.Snacks==2 && s.Sales==0 && s.Materials==100 && s.Profit==-100);
            Assert.That(s.InProgress+s.OnDisplay==0 && s.Packs(Cheese)==1);
            Assert.That(s.Tomorrow() && s.Snacks==2 && s.Packs(Cheese)==1);
            Assert.That(Reload(s).Cash==350 && s.PantryValue==50);
        }

        [Test]
        public void EmptyTillHasOneRealWayBackWithoutTopUps()
        {
            Assert.That(BakeryBusiness.TryRestore(new ShopBook { cash=0, opening=0 },out var s));
            Assert.That(s.Sample && !s.UsingSample && s.Open());
            Fill(s,Plain);
            Assert.That(s.SetPortions(2) && s.Problem==BakeProblem.Supplies);
            Assert.That(!s.Knead() && s.SetPortions(1) && s.UsingSample && s.Knead());
            s=Reload(s);
            Assert.That(s.Cash+s.Materials==0 && !s.Sample);
            s.Advance(2000);
            Assert.That(s.UseOven());
            s.Advance(6000);
            Assert.That(s.UseOven() && s.Display());
            s.Advance(BakeryBusiness.Visit);
            Assert.That(s.Cash==55 && !Reload(s).Sample);
        }

        [Test]
        public void SeveralWeeksFollowForecastAndMaintainCashAndStock()
        {
            var s=new BakeryBusiness();
            for (int i=0;i<35;i++)
            {
                Assert.That(s.Trend!=s.WeatherBread && s.Demand(s.Trend)>=4);
                if (s.Cash>900 && !s.Available(Bread.Melon)) Assert.That(s.Learn(Bread.Melon));
                if (s.Cash>1900 && !s.Available(Bread.Baguette)) Assert.That(s.Learn(Bread.Baguette));
                if (s.Available(Bread.Melon)) Assert.That(s.Promote(Bread.Melon));
                var first=s.Featured.Id;
                Assert.That(s.Buy(Packs(first,3)) && s.Open());
                int stop=s.Guests;
                for(int j=0;j<16 && s.Hours==ShopHours.Open && s.Completed<stop;j++)
                {
                    var id=s.Request(s.Completed);
                    if (s.Stock(id)==0 && s.TimeLeft>15000)
                    {
                        int n=Math.Min(s.BatchLimit,Math.Min(3,s.Demand(id)));
                        if (s.Packs(id)<n) Assert.That(s.Buy(Packs(id,n-s.Packs(id))));
                        Stock(s,id,n);
                    }
                    if (s.Customer==BuyerStep.Waiting && s.Stock(s.Wanted)>0)
                        Assert.That(s.SetPrice(s.Wanted,-1));
                    s.Advance(10500);
                    s=Reload(s);
                }
                s.Advance(150000);
                Assert.That(s.UnitsSold>=6 && s.Profit>0,$"No income on day {s.Day}");
                foreach(var item in new[]{FitOut.Oven,FitOut.Mixer,FitOut.Showcase})
                    if (s.Cash>s.UpgradePrice(item)+300 && s.CanImprove(item)) Assert.That(s.Improve(item));
                Assert.That(s.Tomorrow() && Reload(s).Day==i+2);
            }
            Assert.That(s.Owns(FitOut.Oven) && s.Owns(FitOut.Mixer) && s.Available(Bread.Melon));
            Assert.That(s.Regulars,Is.EqualTo(4));
        }

        [Test]
        public void RejectMalformedSnapshotsAndNeverAliasAnArray()
        {
            var s=new BakeryBusiness();
            var record=s.Snapshot();
            record.stock[1]=10;
            record.packs[1]=2;
            record.ovens[0].count=1;
            Assert.That(s.OnDisplay+s.TotalPacks+s.InProgress,Is.Zero);
            foreach (var bad in new[] {record,new ShopBook { version=ShopBook.Version+1 },new ShopBook { sold=null },
                new ShopBook { price=new int[1] },new ShopBook { day=-1 },new ShopBook { completed=6 },
                new ShopBook { pinned=(Bread)999 },new ShopBook { lastSale=(Bread)(-1) },
                new ShopBook { batch=Bread.Croissant },new ShopBook { visitTime=-1 },
                new ShopBook { materials=42 },new ShopBook { step=BakeStep.Ready },
                new ShopBook { bowl=new Mix(5,0,0) },new ShopBook { priceLosses=1 },
                new ShopBook { hours=ShopHours.Closed },new ShopBook { ovens=null },
                new ShopBook { packs=Packs(Plain,4) },new ShopBook { elapsed=1 },new ShopBook { expanded=true },
                new ShopBook { hours=ShopHours.Open, elapsed=150001 },new ShopBook { snacks=-1 },
                new ShopBook { soldGolden=Packs(Plain,1) },new ShopBook { premium=1 }})
                Assert.That(!BakeryBusiness.TryRestore(bad,out _));
        }

        static ShopBook OldDay()
        {
            var b=new ShopBook { version=1, cash=35, opening=40, featured=Cheese, pinned=Roll,
                hours=ShopHours.Open, stock=new int[9], made=new int[9], price=new int[9], sold=new int[9],
                takings=new int[9], sales=10, materials=15, completed=1, lastSale=Cheese, lastPrice=10,
                visitTime=-1900, known=2, packs=null, ovens=null };
            b.made[1]=3;
            b.stock[1]=2;
            b.takings[1]=10;
            b.sold[1]=1;
            return b;
        }

        [Test]
        public void MigratesAPaidV1TrayWithoutChargingAgainOrReplayingThePreviousSale()
        {
            var b=OldDay();
            b.step=BakeStep.InOven;
            b.batch=Roll;
            b.count=2;
            b.remaining=2000;
            b.batchTime=9000;
            b.cash-=14;
            b.materials+=14;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Elapsed==0 && s.Cash==21 && s.Stock(Cheese)==2 && s.Remaining==2000);
            Assert.That(s.Sales==10 && s.Spent(Roll)==14 && s.Spent(Cheese)==15 && s.Profit==-19);
            s=Reload(s);
            s.Advance(2000);
            Assert.That(s.UseOven() && s.Display() && s.Stock(Roll)==2 && s.Cash==21);
            s.Advance(150000);
            s=Reload(s);
            Assert.That(s.Tomorrow() && Reload(s).Materials==0 && b.stock[1]==2);
            b.cash++;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void AReadyV1PanInPausedPreparationCanOpenWithoutABlockingPickup()
        {
            var b=OldDay();
            b.hours=ShopHours.Preparing;
            b.visitTime=b.completed=b.sold[1]=b.sales=b.takings[1]=b.lastPrice=0;
            b.lastSale=Bread.None;
            b.stock[1]=b.made[1]=1;
            b.batch=Cheese;
            b.count=2;
            b.batchTime=Recipe.Get(Cheese).Seconds*1000;
            b.step=BakeStep.Ready;
            b.cash=b.opening-b.materials;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            var run=new ShopRun(s);
            Assert.That(s.Step==BakeStep.Ready && s.CanOpen && !run.CanCollect &&
                !run.Queue(WorkPlace.Oven) && !s.Advance(90000));
            Assert.That(s.Open() && run.CanCollect && s.UseOven() && s.Display());
            Assert.That(Reload(s).Stock(Cheese)==3 && s.Spent(Cheese)==15);
        }

        [Test]
        public void UnusedClueSuppliesCanBeBakedTomorrowWithoutAnotherPurchase()
        {
            var s=new BakeryBusiness();
            Assert.That(s.FollowHint(Bread.Pudding) && s.Buy(Packs(Bread.Pudding,10)) && s.Open());
            s.Advance(150000);
            Assert.That(s.Cash==0 && s.Tomorrow());
            s=Reload(s);
            Assert.That(!s.Known(Bread.Pudding) && s.Trial?.Id==Bread.Pudding && s.Open());
            Fill(s,Bread.Pudding);
            Assert.That(s.Knead() && s.Materials==50 && s.Ordered==0 && s.Packs(Bread.Pudding)==9);
            Assert.That(Reload(s).Known(Bread.Pudding));
        }

        [Test]
        public void MigratesV1SettlementExactlyOnce()
        {
            var b=OldDay();
            b.hours=ShopHours.Closed;
            b.completed=5;
            b.missed=4;
            b.visitTime=0;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Cash==35 && s.TodaySnacks==2 && s.OnDisplay==0);
            Assert.That(Reload(s).Snacks==2 && s.Tomorrow() && Reload(s).Snacks==2);
        }
    }
}
