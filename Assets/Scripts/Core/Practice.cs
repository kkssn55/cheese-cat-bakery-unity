using System;

namespace CheeseCat
{
    // Work on every station is remembered even after a rota change. An old
    // card starts without stamps and keeps its previous speed and fatigue.
    [Serializable]
    public struct Practice
    {
        public const int FirstPin=12, GoldPin=48;
        public int register, shelf, dough, pantry;
        public Duty favourite;

        public int Marks(Duty job) => job switch
        {
            Duty.Register => register,
            Duty.Serving => shelf,
            Duty.Baking => dough,
            Duty.Pantry => pantry,
            _ => 0
        };

        public int Rank(Duty job)
        {
            int n=Marks(job);
            return n>=GoldPin ? 2 : n>=FirstPin ? 1 : 0;
        }

        public static int MinimumForRank(int rank) => rank==2 ? 100 : rank==1 ? 80 : 60;
        public int Minimum(Duty job) => MinimumForRank(Relief(job));
        public int Pin => Rank(favourite);
        public int Relief(Duty job) => favourite==job ? Pin : 0;

        internal bool Valid => (uint)register<=GoldPin && (uint)shelf<=GoldPin &&
            (uint)dough<=GoldPin && (uint)pantry<=GoldPin &&
            (favourite==Duty.Automatic || Pin>0);

        internal void Complete(Duty job,int marks)
        {
            int next=Math.Min(GoldPin,Marks(job)+marks);
            switch (job)
            {
                case Duty.Register: register=next; break;
                case Duty.Serving: shelf=next; break;
                case Duty.Baking: dough=next; break;
                case Duty.Pantry: pantry=next; break;
            }
        }
    }

    public sealed partial class BakeryBusiness
    {
        public Practice Record(int i) => Worker(i).practice;

        // Cookie is fond of the till and the pantry. Pepper likes working
        // with dough and delivering trays. Both can master any station.
        public static int MarksPerTask(int i,Duty job)
        {
            if ((uint)i>=2 || job<Duty.Register || job>Duty.Pantry) return 0;
            bool counter=job==Duty.Register || job==Duty.Pantry;
            return counter==(i==0) ? 2 : 1;
        }

        public bool WearPin(int i,Duty job)
        {
            if (!Continuous || (uint)i>=Staff || AtWorkWithTray(i) ||
                Record(i).favourite==job || job!=Duty.Automatic && Record(i).Rank(job)==0) return false;
            book.team[i].practice.favourite=job;
            return true;
        }
    }
}
