using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        // The roster is a live page. Keep its buttons in place so the clock
        // can update while a finger is over a duty or the runner has a tray.
        sealed class Roster
        {
            public readonly Button[] people=new Button[2], slots=new Button[5];
            public readonly RosterDrag[] drag=new RosterDrag[2];
            public readonly Text[] names=new Text[2];
            public Text detail, comparison;
            public int day=-1,completed;
            public readonly int[] reserved=new int[ShopMenu.Slots];
            public RegisterImpact impact;
            public int focus, preview=-1, seconds, matches, fatigue=-1, tray=-1, firstRest, secondRest;
            public Duty job;
        }

        Roster roster;

        int RestSeconds(int i) => (Store.RestMs(i)+999)/1000;
        bool TiredClerk(int i) => Store.Cashier==i && Store.NeedsRestAt(i);

        string JobResult(int i,Duty role) => role switch
        {
            Duty.Register when TiredClerk(i) => $"할인 가능 {Store.ClerkMatches}건 · 회복에 {RestSeconds(i)}초",
            Duty.Register => Store.ClerkMatches==0 ? "지금은 깎아 줄 주문이 없어요." : $"할인 가능 {Store.ClerkMatches}건 · 예산에 맞춰요.",
            Duty.Serving => $"직접 꺼낼 시간 {BakeryBusiness.PickupWindow/1000}초 · 운반 {Store.CarryAt(i)*.001f:0.0}초",
            Duty.Baking => $"다음 판 반죽 {BakeryBusiness.KneadTime*.001f:0.0}초 → {Store.KneadAt(i)*.001f:0.0}초",
            Duty.Pantry => $"다음 판 재료비 최대 {Store.DiscountAt(i)}골드 절약",
            Duty.Rest => Store.RestMs(i)==0 ? "회복 완료 · 맡길 일을 골라 주세요." :
                $"급여 없이 휴식 · 피로가 풀리기까지 {RestSeconds(i)}초",
            _ => ""
        };

        void ShiftLink(int index,float y,float w,float h)
        {
            bool resting=Store.Role(index)==Duty.Rest;
            int seconds=RestSeconds(index);
            string action=!resting ? "교대 보기" : seconds>0 ? "휴식 중" : "업무 복귀";
            var review=Key(Leaf,"Review shift",()=>
            {
                worker=index;
                ShowPage(Page.Schedule);
            },(Inner-w)*.5f,y,w,h,null,PaperRole.Tab);
            string detail=resting ? seconds>0 ? seconds+"초 남음" : "회복 완료" :
                $"효율 {Store.Efficiency(index)}%";
            Caption(Face(review),StaffName(index)+" · "+detail,Theme.caption,.04f,.48f,.96f,.94f);
            Caption(Face(review),action,Theme.smallButton,.04f,.06f,.96f,.51f);
            Surface(review).Hint="업무를 선택할 때만 교대해요.";
            if (resting && seconds==0) Surface(review).Paint(Pigment.Mint500);
        }

        const string MoveHelp="끌거나 차례로 눌러요. 담당이 있으면 서로 교대해요.";

        // Leave the job's own speed/cost on the bottom line. The top line
        // compares just the remaining orders at the till against no clerk.
        string RegisterNote(Roster r,int i,Duty role)
        {
            var impact=r.impact;
            if (i==r.tray || impact.Matched==0) return MoveHelp;
            int now=Store.Cashier;
            int next=Store.CashierAfter(i,role);
            if (now>=0 && next>=0 && now!=next)
                return StaffName(next)+"가 계산을 이어받아요. 자동 할인은 그대로예요.";
            bool before=r.preview<0;
            if (now>=0 && i!=now && next==now) return MoveHelp;
            if (!before && next==now && role!=Duty.Register) return MoveHelp;
            bool leaving=now>=0 && next<0;
            string how=before ? "끌어서 비교 · " : "";
            if (impact.Receipts==0 && impact.Margin==0)
                return how+"지금은 할인해도 판매 이익이 같아요.";
            string action=leaving ? "계산을 쉬면" : now<0 ? "계산을 맡기면" : "자동 할인";
            int sign=leaving ? -1 : 1;
            return $"{how}{action} · 예상 매출 {Signed(sign*impact.Receipts)} · 판매 이익 {Signed(sign*impact.Margin)}골드";
        }

        void ShiftStatus()
        {
            var r=roster;
            if (r==null) return;
            int tray=Store.AtWorkWithTray(Store.Runner) ? Store.Runner : -1;
            if (tray!=r.tray)
            {
                r.tray=tray;
                if (tray>=0)
                    for (int j=0;j<Store.Staff;j++)
                        if (j==tray || r.drag[j].Over(Duty.Serving)) r.drag[j].StopDrag();
                void Set(Button button,bool free)
                {
                    if (!free) ((PaperButton)button).CancelPress();
                    Surface(button).Hint=free ? "" : "빵을 진열하고 돌아오면 바꿀 수 있어요.";
                    button.interactable=free;
                }
                for (int j=0;j<Store.Staff;j++) Set(r.people[j],j!=tray);
                Set(r.slots[(int)Duty.Serving-1],tray<0);
                r.focus=-1;
            }

            int i=r.preview<0 ? worker : r.preview;
            Duty role=r.preview<0 ? Store.Role(i) : r.job;
            // The service clock stays live during a drag. Requote when the
            // next guest arrives or a paid batch changes available stock,
            // without allocating two forecasts per rendered frame.
            bool refresh=r.day!=Store.Day || r.completed!=Store.Completed;
            for (int j=1;j<ShopMenu.Slots;j++)
            {
                int reserved=Store.Reserved((Bread)j);
                if (r.reserved[j]==reserved) continue;
                r.reserved[j]=reserved;
                refresh=true;
            }
            if (refresh)
            {
                r.day=Store.Day;
                r.completed=Store.Completed;
                r.impact=Store.CompareRegister();
                r.focus=-1;
            }
            int matches=r.impact.Matched;
            int seconds=role==Duty.Rest || role==Duty.Register && TiredClerk(i) ? RestSeconds(i) : 0;
            int fatigue=Store.Fatigue(0)+101*Store.Fatigue(1);
            int Left(int at) => Store.Role(at)==Duty.Rest ? RestSeconds(at) : 0;
            int first=Left(0), second=Left(1);
            if (r.fatigue==fatigue && r.focus==i && r.job==role && r.seconds==seconds && r.matches==matches &&
                r.firstRest==first && r.secondRest==second) return;
            r.firstRest=first;
            r.secondRest=second;
            r.fatigue=fatigue;
            r.focus=i;
            r.job=role;
            r.seconds=seconds;
            r.matches=matches;
            for (int j=0;j<Store.Staff;j++)
            {
                int left=Left(j);
                r.names[j].text=j==tray ? "빵 옮기는 중" : Store.Role(j)==Duty.Rest ?
                    left==0 ? "회복 완료" : "휴식 "+left+"초" : "효율 "+Store.Efficiency(j)+"%";
            }
            r.comparison.text=RegisterNote(r,i,role);
            string note=r.tray==i ? "빵을 진열하고 돌아오면 업무를 바꿀 수 있어요." : JobResult(i,role);
            string pace=Store.Record(i).Pin>0 && role!=Duty.Rest && r.tray!=i ?
                $" {Store.EfficiencyFor(i,role)}%" : "";
            r.detail.text=StaffName(i)+" · "+Jobs[(int)role]+pace+"   "+note;
        }

        Sprite JobPicture(Duty role) => art.Tool(role switch
        {
            Duty.Register => "coin", Duty.Serving => "basket", Duty.Baking => "pose_kneading",
            Duty.Pantry => "flour", _ => "clock"
        });

        static string TillCost(RegisterShift shift)
        {
            int gain=shift.Sales.Margin;
            if (!shift.RestOption) return $"계산으로 바꾸면 판매 이익 {Signed(gain)}골드 · 급여 단가 동일";
            if (gain<0) return shift.Next==Duty.Rest ?
                $"쉬면 판매 이익 {Signed(-gain)}골드 · 추가 급여 없음" :
                $"맡기면 판매 이익 {Signed(gain)}골드 · 급여도 나가요";
            if (gain==0) return "판매 이익은 같아요 · 쉴 때는 무급";
            int? threshold=shift.BreakEvenMs;
            if (!threshold.HasValue)
                return $"계산 이익 +{Count(gain)}골드 · 추가 급여 최대 {shift.MaxExtraWages}골드";
            string time=Duration((threshold.Value+999)/1000);
            return $"계산 이익 +{Count(gain)}골드 · {time} 급여와 같아요";
        }

        // This comparison is opened from the paused, individual staff card.
        // Keep the timed drag view live. A look at either view never assigns a job.
        void TillPage()
        {
            if (!Store.QuoteRegister(worker,out var shift)) { ShowPage(Page.Duties); return; }
            var offer=shift.Sales;
            var next=shift.Next;
            string name=StaffName(worker);
            Panel(MenuW,U(280));
            Title(name+(next==Duty.Rest ? "가 쉬면?" : "가 계산을 맡으면?"));
            Line($"남은 주문 {offer.Alone.Requests}건 · 할인 가능 {offer.Matched}건 · 급여 {BakeryBusiness.WageInterval/1000}초당 1골드",
                FirstY-U(20),Theme.caption);
            float w=(Inner-Theme.cardGap)/2;
            void Side(int side,string label,MenuEstimate q)
            {
                var card=Note(label,side*(w+Theme.cardGap)/2,FirstY-U(112),w,U(140)).transform;
                ComparisonLabel(card,side<0 ? StaffPortrait(worker) : JobPicture(next),label,w,current:side<0);
                Label(card,$"예상 판매 {q.Covered}개 · 매출 {q.CoveredReceipts}",Theme.caption,0,0,w-U(20),TextRow);
                Label(card,$"판매 이익 {Signed(q.CoveredMargin)}골드",Theme.body,0,-U(40),w-U(20),TextRow);
            }
            // The left action always keeps this job. Put the current
            // forecast directly above it, even when the clerk is working.
            if (next==Duty.Rest)
            {
                Side(-1,"지금 · 자동 할인",offer.Staffed);
                Side(1,"가격표대로",offer.Alone);
            }
            else
            {
                Side(-1,"지금 · 가격표대로",offer.Alone);
                Side(1,"자동 할인",offer.Staffed);
            }
            Ribbon(TillCost(shift),FirstY-U(228));
            Footer("Keep till","그대로 두기",BackPage,-1,false);
            Payment("Change till",next==Duty.Rest ? name+" 쉬게 하기" : name+"에게 계산 맡기기",()=>
            {
                if (!Store.QuoteRegister(worker,out var live) || !live.Equals(shift) || !Store.Assign(worker,next))
                {
                    ShowPage(Page.Duties);
                    Notify("업무가 달라졌어요. 다시 비교해요.");
                    return;
                }
                Post(Foley.Page);
                ShowPage(Page.Duties);
                Notify(name+" · "+Jobs[(int)next]);
            },1,false);
        }

        void SchedulePage()
        {
            Panel(MenuW,3*Row+2*TextRow,false);
            Title("업무 배치");
            if (Store.Staff>0) TopLink("Training","일솜씨",()=>SeePins(worker));
            // Split the remaining space equally above and below the
            // controls. On short displays the paper gutter, not the button
            // or its 16 pt caption, gives up a few units.
            float top=Top-Touch;
            float low=-Top;
            float spare=top-low-3*ActionHeight-2*Gap;
            float inset=Mathf.Min(Theme.padding-U(BakeryTheme.Grid),Mathf.Max(0,2*TextRow+U(BakeryTheme.Tight)-spare));
            low-=Mathf.Max(0,inset);
            float room=(top-low-3*ActionHeight-2*Gap)*.5f;
            float y=top-room-ActionHeight*.5f;
            if ((uint)worker>=Store.Staff) worker=0;
            if (Store.Staff==0)
            {
                Line("증축 후 쿠키를 채용해요.",FirstY-TextRow);
                Footer("Start hiring","계약 보기",()=>{ selection=FitOut.Staff; ShowPage(Page.Contract); });
                return;
            }
            var r=roster=new Roster();
            r.comparison=Line(MoveHelp,top-room*.5f);
            void Assign(int index,Duty job)
            {
                if (r!=roster) return;
                foreach (var drag in r.drag) if (drag && drag.Dragging) return;
                if (!Store.Assign(index,job))
                {
                    Toast(Store.Role(index)==job ? StaffName(index)+" · "+Jobs[(int)job]+" 중이에요" :
                        "빵을 옮긴 뒤에 바꿀 수 있어요.");
                    return;
                }
                worker=index;
                Post(Foley.Page);
                ShowPage(Page.Schedule);
                Toast(StaffName(index)+" · "+Jobs[(int)job]);
            }
            for (int i=0;i<Store.Staff;i++)
            {
                int index=i;
                var hit=r.people[i]=Key(Leaf,"Assign "+i,()=>{ worker=index; ShowPage(Page.Schedule); },
                    Store.Staff==1 ? 0 : (i-.5f)*StepX,y,CardW,ActionHeight,null,PaperRole.Card);
                var portrait=Draw(Face(hit),StaffPortrait(i),-CardW*.35f,0,U(48),U(48));
                // Keep the name and its changing status in one column. Reserve
                // the entire mint badge, even when the other employee is selected.
                float edge=1-U(40)/CardW;
                Caption(Face(hit),StaffName(i)+" · "+Jobs[(int)Store.Role(i)],Theme.caption,.31f,.48f,edge,.94f);
                r.names[i]=Caption(Face(hit),"",Theme.minimum,.31f,.05f,edge,.49f);
                Selected(hit,worker==i);
                var drag=r.drag[i]=hit.gameObject.AddComponent<RosterDrag>();
                drag.peers=r.drag;
                drag.picture=portrait;
                drag.safe=last;
                drag.targets=r.slots;
                drag.assign=d=>Assign(index,d);
                drag.preview=d=>
                {
                    if (r!=roster) return;
                    r.preview=d==Duty.Automatic ? -1 : index;
                    r.job=d;
                    r.focus=-1;
                    ShiftStatus();
                };
            }
            for (int i=0;i<r.slots.Length;i++)
            {
                Duty job=(Duty)(i+1);
                int on=Store.Employee(job);
                string label=Jobs[(int)job]+(on<0 ? "" : job==Duty.Rest && Store.Staff==2 &&
                    Store.Role(0)==job && Store.Role(1)==job ? " · 둘 다" : " · "+StaffName(on));
                var hit=r.slots[i]=Key(Leaf,"Slot "+job,()=>Assign(worker,job),
                    StepX*(i%3-1),y-Row*(1+i/3),CardW,ActionHeight,null,PaperRole.Tab);
                Caption(Face(hit),label,Theme.smallButton,.33f,.07f,.96f,.93f);
                Draw(Face(hit),on<0 ? JobPicture(job) : StaffPortrait(on),-CardW*.326f,0,U(44),U(44));
            }
            Key(Leaf,"Go to work",()=>ShowPage(Page.Floor),StepX,y-2*Row,CardW,ActionHeight,"영업 계속",PaperRole.Primary);
            r.detail=Line("",low+room*.5f);
            ShiftStatus();
        }
    }
}
