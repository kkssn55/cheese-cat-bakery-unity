using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Page shelfFrom;

        string ShelfSummary()
        {
            var s=Store.InspectShelf();
            return Store.Automatic ? $"목표 {s.Needed}칸 · 현재 {s.Capacity}칸" : $"사용 {s.Used}칸 · 현재 {s.Capacity}칸";
        }

        string ShelfImpact()
        {
            var s=Store.InspectShelf();
            if (!Store.Automatic) return $"지금 {s.Used}/{s.Capacity}칸 사용 · 설치하면 {BakeryBusiness.LargeCase}칸";
            if (s.Remaining>=0) return $"목표까지 {s.Needed}칸 · 지금 {s.Capacity}칸으로 충분해요";
            string after=s.AfterUpgrade<0 ? $"설치해도 {-s.AfterUpgrade}칸 부족" :
                s.AfterUpgrade==0 ? "설치하면 꼭 맞아요" : $"설치하면 {s.AfterUpgrade}칸 여유";
            return $"목표까지 {-s.Remaining}칸 부족 · {after}";
        }

        bool ShelfLink()
        {
            var plan=Store.InspectShelf();
            if (!plan.CanTrim) return false;
            TopLink("Review shelf","목표 조정",()=>
            {
                shelfFrom=page;
                chosenBread=plan.Choice;
                ShowPage(Page.ShelfGoal);
            });
            return true;
        }

        void TicketGoal()
        {
            if (!run.CanRefillTicket) return;
            ticketFrom=page;
            chosenBread=Store.Wanted;
            ShowPage(Page.TicketGoal);
        }

        void TargetPage()
        {
            var id=chosenBread;
            bool compare=page==Page.CompareGoal, ticket=page==Page.TicketGoal;
            int day=Store.Day, completed=Store.Completed;
            bool shelf=page==Page.ShelfGoal;
            var offer=shelf ? Store.InspectShelf() : default;
            if (shelf && (!offer.CanTrim || offer.Choice!=id)) { ShowPage(shelfFrom); return; }
            var c=Store.RecentChange;
            if (compare && !Store.CompareRefill(c,id,0,out _,out _,out _)) { ShowPage(Page.Compare); return; }
            int current=Store.Goal(id), selected=shelf ? offer.Suggested : compare || ticket ? 1 : current;
            Panel(MenuW,2*Row+4*TextRow);
            Title(Name(id)+(shelf ? " 목표 조정" : compare ? " 보충 비교" : " 보충 목표"));
            var quantity=Line("",FirstY-.5f*TextRow);
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            float edge=Inner/2-Touch/2;
            var less=Key(Leaf,"Fewer loaves",()=>{},-edge,y,Touch,ActionHeight,"-");
            var more=Key(Leaf,"More loaves",()=>{},edge,y,Touch,ActionHeight,"+");
            var bar=PaperSlider("Target stock",-edge+Touch/2+Gap,edge-Touch/2-Gap,y,ActionHeight,Store.Capacity);
            if (shelf)
            {
                bar.minValue=offer.Minimum;
                bar.maxValue=current;
            }
            bar.SetValueWithoutNotify(selected);
            less.RepeatPreview=more.RepeatPreview=true;
            less.onClick.AddListener(()=>bar.value--);
            more.onClick.AddListener(()=>bar.value++);
            float row=y-ActionHeight/2-Gap;
            var accounted=Line("",row-.5f*TextRow,Theme.caption);
            var bill=Line("",row-1.56f*TextRow,Theme.caption);
            var notice=hintLine=Line("",row-2.62f*TextRow,Theme.caption);
            Footer("Keep target",compare || ticket || shelf ? "취소" : "유지하기",BackPage,-1,false);
            var set=Footer("Set target",compare || shelf ? "목표만 바꾸기" : ticket ? "자동 보충 시작" : "목표 바꾸기",()=>
            {
                if (shelf)
                {
                    bool changed=Store.TrimShelf(offer,selected);
                    if (changed) Post(Foley.Page);
                    // A quick second tap must never buy the case.
                    ShowPage(shelfFrom==Page.Plan ? Page.Advice : Page.Equipment);
                    Toast(changed ? $"{Name(id)} 목표 {selected}개 · 지출 없음" : "진열 수량이 달라졌어요.");
                    return;
                }
                if (ticket)
                {
                    bool applied=run.SetTicketGoal(day,completed,id,selected);
                    ShowPage(Page.Floor);
                    if (applied) Post(Foley.Page);
                    Notify(applied ? $"{Name(id)} · 자동 보충 목표 {selected}개" : "주문이 달라졌어요. 다시 확인해요.");
                    return;
                }
                if (compare)
                {
                    bool changed=Store.ApplyRefill(c,id,selected);
                    if (changed) Post(Foley.Page);
                    ShowPage(Page.Compare);
                    Toast(changed ? $"{Name(id)} 목표 {selected}개 · 가격과 메뉴는 그대로예요." : "보충 조건이 달라졌어요.");
                    return;
                }
                if (Store.Goal(id)!=current || !Store.SetGoal(id,selected)) return;
                Post(Foley.Page);
                ShowPage(Page.Price);
                Toast(Name(id)+" · "+(selected==0 ? "자동 보충 쉬기" : $"보충 목표 {selected}개"));
            },1);
            void Refresh(float value)
            {
                selected=Mathf.RoundToInt(value);
                quantity.text=$"지금 목표 {current}개   ·   새 목표 {selected}개";
                GoalEstimate plan;
                if (shelf)
                {
                    int rest=Store.EstimateGoal(id,selected).SpaceAtTargets;
                    accounted.text=$"남은 주문 {Store.Demand(id)}개 · 이미 준비한 빵 {Store.Reserved(id)}개";
                    bill.text=$"진열대 {offer.Capacity}칸 · 필요한 자리 {offer.Needed}칸에서 {offer.Capacity-rest}칸으로";
                    notice.text=rest<0 ? $"조정해도 {-rest}칸 부족해요. 팔면 빈자리가 생겨요." :
                        rest==0 ? "지금 진열대에 꼭 맞아요." : $"진열대를 안 사도 {rest}칸 남아요.";
                    less.interactable=selected>offer.Minimum;
                    more.interactable=selected<current;
                    Surface(less).Hint=$"주문과 준비한 빵을 위해 {offer.Minimum}개는 남겨요";
                    Surface(more).Hint="원래 목표까지 올릴 수 있어요";
                    set.interactable=current!=selected;
                    Surface(set).Hint=set.interactable ? null : "지금 설정과 같아요";
                    return;
                }
                bool previous=compare && c.kind==ChangeKind.Menu && !Store.EstimateGoal(id,0).Active;
                if (compare)
                {
                    if (!Store.CompareRefill(c,id,selected,out var keep,out var undo,out plan))
                    {
                        set.interactable=false;
                        notice.text="보충 조건이 달라졌어요. 다시 비교해요.";
                        return;
                    }
                    accounted.text=$"이전 {undo.Covered}명 · 이익 {Signed(undo.CoveredMargin)}   /   지금 {keep.Covered}명 · 이익 {Signed(keep.CoveredMargin)}";
                }
                else
                {
                    plan=Store.EstimateGoal(id,selected);
                    accounted.text=$"진열 {plan.Stock}개   ·   만드는 중 {plan.Making}개   ·   부족 {plan.Missing}개";
                }
                string when=compare && Store.PreviewTomorrow ? "내일" : "지금";
                bill.text=selected==0 ? "이 빵은 직접 구울 때만 만들어요." :
                    !plan.Active ? "메뉴에 올리거나 자동 납품을 켜면 보충해요." :
                    plan.Missing==0 ? "이미 준비한 빵으로 충분해요." :
                    plan.FreeSpace==0 ? "빈자리가 생기면 구울 수 있어요." :
                    plan.Batch==0 ? "재료비가 모자라요." :
                    $"{when} 한 판 {plan.Batch}개 · 재료비 {Count(plan.Bill)} · 잔액 {Count(plan.CashAfter)}골드";
                notice.text=selected<plan.Paid ? "이미 만든 빵과 굽는 중인 빵은 그대로 둬요." :
                    !Store.Automatic ? "자동 보충이 꺼져 있어요. 목표만 바뀌어요." :
                    plan.SpaceAtTargets<0 ? $"전체 목표까지 진열 {-plan.SpaceAtTargets}칸 부족 · 팔리면 보충" :
                    ticket && !Store.Listed(id) ? "지금 받은 주문은 메뉴가 바뀌어도 챙겨요." :
                    ticket && selected>0 ? "다음 주문에도 이 목표에 맞춰 구워요." :
                    previous ? "이전 메뉴로 돌아가야 이 빵을 보충해요." :
                    compare ? "가격과 메뉴는 그대로 두고 목표만 바꿔요." :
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
            Refresh(selected);
        }
    }
}
