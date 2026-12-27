using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int proposed, topUp;

        void PostBoard(int selections)
        {
            if (!Store.PostMenu(proposed,selections))
            {
                ShowPage(Page.Menu);
                Toast("목표가 달라졌어요. 다시 골라 주세요.");
                return;
            }
            Post(1.28f);
            ShowPage(Page.Advice);
            Toast(selections!=0 ? $"선택한 {BakeryBusiness.MenuCount(selections)}종 · 목표 1개씩" :
                proposed==0 ? "기본 메뉴로 돌아왔어요" :
                $"메뉴 {BakeryBusiness.MenuCount(proposed)}종 · 받은 주문은 그대로예요");
        }

        void SupplyPage()
        {
            int choices=Store.ManualItems(proposed);
            int count=BakeryBusiness.MenuCount(choices), selected=BakeryBusiness.MenuCount(topUp);
            int space=Store.TargetSpace(proposed,topUp);
            string capacity=space<0 ? $"진열 {-space}칸 부족 · 팔리면 보충" :
                space==0 ? "진열대가 꽉 차요" : $"진열 여유 {space}칸";
            Grid(count,"보충할 빵",selected==0 ?
                "목표가 0개예요. 눌러서 1개씩 보충하거나 그대로 적용해요." :
                $"선택한 {selected}종만 목표 1개   ·   {capacity}");
            var apply=TopLink("Post goals",selected==0 ? "그대로 적용" : "보충 적용",()=>PostBoard(topUp));
            Surface(apply).Paint(Pigment.Cheese400);
            int index=0;
            foreach (var r in ShopMenu.All)
            {
                int mask=1<<(int)r.Id;
                if ((choices&mask)==0) continue;
                RecipeCard(r,index++,count,(topUp&mask)!=0,()=>
                {
                    topUp^=mask;
                    ShowPage(Page.Supply);
                });
            }
        }

        void MenuPage()
        {
            int count=0;
            foreach (var r in ShopMenu.All)
                if (Store.Known(r.Id)) count++;
            int noGoal=BakeryBusiness.MenuCount(Store.ManualItems(proposed));
            int used=BakeryBusiness.MenuCount(proposed);
            var from=Store.EstimateBoard(Store.MenuSelection);
            var to=Store.EstimateBoard(proposed);
            string hint=$"예상 {from.Buyers}→{to.Buyers}명   ·   원가 뺀 이익 {Signed(from.Margin)}→{Signed(to.Margin)}";
            string title=proposed==0 ? "메뉴판 · 기본" : $"메뉴판 · {used}/{Store.MenuCapacity}종";
            if (proposed==Store.MenuSelection)
                hint=proposed==0 ?  $"최대 {Store.MenuCapacity}종 · 고르지 않으면 기본 메뉴예요." :
                    "내린 빵은 보충을 쉬어요. 모두 내리면 기본 메뉴예요.";
            if (noGoal!=0) hint+=$"   ·   {noGoal}종 목표 0개";
            Grid(count,title,hint);
            var post=TopLink("Post menu",noGoal>0 ? "보충 검토" : "적용하기",()=>
            {
                if (noGoal==0) { PostBoard(0); return; }
                topUp=0;
                ShowPage(Page.Supply);
            });
            if (proposed==Store.MenuSelection && noGoal==0) Disabled(post,"바꿀 메뉴를 먼저 골라요");
            else Surface(post).Paint(Pigment.Cheese400);
            int index=0;
            foreach (var r in ShopMenu.All)
            {
                if (!Store.Known(r.Id)) continue;
                int mask=1<<(int)r.Id;
                RecipeCard(r,index++,count,(proposed&mask)!=0,()=>
                {
                    if (!Store.CanList(proposed^mask))
                    {
                        Toast($"지금은 {Store.MenuCapacity}종까지 · 한 가지를 먼저 내려요");
                        return;
                    }
                    proposed^=mask;
                    ShowPage(Page.Menu);
                });
            }
        }
    }
}
