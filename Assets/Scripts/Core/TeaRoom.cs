using System;

namespace CheeseCat
{
    // One reservation per actual window table and day. Empty records are the
    // natural migration for stores that predate seating.
    [Serializable]
    public struct TableTicket
    {
        public Bread menu;
        public int paid;
        public bool snack, golden;
        public bool Empty => menu==Bread.None && paid==0 && !snack && !golden;
    }

    public sealed partial class BakeryBusiness
    {
        public int Tables => 1+FloorLevel;
        public int TableGuests => (book.window.paid>0 ? 1 : 0)+(book.garden.paid>0 ? 1 : 0)+(book.corner.paid>0 ? 1 : 0);
        public int TableIncome => book.window.paid+book.garden.paid+book.corner.paid;
        public bool HasTablesLeft => TableGuests<Tables;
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
            return (TableRun==i ? TrayGolden : GoldenStock(id)>0) ? GoldenPrice(price) : price;
        }

        public bool CanSetAside(int i) => Hours==ShopHours.Open && HandsFree && (uint)i<Tables &&
            Table(i).paid==0 && Stock(TableMenu(i))>0;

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
            var ticket=new TableTicket { menu=id,snack=TableSnack,golden=TrayGolden };
            // Settle via the single sale ledger. Don't put the piece back in view
            // or reset the waiting customer's clock even for the same bread.
            book.made[(int)id]++;
            book.stock[(int)id]++;
            if (TrayGolden) book.golden[(int)id]++;
            if (TableSnack) book.snacks--;
            ticket.paid=Sell(id,Quote(id,TableSnack ? 1 : 0));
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
                if (t.paid==0)
                {
                    if (t.snack || t.golden) return false;
                    continue;
                }
                int price=Quote(t.menu,t.snack ? 1 : 0);
                if (Hours==ShopHours.Preparing || t.paid!=(t.golden ? GoldenPrice(price) : price)) return false;
            }
            return true;
        }

        bool SalesCoverOrders(Bread id)
        {
            int count=0,golden=0,paid=0;
            for(int i=0;i<Tables;i++)
            {
                var ticket=Table(i);
                if (ticket.menu!=id || ticket.paid<=0) continue;
                count++;
                if (ticket.golden) golden++;
                paid+=ticket.paid;
            }
            for(int i=0;i<Branches;i++)
                if (BranchBread(i)==id) { count+=Dispatches(i); paid+=BranchSales(i); }
            return count<=Sold(id) && paid<=Revenue(id) && golden<=book.soldGolden[(int)id];
        }
    }
}
