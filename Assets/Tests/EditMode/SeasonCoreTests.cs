using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static CheeseCat.IngredientStock;
using static CheeseCat.Tests.IngredientStockCoreTests;
using static CheeseCat.Tests.BakeryBusinessCoreTests;

namespace CheeseCat.Tests
{
    public class SeasonCoreTests
    {
        const int Day=BakeryBusiness.ServiceMs;
        static readonly Bread[] Staples={Bread.Loaf,Bread.Croissant,Bread.Cheese};
        // The price list of the contract. An amount changed by accident has to fail here.
        static readonly Dictionary<Milestone,int> Prizes=new Dictionary<Milestone,int>
        {
            {Milestone.FirstGolden,20}, {Milestone.Golden200,120}, {Milestone.Guests300,60}, {Milestone.Guests1500,200},
            {Milestone.Income50k,150}, {Milestone.Clean14,100}, {Milestone.Rating95,150}, {Milestone.Praise,100},
            {Milestone.Party5,120}, {Milestone.FurnitureSet,70}, {Milestone.RentPaid,200}, {Milestone.SeasonA,150},
            {Milestone.SeasonS,300}, {Milestone.Rent3,300}, {Milestone.Praise5,200}, {Milestone.Season60k,300}
        };

        // Buy for the orders on the board, as far as the till allows.
        static void Shop(BakeryBusiness s)
        {
            foreach(var id in Staples)
            {
                int n=s.Demand(id)-s.Packs(id);
                while(n>0 && !s.Buy(Packs(id,n))) n--;
            }
        }

        // One owner who always bakes the next ticket and, unless told otherwise, takes every tray while it is golden.
        static void Trade(BakeryBusiness s,int until=Day,bool fresh=true)
        {
            while(s.Hours==ShopHours.Open && s.Elapsed<until)
            {
                if (s.Step==BakeStep.Ready) { if (s.UseOven(-1,fresh ? s.Elapsed : -1)) s.Display(); }
                else if (s.Step==BakeStep.Dough) s.UseOven();
                if (s.CanMix && s.FreeOven>=0 && s.Space>0 && s.NextBake()!=null)
                {
                    s.SetPlan(s.NextBake().Id);
                    Fill(s,s.Pinned.Id);
                    if (!s.Knead()) s.ReturnIngredients();
                }
                s.Advance(Math.Min(250,until-s.Elapsed));
            }
        }

        static void Fill(BakeryBusiness s,Bread id)
        {
            for(int i=0;i<BaseCount;i++)
                for(int n=Need(id,i);n>0;n--) Assert.That(s.Add((Ingredient)i));
        }

        static void Knead(BakeryBusiness s,Bread id)
        {
            Fill(s,id);
            Assert.That(s.SetPortions(1) && s.Knead());
            s.Advance(BakeryBusiness.KneadTime);
            Assert.That(s.Step==BakeStep.Dough);
        }

        // Nobody is served, so neither ratings nor goals move anything at this close.
        static BakeryBusiness Quiet(BakeryBusiness s)
        {
            if (s.TotalPacks==0) Assert.That(s.Buy(Packs(Bread.Loaf,1)));
            Assert.That(s.Open());
            s=Patiently(s,Day);
            Assert.That(s.Hours==ShopHours.Closed && s.Served==0 && s.Opinions==0);
            return Resume(s.Snapshot());
        }
        static BakeryBusiness Morning(BakeryBusiness s)
        {
            Assert.That(s.Tomorrow());
            return Resume(s.Snapshot());
        }

        // The last morning of a season. The one kit that keeps the door open is paid on top of the till.
        static ShopBook LastDay(int season,int till,int reputation=50,long profit=0,int praise=0)
        {
            var b=new ShopBook {day=30*season,cash=till+25,opening=till+25};
            b.ledger.reputation=reputation;
            b.ledger.history.seasons=season-1;
            b.ledger.season.profit=profit;
            b.ledger.season.praise=b.ledger.history.praise=praise;
            b.ledger.season.days=29;
            return b;
        }

        static ShopBook Grown(int day)
        {
            var b=new ShopBook {day=day,floor=2,staff=2,equipment=7,regulars=2,cash=3000,opening=3000};
            b.ledger.reputation=85;
            b.ledger.owned=7;
            b.ledger.places=new[] {Furniture.Bench,Furniture.Flowers,Furniture.Lamp};
            return b;
        }
        static string Receipt(BakeryBusiness s) =>
            $"{s.Cash} {s.Sales} {s.Profit} {s.Reputation} {s.Served} {s.Missed} {s.Satisfaction} {s.Rewards}";
        static string PlayGrown(BakeryBusiness s)
        {
            s.SetPrice(Bread.Cheese,1);
            string morning=$"{s.Guests} {s.Budget(0)} {s.Budget(4)} {s.Budget(5)} {s.Budget(9)} {s.TableQuote(0,false)}";
            Shop(s);
            Assert.That(s.Open());
            Trade(s);
            return morning+" | "+Receipt(s);
        }

        // The receipts below were printed by the rules before save version 5, with the same Trade. With
        // rested guests in line they are still the same to the last digit. The line itself only lowers
        // what people say about the two days on which this owner lets one guest block the counter.
        [TestCase(true)]
        [TestCase(false)]
        public void TheFirstWeekEndsOnTheSameReceiptsAsBeforeTheCalendar(bool rested)
        {
            string[] solo={"1024 984 524 54 10 1 87 50","1626 1107 602 58 9 0 91 100","1510 345 -26 62 5 0 94 300",
                "2692 1857 1117 64 14 3 81 450","2806 709 229 65 9 4 70 475","3784 1628 888 67 14 3 81 525",
                "4997 2023 1163 71 16 2 86 575"};
            if (!rested) solo=new[] {"1024 984 524 54 10 1 87 50","1626 1107 602 56 9 0 81 100","1510 345 -26 60 5 0 85 300",
                "2692 1857 1117 62 14 3 81 450","2806 709 229 63 9 4 70 475","3784 1628 888 65 14 3 81 525",
                "4997 2023 1163 69 16 2 86 575"};
            string[] grown={"23 55 108 90 144 55 | 4424 2279 1424 89 23 0 94 275","24 90 144 120 66 90 | 4934 1365 510 93 11 0 88 325",
                "25 120 66 55 108 120 | 5755 1551 821 97 16 0 93 550","25 55 144 120 66 55 | 7068 2228 1313 100 23 0 95 600",
                "25 90 66 55 72 90 | 7666 1318 598 100 16 0 95 650","25 120 108 90 66 120 | 7995 1134 329 100 11 0 92 675",
                "25 55 108 90 144 55 | 9445 2425 1450 100 23 0 94 725"};
            var s=new BakeryBusiness();
            var big=Resume(Grown(1));
            for(int d=1;d<=7;d++)
            {
                Assert.That(s.Modern && !s.Seasoned && !big.Seasoned && !s.OvenTrouble && s.MarketSlot==-1);
                Shop(s);
                Assert.That(s.Open());
                for(int t=4000;rested && s.Hours==ShopHours.Open;t+=4000)
                {
                    Trade(s,Math.Min(t,Day));
                    s=Rested(s);
                }
                Trade(s);
                Assert.That(s.LeftLine,Is.EqualTo(rested || d!=2 && d!=3 ? 0 : 4-d));
                Assert.That(Receipt(s),Is.EqualTo(solo[d-1]),$"Solo day {d}");
                Assert.That(PlayGrown(big),Is.EqualTo(grown[d-1]),$"Grown day {d}");
                // The diary is kept from the first day, only its prizes wait.
                Assert.That(s.SeasonBook.days==d && s.Career.golden>0 && s.Career.served>=s.Served);
                s=Morning(Resume(s.Snapshot()));
                big=Morning(Resume(big.Snapshot()));
            }
            Assert.That(s.Seasoned && s.MarketSlot==Flour && s.PatronAt(4)==Patron.Picky && !s.Earned(Milestone.FirstGolden));
            s=Quiet(s);
            Assert.That(s.Earned(Milestone.FirstGolden) && s.EarnedToday==20);
        }

        [TestCase(8,"23 55 144 120 66 55 | 4516 2386 1516 89 23 0 95 275")]
        [TestCase(10,"23 55 144 120 72 55 | 4406 2291 1406 89 23 0 95 275")]
        [TestCase(12,"23 55 108 90 66 55 | 4337 2187 1337 89 23 0 95 275")]
        [TestCase(13,"23 55 108 90 144 55 | 4454 2279 1454 89 23 0 94 275")]
        [TestCase(30,"23 55 108 90 72 55 | 4436 2361 1436 89 23 0 94 275")]
        public void AnUpdatedShopFinishesTheDayItIsInByTheOldRules(int day,string before)
        {
            var b=Grown(day);
            b.since=day+1;
            var s=Resume(b);
            Assert.That(PlayGrown(s),Is.EqualTo(before));
            Assert.That(s.RentPaid+s.Arrears+s.MarketGap+s.Buzz==0 && s.SeasonBook.Equals(default(SeasonJournal)));
            Assert.That(s.Career.Equals(default(CareerJournal)));
            s=Morning(s);
            Assert.That(s.Modern && s.Seasoned && s.PatronAt(4)==Patron.Picky && s.SeasonBook.days==0);
        }

        [Test]
        public void NothingIsPrintedOnTheCalendarBeforeTheShopJoinsIt()
        {
            for(int since=1;since<=60;since++)
            {
                var s=Resume(new ShopBook {day=Math.Max(1,since-1),since=since});
                Assert.That(s.Modern==(since==1) && !s.Seasoned && s.MarketSlot==-1 && !s.AccidentDay && !s.RentDay);
                Assert.That(s.PatronCount(Patron.Casual)==s.Guests && !s.CanRepair && !s.Repair() && !s.BookParty(true));
                for(int slot=0;slot<Count;slot++) Assert.That(s.UnitPrice(slot)==Unit(slot) && s.SupplyCost(slot,3)==3*Unit(slot));
                foreach(var r in BakeryMenu.All) Assert.That(s.KitPrice(r.Id),Is.EqualTo(BakeryMenu.Cost(r.Id)));
                for(int d=1;d<=90;d++)
                {
                    bool on=d>7 && d>=since;
                    Assert.That(s.SeasonedOn(d)==on && (on || !s.WeekendOn(d) && !s.CriticOn(d) && !s.RentOn(d) &&
                        !s.PartyOn(d) && s.MarketSlotOn(d)==-1),$"Day {d}, since {since}");
                }
            }
        }

        [Test]
        public void EveryDateOfTheFirstNinetyDaysIsKnownInAdvance()
        {
            int[] worn={13,26,38,51,63,76,89};
            int[] picnics={12,17,22,27,32,37,42,47,52,57,62,67,72,77,82,87};
            var monday=new DateTime(2024,1,1);
            var early=new BakeryBusiness();
            for(int d=1;d<=90;d++)
            {
                var name=monday.AddDays(d-1).DayOfWeek;
                bool on=d>7, weekend=name==DayOfWeek.Saturday || name==DayOfWeek.Sunday;
                int slot=!on ? -1 : name==DayOfWeek.Monday ? Flour :
                    name==DayOfWeek.Wednesday || name==DayOfWeek.Friday ? Milk : -1;
                var s=Resume(new ShopBook {day=d});
                Assert.That(BakeryBusiness.WeekDayOn(d),Is.EqualTo(name==DayOfWeek.Sunday ? 7 : (int)name));
                Assert.That(s.Season==(d<=30 ? 1 : d<=60 ? 2 : 3) && s.SeasonDay==d-30*(s.Season-1));
                Assert.That(s.Weekend==(on && weekend) && s.CriticDay==(on && d%10==0) && s.RentDay==(d%30==0),$"Day {d}");
                Assert.That(s.PartyOffered==picnics.Contains(d) && s.AccidentDay==worn.Contains(d) && s.OvenTrouble==s.AccidentDay,$"Day {d}");
                Assert.That(s.MarketSlot==slot && (slot<0 || s.MarketDelta==(name==DayOfWeek.Friday ? 2 : -2)),$"Day {d}");
                // The board of the first morning already shows the same thing.
                Assert.That(early.WeekendOn(d)==s.Weekend && early.CriticOn(d)==s.CriticDay && early.RentOn(d)==s.RentDay &&
                    early.PartyOn(d)==s.PartyOffered && early.MarketSlotOn(d)==slot);
            }
        }

        [Test]
        public void TheDiscountEndsWithTheFortiethUnitAndComesBackNextWeek()
        {
            var s=Resume(new ShopBook {day=8,cash=5000,opening=5000});
            Assert.That(s.UnitPrice(Flour)==6 && s.UnitPrice(Milk)==9 && s.KitPrice(Bread.Loaf)==23 && s.KitPrice(Bread.Croissant)==36);
            Assert.That(s.SupplyCost(Flour,40)==240 && s.SupplyCost(Flour,41)==248 && s.SupplyCost(Flour,100)==720);
            Assert.That(s.BuySupply(Flour,39) && s.Cash==4766 && s.MarketUnits==39);
            // One scoop is left at the stall. The second one in a roll costs the full price.
            s=Resume(s.Snapshot());
            Assert.That(s.UnitPrice(Flour)==6 && s.KitPrice(Bread.Loaf)==23 && s.KitPrice(Bread.Croissant)==38);
            Assert.That(s.BasketCost(Packs(Bread.Croissant,2))==78 && s.Buy(Packs(Bread.Croissant,2)) && s.Cash==4688);
            Assert.That(s.MarketUnits==40 && s.MarketGap==-80 && s.UnitPrice(Flour)==8 && s.KitPrice(Bread.Loaf)==25);
            Assert.That(s.Ordered==39*8+80 && s.PantryValue==s.Ordered);
            s=Quiet(s);
            // The saving is a result of today, like the 6G the dairy returns for the milk in the rolls.
            Assert.That(s.Materials+s.WasteCost==0 && s.FarmCredit==6);
            Assert.That(s.Profit==86 && s.Extras==86 && s.SeasonBook.profit==86);
            s=Morning(s);
            Assert.That(s.MarketUnits+s.MarketGap==0 && s.UnitPrice(Flour)==8 && s.KitPrice(Bread.Loaf)==25);
            s=Morning(Quiet(s));
            Assert.That(s.Day==10 && s.UnitPrice(Milk)==7 && s.UnitPrice(Flour)==8 && s.BuySupply(Milk,40) && s.UnitPrice(Milk)==9);
            s=Morning(Quiet(Morning(Quiet(s))));
            Assert.That(s.Day==12 && s.UnitPrice(Milk)==11 && s.KitPrice(Bread.Cheese)==52);
            Assert.That(s.SupplyCost(Milk,100)==1100 && s.BuySupply(Milk,100) && s.UnitPrice(Milk)==11 && s.MarketGap==200);
        }

        [TestCase(8,Flour,-2)]
        [TestCase(9,-1,0)]
        [TestCase(10,Milk,-2)]
        [TestCase(12,Milk,2)]
        [TestCase(1,-1,0)]
        public void ThePriceShownIsTheCashThatLeavesTheTill(int day,int slot,int delta)
        {
            for(int seed=0;seed<25;seed++)
            {
                var dice=new Random(100*day+seed);
                var s=Resume(new ShopBook {day=day,cash=90000,opening=90000,unlocked=8|16|32|64,known=128|256});
                int bought=0,standard=0,paid=0;
                for(int n=0;n<60;n++)
                {
                    int[] units=new int[Count];
                    var id=BakeryMenu.All[dice.Next(BakeryMenu.All.Count)].Id;
                    int amount=1+dice.Next(12),shown,cash=s.Cash,ordered=s.Ordered;
                    Func<bool> pay;
                    switch(dice.Next(3))
                    {
                        case 0:
                            var basket=new int[BakeryMenu.Slots];
                            for(int i=0;i<3;i++) basket[1+dice.Next(9)]=dice.Next(6);
                            for(int i=1;i<basket.Length;i++)
                                for(int j=0;j<Count;j++) units[j]+=Need((Bread)i,j)*basket[i];
                            shown=s.BasketCost(basket);
                            pay=()=>s.Buy(basket);
                            break;
                        case 1:
                            for(int j=0;j<Count;j++) units[j]=Math.Max(0,Need(id,j)*amount-s.Inventory(j));
                            shown=s.TopUpCost(id,amount);
                            pay=()=>s.Refill(id,amount);
                            break;
                        default:
                            int item=dice.Next(3);
                            units[item]=amount;
                            shown=s.CanBuySupply(item,amount) ? s.SupplyCost(item,amount) : -1;
                            pay=()=>s.BuySupply(item,amount);
                            break;
                    }
                    int one=s.BasketCost(Packs(id,1));
                    Assert.That(one<0 || s.KitPrice(id)==one);
                    if (shown<=0)
                    {
                        // A full shelf or an empty request takes nothing at all.
                        Assert.That(!pay() && s.Cash==cash && s.Ordered==ordered);
                        continue;
                    }
                    int list=0,due=0;
                    for(int j=0;j<Count;j++)
                        for(int k=0;k<units[j];k++)
                        {
                            bool special=j==slot && (delta>0 || bought<40);
                            list+=Unit(j);
                            due+=Unit(j)+(special ? delta : 0);
                            if (special) bought++;
                        }
                    paid++;
                    standard+=list;
                    Assert.That(shown,Is.EqualTo(due),$"Seed {seed}, purchase {n}");
                    Assert.That(pay() && s.Cash==cash-shown && s.Ordered==standard && s.PantryValue==standard,$"Seed {seed}, purchase {n}");
                    Assert.That(s.MarketUnits==bought && s.MarketGap==bought*delta && s.Cash==90000-standard-bought*delta);
                    if (n%10==0) s=Resume(s.Snapshot());
                }
                Assert.That(paid>30 && (delta==0 || bought>=40),$"Seed {seed} never reached the limit");
            }
        }

        [Test]
        public void AForgedStallReceiptIsRejected()
        {
            ShopBook Forged(int day,int units,int ordered)
            {
                // Cash and pantry agree with the claim, so only the market rule can object.
                int delta=day==8 ? -2 : day==12 ? 2 : 0;
                var b=new ShopBook {day=day,cash=5000-ordered-units*delta,opening=5000,ordered=ordered};
                int slot=day==8 ? Flour : Milk;
                b.ledger.bins[slot*Shelf+Life(slot)-1]=ordered/Unit(slot);
                b.ledger.marketUnits=units;
                return b;
            }
            Assert.That(BakeryBusiness.TryRestore(Forged(8,40,400),out _) && BakeryBusiness.TryRestore(Forged(12,50,450),out _));
            Assert.That(!BakeryBusiness.TryRestore(Forged(8,41,400),out _) && !BakeryBusiness.TryRestore(Forged(8,-1,400),out _));
            Assert.That(!BakeryBusiness.TryRestore(Forged(8,11,80),out _) && !BakeryBusiness.TryRestore(Forged(12,51,450),out _));
            Assert.That(BakeryBusiness.TryRestore(Forged(9,0,90),out _) && !BakeryBusiness.TryRestore(Forged(9,1,90),out _));
        }

        [Test]
        public void ATrayKeepsTheTimeItWentInWithAcrossTheRepair()
        {
            var s=Resume(new ShopBook {day=13,equipment=4});
            Assert.That(s.Buy(Packs(Bread.Loaf,3)) && s.Open() && s.OvenTrouble && s.RepairFee==60);
            Knead(s,Bread.Loaf);
            Assert.That(s.UseOven() && s.Oven(0).left==7800);
            // Dough on the table is not in the oven yet: it gets the repaired one.
            Knead(s,Bread.Loaf);
            s=Resume(s.Snapshot());
            int cash=s.Cash,left=s.Oven(0).left;
            Assert.That(s.Repair() && !s.Repair() && s.Cash==cash-60 && s.RepairPaid==60 && !s.OvenTrouble);
            Assert.That(s.UseOven() && s.Oven(1).left==6000 && s.Oven(0).left==left && s.Oven(0).duration==7800);
            s=Resume(s.Snapshot());
            s.Advance(left-1);
            Assert.That(!s.Oven(0).Ready);
            s.Advance(1);
            Assert.That(s.Oven(0).Ready && s.UseOven(0) && s.Display());
            s=Resume(s.Snapshot());
            s.Advance(Day);
            // Three kits were paid for, but only the two that were baked are a cost of today.
            Assert.That(s.Sales==55*s.UnitsSold && s.Profit==s.Sales-2*25-60 && s.Extras==-60);
            Assert.That(!s.CanRepair && Resume(s.Snapshot()).RepairPaid==60);
            s=Morning(s);
            Assert.That(!s.AccidentDay && s.RepairPaid==0 && !s.Repair());
        }

        [Test]
        public void AWornElementSlowsBothOvensUntilTheDayIsOver()
        {
            var s=Resume(new ShopBook {day=26,equipment=4});
            var kits=Packs(Bread.Loaf,2);
            kits[(int)Bread.Cheese]=1;
            Assert.That(s.Buy(kits) && s.OpenWithTrays(Bread.Loaf,1,Bread.Cheese,1));
            Assert.That(s.Oven(0).left==7800 && s.Oven(1).left==13000);
            s=Resume(s.Snapshot());
            s.Advance(7799);
            Assert.That(!s.Oven(0).Ready);
            s.Advance(1);
            Assert.That(s.Oven(0).Ready);
            s.Advance(Day);
            Assert.That(!s.CanRepair && !s.Repair() && s.RepairPaid==0);
            // The calendar repairs nothing by itself, but the next accident is another day.
            s=Morning(s);
            Assert.That(!s.OvenTrouble && s.Open());
            Knead(s,Bread.Loaf);
            Assert.That(s.UseOven() && s.Oven(0).left==6000);
            var b=s.Snapshot();
            b.ovens[0].duration=b.ovens[0].left=7800;
            Assert.That(!BakeryBusiness.TryRestore(b,out _),"No tray is slow on an ordinary day");
        }

        [TestCase(1,60)]
        [TestCase(2,120)]
        [TestCase(3,180)]
        [TestCase(4,240)]
        [TestCase(6,240)]
        public void ARepairNeedsItsWholeFee(int season,int fee)
        {
            int day=30*(season-1)+1;
            while((day-30*(season-1)+5*(season-1))%13!=0) day++;
            foreach(int lacking in new[] {1,0})
            {
                var b=new ShopBook {day=day,cash=fee-lacking,opening=fee-lacking};
                b.ledger.history.seasons=season-1;
                var s=Resume(b);
                Assert.That(s.OvenTrouble && s.RepairFee==fee && s.CanRepair==(lacking==0) && s.Repair()==(lacking==0));
                Assert.That(s.OvenTrouble==(lacking==1) && s.Cash==(lacking==1 ? fee-1 : 0));
                Assert.That(Resume(s.Snapshot()).RepairPaid,Is.EqualTo(lacking==1 ? 0 : fee));
            }
        }

        // till at the close, already owed -> paid, still owed
        [TestCase(1,2550,0,2400,0)]
        [TestCase(1,2549,0,2399,1)]
        [TestCase(1,1000,0,850,1550)]
        [TestCase(1,150,0,0,2400)]
        [TestCase(1,149,0,0,2400)]
        [TestCase(1,0,0,0,2400)]
        [TestCase(2,3750,0,3600,0)]
        [TestCase(2,4250,500,4100,0)]
        [TestCase(2,4249,500,4099,1)]
        [TestCase(3,4950,0,4800,0)]
        [TestCase(5,6150,0,6000,0)]
        public void TheRentLeavesAFloatAndWritesTheRestDown(int season,int till,int owed,int paid,int left)
        {
            var b=LastDay(season,till);
            b.ledger.history.arrears=owed;
            var s=Resume(b);
            Assert.That(s.Rent==2400+1200*Math.Min(3,season-1) && !s.RentWaived);
            s=Quiet(s);
            Assert.That(s.RentPaid==paid && s.Arrears==left && s.Cash==till-paid);
            Assert.That(s.Profit==0 && s.SeasonBook.profit==-paid && s.SeasonNet==-paid);
            Assert.That(s.Career.rents==(left==0 ? 1 : 0) && s.Earned(Milestone.RentPaid)==(left==0));
            Assert.That(s.Reputation==(left==0 ? 50 : 45) && s.SeasonBook.grade==(left==0 ? 2 : 1));
            s=Morning(s);
            Assert.That(s.RentPaid==0 && s.Arrears==left && s.Opening==till-paid);
        }

        // The gap printed in the morning is the money still missing tonight, wages and refund included.
        [TestCase(0,0)]
        [TestCase(1,0)]
        [TestCase(2,0)]
        [TestCase(2,1)]
        [TestCase(2,75)]
        public void TheRentGapIsWhatIsMissingAtClosing(int staff,int missing)
        {
            var s=Resume(new ShopBook {day=30,since=1,cash=5000,opening=5000,floor=staff,staff=staff});
            Assert.That(s.Buy(Packs(Bread.Loaf,1)) && s.Open());
            var b=s.Snapshot();
            // Take out of the drawer whatever is more than enough.
            int spare=s.RentPurse-s.Rent+missing;
            b.cash-=spare;
            b.opening-=spare;
            s=Resume(b);
            Assert.That(s.RentGap,Is.EqualTo(missing));
            s.Advance(s.TimeLeft-1);
            Assert.That(s.RentGap,Is.EqualTo(missing),"Working hours do not move it");
            s.Advance(1);
            Assert.That(s.Wages==30*staff && s.Arrears==missing && s.Cash==BakeryBusiness.RentFloat,$"{s.Wages} {s.Arrears} {s.Cash}");
        }

        [Test]
        public void ArrearsAreCollectedAtTheNextClosesAndHoldUpExtensions()
        {
            var b=LastDay(1,1000);
            b.ledger.goals.pending=b.ledger.goals.gifts=1500;
            b.ledger.lastSeen=1000000;
            var s=Quiet(Resume(b));
            Assert.That(s.RentPaid==850 && s.Arrears==1550 && s.Cash==150 && s.Reputation==45);
            Assert.That(s.CollectRewards() && s.Cash==1650 && !s.CanImprove(FitOut.Floor) && !s.Improve(FitOut.Floor));
            s=Quiet(Morning(s));
            Assert.That(s.RentPaid==1500 && s.Arrears==50 && s.Cash==150 && s.Reputation==44 && s.Profit==0);
            s=Quiet(Morning(s));
            Assert.That(s.RentPaid==0 && s.Arrears==50 && s.Cash==150 && s.Reputation==43);
            // A present from the neighbours covers the rest. The debt is gone before people talk.
            Assert.That(s.ReturnAt(1000000+24*3600) && s.CollectRewards() && s.Cash==230);
            s=Quiet(Morning(s));
            Assert.That(s.RentPaid==50 && s.Arrears==0 && s.Cash==180 && s.Reputation==43);
            Assert.That(s.SeasonBook.profit==-1550 && s.SeasonBook.days==3 && s.Career.arrears==0);
            // The same till without the debt may build.
            b=new ShopBook {day=31,hours=ShopHours.Closed,elapsed=Day,cash=1650,opening=1650};
            Assert.That(Resume(b).CanImprove(FitOut.Floor));
        }

        [Test]
        public void ASeasonTheShopJoinedHalfwayIsFreeOfRentButStillCounts()
        {
            foreach(int since in new[] {1,2,8,15,30})
            {
                var b=LastDay(1,5000);
                b.since=since;
                var s=Quiet(Resume(b));
                int rent=since==1 ? 2400 : 0;
                Assert.That(s.RentPaid==rent && s.Arrears==0 && s.Cash==5000-rent && s.Reputation==50,$"Since {since}");
                Assert.That(s.Earned(Milestone.RentPaid)==(since==1) && s.SeasonBook.grade==BakeryBusiness.GradeB);
                s=Morning(s);
                Assert.That(s.Endless && s.Rent==3600 && !s.RentWaived);
            }
            // The next season is whole, whether the shop joined on its first day or before.
            foreach(int since in new[] {30,31,32})
            {
                var b=LastDay(2,5000);
                b.since=since;
                var s=Quiet(Resume(b));
                Assert.That(s.RentPaid,Is.EqualTo(since==32 ? 0 : 3600),$"Since {since}");
            }
        }

        // reputation, season net after this rent, praise, till short by -> grade
        [TestCase(1,90,12000,1,0,4)]
        [TestCase(1,89,12000,1,0,3)]
        [TestCase(1,90,11999,1,0,3)]
        [TestCase(1,90,12000,0,0,3)]
        [TestCase(1,100,90000,3,1,1)]
        [TestCase(1,70,7200,0,0,3)]
        [TestCase(1,69,7200,0,0,2)]
        [TestCase(1,70,7199,0,0,2)]
        [TestCase(1,69,90000,3,0,2)]
        [TestCase(1,0,-5000,0,0,2)]
        [TestCase(1,0,-5000,0,1,1)]
        [TestCase(2,90,18000,1,0,4)]
        [TestCase(2,90,17999,1,0,3)]
        [TestCase(2,70,10800,0,0,3)]
        [TestCase(2,70,10799,0,0,2)]
        [TestCase(5,90,30000,1,0,4)]
        [TestCase(5,90,29999,1,0,3)]
        [TestCase(5,70,17999,1,0,2)]
        public void AGradeStartsExactlyAtItsBorder(int season,int reputation,int net,int praise,int missing,int grade)
        {
            int rent=2400+1200*Math.Min(3,season-1);
            var s=Quiet(Resume(LastDay(season,rent+150-missing,reputation,net+rent,praise)));
            Assert.That(s.Arrears==missing && s.SeasonNet==net+missing);
            Assert.That(s.Reputation,Is.EqualTo(missing==0 ? reputation : Math.Max(0,reputation-5)));
            Assert.That(s.SeasonBook.grade,Is.EqualTo(grade));
            Assert.That(s.Grade==grade && s.Career.lastGrade==grade && s.Career.bestGrade==grade);
            Assert.That(s.Earned(Milestone.SeasonA)==(grade>=3) && s.Earned(Milestone.SeasonS)==(grade==4));
            s=Morning(s);
            Assert.That(s.SeasonBook.grade==0 && s.Career.lastGrade==grade && s.Career.bestGrade==grade);
        }

        [Test]
        public void AWorseSeasonDoesNotTakeTheBestGradeOrTheBestSalesAway()
        {
            var b=LastDay(2,9000);
            b.ledger.history.lastGrade=b.ledger.history.bestGrade=4;
            b.ledger.history.income=b.ledger.history.bestSales=30000;
            var s=Quiet(Resume(b));
            Assert.That(s.SeasonBook.grade==2 && s.Career.lastGrade==2 && s.Career.bestGrade==4 && s.Career.bestSales==30000);
        }

        [Test]
        public void ASeasonWithoutRentIsMeasuredByTheSameRent()
        {
            foreach(int net in new[] {7199,7200,11999,12000})
            {
                var b=LastDay(1,0,90,net,1);
                b.since=2;
                var s=Quiet(Resume(b));
                Assert.That(s.SeasonNet==net && s.SeasonBook.grade==(net>=12000 ? 4 : net>=7200 ? 3 : 2),$"Net {net}");
            }
        }

        [Test]
        public void TheLastCloseIsSettledInOrderAndHandsOutItsFeatsTheSameEvening()
        {
            var b=LastDay(1,3000,87,14400);
            b.ledger.season.sales=b.ledger.season.best=59500;
            b.ledger.history.income=59500;
            var s=Resume(b);
            Shop(s);
            Assert.That(s.Open());
            Trade(s,Day-1);
            // Four awards of today are still behind the closing bell.
            Assert.That(s.TodaysVerdict==Verdict.Praise && s.Career.praise==0 && s.Rewards==0 && s.Sales>=500);
            s=Resume(s.Snapshot());
            int till=s.Cash,sales=s.Sales;
            s.Advance(1);
            till+=s.Sales-sales;
            // A middling day, the price of fame and the critic's five points: 87-1-1+5. Without this visit it would be an A.
            Assert.That(s.RentPaid==2400 && s.Cash==till-2400 && s.Reputation==90);
            Assert.That(s.SeasonBook.praise==1 && s.SeasonBook.grade==4 && s.Career.bestSales==59500+s.Sales);
            Assert.That(s.SeasonBook.profit==14400+s.Profit-2400 && s.SeasonBook.best==59500);
            var tonight=new[] {Milestone.FirstGolden,Milestone.Income50k,Milestone.Praise,Milestone.RentPaid,
                Milestone.SeasonA,Milestone.SeasonS,Milestone.Season60k};
            foreach(var item in Prizes.Keys) Assert.That(s.Earned(item),Is.EqualTo(tonight.Contains(item)),$"{item}");
            int daily=0;
            for(int i=0;i<3;i++) if (s.EarnedDaily(i)) daily+=BakeryBusiness.DayPrize(i);
            Assert.That(s.EarnedToday==daily+BakeryBusiness.CareerPrize(Milestone.WellLoved)+tonight.Sum(m=>Prizes[m]));
            int purse=s.Rewards;
            s=Resume(s.Snapshot());
            Assert.That(s.SeasonBook.grade==4 && !s.Endless);
            s=Morning(s);
            Assert.That(s.Endless && s.Season==2 && s.SeasonBook.Equals(default(SeasonJournal)) && s.Rewards==purse);
            s=Quiet(s);
            Assert.That(s.Rewards==purse && s.EarnedToday==0);
        }

        // Friday, day 33: milk is dear, but the dairy pays 3G back for ten of them.
        [TestCase(425,140,360)]
        [TestCase(785,500,0)]
        [TestCase(135,0,500)]
        public void TheRefundPaysTheWagesTheWagesComeBeforeTheRentAndTheRentBeforeTheTalk(int cash,int paid,int left)
        {
            var b=new ShopBook {day=33,floor=1,staff=1,cash=cash,opening=cash};
            b.ledger.history.arrears=500;
            b.ledger.history.seasons=1;
            var s=Resume(b);
            Assert.That(s.BuySupply(Milk,10) && s.Cash==cash-110 && s.FarmCredit==30);
            s=Quiet(s);
            Assert.That(s.Wages==30 && s.RentPaid==paid && s.Arrears==left && s.Cash==cash-110-25+30-30-paid);
            Assert.That(s.Extras==30-20 && s.Profit==30-20-30 && s.SeasonBook.profit==s.Profit-paid);
            Assert.That(s.Reputation,Is.EqualTo(left==0 ? 50 : 49));
        }

        [Test]
        public void SpoiltStockAndABrokenBookingAreInTheBookOfTheSameEvening()
        {
            var b=new ShopBook {day=12,openingPantry=Unit(Egg)};
            b.ledger.bins[Egg*Shelf]=1;
            var s=Resume(b);
            Assert.That(s.BookParty(true));
            s=Quiet(s);
            Assert.That(s.WasteCost==10 && s.Profit==-10 && s.SeasonBook.profit==-10);
            Assert.That(s.PartyState==PartyOrder.Failed && s.Buzz==-2 && s.Reputation==48 && s.Career.parties==0);
        }

        [Test]
        public void EndlessSeasonsRaiseTheRentThreeTimesAndStartTheBookAnew()
        {
            int[] rents={2400,3600,4800,6000,6000}, fees={60,120,180,240,240};
            var s=Resume(new ShopBook {cash=40000,opening=40000});
            long book=0;
            int repairs=0;
            for(int d=1;d<=150;d++)
            {
                int season=(d-1)/30;
                Assert.That(s.Day==d && s.Season==season+1 && s.Endless==(d>30) && s.Career.seasons==season);
                Assert.That(s.Rent==rents[season] && s.RepairFee==fees[season] && s.SeasonBook.days==(d-1)%30);
                if ((d-1)%30==0) { Assert.That(s.SeasonBook.Equals(default(SeasonJournal))); book=0; }
                if (s.OvenTrouble) { Assert.That(s.Repair() && s.RepairPaid==fees[season]); repairs++; }
                s=Quiet(s);
                book+=s.Profit-s.RentPaid;
                Assert.That(s.RentPaid==(d%30==0 ? rents[season] : 0) && s.Arrears==0 && s.SeasonBook.profit==book,$"Day {d}");
                Assert.That(s.SeasonBook.days==(d-1)%30+1 && s.SeasonBook.grade==(d%30==0 ? 2 : 0) && s.Career.rents==d/30);
                Assert.That(s.Earned(Milestone.RentPaid)==(d>=30) && s.Earned(Milestone.Rent3)==(d>=90));
                Assert.That(s.EarnedToday==(d==30 ? 200 : d==90 ? 300 : 0) && s.Rewards==(d<30 ? 0 : d<90 ? 200 : 500));
                s=Morning(s);
            }
            // 13, 26, 38, 51, 63, 76, 89, 101, 114, 126 and 139
            Assert.That(repairs,Is.EqualTo(11));
        }

        static IEnumerable<TestCaseData> Feats()
        {
            TestCaseData Feat(Milestone item,int day,Action<OwnerLedger> before,Action<OwnerLedger> met,params Milestone[] also) =>
                new TestCaseData(item,day,before,met,also).SetName("AnAchievementIsPaidOnce "+item);
            yield return Feat(Milestone.FirstGolden,8,l=>{},l=>l.history.golden=1);
            yield return Feat(Milestone.Golden200,8,l=>l.history.golden=199,l=>l.history.golden=200,Milestone.FirstGolden);
            yield return Feat(Milestone.Guests300,8,l=>l.history.served=299,l=>l.history.served=300);
            yield return Feat(Milestone.Guests1500,8,l=>l.history.served=1499,l=>l.history.served=1500,Milestone.Guests300);
            yield return Feat(Milestone.Income50k,8,l=>l.history.income=49999,l=>l.history.income=50000);
            yield return Feat(Milestone.Rating95,8,l=>l.reputation=94,l=>l.reputation=95,Milestone.WellLoved);
            yield return Feat(Milestone.Praise,8,l=>{},l=>l.history.praise=1);
            yield return Feat(Milestone.Praise5,51,l=>l.history.praise=4,l=>l.history.praise=5,Milestone.Praise);
            yield return Feat(Milestone.Party5,33,l=>l.history.parties=4,l=>l.history.parties=5);
            yield return Feat(Milestone.RentPaid,31,l=>l.history.seasons=1,l=>l.history.rents=l.history.seasons=1);
            yield return Feat(Milestone.Rent3,91,l=>{ l.history.seasons=3; l.history.rents=2; },
                l=>l.history.rents=l.history.seasons=3,Milestone.RentPaid);
            yield return Feat(Milestone.SeasonA,31,l=>{ l.history.seasons=1; l.history.bestGrade=2; },
                l=>{ l.history.seasons=1; l.history.bestGrade=3; });
            yield return Feat(Milestone.SeasonS,31,l=>{ l.history.seasons=1; l.history.bestGrade=3; },
                l=>{ l.history.seasons=1; l.history.bestGrade=4; },Milestone.SeasonA);
            yield return Feat(Milestone.Season60k,31,l=>{ l.history.income=60000; l.history.bestSales=59999; },
                l=>l.history.income=l.history.bestSales=60000,Milestone.Income50k);
        }

        [TestCaseSource(nameof(Feats))]
        public void AnAchievementIsPaidOnceAtTheFirstCloseThatMeetsIt(Milestone item,int day,
            Action<OwnerLedger> before,Action<OwnerLedger> met,Milestone[] also)
        {
            int Prize(Milestone m) => Prizes.TryGetValue(m,out int n) ? n : BakeryBusiness.CareerPrize(m);
            var b=new ShopBook {day=day};
            before(b.ledger);
            var s=Quiet(Resume(b));
            Assert.That(!s.Earned(item) && s.EarnedToday==also.Sum(Prize));
            b=new ShopBook {day=day};
            met(b.ledger);
            s=Resume(b);
            Assert.That(s.Rewards==0 && !s.Earned(item));
            s=Quiet(s);
            int all=also.Sum(Prize)+Prizes[item];
            Assert.That(s.Earned(item) && s.EarnedToday==all && s.Rewards==all && s.Profit==-s.MarketGap);
            Assert.That(BakeryBusiness.CareerPrize(item),Is.EqualTo(Prizes[item]));
            Assert.That(s.CollectRewards() && !s.CollectRewards());
            s=Quiet(Morning(s));
            Assert.That(s.Earned(item) && s.EarnedToday==0 && s.Rewards==0);
            // A new prize needs its own total: the bit alone is a forged claim.
            b=new ShopBook {day=day};
            before(b.ledger);
            b.ledger.goals.career=1<<(int)item;
            b.ledger.goals.pending=Prizes[item];
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        [Test]
        public void NoAchievementIsHandedOutInTheFirstWeekNotEvenByAnExtension()
        {
            var b=Grown(7);
            b.equipment=0;
            b.ledger.reputation=100;
            b.ledger.history.golden=200;
            b.ledger.history.served=1500;
            b.ledger.history.income=50000;
            b.ledger.history.parties=5;
            b.ledger.history.praise=5;
            var s=Quiet(Resume(b));
            foreach(var item in Prizes.Keys) Assert.That(!s.Earned(item),$"{item}");
            Assert.That(s.CollectRewards() && s.Improve(FitOut.Showcase));
            foreach(var item in Prizes.Keys) Assert.That(!s.Earned(item),$"{item}");
            s=Quiet(Morning(s));
            var due=new[] {Milestone.FirstGolden,Milestone.Golden200,Milestone.Guests300,Milestone.Guests1500,
                Milestone.Income50k,Milestone.Rating95,Milestone.Praise,Milestone.Praise5,Milestone.Party5,Milestone.FurnitureSet};
            foreach(var item in Prizes.Keys) Assert.That(s.Earned(item),Is.EqualTo(due.Contains(item)),$"{item}");
            Assert.That(s.EarnedToday,Is.EqualTo(due.Sum(m=>Prizes[m])));
            Assert.That(s.CollectRewards() && s.Improve(FitOut.Mixer) && s.Rewards==0);
        }

        [Test]
        public void AFullSetOfFurnitureHasToStandInTheRoom()
        {
            var b=Grown(8);
            b.ledger.places[2]=Furniture.Plain;
            var s=Quiet(Resume(b));
            Assert.That(!s.Earned(Milestone.FurnitureSet));
            s=Morning(s);
            Assert.That(s.PlaceFurniture(2,Furniture.Lamp) && !s.Earned(Milestone.FurnitureSet));
            s=Quiet(s);
            Assert.That(s.Earned(Milestone.FurnitureSet) && s.EarnedToday==70);
        }

        // The chart on the receipt: what each of the last seven closes said, oldest first.
        [TestCase(1)]
        [TestCase(5)]
        public void TheLastSevenClosesStayOnTheTrail(int since)
        {
            var s=Resume(new ShopBook {day=since,since=since,cash=900,opening=900});
            var closes=new List<DayLine>();
            for(int d=0;d<10;d++)
            {
                Shop(s);
                Assert.That(s.Open());
                Trade(s);
                Assert.That(s.Hours,Is.EqualTo(ShopHours.Closed));
                closes.Add(new DayLine {day=s.Day,sales=s.Sales,profit=s.Profit,guests=s.Customers,missed=s.Missed+s.LeftLine,priceLosses=s.PriceLosses});
                for(int turn=0;turn<2;turn++)
                {
                    s=Resume(s.Snapshot());
                    for(int i=0;i<BakeryBusiness.TrailDays;i++)
                    {
                        int at=closes.Count-BakeryBusiness.TrailDays+i;
                        Assert.That(s.Trail(i),Is.EqualTo(at<0 ? default : closes[at]),$"Day {s.Day} {s.Hours} line {i}");
                    }
                    // Tomorrow shows the same week until its own close.
                    if (turn==0) Assert.That(s.Tomorrow());
                }
            }
        }

        [Test]
        public void ATrailThatDidNotHappenIsRefused()
        {
            var s=new BakeryBusiness();
            for(int d=0;d<3;d++)
            {
                Shop(s);
                Assert.That(s.Open());
                Trade(s);
                if (d<2) Assert.That(s.Tomorrow());
            }
            void Refuse(string why,Action<DayLine[]> edit)
            {
                var b=s.Snapshot();
                edit(b.ledger.trail);
                Assert.That(BakeryBusiness.TryRestore(b,out _),Is.False,why);
            }
            Refuse("another profit today",t => t[6].profit++);
            Refuse("another day",t => t[5].day=1);
            Refuse("a hole",t => t[5]=default);
            Refuse("a day before the first",t => t[3]=new DayLine {day=0,sales=5});
            Refuse("day zero",t => t[3].day=-1);
            Refuse("sales below zero",t => t[5].sales=-1);
            Refuse("more profit than sales",t => t[5].profit=t[5].sales+111);
            Refuse("more lost to the price than lost",t => t[5].priceLosses=t[5].missed+1);
            var cut=s.Snapshot();
            cut.ledger.trail=new DayLine[6];
            Assert.That(BakeryBusiness.TryRestore(cut,out _),Is.False);
            cut.ledger.trail=null;
            Assert.That(BakeryBusiness.TryRestore(cut,out _),Is.False);
        }

        [TestCase(12,0,false)]
        [TestCase(13,0,true)]
        [TestCase(13,1,false)]
        public void TwoWeeksWithoutWasteAreWorthAPrize(int clean,int old,bool earned)
        {
            var b=new ShopBook {day=23,openingPantry=old*Unit(Egg)};
            b.ledger.history.clean=clean;
            b.ledger.bins[Egg*Shelf]=old;
            var s=Resume(b);
            Shop(s);
            Assert.That(s.Open());
            Trade(s);
            Assert.That(s.Served>0 && s.WasteCount==old && s.Earned(Milestone.Clean14)==earned);
            Assert.That(Resume(s.Snapshot()).Career.clean,Is.EqualTo(old>0 ? 0 : clean+1));
        }

        // The rules of the contract once more, written from the text and not from the code.
        static int TalkOfTheTown(BakeryBusiness s,int opening)
        {
            int n=s.Satisfaction, shift=s.Opinions==0 ? 0 : s.Seasoned && opening>=80 ?
                (n>=92 ? 2 : n>=85 ? 1 : n>=75 ? 0 : n>=65 ? -1 : -3)-(opening-80)/4 : n>=85 ? 4 : n>=75 ? 2 : n>=65 ? 1 : n>=50 ? -1 : -3;
            int weight=s.Day>7 && s.Day%10==0 ? 5 : 1;
            int buzz=s.VipMood+(s.TodaysVerdict==Verdict.Praise ? weight : s.TodaysVerdict==Verdict.Poor ? -weight : 0)+
                (s.PartyState==PartyOrder.Served ? 2 : s.PartyState==PartyOrder.Failed ? -2 : 0)-
                (s.Arrears>0 ? s.Day%30==0 ? 5 : 1 : 0);
            return Math.Max(0,Math.Min(100,opening+shift+buzz));
        }

        static BakeryBusiness Audit(BakeryBusiness s)
        {
            var b=s.Snapshot();
            s=Resume(b);
            Assert.That(s.Cash,Is.EqualTo(s.Opening+s.Sales+s.Refunded+s.Collected-s.Ordered-s.Purchases-b.ledger.wages
                -s.MarketGap-s.RepairPaid-s.RentPaid),$"Till on day {s.Day} {s.Hours}");
            Assert.That(s.Extras==s.FarmCredit-s.MarketGap-s.RepairPaid && s.Customers==s.Served+s.TableGuests);
            Assert.That(s.Profit,Is.EqualTo(s.Sales+s.Extras-s.Materials-s.WasteCost-s.Wages),$"Profit on day {s.Day} {s.Hours}");
            return s;
        }

        // A saver pays the rent. A builder puts every coin into the shop and owes it.
        [TestCase(false)]
        [TestCase(true)]
        public void AWholeSeasonBalancesToTheLastCoin(bool builder)
        {
            var s=new BakeryBusiness();
            long wealth=s.Cash+s.PantryValue,sales=0,profit=0,total=0,invested=0,collected=0;
            int guests=0,best=0,praise=0,parties=0,golden=0,owed=0,wages=0,waste=0,gap=0,repairs=0,debt=0,plain=0;
            var got=new List<Milestone>();
            for(int d=1;d<=35;d++)
            {
                s=Audit(s);
                Assert.That(s.Day,Is.EqualTo(d));
                if (d==31)
                {
                    Assert.That(s.SeasonBook.Equals(default(SeasonJournal)) && s.Endless && s.Rent==3600);
                    sales=profit=0;
                    guests=best=praise=0;
                }
                if (s.PartyOffered) Assert.That(s.BookParty(true));
                if (s.CanRepair && !builder) Assert.That(s.Repair());
                // The builder also stocks up when the stall is cheap, and throws some of it away.
                if (builder && s.MarketSlot>=0) s.BuySupply(s.MarketSlot,45);
                Shop(s);
                // On the last day the shelves are filled with money the landlord is waiting for.
                for(int slot=0;builder && d==30 && slot<Count;slot++)
                {
                    int n=Capacity(slot)-s.Inventory(slot);
                    while(n>0 && !s.BuySupply(slot,n)) n--;
                }
                if (builder)
                    foreach(var id in new[] {Bread.Melon,Bread.Baguette,Bread.Donut,Bread.Cake}) s.Learn(id);
                s=Audit(s);
                Assert.That(s.Open());
                // A slow afternoon now and then: a plain loaf must not count as a golden one.
                Trade(s,60000,builder || d%4!=1);
                s=Audit(s);
                Trade(s,Day-1);
                s=Audit(s);
                int opening=s.Reputation,till=s.Cash-s.Sales;
                s.Advance(1);
                s=Audit(s);
                // Refund, wages, rent: in this order and out of what is really there.
                till+=s.Sales+s.FarmCredit-s.Wages;
                int due=owed+(d==30 ? 2400 : 0), paid=Math.Max(0,Math.Min(due,till-150));
                Assert.That(s.RentPaid==paid && s.Arrears==due-paid && s.Cash==till-paid,$"Day {d}");
                owed=s.Arrears;
                if (d==30) debt=owed;
                Assert.That(s.Reputation,Is.EqualTo(TalkOfTheTown(s,opening)),$"Day {d}");
                sales+=s.Sales;
                profit+=s.Profit-s.RentPaid;
                total+=s.Profit-s.RentPaid;
                guests+=s.Served+s.TableGuests;
                best=Math.Max(best,s.Sales);
                if (d>7 && d%10==0 && s.TodaysVerdict==Verdict.Praise) praise++;
                if (s.PartyState==PartyOrder.Served) parties++;
                golden+=s.GoldenSales;
                plain+=s.UnitsSold-s.GoldenSales;
                wages+=s.Wages;
                waste+=s.WasteCost;
                gap+=Math.Abs(s.MarketGap);
                repairs+=s.RepairPaid;
                var j=s.SeasonBook;
                Assert.That(j.sales==sales && j.profit==profit && j.guests==guests && j.best==best && j.days==(d-1)%30+1 &&
                    j.praise==praise,$"Season book on day {d}");
                Assert.That(s.Career.golden==golden && s.Career.parties==parties && (j.grade==0)==(d!=30));
                foreach(var item in Prizes.Keys)
                {
                    if (!s.Earned(item)) { Assert.That(!got.Contains(item)); continue; }
                    if (got.Contains(item)) continue;
                    Assert.That(d>7,$"{item} on day {d}");
                    got.Add(item);
                }
                if (s.CollectRewards()) collected+=s.Collected;
                foreach(var item in new[] {FitOut.Floor,FitOut.Staff,FitOut.Oven,FitOut.Mixer,FitOut.Floor,FitOut.Staff,FitOut.Showcase,FitOut.Branch})
                    if (builder && s.Improve(item)) break;
                invested+=s.Purchases;
                s=Audit(s);
                // Cash and paid stock can only come from trade and prizes, or go into the shop.
                Assert.That(s.Cash+s.PantryValue,Is.EqualTo(wealth+total+collected-invested),$"Day {d}");
                Assert.That(s.Tomorrow());
            }
            // Both seasons have to contain what they are here to add up.
            Assert.That(gap>0 && parties>0 && got.Contains(Milestone.FirstGolden));
            if (builder) Assert.That(wages>0 && waste>0 && debt>0 && owed<debt && s.Career.lastGrade==BakeryBusiness.GradeC &&
                !got.Contains(Milestone.RentPaid));
            else Assert.That(repairs==120 && debt==0 && plain>0 && got.Contains(Milestone.RentPaid) && got.Contains(Milestone.SeasonA));
        }
    }
}
