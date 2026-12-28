using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int proposed, topUp;

        void Introduce()
        {
            choiceOrigin=page;
            ShowPage(Page.Introduce);
        }

        void IntroductionPage()
        {
            var id=Store.Stranded;
            if (id==Bread.None) { BackPage(); return; }
            Panel(MenuW,U(278));
            Title("다음 손님에게 소개");
            Draw(Leaf,art.MenuPicture(id),0,FirstY-U(40),U(74),U(74));
            Line($"{Name(id)} {Store.Stock(id)}개 남음   ·   판매가 {Store.Price(id)}골드",FirstY-U(98));
            int cap=Store.NextBudget(id);
            Ribbon(Store.PickInBudget(id) ?
                $"다음 손님 예산 {cap}골드 · 결제할 때 매출로 잡혀요." :
                $"다음 손님 예산 {cap}골드 · 비싸면 그냥 가실 수 있어요.",FirstY-U(149));
            Line("지금 손님의 "+Name(Store.Wanted)+" 주문은 놓쳐요.",FirstY-U(202));
            Line("한 분에게만 소개해요. 메뉴판과 가격표는 그대로예요.",FirstY-U(245),Theme.caption);
            Footer("Keep guest","기다리기",BackPage,-1,false);
            Footer("Send and introduce","보내고 소개하기",()=>
            {
                if (!Store.ShowNext(id)) { BackPage(); return; }
                Post(Foley.Page);
                ShowPage(Page.Floor);
                Notify("다음 손님 · "+Name(id)+" 한 개");
            },1);
        }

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
            Toast(selections!=0 ? $"{BakeryBusiness.MenuCount(selections)}종 · 목표 1개씩" :
                proposed==0 ? "기본 메뉴를 걸었어요" :
                $"다음 손님부터 {BakeryBusiness.MenuCount(proposed)}종");
        }

        void SupplyPage()
        {
            int choices=Store.ManualItems(proposed);
            int count=BakeryBusiness.MenuCount(choices), selected=BakeryBusiness.MenuCount(topUp);
            int space=Store.TargetSpace(proposed,topUp);
            string capacity=space<0 ? $"진열 {-space}칸 부족" :
                space==0 ? "진열대가 꽉 차요" : $"진열 여유 {space}칸";
            var plain=Store.EstimateBoard(proposed);
            var plan=topUp==0 ? plain : Store.EstimateBoard(proposed,refill:topUp);
            Grid(count,"보충할 빵",selected==0 ?
                $"보충 없이 최대 {plain.Covered}명 · 빵을 누르면 목표가 1개가 돼요." :
                $"목표 1개씩 {selected}종 · 판매 최대 {plain.Covered}→{plan.Covered}명 · {capacity}");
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
            string when=Store.PreviewTomorrow ? "내일 " : "";
            string hint=$"{when}예상 {from.Buyers}→{to.Buyers}명   ·   원가 뺀 이익 {Signed(from.Margin)}→{Signed(to.Margin)}";
            string title=proposed==0 ? "메뉴판 · 기본" : $"메뉴판 · {used}/{Store.MenuCapacity}종";
            if (proposed==Store.MenuSelection)
                hint=proposed==0 ?  $"최대 {Store.MenuCapacity}종 · 고르지 않으면 기본 메뉴예요." :
                    "모두 내리면 기본 메뉴로 돌아가요.";
            else if (Store.Automatic && (from.Uncovered>0 || to.Uncovered>0))
                hint=$"{when}판매 최대 {from.Covered}→{to.Covered}명 · 이익 {Signed(from.CoveredMargin)}→{Signed(to.CoveredMargin)}";
            else if (!Store.Automatic && (from.Uncovered>0 || to.Uncovered>0))
                hint=$"{when}모두 구우면 {from.Buyers}→{to.Buyers}명 · 이익 {Signed(from.Margin)}→{Signed(to.Margin)}";
            if (noGoal!=0) hint+=$"   ·   {noGoal}종 목표 0개";
            else if (Store.Automatic && proposed!=Store.MenuSelection && to.Uncovered>0)
                hint+=$" · {Name(to.FirstMissing)} 등 보충 필요";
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
