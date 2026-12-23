using NUnit.Framework;
using static CheeseCat.IngredientStock;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public class FurnitureEffectCoreTests
    {
        const int Bench=1, Flowers=2, Lamp=4, FullSet=7;
        // A picnic day of the third week. The group asks for loaves, which need no milk.
        const int Picnic=17;
        const long Noon=1700000000;
        const int Hour=3600;

        // Three tables. Every bit of the mask is one piece, standing on its own table.
        static ShopBook Room(int day,int mask,int loaves=0)
        {
            var b=new ShopBook {day=day,floor=2,equipment=1,cash=2000,opening=2000};
            Shelve(b,Bread.Loaf,loaves);
            b.ledger.owned=mask;
            for(int i=0;i<3;i++)
                if ((mask>>i&1)!=0) b.ledger.places[i]=(Furniture)(i+1);
            return b;
        }

        static void Shelve(ShopBook b,Bread id,int n)
        {
            b.stock[(int)id]+=n;
            b.made[(int)id]+=n;
            b.openingPantry+=n*BakeryMenu.Cost(id);
            b.materials+=n*BakeryMenu.Cost(id);
        }

        static int OwnTip(int mask,int table) => (mask>>table&1)==0 ? 0 : table==1 ? 12 : table==2 ? 5 : 0;

        // No time passes on the way, so only this plate can change the till.
        static void Serve(BakeryBusiness s,int table,bool snack)
        {
            int quote=s.TableQuote(table,snack), cash=s.Cash, sales=s.Sales, income=s.TableIncome;
            var run=new ShopRun(s);
            Assert.That(run.DeliverTo(table,snack) && s.TableQuote(table,snack)==quote,"The price moved during the walk");
            for(int i=0;i<900 && s.TableRun>=0;i++) run.Tick(1f/30);
            Assert.That(s.TableRun,Is.EqualTo(-1));
            Assert.That(s.Table(table).paid,Is.EqualTo(quote));
            Assert.That(s.Cash-cash==quote && s.Sales-sales==quote && s.TableIncome-income==quote);
        }

        [Test]
        public void ADecoratedRoomOnlyPaysItsOwnTipsInTheFirstWeek([Range(1,7)] int day,[Range(0,7)] int mask)
        {
            var s=Resume(Room(day,mask,1));
            var bare=Resume(Room(day,0));
            Assert.That(s.SetTip+s.Comfort+s.CheckoutBoost==0 && s.VisitMs==BakeryBusiness.Visit);
            for(int i=0;i<s.Guests;i++)
                Assert.That(s.Profile(i).patienceMs,Is.EqualTo(bare.Profile(i).patienceMs));
            for(int i=0;i<3;i++) Assert.That(s.PlateTip(i),Is.EqualTo(OwnTip(mask,i)));
            Assert.That(s.Promote(Bread.Loaf) && s.PlanTable(2,Bread.Loaf) && s.Open());
            Assert.That(s.TableQuote(2,false),Is.EqualTo(55+OwnTip(mask,2)));
            Serve(s,2,false);
        }

        [Test]
        public void AnOldShopGetsTheEffectsOnTheMorningAfterTheUpdate()
        {
            var b=Room(20,FullSet);
            b.since=21;
            var s=Resume(b);
            Assert.That(s.SetTip+s.Comfort+s.CheckoutBoost==0 && s.PlateTip(1)==12 && s.VisitMs==BakeryBusiness.Visit);
            Assert.That(s.Refill(Bread.Loaf,1) && s.Open());
            s.Advance(150000);
            Assert.That(s.Tomorrow());
            s=Resume(s.Snapshot());
            Assert.That(s.SetTip==10 && s.Comfort==6000 && s.PlateTip(1)==22 && s.VisitMs==1920+432);
        }

        [TestCase(0,0,0,1080,800)]
        [TestCase(Bench,0,4000,1080,800)]
        [TestCase(Flowers,0,0,1080,800)]
        [TestCase(Lamp,0,0,648,480)]
        [TestCase(Bench+Flowers,4,4000,1080,800)]
        [TestCase(Bench+Lamp,4,4000,648,480)]
        [TestCase(Flowers+Lamp,4,0,648,480)]
        [TestCase(FullSet,10,6000,432,320)]
        public void EveryRoomFromTheSecondWeek(int mask,int setTip,int comfort,int browse,int till)
        {
            var b=Room(8,mask,1);
            // A clerk this tired takes 0.8 s per customer in a bare room.
            b.staff=1;
            b.ledger.team[0].fatigue=90*BakeryBusiness.WorkPerPoint;
            var s=Resume(b);
            Assert.That(s.FurnitureSet,Is.EqualTo((mask&1)+(mask>>1&1)+(mask>>2)));
            for(int i=0;i<3;i++) Assert.That(s.PlateTip(i),Is.EqualTo(OwnTip(mask,i)+setTip),"Table "+i);
            var bare=Resume(Room(8,0));
            for(int i=0;i<s.Guests;i++)
                Assert.That(s.Profile(i).patienceMs-bare.Profile(i).patienceMs,Is.EqualTo(comfort),"Guest "+i);

            // The walk from the door is never shorter, only the look around and the till.
            Assert.That(s.Open());
            s.Advance(BakeryBusiness.Arrival-1);
            Assert.That(s.Customer,Is.EqualTo(BuyerStep.Entering));
            s.Advance(browse);
            Assert.That(s.Customer,Is.EqualTo(BuyerStep.Looking));
            s.Advance(1);
            Assert.That(s.Customer==BuyerStep.Waiting && s.UnitsSold==0 && s.VisitMs==BakeryBusiness.Arrival+browse);
            s=Resume(s.Snapshot());
            s.Advance(till-1);
            Assert.That(s.UnitsSold,Is.EqualTo(0));
            s.Advance(1);
            Assert.That(s.UnitsSold==1 && s.ClerkSales==1 && s.LastPrice==55);
        }

        [TestCase(0,400)]
        [TestCase(Lamp,240)]
        [TestCase(FullSet,160)]
        public void TheLampShortensTheTillOfAHalfTiredClerkToo(int mask,int till)
        {
            var b=Room(8,mask,1);
            b.staff=1;
            b.ledger.team[0].fatigue=60*BakeryBusiness.WorkPerPoint;
            var s=Resume(b);
            Assert.That(s.Open());
            s.Advance(s.VisitMs+till-1);
            Assert.That(s.UnitsSold,Is.EqualTo(0));
            s.Advance(1);
            Assert.That(s.UnitsSold,Is.EqualTo(1));
        }

        [TestCase(0,10000)]
        [TestCase(Bench,14000)]
        [TestCase(Flowers+Lamp,10000)]
        [TestCase(FullSet,16000)]
        public void AGuestWithoutTheMoneyThinksItOverForExactlyTheirPatience(int mask,int patience)
        {
            var s=Resume(Room(8,mask,1));
            Assert.That(s.SetPrice(Bread.Loaf,1) && s.Open());
            s.Advance(s.VisitMs);
            Assert.That(s.Negotiating && s.NegotiationLeft==patience);
            s.Advance(patience-1);
            s=Resume(s.Snapshot());
            Assert.That(s.Missed,Is.EqualTo(0));
            s.Advance(1);
            Assert.That(s.Missed==1 && s.PriceLosses==1 && s.Stock(Bread.Loaf)==1);
        }

        // Twice the patience of 12 s (picky) or 25 s (group), each longer in a comfortable room.
        [TestCase(BakeryBusiness.PickySlot,0,24000)]
        [TestCase(BakeryBusiness.PickySlot,Bench,32000)]
        [TestCase(BakeryBusiness.PickySlot,FullSet,36000)]
        [TestCase(BakeryBusiness.PartySlot,0,50000)]
        [TestCase(BakeryBusiness.PartySlot,Bench,58000)]
        [TestCase(BakeryBusiness.PartySlot,FullSet,62000)]
        public void ComfortAlsoHoldsTheGuestsWhoLeaveByThemselves(int slot,int mask,int stay)
        {
            var b=Room(Picnic,mask);
            b.hours=ShopHours.Open;
            b.elapsed=BakeryBusiness.DoorTime(slot);
            b.completed=b.missed=slot;
            b.ledger.party=PartyOrder.Booked;
            var s=Resume(b);
            s.Advance(s.VisitMs);
            Assert.That(s.WillLeave && s.LeavesIn==stay);
            s.Advance(stay-1);
            s=Resume(s.Snapshot());
            Assert.That(s.Completed==slot && s.LeavesIn==1);
            s.Advance(1);
            Assert.That(s.Completed==slot+1 && s.Missed==slot+1);
        }

        [Test]
        public void ThePriceOnTheTableIsTheMoneyInTheTill([Range(0,7)] int mask,[Values(7,8,Picnic)] int day,
            [Values(false,true)] bool golden,[Values(false,true)] bool snack)
        {
            int pieces=(mask&1)+(mask>>1&1)+(mask>>2);
            int setTip=day==7 || pieces<2 ? 0 : pieces==2 ? 4 : 10;
            int bread=golden ? snack ? 83 : 69 : snack ? 66 : 55;
            for(int table=0;table<3;table++)
            {
                var b=Room(day,mask,2);
                b.snacks=1;
                if (golden) b.golden[(int)Bread.Loaf]=1;
                var s=Resume(b);
                // The tag at the counter has no say at the tables.
                Assert.That(s.PlanTable(table,Bread.Loaf) && s.SetPrice(Bread.Loaf,-1) && s.Open());
                Assert.That(s.TableQuote(table,snack),Is.EqualTo(bread+OwnTip(mask,table)+setTip));
                Serve(s,table,snack);
                s=Resume(s.Snapshot());
                Assert.That(s.ServiceTips==OwnTip(mask,table)+setTip && s.Snacks==(snack ? 0 : 1));
                Assert.That(s.Revenue(Bread.Loaf)==bread && s.Premium==(golden ? bread-(snack ? 66 : 55) : 0));
            }
        }

        [Test]
        public void TenPlatesInAFullRoomAddUpAtClosing()
        {
            var b=Room(8,FullSet,10);
            // Nobody at the counter wants a loaf, so all ten go to the tables.
            b.featured=Bread.Cheese;
            var s=Resume(b);
            for(int i=0;i<3;i++) Assert.That(s.PlanTable(i,Bread.Loaf));
            Assert.That(s.SeatLimit==10 && s.Open());
            int plates=0;
            for(int step=0;step<150 && s.HasTablesLeft;step++)
            {
                for(int i=0;i<3;i++)
                    if (s.CanSetAside(i)) { Serve(s,i,false); plates++; }
                s=Resume(s.Snapshot());
                s.Advance(1000);
            }
            // Bench 4 x 10, flowers 2 x 22, lamp 4 x 15.
            Assert.That(plates==10 && s.TableTips(0)==40 && s.TableTips(1)==44 && s.TableTips(2)==60);
            s.Advance(s.TimeLeft);
            s=Resume(s.Snapshot());
            Assert.That(s.ServiceTips==144 && s.Sales==694 && s.TableIncome==694 && s.Cash==2694 && s.Profit==444);
        }

        [Test]
        public void StoringAPieceBeforeOpeningTakesItsShareOfTheRoomAway()
        {
            var s=Resume(Room(8,FullSet,2));
            Assert.That(s.PlaceFurniture(2,Furniture.Plain) && s.HasFurniture(Furniture.Lamp));
            s=Resume(s.Snapshot());
            Assert.That(s.FurnitureSet==2 && s.PlateTip(0)==4 && s.PlateTip(1)==16 && s.PlateTip(2)==4);
            Assert.That(s.Comfort==4000 && s.CheckoutBoost==0 && s.VisitMs==BakeryBusiness.Visit);
            // The bench moves over the flowers. One piece is left, the two others are in storage.
            Assert.That(s.PlaceFurniture(1,Furniture.Bench) && s.FurnitureSet==1 && s.SetTip==0 && s.Comfort==4000);
            Assert.That(s.PlaceFurniture(1,Furniture.Plain) && s.FurnitureSet+s.SetTip+s.Comfort+s.CheckoutBoost==0);
            // Nothing is lost: the same three pieces make the same room again.
            for(int i=0;i<3;i++) Assert.That(s.PlaceFurniture(i,(Furniture)(3-i)));
            Assert.That(s.SetTip==10 && s.Comfort==6000 && s.CheckoutBoost==60 && s.PlateTip(0)==15 && s.PlateTip(2)==10);
            Assert.That(s.PlaceFurniture(0,Furniture.Plain) && s.PlanTable(0,Bread.Loaf) && s.Open());
            Assert.That(!s.PlaceFurniture(0,Furniture.Lamp) && !s.PlaceFurniture(1,Furniture.Plain));
            Assert.That(s.TableQuote(0,false),Is.EqualTo(59));
            Serve(s,0,false);
            s.Advance(BakeryBusiness.Visit-1);
            Assert.That(s.Customer==BuyerStep.Looking && s.Served==0);
            s.Advance(1);
            Assert.That(Resume(s.Snapshot()).Served,Is.EqualTo(1));
        }

        [Test]
        public void APieceInStorageDoesNothingUntilItStandsInTheRoom()
        {
            var s=Resume(Room(8,0));
            for(int i=0;i<3;i++)
            {
                Assert.That(s.BuyFurniture((Furniture)(i+1)) && s.FurnitureSet==i);
                Assert.That(s.PlaceFurniture(i,(Furniture)(i+1)) && s.FurnitureSet==i+1);
                Assert.That(s.SetTip,Is.EqualTo(new[] {0,4,10}[i]));
            }
            s=Resume(s.Snapshot());
            Assert.That(s.Cash==2000-580 && s.Comfort==6000 && s.CheckoutBoost==60);
        }

        static BakeryBusiness Solo(int reputation=50,int day=1,int loaves=0)
        {
            var b=new ShopBook {day=day};
            Shelve(b,Bread.Loaf,loaves);
            b.ledger.reputation=reputation;
            var s=Resume(b);
            Assert.That(s.Stamp(Noon,true));
            return s;
        }

        // The gift at the lowest reputation, times one to five.
        [TestCase(8*Hour-1,0)]
        [TestCase(8*Hour,20)]
        [TestCase(24*Hour-1,20)]
        [TestCase(24*Hour,40)]
        [TestCase(72*Hour-1,40)]
        [TestCase(72*Hour,60)]
        [TestCase(300*24*Hour,60)]
        public void TheReturnGiftGrowsWithTheNightsAwayAndTheReputation(int gap,int gift)
        {
            var reputations=new[] {20,50,70,85,97};
            foreach(int day in new[] {1,8,40})
                for(int tier=0;tier<5;tier++)
                {
                    var s=Solo(reputations[tier],day);
                    int due=gift*(1+tier);
                    Assert.That(s.ReputationTier,Is.EqualTo(tier));
                    Assert.That(s.ReturnAt(Noon+gap),Is.EqualTo(due>0));
                    Assert.That(s.Rewards==due && s.ReturnNote.gift==due && s.ReturnNote.Pending==(due>0));
                    Assert.That(s.Cash==500 && s.Sales==0 && s.Profit==0 && s.Collected==0 && s.EarnedToday==0);
                    Assert.That(Resume(s.Snapshot()).Rewards,Is.EqualTo(due));
                }
        }

        [Test]
        public void AFirstLaunchHasNothingToComeBackFrom()
        {
            var s=new BakeryBusiness();
            Assert.That(!s.ReturnAt(Noon) && s.Rewards==0);
            Assert.That(s.ReturnAt(Noon+8*Hour) && s.Rewards==40);
        }

        [TestCase(ShopHours.Preparing)]
        [TestCase(ShopHours.Open)]
        [TestCase(ShopHours.Closed)]
        public void ASoloOwnerFindsTheGiftAtAnyHourAndCanClaimIt(ShopHours hours)
        {
            var s=Solo(loaves:1);
            if (hours!=ShopHours.Preparing) Assert.That(s.Open());
            if (hours==ShopHours.Closed) s.Advance(150000);
            Assert.That(s.Hours==hours && s.Stamp(Noon+1,true));
            int cash=s.Cash, purse=s.Rewards;
            Assert.That(s.ReturnAt(Noon+1+24*Hour) && s.ReturnNote.gift==80 && s.Rewards==purse+80);
            // The neighbour also bought the loaf of the open shop. Only that is a sale.
            int sold=hours==ShopHours.Open ? 44 : 0;
            Assert.That(s.AwayIncome==sold && s.Cash==cash+sold);
            s=Resume(s.Snapshot());
            s.DismissReturn();
            int profit=s.Profit, sales=s.Sales;
            Assert.That(s.CollectRewards() && s.Cash==cash+sold+purse+80 && s.Collected==purse+80 && s.Rewards==0);
            Assert.That(!s.CollectRewards() && s.Profit==profit && s.Sales==sales);
            Assert.That(Resume(s.Snapshot()).Cash,Is.EqualTo(cash+sold+purse+80));
        }

        [Test]
        public void TheGiftDoesNotDependOnConsignment()
        {
            var s=Solo(loaves:2);
            s.ToggleConsignment();
            Assert.That(s.Open() && s.Stamp(Noon+1,false) && s.ReturnAt(Noon+1+8*Hour));
            Assert.That(s.Rewards==40 && s.AwaySold==0 && s.Stock(Bread.Loaf)==2 && s.Cash==500);
        }

        [Test]
        public void ASecondNightOnTheSameBusinessDayBringsNoSecondGift()
        {
            var s=Solo(loaves:1);
            long time=Noon;
            // An afternoon away is not a night and does not use the gift up.
            Assert.That(!s.ReturnAt(time+=8*Hour-1) && s.Rewards==0);
            Assert.That(s.ReturnAt(time+=8*Hour) && s.Rewards==40);
            s=Resume(s.Snapshot());
            s.DismissReturn();
            Assert.That(!s.ReturnAt(time+=72*Hour) && s.Rewards==40 && !s.ReturnNote.Pending);
            Assert.That(s.Open() && s.Stamp(time,false) && !s.ReturnAt(time+=72*Hour) && s.Rewards==40);
            s.Advance(150000);
            int purse=s.Rewards;
            Assert.That(!Resume(s.Snapshot()).ReturnAt(time+72*Hour) && s.Stamp(time,true));
            // Unclaimed credit crosses the night, and the new day has a gift of its own.
            Assert.That(s.Tomorrow() && s.Rewards==purse && s.ReturnAt(time+=72*Hour));
            Assert.That(s.ReturnNote.gift==60*(1+s.ReputationTier) && s.Rewards==purse+s.ReturnNote.gift);
            Assert.That(Resume(s.Snapshot()).CollectRewards());
        }

        [Test]
        public void AClockMovedBackGivesNothingAndCannotReplayANight()
        {
            var s=Solo();
            Assert.That(!s.ReturnAt(Noon-72*Hour) && !s.Stamp(Noon-72*Hour,true) && !s.ReturnAt(Noon) && s.LastSeen==Noon);
            Assert.That(!s.ReturnAt(Noon+8*Hour-1) && s.Rewards==0);
            long time=Noon+8*Hour-1;
            Assert.That(s.ReturnAt(time+=8*Hour) && s.Rewards==40 && s.Refill(Bread.Loaf,1) && s.Open());
            s.DismissReturn();
            s.Advance(150000);
            Assert.That(s.Tomorrow());
            int purse=s.Rewards;
            s=Resume(s.Snapshot());
            Assert.That(!s.Stamp(Noon,true) && !s.ReturnAt(Noon) && !s.ReturnAt(time) && !s.ReturnAt(time+1) && s.Rewards==purse);
            Assert.That(s.ReturnAt(time+1+8*Hour) && s.Rewards==purse+40);
        }

        [Test]
        public void AnOldShopGetsItsFirstGiftOnTheMorningAfterTheUpdate()
        {
            var b=new ShopBook {day=3,since=4};
            Shelve(b,Bread.Loaf,1);
            b.ledger.lastSeen=Noon;
            var s=Resume(b);
            Assert.That(!s.ReturnAt(Noon+72*Hour) && s.Rewards==0 && s.Open());
            s.Advance(150000);
            int purse=s.Rewards;
            Assert.That(s.Tomorrow() && s.ReturnAt(Noon+80*Hour) && s.Rewards==purse+20*(1+s.ReputationTier));
        }

        [Test]
        public void ANightAwayCountsEvenIfTheLastSummaryWasNeverClosed()
        {
            // The phone is put away while the summary of a lunch break is still on the screen.
            var s=Solo(loaves:3);
            Assert.That(s.Open() && s.Stamp(Noon+1,true) && s.ReturnAt(Noon+1+Hour));
            Assert.That(s.ReturnNote.Pending && s.ReturnNote.sold==2 && s.Rewards==0);
            s=Resume(s.Snapshot());
            s.ReturnAt(Noon+1+25*Hour);
            Assert.That(s.Rewards,Is.EqualTo(80),"First real night away of this business day");
            Assert.That(Resume(s.Snapshot()).CollectRewards());
        }

        [Test]
        public void WhatIsGoodForTomorrowOnlyIsAnnouncedOneDayAhead()
        {
            // Milk keeps for two days, butter for three and flour for five.
            var s=new BakeryBusiness();
            Assert.That(s.Refill(Bread.Croissant,2) && s.Inventory(Flour)==4 && s.Inventory(Milk)==2);
            var today=new[] {0,2,2,0,4};
            var next=new[] {2,2,0,4,0};
            for(int d=0;d<5;d++)
            {
                s=Resume(s.Snapshot());
                Assert.That(s.Day==d+1 && s.Expiring==today[d] && s.ExpiringNext==next[d],$"Day {d+1}: {s.Expiring}, {s.ExpiringNext}");
                // Without milk there are no rolls. Yeast for a loaf opens the shop and keeps until day 7.
                if (d==2) Assert.That(s.BuySupply(Special(Bread.Loaf),1));
                Assert.That(s.Open());
                s.Advance(150000);
                Assert.That(s.WasteCount==today[d] && s.Tomorrow());
            }
        }

        [Test]
        public void FreshMilkIsForecastSeparatelyAndTheOldestIsUsedFirst()
        {
            var s=Resume(new ShopBook {cash=2000,opening=2000});
            Assert.That(s.Refill(Bread.Croissant,2) && s.Open());
            s.Advance(150000);
            Assert.That(s.Tomorrow() && s.BuySupply(Milk,3) && s.Expiring==2 && s.ExpiringNext==3+2);
            Assert.That(s.Open() && s.SetPortions(1));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.Add(Ingredient.Flour) && s.Knead());
            // The old milk goes into the bowl. The butter of the roll was due tomorrow.
            Assert.That(s.Expiring==1 && s.ExpiringNext==3+1);
            Assert.That(Resume(s.Snapshot()).ExpiringNext==4);
        }

        [Test]
        public void RefrigeratedStockJoinsTheForecastOfTheNextDay()
        {
            var s=Resume(new ShopBook {cash=2000,opening=2000,floor=1,staff=1});
            Assert.That(s.Assign(0,Duty.Rest) && s.Refill(Bread.Croissant,10) && s.ExpiringNext==10 && s.Open());
            s.Advance(150000);
            Assert.That(s.Tomorrow() && s.Expiring==10 && s.ExpiringNext==10 && s.Assign(0,Duty.Pantry) && s.Open());
            int promised=s.ExpiringNext;
            s.Advance(150000);
            Assert.That(s.Preserved>0 && s.WasteCount==10-s.Preserved);
            int kept=s.Preserved;
            Assert.That(s.Tomorrow() && s.Expiring==promised+kept && s.ExpiringNext==0);
        }

        // Only loaves in the pantry: two single buyers, the group, three picnic guests and one more.
        static BakeryBusiness PartyDay(int loaves,bool booked,int kits=3,int branches=0)
        {
            var b=new ShopBook {day=Picnic,equipment=1,cash=2000,opening=2000,featured=Bread.Cheese,
                floor=branches,staff=branches,branches=branches};
            Shelve(b,Bread.Loaf,loaves);
            var s=Resume(b);
            Assert.That(s.PartyBread==Bread.Loaf && s.PartyState==PartyOrder.None);
            if (kits>0) Assert.That(s.Buy(Packs(Bread.Loaf,kits)));
            if (booked) Assert.That(s.BookParty(true));
            return Resume(s.Snapshot());
        }

        [Test]
        public void TheBakingPlanHasAPieceForEveryoneAndThreeForTheGroup([Range(0,10)] int shelf,[Values(false,true)] bool booked)
        {
            var s=PartyDay(shelf,booked);
            int missing=(booked ? 9 : 7)-shelf;
            Assert.That(s.Guests==15 && s.Orders(Bread.Loaf,0)==(booked ? 9 : 7));
            Assert.That(s.NextBake()?.Id,Is.EqualTo(missing>0 ? Bread.Loaf : (Bread?)null));
            if (missing<=0) return;
            Assert.That(s.SetPlan(Bread.Loaf));
            Assert.That(s.Portions,Is.EqualTo(System.Math.Min(3,System.Math.Min(missing,s.Space))));
        }

        [Test]
        public void TheGroupComesBeforeTheAfternoonGuestsInThePlan([Values(false,true)] bool booked)
        {
            // Loaves up to the ninth visitor, then cheese bread for the three after them.
            int needed=booked ? 8 : 6;
            for(int shelf=needed-1;shelf<=needed;shelf++)
            {
                var s=PartyDay(shelf,booked);
                Assert.That(s.Promote(Bread.Croissant) && s.Buy(Packs(Bread.Cheese,3)));
                Assert.That(s.NextBake().Id,Is.EqualTo(shelf<needed ? Bread.Loaf : Bread.Cheese),$"{shelf} loaves");
            }
        }

        [Test]
        public void AcceptingAndDecliningTheGroupChangesTheSuggestedTray()
        {
            var s=PartyDay(6,false);
            Assert.That(s.SetPlan(Bread.Loaf) && s.Portions==1 && s.BookParty(true) && s.Portions==3);
            Assert.That(s.BookParty(false) && s.Portions==1 && s.NextBake().Id==Bread.Loaf);
        }

        [Test]
        public void ATrayInTheOvenCountsForTheGroup()
        {
            // Six on the shelf and three in the oven are the nine loaves of this day.
            var s=PartyDay(6,true,6);
            Assert.That(s.SetPlan(Bread.Loaf) && s.Open() && s.Add(Ingredient.Flour) && s.Knead());
            Assert.That(s.NextBake(),Is.Null,"On the board");
            s.Advance(1500);
            Assert.That(s.UseOven() && s.NextBake()==null && s.Packs(Bread.Loaf)==3,"In the oven");
        }

        [Test]
        public void ADayBakedByThePlanServesEveryoneAndLeavesNothing([Values(false,true)] bool booked,[Values(12,Picnic,22)] int day)
        {
            // A clerk meets the pupils' smaller budgets, so nobody leaves over the price.
            var s=Resume(new ShopBook {day=day,equipment=7,floor=1,staff=1,cash=3000,opening=3000});
            Assert.That(s.Buy(Packs(Bread.Loaf,15)) && s.Buy(Packs(Bread.Croissant,15)) && s.Buy(Packs(Bread.Cheese,15)));
            if (booked) Assert.That(s.BookParty(true));
            Assert.That(s.Open());
            while(s.Hours==ShopHours.Open)
            {
                var next=s.NextBake();
                if (s.Step==BakeStep.Dough) Assert.That(s.UseOven());
                else if (s.Step==BakeStep.Ready) Assert.That(s.UseOven() && s.Display());
                else if (s.HandsFree && s.FreeOven>=0 && next!=null && s.Space>0)
                {
                    Assert.That(s.SetPlan(next.Id));
                    var mix=next.Ingredients;
                    for(int i=0;i<mix.flour;i++) Assert.That(s.Add(Ingredient.Flour));
                    for(int i=0;i<mix.milk;i++) Assert.That(s.Add(Ingredient.Milk));
                    Assert.That(s.Knead(),$"{next.Id} x{s.Portions}: {s.Problem}");
                }
                else s.Advance(100);
            }
            Assert.That(s.PartyState,Is.EqualTo(booked ? PartyOrder.Served : PartyOrder.None));
            Assert.That(s.Guests==17 && s.Served==17 && s.UnitsSold==(booked ? 19 : 17) && s.TodaySnacks==0,
                $"{s.Served} served, {s.TodaySnacks} left");
            Resume(s.Snapshot());
        }

        static void Leave(BakeryBusiness s,int hours=30)
        {
            Assert.That(s.Stamp(s.LastSeen+Noon,true) && s.ReturnAt(s.LastSeen+hours*Hour));
        }

        [Test]
        public void ConsignmentLeavesThreePiecesForABookedGroup([Range(0,10)] int shelf,[Values(false,true)] bool booked)
        {
            var s=PartyDay(shelf,booked,shelf==0 ? 1 : 0);
            Assert.That(s.Open());
            Leave(s);
            int offered=booked ? System.Math.Max(0,shelf-3) : shelf;
            Assert.That(s.AwaySold,Is.EqualTo(System.Math.Min(8,offered)));
            Assert.That(s.Stock(Bread.Loaf)==shelf-s.AwaySold && s.AwayIncome==44*s.AwaySold);
            Resume(s.Snapshot());
        }

        [Test]
        public void OnlyTheBreadOfTheGroupIsHeldAlsoWhenItIsTodaysSpecial([Values(Bread.Loaf,Bread.Cheese)] Bread sign)
        {
            var b=new ShopBook {day=Picnic,equipment=1,featured=sign};
            Shelve(b,Bread.Loaf,4);
            Shelve(b,Bread.Cheese,2);
            var s=Resume(b);
            Assert.That(s.BookParty(true) && s.Open());
            Leave(s);
            Assert.That(s.AwaySold==3 && s.Stock(Bread.Loaf)==3 && s.Stock(Bread.Cheese)==0);
            Resume(s.Snapshot());
        }

        [Test]
        public void TheHeldPiecesReachTheGroupAndTheRestIsFreeAfterwards()
        {
            var s=PartyDay(10,true,0);
            // Five single buyers stand in front of the group.
            Assert.That(s.Promote(Bread.Loaf) && s.Open());
            while(s.TimeLeft>0 && s.Completed<BakeryBusiness.PartySlot) s.Advance(100);
            Assert.That(s.Stock(Bread.Loaf)==5 && s.PartyState==PartyOrder.Booked);
            Leave(s);
            Assert.That(s.AwaySold==2 && s.Stock(Bread.Loaf)==3);
            s=Resume(s.Snapshot());
            s.DismissReturn();
            while(s.TimeLeft>0 && s.PartyState==PartyOrder.Booked) s.Advance(100);
            Assert.That(s.PartyState==PartyOrder.Served && s.LastPrice==3*55 && s.Stock(Bread.Loaf)==0);

            // The same order collected first: what is left over belongs to nobody.
            s=PartyDay(10,true,0);
            Assert.That(s.Promote(Bread.Loaf) && s.Open());
            while(s.TimeLeft>0 && s.PartyState==PartyOrder.Booked) s.Advance(100);
            Assert.That(s.Stock(Bread.Loaf),Is.EqualTo(2));
            Leave(s);
            Assert.That(s.AwaySold==2 && s.Stock(Bread.Loaf)==0);
            Resume(s.Snapshot());
        }

        [Test]
        public void AGroupThatGaveUpReleasesItsPieces()
        {
            var b=Room(Picnic,0,2);
            b.hours=ShopHours.Open;
            b.elapsed=BakeryBusiness.DoorTime(BakeryBusiness.PartySlot);
            b.completed=b.missed=BakeryBusiness.PartySlot;
            b.ledger.party=PartyOrder.Booked;
            var s=Resume(b);
            s.Advance(s.VisitMs+50000);
            Assert.That(s.PartyState==PartyOrder.Failed && s.Stock(Bread.Loaf)==2);
            Leave(s);
            Assert.That(s.AwaySold==2 && s.Stock(Bread.Loaf)==0);
        }

        [Test]
        public void TheOwnerMayStillSendOrServeTheBookedPieces()
        {
            var s=PartyDay(3,true,0,1);
            Assert.That(s.Open());
            Leave(s);
            Assert.That(s.AwaySold==0 && s.Stock(Bread.Loaf)==3);
            s.DismissReturn();
            for(int i=1;i<=3;i++) Assert.That(s.CanShip(0) && s.Ship(0) && s.Stock(Bread.Loaf)==3-i);
            Assert.That(s.PartyState==PartyOrder.Booked && Resume(s.Snapshot()).Shipped==3);

            var b=Room(Picnic,0,3);
            b.window.menu=Bread.Loaf;
            s=Resume(b);
            Assert.That(s.BookParty(true) && s.Open());
            Serve(s,0,false);
            Assert.That(s.Stock(Bread.Loaf)==2 && s.PartyState==PartyOrder.Booked);
        }

        [TestCase(0,3)]
        [TestCase(2,4)]
        [TestCase(3,2)]
        public void AStaffBakerDoesNotConsignWhatTheGroupIsStillMissing(int shelf,int kits)
        {
            var s=PartyDay(shelf,true,kits,1);
            Assert.That(s.Assign(0,Duty.Baking) && s.Open());
            Leave(s);
            // Three are held back. A piece baked while the owner is away belongs to
            // the group first, and only what comes on top of the three may be sold.
            Assert.That(s.Stock(Bread.Loaf)+s.Packs(Bread.Loaf),Is.GreaterThanOrEqualTo(3),
                $"{s.AwaySold} sold, {s.ReturnNote.baked} of them baked, {s.Stock(Bread.Loaf)} on the counter");
            Resume(s.Snapshot());
        }
    }
}
