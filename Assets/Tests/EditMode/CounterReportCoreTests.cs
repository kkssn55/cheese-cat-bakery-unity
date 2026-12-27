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
