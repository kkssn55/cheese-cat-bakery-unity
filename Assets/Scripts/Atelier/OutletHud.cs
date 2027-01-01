using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int outlet,proposedOrder;
        bool raiseTarget;
        Page offersFrom=Page.Dispatch;

        void OpenOrders(int site)
        {
            outlet=site;
            proposedOrder=Store.Orders(site).next;
            raiseTarget=false;
            ShowPage(Page.Offers);
        }

        string DispatchCost(int pick,int target)
        {
            var supply=Store.EstimateDispatchGoal(outlet,pick);
            string goal=$"목표 {target}개";
            if (supply.SpaceAtTargets<0) return $"{goal}로 올리면 진열 {-supply.SpaceAtTargets}칸 부족 · 팔리면 보충해요.";
            if (supply.Missing==0) return $"{goal} · 이미 준비한 빵이 있어요. 더 굽지 않아요.";
            if (supply.Batch==0)
            {
                var id=BakeryBusiness.Terms(outlet,pick).Bread;
                int shortfall=Store.BatchCost(ShopMenu.Get(id),1)-Store.Cash;
                return $"{goal} · 한 개를 구우려면 {shortfall}골드 더 필요해요.";
            }
            return $"{goal} · 지금 {supply.Batch}개 구우면 재료비 {supply.Bill}골드";
        }

        // Quoted prices only apply to this outlet. Preview ingredient margin
        // separately from the counter's remaining tickets and yesterday's sales.
        void OffersPage()
        {
            Panel(GridW,U(332));
            bool tomorrow=Store.Dispatches(outlet)>0;
            var current=Store.Orders(outlet);
            int pick=proposedOrder;
            var choice=BakeryBusiness.Terms(outlet,pick);
            int goal=Store.Goal(choice.Bread), suggested=Store.DispatchGoal(choice.Bread);
            bool topUp=!tomorrow && goal<suggested && (suggested>1 || Store.AutoShip(outlet));
            bool changeGoal=topUp && raiseTarget;
            Title(SiteName(outlet)+(topUp ? " · 납품" : outlet==0 ? "   ·   출근길 포장" : "   ·   소풍 간식"));
            if (topUp)
            {
                var option=TopLink("Order target",changeGoal ? $"선택 {suggested}개" : $"목표 {goal}→{suggested}",()=>
                {
                    raiseTarget=!raiseTarget;
                    ShowPage(Page.Offers);
                },PaperRole.Tab);
                if (changeGoal)
                {
                    Surface(option).Paint(Pigment.Mint500,true);
                    Surface(option).Hint=$"원래 목표 {goal}개로 돌아가요";
                }
            }
            Line(tomorrow ? "오늘 납품한 빵은 그대로 두고 내일부터 바꿔요." :
                changeGoal ? DispatchCost(pick,suggested) :
                topUp && suggested==1 ? "자동 납품하려면 목표가 필요해요. 위에서 선택해요." :
                topUp ? $"본점 손님 몫까지 목표 {suggested}개 추천 · 위에서 선택해요." :
                "첫 납품 전이라 지금 바꿀 수 있어요.",FirstY-U(16),Theme.body);
            float h=Mathf.Min(U(188),AlbumSpace-U(120));
            float y=FirstY-U(40)-h*.5f;
            for (int i=0;i<BakeryBusiness.OffersPerBranch;i++)
            {
                int index=i;
                var offer=BakeryBusiness.Terms(outlet,i);
                bool known=Store.CanOrder(outlet,i);
                var card=Key(Leaf,"Offer "+i,()=>
                {
                    if (proposedOrder!=index) raiseTarget=false;
                    proposedOrder=index;
                    ShowPage(Page.Offers);
                },(i-1)*StepX,y,CardW,h,null,PaperRole.Card);
                var row=Face(card);
                // Use three full lines even when the price has two digits.
                float size=Mathf.Min(U(BakeryTheme.HeadingArt),h-U(120));
                Draw(row,art.RecipePicture(offer.Bread),0,(h-size)*.5f-U(8),size,size);
                Label(row,Name(offer.Bread),Theme.body,0,-h/2+U(96),CardW-U(16),TextRow,TextAnchor.MiddleCenter,true);
                CoinLabel(row,$"{offer.Price}골드 × {offer.Pieces}개",0,-h/2+U(56),CardW-U(16),U(24),Theme.caption,TextRow);
                string line=!known ? "레시피 필요" : i==current.next ? tomorrow ? "내일 계약" : "오늘 계약" :
                    $"최대 매출 {offer.Pieces*offer.Price}";
                Label(row,line,Theme.caption,0,-h/2+U(20),CardW-U(12),TextRow);
                if (!known)
                {
                    Symbol(row,Theme.padlock,-CardW*.35f,h*.5f-U(24),U(32),Pigment.Cocoa600);
                    Disabled(card,Name(offer.Bread)+"을 먼저 배워요");
                }
                else Selected(card,i==proposedOrder);
            }

            int margin=choice.Pieces*(choice.Price-Store.Cost(ShopMenu.Get(choice.Bread)));
            float top=y-h*.5f;
            Line($"오늘 원가로 모두 팔면   ·   매출 {choice.Pieces*choice.Price}   ·   이익 {Signed(margin)}골드",
                top-U(20),Theme.caption);
            int inStore=Store.Stock(choice.Bread);
            int sending=Store.AvailableToShip(outlet,pick);
            string stock=tomorrow ? $"현재 재고 {inStore}개 · 자동 목표 {Store.Goal(choice.Bread)}개   ·   내일 다시 계산해요" :
                inStore==0 ? $"{Name(choice.Bread)} 진열 전 · 현재 자동 목표 {goal}개" :
                sending==0 && Store.Spare(choice.Bread)>0 ? "지갑에 자리가 없어요. 먼저 투자할 곳을 골라 보세요." :
                sending==0 ? Store.PreviewTomorrow ? "마지막 한 개는 내일 첫 손님 몫이에요." :
                    "남은 한 개는 본점 손님 몫이에요." :
                $"지금 {sending}개 납품 시 +{sending*choice.Price}골드   ·   본점에 {inStore-sending}개 남아요";
            Line(stock,top-U(56),Theme.body);
            Footer("Back to outlets",offersFrom==Page.Growth ? "돌아가기" : "납품표",BackPage,-1,false);
            var apply=Footer("Sign order",changeGoal ? pick==current.next ? "목표만 적용" : "조건과 목표 적용" :
                tomorrow ? "내일부터 변경" : "계약 바꾸기",()=>
            {
                if (!Store.Order(outlet,pick)) return;
                if (changeGoal) Store.SetGoal(choice.Bread,suggested);
                Post(Foley.Page);
                ShowPage(offersFrom);
                Toast(changeGoal ? $"{Name(choice.Bread)} 목표 {suggested}개 · {SiteName(outlet)}" :
                    SiteName(outlet)+(tomorrow ? " · 내일부터 " : " · 오늘부터 ")+Name(choice.Bread));
            },1);
            if (pick==current.next && !changeGoal) Disabled(apply,topUp ? "위에서 목표를 선택해요" : "다른 납품 조건을 골라요");
        }
    }
}
