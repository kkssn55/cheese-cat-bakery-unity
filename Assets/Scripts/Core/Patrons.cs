using System;

namespace CheeseCat
{
    // Who a visitor is to the shop. The five looks keep their own budgets and
    // favourites; this is laid over them from the second week on.
    public enum Patron { Casual, Regular, Vip, Picky, Party }
    public enum Verdict { None, Praise, Fair, Poor }
    public enum PartyOrder { None, Booked, Served, Failed }

    public sealed partial class BakeryBusiness
    {
        public const int PickySlot=4, PartySlot=5, PartySize=3;

        // VIPs come with the group that has no booking from the local event.
        int VipSlot => EventVisit(6) ? 9 : 6;
        public Patron PatronAt(int index)
        {
            if (!Seasoned || index<0 || index>=Guests) return Patron.Casual;
            if (index==PartySlot && Ledger.party!=PartyOrder.None) return Patron.Party;
            if (index==PickySlot) return Patron.Picky;
            if (index<Regulars) return Patron.Regular;
            return index>=VipSlot && index<VipSlot+Referred ? Patron.Vip : Patron.Casual;
        }
        public int PatronCount(Patron kind)
        {
            int count=0;
            for(int i=0;i<Guests;i++) if (PatronAt(i)==kind) count++;
            return count;
        }
        public int OrderSize(int index) => PatronAt(index)==Patron.Party ? PartySize : 1;
        // The whole order has to stand on the counter. A tray on its way does not count.
        public bool OrderReady => Wanted!=Bread.None && Stock(Wanted)>=OrderSize(Completed);

        // These two came for one thing. They take no substitute, and without it
        // they leave by themselves instead of holding up the line all day.
        bool Choosy(int index)
        {
            var patron=PatronAt(index);
            return patron==Patron.Picky || patron==Patron.Party;
        }
        public bool WillLeave => Customer==BuyerStep.Waiting && !OrderReady && Choosy(Completed);
        public int LeavesIn => WillLeave ? Math.Max(0,2*Profile(Completed).patienceMs-Waited) : 0;

        // The rest of the VIP group reads the morning price tags and orders the
        // cheapest step among the three staples. Equal tags leave the plan alone.
        public bool ComparesPrices(int index) => Seasoned && index>=VipSlot+Referred && index<VipSlot+3;
        Bread Usual(int index) => index<9 ? WeatherBread : Third;
        Bread Cheapest(Bread usual,Bread changed,int tier)
        {
            // The tags on the door at opening time count for the whole day.
            if (Hours!=ShopHours.Preparing) return Ledger.bargain==Bread.None ? usual : Ledger.bargain;
            int Step(Bread id) => id==changed ? tier : PriceLevel(id);
            var best=usual;
            for(int i=0;i<3;i++)
                if (Step(Staple(i))<Step(best)) best=Staple(i);
            return best;
        }
        void PostTags()
        {
            if (!Seasoned) return;
            Ledger.bargain=Cheapest(Usual(VipSlot),Bread.None,0);
            Ledger.offer=PriceLevel(Ledger.bargain);
        }

        // On a picnic day the group may leave its order with the shop: three of
        // the popular loaf at once, collected by the sixth visitor.
        public bool PartyOffered => PartyOn(Day);
        public PartyOrder PartyState => Ledger.party;
        public Bread PartyBread => PartyOffered ? Request(PartySlot) : Bread.None;
        public bool BookParty(bool accept)
        {
            if (Hours!=ShopHours.Preparing || !PartyOffered || (PartyState==PartyOrder.Booked)==accept) return false;
            Ledger.party=accept ? PartyOrder.Booked : PartyOrder.None;
            if (HandsFree && InBowl==0 && Trial==null) SetPlan(Pinned.Id);
            return true;
        }
        // Some of the visitors before the group want the same loaf. Theirs go first.
        int PartyAhead
        {
            get
            {
                int count=0;
                for(int i=Completed;i<PartySlot;i++) if (!Gone(i) && Request(i)==PartyBread) count+=OrderSize(i);
                return count;
            }
        }
        public int PartyNeed => PartyState==PartyOrder.Booked ? PartyAhead+PartySize : 0;
        public int PartyStock => PartyState!=PartyOrder.Booked ? 0 : Math.Min(PartySize,Math.Max(0,Stock(PartyBread)-PartyAhead));
        // Consignment must not sell what the group is coming for.
        int Held(Bread id) => PartyState==PartyOrder.Booked && id==PartyBread ? PartySize : 0;
        int PartyExtra => PartyState==PartyOrder.Served ? PartySize-1 : 0;

        // The critic is the picky guest of every tenth day of a season.
        public Verdict TodaysVerdict => Ledger.verdict;
        public int VipMood => Ledger.vip;
        void Remember(int visit,bool sold)
        {
            switch(PatronAt(visit))
            {
                case Patron.Vip:
                    if (!sold || LastScore<60) Ledger.vip--;
                    else if (LastScore>=85) Ledger.vip++;
                    break;
                case Patron.Picky:
                    Ledger.verdict=!sold || LastScore<60 ? Verdict.Poor : LastScore>=90 ? Verdict.Praise : Verdict.Fair;
                    break;
                case Patron.Party:
                    Ledger.party=sold ? PartyOrder.Served : PartyOrder.Failed;
                    break;
            }
        }

        // A booking that was never collected is broken. A picky guest still at the
        // counter at closing time has seen enough; one who never got that far has not.
        void CloseVisits(bool atCounter)
        {
            if (PartyState==PartyOrder.Booked) Ledger.party=PartyOrder.Failed;
            if (atCounter && PatronAt(Completed)==Patron.Picky) Ledger.verdict=Verdict.Poor;
        }

        // What people say after closing, on top of the day's average rating.
        public int VerdictWeight => CriticDay ? 5 : 1;
        public int Buzz
        {
            get
            {
                int talk=Ledger.vip;
                if (Ledger.verdict==Verdict.Praise) talk+=VerdictWeight;
                if (Ledger.verdict==Verdict.Poor) talk-=VerdictWeight;
                if (PartyState==PartyOrder.Served) talk+=2;
                if (PartyState==PartyOrder.Failed) talk-=2;
                if (Arrears>0) talk-=RentDay ? 5 : 1;
                return talk;
            }
        }

        bool ValidPatrons()
        {
            bool closed=Hours==ShopHours.Closed;
            var party=PartyState;
            if ((uint)party>(uint)PartyOrder.Failed || party!=PartyOrder.None && !PartyOffered ||
                party==PartyOrder.Booked && (closed || Completed>PartySlot) ||
                party==PartyOrder.Served && (Completed<=PartySlot || Sold(PartyBread)<PartySize) ||
                party==PartyOrder.Failed && Completed<=PartySlot && !closed) return false;
            var verdict=Ledger.verdict;
            if ((uint)verdict>(uint)Verdict.Poor || verdict!=Verdict.None && (!Seasoned || Completed<=PickySlot &&
                !(closed && Completed==PickySlot && verdict==Verdict.Poor))) return false;
            int heard=0;
            for(int i=0;i<Guests;i++) if (PatronAt(i)==Patron.Vip && (i<Completed || Gone(i))) heard++;
            if (Math.Abs((long)Ledger.vip)>heard) return false;
            var tag=Ledger.bargain;
            if (Ledger.offer< -1 || Ledger.offer>1 || tag==Bread.None && Ledger.offer!=0) return false;
            return tag==Bread.None || Seasoned && Hours!=ShopHours.Preparing &&
                (tag==Staple(0) || tag==Staple(1) || tag==Staple(2));
        }
    }
}
