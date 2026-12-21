using System;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int guest,worker;
        Furniture viewing;

        static string GuestName(CustomerKind kind)
        {
            switch(kind)
            {
                case CustomerKind.Commuter: return "출근길 삼색이";
                case CustomerKind.Neighbour: return "이웃 흰냥이";
                case CustomerKind.Reader: return "안경 쓴 독서가";
                case CustomerKind.Foodie: return "목도리 미식가";
                default: return "학생 검은냥이";
            }
        }
        static string Wish(CustomerKind kind)
        {
            switch(kind)
            {
                case CustomerKind.Commuter: return "출근길이라 서둘러 주세요.";
                case CustomerKind.Neighbour: return "오늘의 빵이 궁금해요.";
                case CustomerKind.Reader: return "요즘 인기 있는 빵이 좋아요.";
                case CustomerKind.Foodie: return "갓 구운 빵을 먹고 싶어요.";
                default: return "용돈으로 사 먹을 거예요.";
            }
        }
        void VisitorsPage()
        {
            var who=Store.Profile(guest);
            Title("손님 수첩  ·  "+GuestName(who.kind));
            string[] labels={"출근길","이웃","독서가","학생","미식가"};
            for(int i=0;i<labels.Length;i++)
            {
                int k=i;
                Choice("Guest "+i,labels[i],(i-2)*84,47,80,()=>
                {
                    guest=k;
                    for(int j=Store.Completed;j<Store.Guests;j++)
                        if (Store.Profile(j).kind==Store.Profile(k).kind) { guest=j; break; }
                    ShowPage(Page.People);
                },Store.Profile(i).kind==who.kind ? art.mint : art.honey,16);
            }
            Art(Leaf,art.MenuPicture(who.favourite),-139,-36,96,75);
            string when=guest<Store.Completed ? "마지막 방문" :
                Store.Wanted!=Bread.None && Store.Completed==guest ? "주문 중" :
                    "개점 "+BakeryBusiness.DoorTime(guest)/1000+"초부터";
            InkAt(Leaf,when+"  ·  "+who.patienceMs/1000+"초 기다려요",16,60,2,280,24);
            InkAt(Leaf,$"선호  {Name(who.favourite)}",18,60,-26,279,25).color=LeafInk;
            InkAt(Leaf,$"주문  {Name(Store.Request(guest))}  ·  {Store.Budget(guest)}G까지",16,60,-54,278,24);
            Line(Wish(who.kind),-99,18);
        }

        static string Job(Duty duty)
        {
            switch(duty)
            {
                case Duty.Register: return "계산";
                case Duty.Serving: return "서빙";
                case Duty.Baking: return "제빵";
                case Duty.Pantry: return "재고";
                default: return "휴식";
            }
        }
        string Effect(Duty duty)
        {
            switch(duty)
            {
                case Duty.Register: return $"손님 예산에 맞춰 계산해요  ·  {Store.ClerkSales}건 판매";
                case Duty.Serving: return $"황금 시간 뒤 {Store.CarryTime/1000f:0.0}초 만에 빵을 진열해요";
                case Duty.Baking: return $"반죽 {Store.MixingTime/1000f:0.0}초  ·  부재 중 빵도 구워요";
                case Duty.Pantry: return $"마감 때 비싼 재료부터 냉장  ·  {Store.StockProtection}개분";
                default: return "1초에 피로 2점 회복  ·  쉬는 동안 급여 없음";
            }
        }
        void TeamPage()
        {
            bool closed=Store.Hours==ShopHours.Closed;
            Title("직원 수첩  ·  인건비 "+Store.Wages+"G");
            if (Store.Staff==0)
            {
                Art(Leaf,art.coats[0],-113,20,86,94);
                InkAt(Leaf,"쿠키와 일해 볼까요?",20,61,43,232,32);
                InkAt(Leaf,"본점을 넓힌 뒤 마감 화면에서\n쿠키를 고용할 수 있어요.",16,61,-5,250,57);
                Line("계산, 서빙, 제빵, 재고 중 한 가지를 맡겨요.",-52,16);
                Choice("See hiring","고용 조건 보기",0,-102,195,()=>{showFacilities=false;ShowPage(Page.Equipment);},art.mint);
                return;
            }
            for(int i=0;i<Store.Staff;i++)
            {
                int at=i;
                float x=Store.Staff==2 ? -103+206*i : 0;
                var tab=Paper(Leaf,"Worker "+i,worker==i ? art.mint : art.honey,()=>
                {
                    worker=at;
                    ShowPage(Page.Shifts);
                },x,51,199,54);
                Art(tab.transform,art.coats[i==0 ? 0 : 3],-62,0,44,40);
                InkAt(tab.transform,(i==0 ? "쿠키" : "후추")+"  ·  "+Job(Store.Role(i)),18,20,0,130,26);
            }
            var card=Store.Worker(worker);
            var role=Store.Role(worker);
            Line($"피로 {Store.Fatigue(worker)} / 100    ·    효율 {Store.Efficiency(worker)}%    ·    처리 {card.tasks}건",6,16)
                .color=Store.Fatigue(worker)>=50 ? RoseInk : LeafInk;
            Line($"근무 {card.worked/1000}초  ·  휴식 {card.breaks/1000}초  ·  5초마다 1G",-19,15);
            bool busy=Store.AtWorkWithTray(worker);
            Line(busy ? "쟁반을 내려놓고 돌아오면 바꿀 수 있어요." : Effect(role),-47,16);
            if (closed)
            {
                Line("하룻밤 쉬면 피로가 20점 줄어요.",-93);
                return;
            }
            for(int i=0;i<5;i++)
            {
                var duty=Duty.Register+i;
                var hit=Choice("Role "+duty,Job(duty),(i-2)*84,-99,79,()=>
                {
                    if (!Store.Assign(worker,duty)) return;
                    Post();
                    ShowPage(Page.Shifts);
                },role==duty ? art.mint : art.honey);
                hit.interactable=!busy && role!=duty && (duty!=Duty.Serving || Store.Runner<0 || !Store.AtWorkWithTray(Store.Runner));
            }
        }

        static string SettingName(Furniture item) => item==Furniture.Bench ? "긴 의자" :
            item==Furniture.Flowers ? "꽃병" : item==Furniture.Lamp ? "독서등" : "기본";
        void OpenDecor(int index)
        {
            seat=index;
            viewing=Store.At(seat);
            ShowPage(Page.Decor);
        }

        void DecorPage()
        {
            bool prep=Store.Hours==ShopHours.Preparing;
            var stats=BakeryBusiness.Stats(viewing);
            bool placed=Store.At(seat)==viewing;
            bool owned=Store.HasFurniture(viewing);
            int current=Store.Location(viewing);
            Title($"{seat+1}번 테이블   ·   {SettingName(Store.At(seat))} 사용 중");
            string[] icons={"cafe_table_set","park_bench","flower_bouquet","floor_lamp"};
            for(int i=0;i<4;i++)
            {
                var item=(Furniture)i;
                var tab=Paper(Leaf,"Setting "+item,viewing==item ? art.mint : art.honey,
                    ()=>{viewing=item;ShowPage(Page.Decor);},(i-1.5f)*105,46,100,65);
                Art(tab.transform,art.Tool(icons[i]),0,12,43,29);
                InkAt(tab.transform,SettingName(item),15,0,-13,88,19);
            }
            Line($"{stats.seats}인석  ·  체류 {stats.staySeconds}초  ·  최대 {stats.turns}회전 ({stats.Capacity}명)",-5,17);
            Line($"만족도 +{stats.happiness}점    ·    한 접시마다 팁 +{stats.tip}G",-31,16).color=LeafInk;
            string detail=!prep ? "가구는 개점 전에 옮길 수 있어요." :
                !owned ? $"가진 돈 {Gold(Store.Cash)}G  ·  구입 후 배치하면 적용돼요." :
                current>=0 && !placed ? $"{current+1}번 테이블에서 이쪽으로 옮겨요." :
                placed ? $"전체 {Store.Seats}석  ·  오늘 최대 {Store.SeatLimit}명까지 받아요." :
                "쓰던 가구는 창고에 보관해요.";
            Line(detail,-56,15);
            Choice("Next table",Store.Tables==1 ? "창가석 보기" : "다음 테이블",-103,-103,174,()=>
            {
                if (Store.Tables==1) VisitTable(0);
                else OpenDecor((seat+1)%Store.Tables);
            },art.mint);
            string label=placed ? "사용 중" : owned ? "여기에 배치" : stats.cost+"G 구입";
            var fit=Choice("Place furniture",label,96,-103,177,()=>
            {
                if (!(owned ? Store.PlaceFurniture(seat,viewing) : Store.BuyFurniture(viewing))) return;
                Post(1.45f);
                ShowPage(Page.Decor);
            });
            fit.interactable=prep && !placed && (owned || stats.cost<=Store.Cash);
        }
    }
}
