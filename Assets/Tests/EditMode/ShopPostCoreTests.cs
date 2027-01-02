using NUnit.Framework;

namespace CheeseCat.Tests
{
    public sealed class ShopPostCoreTests
    {
        static BakeryBusiness Counter(int ready=0,int opening=40)
        {
            var s=new BakeryBusiness();
            s.StartService();
            var b=s.Snapshot();
            b.opening=opening;
            b.cash=opening-(b.materials=5*ready);
            b.stock[1]=b.made[1]=ready;
            b.dining.post.elapsed=BakeryBusiness.PostInterval-100;
            Assert.That(BakeryBusiness.TryRestore(b,out s));
            return s;
        }

        static BakeryBusiness Reload(BakeryBusiness s)
        {
            Assert.That(BakeryBusiness.TryRestore(s.Snapshot(),out var copy));
            Assert.That(copy.Letter,Is.EqualTo(s.Letter));
            Assert.That(copy.Report,Is.EqualTo(s.Report));
            return copy;
        }

        [Test]
        public void OldEnvelopeCannotAnswerTheNinetyFirstInvitation()
        {
            var b=Counter().Snapshot();
            b.dining.post.issue=89;
            var s=new BakeryBusiness();
            Assert.That(BakeryBusiness.TryRestore(b,out s));
            s.Advance(100);
            Assert.That(s.Answer(89,false));
            s.Advance(BakeryBusiness.PostInterval);
            s=Reload(s);
            Assert.That(s.HasLetter && s.Letter.issue==90 && !s.Answer(0,true) && s.Answer(90,true));
        }

        [Test]
        public void AChoiceWaitsUntilAnsweredAndDoesNotPayForOpeningALetter()
        {
            var s=Counter();
            s.Advance(99);
            Assert.That(!s.HasLetter && s.PostSeconds==1 && !s.Answer(0,true));
            s=Reload(s);
            s.Advance(1);
            Assert.That(s.HasLetter && s.PostSeconds==0);
            Assert.That(s.ReadLetter(false).Bread==Bread.Cheese && s.ReadLetter(true).Bread==Bread.Croissant);
            Assert.That(s.ReadLetter(true).InLine+s.ReadLetter(false).InLine==4);
            s.Advance(2*BakeryBusiness.PostInterval);
            Assert.That(s.HasLetter && s.Letter.issue==0 && s.Letter.left==0);
            Assert.That(!s.Answer(3,true) && s.Answer(0,false) && !s.Answer(0,true));
            s=Reload(s);
            Assert.That(s.Letter.left==4 && s.PostSeconds==90 && s.Cash==40);
            s.Advance(BakeryBusiness.PostInterval);
            Assert.That(!s.Answer(0,true) && s.Answer(1,true));
            Assert.That(s.Letter.left==4 && s.Cash==40);
        }

        [Test]
        public void LetterSeparatesPriceFromAvailableBreadWithoutChargingOrPromisingARefill()
        {
            var s=Counter(1);
            Assert.That(s.ReadLetter(false),Is.EqualTo(default(Invitation)));
            s.Advance(100);
            var first=s.ReadLetter(false);
            var other=s.ReadLetter(true);
            Assert.That((first.Bread,first.InLine,first.Buyers,first.OnShelf,first.Preparing),
                Is.EqualTo((Bread.Cheese,2,2,1,0)));
            Assert.That((other.Bread,other.InLine,other.Buyers,other.OnShelf,other.Preparing),
                Is.EqualTo((Bread.Croissant,2,1,0,0)));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) && s.SetPortions(2));
            Assert.That(s.ReadLetter(false),Is.EqualTo(first));
            Assert.That(s.Knead() && s.SetTag(Bread.Cheese,130));
            var plan=s.ReadLetter(false);
            Assert.That((plan.InLine,plan.Buyers,plan.OnShelf,plan.Preparing),Is.EqualTo((2,0,1,2)));
            Assert.That(s.ReadLetter(true),Is.EqualTo(other));
            Assert.That(Reload(s).ReadLetter(false),Is.EqualTo(plan));
            Assert.That(s.Sales==0 && s.Cash==25 && s.Materials==15 && s.Letter.issue==0 && s.HasLetter);
            Assert.That(s.SetTag(Bread.Cheese,100) && s.ReadLetter(false).Buyers==2);
        }

        [TestCase(120,4)]
        [TestCase(130,1)]
        public void FourTicketPreviewUsesTheClerksActualBargainingLimit(int tag,int expected)
        {
            var b=Counter(1).Snapshot();
            b.staff=b.floor=1;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.Cashier==0 && s.PostMenu(1<<(int)Bread.Cheese) && s.SetTag(Bread.Cheese,tag));
            s.Advance(100);
            foreach (bool other in new[]{false,true})
            {
                var a=s.ReadLetter(other);
                Assert.That((a.InLine,a.Buyers,a.OnShelf,a.Preparing),Is.EqualTo((4,expected,1,0)));
                Assert.That(a.Tip,Is.EqualTo(other ? 1 : 2));
            }
            Assert.That(s.Sales==0 && s.ClerkSales==0 && s.HasLetter);
        }

        [Test]
        public void AnyOrderOfferIncludesTheOldTicketOnceAndIgnoresUnrelatedStock()
        {
            var s=Counter(2);
            s.Advance(BakeryBusiness.Arrival);
            Assert.That(s.Wanted==Bread.Cheese && s.PostMenu(1<<(int)Bread.Croissant));
            Assert.That(s.Add(Ingredient.Flour) && s.Add(Ingredient.Flour) && s.Add(Ingredient.Milk) &&
                s.SetPortions(2) && s.Knead());
            var sign=s.ReadLetter(false);
            var all=s.ReadLetter(true);
            Assert.That((sign.Bread,sign.InLine,sign.OnShelf,sign.Preparing),
                Is.EqualTo((Bread.Croissant,3,0,2)));
            Assert.That((all.Bread,all.InLine,all.Buyers,all.OnShelf,all.Preparing),
                Is.EqualTo((Bread.None,4,3,2,2)));
            s.Advance(BakeryBusiness.Inspect);
            Assert.That(s.Served==1 && s.Stock(Bread.Cheese)==1 && s.HasLetter);
            Assert.That(s.ReadLetter(true).OnShelf==0 && Reload(s).ReadLetter(true).Preparing==2);
        }

        [Test]
        public void TomorrowDropsTodaysSignAndOpensTheNewSeatsBeforeTheLetterIsAnswered()
        {
            var s=Counter(5,100);
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.Recommend(Bread.Cheese));
            for (int i=0;i<5;i++)
            {
                s.Advance(BakeryBusiness.Visit);
                if (i<4) s.Advance(BakeryBusiness.Exit);
            }
            Assert.That(s.PreviewTomorrow && s.HasLetter && s.Improve(FitOut.Tables));
            var plan=s.ReadLetter(false);
            Assert.That((plan.InLine,plan.Buyers),Is.EqualTo((4,3)));
            Assert.That(s.Day==1 && s.TableGuests==0 && s.Special==Bread.Cheese);
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Day==2 && s.TableGuests==2 && s.Special==Bread.None);
            Assert.That(Reload(s).ReadLetter(false),Is.EqualTo(plan));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void YesterdayDoesNotSetTodaysPremiumBudget(bool seats)
        {
            var b=Counter(0,100).Snapshot();
            b.day=3;
            Assert.That(BakeryBusiness.TryRestore(b,out var s));
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.SetTag(Bread.Cheese,130));
            if (seats) Assert.That(s.Improve(FitOut.Tables));
            for (int i=0;i<5000 && !s.PreviewTomorrow;i++) s.Advance(50);
            Assert.That(s.HasLetter && s.PreviewTomorrow && s.Day==3);
            var tomorrow=s.ReadLetter(false);
            Assert.That(tomorrow.Buyers,Is.EqualTo(seats ? 1 : 0));
            s.Advance(-s.VisitTime);
            Assert.That(s.Day==4 && s.ReadLetter(false).Equals(tomorrow));
        }

        [Test]
        public void PayOnlyTheFirstFourMatchedSalesAndKeepEachReceiptBalanced()
        {
            var s=Counter(5);
            s.Advance(100);
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese) && s.Recommend(Bread.Cheese) && s.Answer(0,false));
            for (int i=1;i<=5;i++)
            {
                s.Advance(BakeryBusiness.Visit-(i==1 ? 100 : 0));
                int extra=2*System.Math.Min(i,4);
                Assert.That((4-s.Letter.left,s.Sales,s.Report.neighbour,s.Report.tips),
                    Is.EqualTo((System.Math.Min(i,4),11*i+extra,extra,i)));
                s=Reload(s);
                if (i<5) s.Advance(BakeryBusiness.Exit);
            }
            Assert.That(s.Letter.left==0 && s.Letter.bread==Bread.None && s.Letter.tip==0);
            s.Advance(BakeryBusiness.Exit);
            Assert.That(s.Yesterday.neighbour==8 && s.Report.neighbour==0);
        }

        [Test]
        public void TheCounterNeverExceedsTheWalletCeilingEvenWithTwoKindsOfTips()
        {
            var s=Counter(2,999999999);
            s.Advance(100);
            Assert.That(s.Recommend(Bread.Cheese) && s.Answer(0,false));
            s.Advance(BakeryBusiness.Visit-100);
            Assert.That(s.Letter.left==3 && s.Report.neighbour==0 && s.Report.tips==0);
            Assert.That(Reload(s).Cash,Is.EqualTo(999999999));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AnAbsenceDoesNotFillOrConsumeLetters(bool accepted)
        {
            var s=Counter();
            if (accepted)
            {
                s.Advance(100);
                Assert.That(s.Answer(0,true));
            }
            var run=new ShopRun(s);
            run.Automate(true);
            var before=s.Letter;
            run.Checkpoint(1700000000);
            Assert.That(run.ResumeShop(1700000000+BakeryBusiness.OfflineCap));
            Assert.That(s.ReturnSlip.sold>0 && s.Letter.Equals(before));
            Assert.That(Reload(s).Letter,Is.EqualTo(before));
        }

        [Test]
        public void DifferentBreadUsesOneChanceButCannotEarnTheBonus()
        {
            var s=Counter(1);
            s.Advance(100);
            Assert.That(s.Answer(0,true));
            s.Advance(BakeryBusiness.Visit-100);
            Assert.That(s.Report.neighbour==0 && s.Sales==10 && Reload(s).Letter.left==3);
        }

        [Test]
        public void OneItemMenusKeepAnAlternativeWithoutAdvertisingLockedRecipes()
        {
            var s=Counter(1);
            s.Advance(100);
            Assert.That(s.PostMenu(1<<(int)Bread.Cheese));
            Assert.That(s.ReadLetter(true).Bread==Bread.None && s.ReadLetter(true).Tip==1);
            Assert.That(s.Answer(0,true));
            s.Advance(BakeryBusiness.Visit-100);
            Assert.That(s.Report.neighbour==1 && s.Sales==11);
            var b=Reload(s).Snapshot();
            b.dining.post.tip=4;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.dining.post.tip=2;
            b.dining.post.bread=Bread.Cake;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
            b.dining.post.bread=Bread.Cheese;
            b.dining.post.elapsed=BakeryBusiness.PostInterval+1;
            Assert.That(!BakeryBusiness.TryRestore(b,out _));
        }
    }
}
