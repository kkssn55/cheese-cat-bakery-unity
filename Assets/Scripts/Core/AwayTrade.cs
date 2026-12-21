using System;

namespace CheeseCat
{
    [Serializable]
    public struct AwayNote
    {
        public int seconds, sold, baked, income, ingredients, recovery;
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
            if (last==0 || ReturnNote.Pending) return false;
            long gap=utc-last;
            int span=(int)Math.Min(AwaySeconds,gap);
            int rest=RecoverTeam(span/RecoverySeconds);
            if (span<AwayInterval) return rest>0;

            var note=new AwayNote {seconds=span, capped=gap>AwaySeconds, recovery=rest};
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
            if (trade || rest>0) Ledger.note=note;
            return trade || rest>0;
        }

        Bread Consign(ref AwayNote note)
        {
            // Never touch a reserved plate, a pan in either oven or a tray
            // already in the helper's paws. Prefer finished bread to supplies.
            if (Stock(Featured.Id)>0) return Featured.Id;
            foreach(var r in BakeryMenu.All)
                if (Stock(r.Id)>0) return r.Id;
            if (Baker<0 || !HandsFree || InBowl!=0 || Trial!=null || InProgress>0) return Bread.None;
            var recipe=NextBake();
            if (recipe==null || !Known(recipe.Id) || Packs(recipe.Id)<1) return Bread.None;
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
            Ledger.mayTrade=false;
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
            return AwaySold<=AwayLimit && (uint)note.sold<=AwaySold && (uint)note.baked<=note.sold &&
                (uint)note.income<=AwayIncome && (uint)note.ingredients<=Materials && (uint)note.recovery<=200 &&
                (uint)note.seconds<=AwaySeconds && (note.seconds==0 || note.Pending) &&
                note.sold<=note.seconds/AwayInterval && (Hours!=ShopHours.Preparing || AwaySold==0);
        }
    }
}
