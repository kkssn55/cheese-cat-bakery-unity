using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Button missionButton;
        Text missionLabel, missionCounter;
        float lastRailWidth;

        void AddMissionButton()
        {
            missionButton=Press(service,"Mission",Ivory,()=>ShowPage(Page.Mission));
            Glaze(missionButton.image,54);
            missionLabel=Caption(missionButton.transform,"",15,.08f,.52f,.92f,.90f);
            missionCounter=Caption(missionButton.transform,"",16,.07f,.16f,.93f,.54f);
        }

        // The bench ends at 373 and the door starts 121.5 points from the right. An iPad and the
        // smallest phones have no room between them, so there the goal stands on the bench's left end,
        // over bare floor: clear of the ingredients, the table and the guests in every size of shop.
        void FitMissionButton()
        {
            lastRailWidth=Safe.sizeDelta.x;
            float gap=lastRailWidth-373-121.5f;
            missionButton.gameObject.SetActive(Store.Continuous);
            if (gap>=56) Place(missionButton.transform,0,0,373+gap/2,39,Mathf.Min(96,gap-6),54);
            else Place(missionButton.transform,0,0,30,101,54,54);
        }

        static string MissionName(ShopMission m) => m.Kind==MissionKind.Sell ? "판매" :
            m.Kind==MissionKind.Display ? "진열" : "매출";

        static string Objective(ShopMission m) => m.Kind==MissionKind.Revenue ?
            $"매출 {m.Target}골드 올리기" : $"빵 {m.Target}개 {MissionName(m)}하기";

        void UpdateMissionButton()
        {
            FitMissionButton();
            var m=Store.Mission;
            missionButton.image.sprite=m.Ready ? Honey : Ivory;
            missionLabel.text=m.Ready ? "완료" : MissionName(m);
            missionCounter.text=m.Ready ? "받기" : m.Kind==MissionKind.Revenue ?
                (100*m.Progress/m.Target)+"%" : $"{m.Progress}/{m.Target}";
        }

        void MissionPage()
        {
            var m=Store.Mission;
            Title("치즈의 작은 목표");
            var icon=m.Ready ? art.Tool("check") : m.Kind==MissionKind.Revenue ?
                art.Tool("coin") : art.MenuPicture(Store.Featured.Id);
            Art(Leaf,icon,-145,45,61,56);
            InkAt(Leaf,Objective(m),22,26,58,255,32);
            InkAt(Leaf,$"{m.Progress} / {m.Target}    ·    보상 {m.Reward}골드",18,26,26,268,27);
            Line(!m.Ready ? "매장에 있을 때만 쌓여요. 자동 보충도 포함돼요." :
                Store.CanClaimMission ? "목표 달성! 보상을 받으면 다음 목표가 시작돼요." :
                "지갑이 가득 찼어요. 골드를 쓴 뒤 받아 주세요.",-9,16);
            Line($"다음은 {Objective(Store.NextMission)}    ·    오늘 받은 보상 {Store.MissionGold}골드",-40,16);
            if (m.Ready)
            {
                Choice("Claim mission",$"{m.Reward}골드 받기",-92,-93,176,()=>
                {
                    if (!Store.ClaimMission(m.Id)) return;
                    Post(Foley.Reward);
                    Notify($"목표 보상 +{m.Reward}골드");
                    ShowPage(Page.Mission);
                }).interactable=Store.CanClaimMission;
            }
            else Choice("Mission policy","자동 설정",-92,-93,176,()=>ShowPage(Page.Policy));
            Choice("Back to shop","영업 계속",92,-93,162,()=>ShowPage(Page.Floor),Mint);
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
                if (goal==0) continue;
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
            Title("자리 비운 동안");
            string state=!slip.Automatic ? "자동 꺼짐" : slip.Capped ?
                $"최대 {BakeryBusiness.OfflineCap/3600}시간 정산" : "자동 영업";
            Line($"{Duration(slip.elapsed)} 경과  ·  {state}  ·  잔액 변화 {Signed(slip.Net)}골드",69,16);
            Art(Leaf,art.MenuPicture(Bread.Cheese),-182,34,32,29);
            InkAt(Leaf,$"판매 {slip.sold}개",17,-118,34,96,26);
            Art(Leaf,art.Tool("coin"),-52,34,23,23);
            InkAt(Leaf,$"매출 {slip.revenue}",17,10,34,101,26);
            Art(Leaf,art.Tool("flour"),82,34,29,29);
            InkAt(Leaf,$"재료비 {slip.costs}",17,151,34,105,26);
            bool posted = slip.shipped>0 || slip.wages>0;
            if (posted)
                Line($"판매 중 지점 {slip.shipped}개 · {slip.branchRevenue}골드 포함    급여 {slip.wages}골드",7,15);
            Line($"진열 {Store.OnDisplay}/{Store.Capacity}개    ·    {MissingStock()}",posted ? -18 : 0,posted ? 15 : 17);
            var destination=Page.Mission;
            string action="목표 보기";
            string tip=Store.Mission.Ready ? "달성한 목표의 보상을 받아요." : "이어서 "+Objective(Store.Mission);
            if (!slip.Automatic)
            {
                tip="영업을 쉬었어요. 다음엔 자동 보충을 켜 두세요.";
                action="자동 설정";
                destination=Page.Policy;
            }
            else if (slip.mode==ShopAbsence.ManualWork || Store.InBowl>0 || Store.Trial!=null)
                tip="직접 준비하던 반죽과 재료를 확인해 주세요.";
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
                tip=Store.Sample ? "재료비 부족 · 치즈빵 한 개를 무료로 구워요." :
                    "재료비 부족 · 진열한 빵의 가격을 확인해요.";
                destination=Store.Sample ? Page.Book : Page.Ledger;
                action=Store.Sample ? "레시피 노트" : "오늘 장부";
            }
            else if (Store.OnDisplay==0 && Store.Step==BakeStep.Empty && Store.Refill().Count==0)
            {
                tip="판매할 빵의 목표 재고를 1개 이상으로 정해요.";
                action="메뉴 설정";
                destination=Page.Book;
            }
            Line(tip,posted ? -44 : -37,posted ? 16 : 17);
            Choice("Return action",action,-92,-92,169,()=>LeaveReturn(destination),Mint);
            Choice("Continue service","영업 계속",92,-92,169,()=>LeaveReturn(Page.Floor));
        }
    }
}
