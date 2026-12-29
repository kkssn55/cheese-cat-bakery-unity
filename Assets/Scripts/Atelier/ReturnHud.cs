using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Button missionButton;
        Text missionLabel, missionCounter;

        Image missionLevel, missionIcon;
        void AddMissionButton()
        {
            missionButton=Key(service,"Mission",()=>ShowPage(Page.Mission),0,0,0,0,null,PaperRole.Card,true);
            var face=Face(missionButton);
            missionLabel=Caption(face,"",Theme.caption,.05f,.607f,.95f,.959f);
            missionCounter=Caption(face,"",Theme.smallButton,.05f,.299f,.95f,.625f);
            var bar=Gauge(face,"Goal track",0,0,U(78),Theme.gaugeHeight,Pigment.Cream200);
            Place(bar.transform,.5f,0,0,Theme.gaugeHeight*.5f+7,U(78),Theme.gaugeHeight);
            missionLevel=Gauge(bar.transform,"Goal progress",0,0,1,1,Pigment.Cheese400);
            missionIcon=Symbol(face,Theme.gift,0,0,U(22),Pigment.Cheese400);
            Place(missionIcon.transform,1,1,-U(9),-U(7),U(24),U(24));
        }

        void FitMissionButton(BakehouseView room=null)
        {
            missionButton.gameObject.SetActive(Store.Continuous);
            float w=Mathf.Max(Touch,U(100)), h=Mathf.Max(Touch,U(78)+Theme.gaugeHeight+8);
            float below=Mathf.Max(IconSize,U(68))+Gap;
            if (room!=null && Store.Continuous)
            {
                // The wing and the flour jar come under the goal when the camera
                // pulls back. Keep a finger's clearance around each world target.
                float half=Touch*.5f;
                void Avoid(Vector2 spot)
                {
                    if (spot.x<w+half && spot.y<below+h+half)
                        below=Mathf.Max(below,spot.y+half);
                }
                Vector2 Project(Vector3 point) =>
                    new Vector2(point.x-last.xMin,last.yMax-point.y)/scale;
                for (int i=0;i<Store.FloorLevel;i++)
                    Avoid(Project(room.WindowPoint(BakehouseView.WingX(i),.74f,-1.99f)));
                Avoid(Project(room.Camera.WorldToScreenPoint(BakehouseView.Centre(WorkPlace.Flour))));
                below=Mathf.Min(below,Safe.sizeDelta.y-Mathf.Max(IconSize,U(68))-ActionHeight-2*Gap-h);
            }
            Place(missionButton.transform,0,1,w/2,-below-h/2,w,h);
        }

        static string MissionName(ShopMission m) => m.Kind==MissionKind.Sell ? "판매" :
            m.Kind==MissionKind.Display ? "진열" : "매출";

        static string Objective(ShopMission m) => m.Kind==MissionKind.Revenue ?
            $"매출 {m.Target}골드 올리기" : $"빵 {m.Target}개 {MissionName(m)}하기";

        void UpdateMissionButton()
        {
            FitMissionButton();
            var m=Store.Mission;
            bool daily=Store.Visits.Reward>0;
            Surface(missionButton).Paint(m.Ready || daily ? Pigment.Mint500 : Pigment.Cream100);
            Surface(missionButton).Hint=daily ? "작은 목표와 하루 보상" : Store.Visits.date>0 ? "작은 목표와 하루 기록" : "작은 목표";
            missionIcon.gameObject.SetActive(m.Ready || daily);
            Surface(missionLevel).Paint(m.Ready ? Pigment.Mint500 : Pigment.Cheese400);
            Level(missionLevel,(float)m.Progress/m.Target,U(78),Theme.gaugeHeight);
            missionLabel.text=daily ? m.Ready ? "둘 다" : "하루" : m.Ready ? "완료" : MissionName(m);
            missionCounter.text=m.Ready || daily ? "받기" : m.Kind==MissionKind.Revenue ?
                (100*m.Progress/m.Target)+"%" : $"{m.Progress}/{m.Target}";
        }

        void MissionPage()
        {
            var m=Store.Mission;
            Panel(DialogW,U(274));
            if (Store.Visits.date==0) Title("치즈의 작은 목표");
            else
            {
                titleLine=Label(Leaf,"작은 목표",Theme.title,0,HeadingY,Inner-2*(Touch+Gap),Touch,
                    TextAnchor.MiddleCenter,true);
                var daily=Key(Leaf,"Today",()=>ShowPage(Page.Daily),-Inner*.5f+Touch*.5f,
                    HeadingY,Touch,Touch,"하루",PaperRole.Tab);
                Surface(daily).Hint="하루 기록과 주간 장터";
                if (Store.Visits.Reward>0) Surface(daily).Paint(Pigment.Mint500,true);
            }
            var card=Note("Goal",0,FirstY-U(70),Inner,U(126));
            var icon=m.Ready ? Theme.gift : m.Kind==MissionKind.Revenue ?
                art.Tool("coin") : art.MenuPicture(Store.Featured.Id);
            Draw(card.transform,icon,-Inner*.35f,0,U(64),U(64));
            Label(card.transform,Objective(m),Theme.button,Inner*.1f,U(32),Inner*.72f,U(42),TextAnchor.MiddleCenter,true);
            float w=Inner*.54f;
            var bar=Gauge(card.transform,"Progress",Inner*.10f,0,w,Theme.gaugeHeight,Pigment.Cream200);
            var done=Gauge(bar.transform,"Done",0,0,1,1,m.Ready ? Pigment.Mint500 : Pigment.Cheese400);
            Level(done,(float)m.Progress/m.Target,w,Theme.gaugeHeight);
            Label(card.transform,$"{m.Progress} / {m.Target}   ·   보상 {m.Reward}골드",Theme.caption,
                Inner*.10f,-U(33),Inner*.72f,TextRow);
            Line(m.Ready ? Store.CanClaimMission ? "다 채웠어요! 보상을 받아요." :
                "지갑이 가득 찼어요. 골드를 먼저 써 주세요." :
                $"오늘 받은 보상   {Count(Store.MissionGold)}골드",FirstY-U(159));
            Line($"다음 목표   {Objective(Store.NextMission)}",FirstY-U(196),Theme.caption);
            hintLine=Line(Store.Visits.Reward>0 ? $"왼쪽 위 ‘하루’에 보상 {Store.Visits.Reward}골드가 있어요." :
                Store.Visits.date>0 ? "왼쪽 위 ‘하루’에서 도장과 수첩을 봐요." :
                "직접 하거나 자동으로 채워도 돼요.",FirstY-U(240),Theme.caption);
            if (m.Ready)
            {
                Footer("Back to shop","영업 계속",()=>ShowPage(Page.Floor),-1,false);
                var reward=Footer("Claim mission",$"{m.Reward}골드 받기",()=>
                {
                    if (!Store.ClaimMission(m.Id)) return;
                    Post(Foley.Reward);
                    ShowPage(Page.Mission);
                    Toast($"목표 보상 +{m.Reward}골드");
                },1);
                if (!Store.CanClaimMission) Disabled(reward,"지갑에 자리가 필요해요");
            }
            else
            {
                Footer("Mission policy","자동 설정",()=>ShowPage(Page.Policy),-1,false);
                Footer("Back to shop","영업 계속",()=>ShowPage(Page.Floor),1);
            }
        }

        static string Duration(long seconds)
        {
            if (seconds>=86400) return $"{seconds/86400}일 {seconds/3600%24}시간";
            if (seconds>=3600) return $"{seconds/3600}시간 {seconds/60%60}분";
            if (seconds%60==0) return $"{seconds/60}분";
            return seconds>=60 ? $"{seconds/60}분 {seconds%60}초" : $"{seconds}초";
        }

        string MissingStock()
        {
            int types=0;
            bool hasGoal=false;
            string items="";
            foreach (var r in ShopMenu.All)
            {
                int goal=Store.Goal(r.Id);
                if (!Store.ActiveTarget(r.Id)) continue;
                hasGoal=true;
                int n=goal-Store.Reserved(r.Id);
                if (n<=0) continue;
                if (types<2) items+=(types==0 ? "" : ", ")+r.Name+" "+n+"개";
                types++;
            }
            if (!hasGoal) return "보충 목표 없음";
            if (types==0) return "목표 재고 충족";
            if (types>2) items+=$" 외 {types-2}종";
            return items+" 부족";
        }

        void LeaveReturn(Page destination)
        {
            Store.DismissReturn();
            persist();
            ShowPage(destination);
        }

        void ReturnPage()
        {
            var slip=Store.ReturnSlip;
            bool posted=slip.shipped>0 || slip.wages>0;
            Panel(DialogW,U(312)+(posted ? TextRow : 0));
            // Reserve the footer even on the shortest phone. The extra branch
            // line and all three totals share the remaining vertical space.
            float line=Mathf.Min(TextRow,(FirstY-FooterY-ActionHeight/2-Gap-U(98))/(posted ? 7.2f : 6.2f));
            Title("자리 비운 동안");
            string state=!slip.Automatic ? "자동 꺼짐" : slip.Capped ?
                $"최대 {slip.Limit/3600}시간 정산" : "자동 영업";
            float offset=U(30), head=Inner-U(84);
            var cat=art.Tool(slip.Automatic ? "pose_wave" : "pose_sleepy");
            Draw(Leaf,cat,-Inner*.5f+offset,FirstY-line,line*1.72f,line*1.72f,"Cheese");
            Label(Leaf,$"{Duration(slip.elapsed)} 경과   ·   {state}",Theme.caption,offset,FirstY-line*.5f,head,line);
            Label(Leaf,$"잔액 변화   {Signed(slip.Net)}골드",Theme.body,offset,FirstY-line*1.5f,head,line);
            float step=(Inner+Theme.cardGap)/3;
            void Account(int column,Sprite icon,string key,string amount)
            {
                float width=step-Theme.cardGap;
                var tile=Note(key,column*step,FirstY-2*line-U(47),width,U(88));
                // On short phones the material cost can fill the entire row.
                // Keep the three totals aligned and give each number its own line.
                if (width<U(136))
                {
                    Draw(tile.transform,icon,-width*.28f,U(17),U(28),U(28));
                    Caption(tile.transform,key,Theme.caption,.36f,.45f,.96f,.94f);
                    Caption(tile.transform,amount,Theme.caption,.06f,.04f,.94f,.51f);
                    return;
                }
                Draw(tile.transform,icon,0,U(19),U(35),U(35));
                Caption(tile.transform,key+" "+amount,Theme.caption,.025f,.04f,.975f,.51f);
            }
            Account(-1,art.MenuPicture(Bread.Cheese),"판매",Count(slip.sold)+"개");
            Account(0,art.Tool("coin"),"매출",Count(slip.revenue));
            Account(1,art.Tool("flour"),"재료비",Count(slip.costs));
            float row=FirstY-2.55f*line-U(98);
            if (posted)
            {
                Line($"지점 {slip.shipped}개 · {Count(slip.branchRevenue)}골드 포함   급여 {Count(slip.wages)}골드",row,Theme.caption);
                row-=line;
            }
            string tips=slip.styleTips>0 ? $"   ·   창가 팁 {Count(slip.styleTips)}골드 포함" : "";
            Line($"진열 {Store.OnDisplay}/{Store.Capacity}개"+tips,row,Theme.caption);
            Line(MissingStock(),row-line,Theme.caption);
            var destination=Page.Mission;
            string action="목표 보기";
            string tip=Store.Mission.Ready ? "달성한 목표의 보상을 받아요." : "이어서 "+Objective(Store.Mission);
            if (!slip.Automatic)
            {
                tip="쉬었어요. 자동 보충을 켜 두세요.";
                action="자동 설정";
                destination=Page.Policy;
            }
            else if (slip.mode==ShopAbsence.ManualWork || Store.InBowl>0 || Store.Trial!=null)
                tip="준비하던 반죽과 재료를 확인해요.";
            else if (Store.Stranded!=Bread.None)
            {
                tip=Name(Store.Stranded)+" 재고를 다음 손님에게 소개해요.";
                action="영업 현황";
                destination=Page.Advice;
            }
            else if (slip.overBudget!=Bread.None)
            {
                tip=Name(slip.overBudget)+" 가격이 손님 예산을 넘었어요.";
                action="가격 조정";
                chosenBread=slip.overBudget;
                prior=Page.Floor;
                destination=Page.Price;
            }
            else if (Store.Refill().Problem==BakeProblem.Funds)
            {
                tip=Store.Sample ? "재료비 부족 · 무료 치즈빵을 구워요." :
                    "재료비 부족 · 빵 가격을 확인해요.";
                destination=Store.Sample ? Page.Book : Page.Ledger;
                action=Store.Sample ? "레시피 노트" : "오늘 장부";
            }
            else if (Store.OnDisplay==0 && Store.Step==BakeStep.Empty && Store.Refill().Count==0)
            {
                tip="목표 재고를 1개 이상으로 정해요.";
                action="메뉴 설정";
                destination=Page.Book;
            }
            Ribbon(tip,row-2.55f*line);
            Footer("Return action",action,()=>LeaveReturn(destination),-1,false);
            Footer("Continue service","영업 계속",()=>LeaveReturn(Page.Floor),1);
        }
    }
}
