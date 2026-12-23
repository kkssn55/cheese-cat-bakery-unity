using System;

namespace CheeseCat
{
    // The guests in line behind the counter are part of the day's business. Each has one clock, and
    // everything about the line is read from it: how tired they look, what they think of the visit
    // once they are served, and when one of them gives up and goes home, which costs the sale and a
    // bad word. Whoever sees their bread on the shelf tires half as fast.
    public sealed partial class BakeryBusiness
    {
        public const int LinePlaces=2;
        // Standing in line is easier than standing at the counter with nothing in the paws: everybody has
        // this long and twice their patience on top.
        const int LineTime=20000, LineRating=35, Calm=2;

        // Who gave up in line today, one bit for each visit.
        public bool Gone(int visit) => (uint)visit<31 && (Ledger.strayed>>visit&1)!=0;
        public int LeftLine => GoneBefore(31);
        int GoneBefore(int visit)
        {
            int count=0;
            for(int i=0;i<visit;i++) if (Gone(i)) count++;
            return count;
        }
        // Visitors who still have to be served, with the one at the counter.
        public int StillToCome => Guests-Completed-(LeftLine-GoneBefore(Completed));
        int VisitBefore(int visit)
        {
            do visit--; while (Gone(visit));
            return visit;
        }
        // Whoever is at the counter or on the way out from it.
        public int AtCounter => Customer==BuyerStep.None ? -1 :
            Customer==BuyerStep.Leaving ? VisitBefore(Completed) : Completed;

        // The visitors already due behind the one at the counter, nearest first. A place stays empty
        // while the same look is on the floor.
        public int InLine(int place) => Hours!=ShopHours.Open ? -1 : Queue(place,Elapsed,VisitTime<0);
        int Queue(int place,int now,bool leaving)
        {
            if ((uint)place>=LinePlaces) return -1;
            int visit=leaving || DoorTime(Completed)>now ? Completed : Completed+1;
            for(;;visit++)
                if (!Gone(visit) && place--==0) break;
            if (visit>=Guests || DoorTime(visit)>now) return -1;
            for(int seen=leaving ? Math.Max(0,VisitBefore(Completed)) : Completed;seen<visit;seen++)
                if (!Gone(seen) && KindAt(seen)==KindAt(visit)) return -1;
            return visit;
        }

        // Their bread is on the shelf, also after everybody before them has been served.
        public bool SeesOrder(int visit)
        {
            var id=Request(visit);
            if (id==Bread.None) return false;
            int left=Stock(id);
            for(int i=Completed;i<=visit;i++)
                if (!Gone(i) && Request(i)==id) left-=OrderSize(i);
            return left>=0;
        }

        // Comfortable furniture and a regular's goodwill count here as they do at the counter.
        public int LineLimit(int visit) => LineTime+2*Profile(visit).patienceMs;
        public int LineWait(int place) => place==0 ? Ledger.line : place==1 ? Ledger.lineNext : 0;
        // How long the guest at the counter had been in line before.
        public int Stood => Ledger.stood;
        // 0 to 1, from fresh to going home. From one half on a guest is tired and shows it.
        public float Weariness(int place)
        {
            int visit=InLine(place);
            return visit<0 ? 0 : (float)LineWait(place)/LineLimit(visit);
        }
        public bool Tired(int place)
        {
            int visit=InLine(place);
            return visit>=0 && 2*LineWait(place)>=LineLimit(visit);
        }
        // The guest at the counter keeps what the line did to them until they are served.
        public float StoodWeary => Wanted==Bread.None ? 0 : (float)Stood/LineLimit(Completed);
        // Off the rating of the visit: nothing at first, 4 from the moment they are tired, 12 at most.
        public static int LineCost(int waited,int limit) => 2*waited<limit ? 0 : 4+8*(2*waited-limit)/limit;

        // The first day teaches. A booked group and the critic came for one thing and stay.
        bool GivesUp(int place,int now)
        {
            int visit=Queue(place,now,false);
            return visit>=0 && Day>1 && !Choosy(visit) && LineWait(place)>=LineLimit(visit);
        }
        void SetLineWait(int place,int wait)
        {
            if (place==0) Ledger.line=wait;
            else Ledger.lineNext=wait;
        }
        int Pace(int visit) => SeesOrder(visit) ? Calm : 1;
        // A shorter line gives new hope, so two guests never walk out on each other's heels.
        int Relieved(int visit,int wait) => visit<0 ? 0 : Math.Min(wait,LineLimit(visit)*3/4);

        // Time in which nothing happens at the counter. Split where somebody comes in, loses patience
        // or goes, so the size of a frame changes nothing. True when somebody has gone.
        bool StandInLine(int now,int ms,bool leaving)
        {
            bool gone=false;
            // Nobody goes while the line moves up.
            void Leave()
            {
                for(int place=0;!leaving && place<LinePlaces;place++)
                {
                    if (!GivesUp(place,now)) continue;
                    int visit=Queue(place,now,false);
                    gone=true;
                    Ledger.strayed|=1<<visit;
                    Hear(LineRating);
                    Remember(visit,false);
                    Ledger.line=Relieved(Queue(0,now,false),place==0 ? Ledger.lineNext : Ledger.line);
                    Ledger.lineNext=0;
                    return;
                }
            }
            // A day that began under the old rules also ends by them.
            if (!Modern) return false;
            if (ms>0) Leave();
            while (ms>0)
            {
                int step=ms;
                for(int place=0;place<LinePlaces;place++)
                {
                    int visit=Queue(place,int.MaxValue,leaving);
                    if (visit<0) continue;
                    int pace=Pace(visit), left=LineLimit(visit)-LineWait(place);
                    if (DoorTime(visit)>now) step=Math.Min(step,DoorTime(visit)-now);
                    else if (left>0) step=Math.Min(step,(now/pace+left)*pace-now);
                }
                for(int place=0;place<LinePlaces;place++)
                {
                    int visit=Queue(place,now,leaving);
                    if (visit<0) continue;
                    int pace=Pace(visit);
                    SetLineWait(place,Math.Min(LineLimit(visit),LineWait(place)+(now+step)/pace-now/pace));
                }
                now+=step;
                ms-=step;
                Leave();
            }
            return gone;
        }

        // The counter is free: the first in line goes there, with the wait so far.
        void StepUp(int now)
        {
            Ledger.stood=Ledger.line;
            Ledger.line=Relieved(Queue(0,now,false),Ledger.lineNext);
            Ledger.lineNext=0;
        }
        void NextVisit()
        {
            Ledger.waited=Ledger.priceWait=Ledger.stood=0;
            do book.completed++; while (Completed<Guests && Gone(Completed));
        }

        bool ValidLine()
        {
            var b=Ledger;
            if (!Modern && (b.stood|b.line|b.lineNext|b.strayed)!=0 || b.strayed<0 || (b.strayed!=0 && (Hours==ShopHours.Preparing || Day==1)) ||
                Completed<Guests && Gone(Completed)) return false;
            for(int i=0;i<31;i++)
                if (Gone(i) && (i==0 || i>=Guests || DoorTime(i)>Elapsed || Choosy(i))) return false;
            bool Within(int wait,int visit) => wait==0 || wait>0 && visit>=0 && wait<=LineLimit(visit) &&
                wait<=Elapsed-DoorTime(visit);
            return Within(b.stood,Wanted==Bread.None ? -1 : Completed) && Within(b.line,InLine(0)) && Within(b.lineNext,InLine(1));
        }
    }
}
