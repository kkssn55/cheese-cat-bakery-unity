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
