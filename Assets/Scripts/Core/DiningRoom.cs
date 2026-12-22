using System;

namespace CheeseCat
{
    public enum Furniture { Plain, Bench, Flowers, Lamp }

    public readonly struct DiningStats
    {
        public readonly int cost, seats, staySeconds, turns, happiness, tip;
        public int Capacity => seats*turns;
        internal DiningStats(int cost,int seats,int seconds,int turns,int happiness,int tip)
        {
            this.cost=cost;
            this.seats=seats;
            staySeconds=seconds;
            this.turns=turns;
            this.happiness=happiness;
            this.tip=tip;
        }
    }

    public sealed partial class BakeryBusiness
    {
        // A bench brings two people per booking. Each gets an actual plate.
        // Only when the party is served does the stay until the next booking begin.
        public static DiningStats Stats(Furniture item)
        {
            switch(item)
            {
                case Furniture.Bench: return new DiningStats(180,2,18,2,5,0);
                case Furniture.Flowers: return new DiningStats(160,1,32,2,12,12);
                case Furniture.Lamp: return new DiningStats(240,1,10,4,3,5);
                default: return new DiningStats(0,1,35,1,0,0);
            }
        }

        public Furniture At(int i) => (uint)i<Tables ? Ledger.places[i] : Furniture.Plain;
        public DiningStats Seating(int i) => Stats(At(i));
        public int Seats => Tables+((Ledger.owned&1)!=0 && Location(Furniture.Bench)>=0 ? 1 : 0);
        public int SeatLimit
        {
            get
            {
                int visits=0;
                for(int i=0;i<Tables;i++) visits+=Seating(i).Capacity;
                return visits;
            }
        }
        public bool HasFurniture(Furniture item) => item==Furniture.Plain ||
            item>=Furniture.Bench && item<=Furniture.Lamp && (Ledger.owned & (1<<((int)item-1)))!=0;
        public int Location(Furniture item)
        {
            for(int i=0;i<Tables;i++) if (At(i)==item && item!=Furniture.Plain) return i;
            return -1;
        }

        public bool BuyFurniture(Furniture item)
        {
            int price=Stats(item).cost;
            if (Hours!=ShopHours.Preparing || price==0 || Cash<price || HasFurniture(item)) return false;
            book.cash-=price;
            book.purchases+=price;
            Ledger.owned|=1<<((int)item-1);
            return true;
        }

        // Move a single owned piece. The replaced piece stays in storage.
        public bool PlaceFurniture(int i,Furniture item)
        {
            if (Hours!=ShopHours.Preparing || (uint)i>=Tables || !HasFurniture(item) || item==At(i)) return false;
            int other=Location(item);
            if (other>=0) Ledger.places[other]=Furniture.Plain;
            Ledger.places[i]=item;
            return true;
        }

        // From the second week a matching room is worth more than its pieces.
        // Furniture only moves before opening, so none of this changes in service.
        public int FurnitureSet
        {
            get
            {
                int placed=0;
                for(int i=0;i<Tables;i++) if (At(i)!=Furniture.Plain) placed++;
                return placed;
            }
        }
        public static int SetTipFor(int pieces) => pieces>=3 ? 10 : pieces==2 ? 4 : 0;
        public int SetTip => Seasoned ? SetTipFor(FurnitureSet) : 0;
        public int PlateTip(int i) => Seating(i).tip+SetTip;
        // Extra patience for everybody at the counter, in milliseconds.
        public int Comfort => !Seasoned ? 0 : (Location(Furniture.Bench)>=0 ? 4000 : 0)+(FurnitureSet>=3 ? 2000 : 0);
        // Percent taken off the time to choose and to pay.
        public int CheckoutBoost => !Seasoned ? 0 : (Location(Furniture.Lamp)>=0 ? 40 : 0)+(FurnitureSet>=3 ? 20 : 0);
        public int VisitMs => Arrival+Inspect*(100-CheckoutBoost)/100;

        public int TableTips(int i) => Table(i).served*PlateTip(i);
        public int ServiceTips => TableTips(0)+TableTips(1)+TableTips(2);
        public bool FullDay(int i) => Table(i).served>=Seating(i).Capacity;
        public bool DinerHere(int i) => Hours==ShopHours.Open && i<Tables && (!FullDay(i) || Table(i).readyAt>Elapsed);
        public int StayLeft(int i) => Math.Max(0,Table(i).readyAt-Elapsed);

        bool TurnTables()
        {
            bool changed=false;
            for (int i=0;i<Tables;i++)
            {
                var ticket=Table(i);
                if (ticket.paid==0 || FullDay(i) || ticket.readyAt>Elapsed) continue;
                ticket.paid=ticket.readyAt=0;
                ticket.snack=ticket.golden=false;
                WriteTable(i,ticket);
                changed=true;
            }
            return changed;
        }

        bool ValidFurniture()
        {
            if ((uint)Ledger.owned>7) return false;
            for(int i=0;i<3;i++)
            {
                var item=Ledger.places[i];
                if (item!=Furniture.Plain && (!HasFurniture(item) || i>=Tables || Location(item)!=i)) return false;
            }
            return true;
        }
    }
}
