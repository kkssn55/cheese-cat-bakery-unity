using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        static readonly string[] Friends={"삼색이","우유","초코","안경이","쿠키","후추"};
        static readonly string[] FirstMeet={"삼색 손님 계산","흰 손님 계산","검은 손님 계산","마을에서 인사","첫 채용","두 번째 채용"};
        static readonly string[] Greetings={"한 입만 더!","우유도 주세요.","향이 좋네요.","또 봐요!","제가 도울게요.","맡겨 주세요."};

        internal void NewDate()
        {
            if (run!=null && (page==Page.Daily || page==Page.Mission)) ShowPage(page);
        }

        internal void NewFriend(Familiar cat) => Toast(Friends[(int)cat]+" · 수첩에 첫 인사를 적었어요");

        void VisitHeading(string heading)
        {
            float space=Mathf.Max(Touch,U(148))+Gap;
            titleLine=Label(Leaf,heading,Theme.title,0,HeadingY,Inner-2*space,Touch,TextAnchor.MiddleCenter,true);
        }

        // Reserve the real finger-sized footer before distributing space. On
        // small phones its height grows independently of the type scale.
        float AlbumSpace => FirstY-FooterY-ActionHeight*.5f-Gap;

        void VisitGoal(int column,Sprite icon,string words,int have,int need,float y,float height)
        {
            float gap=Theme.cardGap,w=(Inner-2*gap)/3;
            var row=Note(words,column*(w+gap),y,w,height).transform;
            float size=Mathf.Min(U(66),height-U(90));
            if (size>=U(25)) Draw(row,icon,0,(height-size)*.5f-U(4),size,size);
            Label(row,words,Theme.caption,0,-height*.5f+U(71),w-U(12),U(30));
            Label(row,$"{have} / {need}",Theme.body,0,-height*.5f+U(42),w-U(12),U(30),TextAnchor.MiddleCenter,true);
            float width=w*.76f;
            var track=Gauge(row,"Goal",0,-height*.5f+U(15),width,Theme.gaugeHeight,Pigment.Cream200);
            var step=Gauge(track.transform,"Made",0,0,1,1,have==need ? Pigment.Mint500 : Pigment.Cheese400);
            Level(step,(float)have/need,width,Theme.gaugeHeight);
        }

        void DailyPage()
        {
            var v=Store.Visits;
            Panel(MenuW,U(354));
            VisitHeading("하루 기록");
            TopLink("Album","고양이 수첩",()=>ShowPage(Page.Friends));
            var y=FirstY;
            float height=Mathf.Min(U(164),AlbumSpace-U(150));
            Line(v.sold==0 ? $"오늘 첫 판매에 도장 한 개   ·   지금 {v.stamps}/7개" :
                $"첫 판매 도장 {v.stamps}/7개   ·   쉬어도 이어져요",y-U(17),Theme.caption);
            float centre=y-U(36)-height*.5f;
            VisitGoal(-1,art.Tool("basket"),"진열한 빵",v.displayed,VisitBook.Trays,centre,height);
            VisitGoal(0,art.MenuPicture(Store.Featured.Id),"판매한 빵",v.sold,VisitBook.Orders,centre,height);
            VisitGoal(1,art.Tool("coin"),"매출",v.revenue,VisitBook.Earnings,centre,height);
            y-=height+U(36);
            Line(v.collected ? "하루 보상을 받았어요. 내일 또 만나요!" :
                $"세 가지를 마치면 {v.Prize}골드   ·   한국 자정에 새로 시작해요",y-U(18),Theme.caption);

            float market=AlbumSpace-height-U(74);
            var card=Note("Market day",0,y-U(38)-market*.5f,Inner,market).transform;
            float d=Mathf.Min(U(83),market-U(8));
            Draw(card,art.MenuPicture(v.Request),-Inner*.404f,0,d,d);
            string fair=v.festivalPaid ? "보상 받음" : $"보상 {VisitBook.FestivalGold}골드";
            Label(card,$"이번 주 장터   ·   {Name(v.Request)} {v.festival}/{VisitBook.FestivalOrders}개",Theme.body,
                Inner*.07f,U(16),Inner*.8f,TextRow,TextAnchor.MiddleCenter,true);
            Label(card,$"일요일까지 {v.DaysLeft}일   ·   {fair}",Theme.caption,
                Inner*.07f,-U(17),Inner*.8f,TextRow);

            Footer("Continue sales","영업 계속",()=>ShowPage(Page.Floor),-1,false);
            if (v.Reward==0)
                Footer("Prepare fair","빵 준비",()=>ShowPage(Page.Prepare),1);
            else
            {
                var prize=Footer("Claim today",v.Reward+"골드 받기",()=>
                {
                    if (!Store.CollectVisit(v.date,v.Reward)) return;
                    Post(Foley.Reward);
                    ShowPage(Page.Daily);
                    Toast($"+{v.Reward}골드");
                },1);
                if (!Store.CanCollectVisit) Disabled(prize,"지갑에 자리가 필요해요");
            }
        }

        Sprite FriendPicture(Familiar cat) => cat==Familiar.Spectacles ? art.Tool("calico") :
            cat==Familiar.Cookie || cat==Familiar.Pepper ? StaffPortrait((int)cat-4) :
            art.coats[(int)(cat==Familiar.Calico ? Coat.Calico : cat==Familiar.Milk ? Coat.Milk : Coat.Choco)];

        void FriendsPage()
        {
            Panel(GridW,U(366));
            Title($"고양이 수첩   ·   {Store.AlbumSize}/6");
            float height=(AlbumSpace-Theme.cardGap)*.5f;
            for (int i=0;i<6;i++)
            {
                var cat=(Familiar)i;
                bool known=Store.Recognise(cat);
                var card=Note(Friends[i],(i%3-1)*StepX,FirstY-height*.5f-(height+Theme.cardGap)*(i/3),CardW,height).transform;
                // Keep the tips of the paws above a separate band of plain paper.
                // Every portrait (including undiscovered ones) uses the same crop.
                float size=height-U(80);
                Draw(card,known ? FriendPicture(cat) : art.Tool("book"),0,U(32),size,size,"Portrait");
                Label(card,known ? Friends[i] : "첫 만남",Theme.body,0,-height*.5f+U(49),CardW-U(20),U(28),
                    TextAnchor.MiddleCenter,true);
                Label(card,known ? Greetings[i] : FirstMeet[i],Theme.caption,0,-height*.5f+U(17),CardW-U(12),U(27));
            }
            Footer("Back to dates","하루 기록",BackPage,-1,false);
            bool exists=HasPhoto();
            Footer("Camera",exists ? "가게 사진 보기" : "가게 사진 찍기",()=>ShowPage(HasPhoto() ? Page.Picture : Page.Camera),1);
        }
    }
}
