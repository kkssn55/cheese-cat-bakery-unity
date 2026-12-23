using System;
using NUnit.Framework;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public sealed class ExpansionCoreTests
    {
        static BakeryBusiness Store(int floor=0,int staff=0,int branches=0,int tools=0,int cash=12000)
        {
            Assert.That(BakeryBusiness.TryRestore(new ShopBook { floor=floor,staff=staff,branches=branches,
                equipment=tools,cash=cash,opening=cash },out var s));
            return s;
        }

        static BakeryBusiness Reload(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var restored),s.Step.ToString());
            Assert.That(restored.Cash==s.Cash && restored.Profit==s.Profit);
            return restored;
        }

        static void Pan(BakeryBusiness s,int amount)
        {
            Assert.That(s.Buy(Packs(Bread.Loaf,amount)));
            if (s.Hours==ShopHours.Preparing) Assert.That(s.Open());
            Assert.That(s.SetPortions(amount) && s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(6000);
        }

        [Test]
        public void EachExpansionConsumesOneClosingChoiceAndChangesTomorrowsShop()
        {
            var s=Store();
            int visitors=s.Guests;
            foreach (var item in new[]{ FitOut.Floor,FitOut.Staff,FitOut.Branch,FitOut.Floor,
                FitOut.Staff,FitOut.Branch,FitOut.Oven,FitOut.Showcase,FitOut.Mixer })
            {
                int level=s.Level(item);
                Assert.That(!s.Improve(item));
                Pan(s,3);
                Assert.That(s.UseOven() && s.Display() && !s.Improve(item));
                s=IngredientStockCoreTests.Patiently(s,150000);
                s=Reload(s);
                int cash=s.Cash, price=s.UpgradePrice(item);
                Assert.That(s.Improve(item) && s.Level(item)==level+1);
                Assert.That(s.Cash==cash-price && s.Expanded);
                s=Reload(s);
                foreach(FitOut other in Enum.GetValues(typeof(FitOut))) Assert.That(!s.Improve(other));
                Assert.That(s.Tomorrow() && !s.Expanded && s.Level(item)==level+1);
            }
            // The two wings still add exactly four visitors. Repeated sales
            // in this nine-day fixture can now also attract referrals.
            Assert.That(s.Guests-s.Referred,Is.EqualTo(visitors+4));
            Assert.That(s.Referred,Is.EqualTo(2));
            Assert.That(s.OvenCount==2 && s.BatchLimit==5 && s.Capacity==10);
            foreach(FitOut item in Enum.GetValues(typeof(FitOut))) Assert.That(s.FullyBuilt(item));
        }

        [Test]
        public void TwoTraysStartOnlyOnOpeningAndUseEachPackOnce()
        {
            const Bread loaf=Bread.Loaf,cheese=Bread.Cheese;
            var s=Store(tools:4,cash:500);
            int[] basket=Packs(loaf,3);
            basket[(int)cheese]=3;
            Assert.That(s.Buy(basket) && s.CanPlanTrays);
            Assert.That(!s.Advance(60000) && s.Elapsed==0 && s.Materials==0 && s.Cash==275);
            Assert.That(s.OpenWithTrays(cheese,3,loaf,3));
            Assert.That(!s.OpenWithTrays(cheese,3,loaf,3) && !s.CanPlanTrays);
            Assert.That(s.TimeLeft==150000 && s.Oven(0).left==10000 && s.Oven(1).left==6000);
            Assert.That(s.Space==0 && s.TotalPacks==0 && s.Cash==275 && s.Materials==225);
            s=Reload(s);
            s.Advance(5999);
            Assert.That(s.Oven(1).left==1 && s.Oven(0).left==4001 && !s.UseOven(1,5999));
            s.Advance(1);
            Assert.That(s.Focus==1 && s.UseOven(1,6000) && s.Display());
            s=Reload(s);
            s.Advance(4000);
            Assert.That(s.Oven(0).Golden && s.GoldenStock(loaf)==2 && s.Sales==69);
            Assert.That(s.UseOven(0,10000) && s.Display() && s.GoldenStock(cheese)==3);
            Assert.That(Reload(s).Spent(cheese)==150 && s.Spent(loaf)==75);
        }

        [Test]
        public void RejectAnInvalidPairBeforeChangingEitherOvenOrTheTill()
        {
            const Bread loaf=Bread.Loaf;
            var s=Store(tools:4);
            Assert.That(s.Buy(Packs(loaf,5)) && s.CanPlanTrays);
            Assert.That(!s.OpenWithTrays(loaf,3,loaf,3) && !s.OpenWithTrays(loaf,1,loaf,4));
            Assert.That(!s.OpenWithTrays(loaf,0,loaf,3) && !s.OpenWithTrays(loaf,-1,loaf,2));
            Assert.That(!s.OpenWithTrays(loaf,1,(Bread)999,1) && !s.OpenWithTrays(Bread.None,2,loaf,1));
            Assert.That(!s.OpenWithTrays(loaf,3,Bread.Cheese,1));
            Assert.That(s.Hours==ShopHours.Preparing && s.TotalPacks==5 && s.InProgress==0 && s.Materials==0);
            s=Reload(s);
            Assert.That(s.TrayLimit(loaf,loaf,3)==2 && s.OpenWithTrays(loaf,2,loaf,3));
            Assert.That(s.InProgress==5 && s.Materials==125);
            s.Advance(150000);
            Assert.That(Reload(s).Snacks==5 && s.TodaySnacks==5 && s.Sales==0);
        }

        [Test]
        public void OpeningTraysRespectTheShelfTheMixerAndTheRecipeNotebook()
        {
            const Bread loaf=Bread.Loaf,roll=Bread.Croissant;
            var single=Store();
            Assert.That(single.Buy(Packs(loaf,3)) && !single.OpenWithTrays(loaf,2,loaf,1) && single.Open());
            var s=Store(tools:6);
            Assert.That(s.Buy(Packs(loaf,5)) && s.Buy(Packs(roll,5)));
            Assert.That(!s.OpenWithTrays(loaf,5,roll,2) && s.TrayLimit(roll,loaf,5)==1);
            Assert.That(s.FollowHint(Bread.Pudding) && s.Buy(Packs(Bread.Pudding,2)));
            Assert.That(!s.CanPlanTrays && !s.OpenWithTrays(loaf,1,roll,1));
            Assert.That(s.Mark(loaf) && s.CanPlanTrays && !s.OpenWithTrays(loaf,1,Bread.Pudding,1));
            Assert.That(s.Add(Ingredient.Flour) && !s.OpenWithTrays(loaf,1,roll,1));
            Assert.That(s.ReturnIngredients() && s.OpenWithTrays(loaf,5,roll,1));
            Assert.That(Reload(s).Space==0 && s.Packs(Bread.Pudding)==2 && !s.Known(Bread.Pudding));
            var full=Store(tools:7);
            Assert.That(full.Buy(Packs(loaf,10)) && full.OpenWithTrays(loaf,5,loaf,5));
            Assert.That(Reload(full).Space==0 && !full.CanPlanTrays);
        }

        [Test]
        public void ExtensionRequiresRoomAndStaffAndIsNeverBoughtOnCredit()
        {
            var s=Store(cash:25);
            Pan(s,1);
            s.Advance(150000);
            Assert.That(!s.RoomFor(FitOut.Staff) && !s.RoomFor(FitOut.Branch));
            Assert.That(!s.Improve(FitOut.Oven) && !s.Improve(FitOut.Floor) && !s.Expanded);
            Assert.That(s.Tomorrow() && s.Cash==0 && s.Sample && s.CanOpen);
            Assert.That(!BakeryBusiness.TryRestore(new ShopBook { staff=1 },out _));
            Assert.That(!BakeryBusiness.TryRestore(new ShopBook { branches=2,floor=2,staff=1 },out _));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void EveryAddedBayIsWalkableWithoutCuttingThroughTheTable(int level)
        {
            var floor=new ShopRun(Store(level)).Cook;
            float wall=ShopFloor.Left-level*ShopFloor.WingWidth;
            Assert.That(floor.WestWall,Is.EqualTo(wall).Within(.001f));
            Assert.That(!floor.Walkable(wall-.1f,0) && floor.Walkable(wall,0));
            floor.Walk(-100,1.2f);
            for(int i=0;i<360 && floor.Active;i++)
            {
                float x=floor.X,z=floor.Z;
                floor.Advance(1f/60);
                Assert.That(floor.Walkable(floor.X,floor.Z) && ShopFloor.Clear(x,z,floor.X,floor.Z));
            }
            Assert.That(!floor.Active);
            Assert.That(floor.X,Is.EqualTo(wall).Within(.001f));
            floor.Place(wall-1,0,0);
            Assert.That(floor.X,Is.EqualTo(wall).Within(.001f));
        }

        [Test]
        public void CashierMatchesTheLimitWithoutChangingTheOwnersPrice()
        {
            var s=Store(1,1);
            Assert.That(s.SetPrice(Bread.Loaf,1));
            Pan(s,3);
            Assert.That(s.UseOven() && s.Display() && s.Limit==55);
            s.Advance(BakeryBusiness.Restock);
            Assert.That(s.ClerkSales==1 && s.Sales==55 && s.Price(Bread.Loaf)==66);
            s.Advance(5200);
            Assert.That(Reload(s).ClerkSales==2 && s.Sales==121);
        }

        [Test]
        public void AssistantOnlyCarriesOnceAndNeverStealsAGoldenTap()
        {
            var s=Store(2,2);
            Pan(s,2);
            s.Advance(BakeryBusiness.GoldenMs-1);
            Assert.That(s.Oven(0).Golden && s.Delivery.Empty);
            var runner=new ShopRun(s);
            runner.Cook.Place(runner.Cook.WestWall,2.5f,0);
            Assert.That(runner.Queue(WorkPlace.Oven));
            for(int i=0;i<400 && runner.Pending>0;i++) { s.Advance(33); runner.Tick(.033f); }
            Assert.That(s.Step==BakeStep.OnTray && s.TrayGolden && s.Delivery.Empty);
            Assert.That(s.Display());
            s.Advance(16000);
            Pan(s,2);
            s.Advance(BakeryBusiness.GoldenMs);
            Assert.That(!s.Delivery.Empty && s.Focus==-1 && s.Reserved(Bread.Loaf)==2);
            s.Advance(BakeryBusiness.CarryMs-1);
            s=Reload(s);
            Assert.That(s.AssistantBatches==0 && s.Delivery.left==1 && s.OnDisplay==0);
            s.Advance(1);
            Assert.That(s.AssistantBatches==1 && s.Delivery.Empty && s.Stock(Bread.Loaf)==2);
            s.Advance(150000);
            Assert.That(Reload(s).AssistantBatches==1 && s.GoldenSales==2);
        }

        [Test]
        public void AssistantReturnsToTheOvensBeforeTakingASecondTray()
        {
            var s=Store(2,2,0,4);
            Assert.That(s.Buy(Packs(Bread.Loaf,2)) && s.Open());
            for(int i=0;i<2;i++)
            {
                Assert.That(s.SetPortions(1) && s.Add(Ingredient.Flour) && s.Knead());
                s.Advance(BakeryBusiness.KneadTime);
                Assert.That(s.UseOven());
            }
            var delayed=Reload(s);
            int first=6000-BakeryBusiness.KneadTime+BakeryBusiness.GoldenMs+BakeryBusiness.CarryMs;
            s.Advance(first);
            Assert.That(s.HelperReturn==BakeryBusiness.ReturnMs && s.AssistantBatches==1 &&
                s.Delivery.Empty && s.Oven(1).Ready);
            s.Advance(BakeryBusiness.ReturnMs-1);
            s=Reload(s);
            Assert.That(s.HelperReturn==1 && s.Delivery.Empty && s.Oven(1).Ready);
            s.Advance(1);
            Assert.That(s.HelperReturn==0 && !s.Delivery.Empty && s.Oven(1).Empty);
            s.Advance(BakeryBusiness.CarryMs);
            delayed.Advance(first+BakeryBusiness.ReturnMs+BakeryBusiness.CarryMs);
            foreach(var shop in new[] { s,delayed })
            {
                Assert.That(shop.AssistantBatches==2 && shop.Made(Bread.Loaf)==2 && shop.Sold(Bread.Loaf)==1);
                Assert.That(shop.Stock(Bread.Loaf)==1 && shop.Sales==55 && Reload(shop).HelperReturn>0);
                shop.Advance(150000);
                Assert.That(Reload(shop).HelperReturn==0);
            }
        }

        [Test]
        public void BranchSalesRequireRealUnitsRespectQuotaAndCannotBeResoldAfterReload()
        {
            var s=Store(2,2,2);
            Assert.That(!s.Ship(0) && !s.Ship(1) && !s.Ship(-1));
            Pan(s,3);
            Assert.That(s.UseOven(0,s.Elapsed) && s.Display());
            Assert.That(s.Ship(0) && s.Ship(0) && s.Ship(0) && !s.Ship(0) && !s.Ship(1));
            s=Reload(s);
            Assert.That(s.BranchIncome==3*83 && s.BranchSales(0)==249 && s.Sales==249);
            Assert.That(s.OnDisplay+s.Served==0 && s.UnitsSold==3 && s.Premium==51);
            Pan(s,1);
            Assert.That(s.UseOven() && s.Display() && !s.Ship(0));
            s.Advance(150000);
            Assert.That(s.UnitsSold==4 && s.Snacks==0 && s.ClerkSales==1);
            Assert.That(s.Tomorrow() && Reload(s).BranchIncome+s.Shipped==0 && s.Branches==2);
        }

        [Test]
        public void OneCommandStillWalksToEachWorkStationAndCanBeCancelled()
        {
            var s=Store();
            Assert.That(s.Buy(Packs(Bread.Croissant,3)) && s.Open());
            var run=new ShopRun(s);
            Assert.That(run.PrepareBatch() && !run.PrepareBatch() && run.Pending==5);
            run.Walk(0,1);
            Assert.That(run.Pending==0 && s.Packs(Bread.Croissant)==3 && s.Materials==0);
            Assert.That(run.PrepareBatch());
            for(int i=0;i<800 && run.Pending>0;i++) { s.Advance(33); run.Tick(.033f); }
            Assert.That(run.Pending==0 && run.Actions==5 && s.Step==BakeStep.InOven && s.Remaining==8000);
            Assert.That(Reload(s).Materials==120 && s.Cash==s.Opening-120);
        }

        [TestCase(0,WorkPlace.Stockroom,false)]
        [TestCase(1,WorkPlace.Stockroom,true)]
        [TestCase(1,WorkPlace.Dispatch,false)]
        [TestCase(2,WorkPlace.Dispatch,true)]
        public void WingCountersRequireARealWalkInsideTheOwnedShop(int level,WorkPlace desk,bool available)
        {
            var run=new ShopRun(Store(level));
            Assert.That(run.Queue(desk),Is.EqualTo(available));
            if (!available) { Assert.That(run.Pending,Is.Zero); return; }
            for (int n=0;n<500 && run.Reached==WorkPlace.Floor;n++)
            {
                float x=run.Cook.X,z=run.Cook.Z;
                run.Tick(1f/60);
                Assert.That(run.Cook.Walkable(run.Cook.X,run.Cook.Z) &&
                    ShopFloor.Clear(x,z,run.Cook.X,run.Cook.Z));
            }
            Assert.That(run.Reached,Is.EqualTo(desk));
            Assert.That(run.Cook.X,Is.EqualTo(desk==WorkPlace.Stockroom ?
                ShopFloor.Warehouse : ShopFloor.Dispatch).Within(.001f));
            Assert.That(run.Store.Elapsed==0 && run.Store.Cash==12000 && run.Store.InBowl==0);
        }

        [Test]
        public void WorkingThroughTodayChoosesTheFirstTicketNotAlreadyInTheOven()
        {
            var s=Store(tools:4);
            var basket=Packs(Bread.Loaf,8);
            basket[(int)Bread.Croissant]=3;
            Assert.That(s.Buy(basket) && s.Open() && s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven() && s.Oven(0).count==3 && s.Packs(Bread.Loaf)==5);
            Assert.That(s.NextBake().Id,Is.EqualTo(Bread.Croissant));
            Assert.That(s.Target.Id,Is.EqualTo(Bread.Croissant));
            Assert.That(s.SetPlan(Bread.Loaf) && s.Portions==3,"Owner can override the forecast");
        }

        [Test]
        public void NoSaleBackdatedAcrossAMissedFrameOrAnInterruptedDelivery()
        {
            var a=Store(2,2);
            Pan(a,3);
            var b=Reload(a);
            int t=BakeryBusiness.GoldenMs+BakeryBusiness.CarryMs+BakeryBusiness.Restock-1;
            a.Advance(t);
            for(int i=0;i<t;i++) b.Advance(1);
            foreach(var s in new[]{ a,b })
            {
                Assert.That(s.AssistantBatches==1 && s.OnDisplay==3 && s.Sales==0);
                s.Advance(1);
                Assert.That(s.Served==1 && s.Stock(Bread.Loaf)==2);
                Assert.That(Reload(s).ClerkSales==1);
            }
        }

        [Test]
        public void BakeryCareerPaysForAllNineChangesWithOrdinarySales()
        {
            // No injected wallet, no forced progress, no second payment per day.
            // This conservative owner bakes only the next group of orders and
            // waits to have enough money for a fresh tray before investing.
            var choices=new[] { FitOut.Floor, FitOut.Staff, FitOut.Oven, FitOut.Branch,
                FitOut.Showcase, FitOut.Mixer, FitOut.Floor, FitOut.Staff, FitOut.Branch };
            int next=0;
            var s=new BakeryBusiness();
            Assert.That(s.Cash==500);
            for(int day=1;day<=18 && next<choices.Length;day++)
            {
                var run=new ShopRun(s);
                var first=s.Featured.Id;
                int howMany=Math.Min(3,s.Cash/BakeryMenu.Cost(first));
                Assert.That(howMany>0 && s.Buy(Packs(first,howMany)) && s.Open());
                // Stop to think for one second between decisions. Movement and
                // production run on the same 30 Hz input clock as the player check.
                for(int tick=0;tick<4500;tick++)
                {
                    s.Advance(tick%3==2 ? 34 : 33);
                    run.Tick(1f/30);
                    if (tick%30!=29 || !s.Serving || run.Pending>0 || run.IsWorking) continue;
                    if (s.Step==BakeStep.Ready)
                    {
                        Assert.That(run.Queue(WorkPlace.Oven) && run.Queue(WorkPlace.Display));
                        continue;
                    }
                    if (s.Step!=BakeStep.Empty || s.Space==0 || s.Wanted==Bread.None) continue;
                    var id=s.Wanted;
                    if (s.Stock(id)>0)
                    {
                        if (s.Customer==BuyerStep.Waiting)
                            Assert.That(s.SetPrice(id,BakeryBusiness.BudgetTier(id,s.Limit)) && s.Offer(id));
                        continue;
                    }
                    if (s.TimeLeft<24000) continue;
                    int quantity=0;
                    while(quantity<3 && quantity<s.Space && s.Request(s.Completed+quantity)==id) quantity++;
                    int missing=quantity-s.Packs(id);
                    if (missing>0) Assert.That(s.Buy(Packs(id,missing)),"Cannot afford a tray on day "+day);
                    Assert.That(s.SetPlan(id) && s.SetPortions(quantity) && run.PrepareBatch());
                }
                Assert.That(s.Hours==ShopHours.Closed && s.Profit>0 && s.Served>=6,
                    $"Day {day} served {s.Served} for {s.Profit}G");
                var choice=choices[next];
                int price=s.UpgradePrice(choice);
                if (s.Cash>=price+150)
                {
                    Assert.That(s.Improve(choice));
                    TestContext.Out.WriteLine($"Day {day}: served={s.Served} profit={s.Profit} investment={choice} cash={s.Cash}");
                    next++;
                }
                s=Reload(s);
                Assert.That(s.Tomorrow());
            }
            Assert.That(next,Is.EqualTo(choices.Length));
            Assert.That(s.FloorLevel==2 && s.Staff==2 && s.Branches==2 && s.OvenCount==2);
        }

        [Test]
        public void GatheringForTheNextOrderDoesNotStealTheGoldenWindow()
        {
            var s=new BakeryBusiness();
            var order=Packs(Bread.Loaf,3);
            order[(int)Bread.Croissant]=3;
            Assert.That(s.Buy(order) && s.Open() && s.Add(Ingredient.Flour) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.UseOven());
            s.Advance(5900);
            var run=new ShopRun(s);
            Assert.That(run.CanGather && run.Gather() && run.Pending==3);
            s.Advance(101);
            Assert.That(run.CanCollect && run.Queue(WorkPlace.Oven) && run.Queue(WorkPlace.Display));
            Assert.That(!run.CanCollect);
            for(int i=0;i<560 && run.Pending>0;i++) { s.Advance(33); run.Tick(.033f); }
            Assert.That(run.Pending==0 && s.GoldenStock(Bread.Loaf)==3);
            Assert.That(s.Materials==75 && s.InBowl==3 && s.MixResult.Id==Bread.Croissant);
            Assert.That(Reload(s).Packs(Bread.Croissant)==3);
        }
    }
}
