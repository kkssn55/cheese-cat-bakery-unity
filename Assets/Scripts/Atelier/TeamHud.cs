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
        // Five types of guest. The look says who someone is, the type what they expect.
        static string PatronName(Patron kind)
        {
            switch(kind)
            {
                case Patron.Regular: return "단골";
                case Patron.Vip: return "VIP";
                case Patron.Picky: return "까다로운 손님";
                case Patron.Party: return "단체 손님";
                default: return "일반 손님";
            }
        }
        Sprite PatronIcon(Patron kind) => kind==Patron.Regular ? art.heart : art.Tool(kind==Patron.Vip ? "star" :
            kind==Patron.Picky ? "search" : kind==Patron.Party ? "gift" : "tabby_cat_grey");
        string PatronWish(int visit,Patron patron,CustomerKind kind)
        {
            switch(patron)
            {
                case Patron.Regular: return Store.Request(visit)==Store.Featured.Id ? "간판에 적힌 빵으로 주세요." : "요즘 인기인 빵으로 주세요.";
                case Patron.Vip: return "값보다 맛과 분위기를 봐요.";
                case Patron.Picky: return Store.CriticDay ? "황금빵으로 평가할게요." : "황금빵이 아니면 실망해요.";
                case Patron.Party: return "같은 빵 셋을 한꺼번에요.";
                default: return Wish(kind);
            }
        }

        void VisitorsPage()
        {
            var who=Store.Profile(guest);
            var patron=Store.PatronAt(guest);
            Title("손님 수첩");
            string[] labels={"출근길","이웃","독서가","학생","미식가"};
            for(int i=0;i<labels.Length;i++)
            {
                int k=i;
                Choice("Guest "+i,labels[i],(i-2)*84,49,80,()=>
                {
                    guest=k;
                    for(int j=Store.Completed;j<Store.Guests;j++)
                        if (!Store.Gone(j) && Store.Profile(j).kind==Store.Profile(k).kind) { guest=j; break; }
                    ShowPage(Page.People);
                },Store.Profile(i).kind==who.kind ? art.mint : art.honey,16);
            }
            Art(Leaf,art.MenuPicture(Store.Request(guest)),-155,-17,92,74);
            InkAt(Leaf,"주문 "+Name(Store.Request(guest)),15,-155,-65,118,21);
            Art(Leaf,PatronIcon(patron),-78,4,24,24);
            InkAt(Leaf,patron==Patron.Picky && Store.CriticDay ? "비평가" : PatronName(patron),17,8,4,136,23,TextAnchor.MiddleLeft);
            InkAt(Leaf,"예산 "+Store.Budget(guest)+"G",17,150,4,124,23,TextAnchor.MiddleRight).color=LeafInk;
            InkAt(Leaf,"기다림",14,-60,-20,62,20,TextAnchor.MiddleLeft);
            Meter(Leaf,45,-20,150,11,who.patienceMs/36000f,who.patienceMs<15000 ? BarRose : BarHoney);
            InkAt(Leaf,who.patienceMs/1000+"초",16,176,-20,72,21,TextAnchor.MiddleRight);
            InkAt(Leaf,"오는 때",14,-60,-43,62,20,TextAnchor.MiddleLeft);
            InkAt(Leaf,Store.Gone(guest) ? "줄에서 기다리다 갔어요" : guest<Store.Completed ? "다녀갔어요" : Store.Wanted!=Bread.None && Store.Completed==guest ? "지금 주문 중" :
                (BakeryBusiness.DoorTime(guest)==0 ? "문 열자마자" : $"개점 {BakeryBusiness.DoorTime(guest)/1000}초 뒤")+$", {guest+1}번째",16,93,-43,238,21,TextAnchor.MiddleRight);
            InkAt(Leaf,"좋아하는 빵",14,-52,-66,78,20,TextAnchor.MiddleLeft);
            InkAt(Leaf,Name(who.favourite),16,120,-66,184,21,TextAnchor.MiddleRight);
            InkAt(Leaf,PatronWish(guest,patron,who.kind),16,-86,-104,248,22,TextAnchor.MiddleLeft);
            Choice("Patron types","손님 유형",134,-103,152,()=>ShowPage(Page.Patrons),art.mint,16,50);
        }

        void PatronsPage()
        {
            Title("손님 유형");
            Slice(Leaf,"Table head",totalPaper,0,67,424,30,30,Color.white);
            InkAt(Leaf,"유형",14,-114,62,130,18,TextAnchor.MiddleLeft);
            InkAt(Leaf,"오늘",14,-20,62,52,18,TextAnchor.MiddleRight);
            InkAt(Leaf,"예산",14,58,62,92,18,TextAnchor.MiddleRight);
            InkAt(Leaf,"바라는 것",14,133,62,108,18,TextAnchor.MiddleRight);
            // Weekend visitors carry a fifth more, whoever they are.
            string[] budget=!Store.Seasoned ? new[]{"제각각","제각각","20% 더","정가","20% 더"} :
                Store.Weekend ? new[]{"평소+20%","정가 이상","40% 더","20% 더","40% 더"} : new[]{"제각각","정가 이상","20% 더","정가","20% 더"};
            // The fourth regular comes for the popular loaf.
            string[] wish={"저마다 달라요",Store.Regulars>3 ? "오늘, 인기 빵" : "오늘의 빵","만족 85점","황금빵만","같은 빵 3개"};
            for(int i=0;i<5;i++)
            {
                var kind=(Patron)i;
                int count=Store.Seasoned ? Store.PatronCount(kind) :
                    kind==Patron.Regular ? Store.Regulars : kind==Patron.Casual ? Store.Guests-Store.Regulars : 0;
                float y=36-26*i;
                Art(Leaf,PatronIcon(kind),-195,y,24,24);
                InkAt(Leaf,kind==Patron.Picky && Store.CriticDay ? "비평가" : PatronName(kind),16,-114,y,130,21,TextAnchor.MiddleLeft);
                InkAt(Leaf,count+(kind==Patron.Party ? "팀" : "명"),16,-20,y,52,21,TextAnchor.MiddleRight).color=count>0 ? LeafInk : Ink;
                InkAt(Leaf,budget[i],16,58,y,92,21,TextAnchor.MiddleRight).color=LeafInk;
                InkAt(Leaf,wish[i],16,150,y,92,21,TextAnchor.MiddleRight);
            }
            if (!Store.Seasoned)
            {
                Line("VIP, 까다로운 손님, 단체 주문은 "+CalendarDay+"일차부터 와요.",-107,15);
                return;
            }
            InkAt(Leaf,"단골은 목표 셋을 채우면 한 명씩 늘어요. 최대 네 명",14,0,-97,405,20);
            InkAt(Leaf,"평판 60과 80에서 VIP가 한 명씩 늘어요.",14,0,-117,360,18);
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
                case Duty.Register: return (Store.Seasoned ? "한 단계까지 깎아서 계산해요. 오늘 " : "손님 예산에 맞춰 계산해요. 오늘 ")+Store.ClerkSales+"건";
                case Duty.Serving: return $"황금 시간 뒤 {Store.CarryTime/1000f:0.0}초 만에 빵을 진열해요";
                case Duty.Baking: return $"반죽 {Store.MixingTime/1000f:0.0}초, 가게를 비워도 구워요";
                case Duty.Pantry: return $"일한 20초마다 비싼 재료 하나를 냉장해요. 지금 {Store.StockProtection}개";
                default: return "1초에 피로 2점 회복, 쉬는 동안 급여 없음";
            }
        }
        void TeamPage()
        {
            bool closed=Store.Hours==ShopHours.Closed;
            Title("직원 수첩");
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
                int at=i, tired=Store.Fatigue(i);
                float x=Store.Staff==2 ? -105+210*i : 0;
                var tab=Paper(Leaf,"Worker "+i,worker==i ? art.mint : art.honey,()=>
                {
                    worker=at;
                    ShowPage(Page.Shifts);
                },x,46,203,62);
                Art(tab.transform,art.coats[i==0 ? 0 : 3],-74,1,48,46);
                InkAt(tab.transform,(i==0 ? "쿠키" : "후추")+", "+Job(Store.Role(i)),18,24,14,136,24,TextAnchor.MiddleLeft);
                InkAt(tab.transform,"피로",14,-31,-12,28,18,TextAnchor.MiddleLeft);
                Meter(tab.transform,23,-12,68,10,tired*.01f,tired>=50 ? BarRose : BarLeaf);
                InkAt(tab.transform,tired.ToString(),16,77,-12,30,20,TextAnchor.MiddleRight).color=tired>=50 ? RoseInk : Ink;
            }
            var card=Store.Worker(worker);
            var role=Store.Role(worker);
            int speed=Store.Efficiency(worker);
            Stat("효율",speed+"%",-157.5f,3,96,20,speed<100 ? RoseInk : LeafInk);
            Stat("처리",card.tasks+"건",-52.5f,3,96,20,LeafInk);
            Stat("근무",card.worked/1000+"초",52.5f,3,96,20,LeafInk);
            Stat(Store.Staff>1 ? "둘의 급여" : "급여",Store.Wages+"G",157.5f,3,96,20,Ink);
            bool busy=Store.AtWorkWithTray(worker);
            Line(busy ? "쟁반을 내려놓고 돌아오면 바꿀 수 있어요." :
                speed<100 && role!=Duty.Rest && !closed ? "지쳐서 느려졌어요. 휴식을 맡기면 회복해요." : Effect(role),-50,16)
                .color=speed<100 && role!=Duty.Rest && !closed ? RoseInk : LeafInk;
            if (closed)
            {
                Line("하룻밤 쉬면 피로가 20점 줄어요.",-93);
                return;
            }
            for(int i=0;i<5;i++)
            {
                var duty=Duty.Register+i;
                var hit=Choice("Role "+duty,Job(duty),(i-2)*84,-101,80,()=>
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
            Title($"{seat+1}번 테이블, {SettingName(Store.At(seat))} 사용 중");
            string[] icons={"cafe_table_set","park_bench","flower_bouquet","floor_lamp"};
            for(int i=0;i<4;i++)
            {
                var item=(Furniture)i;
                var tab=Paper(Leaf,"Setting "+item,viewing==item ? art.mint : art.honey,
                    ()=>{viewing=item;ShowPage(Page.Decor);},(i-1.5f)*105,46,100,64);
                Art(tab.transform,art.Tool(icons[i]),0,11,46,30);
                if (Store.At(seat)==item) Art(tab.transform,art.Tool("check"),-37,20,19,19);
                InkAt(tab.transform,SettingName(item),15,0,-14,88,20);
            }
            Stat("자리",stats.seats+"석",-157.5f,1,96,20,LeafInk);
            Stat("만족도","+"+stats.happiness+"점",-52.5f,1,96,20,LeafInk);
            Stat("접시 팁","+"+stats.tip+"G",52.5f,1,96,20,LeafInk);
            bool season=Store.Seasoned;
            if (season && viewing==Furniture.Bench) Stat("인내심","+4초",157.5f,1,96,20,LeafInk);
            else if (season && viewing==Furniture.Lamp) Stat("계산 속도","+40%",157.5f,1,96,20,LeafInk);
            else Stat("하루 손님",stats.Capacity+"명",157.5f,1,96,20,LeafInk);

            int set=0;
            for (var item=Furniture.Bench;item<=Furniture.Lamp;item++)
            {
                bool here=Store.Location(item)>=0;
                if (here) set++;
                var piece=Art(Leaf,art.Tool(icons[(int)item]),-148+30*((int)item-1),-51,26,24);
                if (!here) piece.color=Faded;
            }
            InkAt(Leaf,"세트 "+set+"/3",15,-190,-51,48,20,TextAnchor.MiddleLeft).name="Set count";
            InkAt(Leaf,!prep ? "가구는 개점 전에 옮길 수 있어요." : !season ? CalendarDay+"일차부터 세 가구의 세트 효과가 생겨요." :
                set>=3 ? "접시마다 +10G, 인내심 +2초, 계산 +20%" : set==2 ? "접시마다 +4G. 하나 더 놓으면 +10G" :
                "두 가구를 놓으면 접시마다 +4G",15,71,-51,272,21,TextAnchor.MiddleLeft).color=set>1 && prep && season ? LeafInk : Ink;

            Choice("Next table",Store.Tables==1 ? "창가석" : "다음 자리",-159,-101,100,()=>
            {
                if (Store.Tables==1) VisitTable(0);
                else OpenDecor((seat+1)%Store.Tables);
            },art.mint,16,50);
            Choice("Equipment","설비",-65,-101,78,()=>{ showFacilities=true; ShowPage(Page.Equipment); },art.mint,16,50);
            Choice("Visit shops","지점",18,-101,78,()=>ShowPage(Page.Network),art.mint,16,50);
            string label=placed ? "사용 중" : owned ? current>=0 ? $"{current+1}번에서 옮기기" : "여기에 배치" : stats.cost+"G 구입";
            var fit=Choice("Place furniture",label,137,-101,150,()=>
            {
                if (!(owned ? Store.PlaceFurniture(seat,viewing) : Store.BuyFurniture(viewing))) return;
                Post(1.45f);
                ShowPage(Page.Decor);
            },null,17,50);
            fit.interactable=prep && !placed && (owned || stats.cost<=Store.Cash);
        }
    }
}
