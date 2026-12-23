using System;

namespace CheeseCat
{
    [Serializable]
    public struct AwayNote
    {
        public int seconds, sold, baked, income, ingredients, recovery, gift;
        public bool capped;
        public bool Pending => seconds>=BakeryBusiness.AwayInterval;
    }

    public sealed partial class BakeryBusiness
    {
        public const int AwayInterval=30*60, AwayLimit=8, AwaySeconds=AwayInterval*AwayLimit;
        public const int RecoverySeconds=300;
        public int AwaySold => Sum(Ledger.away);
        public int AwayIncome => Sum(Ledger.awayMoney);
        public int AwaySoldOf(Bread id) => Ledger.away[(int)id];
        public long LastSeen => Ledger.lastSeen;
        public bool AcceptConsignment => !Ledger.noConsignment;
        public AwayNote ReturnNote => Ledger.note;
        public void ToggleConsignment() => Ledger.noConsignment=!Ledger.noConsignment;
        public void DismissReturn() => Ledger.note=default;

        // UTC high-water mark. Repeating a pause/quit, rolling the clock back
        // or reloading an already processed summary must not credit it again.
        public bool Stamp(long utc,bool allowTrade)
        {
            if (utc<=0 || utc<LastSeen || utc>253402300799L) return false;
            Ledger.lastSeen=utc;
            Ledger.mayTrade=allowTrade && Hours==ShopHours.Open;
            return true;
        }

        public bool ReturnAt(long utc)
        {
            if (utc<=LastSeen || utc>253402300799L) return false;
            long last=LastSeen;
            bool trade=Ledger.mayTrade && AcceptConsignment && Hours==ShopHours.Open;
            Ledger.lastSeen=utc;
            Ledger.mayTrade=false;
            if (last==0) return false;
            long gap=utc-last;
            int gift=WelcomeGift(gap);
            if (gift>0)
            {
                Ledger.gifted=true;
                Ledger.goals.pending+=gift;
                Ledger.goals.gifts+=gift;
            }
            if (ReturnNote.Pending)
            {
                // A summary nobody has read yet must not cost the present. It joins that summary.
                if (gift>0) Ledger.note.gift=gift;
                return gift>0;
            }
            int span=(int)Math.Min(AwaySeconds,gap);
            int rest=RecoverTeam(span/RecoverySeconds);
            if (span<AwayInterval) return rest>0;

            var note=new AwayNote {seconds=span, capped=gap>AwaySeconds, recovery=rest, gift=gift};
            if (trade)
            {
                int quota=Math.Min(AwayLimit-AwaySold,span/AwayInterval);
                note.capped|=quota<span/AwayInterval;
                for(int i=0;i<quota;i++)
                {
                    var id=Consign(ref note);
                    if (id==Bread.None) break;
                    // A local partner takes 20% off the standard menu.
                    int paid=Sell(id,Quote(id,-1));
                    Ledger.away[(int)id]++;
                    Ledger.awayMoney[(int)id]+=paid;
                    note.income+=paid;
                    note.sold++;
                }
            }
            // If the baker ran down a previously suggested batch, the main
            // action must still use the paid portions that are left. Keep a
            // partly filled bowl and all in-flight or hidden recipes intact.
            if (note.baked>0 && HandsFree && InBowl==0 && Trial==null && !Supplied(Pinned.Id,Portions))
            {
                var next=Packs(Pinned.Id)>0 ? Pinned : NextBake();
                if (next!=null) SetPlan(next.Id);
            }
            bool news=trade || rest>0 || note.gift>0;
            if (news) Ledger.note=note;
            return news;
        }

        // The neighbours' present for coming back, once a business day. It needs
        // no open shop and no bread, and goes to the reward purse, not the till.
        int WelcomeGift(long gap)
        {
            int nights=gap>=72*3600 ? 3 : gap>=24*3600 ? 2 : gap>=8*3600 ? 1 : 0;
            return Modern && !Ledger.gifted ? 20*nights*(1+ReputationTier) : 0;
        }

        Bread Consign(ref AwayNote note)
        {
            // Never touch a reserved plate, a pan in either oven or a tray
            // already in the helper's paws. Prefer finished bread to supplies.
            if (Stock(Featured.Id)>Held(Featured.Id)) return Featured.Id;
            foreach(var r in BakeryMenu.All)
                if (Stock(r.Id)>Held(r.Id)) return r.Id;
            if (Baker<0 || !HandsFree || InBowl!=0 || Trial!=null || InProgress>0) return Bread.None;
            var recipe=NextBake();
            // Loaves still missing from a booked order are baked for the group, not for the partner.
            if (recipe==null || !Known(recipe.Id) || Packs(recipe.Id)<1 || Stock(recipe.Id)<Held(recipe.Id)) return Bread.None;
            var id=recipe.Id;
            int cost=BakeryMenu.Cost(id);
            Consume(id,1);
            book.materials+=cost;
            book.made[(int)id]++;
            book.stock[(int)id]++;
            note.ingredients+=cost;
            note.baked++;
            return id;
        }

        void NewAwayDay()
        {
            Array.Clear(Ledger.away,0,Ledger.away.Length);
            Array.Clear(Ledger.awayMoney,0,Ledger.awayMoney.Length);
            Ledger.mayTrade=Ledger.gifted=false;
            Ledger.note=default;
        }

        bool ValidAway()
        {
            if (LastSeen<0 || LastSeen>253402300799L || Ledger.away[0]!=0 || Ledger.awayMoney[0]!=0) return false;
            foreach(var r in BakeryMenu.All)
            {
                int n=AwaySoldOf(r.Id);
                int paid=Ledger.awayMoney[(int)r.Id];
                if ((uint)n>AwayLimit || paid<n*Quote(r.Id,-1) || paid>n*GoldenPrice(Quote(r.Id,-1))) return false;
            }
            var note=ReturnNote;
            if ((uint)note.gift>300 || note.gift%20!=0 || note.gift>Ledger.goals.gifts ||
                note.gift>0 && (!Ledger.gifted || !note.Pending) || Ledger.gifted && !Modern) return false;
            return AwaySold<=AwayLimit && (uint)note.sold<=AwaySold && (uint)note.baked<=note.sold &&
                (uint)note.income<=AwayIncome && (uint)note.ingredients<=Materials && (uint)note.recovery<=200 &&
                (uint)note.seconds<=AwaySeconds && (note.seconds==0 || note.Pending) &&
                note.sold<=note.seconds/AwayInterval && (Hours!=ShopHours.Preparing || AwaySold==0);
        }
    }
}
