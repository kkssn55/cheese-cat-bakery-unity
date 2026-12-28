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
            public Text detail;
            public int focus, preview=-1, seconds, matches, fatigue=-1, tray=-1, firstRest, secondRest;
            public Duty job;
        }

        Roster roster;

        int RestSeconds(int i) => (Store.RestMs(i)+999)/1000;
        bool TiredClerk(int i) => Store.Cashier==i && Store.NeedsRestAt(i);

        string JobResult(int i,Duty role) => role switch
        {
            Duty.Register when TiredClerk(i) => $"할인 가능 {Store.ClerkMatches}건 · 회복에 {RestSeconds(i)}초",
            Duty.Register => Store.ClerkMatches==0 ? "지금은 깎아 줄 주문이 없어요." : $"남은 주문 {Store.ClerkMatches}건을 예산에 맞춰 줘요.",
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
            int matches=role==Duty.Register ? Store.ClerkMatches : 0;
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

        void SchedulePage()
        {
            Panel(MenuW,3*Row+2*TextRow,false);
            VisitHeading("업무 배치");
            if (Store.Staff>0) TopLink("Training","일솜씨",()=>SeePins(worker));
            float y=FirstY-.9f*TextRow-Gap-ActionHeight/2;
            if ((uint)worker>=Store.Staff) worker=0;
            if (Store.Staff==0)
            {
                Line("증축 후 쿠키를 채용해요.",FirstY-TextRow);
                Footer("Start hiring","계약 보기",()=>{ selection=FitOut.Staff; ShowPage(Page.Contract); });
                return;
            }
            Line("끌거나 차례로 눌러요. 담당이 있으면 서로 교대해요.",FirstY-TextRow*.43f,Theme.caption);
            var r=roster=new Roster();
            void Assign(int index,Duty job)
            {
                if (r!=roster) return;
                foreach (var drag in r.drag) if (drag && drag.Dragging) return;
                if (!Store.Assign(index,job))
                {
                    if (Store.Role(index)!=job) Toast("빵을 옮긴 뒤에 바꿀 수 있어요.");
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
                var portrait=Draw(Face(hit),StaffPortrait(i),-CardW*.32f,0,U(55),U(55));
                Caption(Face(hit),StaffName(i)+" · "+Jobs[(int)Store.Role(i)],Theme.caption,.29f,.48f,.96f,.94f);
                r.names[i]=Caption(Face(hit),"",Theme.minimum,.29f,.05f,.96f,.49f);
                Surface(hit).Paint(worker==i ? Pigment.Cheese400 : Pigment.Cream100,worker==i);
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
                Draw(Face(hit),on<0 ? JobPicture(job) : StaffPortrait(on),-CardW*.326f,0,U(43),U(43));
            }
            Key(Leaf,"Go to work",()=>ShowPage(Page.Floor),StepX,y-2*Row,CardW,ActionHeight,"영업 계속",PaperRole.Primary);
            r.detail=Line("",-Top+.50f*TextRow,Theme.caption);
            ShiftStatus();
        }
    }
}
