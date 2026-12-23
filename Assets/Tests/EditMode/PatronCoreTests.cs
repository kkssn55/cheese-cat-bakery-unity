using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using static CheeseCat.Tests.BakeryBusinessCoreTests;
using static CheeseCat.Tests.IngredientStockCoreTests;

namespace CheeseCat.Tests
{
    public class PatronCoreTests
    {
        const Bread Loaf=Bread.Loaf, Roll=Bread.Croissant, Cheese=Bread.Cheese;

        // Weather, trend and the third staple of the days used below:
        //  8 Mon dairy  roll/cheese/loaf     9 Tue fair   cheese/loaf/roll   10 Wed school loaf/cheese/roll (critic)
        // 11 Thu morning roll/loaf/cheese   12 Fri picnic cheese/roll/loaf   15 Mon school cheese/loaf/roll
        // 17 Wed picnic roll/loaf/cheese    21 Sun morning cheese/loaf/roll  27 Sat picnic cheese/loaf/roll
        static BakeryBusiness Shop(int day,int reputation=50,int regulars=0,int staff=0,int cash=5000,int since=1) =>
            Resume(new ShopBook {day=day,since=since,cash=cash,opening=cash,regulars=regulars,equipment=7,floor=staff,
                staff=staff,ledger=new OwnerLedger {reputation=reputation}});

        // One kit is enough to open. It stays in the pantry: bread comes from Shelve.
        static BakeryBusiness Open(BakeryBusiness s)
        {
            Assert.That(s.Buy(Packs(Loaf,1)) && s.Open());
            return s;
        }

        // Bread paid for and put out without a trip to the oven, so that a test decides
        // to the millisecond when it is there.
        static BakeryBusiness Shelve(BakeryBusiness s,Bread id,int n,int golden=0)
        {
            var b=s.Snapshot();
            b.stock[(int)id]+=n;
            b.made[(int)id]+=n;
            b.golden[(int)id]+=golden;
            b.materials+=n*BakeryMenu.Cost(id);
            b.ordered+=n*BakeryMenu.Cost(id);
            b.cash-=n*BakeryMenu.Cost(id);
            return Resume(b);
        }

        // Send everybody home until this visitor stands at the counter.
        static BakeryBusiness Reach(BakeryBusiness s,int index)
        {
            while (s.Completed<index || s.Customer!=BuyerStep.Waiting)
            {
                Assert.That(s.Hours,Is.EqualTo(ShopHours.Open),$"Closed before visitor {index}");
                if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo());
                else s.Advance(s.VisitTime<0 ? -s.VisitTime : s.UntilNextGuest>0 ? s.UntilNextGuest : s.VisitMs-s.VisitTime);
            }
            Assert.That(s.Waited,Is.Zero,"Exactly on arrival");
            return s;
        }
        static BakeryBusiness Close(BakeryBusiness s)
        {
            s=Patiently(s,s.TimeLeft);
            Assert.That(s.Hours,Is.EqualTo(ShopHours.Closed));
            return Resume(s.Snapshot());
        }

        // The whole save as text: two runs are the same when nothing at all differs.
        static string Dump(object x)
        {
            if (x==null || x is Enum || x.GetType().IsPrimitive) return $"{x}";
            if (x is Array row) return string.Join(",",row.Cast<object>().Select(Dump));
            return "{"+string.Join(" ",x.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public)
                .Select(f=>f.Name+"="+Dump(f.GetValue(x))))+"}";
        }

        // . casual, R regular, V VIP, K picky, P party
        [TestCase( 7,4,80,1,false,".....................")]
        [TestCase( 8,0,59,1,false,"....K..........")]
        [TestCase( 8,4,80,1,false,"RRRRK.VV.............")]
        [TestCase( 8,4,80,9,false,".....................")]
        [TestCase( 9,1,60,1,false,"R...K.V..........")]
        [TestCase(10,2,79,1,false,"RR..K.V...........")]
        [TestCase(11,3,80,1,false,"RRR.K....VV.........")]
        [TestCase(12,4,60,1,false,"RRRRK....V..........")]
        [TestCase(12,4,80,1,true, "RRRRKP...VV..........")]
        [TestCase(17,0, 0,1,true, "....KP.........")]
        public void EverybodyStandsWhereTheListSaysAllDay(int day,int regulars,int reputation,int since,bool booked,string line)
        {
            var s=Shop(day,reputation,regulars,since:since);
            Assert.That(s.BookParty(true),Is.EqualTo(booked || s.PartyOffered));
            if (!booked) s.BookParty(false);
            void Check(string when)
            {
                Assert.That(s.Guests,Is.EqualTo(line.Length));
                Assert.That(string.Concat(Enumerable.Range(0,s.Guests).Select(i=>".RVKP"[(int)s.PatronAt(i)])),Is.EqualTo(line),when);
                foreach (Patron kind in Enum.GetValues(typeof(Patron)))
                    Assert.That(s.PatronCount(kind),Is.EqualTo(line.Count(c=>c==".RVKP"[(int)kind])));
                Assert.That(s.PatronAt(-1)==Patron.Casual && s.PatronAt(s.Guests)==Patron.Casual);
                for(int i=0;i<s.Guests;i++) Assert.That(s.OrderSize(i),Is.EqualTo(line[i]=='P' ? 3 : 1));
            }
            Check("morning");
            Reach(Open(s),7);
            s=Resume(s.Snapshot());
            Check("service");
            // The rating has just dropped. Today's list may not change with it.
            s=Close(s);
            Assert.That(s.ReputationChange<0 || reputation==0);
            Check("closed");
        }

        [Test]
        public void ReferralsFollowTheMorningRatingUntilTheNextMorning()
        {
            var s=Close(Reach(Open(Shop(8,80)),5));
            Assert.That(s.Reputation==76 && s.Referred==2 && s.PatronAt(7)==Patron.Vip);
            Assert.That(s.Tomorrow() && s.Referred==1 && s.PatronAt(6)==Patron.Vip && s.PatronAt(7)==Patron.Casual);
        }

        // Four regulars, two VIPs, and the party wherever there is one.
        [TestCase( 8, 0,100,15, 55)]
        [TestCase( 8, 1,130,20, 72)]
        [TestCase( 8, 2,110,29, 61)]
        [TestCase( 8, 3,100,23,120)]
        [TestCase( 8, 4,100,12,120)]
        [TestCase( 8, 5,100,10,120)]
        [TestCase( 8, 6,130,15,117)]
        [TestCase( 8, 7,120,24,108)]
        [TestCase( 8, 8, 80,18, 72)]
        [TestCase( 8, 9,120,30, 66)]
        [TestCase(12, 5,120,25,108)]
        [TestCase(12, 9,120,30, 66)]
        [TestCase(12,10,120,10, 66)]
        [TestCase(12,11,130,15, 72)]
        [TestCase(27, 0,120,15, 66)]
        [TestCase(27, 4,120,12, 66)]
        [TestCase(27, 5,140,25, 77)]
        [TestCase(27,10,140,10,126)]
        [TestCase(27,11,150,15,135)]
        [TestCase(27,13,100,18,120)]
        public void EachPatronBringsThisMuchMoneyAndTime(int day,int index,int percent,int seconds,int gold)
        {
            var s=Shop(day,80,4);
            s.BookParty(true);
            var p=s.Profile(index);
            Assert.That(p.budgetPercent,Is.EqualTo(percent));
            Assert.That(p.patienceMs,Is.EqualTo(1000*seconds));
            Assert.That(s.Budget(index),Is.EqualTo(gold));
        }

        // The same local event on a weekday and on a weekend.
        [TestCase(11,6,117, 99,72)]
        [TestCase(21,6,156,132,96)]
        [TestCase(12,6,108,108,108)]
        [TestCase(27,6, 66, 66,66)]
        [TestCase( 9,9, 66, 66,66)]
        [TestCase(14,9, 66, 66,66)]
        [TestCase(15,9, 72, 72,72)]
        [TestCase(20,9, 72, 72,72)]
        public void AWeekendDoesNotFillAnEventWallet(int day,int first,int a,int b,int c)
        {
            var s=Shop(day);
            Assert.That(s.Weekend,Is.EqualTo(day==14 || day>=20));
            Assert.That(Enumerable.Range(first,3).All(s.EventVisit));
            Assert.That(Enumerable.Range(first,3).Select(s.Budget),Is.EqualTo(new[] {a,b,c}));
        }

        [TestCase(0,0,92)]
        [TestCase(1,0,96)]
        [TestCase(0,1,98)]
        [TestCase(1,1,100)]
        public void ARegularAddsFourPointsWithinTheScale(int regulars,int golden,int score)
        {
            var s=Shelve(Reach(Open(Shop(8,50,regulars)),0),Loaf,1,golden);
            Assert.That(s.Offer(Loaf) && s.LastScore==score,$"{s.LastScore}");
        }

        // Fifth visitor, a foodie by look, whose favourite is cheese. Only a loaf straight
        // from the oven earns praise: +16 for it, -18 for any other, not the look's +10/-4.
        [TestCase( 9, 0,true,     0,100,Verdict.Praise)]
        [TestCase( 9, 0,true, 12000,100,Verdict.Praise)]
        [TestCase( 9, 0,true, 12999, 90,Verdict.Praise)]
        [TestCase( 9, 0,true, 13000, 89,Verdict.Fair)]
        [TestCase( 9, 0,false,12000, 60,Verdict.Fair)]
        [TestCase( 9, 0,false,12001, 50,Verdict.Poor)]
        [TestCase( 8, 0,false,    0, 68,Verdict.Fair)]
        [TestCase( 8,-1,false,18999, 60,Verdict.Fair)]
        [TestCase( 8,-1,false,19000, 59,Verdict.Poor)]
        [TestCase(13, 1,true,     0, 88,Verdict.Fair)]
        [TestCase(13, 1,false,    0, 48,Verdict.Poor)]
        public void ThePickyGuestJudgesFreshnessAndTime(int day,int tag,bool golden,int wait,int score,Verdict verdict)
        {
            var s=Reach(Open(Shop(day)),BakeryBusiness.PickySlot);
            var id=s.Wanted;
            Assert.That(s.TodaysVerdict==Verdict.None && s.SetPrice(id,tag));
            if (wait>0) s.Advance(wait);
            s=Shelve(s,id,1,golden ? 1 : 0);
            Assert.That(s.Waited==wait && s.Offer(id));
            Assert.That(s.LastScore,Is.EqualTo(score));
            Assert.That(s.TodaysVerdict,Is.EqualTo(verdict));
            Assert.That(Close(s).TodaysVerdict,Is.EqualTo(verdict));
        }

        // The first guest holds up the line for this long. After that four are sent home,
        // and the critic reaches the counter 20.48 s later: before closing or too late.
        [TestCase(125000,Verdict.Poor,42)]
        [TestCase(130000,Verdict.None,47)]
        [TestCase(150000,Verdict.None,50)]
        public void ACriticStillAtTheCounterAtClosingHasSeenEnough(int held,Verdict verdict,int reputation)
        {
            var s=Patiently(Open(Shop(10)),held);
            if (s.TimeLeft>0)
            {
                Reach(s,3);
                Assert.That(s.LetGo());
            }
            if (verdict==Verdict.Poor) Reach(s,4);
            Assert.That(s.TodaysVerdict,Is.EqualTo(Verdict.None));
            if (s.TimeLeft>0) s=Close(s);
            Assert.That(s.TodaysVerdict==verdict && s.Reputation==reputation,$"{s.TodaysVerdict} {s.Reputation}");
        }

        // Four guests sent home cost three points in either table. The verdict comes on top.
        [TestCase( 9, 1,true, 1,48)]
        [TestCase( 9, 1,false,0,47)]
        [TestCase( 9, 0,false,-1,46)]
        [TestCase(10, 1,true, 5,52)]
        [TestCase(10, 1,false,0,47)]
        [TestCase(10, 0,false,-5,42)]
        public void TheCriticWeighsFiveAndAnyOtherPickyGuestOne(int day,int bread,bool golden,int buzz,int reputation)
        {
            var s=Reach(Open(Shop(day)),4);
            Assert.That(s.CriticDay==(day==10) && s.Buzz==0);
            if (bread>0) s=Shelve(s,s.Wanted,1,golden ? 1 : 0);
            Assert.That(bread>0 ? s.Offer(s.Wanted) : s.LetGo());
            Assert.That(s.Buzz==buzz && s.Reputation==50 && s.ReputationChange==0);
            s=Close(s);
            Assert.That(s.Buzz==buzz && s.Reputation==reputation && s.ReputationChange==reputation-50,$"{s.Reputation}");
            Assert.That(s.Tomorrow() && s.Buzz==0 && s.TodaysVerdict==Verdict.None && s.Reputation==reputation);
        }

        [TestCase( 79,true,  81)]
        [TestCase( 83,true,  85)]
        [TestCase( 84,true,  85)]
        [TestCase( 97,true,  95)]
        [TestCase(100,true,  97)]
        [TestCase(  9,false,  1)]
        [TestCase(  8,false,  0)]
        [TestCase(  4,false,  0)]
        [TestCase(  0,false,  0)]
        public void TheClosingRatingStaysOnTheScale(int opening,bool praised,int closing)
        {
            var s=Reach(Open(Shop(10,opening)),4);
            if (praised) s=Shelve(s,Cheese,1,1);
            Assert.That(praised ? s.Offer(Cheese) : s.LetGo());
            s=Close(s);
            Assert.That(s.Buzz,Is.EqualTo(praised ? 5 : -5));
            Assert.That(s.Reputation,Is.EqualTo(closing));
            Assert.That(s.OpeningRating==opening && s.ReputationChange==closing-opening);
            Assert.That(s.Tomorrow() && Resume(s.Snapshot()).Reputation==closing);
        }

        [TestCase( 8,80, 92, 2)]
        [TestCase( 8,80, 91, 1)]
        [TestCase( 8,80, 85, 1)]
        [TestCase( 8,80, 84, 0)]
        [TestCase( 8,80, 75, 0)]
        [TestCase( 8,80, 74,-1)]
        [TestCase( 8,80, 65,-1)]
        [TestCase( 8,80, 64,-3)]
        // Every four points of fame above eighty cost one a day.
        [TestCase( 8,83, 92, 2)]
        [TestCase( 8,84, 92, 1)]
        [TestCase( 8,88, 92, 0)]
        [TestCase( 8,99, 92,-2)]
        [TestCase( 8,100,92,-3)]
        [TestCase( 8,100,64,-8)]
        [TestCase( 7,100,92, 0)]
        [TestCase( 8,79,100, 4)]
        [TestCase( 8,79, 85, 4)]
        [TestCase( 8,79, 84, 2)]
        [TestCase( 8,79, 75, 2)]
        [TestCase( 8,79, 74, 1)]
        [TestCase( 8,79, 65, 1)]
        [TestCase( 8,79, 64,-1)]
        [TestCase( 8,79, 50,-1)]
        [TestCase( 8,79, 49,-3)]
        [TestCase( 7,80, 92, 4)]
        [TestCase( 7,80, 84, 2)]
        [TestCase( 7,80, 64,-1)]
        public void AWellKnownShopIsMeasuredByAStricterTable(int day,int opening,int satisfaction,int shift)
        {
            // One guest has been and nobody else gets anything, so this is the day's average.
            var s=Reach(Open(Shop(day,opening)),1);
            var b=s.Snapshot();
            b.ledger.happiness=b.ledger.lastScore=satisfaction;
            s=Close(Resume(b));
            Assert.That(s.Satisfaction==satisfaction && s.Buzz==0);
            Assert.That(s.ReputationChange,Is.EqualTo(shift));
        }

        [TestCase(96, 99)]
        [TestCase(97,100)]
        [TestCase(98,100)]
        public void APraisedAndPerfectDayStopsAtAHundred(int opening,int closing)
        {
            var s=Shelve(Reach(Open(Shop(10,opening)),4),Cheese,1,1);
            Assert.That(s.Offer(Cheese));
            s=Patiently(s,s.TimeLeft-1);
            var b=s.Snapshot();
            b.ledger.happiness=100*b.ledger.opinions;
            s=Close(Resume(b));
            Assert.That(s.TodaysVerdict==Verdict.Praise && s.Satisfaction==100 && s.Buzz==5);
            Assert.That(s.Reputation,Is.EqualTo(closing));
        }

        [TestCase(31, 500,1000,-1)]
        [TestCase(31,5000,1000, 0)]
        [TestCase(60, 500,   0,-5)]
        [TestCase(60,5000,   0, 0)]
        [TestCase(61, 500,   1, 0)]
        public void OnlyRentStillOwedAfterClosingIsTalkedAbout(int day,int cash,int owed,int buzz)
        {
            var b=Shop(day,cash:cash).Snapshot();
            b.ledger.history.seasons=1;
            b.ledger.history.arrears=owed;
            var s=Close(Open(Resume(b)));
            Assert.That(s.Arrears>0,Is.EqualTo(buzz<0));
            Assert.That(s.Buzz==buzz && s.ReputationChange==buzz,$"{s.Buzz} {s.ReputationChange}");
        }

        // The neighbour with a roll. On the sign it is also the favourite: 92 instead of 78.
        [TestCase(true, 1,    0,98, 1)]
        [TestCase(true, 1,18999,85, 1)]
        [TestCase(true, 1,19000,84, 0)]
        [TestCase(false,0,    0,78, 0)]
        [TestCase(false,0,23999,60, 0)]
        [TestCase(false,0,24000,59,-1)]
        public void AVipIsPleasedFromEightyFiveAndAnnoyedBelowSixty(bool sign,int golden,int wait,int score,int mood)
        {
            var s=Open(Shop(8,60));
            var b=s.Snapshot();
            b.featured=sign ? Roll : Loaf;
            s=Reach(Resume(b),6);
            Assert.That(s.PatronAt(6)==Patron.Vip && s.Wanted==Roll);
            if (wait>0) s.Advance(wait);
            s=Shelve(s,Roll,1,golden);
            Assert.That(s.Offer(Roll) && s.LastScore==score,$"{s.LastScore}");
            Assert.That(s.VipMood,Is.EqualTo(mood));
            // The picky guest had nothing either.
            Assert.That(s.Buzz==mood-1 && Close(s).VipMood==mood);
        }

        [TestCase(true, true,  2)]
        [TestCase(true, false, 0)]
        [TestCase(false,true,  0)]
        [TestCase(false,false,-2)]
        public void TwoVipsAddUpAndCountAtClosing(bool first,bool second,int mood)
        {
            // A morning booking takes the usual three places, so the VIPs come with the next group.
            var s=Shop(11,80);
            Assert.That(s.SetPrice(Cheese,-1));
            Open(s);
            for(int i=9;i<11;i++)
            {
                Reach(s,i);
                Assert.That(s.PatronAt(i)==Patron.Vip && s.Wanted==Cheese);
                bool sold=i==9 ? first : second;
                if (sold) s=Shelve(s,Cheese,1,1);
                Assert.That(sold ? s.Offer(Cheese) : s.LetGo());
            }
            Assert.That(s.VipMood==mood && s.TodaysVerdict==Verdict.Poor);
            s=Close(s);
            Assert.That(s.Buzz==mood-1 && s.Reputation==80-3+mood-1,$"{s.Buzz} {s.Reputation}");
            Assert.That(s.Tomorrow() && s.VipMood==0);
        }

        [TestCase( 2,false)]
        [TestCase( 7,false)]
        [TestCase( 8,false)]
        [TestCase(12,true)]
        [TestCase(13,false)]
        [TestCase(17,true)]
        public void AGroupOrderIsBookedAndCancelledOnlyBeforeOpening(int day,bool offered)
        {
            var s=Shop(day);
            Assert.That(s.PartyOffered==offered && !s.BookParty(false) && s.BookParty(true)==offered);
            if (!offered)
            {
                Assert.That(s.PartyState==PartyOrder.None && s.PartyBread==Bread.None);
                return;
            }
            var id=s.PartyBread;
            Assert.That(id==s.Request(5) && !s.BookParty(true));
            s=Resume(s.Snapshot());
            int three=s.Demand(id);
            Assert.That(s.PartyState==PartyOrder.Booked && s.PatronAt(5)==Patron.Party && s.OrderSize(5)==3);
            Assert.That(s.BookParty(false) && s.PartyState==PartyOrder.None && s.PatronAt(5)==Patron.Casual);
            Assert.That(s.Demand(id)==three-2 && s.OrderSize(5)==1 && !s.BookParty(false));
            Assert.That(s.BookParty(true) && s.Demand(id)==three);
            Open(s);
            Assert.That(!s.BookParty(false) && !s.BookParty(true) && s.PartyState==PartyOrder.Booked);
            s=Close(s);
            Assert.That(!s.BookParty(false) && s.PartyState==PartyOrder.Failed && s.Buzz==-2 && s.Reputation==48);
            Assert.That(s.Tomorrow() && s.PartyState==PartyOrder.None && s.Buzz==0);
        }

        [Test]
        public void ACancelledGroupOrderIsNotABrokenOne()
        {
            var s=Shop(17);
            Assert.That(s.BookParty(true) && s.BookParty(false));
            s=Close(Reach(Open(s),6));
            Assert.That(s.PartyState==PartyOrder.None && s.Career.parties==0);
            Assert.That(s.Buzz==-1 && s.Reputation==46,"Only the picky guest talks");
        }

        static BakeryBusiness Party(int staff=0)
        {
            var s=Shop(17,staff:staff);
            Assert.That(s.BookParty(true));
            Reach(Open(s),BakeryBusiness.PartySlot);
            Assert.That(s.PatronAt(5)==Patron.Party && s.Wanted==Loaf);
            return s;
        }

        // Three loaves of 55 G. One straight from the oven is 25% more, piece by piece.
        [TestCase( 0,0,165)]
        [TestCase( 0,2,193)]
        [TestCase( 0,3,207)]
        [TestCase(-1,1,143)]
        [TestCase( 1,0,198)]
        [TestCase( 1,3,249)]
        public void TheGroupBuysThreeAtOnceAndNeverFewer(int tag,int golden,int paid)
        {
            foreach (int staff in new[] {0,1})
            {
                var s=Party(staff);
                Assert.That(s.SetPrice(Loaf,tag));
                for(int n=1;n<=2;n++)
                {
                    s=Shelve(s,Loaf,1,golden>=n ? 1 : 0);
                    s.Advance(2000);
                    Assert.That(!s.OrderReady && !s.CanOffer(Loaf) && !s.Offer(Loaf) && !s.Negotiating);
                    Assert.That(s.Stock(Loaf)==n && s.Sales+s.UnitsSold+s.ClerkSales==0 && s.Completed==5);
                    Assert.That(s.PartyState,Is.EqualTo(PartyOrder.Booked));
                }
                int cash=s.Cash, opinions=s.Opinions;
                // One loaf more than ordered stays on the shelf.
                s=Shelve(s,Loaf,2,golden==3 ? 1 : 0);
                Assert.That(s.OrderReady && s.CanOffer(Loaf));
                s.Advance(1);
                Assert.That(s.LastPrice==paid && s.Sales==paid && s.Revenue(Loaf)==paid,$"{s.LastPrice}");
                Assert.That(s.Cash,Is.EqualTo(cash-2*BakeryMenu.Cost(Loaf)+paid));
                Assert.That(s.Sold(Loaf)==3 && s.UnitsSold==3 && s.Stock(Loaf)==1 && s.GoldenSales==golden);
                Assert.That(s.Completed==6 && s.Served==1 && s.Customers==1 && s.Opinions==opinions+1 && s.Substituted==0);
                Assert.That(s.PartyState==PartyOrder.Served && s.ClerkSales==staff && s.PriceLevel(Loaf)==tag);
                s=Resume(s.Snapshot());
                // The next in line takes the loaf that is left, or not. Three pieces were one visit.
                s=Close(s);
                Assert.That(s.PartyState==PartyOrder.Served && s.Career.parties==1 && s.Customers==s.Served);
            }
        }

        [Test]
        public void TheGroupLooksUpWhenTheLastPieceIsOutAndNotBefore()
        {
            var s=Shop(17);
            Assert.That(s.Buy(Packs(Loaf,3)) && s.BookParty(true) && s.Open());
            Reach(s,5);
            void Tray(int n)
            {
                Assert.That(s.Add(Ingredient.Flour) && s.SetPortions(n) && s.Knead());
                s.Advance(BakeryBusiness.KneadTime);
                Assert.That(s.UseOven());
                s.Advance(6000);
                Assert.That(s.UseOven() && s.Display());
                s=Resume(s.Snapshot());
            }
            Tray(2);
            Assert.That(s.Customer==BuyerStep.Waiting && s.WillLeave && s.LeavesIn==50000-7500 && s.Stock(Loaf)==2);
            Tray(1);
            Assert.That(s.Customer==BuyerStep.Looking && s.OrderReady && !s.WillLeave && s.LeavesIn==0);
            s.Advance(BakeryBusiness.Restock-1);
            Assert.That(s.UnitsSold,Is.Zero);
            s.Advance(1);
            Assert.That(s.UnitsSold==3 && s.Sales==165 && s.PartyState==PartyOrder.Served);
        }

        // Five sent home and a sour picky guest: 50-3-1. The group adds or takes two.
        [TestCase(true, PartyOrder.Served, 1,48)]
        [TestCase(false,PartyOrder.Failed,-3,44)]
        public void AKeptOrBrokenGroupOrderIsWorthTwoPoints(bool kept,PartyOrder result,int buzz,int reputation)
        {
            var s=Party();
            if (kept) s=Shelve(s,Loaf,3);
            Assert.That(kept ? s.Offer(Loaf) : s.LetGo());
            Assert.That(s.PartyState==result && s.Buzz==buzz);
            s=Close(s);
            Assert.That(s.PartyState==result && s.Buzz==buzz && s.Reputation==reputation,$"{s.Reputation}");
        }

        [TestCase( 8,4,Cheese,24000)]
        [TestCase(17,5,Loaf,  50000)]
        public void NoSubstituteAndNoEndlessWaitForThoseWhoCameForOneThing(int day,int index,Bread wish,int patience)
        {
            var s=Shop(day);
            s.BookParty(true);
            s=Shelve(Reach(Open(s),index),Roll,4);
            Assert.That(s.Wanted==wish && !s.CanOffer(Roll) && !s.Offer(Roll) && s.Substituted==0);
            Assert.That(s.WillLeave && s.LeavesIn==patience);
            s=Patiently(s,patience-1);
            s=Resume(s.Snapshot());
            Assert.That(s.Customer==BuyerStep.Waiting && s.LeavesIn==1 && s.Completed==index);
            s.Advance(1);
            Assert.That(s.Customer==BuyerStep.Leaving && s.Completed==index+1 && s.Missed==index+1 && s.PriceLosses==0);
            Assert.That(s.LastScore==35 && s.TodaysVerdict==Verdict.Poor);
            Assert.That(s.PartyState,Is.EqualTo(index==5 ? PartyOrder.Failed : PartyOrder.None));
            // Anybody else waits for the oven all day, or takes a roll instead.
            Reach(s,index==4 ? 5 : 9);
            Assert.That(!s.WillLeave && s.LeavesIn==0 && s.Wanted==Cheese);
            Assert.That(s.Offer(Roll) && s.Substituted==1);
        }

        // With two helpers the loaves are still in the oven when the guest arrives. A solo owner
        // or a clerk has them on the shelf. Missed: how many leave empty-handed within a minute.
        [TestCase( 8,4,0,0, 0,1)]
        [TestCase( 9,4,2,1, 0,0)]
        [TestCase( 9,4,0,1, 1,2)]
        [TestCase( 9,4,1,1, 1,0)]
        [TestCase(17,5,0,0, 0,1)]
        [TestCase(17,5,2,2, 0,1)]
        [TestCase(17,5,2,3, 0,0)]
        [TestCase(27,5,1,3, 1,0)]
        public void TheSizeOfAFrameNeverDecidesWhoLeaves(int day,int index,int staff,int tray,int tag,int missed)
        {
            var s=Shop(day,staff:staff);
            s.BookParty(true);
            Reach(Open(s),index);
            Assert.That(s.SetPrice(Loaf,tag));
            if (staff==2)
            {
                var b=s.Snapshot();
                b.ovens[0]=new OvenLoad {bread=Loaf,count=tray,left=6000,duration=6000};
                b.materials+=25*tray;
                b.ordered+=25*tray;
                b.cash-=25*tray;
                s=Resume(b);
            }
            else if (tray>0) s=Shelve(s,Loaf,tray);
            var start=s.Snapshot();
            int before=s.Missed;
            string Play(int frame,int total,bool reload)
            {
                var run=Resume(start);
                for(int t=0;t<total;t+=frame)
                {
                    run.Advance(Math.Min(frame,total-t));
                    if (reload) run=Resume(run.Snapshot());
                }
                if (total==60000) Assert.That(run.Missed-before,Is.EqualTo(missed));
                return Dump(run.Snapshot());
            }
            foreach (int total in new[] {60000,s.TimeLeft})
            {
                string whole=Play(total,total,false);
                Assert.That(Play(1,total,false),Is.EqualTo(whole),$"1 ms, {total}");
                Assert.That(Play(33,total,false),Is.EqualTo(whole),$"33 ms, {total}");
                Assert.That(Play(997,total,true),Is.EqualTo(whole),$"reloads, {total}");
            }
        }

        [Test]
        public void NothingIsPriceLostBeforeTheOrderIsThere()
        {
            // The picky guest has exactly the standard price. A higher tag matters once there is bread.
            var s=Reach(Open(Shop(8)),4);
            Assert.That(s.SetPrice(Cheese,1) && s.Overpriced && !s.Negotiating && s.NegotiationLeft==0);
            s.Advance(20000);
            var sent=Resume(s.Snapshot());
            Assert.That(sent.LetGo() && sent.PriceLosses==0 && sent.Missed==5);
            s=Shelve(s,Cheese,1);
            Assert.That(s.Negotiating && s.NegotiationLeft==12000 && !s.WillLeave && s.LeavesIn==0);
            s.Advance(11999);
            Assert.That(s.PriceLosses==0 && s.Customer==BuyerStep.Waiting);
            s.Advance(1);
            Assert.That(s.PriceLosses==1 && s.Stock(Cheese)==1 && s.TodaysVerdict==Verdict.Poor);
        }

        [TestCase(true, 3,0)]
        [TestCase(true, 5,2)]
        [TestCase(false,3,3)]
        public void ConsignmentLeavesTheBookedPiecesButTheCounterSellsThem(bool booked,int stock,int sold)
        {
            var s=Shop(17);
            if (booked) Assert.That(s.BookParty(true));
            s=Shelve(Open(s),Loaf,stock);
            Assert.That(s.Stamp(10000,true));
            s.ReturnAt(10000+4*3600);
            Assert.That(s.AwaySold==sold && s.Stock(Loaf)==stock-sold,$"{s.AwaySold}");
            // The first in line is served from the same shelf.
            s=Resume(s.Snapshot());
            s.Advance(3000);
            Assert.That(s.Sold(Loaf),Is.EqualTo(sold+(stock>sold ? 1 : 0)));
        }

        [TestCase( 7,50,6,0)]
        [TestCase( 8,59,6,3)]
        [TestCase( 8,60,7,2)]
        [TestCase( 8,80,8,1)]
        [TestCase( 9,50,6,3)]
        [TestCase(10,60,7,2)]
        [TestCase(11,50,9,3)]
        [TestCase(12,60,10,2)]
        [TestCase(12,80,11,1)]
        public void TheRestOfTheVipGroupReadsTheTags(int day,int reputation,int first,int count)
        {
            var s=Shop(day,reputation);
            for(int i=-1;i<=s.Guests;i++)
                Assert.That(s.ComparesPrices(i),Is.EqualTo(i>=first && i<first+count),$"Visitor {i}");
        }

        // The usual order is a roll on day 8, a loaf on day 12. A shared lowest step keeps it.
        [TestCase( 8, 0, 0, 0,Roll)]
        [TestCase( 8,-1,-1,-1,Roll)]
        [TestCase( 8, 1, 1, 1,Roll)]
        [TestCase( 8,-1,-1, 0,Roll)]
        [TestCase( 8, 1, 0, 0,Roll)]
        [TestCase( 8, 0, 0,-1,Cheese)]
        [TestCase( 8, 1, 1, 0,Cheese)]
        [TestCase( 8,-1, 0, 0,Loaf)]
        [TestCase( 8, 0, 1, 1,Loaf)]
        [TestCase(12, 0, 0, 0,Loaf)]
        [TestCase(12, 0,-1, 0,Roll)]
        [TestCase(12, 1, 1, 0,Cheese)]
        public void TheTagsAtOpeningDecideForTheWholeDay(int day,int loaf,int roll,int cheese,Bread pick)
        {
            var s=Shop(day,60);
            int vip=day==8 ? 6 : 9;
            var usual=day==8 ? Roll : Loaf;
            void Tags(int a,int b,int c) => Assert.That(s.SetPrice(Loaf,a) && s.SetPrice(Roll,b) && s.SetPrice(Cheese,c));
            void Check(string when)
            {
                Assert.That(s.Request(vip),Is.EqualTo(usual),$"The VIP does not compare, {when}");
                Assert.That(s.Request(vip+1)==pick && s.Request(vip+2)==pick,$"{s.Request(vip+1)}, {when}");
            }
            // Until the door opens the choice moves with every tag.
            Tags(1,0,-1);
            Assert.That(s.Request(vip+1),Is.EqualTo(Cheese));
            Tags(loaf,roll,cheese);
            Check("preparing");
            Open(s);
            Check("opened");
            foreach (var other in new[] {(1,0,-1),(-1,0,1),(0,-1,1),(0,0,0)})
            {
                Tags(other.Item1,other.Item2,other.Item3);
                s=Resume(s.Snapshot());
                Check($"tags {other}");
            }
            Reach(s,vip+1);
            Assert.That(s.Wanted,Is.EqualTo(pick));
            Tags(1,-1,0);
            s=Close(s);
            Check("closed");
            // The next morning is a new door: the usual order is cheese on day 9 and a loaf on day 13.
            Assert.That(s.Tomorrow() && s.PriceLevel(Roll)==-1);
            int next=Enumerable.Range(0,s.Guests).First(s.ComparesPrices);
            Assert.That(s.Request(next),Is.EqualTo(Roll));
            Tags(0,0,0);
            Assert.That(s.Request(next),Is.EqualTo(day==8 ? Cheese : Loaf));
        }

        [Test]
        public void APreviewedTagIsExactlyWhatHappensAfterOpeningWithIt()
        {
            // Thirty days cover every mix of weather, trend, event and weekend.
            var menu=new[] {Loaf,Roll,Cheese,Bread.Melon};
            for(int day=8;day<38;day++)
            foreach (int reputation in new[] {50,80})
            {
                var b=Shop(day,reputation,day%5).Snapshot();
                b.unlocked=1<<(int)Bread.Melon;
                var s=Resume(b);
                s.BookParty(day%2==0);
                Assert.That(s.Buy(Packs(Loaf,1)) && s.Promote(menu[day%4]));
                for(int tags=0;tags<27;tags++)
                {
                    Assert.That(s.SetPrice(Loaf,tags%3-1) && s.SetPrice(Roll,tags/3%3-1) && s.SetPrice(Cheese,tags/9-1));
                    string before=Dump(s.Snapshot());
                    foreach (var id in menu)
                    for(int tier=-1;tier<=1;tier++)
                    {
                        int orders=s.Orders(id,tier), buyers=s.Buyers(id,tier), chance=s.Chance(id,tier);
                        var real=Resume(s.Snapshot());
                        Assert.That(real.SetPrice(id,tier) && real.Open());
                        int wanted=0, paying=0;
                        for(int i=0;i<real.Guests;i++)
                        {
                            if (real.Request(i)!=id) continue;
                            wanted+=real.OrderSize(i);
                            if (real.Budget(i)>=real.Price(id)) paying+=real.OrderSize(i);
                        }
                        string at=$"Day {day}, rating {reputation}, tags {tags}, {id} at {tier}";
                        Assert.That(orders,Is.EqualTo(wanted),at);
                        Assert.That(buyers,Is.EqualTo(paying),at);
                        Assert.That(chance,Is.EqualTo(wanted==0 ? 0 : (paying*100+wanted/2)/wanted),at);
                        Assert.That(real.Demand(id)==wanted && real.Demand(id,true)==paying,at);
                    }
                    Assert.That(Dump(s.Snapshot()),Is.EqualTo(before),"A preview writes nothing");
                }
            }
        }

        [Test]
        public void DuringServiceAPreviewCountsWhoIsLeftAndMovesNobody()
        {
            var s=Shop(12);
            Assert.That(s.BookParty(true) && s.SetPrice(Roll,-1));
            Open(s);
            foreach (int index in new[] {0,3,5,6,10})
            {
                Reach(s,index);
                // Two for the trend, the group's three, the event, those who compared prices, the thirteenth.
                if (index==3) Assert.That(s.Orders(Roll,0),Is.EqualTo(2+3+3+3+1));
                foreach (var id in new[] {Loaf,Roll,Cheese})
                for(int tier=-1;tier<=1;tier++)
                {
                    int orders=s.Orders(id,tier), buyers=s.Buyers(id,tier);
                    var real=Resume(s.Snapshot());
                    Assert.That(real.SetPrice(id,tier));
                    Assert.That(real.Demand(id)==orders && real.Demand(id,true)==buyers,$"{index} {id} {tier}");
                    Assert.That(orders,Is.EqualTo(s.Demand(id)),"The line was fixed at opening");
                }
            }
            Assert.That(s.Orders(Bread.Cake,0)+s.Buyers(Bread.Cake,0)+s.Chance(Bread.Cake,0)==0,"Not on the menu");
            Assert.That(s.Orders(Roll,2)+s.Orders(Roll,-2)+s.Buyers(Roll,2)==0,"No such tag");
        }

        // The low tag that drew these visitors holds for them. Putting it up again after
        // opening used to bring full price from people who had come for the discount.
        [Test]
        public void ALateRaiseGetsNoMoreThanTheTagOnTheDoor()
        {
            var s=Shop(12);
            Assert.That(s.SetPrice(Cheese,-1));
            Assert.That(Open(s).SetPrice(Cheese,0));
            int next=Enumerable.Range(0,s.Guests).First(s.ComparesPrices), low=BakeryBusiness.Quote(Cheese,-1);
            Assert.That(s.Budget(next),Is.EqualTo(low));
            Assert.That(s.Buyers(Cheese,0),Is.LessThan(s.Buyers(Cheese,-1)));
            s=Reach(s,next);
            Assert.That(s.Wanted==Cheese);
            s=Shelve(s,Cheese,1);
            Assert.That(s.Overpriced && s.Negotiating);
            var kept=Resume(s.Snapshot());
            Assert.That(kept.SetPrice(Cheese,-1) && !kept.Overpriced);
            kept.Advance(1);
            Assert.That(kept.LastPrice,Is.EqualTo(low));
            s.Advance(s.NegotiationLeft);
            Assert.That(s.PriceLosses==1 && s.Stock(Cheese)==1);
        }

        // With every tag up before opening nobody has read a better offer.
        [Test]
        public void ATagRaisedBeforeOpeningIsPaidInFull()
        {
            var s=Shop(15);
            foreach (var id in new[] { Loaf,Roll,Cheese }) Assert.That(s.SetPrice(id,1));
            s=Reach(Open(s),6);
            Assert.That(s.ComparesPrices(6) && s.Budget(6)>=144);
            s=Shelve(s,Cheese,1);
            s.Advance(1);
            Assert.That(s.LastPrice,Is.EqualTo(144));
        }

        [Test]
        public void ASavedOfferNeedsItsBread()
        {
            var book=Open(Shop(12)).Snapshot();
            book.ledger.offer=2;
            Assert.That(!BakeryBusiness.TryRestore(book,out _));
            book.ledger.offer=1;
            book.ledger.bargain=Bread.None;
            Assert.That(!BakeryBusiness.TryRestore(book,out _));
        }

        // A schoolchild with 72 G, a commuter with the standard price, a neighbour with plenty.
        [TestCase( 5,9, 1, 72)]
        [TestCase( 5,9, 0, 72)]
        [TestCase(15,9, 1,  0)]
        [TestCase(15,9, 0, 72)]
        [TestCase(15,9,-1, 72)]
        [TestCase(15,5, 1, 55)]
        [TestCase(15,5, 0, 55)]
        [TestCase(15,6, 1,120)]
        [TestCase(15,4, 1, 55)]
        public void AClerkGoesOneStepBelowTheTagAndNoFurther(int day,int index,int tag,int paid)
        {
            var s=Reach(Open(Shop(day,staff:1)),index);
            var id=s.Wanted;
            Assert.That(s.SetPrice(id,tag));
            s=Shelve(s,id,1);
            if (paid>0)
            {
                Assert.That(!s.Negotiating);
                s.Advance(1);
                Assert.That(s.LastPrice==paid && s.ClerkSales==1 && s.PriceLevel(id)==tag,$"{s.LastPrice}");
                return;
            }
            int patience=s.Profile(index).patienceMs;
            Assert.That(s.Negotiating && s.NegotiationLeft==patience);
            s=Patiently(s,patience-1);
            s=Resume(s.Snapshot());
            Assert.That(s.NegotiationLeft==1 && s.ClerkSales+s.UnitsSold+s.PriceLosses==0);
            // A lower tag is within the clerk's reach again.
            var rescued=Resume(s.Snapshot());
            Assert.That(rescued.SetPrice(id,0) && !rescued.Negotiating);
            rescued.Advance(1);
            Assert.That(rescued.LastPrice==72 && rescued.ClerkSales==1 && rescued.PriceLosses==0);
            s.Advance(1);
            Assert.That(s.PriceLosses==1 && s.Completed==index+1 && s.Stock(id)==1 && s.ClerkSales==0);
        }

        // The page a price is chosen from. What it promises is what the counter takes in,
        // whoever stands at the till, from the first visitor to the last.
        [Test]
        public void TheForecastIsWhatTheCounterTakesIn()
        {
            var menu=new[] {Loaf,Roll,Cheese};
            int bargains=0;
            foreach (int day in new[] {5,9,12,15,20,27})
            for(int staff=0;staff<2;staff++)
            for(int tag=-1;tag<=1;tag++)
            {
                var s=Shop(day,65,2,staff);
                s.BookParty(true);
                foreach (var id in menu) Assert.That(s.SetPrice(id,tag));
                (int sold,int income) Ahead()
                {
                    int sold=0, sum=0;
                    foreach (var id in menu) { sold+=s.Takings(id,tag,out int income); sum+=income; }
                    return (sold,sum);
                }
                var promise=Ahead();
                if (staff>0) bargains+=promise.sold-menu.Sum(id=>s.Buyers(id,tag));
                else Assert.That(promise.sold,Is.EqualTo(menu.Sum(id=>s.Buyers(id,tag))),"Nobody at the till comes down");
                Open(s);
                for(int i=0;i<s.Guests;i++)
                {
                    string at=$"Day {day}, staff {staff}, tag {tag}, visitor {i}";
                    // A loaf left by the one before may already be sold on arrival.
                    while (s.Completed<i || s.Completed==i && s.Customer!=BuyerStep.Waiting)
                    {
                        Assert.That(s.Hours==ShopHours.Open,at);
                        if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo());
                        else s.Advance(10);
                    }
                    Assert.That(Ahead(),Is.EqualTo((promise.sold-s.UnitsSold,promise.income-s.Sales)),at);
                    if (s.Completed>i) continue;
                    var wish=s.Wanted;
                    int short_=s.OrderSize(i)-s.Stock(wish);
                    if (short_>0) s=Shelve(s,wish,short_);
                    // A tired clerk takes a moment at the till.
                    s.Advance(1+(staff>0 ? s.TillDelay : 0));
                }
                Assert.That((s.UnitsSold,s.Sales),Is.EqualTo(promise),$"Day {day}, staff {staff}, tag {tag}");
            }
            Assert.That(bargains,Is.GreaterThan(20),"The clerk never came down");
        }

        // Visitors four and five come for the popular loaf as well, and they come first.
        [Test]
        public void ThePartyCounterLeavesOutWhatTheVisitorsBeforeItTake()
        {
            var s=Shop(12);
            var bread=s.PartyBread;
            Assert.That(s.PartyNeed==0 && s.PartyStock==0 && s.BookParty(true));
            int ahead=Enumerable.Range(0,BakeryBusiness.PartySlot).Count(i=>s.Request(i)==bread);
            Assert.That(ahead>0 && s.PartyNeed==ahead+3 && s.PartyStock==0);
            s=Shelve(Open(s),bread,3);
            Assert.That(s.PartyStock,Is.EqualTo(3-ahead));
            s=Reach(s,BakeryBusiness.PartySlot);
            Assert.That(s.UnitsSold==ahead && s.PartyNeed==3 && !s.OrderReady);
            Assert.That(s.PartyStock==3-ahead && s.Stock(bread)==3-ahead,"The number on the card never went down");
        }

        // The two seats are for tomorrow. Tonight's receipt still counts today's visitors.
        [Test]
        public void AnExtensionBoughtTonightBringsItsGuestsTomorrow()
        {
            var s=Close(Open(Shop(12)));
            int guests=s.Guests;
            var plain=Resume(s.Snapshot());
            Assert.That(s.Improve(FitOut.Floor) && s.FloorLevel==1 && s.Guests==guests);
            s=Resume(s.Snapshot());
            Assert.That(s.Guests,Is.EqualTo(guests));
            Assert.That(s.Tomorrow() && plain.Tomorrow() && s.Guests==plain.Guests+2);
            var forged=s.Snapshot();
            forged.widened=true;
            Assert.That(!BakeryBusiness.TryRestore(forged,out _),"An extension nobody bought tonight");
        }
    }
}
