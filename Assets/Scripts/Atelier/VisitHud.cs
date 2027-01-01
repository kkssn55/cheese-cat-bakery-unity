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

        // A first visit belongs on its own receipt. A toast here would
        // cover a simultaneously completed goal or a result of a price change.
        Familiar? firstVisit;
        internal void NewFriend(Familiar cat)
        {
            if (cat==Familiar.Spectacles)
            {
                Toast(Friends[(int)cat]+" · 수첩에 첫 인사를 적었어요");
                return;
            }
            firstVisit=cat;
            ticketNamePixels=-1;
        }

        // Reserve the real finger-sized footer before distributing space. On
        // small phones its height grows independently of the type scale.
        float AlbumSpace => FirstY-FooterY-ActionHeight*.5f-Gap;

        void VisitGoal(int column,Sprite icon,string words,int have,int need,float y,float height,string unit="개")
        {
            float gap=Theme.cardGap,w=(Inner-2*gap)/3;
            var row=Note(words,column*(w+gap),y,w,height).transform;
            // Keep the illustration beside its label. Stacking them lost
            // all three pictures between the compact and regular type scales.
            ComparisonLabel(row,icon,words,w,height:BakeryTheme.KeyArt-BakeryTheme.Grid);
            Label(row,$"{have} / {need}{unit}",Theme.body,0,-U(BakeryTheme.Related),w-2*U(BakeryTheme.Related),
                TextRow,TextAnchor.MiddleCenter,true);
            float width=w*.76f;
            var track=Gauge(row,"Goal",0,-height*.5f+U(BakeryTheme.ReadingInset+BakeryTheme.Grid),width,Theme.gaugeHeight,Pigment.Cream200);
            var step=Gauge(track.transform,"Made",0,0,1,1,have==need ? Pigment.Mint500 : Pigment.Cheese400);
            Level(step,(float)have/need,width,Theme.gaugeHeight);
        }

        void DailyPage()
        {
            var v=Store.Visits;
            Panel(MenuW,U(372+BakeryTheme.Tight));
            Title("하루 기록");
            TopLink("Album","고양이 수첩",()=>ShowPage(Page.Friends));
            var y=FirstY;
            float receipt=U(BakeryTheme.Line+BakeryTheme.Related+BakeryTheme.Tight);
            float reserve=U(3*BakeryTheme.Line+BakeryTheme.Grid)+receipt;
            float height=Mathf.Min(U(164),AlbumSpace-reserve);
            Line(v.sold==0 ? $"첫 판매에 도장 한 개   ·   지금 {v.stamps}/7개" :
                $"첫 판매 도장 {v.stamps}/7개   ·   쉬어도 이어져요",y-U(16),Theme.body);
            float centre=y-U(36)-height*.5f;
            VisitGoal(-1,art.Tool("basket"),"진열한 빵",v.displayed,VisitBook.Trays,centre,height);
            VisitGoal(0,art.RecipePicture(Store.Featured.Id),"판매한 빵",v.sold,VisitBook.Orders,centre,height);
            VisitGoal(1,art.Tool("coin"),"매출",v.revenue,VisitBook.Earnings,centre,height,"골드");
            y-=height+U(36);
            // Daily and weekly prizes share a receipt. A completed short
            // mission is always a separate claim, in the other book.
            bool dayDue=v.Complete && !v.collected;
            bool fairDue=v.FairComplete && !v.festivalPaid;
            string reward=dayDue && fairDue ? $"하루 {v.Prize}골드와 장터 {VisitBook.FestivalGold}골드를 함께 받아요." :
                dayDue ? $"오늘 세 가지 달성   ·   하루 보상 {v.Prize}골드" :
                v.collected ? "하루 보상을 받았어요. 내일 또 만나요!" :
                $"하루 목표 {v.GoalsMet}/3   ·   모두 마치면 {v.Prize}골드   ·   한국 자정까지";
            if (v.Reward>0 && !Store.CanCollectVisit) reward="지갑이 가득 찼어요. 골드를 먼저 써 주세요.";
            // Keep one complete text row and inset both edges before the
            // weekly card. The extra space comes out of the weekly artwork.
            Line(reward,y-receipt*.5f,Theme.body).name="Day reward";

            float market=AlbumSpace-height-U(BakeryTheme.Line)-receipt;
            var card=Note("Market day",0,y-receipt-market*.5f,Inner,market).transform;
            float d=Mathf.Min(U(84),market-U(8));
            string fair=v.festivalPaid ? "보상 받음" : v.FairComplete ? $"받을 보상 {VisitBook.FestivalGold}골드" : $"보상 {VisitBook.FestivalGold}골드";
            // The picture and both lines form one group on the paper. Reserve
            // space for the longer line before centring it, including the day
            // counter after the prize has been collected.
            float slot=d+U(BakeryTheme.Related);
            float space=Inner-slot-2*U(BakeryTheme.ReadingInset);
            var first=Label(card,$"이번 주 장터   ·   {Name(v.Request)} {v.festival}/{VisitBook.FestivalOrders}개",Theme.body,
                slot*.5f,U(BakeryTheme.ReadingInset),space,TextRow,TextAnchor.MiddleCenter,true);
            var second=Label(card,$"일요일까지 {v.DaysLeft}일   ·   {fair}",Theme.caption,
                slot*.5f,-U(BakeryTheme.ReadingInset),space,TextRow);
            float width=Mathf.Min(space,Mathf.Max(first.preferredWidth,second.preferredWidth)+U(BakeryTheme.Related));
            Draw(card,art.RecipePicture(v.Request),-(width+slot-d)*.5f,0,d,d,"Market loaf");

            Footer("Continue sales","영업 계속",()=>ShowPage(Page.Floor),-1,false);
            if (v.Reward==0 && v.date!=0 && !v.FairComplete)
                Footer("Plan fair","장터 메뉴 비교",()=>ShowPage(Page.Fair),1);
            else if (v.Reward==0 && Store.Mission.Ready)
                Footer("See goal","목표 보상 보기",()=>ShowPage(Page.Mission),1);
            else if (v.Reward==0)
                Footer("Prepare fair","빵 준비",()=>ShowPage(Page.Prepare),1);
            else
            {
                string source=dayDue && fairDue ? "합계" : dayDue ? "하루" : "장터";
                var prize=Footer("Claim today",$"{source} {v.Reward}골드 받기",()=>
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
            Panel(MenuW,U(288));
            Title("이번 주 장터");
            TopLink("Fair recipe","빵값과 수량",()=>Select(id));
            string when=plan.Tomorrow ? "다음 영업일" : "남은 주문";
            Line($"{Name(id)} {plan.Price}골드 · {plan.Need}개 더 팔면 {VisitBook.FestivalGold}골드 · {when}",
                FirstY-U(16),Theme.body);
            float w=(Inner-Theme.cardGap)/2;
            void Choice(int side,int menu,MenuEstimate fair,MenuEstimate all)
            {
                bool current=side<0;
                var card=Note(current ? "Fair now" : "Fair option",side*(w+Theme.cardGap)/2,FirstY-U(112),w,U(140)).transform;
                BoardHeading(card,menu,current ? "지금" : "변경",w,current);
                Label(card,$"장터 빵 {fair.Requests}건 · 최대 {fair.Covered}개",Theme.caption,0,0,w-U(16),TextRow);
                Label(card,$"전체 예상 이익 {Signed(all.CoveredMargin)}골드",Theme.caption,0,-U(40),w-U(16),TextRow);
            }
            Choice(-1,plan.Current,plan.NowBread,plan.Now);
            Choice(1,plan.Alternative,plan.OtherBread,plan.Other);
            var supply=plan.Supply;
            string change=plan.MarginChange==0 ? "판매 이익 동일" : "이익 "+Signed(plan.MarginChange)+"골드";
            string advice=plan.OtherBread.Requests==0 ? "이미 받은 주문은 메뉴를 바꿔도 그대로예요." :
                plan.OtherBread.Buyers==0 ? "장터 빵값이 손님 예산을 넘어요." :
                !plan.Automatic || plan.Goal==0 ? $"진열 {plan.Stock}개 · 준비 {plan.Preparing}개 · 더 팔려면 직접 구워요" :
                supply.Missing>0 && supply.FreeSpace==0 ? "진열대가 꽉 찼어요. 먼저 남은 빵을 팔아요." :
                supply.Missing>0 && supply.Batch==0 ? $"한 개 더 구우려면 재료비 {plan.Cost-supply.CashAfter}골드가 더 필요해요." :
                supply.SpaceAtTargets<0 ? $"바꾸면 진열대가 {-supply.SpaceAtTargets}칸 모자라요. 수량을 조절해요." :
                plan.RemainingOther==0 && plan.RemainingNow==0 ?
                    (plan.MarginChange==0 ? "둘 다 목표 가능 · 판매 이익 동일" : "둘 다 목표 가능 · 바꾸면 "+change) :
                plan.RemainingOther==0 ? "바꾸면 목표 가능 · "+change :
                plan.RemainingNow==0 ? $"바꾸면 {plan.RemainingOther}개 부족 · {change}" :
                plan.ProgressChange!=0 && plan.MarginChange!=0 ?
                    $"부족 {plan.RemainingNow}→{plan.RemainingOther}개 · {change}" :
                plan.OtherBread.Buyers<plan.OtherBread.Requests ? "예산을 넘는 손님이 있어요. 빵값을 살펴봐요." :
                $"바꿔도 {plan.RemainingOther}개 부족 · 다음 영업일에 이어져요.";
            Ribbon(advice,FirstY-U(228));
            Footer("Keep fair board","지금 메뉴 유지",BackPage,-1,plan.Advantage==MenuChoice.Keep);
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
            },1,plan.Advantage==MenuChoice.Change);
        }

        Sprite FriendPicture(Familiar cat) => cat==Familiar.Spectacles ? art.Tool("calico") :
            cat==Familiar.Cookie || cat==Familiar.Pepper ? StaffPortrait((int)cat-4) :
            art.coats[(int)(cat==Familiar.Calico ? Coat.Calico : cat==Familiar.Milk ? Coat.Milk : Coat.Choco)];

        void FriendsPage()
        {
            Panel(GridW,U(368));
            Title($"고양이 수첩   ·   {Store.AlbumSize}/6");
            float height=(AlbumSpace-Theme.cardGap)*.5f;
            for (int i=0;i<6;i++)
            {
                var cat=(Familiar)i;
                bool known=Store.Recognise(cat);
                var card=Note(Friends[i],(i%3-1)*StepX,FirstY-height*.5f-(height+Theme.cardGap)*(i/3),CardW,height).transform;
                // Keep the tips of the paws above a separate band of plain paper.
                // Every portrait (including undiscovered ones) uses the same crop.
                float size=height-U(96);
                var portrait=Draw(card,FriendPicture(cat),0,U(40),size,size,"Portrait");
                if (!known) portrait.material=stock.Print(2,Pigment.Cocoa300);
                Label(card,known ? Friends[i] : "첫 만남",Theme.body,0,-height*.5f+U(64),CardW-U(20),TextRow,
                    TextAnchor.MiddleCenter,true);
                Label(card,known ? Greetings[i] : FirstMeet[i],Theme.body,0,-height*.5f+U(24),CardW-U(12),TextRow);
            }
            Footer("Back to dates","하루 기록",BackPage,-1,false);
            bool exists=HasPhoto();
            Footer("Camera",exists ? "가게 사진 보기" : "가게 사진 찍기",()=>ShowPage(HasPhoto() ? Page.Picture : Page.Camera),1);
        }
    }
}
