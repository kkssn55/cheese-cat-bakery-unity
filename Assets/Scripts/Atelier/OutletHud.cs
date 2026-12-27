using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int outlet,proposedOrder;
        bool raiseTarget;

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
            bool topUp=!tomorrow && goal<suggested && suggested>1;
            bool changeGoal=topUp && raiseTarget;
            Title(SiteName(outlet)+(topUp ? " · 납품" : outlet==0 ? "   ·   출근길 포장" : "   ·   소풍 간식"));
            if (topUp)
            {
                var option=TopLink("Order target",$"목표 {goal}→{suggested}",()=>
                {
                    raiseTarget=!raiseTarget;
                    ShowPage(Page.Offers);
                });
                if (changeGoal) Surface(option).Paint(Pigment.Cheese400,true);
            }
            Line(tomorrow ? "오늘 납품한 빵은 그대로 두고 내일부터 바꿔요." :
                changeGoal ? $"확인하면 본점 {Name(choice.Bread)} 목표도 {suggested}개로 올려요." :
                topUp ? $"본점 손님 몫까지 목표 {suggested}개 추천 · 왼쪽 위에서 선택해요." :
                "첫 납품 전이라 지금 바꿀 수 있어요.",FirstY-U(17),Theme.caption);
            float h=Mathf.Min(U(186),AlbumSpace-U(120));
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
                float size=Mathf.Min(U(78),h-U(88));
                Draw(row,art.MenuPicture(offer.Bread),0,(h-size)*.5f-U(5),size,size);
                Label(row,Name(offer.Bread),Theme.body,0,-h/2+U(72),CardW-U(14),U(32),TextAnchor.MiddleCenter,true);
                Label(row,$"{offer.Price}골드 × {offer.Pieces}개",Theme.caption,0,-h/2+U(44),CardW-U(10),U(27));
                string line=!known ? "레시피 필요" : i==current.next ? tomorrow ? "내일 납품" : "지금 납품" :
                    $"최대 매출 {offer.Pieces*offer.Price}";
                Label(row,line,Theme.caption,0,-h/2+U(18),CardW-U(12),U(27));
                if (!known) Disabled(card,Name(offer.Bread)+"을 먼저 배워요");
                else if (i==proposedOrder)
                {
                    Surface(card).Paint(Pigment.Cheese400,true);
                    Symbol(row,art.Tool("check"),CardW*.355f,h*.5f-U(22),U(29),Pigment.Cocoa900);
                }
            }

            int margin=choice.Pieces*(choice.Price-Store.Cost(ShopMenu.Get(choice.Bread)));
            float top=y-h*.5f;
            Line($"오늘 원가로 모두 팔면   ·   매출 {choice.Pieces*choice.Price}   ·   이익 {Signed(margin)}골드",
                top-U(21),Theme.caption);
            int inStore=Store.Stock(choice.Bread), free=Store.Spare(choice.Bread);
            int sending=Mathf.Min(choice.Pieces,free);
            string stock=tomorrow ? $"현재 재고 {inStore}개 · 자동 목표 {Store.Goal(choice.Bread)}개   ·   내일 다시 계산해요" :
                inStore==0 ? $"{Name(choice.Bread)} 진열 전 · 현재 자동 목표 {goal}개" :
                sending==0 ? "남은 한 개는 본점 손님 몫이에요." :
                $"지금 {inStore}개 중 {sending}개를 보내면   ·   본점에 {inStore-sending}개 남아요";
            Line(stock,top-U(57),Theme.caption);
            Footer("Back to outlets","납품표",BackPage,-1,false);
            var apply=Footer("Sign order",changeGoal ? pick==current.next ? "목표만 적용" : "조건과 목표 적용" :
                tomorrow ? "내일부터 변경" : "지금 변경",()=>
            {
                if (!Store.Order(outlet,pick)) return;
                if (changeGoal) Store.SetGoal(choice.Bread,suggested);
                Post(Foley.Page);
                ShowPage(Page.Dispatch);
                Toast(changeGoal ? $"{Name(choice.Bread)} 목표 {suggested}개 · {SiteName(outlet)} 납품" :
                    SiteName(outlet)+(tomorrow ? " · 내일부터 " : " · 오늘부터 ")+Name(choice.Bread));
            },1);
            if (pick==current.next && !changeGoal) Disabled(apply,topUp ? "왼쪽 위에서 목표를 선택해요" : "다른 납품 조건을 골라요");
        }
    }
}
