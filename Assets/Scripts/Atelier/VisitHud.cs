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
            if (run==null) return;
            if (page==Page.Fair) ShowPage(Page.Daily);
            else if (page==Page.Daily || page==Page.Mission) ShowPage(page);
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
            if (v.Reward==0 && v.date!=0 && !v.FairComplete)
                Footer("Plan fair","장터 메뉴 비교",()=>ShowPage(Page.Fair),1);
            else if (v.Reward==0)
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

        void FairPage()
        {
            if (!Store.CompareFair(out var plan)) { ShowPage(Page.Daily); return; }
            var id=plan.Bread;
            Panel(MenuW,U(287));
            Title("이번 주 장터",true);
            TopLink("Fair recipe","빵값과 수량",()=>Select(id));
            string when=plan.Tomorrow ? "다음 영업일" : "남은 주문";
            Line($"{Name(id)} {plan.Price}골드 · {plan.Need}개 더 팔면 {VisitBook.FestivalGold}골드 · {when}",
                FirstY-U(17),Theme.caption);
            float w=(Inner-Theme.cardGap)/2;
            void Choice(int side,int menu,MenuEstimate fair,MenuEstimate all)
            {
                bool current=side<0;
                bool one=BakeryBusiness.MenuCount(menu)==1;
                var bread=id;
                if (one)
                    for (int i=1;i<ShopMenu.Slots;i++)
                        if ((menu & (1<<i))!=0) { bread=(Bread)i; break; }
                string label=menu==0 ? "기본 메뉴" : one ? Name(bread)+"만" : BakeryBusiness.MenuCount(menu)+"종";
                var card=Note(current ? "Fair now" : "Fair option",side*(w+Theme.cardGap)/2,FirstY-U(110),w,U(141)).transform;
                Draw(card,one ? art.MenuPicture(bread) : art.Tool("basket"),-w*.5f+U(35),U(42),U(46),U(44));
                Label(card,(current ? "지금 · " : "변경 · ")+label,Theme.body,U(22),U(42),w-U(77),TextRow,TextAnchor.MiddleCenter,true);
                Label(card,$"장터 빵 {fair.Requests}건 · 최대 {fair.Covered}개",Theme.caption,0,0,w-U(16),TextRow);
                Label(card,$"전체 예상 이익 {Signed(all.CoveredMargin)}골드",Theme.caption,0,-U(42),w-U(16),TextRow);
            }
            Choice(-1,plan.Current,plan.NowBread,plan.Now);
            Choice(1,plan.Alternative,plan.OtherBread,plan.Other);
            var supply=plan.Supply;
            int gap=plan.Other.CoveredMargin-plan.Now.CoveredMargin;
            string advice=plan.OtherBread.Requests==0 ? "이미 받은 주문은 메뉴를 바꿔도 그대로예요." :
                plan.OtherBread.Buyers==0 ? "장터 빵값이 손님 예산을 넘어요." :
                !plan.Automatic || plan.Goal==0 ? $"진열 {plan.Stock}개 · 준비 {plan.Preparing}개 · 더 팔려면 직접 구워요" :
                supply.Missing>0 && supply.FreeSpace==0 ? "진열대가 꽉 찼어요. 먼저 남은 빵을 팔아요." :
                supply.Missing>0 && supply.Batch==0 ? $"한 개 더 구우려면 재료비 {plan.Cost-supply.CashAfter}골드가 더 필요해요." :
                supply.SpaceAtTargets<0 ? $"바꾸면 진열대가 {-supply.SpaceAtTargets}칸 모자라요. 수량을 조절해요." :
                plan.NowBread.Covered>=plan.Need ? "지금 메뉴로도 가능해요. 보상은 따로 받아요." :
                plan.OtherBread.Covered>=plan.Need ? $"바꾸면 예상 이익 {Signed(gap)}골드 · 보상은 따로 받아요" :
                plan.OtherBread.Buyers<plan.OtherBread.Requests ? "예산을 넘는 손님이 있어요. 빵값을 살펴봐요." :
                "이번 주문만으로 모자라요. 다음 영업일에 이어져요.";
            Ribbon(advice,FirstY-U(228));
            Footer("Keep fair board","지금 메뉴 유지",BackPage,-1,false);
            string label=plan.Alternative==0 ? "기본 메뉴로" : Name(id)+"만 팔기";
            Footer("Accept fair board",label,()=>
            {
                if (!Store.PostFair(plan))
                {
                    ShowPage(Page.Daily);
                    Toast("장터가 바뀌었어요. 다시 확인해요.");
                    return;
                }
                Post(Foley.Page);
                ShowPage(Page.Daily);
                Toast(plan.Alternative==0 ? "기본 메뉴로 돌아왔어요" : "새 주문부터 "+Name(id)+"만 팔아요");
            },1);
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
