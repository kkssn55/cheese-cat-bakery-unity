using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace CheeseCat.Atelier
{
    // The morning desk and everything on the calendar: what is special today, what is coming,
    // how the season stands and how it ended.
    public sealed partial class ShopHud
    {
        static readonly string[] WeekDays={"월","화","수","목","금","토","일"};
        static string WeekDay(int day) => WeekDays[BakeryBusiness.WeekDayOn(day)-1];
        static int DateOf(int day) => 1+(day-1)%BakeryBusiness.SeasonDays;
        static string Rank(int grade) => grade==BakeryBusiness.GradeS ? "S" : grade==BakeryBusiness.GradeA ? "A" :
            grade==BakeryBusiness.GradeB ? "B" : "C";
        // The particle after a name: 식빵이, 바게트가.
        static string Subject(string name)
        {
            int last=name[name.Length-1]-'가';
            return name+(last>=0 && last<11172 && last%28!=0 ? "이" : "가");
        }
        bool SeasonOver => Store.Hours==ShopHours.Closed && Store.RentDay && Store.SeasonBook.grade>0;

        // The day a new shop, or an older one after its update, gets its calendar.
        int CalendarDay
        {
            get
            {
                int day=Store.Day;
                while (!Store.SeasonedOn(day)) day++;
                return day;
            }
        }

        // One thing worth knowing this morning. Only a note that can be acted on is a button.
        int notes;
        void Note(Sprite icon,string head,string detail,bool alarm=false,string id=null,UnityAction act=null,bool ready=true)
        {
            if (notes>3) return;
            float x=notes%2==0 ? -105 : 105, y=notes<2 ? 53 : -2;
            notes++;
            var parent=Leaf;
            if (id!=null)
            {
                var button=Paper(Leaf,id,art.honey,act,x,y,203,52);
                button.interactable=ready;
                parent=button.transform;
                x=y=0;
            }
            Art(parent,icon,x-76,y+1,38,36);
            InkAt(parent,head,16,x+30,y+10,154,21,TextAnchor.MiddleLeft).color=alarm ? RoseInk : Ink;
            InkAt(parent,detail,14,x+30,y-10,154,19,TextAnchor.MiddleLeft).color=id!=null ? Ink : LeafInk;
        }

        bool PartyWaits => Store.Hours==ShopHours.Preparing && Store.PartyOffered && Store.PartyState==PartyOrder.None;
        bool CalendarOpens => Store.Hours==ShopHours.Preparing && Store.Seasoned && !Store.SeasonedOn(Store.Day-1);
        bool RentTonight => Store.Hours==ShopHours.Preparing && Store.RentDay && !Store.RentWaived;
        void OpenDesk()
        {
            if (Store.Hours==ShopHours.Closed) ShowPage(Page.Summary);
            // Same order as the line on the counter: what it announces is what opens.
            else if (Store.Expiring>0 && page==Page.Floor && !Store.OvenTrouble && !PartyWaits &&
                !CalendarOpens && !RentTonight) OpenSupplies();
            else ShowPage(Page.Desk);
        }

        void DeskPage()
        {
            bool prep=Store.Hours==ShopHours.Preparing;
            Title($"{Store.Day}일차 {WeekDay(Store.Day)}요일, {Weather}");
            Notes(prep);
            if (!HasDock) { DeskTiles(); return; }

            bool season=Store.Seasoned;
            int stocked=Store.TotalPacks+Store.OnDisplay+Store.InProgress, wanted=Store.Guests-Store.Completed+
                (Store.PartyState==PartyOrder.Booked ? BakeryBusiness.PartySize-1 : 0);
            void Gauge(string label,string value,float x,float w,float part,Color bar,bool alarm)
            {
                Row(label,value,x-w*.5f,x+w*.5f,-44,16,alarm ? RoseInk : LeafInk,14);
                Meter(Leaf,x,-60,w,10,part,bar);
            }
            float side=season ? 145 : 109, wide=season ? 122 : 194;
            bool poor=Store.Reputation<40, short_=stocked<wanted;
            Gauge("평판",Store.Reputation.ToString(),-side,wide,Store.Reputation*.01f,poor ? BarRose : BarLeaf,poor);
            Gauge(prep ? "재료 준비" : "빵과 재료",$"{Math.Min(stocked,wanted)}/{wanted}개",season ? 0 : side,season ? 132 : wide,
                Part(stocked,wanted),short_ ? BarRose : BarLeaf,false);
            if (season)
            {
                if (Store.Arrears>0)
                    Gauge("밀린 임대료",Count(Store.Arrears)+"G",side,wide,Part(Store.RentPurse,Store.Arrears),BarRose,true);
                else if (Store.RentWaived)
                    Gauge("이번 시즌",Store.RentIn==0 ? "오늘 끝" : Store.RentIn+"일 남음",side,wide,Part(Store.SeasonDay,30),BarHoney,false);
                else
                    Gauge("임대료",Store.RentIn==0 ? "오늘" : Store.RentIn+"일 남음",side,wide,Part(Store.SeasonDay,30),BarHoney,Store.RentIn==0);
            }

            if (season)
            {
                float w=prep ? 120 : 203;
                Choice("Calendar","이번 주",prep ? -146 : -105,-101,w,()=>{ laterWeek=false; ShowPage(Page.Calendar); },art.mint,17,50);
                Choice("Season book","시즌 장부",prep ? -21 : 105,-101,w,()=>ShowPage(Page.Season),art.mint,17,50);
            }
            if (prep) Choice("Next step","가격 정하기",season ? 127 : 0,-101,season ? 166 : 413,OpenPrices,null,17,50);
            else if (!season)
            {
                Stat("손님",Store.Customers+"명",-140,-88,130,18,LeafInk);
                Stat("매출",Count(Store.Sales)+"G",0,-88,130,18,LeafInk);
                Stat("이익",Gain(Store.Profit)+"G",140,-88,130,18,Money(Store.Profit));
            }
        }

        void Notes(bool prep)
        {
            notes=0;
            if (CalendarOpens)
                Note(art.Tool("calendar"),"달력이 열렸어요","특가와 단체 주문을 봐요",false,"See calendar",()=>{ laterWeek=false; ShowPage(Page.Calendar); });
            if (Store.OvenTrouble)
                Note(art.Tool("gear"),"오븐 고치기 "+Store.RepairFee+"G","지금은 30% 느리게 구워요",false,"Repair oven",()=>
                {
                    if (!Store.Repair()) return;
                    Post(1.5f);
                    ShowPage(Page.Desk);
                },Store.CanRepair);
            if (Store.PartyOffered)
            {
                string order=Name(Store.PartyBread)+$" {BakeryBusiness.PartySize}개";
                bool booked=Store.PartyState==PartyOrder.Booked;
                if (prep)
                    Note(art.Tool("gift"),booked ? "단체 주문 취소하기" : "단체 주문 받기",
                        booked ? "6번째 손님, "+order : order+"에 "+BakeryBusiness.PartySize*Store.Price(Store.PartyBread)+"G",false,"Book party",()=>
                        {
                            if (!Store.BookParty(!booked)) return;
                            Post(booked ? .9f : 1.5f);
                            ShowPage(Page.Desk);
                        });
                else if (Store.PartyState!=PartyOrder.None)
                    Note(art.Tool("gift"),booked ? "단체 주문 예약" : Store.PartyState==PartyOrder.Served ? "단체 주문 완료" : "단체 주문 실패",
                        booked ? "6번째 손님, "+order : Store.PartyState==PartyOrder.Served ? "마감하면 평판 +2점" : "마감하면 평판 -2점",
                        Store.PartyState==PartyOrder.Failed);
            }
            if (Store.CriticDay)
                Note(art.Tool("search"),Store.TodaysVerdict==Verdict.None ? "오늘 비평가가 와요" : "비평가가 다녀갔어요",
                    Store.TodaysVerdict==Verdict.None ? "5번째 손님, 황금빵을!" : Store.TodaysVerdict==Verdict.Praise ? "호평! 마감하면 평판 +5점" :
                    Store.TodaysVerdict==Verdict.Fair ? "무난한 평가였어요" : "혹평, 마감하면 평판 -5점",Store.TodaysVerdict==Verdict.Poor);
            if (Store.Arrears>0)
                Note(art.Tool("home"),"임대료 "+Count(Store.Arrears)+"G 밀림","마감 때 갚아야 확장해요",true);
            else if (Store.Seasoned && !Store.RentWaived && Store.RentIn<=3)
                Note(art.Tool("home"),Store.RentIn==0 ? "오늘 임대료를 내요" : "임대료 "+Store.RentIn+"일 전",
                    Store.RentGap>0 ? "마감까지 "+Count(Store.RentGap)+"G 더 모아요" : "마감 때 "+Store.Rent+"G를 내요",Store.RentGap>0);
            if (Store.MarketSlot>=0)
            {
                string goods=SupplyName(Store.MarketSlot);
                bool dear=Store.MarketDelta>0;
                Note(SupplyIcon(Store.MarketSlot),goods+(dear ? " 값 오름" : " 할인"),
                    dear ? $"오늘은 한 개 {Store.UnitPrice(Store.MarketSlot)}G" :
                    Store.MarketLeft==0 ? "할인 물량을 다 샀어요" : $"한 개 {Store.UnitPrice(Store.MarketSlot)}G, {Store.MarketLeft}개까지",dear);
            }
            if (Store.Weekend) Note(art.Tool("bag"),"주말 손님","평소보다 20% 더 써요");
            switch (Store.Event)
            {
                case LocalEvent.Picnic: Note(art.MenuPicture(Store.EventBread),"소풍 손님 3명",Name(Store.EventBread)+" 20% 비싸도 돼요"); break;
                case LocalEvent.Dairy: Note(art.Tool("milk"),"목장 직송","우유 10개까지 3G씩 환급"); break;
                case LocalEvent.Fair: Note(art.MenuPicture(Store.EventBread),"축제 손님 3명","오늘의 빵에 20% 더 써요"); break;
                case LocalEvent.AfterSchool: Note(art.MenuPicture(Bread.Croissant),"하굣길 손님 3명","버터롤을 72G까지 사요"); break;
                default: Note(art.MenuPicture(Store.EventBread),"산책 손님 3명",Name(Store.EventBread)+" 사면 만족 +5점"); break;
            }
            Note(art.MenuPicture(Store.Trend),"오늘은 "+Subject(Name(Store.Trend))+" 인기",Store.Goal(1) ? "인기 빵 목표를 채웠어요" :
                Store.Demand(Store.Trend)+"개 찾아요, 2개 팔면 목표");
            if (Store.Seasoned && !Store.CriticDay)
            {
                int wait=(10-Store.SeasonDay%10)%10;
                Note(art.Tool("search"),"비평가 방문 "+wait+"일 전","황금빵을 준비해요");
            }
            Note(art.heart,"단골 "+Store.Regulars+"명",Store.Regulars<4 ? "목표 셋을 채우면 늘어요" : "매일 네 명이 찾아와요");
            if (!Store.Seasoned) Note(art.Tool("calendar"),CalendarDay+"일차에 달력 공개","특가와 단체 주문이 생겨요");
        }

        // A screen too low for the tabs keeps the same doors as tiles.
        void DeskTiles()
        {
            int columns=Store.Seasoned ? 4 : 3, at=0;
            float step=423f/columns;
            void Tab(string id,string title,UnityAction show)
            {
                Choice(id,title,(at%columns-(columns-1)*.5f)*step,-46-57*(at/columns),step-5,show,at<columns ? art.mint : art.honey,16);
                at++;
            }
            Tab("Supplies","재료 창고",OpenSupplies);
            Tab("Owners menu","가격 조정",OpenPrices);
            Tab("Visitors","손님 수첩",OpenVisitors);
            Tab("Furnish","좌석 꾸미기",()=>OpenDecor(0));
            Tab("Team","직원 배치",()=>{ worker=0; ShowPage(Page.Shifts); });
            Tab("Milestones","성장 목표",OpenProgress);
            if (!Store.Seasoned) return;
            Tab("Calendar","이번 주",()=>{ laterWeek=false; ShowPage(Page.Calendar); });
            Tab("Season book","시즌 장부",()=>ShowPage(Page.Season));
        }

        bool laterWeek;
        bool RentAsked(int day) => Store.RentOn(day) && !(Store.RentWaived && day-Store.Day<=Store.RentIn);

        void CalendarPage()
        {
            Title($"{Store.Season}시즌 {Store.SeasonDay}일째, {WeekDay(Store.Day)}요일");
            int monday=Store.Day-BakeryBusiness.WeekDayOn(Store.Day)+1+(laterWeek ? 7 : 0);
            for (int i=0;i<7;i++)
            {
                int day=monday+i;
                bool today=day==Store.Day, past=day<Store.Day;
                var card=Slice(Leaf,"Day card",today ? tabChosen : tabPaper,(i-3)*59.4f,today ? 44 : 40,56.5f,today ? 90 : 82,50,Color.white).transform;
                InkAt(card,WeekDay(day)+" "+DateOf(day),16,0,today ? 24 : 20,46,21).color=today ? LeafInk : Ink;
                if (past)
                {
                    Art(card,Seal("closed"),0,-2,30,27);
                    long made=0;
                    bool known=false;
                    for (int d=0;d<BakeryBusiness.TrailDays;d++)
                        if (Store.Trail(d).day==day) { made=Store.Trail(d).profit; known=true; }
                    InkAt(card,known ? Gain(made) : "영업 끝",13,0,-27,50,17).color=known ? Money(made) : Ink;
                    continue;
                }
                var icons=new List<Sprite>();
                string word=null;
                bool alarm=false;
                void Mark(bool here,Sprite icon,string label,bool rose=false)
                {
                    if (!here) return;
                    if (icons.Count<2) icons.Add(icon);
                    if (word==null) { word=label; alarm=rose; }
                }
                int stall=Store.MarketSlotOn(day);
                Mark(RentAsked(day),art.Tool("home"),"임대료",true);
                Mark(Store.CriticOn(day),art.Tool("search"),"비평가");
                Mark(Store.PartyOn(day),art.Tool("gift"),"단체");
                if (stall>=0) Mark(true,SupplyIcon(stall),BakeryBusiness.MarketDeltaOn(day)<0 ? "할인" : "인상",BakeryBusiness.MarketDeltaOn(day)>0);
                Mark(Store.WeekendOn(day),art.Tool("bag"),"주말");
                for (int k=0;k<icons.Count;k++)
                    Art(card,icons[k],icons.Count==1 ? 0 : k*24-12,-2,icons.Count==1 ? 28 : 22,icons.Count==1 ? 26 : 22);
                InkAt(card,word ?? "평일",14,0,-27,48,18).color=word==null ? Ink : alarm ? RoseInk : LeafInk;
            }

            void Wait(int row,Sprite icon,string label,int days,int every,string due,Color bar,bool alarm)
            {
                float y=-18-22.5f*row;
                Art(Leaf,icon,-196,y,21,21);
                InkAt(Leaf,label,16,-128,y,104,21,TextAnchor.MiddleLeft);
                Meter(Leaf,18,y,170,11,1-(float)days/every,bar);
                InkAt(Leaf,days==0 ? due : days+"일 남음",16,162,y,104,21,TextAnchor.MiddleRight).color=alarm ? RoseInk : days==0 ? LeafInk : Ink;
            }
            int party=0;
            while (!Store.PartyOn(Store.Day+party)) party++;
            Wait(0,art.Tool("search"),"비평가 방문",(10-Store.SeasonDay%10)%10,10,Store.TodaysVerdict==Verdict.None ? "오늘 와요" : "다녀갔어요",BarLeaf,false);
            Wait(1,art.Tool("gift"),"단체 주문",party,5,PartyWaits ? "오늘 받아요" : Store.PartyState==PartyOrder.Booked ? "오늘 와요" :
                Store.PartyState==PartyOrder.Served ? "완료" : Store.PartyState==PartyOrder.Failed ? "실패" : "안 받았어요",BarLeaf,false);
            if (Store.RentWaived) Wait(2,art.Tool("home"),"시즌 마감",Store.RentIn,30,"오늘",BarHoney,false);
            else Wait(2,art.Tool("home"),"임대료 "+Store.Rent+"G",Store.RentIn,30,"오늘 마감 때",BarHoney,Store.RentIn<=3 && Store.RentGap>0);
            Choice("Other week",laterWeek ? "이번 주 보기" : "다음 주 보기",-105,-104,203,()=>
            {
                laterWeek=!laterWeek;
                ShowPage(Page.Calendar);
            },art.mint,17,50);
            Choice("Season book","시즌 장부",105,-104,203,()=>ShowPage(Page.Season),art.mint,17,50);
        }

        // The grade this season is heading for, and how far away the next one is.
        const float TopOfBar=BakeryBusiness.RentsForS/.9f;
        void SeasonPage()
        {
            bool closed=Store.Hours==ShopHours.Closed;
            var book=Store.SeasonBook;
            Title($"{Store.Season}시즌 {Store.SeasonDay}/30일"+(Store.Endless ? ", 무한 모드" : ""));
            Art(Leaf,art.Tool("levelup"),-149,26,128,113);
            InkAt(Leaf,Rank(Store.Grade),28,-149,32,42,35).color=LeafInk;
            InkAt(Leaf,SeasonOver ? Rank(Store.Grade)+"등급으로 마감" : "이대로면 "+Rank(Store.Grade)+"등급",16,-149,-46,128,22);

            void Goal(string label,string value,float y,float part,float a,float s,bool alarm)
            {
                Row(label,value,-80,212,y,17,alarm ? RoseInk : LeafInk,15);
                Meter(Leaf,66,y-33,292,12,part,alarm ? BarRose : BarLeaf);
                void Pin(float at,string grade)
                {
                    float x=-76.3f+284.6f*at;
                    Art(Leaf,art.Tool("pin_star"),x,y-21,13,15);
                    InkAt(Leaf,grade,14,x+15,y-19,14,18);
                }
                Pin(a,"A");
                Pin(s,"S");
            }
            // Today counts as well: the season is closed with it tonight.
            long net=Store.SeasonNet+(closed ? 0 : Store.Profit);
            Goal("평판",Store.Reputation.ToString(),70,Store.Reputation*.01f,.7f,.9f,Store.Reputation<40);
            Goal(Store.RentWaived ? "시즌 이익" : "임대료 뺀 이익",Count(net)+"G",14,net/(Store.Rent*TopOfBar),
                BakeryBusiness.RentsForA/TopOfBar,.9f,net<0);
            Art(Leaf,art.Tool("search"),-68,-42,22,22);
            Row("비평가 호평",book.praise>0 ? book.praise+"번 받았어요" : PraiseTonight ? "오늘 받았어요" : "S등급에 1번 필요해요",-52,212,-42,15,
                book.praise>0 || PraiseTonight ? LeafInk : Ink,15);

            int today=closed ? 0 : 1;
            Stat("시즌 매출",Count(book.sales+today*Store.Sales)+"G",-157.5f,-73,100,18,LeafInk);
            Stat("손님",Count(book.guests+today*Store.Customers)+"명",-52.5f,-73,100,18,LeafInk);
            Stat("하루 최고",Count(Math.Max(book.best,Store.Sales))+"G",52.5f,-73,100,18,LeafInk);
            if (Store.Arrears>0) Stat("밀린 임대료",Count(Store.Arrears)+"G",157.5f,-73,100,18,RoseInk);
            else if (Store.RentWaived) Stat("임대료","면제",157.5f,-73,100,18,LeafInk);
            else Stat("임대료",closed && Store.RentDay ? "완납" : Store.RentIn==0 ? "오늘 마감" : Store.RentIn+"일 남음",157.5f,-73,100,18,
                !(closed && Store.RentDay) && Store.RentIn<=3 && Store.RentGap>0 ? RoseInk : LeafInk);
            InkAt(Leaf,NextGrade(net),14,0,-116,400,19);
        }

        // The critic's word is out before the book is closed.
        bool PraiseTonight => Store.Hours==ShopHours.Open && Store.CriticDay && Store.TodaysVerdict==Verdict.Praise;
        string NextGrade(long net)
        {
            if (Store.Arrears>0) return SeasonOver ? "임대료가 밀려 C등급으로 마쳤어요." : "밀린 임대료를 다 갚으면 등급이 다시 올라요.";
            int grade=Store.Grade;
            if (grade==BakeryBusiness.GradeS) return SeasonOver ? "최고 등급으로 마쳤어요!" : "이대로 마치면 최고 등급이에요!";
            bool top=grade==BakeryBusiness.GradeA;
            int reputation=(top ? 90 : 70)-Store.Reputation;
            long profit=(long)(top ? BakeryBusiness.RentsForS : BakeryBusiness.RentsForA)*Store.Rent-net;
            var missing=new List<string>();
            if (reputation>0) missing.Add("평판 "+reputation+"점");
            if (profit>0) missing.Add("이익 "+Count(profit)+"G");
            if (top && Store.SeasonBook.praise==0 && !PraiseTonight) missing.Add("비평가 호평 1번");
            if (missing.Count==0) return "이대로 마감하면 "+(top ? "S" : "A")+"등급이에요!";
            return string.Join(", ",missing)+(SeasonOver ? " 차이로 " : " 더 모으면 ")+(top ? "S" : "A")+(SeasonOver ? "등급을 놓쳤어요." : "등급이에요.");
        }

        // The thirtieth evening. The next season costs more rent and starts a clean book.
        void EndingPage()
        {
            var book=Store.SeasonBook;
            InkAt(Leaf,Store.Season+"시즌 결산",23,0,129,336,37);
            Art(Leaf,art.Tool("levelup"),-112,20,212,192);
            InkAt(Leaf,Rank(book.grade),44,-112,32,66,56).color=LeafInk;
            int row=0;
            void Result(string label,string value,Color tint) => Row(label,value,1,207,93-24*row++,18,tint,15);
            Result("시즌 매출",Count(book.sales)+"G",LeafInk);
            Result("이익",Gain(book.profit)+"G",Money(book.profit));
            Result("임대료",Store.RentWaived ? "면제" : Store.Arrears>0 ? Count(Store.Arrears)+"G 밀림" : Store.Rent+"G 완납",
                Store.Arrears>0 ? RoseInk : LeafInk);
            Result("손님",Count(book.guests)+"명",Ink);
            Result("비평가 호평",book.praise+"번",Ink);
            Result("평판",Store.Reputation.ToString(),Ink);
            Art(Leaf,Seal("bow"),44,-59,40,36);
            InkAt(Leaf,"최고 기록 "+Rank(Store.Career.bestGrade)+"등급",17,136,-59,136,23,TextAnchor.MiddleLeft).color=LeafInk;
            InkAt(Leaf,Store.Arrears>0 ? "임대료가 밀렸어요. 갚으면 다시 확장할 수 있어요." :
                book.grade==BakeryBusiness.GradeS ? "온 동네가 줄을 서는 빵집이 됐어요!" :
                book.grade==BakeryBusiness.GradeA ? "손님도 장부도 든든한 시즌이었어요." : NextGrade(Store.SeasonNet),16,0,-90,413,24);
            // The rewards and the one refit of this evening are still on the receipt.
            Choice("Back to receipt","정산으로",-138,-130,136,BackPage,art.mint,17,50);
            Choice("Tomorrow",(Store.Endless ? "" : "무한 모드로 ")+(Store.Season+1)+"시즌 시작",74,-130,266,NextDay,null,18,50);
        }
    }
}
