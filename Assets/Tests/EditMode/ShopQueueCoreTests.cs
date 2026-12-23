using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;

namespace CheeseCat.Tests
{
    // The guests behind the counter: their clocks, what a wait does to the books, and how they look
    // and walk while it runs.
    public sealed class ShopQueueCoreTests
    {
        const int Day=BakeryBusiness.ServiceMs;
        const float Step=1f/30;

        static BakeryBusiness Open(int day=3,int reputation=50,int regulars=0,int since=1,int staff=0)
        {
            // With a clerk the shop has room for one.
            var s=Resume(new ShopBook {day=day,cash=3000,opening=3000,regulars=regulars,since=since,staff=staff,floor=staff>0 ? 1 : 0,
                ledger=new OwnerLedger {reputation=reputation}});
            var basket=new int[BakeryMenu.Slots];
            basket[(int)Bread.Loaf]=1;
            Assert.That(s.Buy(basket) && s.Open());
            return s;
        }
        static readonly Bread[] Staples={Bread.Loaf,Bread.Croissant,Bread.Cheese};
        // Bread paid for and on the shelf at this very moment, as far as there is room.
        static BakeryBusiness Shelve(BakeryBusiness s,Bread id,int n)
        {
            var b=Resume(s.Snapshot()).Snapshot();
            n=Math.Min(n,Math.Max(0,s.Space));
            b.stock[(int)id]+=n;
            b.made[(int)id]+=n;
            b.materials+=n*BakeryMenu.Cost(id);
            b.ordered+=n*BakeryMenu.Cost(id);
            b.cash-=n*BakeryMenu.Cost(id);
            return Resume(b);
        }
        // The bread of every order from the counter to this visitor, and no more.
        static BakeryBusiness Serve(BakeryBusiness s,int last)
        {
            for(int i=s.Completed;i<=last;i++) if (!s.Gone(i)) s=Shelve(s,s.Request(i),s.OrderSize(i));
            return s;
        }

        [Test]
        public void AWaitCostsNothingAtFirstAndTwelvePointsAtMost()
        {
            Assert.That(new[] {0,19999,20000,25000,30000,40000}.Select(t=>BakeryBusiness.LineCost(t,40000)),
                Is.EqualTo(new[] {0,0,4,6,8,12}));
            for(int t=1;t<=40000;t++) Assert.That(BakeryBusiness.LineCost(t,40000),Is.GreaterThanOrEqualTo(BakeryBusiness.LineCost(t-1,40000)));
        }

        // The same guest, the same loaf at the same price: only the time behind the counter differs.
        // Before the line had a clock all of these visits had one and the same rating.
        [Test]
        public void TheTimeInLineIsInTheRatingAndInTheReputation()
        {
            var seen=new List<int>();
            foreach(int held in new[] {0,15000,25000,38000,44000})
            {
                var s=Open();
                s.Advance(2820+held);
                Assert.That(s.InLine(0)==1 && s.LineWait(0)>=held && s.LeftLine==0,"held "+held);
                int limit=s.LineLimit(1);
                s=Serve(s,1);
                while(s.Completed==0) s.Advance(33);
                while(s.Customer!=BuyerStep.Entering) s.Advance(33);
                int stood=s.Stood;
                Assert.That(stood,Is.GreaterThan(held).And.LessThan(limit));
                while(s.Completed==1) s.Advance(33);
                Assert.That(s.Served==2 && s.Stood==0);
                seen.Add(s.LastScore+BakeryBusiness.LineCost(stood,limit));
                if (held==0) Assert.That(s.LastScore,Is.EqualTo(seen[0]),"A short wait costs nothing");
                if (held==44000) Assert.That(s.LastScore,Is.LessThanOrEqualTo(seen[0]-10));
            }
            Assert.That(seen.Distinct().Count(),Is.EqualTo(1),string.Join(" ",seen));
        }

        // Nobody bakes. The second and third visitor stand there from the first second on.
        [Test]
        public void ANeglectedLineGoesHomeAndTellsOthers()
        {
            var s=Open();
            int first=s.LineLimit(1), second=s.LineLimit(2);
            Assert.That(first,Is.EqualTo(20000+2*s.Profile(1).patienceMs).And.LessThan(second));
            s.Advance(first-1);
            Assert.That(s.LeftLine==0 && s.InLine(0)==1 && s.InLine(1)==2 && s.LineWait(0)==first-1);
            int orders=s.Orders(s.Request(1),0), score=s.LastScore, cash=s.Cash;
            s=Resume(s.Snapshot());
            s.Advance(1);
            Assert.That(s.LeftLine==1 && s.Gone(1) && !s.Gone(2) && s.InLine(0)==2,"The one behind moves up");
            Assert.That(s.Opinions==1 && s.Satisfaction==35 && s.LastScore==score && s.Cash==cash);
            Assert.That(s.Orders(s.Request(1),0),Is.EqualTo(orders-1),"The sale is lost");
            Assert.That(s.StillToCome,Is.EqualTo(s.Guests-1));
            Assert.That(s.LineWait(0),Is.EqualTo(Math.Min(first,second*3/4)),"New hope for whoever is left");
            Assert.That(s.Completed==0 && s.Missed==0 && s.Customer==BuyerStep.Waiting,"The counter does not notice");
            s=Resume(s.Snapshot());
            s.Advance(s.TimeLeft);
            s=Resume(s.Snapshot());
            Assert.That(s.LeftLine,Is.InRange(3,6));
            Assert.That(s.Opinions==s.LeftLine && s.Satisfaction==35 && s.Served==0 && s.Sales==0);
            Assert.That(s.Reputation,Is.EqualTo(47),"A neglected day is no longer free");
            Assert.That(s.Trail(6).missed,Is.EqualTo(s.LeftLine));
            Assert.That(s.Tomorrow() && s.LeftLine==0 && s.StillToCome==s.Guests);
        }

        [Test]
        public void BreadTheyCameForSlowsTheClock()
        {
            // Day 6: three loaves, then three croissants. The third visitor keeps the counter waiting.
            BakeryBusiness Stuck()
            {
                var s=Open(6);
                while (s.Completed<2 || s.InLine(1)!=4 || s.Customer!=BuyerStep.Waiting)
                {
                    if (s.Customer==BuyerStep.Waiting && s.Completed<2) Assert.That(s.LetGo());
                    s.Advance(33);
                }
                return s;
            }
            BakeryBusiness hungry=Stuck(), calm=Shelve(Stuck(),Bread.Croissant,1);
            Assert.That(!hungry.SeesOrder(3) && !hungry.SeesOrder(4));
            Assert.That(calm.SeesOrder(3) && !calm.SeesOrder(4) && calm.Customer==BuyerStep.Waiting,"One loaf calms one guest");
            int first=hungry.LineWait(0), second=hungry.LineWait(1);
            hungry.Advance(10000);
            calm.Advance(10000);
            Assert.That((hungry.LineWait(0),hungry.LineWait(1)),Is.EqualTo((first+10000,second+10000)));
            Assert.That((calm.LineWait(0),calm.LineWait(1)),Is.EqualTo((first+5000,second+10000)));
            Assert.That(hungry.Weariness(0),Is.GreaterThan(calm.Weariness(0)));
            // Whoever is before them in the line gets theirs first.
            calm=Shelve(calm,Bread.Croissant,1);
            Assert.That(calm.SeesOrder(3) && calm.SeesOrder(4));
        }

        // The first day teaches, and whoever came for one thing stays for it.
        [Test]
        public void SomeNeverLeaveTheLine()
        {
            var s=new BakeryBusiness();
            var basket=new int[BakeryMenu.Slots];
            basket[(int)Bread.Loaf]=1;
            Assert.That(s.Buy(basket) && s.Open());
            s.Advance(Day-1);
            Assert.That(s.LeftLine==0 && s.Weariness(0)==1 && s.Weariness(1)==1 && s.Tired(0));
            s.Advance(1);
            Assert.That(s.Opinions==0 && s.Reputation==50 && s.LineWait(0)==0);

            // A picky guest in line on the eighth day.
            s=Open(8);
            while(s.InLine(1)!=BakeryBusiness.PickySlot && s.InLine(0)!=BakeryBusiness.PickySlot)
            {
                if (s.Customer==BuyerStep.Waiting) Assert.That(s.LetGo());
                s.Advance(100);
            }
            while(s.Hours==ShopHours.Open) { Assert.That(!s.Gone(BakeryBusiness.PickySlot)); s.Advance(100); }
            Assert.That(s.LeftLine,Is.GreaterThan(1),"Others did");
        }

        [Test]
        public void AVipWhoGivesUpTellsTheTown()
        {
            var s=Open(8,85);
            int vip=Enumerable.Range(0,s.Guests).First(i=>s.PatronAt(i)==Patron.Vip);
            while(!s.Gone(vip) && s.Hours==ShopHours.Open)
            {
                if (s.Customer==BuyerStep.Waiting && s.Completed<vip-1) Assert.That(s.LetGo());
                s.Advance(100);
            }
            Assert.That(s.Gone(vip) && s.VipMood==-1);
            Resume(s.Snapshot());
        }

        // A day that began under the old rules ends by them.
        [Test]
        public void ADayFromAnOlderSaveHasNoClocks()
        {
            var s=Open(9,since:10);
            s.Advance(Day-1);
            var b=s.Snapshot();
            Assert.That((b.ledger.line,b.ledger.lineNext,b.ledger.stood,b.ledger.strayed,s.Opinions),Is.EqualTo((0,0,0,0,0)));
            b.ledger.line=1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }

        // The same hands at the same moments, whatever the length of a frame and wherever it is saved.
        [Test]
        public void TheSizeOfAFrameChangesNothing([Range(1,12)] int seed)
        {
            string Play(int frame,bool reload)
            {
                var dice=new Random(seed);
                var s=Open(2+seed,30+5*seed,seed%5,staff:seed%2);
                string clocks="";
                int next=0;
                while(s.Hours==ShopHours.Open)
                {
                    if (s.Elapsed==next)
                    {
                        clocks+=$"{s.LineWait(0)}/{s.LineWait(1)}/{s.Stood} ";
                        next+=1500+dice.Next(9000);
                        int act=dice.Next(4);
                        if (act==0) s=Shelve(s,Staples[dice.Next(3)],1);
                        else if (act==1) s.LetGo();
                        else if (act==2 && s.Wanted!=Bread.None) s=Shelve(s,s.Wanted,s.OrderSize(s.Completed));
                    }
                    s.Advance(Math.Min(frame,next-s.Elapsed));
                    if (reload) s=Resume(s.Snapshot());
                }
                return $"{clocks}{s.LeftLine} {s.Snapshot().ledger.strayed} {s.Served} {s.Missed} {s.Opinions} {s.Satisfaction} {s.Reputation} {s.Cash} {s.VipMood} {s.TodaysVerdict}";
            }
            string whole=Play(int.MaxValue,false);
            Assert.That(Play(1,false),Is.EqualTo(whole));
            Assert.That(Play(33,false),Is.EqualTo(whole));
            Assert.That(Play(997,true),Is.EqualTo(whole));
        }

        [Test]
        public void ALineThatCannotHaveHappenedIsRefused()
        {
            var s=Open();
            s.Advance(s.LineLimit(1)+4000);
            Assert.That(s.LeftLine==1 && s.InLine(0)==2 && s.InLine(1)==3);
            var good=s.Snapshot();
            Assert.That(good.ledger.strayed==2 && BakeryBusiness.TryRestore(good,out _));
            void Refuse(string why,Action<ShopBook> edit)
            {
                var b=good.Copy();
                edit(b);
                Assert.That(!BakeryBusiness.TryRestore(b,out _),why);
            }
            Refuse("less than nothing",b=>b.ledger.line=-1);
            Refuse("beyond the limit",b=>b.ledger.line=s.LineLimit(2)+1);
            Refuse("longer than they have been there",b=>b.ledger.lineNext=s.Elapsed-BakeryBusiness.DoorTime(3)+1);
            Refuse("the counter stood longer than the day",b=>b.ledger.stood=s.Elapsed+1);
            Refuse("the guest at the counter has left the line",b=>b.ledger.strayed|=1);
            Refuse("nobody of that number",b=>b.ledger.strayed|=1<<25);
            Refuse("not due yet",b=>b.ledger.strayed|=1<<9);
            Refuse("a negative mask",b=>b.ledger.strayed|=int.MinValue);
            Refuse("more opinions than guests",b=>{ b.ledger.opinions++; b.ledger.happiness+=35; });
            Refuse("on the first day",b=>{ b.day=1; b.ledger.trail=new DayLine[BakeryBusiness.TrailDays]; });
            s=Open();
            s.Advance(3000);
            Assert.That(s.LetGo());
            s.Advance(5000);
            Assert.That(s.InLine(0)==2 && s.InLine(1)<0 && s.Stood>0);
            good=s.Snapshot();
            Refuse("a place without a guest",b=>b.ledger.lineNext=1);
            s=Open();
            good=s.Snapshot();
            Assert.That(BakeryBusiness.TryRestore(good,out _));
            Refuse("in line before anybody was",b=>b.ledger.line=1);
        }

        // Everybody who is counted is counted once, on days where bread, patience and luck are mixed.
        [Test]
        public void NobodyIsCountedTwice([Range(1,20)] int seed)
        {
            var dice=new Random(seed);
            var s=Open(2+dice.Next(28),dice.Next(100),dice.Next(5));
            while(s.Hours==ShopHours.Open)
            {
                if (dice.Next(60)==0) s=Shelve(s,Staples[dice.Next(3)],1);
                if (dice.Next(200)==0) s.LetGo();
                s.Advance(100);
                int gone=Enumerable.Range(0,s.Guests).Count(s.Gone);
                int passed=Enumerable.Range(0,s.Completed).Count(s.Gone);
                Assert.That(s.LeftLine,Is.EqualTo(gone));
                Assert.That(s.Served+s.Missed+passed,Is.EqualTo(s.Completed));
                Assert.That(s.StillToCome,Is.EqualTo(Enumerable.Range(s.Completed,s.Guests-s.Completed).Count(i=>!s.Gone(i))));
                Assert.That(s.Completed==s.Guests || !s.Gone(s.Completed));
                Assert.That(s.Opinions,Is.EqualTo(s.Served+s.Missed+s.LeftLine));
                var orders=Staples.Sum(id=>s.Demand(id));
                Assert.That(orders,Is.LessThanOrEqualTo(s.StillToCome+2));
                for(int place=0;place<BakeryBusiness.LinePlaces;place++)
                    if (s.InLine(place)>=0) Assert.That(!s.Gone(s.InLine(place)) && s.InLine(place)>s.AtCounter);
            }
            Resume(s.Snapshot());
        }

        static float Apart(ShopLine.Guest a,ShopLine.Guest b) => (float)Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z));

        // Whoever gives up walks out past everybody else: no sliding, no jumping, no walking through
        // anybody, whatever the counter does in the meantime.
        [Test]
        public void WhoeverGivesUpWalksOutPastTheOthers()
        {
            int all=0, room=0;
            for(int seed=1;seed<=90;seed++)
            {
                var (left,stepped)=WalkOut(seed);
                all+=left;
                room+=stepped>0 ? 1 : 0;
            }
            Assert.That(all,Is.GreaterThan(120));
            Assert.That(room,Is.GreaterThan(30),"Days on which somebody made room");
        }
        static (int left,int stepped) WalkOut(int seed)
        {
            var dice=new Random(seed);
            var s=Open(2+seed%7,50,seed%5);
            var line=new ShopLine();
            var before=new Dictionary<int,(float x,float z,float weary)>();
            float closest=9;
            string where="";
            int left=0, gone=0, stepped=0, rush=dice.Next(4);
            int ms=0;
            for (int tick=1;s.Hours==ShopHours.Open;tick++)
            {
                line.Tick(s,Step,false);
                var guests=new[] { line.Counter,line.At(0),line.At(1),line.Away }.Where(g=>g.Visit>=0).ToList();
                Assert.That(guests.Select(g=>g.Visit),Is.Unique);
                Assert.That(guests.Select(g=>BakeryBusiness.KindAt(g.Visit)),Is.Unique,"One figure in two places");
                if (line.Away.Visit>=0 && line.At(0).Visit>=0 && Math.Abs(line.At(0).X-ShopLine.AsideX)<.01f) stepped++;
                foreach (var g in guests)
                {
                    if (before.TryGetValue(g.Visit,out var old))
                    {
                        double dx=g.X-old.x, dz=g.Z-old.z, moved=Math.Sqrt(dx*dx+dz*dz);
                        Assert.That(moved,Is.LessThan(.24),$"Visit {g.Visit} jumped at {s.Elapsed}");
                        if (moved>1e-5)
                            Assert.That(Acceptance.HeadingMatches((float)Math.IEEERemainder(Math.Atan2(-dx,dz)*180/Math.PI-g.Yaw,360)),
                                $"Visit {g.Visit} walks sideways at {s.Elapsed}");
                        // Its look follows the clock without a jerk.
                        if (g!=line.Away) Assert.That(Math.Abs(g.Weary-old.weary),Is.LessThan(.031f),$"Visit {g.Visit} at {s.Elapsed}");
                    }
                    else Assert.That(Math.Abs(g.X-ShopLine.DoorX)+Math.Abs(g.Z-ShopLine.DoorZ),Is.LessThan(.1f),"Appeared inside, seed "+seed);
                    before[g.Visit]=(g.X,g.Z,g==line.Away ? 1 : g.Weary);
                    foreach (var other in guests)
                    {
                        if (other==g || Apart(g,other)>=closest) continue;
                        closest=Apart(g,other);
                        where=$"{s.Customer} at {s.Elapsed}: {g.Visit} ({g.X:F2},{g.Z:F2}) and {other.Visit} ({other.X:F2},{other.Z:F2}), away {line.Away.Visit}";
                    }
                }
                // Out of sight means through the door.
                foreach (int visit in before.Keys.Where(v=>guests.All(g=>g.Visit!=v)).ToList())
                {
                    var (x,z,_)=before[visit];
                    Assert.That(Math.Abs(x-ShopLine.DoorX)+Math.Abs(z-ShopLine.DoorZ),Is.LessThan(.35f),$"Visit {visit} vanished at {s.Elapsed}");
                    if (s.Gone(visit)) gone++;
                    before.Remove(visit);
                }
                // The worst moment for a sale or a refusal is while somebody is on the way out.
                bool somebody=line.Away.Visit>=0;
                if (s.Customer==BuyerStep.Waiting && dice.Next(somebody ? 12 : 1500-300*rush)==0)
                {
                    if (dice.Next(2)==0) s.LetGo();
                    else s=Swap(ref line,s,Shelve(s,s.Wanted,s.OrderSize(s.Completed)));
                }
                left=s.LeftLine;
                int now=(int)(tick*1000L/30);
                s.Advance(now-ms);
                ms=now;
            }
            Assert.That(closest,Is.GreaterThan(.72f),$"Guests walk through each other, seed {seed}, {where}");
            Assert.That(gone,Is.GreaterThanOrEqualTo(left-1),"Somebody left without walking out, seed "+seed);
            return (left,stepped);
        }
        // Bread put on the shelf by editing the save, with the same people in the shop.
        static BakeryBusiness Swap(ref ShopLine line,BakeryBusiness old,BakeryBusiness now)
        {
            typeof(ShopLine).GetField("shop",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(line,now);
            return now;
        }

        [Test]
        public void LessMotionTakesThemOutAtOnce()
        {
            var s=Open();
            var line=new ShopLine();
            int seen=0;
            while(s.Hours==ShopHours.Open)
            {
                line.Tick(s,Step,true);
                Assert.That(line.Away.Visit,Is.EqualTo(-1));
                for(int i=0;i<2;i++)
                {
                    int visit=line.At(i).Visit;
                    if (visit<0) continue;
                    Assert.That(!s.Gone(visit));
                    seen=Math.Max(seen,visit);
                }
                var guests=new[] { line.Counter,line.At(0),line.At(1) }.Where(g=>g.Visit>=0).ToList();
                foreach (var g in guests) foreach (var other in guests) if (g!=other) Assert.That(Apart(g,other),Is.GreaterThan(.72f),"at "+s.Elapsed);
                s.Advance(33);
            }
            Assert.That(seen,Is.GreaterThan(3));
        }

        // The half step back keeps clear of the furniture and of the way out.
        [Test]
        public void ThereIsRoomToLetSomebodyBy()
        {
            var things=new[] { (4.89f,1.22f,.72f),(4.92f,2.53f,.8f),(4.84f,-1.17f,1f),(ShopLine.TillX,ShopLine.TillZ,1f) };
            foreach (var (x,z,room) in things)
                Assert.That(Math.Sqrt(Math.Pow(ShopLine.AsideX-x,2)+Math.Pow(ShopLine.AsideZ-z,2)),Is.GreaterThan(room),$"{x},{z}");
            float fromX=ShopLine.PlaceX[0], fromZ=ShopLine.PlaceZ[0];
            for(int i=0;i<ShopLine.OutX.Length;i++)
            {
                for(int k=0;k<=20;k++)
                {
                    float x=fromX+(ShopLine.OutX[i]-fromX)*k/20, z=fromZ+(ShopLine.OutZ[i]-fromZ)*k/20;
                    Assert.That(Math.Sqrt(Math.Pow(ShopLine.AsideX-x,2)+Math.Pow(ShopLine.AsideZ-z,2)),Is.GreaterThan(.72f),$"aside {x},{z}");
                    Assert.That(Math.Sqrt(Math.Pow(ShopLine.TillX-x,2)+Math.Pow(ShopLine.TillZ-z,2)),Is.GreaterThan(.72f),$"till {x},{z}");
                }
                fromX=ShopLine.OutX[i];
                fromZ=ShopLine.OutZ[i];
            }
        }

        // Everybody drawn in line carries the weariness of their own clock and the hope of their own order,
        // softened but never more than a moment behind.
        [Test]
        public void WhoeverStandsInLineShowsTheirOwnClock()
        {
            var s=Open();
            var line=new ShopLine();
            var late=new Dictionary<int,int>();
            float most=0;
            int hopeful=0, worn=0;
            while(s.Hours==ShopHours.Open)
            {
                line.Tick(s,Step,false);
                for(int i=0;i<2;i++)
                {
                    var g=line.At(i);
                    if (g.Visit<0) continue;
                    Assert.That(g.Visit,Is.EqualTo(s.InLine(i)));
                    // One second after they came in or the shelf changed.
                    late[g.Visit]=late.TryGetValue(g.Visit,out int n) ? n+1 : 0;
                    if (late[g.Visit]<30) continue;
                    Assert.That(g.Weary,Is.EqualTo(s.Weariness(i)).Within(.01f),$"guest {g.Visit} at {s.Elapsed}");
                    Assert.That(g.Hope,Is.EqualTo(s.SeesOrder(g.Visit) ? 1 : 0),$"guest {g.Visit} at {s.Elapsed}");
                    most=Math.Max(most,g.Weary);
                    if (g.Weary>.5f) worn++;
                    if (g.Hope==1) hopeful++;
                }
                if (line.Counter.Visit>=0 && s.Customer==BuyerStep.Waiting && s.Stood>0)
                    Assert.That(line.Counter.Weary,Is.EqualTo(s.StoodWeary).Within(.01f),"The counter does not wash it off");
                // Bread for everybody up to the second in line, one minute into the day.
                if (s.Elapsed==60060) { s=Serve(s,s.InLine(1)); late.Clear(); }
                if (s.LeftLine>0 && line.Away.Visit>=0) late.Clear();
                s.Advance(33);
            }
            Assert.That(most,Is.GreaterThan(.95f));
            Assert.That(worn>300 && hopeful>20,$"{worn} {hopeful}");
        }

        // What is seen is the clock and nothing else.
        [Test]
        public void TheLookFollowsTheClock()
        {
            float before=0, steps=0, most=0;
            for(int i=0;i<=100;i++)
            {
                float weary=i/100f, moving=0, door=0;
                var rest=ShopCheer.Waiting(weary,0,0,true);
                Assert.That(rest.mood,Is.LessThanOrEqualTo(before+1e-6f),"The ears only sink");
                Assert.That((rest.pace,rest.look),Is.EqualTo((0f,0f)),"Less motion");
                before=rest.mood;
                var last=ShopCheer.Waiting(weary,0,0,false);
                for(float t=0;t<30;t+=Step)
                {
                    var f=ShopCheer.Waiting(weary,0,t,false);
                    Assert.That(Math.Abs(f.nod-last.nod)<1.2f && Math.Abs(f.look-last.look)<.2f && Math.Abs(f.pace-last.pace)<.06f,$"Jerk at {weary} {t}");
                    Assert.That(f.nod is >=0 and <=21 && f.pace is >=0 and <=.23f && f.look is <=0 and >=-1);
                    if (f.pace>0) moving++;
                    if (f.look<-.5f) door++;
                    last=f;
                }
                if (weary<ShopCheer.Tired) Assert.That(moving,Is.Zero,"Steps at "+weary);
                if (weary<ShopCheer.NearlyGone) Assert.That(door,Is.Zero,"Looks at the door at "+weary);
                Assert.That(moving,Is.GreaterThanOrEqualTo(steps-3),"Restless less often at "+weary);
                steps=moving;
                most=Math.Max(most,door);
            }
            Assert.That(before,Is.EqualTo(-.95f).Within(.001f));
            Assert.That(steps,Is.GreaterThan(500));
            Assert.That(most,Is.GreaterThan(200));
            Assert.That(ShopCheer.Waiting(0,0,3,false).mood==0 && ShopCheer.Waiting(0,0,3,false).nod==0,"Fresh");
            Assert.That(ShopCheer.Waiting(0,1,3,true).mood,Is.EqualTo(.55f).Within(.001f),"Bread lifts the ears");
            Assert.That(Enumerable.Range(0,300).Max(t=>ShopCheer.Waiting(.3f,1,t*Step,false).look),Is.GreaterThan(.99f),"A look at the shelf");
        }

        // Bread on the shelf and no patience left: the look at the shelf turns into one at the door.
        [Test]
        public void TheHeadTurnsFromTheShelfToTheDoorWithoutAJump()
        {
            float shelf=0, door=0;
            for(float start=0;start<8;start+=.1f)
            {
                var last=ShopCheer.Waiting(.6f,1,start,false);
                for(int i=1;i<=150;i++)
                {
                    var f=ShopCheer.Waiting(.6f+i*.4f/150,1,start+i*Step,false);
                    Assert.That(Math.Abs(f.look-last.look),Is.LessThan(.2f),$"The head jumps {start} {i}");
                    shelf=Math.Max(shelf,f.look);
                    door=Math.Min(door,f.look);
                    last=f;
                }
            }
            Assert.That(shelf>.99f && door<-.99f,$"{shelf} {door}");
        }
    }
}
