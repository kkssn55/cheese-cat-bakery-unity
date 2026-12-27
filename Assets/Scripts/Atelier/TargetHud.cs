using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        void TargetPage()
        {
            var id=chosenBread;
            int current=Store.Goal(id), selected=current;
            Panel(MenuW,2*Row+4*TextRow);
            Title(Name(id)+" 보충 목표");
            var quantity=Line("",FirstY-.5f*TextRow);
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            float edge=Inner/2-Touch/2;
            var less=Key(Leaf,"Fewer loaves",()=>{},-edge,y,Touch,ActionHeight,"-");
            var more=Key(Leaf,"More loaves",()=>{},edge,y,Touch,ActionHeight,"+");
            var bar=PaperSlider("Target stock",-edge+Touch/2+Gap,edge-Touch/2-Gap,y,ActionHeight,Store.Capacity);
            bar.SetValueWithoutNotify(current);
            less.RepeatPreview=more.RepeatPreview=true;
            less.onClick.AddListener(()=>bar.value--);
            more.onClick.AddListener(()=>bar.value++);
            float row=y-ActionHeight/2-Gap;
            var accounted=Line("",row-.5f*TextRow,Theme.caption);
            var bill=Line("",row-1.56f*TextRow,Theme.caption);
            var notice=hintLine=Line("",row-2.62f*TextRow,Theme.caption);
            Footer("Keep target","유지하기",BackPage,-1,false);
            var set=Footer("Set target","목표 바꾸기",()=>
            {
                if (Store.Goal(id)!=current || !Store.SetGoal(id,selected)) return;
                Post(Foley.Page);
                ShowPage(Page.Price);
                Toast(Name(id)+" · "+(selected==0 ? "자동 보충 쉬기" : $"보충 목표 {selected}개"));
            },1);
            void Refresh(float value)
            {
                selected=Mathf.RoundToInt(value);
                var plan=Store.EstimateGoal(id,selected);
                quantity.text=$"지금 목표 {current}개   ·   새 목표 {selected}개";
                accounted.text=$"진열 {plan.Stock}개   ·   만드는 중 {plan.Making}개   ·   부족 {plan.Missing}개";
                bill.text=selected==0 ? "이 빵은 직접 구울 때만 만들어요." :
                    !plan.Active ? "메뉴에 올리거나 자동 납품을 켜면 보충해요." :
                    plan.Missing==0 ? "이미 준비한 빵으로 충분해요." :
                    Store.Space==0 ? "빈자리가 생기면 구울 수 있어요." :
                    plan.Batch==0 ? "재료비가 모자라요." :
                    $"지금 한 판에 {plan.Batch}개 가능   ·   재료비 {Count(plan.Bill)}골드";
                notice.text=selected<plan.Paid ? "이미 만든 빵과 굽는 중인 빵은 그대로 둬요." :
                    !Store.Automatic ? "자동 보충이 꺼져 있어요. 목표만 바뀌어요." :
                    plan.SpaceAtTargets<0 ? $"전체 목표까지 진열 {-plan.SpaceAtTargets}칸 부족 · 팔리면 보충" :
                    plan.SpaceAtTargets==0 ? "전체 목표를 채우면 진열대가 꽉 차요." :
                    $"전체 목표를 채우면 {plan.SpaceAtTargets}칸 남아요.";
                less.interactable=selected>0;
                more.interactable=selected<Store.Capacity;
                Surface(less).Hint="0개면 이 빵은 자동으로 굽지 않아요";
                Surface(more).Hint=$"진열대에 {Store.Capacity}개까지 들어가요";
                set.interactable=current!=selected;
                Surface(set).Hint=set.interactable ? null : "지금 설정과 같아요";
            }
            bar.onValueChanged.AddListener(Refresh);
            Refresh(current);
        }
    }
}
