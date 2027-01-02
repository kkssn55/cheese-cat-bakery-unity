using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Page shelfFrom;
        CounterDeal pendingDeal;

        static string DealBatch(string start,int target,GoalEstimate plan)
        {
            if (target==0) return $"{start} 남은 빵 {plan.Paid}개 · 새로 굽지 않아요.";
            if (plan.Missing==0) return $"{start} 준비된 빵 {plan.Paid}개 · {target}개보다 적어지면 보충";
            if (plan.FreeSpace==0) return "진열대에 빈자리가 생기면 구워요.";
            if (plan.Batch==0) return $"{start} 첫 빵 재료비 {plan.MissingGold}골드 부족";
            return $"{start} 한 판 {plan.Batch}개 · 재료비 {Count(plan.Bill)} · 예상 잔액 {Count(plan.CashAfter)}골드";
        }

        static string DealGoalHint(int current,int target,DealRefill trial)
        {
            var plan=trial.First;
            if (current==target) return "현재 목표예요. 수량을 바꿔 비교해요.";
            if (target==0) return "이 빵의 자동 보충만 멈춰요.";
            if (plan.MissingGold>0 && plan.Batch>0) return $"한 개 더 구우려면 {plan.MissingGold}골드가 더 필요해요.";
            if (plan.SpaceAtTargets<0) return $"목표를 다 채우려면 진열 {-plan.SpaceAtTargets}칸 더 필요해요.";
            if (target>current && plan.Bill>0 &&
                trial.Before.Keep.Covered==trial.After.Keep.Covered && trial.Before.Change.Covered==trial.After.Change.Covered)
                return "예상 판매량은 같아요. 빵을 미리 준비해 둬요.";
            return "목표만 저장해요. 가격과 결제는 돌아가서 골라요.";
        }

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

        void ShelfLink()
        {
            var plan=Store.InspectShelf();
            if (!plan.CanTrim) return;
            TopLink("Review shelf","목표 조정",()=>
            {
                shelfFrom=page;
                chosenBread=plan.Choice;
                ShowPage(Page.ShelfGoal);
            });
        }

        void TicketGoal()
        {
            if (!run.CanRefillTicket) return;
            ticketFrom=page;
            chosenBread=Store.Wanted;
            ShowPage(Page.TicketGoal);
        }

        // Count remaining tickets at the posted price, including cashier
        // matches. They compete for the same bread as both branches.
        static string DispatchDemand(MenuEstimate counter)
        {
            if (counter.Requests>counter.Buyers)
                return $"본점 {counter.Requests}명 중 {counter.Buyers}명 예산에 맞아요. 남는 빵만 보내요.";
            if (counter.Buyers==0) return "본점에 이 빵 주문이 없어요. 다른 빵이 팔리면 보내요.";
            return $"본점 주문 {counter.Buyers}개 · 팔고 남는 빵을 한 개씩 보내요.";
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
            bool discount=page==Page.Target && editFrom==Page.Deal;
            if (discount && (pendingDeal.Bread!=id || !Store.CompareDeal(out var active) || !pendingDeal.Equals(active)))
            {
                ShowPage(Page.Deal);
                return;
            }
            DealRefill preview=default;
            int current=Store.Goal(id);
            bool suggestOne=compare || ticket || discount && current==0;
            int selected=shelf ? offer.Suggested : suggestOne ? 1 : current;
            PreviewPanel();
            Title(Name(id)+(shelf ? " 목표 조정" : compare || discount ? " 보충 비교" : " 보충 목표"));
            bool dispatchGoal=page==Page.Target && editFrom==Page.Dispatch;
            int advice=dispatchGoal && Store.CanSuggestDispatch(id) ? Store.DispatchGoal(id) : 0;
            var counter=advice>0 ? Store.Estimate(id,Store.PricePercent(id)) : default;
            var quantity=BreadRow(id);
            var bar=PreviewTrack("Target stock",shelf ? offer.Minimum : 0,shelf ? current : Store.Capacity,
                selected,"Fewer loaves","More loaves",out var less,out var more);
            // Undo a preview to the last manual value, not necessarily
            // the saved goal. The footer still cancels the entire edit.
            int beforeTrial=current;
            var trial=advice>0 ? TopLink("Try dispatch goal",$"{advice}개 보기",()=>
            {
                if (selected!=advice) beforeTrial=selected;
                bar.value=selected==advice ? beforeTrial : advice;
            }) : null;
            var trialLabel=trial ? Face(trial).GetComponentInChildren<UnityEngine.UI.Text>() : null;
            var accounted=Line("",PreviewRow(0),discount ? Theme.body : Theme.caption);
            var bill=Line("",PreviewRow(1),Theme.caption);
            var notice=hintLine=Line("",PreviewNoteY,Theme.body);
            var confirm=PreviewActions("Keep target","Set target",()=>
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
                if (discount)
                {
                    bool changed=Store.ApplyDealRefill(preview);
                    if (changed) Post(Foley.Page);
                    ShowPage(Page.Deal);
                    if (changed && hintLine)
                    {
                        string period=preview.After.Tomorrow ? "내일" : "오늘 남은";
                        hintLine.text=$"{period} {preview.After.Keep.Requests}건  ·  목표 {current}개 → {selected}개  ·  결제 전";
                    }
                    else Toast("주문이 달라졌어요. 다시 확인해요.");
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
                bool dispatch=editFrom==Page.Dispatch;
                ShowPage(dispatch ? Page.Dispatch : Page.Price);
                Toast(dispatch ? $"{Name(id)} 목표 {current}→{selected}개" :
                    selected==0 ? "자동 보충 쉬기" : $"보충 목표 {current}→{selected}개");
            },"지금 설정과 같아요");
            void Refresh(float value)
            {
                selected=Mathf.RoundToInt(value);
                quantity($"지금 목표 {current}개   ·   새 목표 {selected}개");
                if (trial)
                {
                    trialLabel.text=selected==advice ? "되돌리기" : $"{advice}개 보기";
                    Surface(trial).Hint=selected==advice ? $"바꾸기 전 {beforeTrial}개로 돌아가요" : "확정 전에는 목표가 바뀌지 않아요";
                }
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
                    confirm(current==selected ? null : $"목표만 {selected}개로");
                    return;
                }
                bool previous=compare && c.kind==ChangeKind.Menu && !Store.EstimateGoal(id,0).Active;
                if (discount)
                {
                    if (!Store.CompareDealRefill(pendingDeal,selected,out preview))
                    {
                        accounted.text=bill.text="";
                        notice.text="주문이 달라졌어요. 다시 확인해요.";
                        confirm(null);
                        return;
                    }
                    var q=preview.After;
                    plan=preview.First;
                    string scope=q.Tomorrow ? "내일" : "이후";
                    accounted.text=$"{scope} 이익  ·  이번만 {Count(q.Keep.CoveredMargin)}  /  변경 {Count(q.Change.CoveredMargin)}골드";
                    string start=q.Tomorrow ? "내일" : "판매 후";
                    bill.text=DealBatch(start,selected,plan);
                    notice.text=DealGoalHint(current,selected,preview);
                    less.interactable=selected>0;
                    more.interactable=selected<Store.Capacity;
                    Surface(less).Hint="0개면 이 빵은 자동으로 굽지 않아요";
                    Surface(more).Hint=$"진열대에 {Store.Capacity}개까지 들어가요";
                    confirm(current==selected ? null : $"목표만 {selected}개로");
                    return;
                }
                if (compare)
                {
                    if (!Store.CompareRefill(c,id,selected,out var keep,out var undo,out plan))
                    {
                        confirm(null);
                        notice.text="보충 조건이 달라졌어요. 다시 비교해요.";
                        return;
                    }
                    accounted.text=$"지금 {keep.Covered}명 · 이익 {Signed(keep.CoveredMargin)}   /   이전 {undo.Covered}명 · 이익 {Signed(undo.CoveredMargin)}";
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
                    !Store.Automatic ? $"보유 {Count(Store.Cash)}골드   ·   {plan.Batch}개 구우면 {Count(plan.Bill)}골드 필요" :
                    $"{when} 한 판 {plan.Batch}개 · 재료비 {Count(plan.Bill)} · 예상 잔액 {Count(plan.CashAfter)}골드";
                notice.text=selected<plan.Paid ? "이미 만든 빵과 굽는 중인 빵은 그대로 둬요." :
                    !Store.Automatic ? "자동 보충 꺼짐 · 목표만 저장해요." :
                    dispatchGoal && selected>0 && DispatchBlock(id,plan) is string problem ? problem :
                    plan.SpaceAtTargets<0 ? $"전체 목표까지 진열 {-plan.SpaceAtTargets}칸 부족 · 팔리면 보충" :
                    advice>0 && selected<advice ? advice==1 ? "지점에 보낼 빵은 1개부터 준비해요." :
                        advice==2 ? "본점 손님 1개, 지점 1개를 함께 준비해요." :
                        $"같은 빵만 팔 때는 한 판 {advice}개를 추천해요." :
                    advice>0 && selected==advice ? DispatchDemand(counter) :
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
                confirm(current==selected ? null : ticket ? $"{selected}개로 보충 시작" :
                    compare || dispatchGoal && (!Store.Automatic ||
                        plan.Missing>0 && plan.Batch==0) ? $"목표만 {selected}개로" : $"목표 {selected}개로 변경");
            }
            bar.onValueChanged.AddListener(Refresh);
            Refresh(selected);
        }
    }
}
