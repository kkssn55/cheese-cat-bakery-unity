using System;

namespace CheeseCat
{
    public enum Duty { Automatic, Register, Serving, Baking, Pantry, Rest }

    [Serializable]
    public struct Timecard
    {
        public Duty duty;
        // 4,000 fatigue units = one point. Keeping the remainder makes a
        // 1,000 ms update identical to a thousand one-millisecond updates.
        public int fatigue, worked, breaks, tasks;
    }

    public sealed partial class BakeryBusiness
    {
        public const int WageInterval=5000, OvernightRest=20, WorkPerPoint=4000;
        const int MaxTired=WorkPerPoint*100;
        const int ColdPackTime=20000;
        public Timecard Worker(int i) => (uint)i<Staff ? Ledger.team[i] : default;
        public Duty Role(int i)
        {
            if ((uint)i>=Staff) return Duty.Automatic;
            var assignment=Ledger.team[i].duty;
            return assignment!=Duty.Automatic ? assignment : i==0 ? Duty.Register : Duty.Serving;
        }
        public int Employee(Duty role)
        {
            for(int i=0;i<Staff;i++) if (Role(i)==role) return i;
            return -1;
        }
        public int Fatigue(int i) => Worker(i).fatigue/WorkPerPoint;
        public int Efficiency(int i) => (uint)i>=Staff ? 0 : Fatigue(i)>=80 ? 60 : Fatigue(i)>=50 ? 80 : 100;
        public int WageBill => Worker(0).worked/WageInterval+Worker(1).worked/WageInterval;
        int WagesByClosing
        {
            get
            {
                int bill=0;
                for(int i=0;i<Staff;i++) bill+=(Worker(i).worked+(Role(i)==Duty.Rest ? 0 : TimeLeft))/WageInterval;
                return bill;
            }
        }
        public int Wages => Hours==ShopHours.Closed ? Ledger.wages : Math.Min(Cash+FarmCredit,WageBill);
        public int StockProtection => Ledger.coldTime/(100*ColdPackTime);
        public int Runner => Employee(Duty.Serving);
        public int Baker => Employee(Duty.Baking);
        public int Cashier => Employee(Duty.Register);
        public int MixingTime => KneadTime-5*Efficiency(Baker);
        public int CarryTime => CarryMs+20*(100-Efficiency(Runner));
        public int TillDelay => (100-Efficiency(Cashier))*(100-CheckoutBoost)/5;

        public bool AtWorkWithTray(int i) => i==Runner && (!Delivery.Empty || HelperReturn>0);

        // Swap duties atomically so that one till cannot pay twice. A tray
        // and its return journey always belong to the same employee.
        public bool Assign(int i,Duty duty)
        {
            if ((uint)i>=Staff || duty<Duty.Register || duty>Duty.Rest ||
                Hours==ShopHours.Closed || Role(i)==duty || AtWorkWithTray(i)) return false;
            int other=duty==Duty.Rest ? -1 : Employee(duty);
            if (other>=0)
            {
                if (AtWorkWithTray(other)) return false;
                Ledger.team[other].duty=Role(i);
            }
            Ledger.team[i].duty=duty;
            return true;
        }

        void Hire()
        {
            int i=Staff;
            book.staff++;
            Ledger.team[i].duty=i==0 || Role(0)==Duty.Serving ? Duty.Register : Duty.Serving;
        }

        void Effort(int i,int cost)
        {
            if ((uint)i>=Staff) return;
            ref var w=ref Ledger.team[i];
            w.tasks++;
            w.fatigue=Math.Min(MaxTired,w.fatigue+cost*WorkPerPoint);
        }

        void WorkFor(int dt)
        {
            for(int i=0;i<Staff;i++)
            {
                ref var w=ref Ledger.team[i];
                var role=Role(i);
                if (role==Duty.Rest)
                {
                    w.breaks+=dt;
                    w.fatigue=Math.Max(0,w.fatigue-8*dt);
                    continue;
                }
                w.worked+=dt;
                if (role==Duty.Pantry)
                {
                    // Integrate across both fatigue thresholds inside a long frame.
                    int low=Math.Min(dt,Math.Max(0,50*WorkPerPoint-w.fatigue));
                    int mid=Math.Min(dt-low,Math.Max(0,80*WorkPerPoint-w.fatigue-low));
                    Ledger.coldTime+=100*low+80*mid+60*(dt-low-mid);
                }
                w.fatigue=Math.Min(MaxTired,w.fatigue+dt);
            }
        }

        int RecoverTeam(int points)
        {
            int recovered=0;
            for(int i=0;i<Staff;i++)
            {
                int before=Fatigue(i);
                ref var w=ref Ledger.team[i];
                w.fatigue=Math.Max(0,w.fatigue-points*WorkPerPoint);
                recovered+=before-Fatigue(i);
            }
            return recovered;
        }

        void PayStaff()
        {
            // A loss cannot turn into debt or silently remove grants. The
            // local co-op covers any shortfall on an otherwise empty till.
            Ledger.wages=Math.Min(Cash,WageBill);
            book.cash-=Ledger.wages;
        }

        void NewShift()
        {
            Ledger.wages=Ledger.coldTime=0;
            RecoverTeam(OvernightRest);
            for(int i=0;i<Staff;i++)
            {
                ref var w=ref Ledger.team[i];
                w.worked=w.breaks=w.tasks=0;
            }
        }

        bool ValidTeam()
        {
            if ((uint)Ledger.wages>WageBill || Hours!=ShopHours.Closed && Ledger.wages!=0 ||
                (uint)Ledger.coldTime>100*Elapsed || Preserved>StockProtection ||
                Staff==2 && Role(0)==Role(1) && Role(0)!=Duty.Rest) return false;
            for(int i=0;i<2;i++)
            {
                var w=Ledger.team[i];
                if ((uint)w.duty>(int)Duty.Rest || (uint)w.fatigue>MaxTired ||
                    (uint)w.worked>Elapsed || (uint)w.breaks>Elapsed-w.worked ||
                    (uint)w.tasks>500 || i>=Staff && (w.duty!=Duty.Automatic ||
                    w.fatigue!=0 || w.worked+w.breaks+w.tasks!=0)) return false;
            }
            return true;
        }
    }
}
