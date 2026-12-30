using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        internal void NewPin(int index,Duty work,int rank)
        {
            Notify(StaffName(index)+" · "+Jobs[(int)work]+(rank==2 ? " 금배지" : " 배지")+" 획득");
        }

        Duty showPin;
        Page pinFrom;
        void SeePins(int index)
        {
            pinFrom=page;
            worker=index;
            var book=Store.Record(index);
            showPin=book.Pin>0 ? book.favourite : Store.Role(index)==Duty.Rest ? Duty.Register : Store.Role(index);
            ShowPage(Page.Pins);
        }

        // One badge at a time, even if both workers have earned all four.
        // Choosing a badge never reassigns a cat or charges the shop.
        void PinsPage()
        {
            Panel(MenuW,2*Row+4*TextRow);
            Title(StaffName(worker)+"의 일솜씨");
            var record=Store.Record(worker);
            string trait=worker==0 ? "계산과 재료" : "진열과 반죽";
            string wearing=record.Pin==0 ? "배지 없음" : Jobs[(int)record.favourite]+" 배지 착용";
            float low=FooterY+ActionHeight*.5f;
            float start=Top-Touch;
            float spare=start-low-2*ActionHeight-Gap;
            float top=start-Mathf.Min(TextRow+Theme.gap,.46f*spare);
            string status=$"{trait} 도장 두 배   ·   {wearing}";
            float w=(Inner-Gap)/2;
            for (int i=0;i<4;i++)
            {
                Duty job=(Duty)(i+1);
                int rank=record.Rank(job);
                bool current=record.favourite==job;
                float y=top-ActionHeight/2-(i/2)*Row;
                var key=Key(Leaf,"Show "+job,()=>{ showPin=job; ShowPage(Page.Pins); },
                    (i%2-.5f)*(w+Gap),y,w,ActionHeight,null,PaperRole.Card);
                Selected(key,job==showPin);
                var face=Face(key);
                Draw(face,JobPicture(job),-w*.34f,0,U(48),U(48));
                string goal=rank==2 ? "금배지" : $"{record.Marks(job)}/{(rank==1 ? Practice.GoldPin : Practice.FirstPin)}";
                Caption(face,Jobs[(int)job]+"  "+goal,Theme.body,.23f,.08f,.88f,.92f);
                if (current) Symbol(face,art.Tool("star"),-w*.25f,U(12),U(24),Pigment.Cheese400);
            }
            int earned=record.Rank(showPin);
            bool remove=showPin==record.favourite;
            int each=BakeryBusiness.MarksPerTask(worker,showPin);
            int left=earned==2 ? 0 : ((earned==0 ? Practice.FirstPin : Practice.GoldPin)-record.Marks(showPin)+each-1)/each;
            bool tray=Store.AtWorkWithTray(worker);
            string skill=Jobs[(int)showPin];
            string effect=earned==0 ? $"{skill} {left}번 더 하면 첫 배지가 생겨요." :
                $"{skill} 한 번에 피로 -{earned} · 최저 효율 {Practice.MinimumForRank(earned)}%";
            float high=top-2*Row+Gap;
            string note=tray ? "빵을 진열하고 돌아오면 바꿀 수 있어요." :
                earned==1 ? $"금배지까지 {left}번 · 배지는 한 번에 하나만 달아요." :
                "한 번에 한 가지 · 배지를 바꿔도 업무는 그대로예요.";
            if (high-low>=TextRow*2.05f)
            {
                Line(status,(start+top)*.5f,Theme.caption);
                Line(effect,Mathf.Lerp(low,high,.74f),Theme.body);
                hintLine=Line(note,Mathf.Lerp(low,high,.26f),Theme.body);
            }
            else
            {
                string goal=earned==1 ? $"   ·   금배지까지 {left}번" : "";
                string rule=tray ? "진열 후 교체" : "배지 1개만 착용";
                Line(status+"   ·   "+rule,(start+top)*.5f,Theme.caption);
                hintLine=Line(effect+goal,(low+high)/2,Theme.body);
            }
            Footer("Leave pins","돌아가기",BackPage,-1,false);
            Duty choice=remove ? Duty.Automatic : showPin;
            var apply=Footer("Wear pin",remove ? "배지 빼기" : skill+" 배지 달기",()=>
            {
                if (!Store.WearPin(worker,choice)) return;
                Post(Foley.Page);
                ShowPage(Page.Pins);
                Toast(remove ? "배지를 뺐어요" : skill+" 배지를 달았어요");
            },1);
            if (tray || earned==0) Disabled(apply,tray ? "빵을 놓고 온 뒤에 바꿔요" : effect);
        }
    }
}
