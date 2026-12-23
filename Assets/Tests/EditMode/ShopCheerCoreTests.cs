using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopCheerCoreTests
    {
        [TestCase(0,true,GuestMood.Plain)]
        [TestCase(74,true,GuestMood.Plain)]
        [TestCase(75,true,GuestMood.Pleased)]
        [TestCase(89,true,GuestMood.Pleased)]
        [TestCase(90,true,GuestMood.Delighted)]
        [TestCase(100,true,GuestMood.Delighted)]
        [TestCase(100,false,GuestMood.Gone)]
        public void GuestShowsTheScore(int score,bool sold,GuestMood mood) =>
            Assert.That(ShopCheer.Mood(score,sold),Is.EqualTo(mood));

        [Test]
        public void GoldenTraysClimbAndAnOrdinaryOneStepsDown()
        {
            var streak=new GoldenStreak();
            var heard=new List<float>();
            for (int i=0;i<7;i++)
            {
                heard.Add(streak.Next(1));
                streak.Take(true,1);
                Assert.That(streak.Row,Is.EqualTo(i+1));
            }
            for (int i=1;i<6;i++) Assert.That(heard[i],Is.GreaterThan(heard[i-1]));
            Assert.That(heard[6],Is.EqualTo(heard[5]).And.EqualTo(2f));
            streak.Take(false,1);
            Assert.That(streak.Row,Is.Zero);
            Assert.That(streak.Next(1),Is.EqualTo(heard[4]),"One step, not a reset");
            Assert.That(streak.Next(2),Is.EqualTo(heard[0]));
            streak.Take(true,2);
            Assert.That(streak.Row,Is.EqualTo(1));
        }

        // The count has to be right before the first tray of a day as well, also when another
        // shop on the same day of its own book is opened.
        [Test]
        public void ARowEndsWithItsDayAndItsShop()
        {
            var streak=new GoldenStreak();
            streak.Begin(8);
            for (int i=0;i<3;i++) streak.Take(true,8);
            streak.Follow(8);
            Assert.That(streak.Row,Is.EqualTo(3),"The same day goes on");
            streak.Follow(9);
            Assert.That(streak.Row,Is.Zero);
            Assert.That(streak.Next(9),Is.EqualTo(1f));
            streak.Take(true,9);
            Assert.That(streak.Row,Is.EqualTo(1));
            streak.Begin(9);
            Assert.That(streak.Row,Is.Zero,"Another shop");
            Assert.That(streak.Next(9),Is.EqualTo(1f));
        }

        // Serve a whole day and compare the line with the rules at every step.
        [Test]
        public void LineHoldsOnlyVisitorsWhoAreDue()
        {
            Assert.That(BakeryBusiness.TryRestore(new ShopBook { day=3,cash=2000,opening=2000,floor=2,regulars=2 },out var shop));
            Assert.That(ShopCheer.InLine(shop,0),Is.EqualTo(-1),"Closed door");
            var basket=new int[BakeryMenu.Slots];
            basket[(int)Bread.Loaf]=3;
            Assert.That(shop.Buy(basket) && shop.Open());
            bool full=false;
            while (shop.Hours==ShopHours.Open)
            {
                bool counter=shop.Customer!=BuyerStep.None && shop.Customer!=BuyerStep.Leaving;
                var looks=new List<CustomerKind>();
                if (counter) looks.Add(BakeryBusiness.KindAt(shop.Completed));
                if (shop.Customer==BuyerStep.Leaving) looks.Add(BakeryBusiness.KindAt(shop.Completed-1));
                int last=counter ? shop.Completed : shop.Completed-1;
                for (int place=0;place<ShopCheer.Places;place++)
                {
                    int visit=ShopCheer.InLine(shop,place);
                    if (visit<0) continue;
                    Assert.That(visit,Is.GreaterThan(last).And.LessThan(shop.Guests));
                    Assert.That(BakeryBusiness.DoorTime(visit),Is.LessThanOrEqualTo(shop.Elapsed));
                    Assert.That(looks,Has.No.Member(BakeryBusiness.KindAt(visit)),"Two of one guest");
                    looks.Add(BakeryBusiness.KindAt(visit));
                    last=visit;
                    full|=place==ShopCheer.Places-1;
                }
                Assert.That(ShopCheer.InLine(shop,ShopCheer.Places),Is.EqualTo(-1));
                Assert.That(ShopCheer.InLine(shop,-1),Is.EqualTo(-1));
                if (shop.Customer==BuyerStep.Waiting) Assert.That(shop.LetGo());
                shop.Advance(250);
            }
            Assert.That(full,"Never saw a full line");
            for (int place=0;place<ShopCheer.Places;place++) Assert.That(ShopCheer.InLine(shop,place),Is.EqualTo(-1));
        }

        // Whoever starts the game meets two guests before the first tap. Opening the door sends the
        // first of them to the counter and brings the third: nobody in line changes with it.
        [Test]
        public void TheFirstMorningStartsWithGuestsInLine()
        {
            var shop=new BakeryBusiness();
            void Line(int first,int second,string when)
            {
                Assert.That(ShopCheer.InLine(shop,0),Is.EqualTo(first),when);
                Assert.That(ShopCheer.InLine(shop,1),Is.EqualTo(second),when);
                Assert.That(ShopCheer.InLine(shop,ShopCheer.Places),Is.EqualTo(-1),when);
            }
            Assert.That(shop.Hours,Is.EqualTo(ShopHours.Preparing));
            Line(0,1,"A new shop");
            shop.Advance(60000);
            Assert.That(shop.Elapsed,Is.Zero,"The clock waits for the owner");
            var basket=new int[BakeryMenu.Slots];
            basket[(int)Bread.Loaf]=3;
            Assert.That(shop.Buy(basket));
            Line(0,1,"With ingredients");
            Assert.That(BakeryBusiness.TryRestore(shop.Snapshot(),out var again) && ShopCheer.InLine(again,1)==1,"After a restart");
            Assert.That(shop.Open());
            Line(1,2,"The door is open");
            Assert.That(shop.Customer,Is.EqualTo(BuyerStep.Entering));

            // Nobody is served, so guests are left when the first day ends. They go home.
            while (shop.Hours==ShopHours.Open) shop.Advance(250);
            Assert.That(shop.Hours==ShopHours.Closed && shop.Completed<shop.Guests);
            Line(-1,-1,"Closed");
            Assert.That(shop.Tomorrow() && shop.Day==2 && shop.Hours==ShopHours.Preparing);
            Line(-1,-1,"The second morning");
        }

        [Test]
        public void LightMovesSlowlyAndStaysBright()
        {
            float before=1;
            for (int i=0;i<=1500;i++)
            {
                float day=i/1500f;
                float value=.299f*ShopCheer.Daylight(day,0)+.587f*ShopCheer.Daylight(day,1)+.114f*ShopCheer.Daylight(day,2);
                Assert.That(value,Is.GreaterThan(.85f).And.LessThan(1.05f));
                if (i>0) Assert.That(Math.Abs(value-before),Is.LessThan(.004f),"Jump at "+day);
                before=value;
            }
            Assert.That(ShopCheer.Daylight(.5f,0),Is.EqualTo(1));
            Assert.That(ShopCheer.Daylight(-2,2),Is.EqualTo(ShopCheer.Daylight(0,2)));
            Assert.That(ShopCheer.Daylight(9,1),Is.EqualTo(ShopCheer.Daylight(1,1)));
            Assert.That(ShopCheer.Daylight(.95f,0),Is.GreaterThan(ShopCheer.Daylight(.95f,2)),"No warm evening");
            Assert.That(ShopCheer.Daylight(1,3),Is.GreaterThan(1.2f),"Oven does not glow at dusk");
        }

        [Test]
        public void LandingKeepsTheVolume()
        {
            float high=0;
            for (int i=0;i<=100;i++)
            {
                float height=ShopCheer.Landing(i/100f), width=ShopCheer.Spread(height);
                Assert.That(height*width*width,Is.EqualTo(1).Within(.0001f));
                high=Math.Max(high,height);
            }
            Assert.That(ShopCheer.Landing(0),Is.LessThan(.9f));
            Assert.That(high,Is.EqualTo(1.07f).Within(.001f));
            Assert.That(ShopCheer.Landing(1),Is.EqualTo(1));
        }

        static ShopRun Baked(int age)
        {
            var made=new ShopRun(new BakeryBusiness());
            var basket=new int[BakeryMenu.Slots];
            basket[(int)Bread.Loaf]=1;
            Assert.That(made.Store.Buy(basket) && made.Store.Open() && made.PrepareBatch());
            for (int i=0;i<900 && made.Store.Step!=BakeStep.Ready;i++) { made.Store.Advance(20); made.Tick(.02f); }
            made.Cancel();
            Assert.That(made.Store.Step,Is.EqualTo(BakeStep.Ready));
            made.Store.Advance(age-made.Store.Oven(0).age);
            Assert.That(made.Store.Oven(0).age,Is.EqualTo(age));
            return made;
        }

        // Cheese waits at the oven after loading it, so the tray is often in the paws in the very
        // step of the tap. The tap is answered once in either case, and only when it was in time.
        [TestCase(true,true)]
        [TestCase(false,true)]
        [TestCase(true,false)]
        [TestCase(false,false)]
        public void EveryTapInTimeIsAnsweredOnce(bool atTheOven,bool inTime)
        {
            var run=Baked(inTime ? 300 : BakeryBusiness.GoldenMs);
            if (atTheOven)
            {
                run.Cook.Approach(WorkPlace.Oven);
                for (int i=0;i<300 && run.Cook.Active;i++) run.Cook.Advance(.02f);
            }
            else run.Cook.Place(ShopFloor.West,ShopFloor.South,0);
            run.Tick(.033f);
            Assert.That(run.GoldenTap,Is.EqualTo(-1),"Nothing was asked for");
            Assert.That(run.Queue(WorkPlace.Oven,0));
            run.Tick(0);
            Assert.That(run.GoldenTap,Is.EqualTo(-1),"An open page holds the answer back");
            int answers=0;
            for (int i=0;i<200;i++)
            {
                run.Store.Advance(33);
                run.Tick(.033f);
                if (run.GoldenTap<0) continue;
                answers++;
                Assert.That(i,Is.Zero,"Late answer");
                Assert.That(run.GoldenTap,Is.Zero);
            }
            Assert.That(run.Store.Step,Is.EqualTo(BakeStep.OnTray));
            Assert.That(run.Store.TrayGolden,Is.EqualTo(inTime));
            Assert.That(answers,Is.EqualTo(inTime ? 1 : 0));
        }

        [Test]
        public void GivingTheTrayBackAnswersNothing()
        {
            var run=Baked(300);
            Assert.That(run.Queue(WorkPlace.Oven,0));
            run.Walk(-.5f,1);
            for (int i=0;i<20;i++) { run.Store.Advance(33); run.Tick(.033f); Assert.That(run.GoldenTap,Is.EqualTo(-1)); }
        }

        [Test]
        public void ClaimedTrayFollowsTheQueue()
        {
            var run=Baked(400);
            Assert.That(run.Claimed,Is.EqualTo(-1));
            Assert.That(run.Queue(WorkPlace.Oven,0));
            Assert.That(run.Claimed,Is.Zero);
            Assert.That(run.ClaimedGolden);
            run.Walk(-.5f,1);
            Assert.That(run.Claimed,Is.EqualTo(-1),"A detour gives the tray back");
            Assert.That(run.ClaimedGolden,Is.False);

            var late=Baked(BakeryBusiness.GoldenMs);
            Assert.That(late.Queue(WorkPlace.Oven,0));
            Assert.That(late.Claimed,Is.Zero);
            Assert.That(late.ClaimedGolden,Is.False);

            // The tap counts, however long the walk takes.
            var far=Baked(BakeryBusiness.GoldenMs-50);
            far.Cook.Place(ShopFloor.West,ShopFloor.South,0);
            Assert.That(far.Queue(WorkPlace.Oven,0));
            bool promised=far.ClaimedGolden;
            for (int i=0;i<200 && far.Claimed>=0;i++) { far.Store.Advance(33); far.Tick(.033f); }
            Assert.That(far.Store.Step,Is.EqualTo(BakeStep.OnTray));
            Assert.That(far.Store.TrayGolden,Is.EqualTo(promised).And.True);
        }
    }
}
