using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Button missionButton;
        Text missionLabel, missionCounter;

        Image missionTrack, missionLevel, missionIcon;
        void AddMissionButton()
        {
            missionButton=Key(service,"Mission",()=>ShowPage(Page.Mission),0,0,0,0,null,PaperRole.Card,true);
            var face=Face(missionButton);
            missionLabel=Caption(face,"",Theme.caption,.05f,.607f,.95f,.959f);
            missionCounter=Caption(face,"",Theme.smallButton,.05f,.299f,.95f,.625f);
            missionTrack=Gauge(face,"Goal track",0,0,U(BakeryTheme.SectionArt),Theme.gaugeHeight,Pigment.Cream200);
            Place(missionTrack.transform,.5f,0,0,Theme.gaugeHeight*.5f+BakeryTheme.Tight,
                U(BakeryTheme.SectionArt),Theme.gaugeHeight);
            missionLevel=Gauge(missionTrack.transform,"Goal progress",0,0,1,1,Pigment.Cheese400);
            missionIcon=Picture(face,"Reward",Theme.gift);
            missionIcon.rectTransform.anchorMin=new Vector2(.28f,.46f);
            missionIcon.rectTransform.anchorMax=new Vector2(.72f,.94f);
            missionIcon.rectTransform.offsetMin=missionIcon.rectTransform.offsetMax=Vector2.zero;
        }

        void PlaceAddition(BakehouseView room,float left,float below,float w,float h)
        {
            if (!preview || !preview.gameObject.activeSelf) return;
            float side=U(60), half=side*.5f, edge=half+Gap;
            var spot=room.WindowPoint(Store.FloorLevel==0 ? -4.85f : BakehouseView.WingX(0),.22f,1.16f);
            float x=Mathf.Clamp((spot.x-last.xMin)/scale,IconSize+edge,Safe.sizeDelta.x-edge);
            float y=Mathf.Clamp((last.yMax-spot.y)/scale,IconSize+edge,Safe.sizeDelta.y-ActionHeight-edge);
            // Measure both centres in top-left safe-area units. The preview
            // is decorative. Keep the goal and village tap targets fixed.
            if (x+edge>left && x-edge<left+w && y+edge>below && y-edge<below+h)
                y=below-edge>=IconSize+edge ? below-edge : below+h+edge;
            Place(preview.transform,0,1,x,-y,side,side);
        }

        void FitMissionButton(BakehouseView room=null)
        {
            missionButton.gameObject.SetActive(Store.Continuous);
            float w=Mathf.Max(Touch,U(100)), h=Mathf.Max(Touch,U(80)+Theme.gaugeHeight+8);
            float below=Mathf.Max(IconSize,U(68))+Gap;
            float left=0;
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
                float limit=Safe.sizeDelta.y-Mathf.Max(IconSize,U(68))-ActionHeight-2*Gap-h;
                // An expanded room can push the leftmost wing down into
                // the mission. Dock the card by the village entrance only
                // when that row is clear of the prep board and first seat.
                if (below>limit && Store.FloorLevel>0)
                {
                    float edge=IconSize+Gap+w+half;
                    if (Project(room.Camera.WorldToScreenPoint(BakehouseView.Centre(WorkPlace.Board))).x>edge &&
                        Project(room.SeatPoint(0)).x>edge)
                    {
                        left=IconSize+Gap;
                        limit=Safe.sizeDelta.y-ActionHeight-Gap-h;
                    }
                }
                below=Mathf.Min(below,limit);
                PlaceAddition(room,left,below,w,h);
            }
            Place(missionButton.transform,0,1,left+w/2,-below-h/2,w,h);
        }

        static string MissionName(ShopMission m) => m.Kind==MissionKind.Sell ? "판매" :
            m.Kind==MissionKind.Display ? "진열" : "매출";

        static string Objective(ShopMission m) => m.Kind==MissionKind.Revenue ?
            $"매출 {m.Target}골드 올리기" : $"빵 {m.Target}개 {MissionName(m)}하기";

        void UpdateMissionButton()
        {
            FitMissionButton();
            var m=Store.Mission;
            int dailyGold=Store.Visits.Reward;
            bool daily=dailyGold>0;
            int rewards=(m.Ready ? 1 : 0)+(daily ? 1 : 0);
            // The shortcut opens two independent receipts. Never imply that
            // tapping the HUD spends either claim or pays them both at once.
            Surface(missionButton).Paint(rewards>0 ? Pigment.Mint500 : Pigment.Cream100);
            Surface(missionButton).Hint=daily ? m.Ready ? "목표와 하루 기록에서 하나씩 받아요" :
                "하루 기록에서 보상을 받아요" : m.Ready ? "작은 목표에서 보상을 받아요" :
                Store.Visits.date>0 ? "작은 목표와 하루 기록" : "작은 목표";
            missionIcon.gameObject.SetActive(rewards>0);
            missionLabel.gameObject.SetActive(rewards==0);
            missionTrack.gameObject.SetActive(rewards==0);
            missionCounter.rectTransform.anchorMin=new Vector2(.05f,rewards>0 ? .02f : .299f);
            missionCounter.rectTransform.anchorMax=new Vector2(.95f,rewards>0 ? .46f : .625f);
            if (rewards>0)
            {
                missionCounter.text=rewards==2 ? "보상 2개" : !daily ? "목표 보상" :
                    dailyGold==VisitBook.FestivalGold ? "장터 보상" : "하루 보상";
                return;
            }
            Level(missionLevel,(float)m.Progress/m.Target,U(BakeryTheme.SectionArt),Theme.gaugeHeight);
            missionLabel.text=MissionName(m);
            missionCounter.text=m.Kind==MissionKind.Revenue ? (100*m.Progress/m.Target)+"%" : $"{m.Progress}/{m.Target}";
        }

        static string RemainingGoal(ShopMission m)
        {
            int left=m.Target-m.Progress;
            return m.Kind switch
            {
                MissionKind.Sell => $"빵 {left}개를 더 팔면 돼요.",
                MissionKind.Display => $"빵 {left}개를 더 진열해요.",
                _ => $"매출 {left}골드가 남았어요."
            };
        }

        void MissionPage()
        {
            var m=Store.Mission;
            int dailyGold=Store.Visits.Reward;
            bool both=m.Ready && dailyGold>0;
            bool showTotal=!m.Ready && Store.MissionGold>0;
            float h=U(BakeryTheme.Navigation), inset=U(BakeryTheme.ReadingInset);
            Panel(DialogW,h+2*inset+(showTotal ? 3 : 2)*TextRow);
            if (Store.Visits.date==0) Title("치즈의 작은 목표");
            else
            {
                Title("작은 목표");
                var daily=dailyGold>0 ?
                    SplitLink("Today","보상 보기",$"{dailyGold}골드",()=>ShowPage(Page.Daily)) :
                    TopLink("Today","하루 기록",()=>ShowPage(Page.Daily));
                Surface(daily).Hint=dailyGold>0 ? "하루 기록에서 보상 내역을 확인해요" : "하루 기록과 주간 장터";
                if (dailyGold>0) Surface(daily).Paint(Pigment.Mint500,true);
            }
            var card=Note("Goal",0,FirstY-h*.5f,Inner,h);
            var icon=m.Ready ? Theme.gift : m.Kind==MissionKind.Revenue ?
                art.Tool("coin") : art.RecipePicture(Store.Featured.Id);
            float size=h-2*inset;
            Draw(card.transform,icon,-(Inner-size)*.5f+inset,0,size,size);
            float center=(size+inset)*.5f;
            float w=Inner-2*(center+inset);
            Label(card.transform,Objective(m),Theme.button,center,TextRow,w,TextRow,TextAnchor.MiddleLeft);
            var bar=Gauge(card.transform,"Progress",center,0,w,Theme.gaugeHeight,Pigment.Cream200);
            var done=Gauge(bar.transform,"Done",0,0,1,1,m.Ready ? Pigment.Mint500 : Pigment.Cheese400);
            Level(done,(float)m.Progress/m.Target,w,Theme.gaugeHeight);
            string state=m.Ready ? "달성" : $"보상 {m.Reward}골드";
            Label(card.transform,$"{m.Progress} / {m.Target}   ·   {state}",Theme.caption,
                center,-TextRow,w,TextRow,TextAnchor.MiddleLeft);

            // The next task only starts on collection. Never send the player
            // back to work on a full progress bar or imply a combined payment.
            float y=FirstY-h-inset-.5f*TextRow;
            string next=$"다음 목표   {Objective(Store.NextMission)}";
            ReadingLine(m.Ready ? next : RemainingGoal(m),y);
            if (showTotal)
            {
                y-=TextRow;
                ReadingLine($"오늘 받은 목표 보상   {Count(Store.MissionGold)}골드",y,Theme.smallButton);
            }
            string hint=!m.Ready ? next : !Store.CanClaimMission ? "지갑이 가득 찼어요. 골드를 먼저 써 주세요." :
                both ? "위의 보상은 하루 기록에서 따로 받아요." : "보상을 받으면 다음 목표가 시작돼요.";
            hintLine=ReadingLine(hint,y-TextRow,Theme.smallButton);
            hintLine.color=Theme[Pigment.Cocoa600];
            if (m.Ready)
            {
                Footer("Back to shop","영업 계속",()=>ShowPage(Page.Floor),-1,false);
                string claim=both ? $"목표 {m.Reward}골드 받기" : $"{m.Reward}골드 받기";
                var reward=Footer("Claim mission",claim,()=>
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
            float line=Mathf.Min(TextRow,(FirstY-FooterY-ActionHeight/2-Gap-U(100))/(posted ? 7.2f : 6.2f));
            Title("자리 비운 동안");
            string state=!slip.Automatic ? "자동 꺼짐" : slip.Capped ?
                $"최대 {slip.Limit/3600}시간 정산" : "자동 영업";
            float catSize=2*line;
            float left=-Inner*.5f+catSize+U(BakeryTheme.ReadingInset);
            float head=Inner*.5f-left;
            var cat=art.Tool(slip.Automatic ? "pose_wave" : "pose_sleepy");
            Draw(Leaf,cat,-Inner*.5f+line,FirstY-line,catSize,catSize,"Cheese");
            var duration=Label(Leaf,$"{Duration(slip.elapsed)} 경과   ·   {state}",Theme.caption,
                left+head*.5f,FirstY-line*.38f,head,line,TextAnchor.MiddleLeft);
            duration.color=Theme[Pigment.Cocoa600];
            Label(Leaf,$"잔액 변화   {Signed(slip.Net)}골드",Theme.button,left+head*.5f,FirstY-line*1.58f,
                head,Mathf.Max(line,TextRow),TextAnchor.MiddleLeft);
            float step=(Inner+Theme.cardGap)/3;
            void Account(int column,Sprite icon,string key,string amount)
            {
                float width=step-Theme.cardGap;
                var tile=Note(key,column*step,FirstY-2*line-U(48),width,U(88));
                // On short phones the material cost can fill the entire row.
                // Keep the three totals aligned and give each number its own line.
                if (height/pixelsPerPoint<=Acceptance.CompactHeight || width<U(136))
                {
                    Draw(tile.transform,icon,-width*.28f,U(16),U(28),U(28));
                    Caption(tile.transform,key,Theme.caption,.36f,.45f,.96f,.94f);
                    Caption(tile.transform,amount,Theme.caption,.06f,.04f,.94f,.51f);
                    return;
                }
                Draw(tile.transform,icon,0,U(20),U(36),U(36));
                Caption(tile.transform,key+" "+amount,Theme.caption,.025f,.04f,.975f,.51f);
            }
            Account(-1,art.RecipePicture(Bread.Cheese),"판매",Count(slip.sold)+"개");
            Account(0,art.Tool("coin"),"매출",Count(slip.revenue));
            Account(1,art.IngredientPicture(Ingredient.Flour),"재료비",Count(slip.costs));
            float row=FirstY-2.55f*line-U(100);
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
