using System;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        string EventName
        {
            get
            {
                switch(Store.Event)
                {
                    case LocalEvent.Picnic: return "소풍 단체";
                    case LocalEvent.Dairy: return "목장 직송";
                    case LocalEvent.Fair: return "동네 축제";
                    case LocalEvent.AfterSchool: return "하굣길";
                    default: return "산책 모임";
                }
            }
        }

        string EventForecast()
        {
            string bread=Name(Store.EventBread);
            switch(Store.Event)
            {
                case LocalEvent.Picnic: return "소풍 손님 3명 · "+bread+" 20% 올려도 사요";
                case LocalEvent.Dairy: return "마감 때 우유 개당 3G 환급 · 오늘 "+Store.MilkOrdered+"/10개";
                case LocalEvent.Fair: return "축제 손님 3명 · 오늘의 빵에 20% 더 써요";
                case LocalEvent.AfterSchool: return "방과 후 3명이 버터롤을 찾아요 · 72G까지";
                default: return "산책 손님 3명 · "+bread+" 구매 시 만족도 +5";
            }
        }

        void OpenDesk()
        {
            if (Store.Hours==ShopHours.Closed) ShowPage(Page.Summary);
            else if (Store.Expiring>0 && page==Page.Floor) OpenSupplies();
            else ShowPage(Page.Desk);
        }

        void DeskPage()
        {
            Title($"{Store.Day}일차  ·  {Weather}  ·  {EventName}");
            Art(Leaf,Store.Event==LocalEvent.Dairy ? art.Tool("milk") : art.MenuPicture(Store.EventBread),-174,47,65,56);
            InkAt(Leaf,EventForecast(),16,31,59,344,26).color=LeafInk;
            InkAt(Leaf,$"예상 {Store.Guests}명   ·   평판 {Store.Reputation}   ·   보유 {Gold(Store.Cash)}G",16,31,32,340,24);
            void Tab(string id,string icon,string title,int col,int row,UnityEngine.Events.UnityAction show)
            {
                var tab=Paper(Leaf,id,row==0 ? art.mint : art.honey,show,(col-1)*141,-17-61*row,136,56);
                Art(tab.transform,art.Tool(icon),-43,0,31,31);
                InkAt(tab.transform,title,16,17,0,88,24);
            }
            Tab("Supplies","storage_boxes","재료 창고",0,0,OpenSupplies);
            Tab("Owners menu","bread_loaf","가격 조정",1,0,()=>{ offset=0; ShowPage(Page.Ledger); });
            Tab("Visitors","chef_cat_white","손님 수첩",2,0,()=>{ guest=Store.Wanted!=Bread.None ? Store.Completed : 0; ShowPage(Page.People); });
            Tab("Furnish","park_bench","좌석 꾸미기",0,1,()=>OpenDecor(0));
            Tab("Team","chef_cat_orange","직원 배치",1,1,()=>{ worker=0; ShowPage(Page.Shifts); });
            Tab("Milestones","gift",Store.Rewards>0 ? "보상 받기" : "성장 목표",2,1,OpenProgress);
        }

        string EventResult => Store.Event==LocalEvent.Dairy ? $"우유 {Store.MilkOrdered}개 환급 +{Store.FarmCredit}G" :
            Store.EventGuests==0 ? "판매 없음" : $"{Store.EventGuests}명 매출 {Store.EventSales}G";
        string Score => Store.Opinions>0 ? Store.Satisfaction+"점" : "평가 없음";

        // Operating expenses are accrued, not deducted from cash for a
        // second time. The till and capital purchases have a separate detail.
        void Receipt()
        {
            Title($"{Store.Day}일차 마감   ·   순이익 {Signed(Store.Profit)}G");
            Art(Leaf,art.coin,-186,102,35,33);
            if (Store.BestSeller!=Bread.None)
                Art(Leaf,art.MenuPicture(Store.BestSeller),184,101,47,38);
            void Field(string key,string value,int row,bool right=false,bool red=false)
            {
                float x=right ? 112 : -108, y=58-row*28;
                InkAt(Leaf,key,16,x-55,y,80,25,TextAnchor.MiddleLeft);
                InkAt(Leaf,value,17,x+39,y,117,25,TextAnchor.MiddleRight).color=red ? RoseInk : LeafInk;
            }
            Field("매출",Store.Sales+"G",0);
            Field("재료비",Store.Materials+"G",1);
            Field("인건비",Store.Wages+"G",2);
            Field("폐기 "+Store.WasteCount+"개",Store.WasteCost+"G",3,false,Store.WasteCount>0);
            Field("판매량",Store.UnitsSold+"개",0,true);
            Field("인기 빵",Store.BestSeller==Bread.None ? "없음" : Name(Store.BestSeller),1,true);
            Field("만족도",Score,2,true);
            Field("평판",Store.Reputation+" ("+Signed(Store.ReputationChange)+")",3,true,Store.ReputationChange<0);
            string snacks=Store.TodaySnacks==0 ? "남은 빵 없음" : $"간식 +{Store.TodaySnacks}";
            Line($"{EventName}  {EventResult}    ·    {snacks}    ·    목표 {Store.Goals}/3",-58,15);
            Choice("Results","빵별 손익",-166,-103,82,()=>{reportFrom=0; ShowPage(Page.Breakdown);},art.mint,15);
            Choice("Audit","장부",-89,-103,62,()=>ShowPage(Page.Books),art.mint,16);
            // Keep the actions on either side still after collection. A second
            // tap must not open an upgrade or advance to tomorrow.
            if (Store.Rewards>0)
                Choice("Closing reward",Gold(Store.Rewards)+"G 받기",-4,-103,98,ReceiveRewards,art.honey,16);
            else
                InkAt(Leaf,Store.Collected>0 ? Gold(Store.Collected)+"G 받음" : "보상 없음",
                    15,-4,-103,97,35).color=LeafInk;
            Choice("Expand",Store.Expanded ? "확장 완료" : "확장",82,-103,64,()=>
            {
                showFacilities=false;
                ShowPage(Page.Equipment);
            },art.mint,15);
            Choice("Tomorrow","내일 준비",163,-103,88,NextDay,art.mint,16);
        }

        void AuditPage()
        {
            Title("마감 장부   ·   "+Gold(Store.Cash)+"G 보유");
            Line($"창가 {Store.TableIncome}G (팁 {Store.ServiceTips}G 포함)   ·   지점 {Store.BranchIncome}G   ·   위탁 {Store.AwayIncome}G",62,15);
            Line($"남긴 빵 {Store.TodaySnacks}개는 간식으로   ·   보관 재료 {Store.PantryValue}G",33,16);
            Line($"재료 구입 {Store.Ordered}G   ·   설비 등 {Store.Purchases}G   ·   받은 보상 {Store.Collected}G",4,15);
            Line($"손님 평가 {Store.Opinions}건   ·   예산 초과로 놓친 손님 {Store.PriceLosses}명",-25,15);
            Line($"이번 주 {Store.WeeklySales}개 판매   ·   오늘 달성 보상 {Store.EarnedToday}G",-54,16).color=LeafInk;
            Choice("Waste log","재고 · 폐기",-136,-103,128,OpenSupplies);
            Choice("Payroll","근무 기록",0,-103,130,()=>{ worker=0; ShowPage(Page.Shifts); },art.mint);
            Choice("Purse","목표 · 보상",137,-103,131,OpenProgress);
        }

        bool career;
        void OpenProgress() { career=false; ShowPage(Page.Progress); }

        void GoalsPage()
        {
            Title(career ? "가게의 발자취" : $"제{Store.Week}주  ·  {Store.WeekDay}일째");
            void Mission(int row,string label,string progress,int prize,bool earned)
            {
                int y=62-row*27;
                Art(Leaf,earned ? art.Tool("check") : art.Tool("star"),-182,y,23,22);
                InkAt(Leaf,label,16,-74,y,178,23,TextAnchor.MiddleLeft);
                InkAt(Leaf,earned ? "달성" : progress,16,71,y,98,24).color=earned ? LeafInk : Ink;
                InkAt(Leaf,"+"+prize+"G",16,160,y,77,23,TextAnchor.MiddleRight);
            }
            if (!career)
            {
                Mission(0,"첫 판매",Store.UnitsSold>0 ? "성공" : "0 / 1",BakeryBusiness.DayPrize(0),Store.EarnedDaily(0));
                Mission(1,"오늘 "+Name(Store.Trend),Store.Sold(Store.Trend)+" / 2",BakeryBusiness.DayPrize(1),Store.EarnedDaily(1));
                Mission(2,"오늘 순이익 "+Store.TargetProfit+"G",Signed(Store.Profit)+"G",BakeryBusiness.DayPrize(2),Store.EarnedDaily(2));
                Mission(3,"한 주 판매량",Store.WeeklySales+" / "+BakeryBusiness.WeekTarget,BakeryBusiness.VolumeReward,Store.EarnedWeekly(0));
                Mission(4,"인기 빵 2개 판 날",Store.WeeklyTrends+" / "+BakeryBusiness.WeekTrendDays,BakeryBusiness.TrendReward,Store.EarnedWeekly(1));
            }
            else
            {
                Mission(0,"첫 매장 확장",Store.FloorLevel+"/1",BakeryBusiness.CareerPrize(Milestone.WiderShop),Store.Earned(Milestone.WiderShop));
                Mission(1,"첫 직원 고용",Store.Staff+"/1",BakeryBusiness.CareerPrize(Milestone.FirstHire),Store.Earned(Milestone.FirstHire));
                Mission(2,"최고 평판",Store.BestRating+" / "+BakeryBusiness.RatingTarget,BakeryBusiness.CareerPrize(Milestone.WellLoved),Store.Earned(Milestone.WellLoved));
                Mission(3,"첫 지점 열기",Store.Branches+"/1",BakeryBusiness.CareerPrize(Milestone.Branch),Store.Earned(Milestone.Branch));
                Line("지금까지 빵 "+Store.LifetimeSales+"개를 팔았어요.",-48,16);
            }
            Choice("Other goals",career ? "일일 · 주간" : "장기 목표",-108,-100,174,()=>{career=!career;ShowPage(Page.Progress);},art.mint);
            if (Store.Rewards>0)
                Choice("Receive",Gold(Store.Rewards)+"G 받기",96,-100,190,ReceiveRewards);
            else InkAt(Leaf,Store.Collected>0 ? Store.Collected+"G 수령 완료" : "마감 후 받을 수 있어요",16,95,-100,204,28).color=LeafInk;
        }

        void ReceiveRewards()
        {
            if (!Store.CollectRewards()) return;
            Post(1.7f);
            ShowPage(page);
        }

        public void CheckReturn()
        {
            if (Store.ReturnNote.Pending && (!Blocked || page==Page.Summary)) ShowPage(Page.WelcomeBack);
        }

        void FinishReturn()
        {
            Store.DismissReturn();
            ShowPage(Store.Hours==ShopHours.Closed ? Page.Summary : Page.Floor);
            Post();
        }

        void ReturnPage()
        {
            var note=Store.ReturnNote;
            Title(note.sold>0 ? "다녀오셨어요" : "가게에 돌아왔어요");
            Art(Leaf,art.Tool("pose_napping"),-129,23,135,110);
            InkAt(Leaf,note.seconds/60+"분  ·  위탁 판매 "+note.sold+"개",18,75,60,246,26);
            if (Store.Staff==0)
            {
                InkAt(Leaf,$"매출 +{note.income}G  ·  보유 {Gold(Store.Cash)}G",17,76,30,253,27).color=LeafInk;
                string shelf=note.sold>0 ? $"진열 {Store.OnDisplay+note.sold}개 중 {Store.OnDisplay}개 남음" :
                    Store.OnDisplay>0 ? $"진열한 빵 {Store.OnDisplay}개 그대로" : "진열한 빵이 없었어요.";
                InkAt(Leaf,shelf,16,76,1,251,23);
                InkAt(Leaf,"정가의 80%  ·  황금빵은 여기서 +25%",15,76,-25,253,23);
            }
            else
            {
                InkAt(Leaf,$"매출 +{note.income}G   ·   재료 {note.ingredients}G",17,76,30,253,27).color=LeafInk;
                InkAt(Leaf,$"진열 {note.sold-note.baked}개   ·   직원이 구운 빵 {note.baked}개",16,76,1,251,23);
                InkAt(Leaf,$"직원 피로 회복  {note.recovery}점",16,76,-25,248,23);
            }
            string tip=!Store.AcceptConsignment ? "위탁 판매를 꺼 두어 매출과 재고는 그대로예요." :
                Store.Hours!=ShopHours.Open ? "영업 중에 자리를 비우면 위탁 판매를 맡겨요." :
                Store.AwaySold==BakeryBusiness.AwayLimit ? $"오늘 위탁 판매 {BakeryBusiness.AwayLimit}개를 채웠어요. 내일 다시 맡길 수 있어요." :
                note.capped ? "자리를 비운 시간은 최대 4시간까지 계산해요." :
                Store.Staff==0 ? "30분에 한 개씩, 최대 4시간 동안 하루 8개까지 팔아요." :
                note.sold==0 ? "진열한 빵이 있어야 팔 수 있어요. 제빵 담당은 빵도 구워요." :
                note.sold>note.baked ? "정가 80% · 황금빵 +25% · 30분당 1개, 하루 8개까지" :
                "정가의 80%로 30분에 한 개씩, 영업일당 최대 8개예요.";
            Line(tip,-55,15);
            Choice("Acknowledge","가게로 돌아가기",0,-103,211,FinishReturn);
        }
    }
}
