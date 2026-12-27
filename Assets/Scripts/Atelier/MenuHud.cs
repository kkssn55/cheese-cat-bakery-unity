using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int proposed;

        void MenuPage()
        {
            int count=0, noGoal=0;
            foreach (var r in ShopMenu.All)
            {
                if (!Store.Known(r.Id)) continue;
                count++;
                if ((proposed & (1<<(int)r.Id))!=0 && Store.Goal(r.Id)==0) noGoal++;
            }
            int used=BakeryBusiness.MenuCount(proposed);
            var from=Store.EstimateBoard(Store.MenuSelection);
            var to=Store.EstimateBoard(proposed);
            string hint=$"예상 {from.Buyers}→{to.Buyers}명   ·   원가 뺀 이익 {Signed(from.Margin)}→{Signed(to.Margin)}";
            string title=proposed==0 ? "메뉴판 · 기본" : $"메뉴판 · {used}/{Store.MenuCapacity}종";
            if (proposed==Store.MenuSelection)
                hint=proposed==0 ?  $"최대 {Store.MenuCapacity}종 · 고르지 않으면 기본 메뉴예요." :
                    "내린 빵은 보충을 쉬어요. 모두 내리면 기본 메뉴예요.";
            if (noGoal!=0 && Store.Automatic) hint+=$"   ·   {noGoal}종 목표 0개";
            Grid(count,title,hint);
            var post=TopLink("Post menu","적용하기",()=>
            {
                if (!Store.PostMenu(proposed)) return;
                Post(1.28f);
                ShowPage(Page.Advice);
                Toast(proposed==0 ? "기본 메뉴로 돌아왔어요" : $"메뉴 {used}종 · 받은 주문은 그대로예요");
            });
            if (proposed==Store.MenuSelection) Disabled(post,"바꿀 메뉴를 먼저 골라요");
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
