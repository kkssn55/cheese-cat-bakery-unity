using System;

namespace CheeseCat
{
    // Only time actually spent running the shop advances the post. A letter stays
    // in the box until opened. Reopening it never gives money or rolls the choice.
    [Serializable]
    public struct NeighbourPost
    {
        public int elapsed, issue, left, tip;
        public Bread bread;
    }

    public readonly struct Invitation
    {
        public readonly Bread Bread;
        public readonly int Tip, InLine;
        internal Invitation(Bread bread,int tip,int inLine)
        {
            Bread=bread;
            Tip=tip;
            InLine=inLine;
        }
    }

    public sealed partial class BakeryBusiness
    {
        public const int PostInterval=90000, PostSales=4;
        public NeighbourPost Letter => book.dining.post;
        public bool HasLetter => Continuous && Letter.elapsed==PostInterval;
        public int PostSeconds => (PostInterval-Letter.elapsed+999)/1000;

        void DeliverPost(int dt)
        {
            if (!Continuous || settlingOffline || HasLetter) return;
            book.dining.post.elapsed+=Math.Min(dt,PostInterval-Letter.elapsed);
        }

        // Popular order with a modest tip, or a less common loaf with a higher
        // one. Break ties by rotating through the listed loaves. Include the
        // current customer's ticket, and wrap to the next business day.
        public Invitation ReadLetter(bool adventurous)
        {
            if (!HasLetter) return default;
            Bread first=Bread.None,other=Bread.None;
            int most=-1,second=-1;
            for (int i=0;i<ShopMenu.Slots-1;i++)
            {
                var id=(Bread)(1+((i+Letter.issue%(ShopMenu.Slots-1))%(ShopMenu.Slots-1)));
                if (!Listed(id)) continue;
                int orders=0;
                for (int j=0;j<PostSales;j++)
                {
                    int n=Completed+j;
                    if ((n<Guests ? Request(n) : NextDay(n-Guests))==id) orders++;
                }
                if (orders>most)
                {
                    other=first;
                    second=most;
                    first=id;
                    most=orders;
                }
                else if (orders>second)
                {
                    other=id;
                    second=orders;
                }
            }
            // A one-item menu still offers a choice between the loaf bonus
            // and a tip on any matched order, including the old ticket.
            return !adventurous ? new Invitation(first,2,most) :
                other==Bread.None ? new Invitation(Bread.None,1,PostSales) : new Invitation(other,3,second);
        }

        public bool Answer(int expectedIssue,bool adventurous)
        {
            if (!HasLetter || expectedIssue!=Letter.issue || expectedIssue==int.MaxValue) return false;
            var choice=ReadLetter(adventurous);
            book.dining.post=new NeighbourPost { issue=Letter.issue+1, bread=choice.Bread,
                tip=choice.Tip, left=PostSales };
            return true;
        }

        int LetterTip(Bread id,int price)
        {
            if (!Continuous || settlingOffline || Letter.left==0) return 0;
            bool suitable=id==Wanted && (id==Letter.bread || Letter.bread==Bread.None);
            int tip=suitable ? Math.Min(Letter.tip,MaxCash-Cash-price) : 0;
            if (--book.dining.post.left==0)
            {
                book.dining.post.tip=0;
                book.dining.post.bread=Bread.None;
            }
            book.report.neighbour+=tip;
            return tip;
        }

        bool ValidPost()
        {
            var p=Letter;
            if ((uint)p.elapsed>PostInterval || p.issue<0 || (uint)p.left>PostSales) return false;
            if (p.left==0) return p.bread==Bread.None && p.tip==0;
            return p.bread==Bread.None ? p.tip==1 : Known(p.bread) && (p.tip==2 || p.tip==3);
        }
    }
}
