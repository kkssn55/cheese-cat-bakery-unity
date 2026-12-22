using System;

namespace CheeseCat
{
    // One reservation per actual window table and day. Empty records are the
    // natural migration for stores that predate seating.
    [Serializable]
    public struct TableTicket
    {
        public Bread menu;
        public int paid, total, served, readyAt, flags;
        public bool snack, golden;
        public bool Empty => menu==Bread.None && paid==0 && total==0 && served==0 && readyAt==0 && flags==0 && !snack && !golden;
    }

    public sealed partial class BakeryBusiness
    {
        public int Tables => 1+FloorLevel;
        public int TableGuests => book.window.served+book.garden.served+book.corner.served;
        public int TableIncome => book.window.total+book.garden.total+book.corner.total;
        public bool HasTablesLeft => TableGuests<SeatLimit;
        public int TableRun => book.tableTrip-1;
        public bool PickingUp => book.tableTrip!=0 && !book.collected;
        public bool TableSnack => book.addSnack;
        public TableTicket Table(int i) => i==0 ? book.window : i==1 ? book.garden : i==2 ? book.corner : default;

        void WriteTable(int i,TableTicket ticket)
        {
            if (i==0) book.window=ticket;
            else if (i==1) book.garden=ticket;
            else book.corner=ticket;
        }

        public Bread TableMenu(int i)
        {
            if ((uint)i>=Tables) return Bread.None;
            var pinned=Table(i).menu;
            return pinned!=Bread.None ? pinned : i==0 ? Featured.Id : i==1 ? Trend : WeatherBread;
        }

        public bool PlanTable(int i,Bread id)
        {
            if (Hours!=ShopHours.Preparing || (uint)i>=Tables || !Known(id)) return false;
            WriteTable(i,new TableTicket { menu=id });
            return true;
        }

        // The regular counter has first claim unless the owner sets aside a
        // specific piece. A treat from an earlier day earns the existing upper
        // price tier. Fresh bread uses exactly the same rounding as at the till.
        public int TableQuote(int i,bool snack)
        {
            var id=TableMenu(i);
            if (id==Bread.None) return 0;
            int price=Quote(id,snack ? 1 : 0);
            return ((TableRun==i ? TrayGolden : GoldenStock(id)>0) ? GoldenPrice(price) : price)+PlateTip(i);
        }

        public bool CanSetAside(int i) => Hours==ShopHours.Open && HandsFree && (uint)i<Tables &&
            Table(i).paid==0 && !FullDay(i) && Stock(TableMenu(i))>0;

        // Keep the reserved loaf in the paid work-in-progress column until it is
        // served. Customers and branch dispatches must never sell that piece twice.
        internal bool SetAside(int i,bool snack)
        {
            if (!CanSetAside(i) || snack && Snacks==0) return false;
            var id=TableMenu(i);
            book.step=BakeStep.OnTray;
            book.batch=id;
            book.count=1;
            book.trayGolden=GoldenStock(id)>0;
            book.made[(int)id]--;
            book.stock[(int)id]--;
            if (TrayGolden) book.golden[(int)id]--;
            book.tableTrip=i+1;
            book.addSnack=snack;
            return true;
        }

        internal bool PickUpPlate()
        {
            if (Hours!=ShopHours.Open || !PickingUp) return false;
            book.collected=true;
            return true;
        }

        internal bool ServePlate(int i)
        {
            if (Hours!=ShopHours.Open || i<0 || TableRun!=i || !book.collected || Table(i).paid!=0) return false;
            var id=book.batch;
            var ticket=Table(i);
            ticket.menu=id;
            ticket.snack=TableSnack;
            ticket.golden=TrayGolden;
            // Settle via the single sale ledger. Don't put the piece back in view
            // or reset the waiting customer's clock even for the same bread.
            book.made[(int)id]++;
            book.stock[(int)id]++;
            if (TrayGolden) book.golden[(int)id]++;
            if (TableSnack) book.snacks--;
            var dining=Seating(i);
            int tip=PlateTip(i);
            ticket.paid=Sell(id,Quote(id,TableSnack ? 1 : 0))+tip;
            book.cash+=tip;
            book.sales+=tip;
            ticket.total+=ticket.paid;
            // Each historical plate needs only the golden/snack bits.
            ticket.flags=(ticket.flags<<2)+(ticket.golden ? 1 : 0)+(ticket.snack ? 2 : 0);
            ticket.served++;
            ticket.readyAt=Elapsed+(ticket.served%dining.seats==0 ? dining.staySeconds*1000 : 1000);
            Rate(82+dining.happiness+(ticket.golden ? 6 : 0)+(ticket.snack ? 8 : 0));
            WriteTable(i,ticket);
            ClearHands();
            return true;
        }

        bool ValidTables()
        {
            if ((uint)book.tableTrip>Tables || TableRun<0 && (book.collected || TableSnack)) return false;
            if (TableRun>=0 && (Hours!=ShopHours.Open || book.step!=BakeStep.OnTray || book.count!=1 ||
                Table(TableRun).paid!=0 || book.batch!=TableMenu(TableRun) || TableSnack && Snacks<=0)) return false;
            for(int i=0;i<3;i++)
            {
                var t=Table(i);
                if (t.Empty) continue;
                if (i>=Tables || !Known(t.menu)) return false;
                var dining=Seating(i);
                if ((uint)t.served>dining.Capacity || t.flags<0 || t.flags>>(2*t.served)!=0 ||
                    (uint)t.readyAt>Elapsed+dining.staySeconds*1000 || t.served>0 && Hours==ShopHours.Preparing) return false;
                int total=0;
                for(int n=0;n<t.served;n++)
                {
                    int flags=t.flags>>(2*n);
                    int price=Quote(t.menu,(flags&2)!=0 ? 1 : 0);
                    int receipt=((flags&1)!=0 ? GoldenPrice(price) : price)+PlateTip(i);
                    if (n==0 && t.paid>0 && (t.paid!=receipt || t.snack!=((flags&2)!=0) ||
                        t.golden!=((flags&1)!=0))) return false;
                    total+=receipt;
                }
                if (t.total!=total || t.paid<0 || t.paid>0 && t.served==0 ||
                    t.paid==0 && (t.snack || t.golden || t.readyAt!=0 || FullDay(i))) return false;
            }
            return true;
        }

        bool SalesCoverOrders(Bread id)
        {
            int count=AwaySoldOf(id),golden=0,paid=Ledger.awayMoney[(int)id];
            for(int i=0;i<Tables;i++)
            {
                var ticket=Table(i);
                if (ticket.menu!=id || ticket.served==0) continue;
                count+=ticket.served;
                for(int n=0;n<ticket.served;n++) golden+=(ticket.flags>>(2*n))&1;
                paid+=ticket.total-TableTips(i);
            }
            if (PartyState==PartyOrder.Served && id==PartyBread) count+=PartySize;
            for(int i=0;i<Branches;i++)
                if (BranchBread(i)==id) { count+=Dispatches(i); paid+=BranchSales(i); }
            return count<=Sold(id) && paid<=Revenue(id) && golden<=book.soldGolden[(int)id];
        }
    }
}
