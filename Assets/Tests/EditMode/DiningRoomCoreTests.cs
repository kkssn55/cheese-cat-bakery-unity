using NUnit.Framework;
using static CheeseCat.Tests.IngredientStockCoreTests;

namespace CheeseCat.Tests
{
    public class DiningRoomCoreTests
    {
        static BakeryBusiness Counter(int qty=4)
        {
            var b=new ShopBook {floor=1,openingPantry=25*qty,materials=25*qty};
            b.stock[(int)Bread.Loaf]=b.made[(int)Bread.Loaf]=qty;
            return Resume(b);
        }

        [Test]
        public void PurchasePlacementRelocationAndStorageAreDifferent()
        {
            var s=Counter();
            Assert.That(s.BuyFurniture(Furniture.Bench) && s.Cash==320 && s.Seats==2 && s.SeatLimit==2);
            Assert.That(!s.BuyFurniture(Furniture.Bench) && !s.BuyFurniture((Furniture)9));
            Assert.That(!s.PlaceFurniture(2,Furniture.Bench) && !s.PlaceFurniture(0,Furniture.Flowers));
            Assert.That(s.PlaceFurniture(0,Furniture.Bench) && s.Seats==3 && s.SeatLimit==5);
            Assert.That(s.PlaceFurniture(1,Furniture.Bench) && s.At(0)==Furniture.Plain);
            s=Resume(s.Snapshot());
            Assert.That(s.Location(Furniture.Bench)==1 && s.PlaceFurniture(1,Furniture.Plain));
            Assert.That(s.Seats==2 && s.HasFurniture(Furniture.Bench) && s.PlaceFurniture(0,Furniture.Bench));
            Assert.That(s.Open() && !s.PlaceFurniture(1,Furniture.Bench) && !s.BuyFurniture(Furniture.Flowers));
            var bad=s.Snapshot();
            bad.ledger.places[1]=Furniture.Bench;
            Assert.That(!BakeryBusiness.TryRestore(bad,out _));
        }

        static void Serve(BakeryBusiness s)
        {
            var run=new ShopRun(s);
            Assert.That(run.DeliverTo(0,false));
            for(int i=0;i<600 && s.TableRun>=0;i++) run.Tick(1f/30);
            Assert.That(s.TableRun==-1 && s.Table(0).paid>0);
        }

        [TestCase(Furniture.Plain,0,1,35,1,0,0)]
        [TestCase(Furniture.Flowers,160,1,32,2,12,12)]
        [TestCase(Furniture.Bench,180,2,18,2,5,0)]
        [TestCase(Furniture.Lamp,240,1,10,4,3,5)]
        public void PlacementsChangeStayTurnoverRatingsTipsAndMeasuredSales(Furniture item,int cost,int seats,int seconds,int turns,int mood,int tip)
        {
            var s=Counter();
            if (item!=Furniture.Plain) Assert.That(s.BuyFurniture(item) && s.PlaceFurniture(0,item));
            Assert.That(s.Cash==500-cost && s.Promote(Bread.Cheese) && s.PlanTable(0,Bread.Loaf) && s.Open());
            int count=seats*turns;
            Assert.That(s.Seating(0).seats==seats && s.TableQuote(0,false)==55+tip);
            for(int n=1;n<=count;n++)
            {
                Serve(s);
                int wait=n%seats==0 ? seconds*1000 : 1000;
                Assert.That(s.StayLeft(0)==wait && !s.CanSetAside(0));
                Assert.That(s.TableIncome==n*(55+tip) && s.Satisfaction==82+mood);
                s.Advance(wait-1);
                s=Resume(s.Snapshot());
                Assert.That(!s.CanSetAside(0));
                s.Advance(1);
                Assert.That(s.CanSetAside(0)==(n<count));
            }
            Assert.That(!s.DinerHere(0) && s.TableGuests==count && s.Sales==count*(55+tip));
            s.Advance(150000);
            Assert.That(s.Profit==s.Sales-100 && s.Cash==500-cost+s.Sales);
            Assert.That(Resume(s.Snapshot()).ServiceTips==tip*count);
            Assert.That(s.Tomorrow() && s.At(0)==item && s.TableIncome==0 && s.ServiceTips==0);
        }

        [Test]
        public void AnOldPaidReservationIsStillPaidOnce()
        {
            var s=Counter(1);
            Assert.That(s.Open());
            Serve(s);
            var old=s.Snapshot();
            old.version=3;
            old.ledger=null;
            old.window=new TableTicket {menu=Bread.Loaf,paid=55};
            var migrated=Resume(old);
            Assert.That(migrated.TableIncome==55 && migrated.TableGuests==1 && !migrated.CanSetAside(0));
            Assert.That(!new ShopRun(migrated).DeliverTo(0,false));
        }
    }
}
