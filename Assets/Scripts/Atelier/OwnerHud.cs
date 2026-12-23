using System;
using System.Collections.Generic;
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

        string Score => Store.Opinions>0 ? Store.Satisfaction+"점" : "평가 없음";

        // Closing the day in three numbered steps. Operating expenses are accrued, not
        // deducted from cash for a second time. The till has its own page in the books.
        void Receipt()
        {
            InkAt(Leaf,Store.Day+"일차 마감",23,-90,129,236,37,TextAnchor.MiddleLeft);
            Art(Leaf,Store.Goals==3 ? Seal("bow") : art.Tool("star"),92,129,Store.Goals==3 ? 42 : 30,Store.Goals==3 ? 38 : 28);
            InkAt(Leaf,"목표 "+Store.Goals+"/3",18,162,129,92,24,TextAnchor.MiddleLeft).color=LeafInk;
            int line=0;
            void Sum(string label,long value,Color tint) =>
                Row(label,Gain(value)+"G",-206,-11,97-23.5f*line++,18,tint,16);
            InkAt(Leaf,"매출",16,-160,97,92,21,TextAnchor.MiddleLeft);
            InkAt(Leaf,Count(Store.Sales)+"G",18,-64,97,106,23,TextAnchor.MiddleRight).color=LeafInk;
            line++;
            Sum("재료비",-Store.Materials,Ink);
            Sum("인건비",-Store.Wages,Ink);
            Sum("폐기 "+Store.WasteCount+"개",-Store.WasteCost,Store.WasteCount>0 ? RoseInk : Ink);
            Sum(Store.RepairPaid>0 ? "시세와 수리" : "시세와 환급",Store.Extras,Store.Extras<0 ? RoseInk : Store.Extras>0 ? LeafInk : Ink);
            Slice(Leaf,"Total",totalPaper,-108,-29,212,46,46,Color.white);
            InkAt(Leaf,"순이익",17,-154,-35,60,23,TextAnchor.MiddleLeft);
            InkAt(Leaf,Gain(Store.Profit)+"G",22,-77,-35,94,28,TextAnchor.MiddleRight).color=Money(Store.Profit);

            void Gauge(string label,string value,float y,float part,bool alarm)
            {
                Row(label,value,12,212,y,16,alarm ? RoseInk : LeafInk,14);
                Meter(Leaf,112,y-16,200,10,part,alarm ? BarRose : BarLeaf);
            }
            int seats=Store.Guests+Store.TableGuests;
            Gauge("손님",$"{Store.Customers}/{seats}명",98,Part(Store.Customers,seats),Store.Customers*2<seats);
            Gauge("만족도",Score,65,Store.Opinions>0 ? Store.Satisfaction*.01f : 0,Store.Opinions>0 && Store.Satisfaction<60);
            Gauge("평판",Store.Reputation+" ("+Signed(Store.ReputationChange)+")",32,Store.Reputation*.01f,Store.ReputationChange<0);

            bool sold=Store.BestSeller!=Bread.None;
            var detail=Paper(Leaf,"Results",art.Tool("pill_pink"),()=>{ reportFrom=0; ShowPage(Page.Breakdown); },77,-27,130,50);
            Art(detail.transform,sold ? art.MenuPicture(Store.BestSeller) : art.Tool("bag"),-43,1,32,28);
            if (sold) Art(detail.transform,art.Tool("star"),-56,12,14,14);
            InkAt(detail.transform,sold ? Name(Store.BestSeller) : "판매 없음",15,16,9,82,19);
            InkAt(detail.transform,"빵별 손익",14,16,-9,82,18);
            Choice("Audit","장부",180,-27,66,()=>ShowPage(Page.Books),art.Tool("pill_pink"),16,50);

            void Remark(Sprite icon,string head,string words,float y,Color tint)
            {
                Art(Leaf,icon,-199,y,20,20);
                InkAt(Leaf,head,15,-164,y,38,20,TextAnchor.MiddleLeft);
                InkAt(Leaf,words,15,35,y,346,20,TextAnchor.MiddleLeft).color=tint;
            }
            // Rose only for something that is in the line.
            string today=TodayNews();
            Remark(art.Tool("gift"),"오늘",today,-66,Store.Arrears>0 || Store.PartyState==PartyOrder.Failed ||
                Store.CriticDay && Store.TodaysVerdict==Verdict.Poor || Store.LeftLine>0 && today.Contains(Strayed) ? RoseInk : LeafInk);
            Remark(art.Tool("calendar"),"내일",TomorrowNews(),-88,Ink);

            // Keep the actions on either side still after collection. A second
            // tap must not open an upgrade or advance to tomorrow.
            if (Store.Rewards>0)
                Choice("Closing reward","1. "+Gold(Store.Rewards)+"G 받기",-146,-129,128,ReceiveRewards,art.honey,16,50);
            else
                InkAt(Leaf,Store.Collected>0 ? Gold(Store.Collected)+"G 받음" : "보상 없음",
                    16,-146,-129,116,24).color=LeafInk;
            Choice("Expand",Store.Expanded || AllBuilt ? "2. 확장 완료" : "2. 확장",-21,-129,114,()=>
            {
                showFacilities=false;
                ShowPage(Page.Equipment);
            },art.mint,16,50);
            if (SeasonOver) Choice("Season finale","3. 시즌 결산",125,-129,170,()=>ShowPage(Page.Ending),null,18,50);
            else Choice("Tomorrow","3. 내일 준비",125,-129,170,NextDay,null,18,50);
        }

        // One line. What does not fit any more is the least important.
        static string Told(List<string> parts,int letters=27)
        {
            string line=parts[0];
            for (int i=1;i<parts.Count;i++)
                if (line.Length+2+parts[i].Length<=letters) line+=", "+parts[i];
            return line;
        }

        string Strayed => "기다리다 간 손님 "+Store.LeftLine+"명";
        string TodayNews()
        {
            var said=new List<string>();
            if (Store.CriticDay && Store.TodaysVerdict==Verdict.Praise) said.Add("비평가 호평");
            if (Store.CriticDay && Store.TodaysVerdict==Verdict.Poor) said.Add("비평가 혹평");
            if (Store.RentPaid>0) said.Add("임대료 "+Count(Store.RentPaid)+"G 냈어요");
            if (Store.Arrears>0) said.Add("임대료 "+Count(Store.Arrears)+"G 밀림");
            if (Store.PartyState==PartyOrder.Served) said.Add("단체 주문 완료");
            if (Store.PartyState==PartyOrder.Failed) said.Add("단체 주문 놓침");
            if (Store.LeftLine>0) said.Add(Strayed);
            said.Add("빵 "+Store.UnitsSold+"개 판매");
            if (Store.PriceLosses>0) said.Add("비싸서 간 손님 "+Store.PriceLosses+"명");
            if (Store.GoldenSales>0) said.Add("황금빵 "+Store.GoldenSales+"개");
            if (Store.EventGuests>0) said.Add(EventName+" "+Store.EventGuests+"명");
            if (Store.FarmCredit>0) said.Add("우유 환급 +"+Store.FarmCredit+"G");
            if (Store.TodaySnacks>0) said.Add("남은 빵 "+Store.TodaySnacks+"개");
            return Told(said);
        }

        string TomorrowNews()
        {
            int day=Store.Day+1;
            var said=new List<string> { WeekDay(day)+"요일" };
            // Dated events first: they cannot be put off.
            if (Store.SeasonedOn(day) && !Store.Seasoned) said.Add("달력이 열려요");
            if (RentAsked(day)) said.Add("임대료 "+Store.Rent+"G 내요");
            if (Store.CriticOn(day)) said.Add("비평가가 와요");
            if (Store.PartyOn(day)) said.Add("단체 주문이 와요");
            if (Store.ExpiringNext>0) said.Add("내일까지인 재료 "+Store.ExpiringNext+"개");
            int stall=Store.MarketSlotOn(day);
            if (stall>=0) said.Add(SupplyName(stall)+(BakeryBusiness.MarketDeltaOn(day)<0 ? " 할인" : " 값 오름"));
            if (Store.WeekendOn(day)) said.Add("주말 손님이 더 써요");
            if (said.Count==1) said.Add(Store.Goals==3 && Store.Regulars<4 ? "단골이 한 명 늘어요" : "평소와 같은 날이에요");
            return Told(said);
        }

        // From the money in the drawer this morning to the money in it now.
        void AuditPage()
        {
            Title("마감 장부");
            int line=0;
            void Cash(string label,string value,Color tint) => Row(label,value,-206,-10,68-21.5f*line++,16,tint,15);
            Cash("아침 돈",Count(Store.Opening)+"G",Ink);
            Cash("매출",Gain(Store.Sales)+"G",LeafInk);
            Cash("보상과 환급",Gain(Store.Collected+Store.FarmCredit)+"G",LeafInk);
            Cash("재료 구입",Gain(-Store.Ordered-Store.MarketGap)+"G",Ink);
            Cash("인건비",Gain(-Store.Wages)+"G",Ink);
            Cash("설비와 수리",Gain(-Store.Purchases-Store.RepairPaid)+"G",Ink);
            Cash("임대료",Gain(-Store.RentPaid)+"G",Ink);
            Slice(Leaf,"Total",totalPaper,-108,-97,212,42,42,Color.white);
            InkAt(Leaf,"지금 가진 돈",15,-146,-102,88,20,TextAnchor.MiddleLeft);
            InkAt(Leaf,Count(Store.Cash)+"G",19,-64,-102,72,25,TextAnchor.MiddleRight).color=LeafInk;

            InkAt(Leaf,"어디서 팔았나",15,112,68,200,20,TextAnchor.MiddleLeft);
            line=0;
            void Share(string label,int income)
            {
                float y=45-21.5f*line++;
                InkAt(Leaf,label,15,38,y,52,20,TextAnchor.MiddleLeft);
                Meter(Leaf,109,y,78,10,Store.Sales>0 ? Part(income,Store.Sales) : 0,BarLeaf);
                InkAt(Leaf,Count(income)+"G",15,183,y,58,20,TextAnchor.MiddleRight);
            }
            Share("카운터",Store.Sales-Store.TableIncome-Store.BranchIncome-Store.AwayIncome);
            Share("창가석",Store.TableIncome);
            Share("지점",Store.BranchIncome);
            Share("위탁",Store.AwayIncome);
            if (!HasDock)
            {
                // No room for tabs below the sheet: the other books are opened from here.
                void Open(string id,string title,int k,UnityEngine.Events.UnityAction show) =>
                    Choice(id,title,61+102*(k%2),-61-53*(k/2),98,show,art.mint,16,50);
                Open("Waste log","재고",0,OpenSupplies);
                Open("Payroll","근무",1,()=>{ worker=0; ShowPage(Page.Shifts); });
                Open("Purse","보상",2,OpenProgress);
                if (Store.Seasoned) Open("Season book","시즌",3,()=>ShowPage(Page.Season));
                return;
            }
            line=0;
            void Rest(string label,string value,bool alarm=false) => Row(label,value,12,212,-46-21.5f*line++,16,alarm ? RoseInk : LeafInk,15);
            Rest("남은 재료",Store.PantryValue+"G어치");
            Rest("간식으로 돌린 빵",Store.TodaySnacks+"개");
            Rest("비싸서 간 손님",Store.PriceLosses+"명",Store.PriceLosses>0);
            Rest("이번 주 판매",Store.WeeklySales+"개");
        }

        int goalView;
        void OpenProgress() { goalView=0; ShowPage(Page.Progress); }
        int GoalViews => Store.Seasoned ? 4 : 2;

        void GoalsPage()
        {
            if (goalView>=GoalViews) goalView=0;
            int won=0;
            for (int i=4;i<20;i++) if (Store.Earned((Milestone)i)) won++;
            Title(goalView==0 ? "오늘과 이번 주 목표" : goalView==1 ? "가게 목표" : $"도전 과제 {goalView-1}/2, 달성 {won}/16");
            void Mission(int row,string label,string progress,long have,long need,int prize,bool earned)
            {
                float y=62-row*27;
                Art(Leaf,art.Tool(earned ? "check" : "radio"),-198,y,earned ? 21 : 17,earned ? 21 : 17);
                InkAt(Leaf,label,16,-104,y,160,22,TextAnchor.MiddleLeft);
                Meter(Leaf,27,y,86,10,earned ? 1 : Part(have,need),BarLeaf);
                InkAt(Leaf,earned ? "달성" : progress,15,112,y,70,21,TextAnchor.MiddleRight).color=earned ? LeafInk : Ink;
                InkAt(Leaf,"+"+prize+"G",16,183,y,60,22,TextAnchor.MiddleRight);
            }
            if (goalView==0)
            {
                Mission(0,"첫 판매",Math.Min(1,Store.UnitsSold)+"/1",Store.UnitsSold,1,BakeryBusiness.DayPrize(0),Store.EarnedDaily(0));
                Mission(1,"오늘 "+Name(Store.Trend)+" 2개",Math.Min(2,Store.Sold(Store.Trend))+"/2",Store.Sold(Store.Trend),2,BakeryBusiness.DayPrize(1),Store.EarnedDaily(1));
                Mission(2,"오늘 순이익 "+Store.TargetProfit+"G",Count(Store.Profit)+"G",Store.Profit,Store.TargetProfit,BakeryBusiness.DayPrize(2),Store.EarnedDaily(2));
                Mission(3,"이번 주 "+BakeryBusiness.WeekTarget+"개",Store.WeeklySales+"/"+BakeryBusiness.WeekTarget,Store.WeeklySales,BakeryBusiness.WeekTarget,BakeryBusiness.VolumeReward,Store.EarnedWeekly(0));
                Mission(4,"인기 빵 2개 판 날",Store.WeeklyTrends+"/"+BakeryBusiness.WeekTrendDays+"일",Store.WeeklyTrends,BakeryBusiness.WeekTrendDays,BakeryBusiness.TrendReward,Store.EarnedWeekly(1));
            }
            else if (goalView==1)
            {
                Mission(0,"첫 매장 확장",Math.Min(1,Store.FloorLevel)+"/1",Store.FloorLevel,1,BakeryBusiness.CareerPrize(Milestone.WiderShop),Store.Earned(Milestone.WiderShop));
                Mission(1,"첫 직원 고용",Math.Min(1,Store.Staff)+"/1",Store.Staff,1,BakeryBusiness.CareerPrize(Milestone.FirstHire),Store.Earned(Milestone.FirstHire));
                Mission(2,"최고 평판",Store.BestRating+"/"+BakeryBusiness.RatingTarget,Store.BestRating,BakeryBusiness.RatingTarget,BakeryBusiness.CareerPrize(Milestone.WellLoved),Store.Earned(Milestone.WellLoved));
                Mission(3,"첫 지점 열기",Math.Min(1,Store.Branches)+"/1",Store.Branches,1,BakeryBusiness.CareerPrize(Milestone.Branch),Store.Earned(Milestone.Branch));
                Line(Store.Seasoned ? "지금까지 빵 "+Count(Store.LifetimeSales)+"개를 팔았어요." : CalendarDay+"일차부터 도전 과제 열여섯 개가 더 열려요.",-46,16);
            }
            else Badges((goalView-2)*8);

            float down=goalView>1 ? -104 : -101;
            Choice("Other goals",goalView==0 ? "가게 목표" : goalView+1==GoalViews ? "오늘과 이번 주" : goalView==1 ? "도전 과제" : "다음 도전",-105,down,203,()=>
            {
                goalView=(goalView+1)%GoalViews;
                ShowPage(Page.Progress);
            },art.mint,17,50);
            if (Store.Rewards>0 && Store.Hours==ShopHours.Closed)
                Choice("Receive",Gold(Store.Rewards)+"G 받기",105,down,203,ReceiveRewards,null,17,50);
            else InkAt(Leaf,Store.Collected>0 ? Store.Collected+"G 수령 완료" : Store.Rewards>0 ? Count(Store.Rewards)+"G, 마감 후 받아요" :
                "마감 후 받을 수 있어요",16,105,down,203,22).color=LeafInk;
        }

        static readonly string[] BadgeArt={"crown","star","heart","ribbon","coins","flower","medal","trophy"};
        static readonly string[] BadgeName=
        {
            "첫 황금빵","황금빵 200개","손님 300명","손님 1500명","누적 매출 5만","폐기 없는 14일","평판 95","비평가 호평",
            "단체 주문 5번","가구 세트 완성","임대료 제때 완납","시즌 A등급","시즌 S등급","제때 완납 3번","호평 5번","시즌 매출 6만"
        };
        (long have,long need) Progress(int i)
        {
            var c=Store.Career;
            switch (i)
            {
                case 0: return (c.golden,1);
                case 1: return (c.golden,200);
                case 2: return (c.served,300);
                case 3: return (c.served,1500);
                case 4: return (c.income,50000);
                case 5: return (c.clean,14);
                case 6: return (Store.BestRating,95);
                case 7: return (c.praise,1);
                case 8: return (c.parties,5);
                case 9: return (Store.FurnitureSet,3);
                case 10: return (c.rents,1);
                case 11: return (c.bestGrade,BakeryBusiness.GradeA);
                case 12: return (c.bestGrade,BakeryBusiness.GradeS);
                case 13: return (c.rents,3);
                case 14: return (c.praise,5);
                default: return (Math.Max(c.bestSales,Store.SeasonBook.sales+(Store.Hours==ShopHours.Closed ? 0 : Store.Sales)),60000);
            }
        }

        // Missing badges are pale and carry a bar. Earned ones are in full colour.
        void Badges(int first)
        {
            for (int k=0;k<8;k++)
            {
                int i=first+k;
                var goal=(Milestone)(i+4);
                bool earned=Store.Earned(goal);
                float x=(k%4-1.5f)*106, y=k<4 ? 57 : -17;
                var badge=Art(Leaf,Seal(BadgeArt[k]),x,y+2,38,36);
                if (!earned) badge.color=Faded;
                InkAt(Leaf,BadgeName[i],14,x,y-29,103,18);
                if (earned) { InkAt(Leaf,"달성 +"+BakeryBusiness.CareerPrize(goal)+"G",14,x,y-45,100,18).color=LeafInk; continue; }
                var (have,need)=Progress(i);
                Meter(Leaf,x-15,y-45,60,9,Part(have,need),BarLeaf);
                InkAt(Leaf,i==11 || i==12 ? (have>0 ? Rank((int)have) : "없음") : have>=need ? "결산 때" : Count(have),14,x+34,y-45,34,18,TextAnchor.MiddleRight);
            }
        }

        void ReceiveRewards()
        {
            if (!Store.CollectRewards()) return;
            Post(1.7f);
            ShowPage(page);
        }

        public void CheckReturn()
        {
            if (Store.ReturnNote.Pending && (!Blocked || page==Page.Summary || page==Page.Ending)) ShowPage(Page.WelcomeBack);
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
            Art(Leaf,art.Tool("pose_napping"),-138,20,140,112);
            // Trade and rest are counted for four hours at most, the absence itself is not.
            int minutes=note.seconds/60, nights=note.gift/(20*(1+Store.ReputationTier));
            string gone=nights>2 ? "사흘 넘게" : nights==2 ? "하루 넘게" : nights==1 ? "8시간 넘게" :
                note.seconds>=BakeryBusiness.AwaySeconds ? "4시간 넘게" : (minutes<120 ? minutes+"분" : minutes/60+"시간")+" 동안";
            InkAt(Leaf,note.sold>0 ? gone+" 비운 사이 "+note.sold+"개 팔았어요" : gone+" 자리를 비웠어요",17,78,64,260,23,TextAnchor.MiddleLeft);
            Row("매출",Gain(note.income)+"G",-52,208,38,18,LeafInk,15);
            if (Store.Staff==0)
            {
                string shelf=note.sold>0 ? $"진열 {Store.OnDisplay+note.sold}개 중 {Store.OnDisplay}개 남음" :
                    Store.OnDisplay>0 ? $"진열한 빵 {Store.OnDisplay}개 그대로" : "진열대가 비어 있었어요";
                InkAt(Leaf,shelf,15,78,14,260,20,TextAnchor.MiddleLeft);
                InkAt(Leaf,"정가의 80%, 황금빵은 여기서 +25%",15,78,-9,260,20,TextAnchor.MiddleLeft);
            }
            else
            {
                InkAt(Leaf,$"진열 {note.sold-note.baked}개, 직원이 구운 빵 {note.baked}개",15,78,14,260,20,TextAnchor.MiddleLeft);
                InkAt(Leaf,$"재료비 {note.ingredients}G, 직원 피로 회복 {note.recovery}점",15,78,-9,260,20,TextAnchor.MiddleLeft);
            }
            if (note.gift>0)
            {
                Art(Leaf,art.Tool("gift"),-40,-34,26,26);
                InkAt(Leaf,"복귀 선물",16,18,-34,76,22,TextAnchor.MiddleLeft);
                InkAt(Leaf,"+"+note.gift+"G, 마감 후 받아요",16,136,-34,146,22,TextAnchor.MiddleRight).color=LeafInk;
            }
            string tip=!Store.AcceptConsignment ? "위탁 판매를 꺼 두어 매출과 재고는 그대로예요." :
                Store.Hours!=ShopHours.Open ? "영업 중에 자리를 비우면 위탁 판매를 맡겨요." :
                Store.AwaySold==BakeryBusiness.AwayLimit ? $"오늘 위탁 판매 {BakeryBusiness.AwayLimit}개를 채웠어요. 내일 다시 맡길 수 있어요." :
                note.capped ? "자리를 비운 시간은 최대 4시간까지 계산해요." :
                Store.Staff==0 ? "30분에 한 개씩, 최대 4시간 동안 하루 8개까지 팔아요." :
                note.sold==0 ? "진열한 빵이 있어야 팔 수 있어요. 제빵 담당은 빵도 구워요." :
                note.sold>note.baked ? "정가 80% · 황금빵 +25% · 30분당 1개, 하루 8개까지" :
                "정가의 80%로 30분에 한 개씩, 영업일당 최대 8개예요.";
            Line(tip,-64,15);
            Choice("Acknowledge","가게로 돌아가기",0,-103,230,FinishReturn);
        }
    }
}
