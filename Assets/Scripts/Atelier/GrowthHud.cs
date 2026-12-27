using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        int worker;
        Page streetFrom;
        Button village;
        RectTransform villageGuide;
        readonly Button[] addresses=new Button[3];
        public bool StreetOpen => page==Page.Street || Strolling;
        public bool Strolling => page==Page.Stroll;
        public void OpenWing(int wing) => ShowPage(wing==0 ? Page.Team : Page.Dispatch);

        static string StaffName(int index) => index==0 ? "쿠키" : "후추";
        static string SiteName(int site) => site==0 ? "역 앞점" : "공원점";
        static readonly string[] Jobs={ "기본", "계산", "진열", "반죽", "재료", "휴식" };
        static readonly string[] JobTips={
            "", "가격표는 유지하고 손님 예산에 맞춰 팔아요.",
            "빵이 다 구워지고 2초 뒤에 대신 꺼내요.", "치즈가 반죽하는 시간을 최대 0.5초 줄여요.",
            "한 판에 최대 5골드까지 재료비를 아껴요.", "급여를 받지 않고 피로를 풀어요."
        };

        string Forecast(Bread id)
        {
            int guests=Store.Demand(id);
            for (int i=0;i<Store.Branches;i++)
            {
                if (BakeryBusiness.BranchBread(i)!=id) continue;
                int left=BakeryBusiness.BranchLimit(i)-Store.Dispatches(i);
                string offer=left==0 ? "오늘 완료" : $"{left}개 남음 · 개당 {BakeryBusiness.BranchPrice(i)}골드";
                return $"본점 {guests}명 · {SiteName(i)} {offer}";
            }
            if (guests==0) return "이 빵을 찾는 손님이 없어요";
            return Store.Cashier>=0 ? $"손님 {guests}명 · 계산 담당이 예산에 맞춰요" :
                $"이 가격에 살 손님  {guests}명 중 {Store.Demand(id,true)}명";
        }

        Sprite StaffPortrait(int index) => art.Tool(index==0 ? "crew_cookie" : "crew_pepper");
        Sprite ProjectArt(FitOut item) => item==FitOut.Floor ? art.Tool("shop") : item==FitOut.Staff ?
            StaffPortrait(Store.Staff) : art.Tool("outlet");
        string ProjectName(FitOut item) => item==FitOut.Floor ? "매장 증축" :
            item==FitOut.Staff ? StaffName(Store.Staff)+" 채용" : SiteName(Store.Branches)+" 열기";

        void GrowthPage()
        {
            Title("우리 가게 키우기");
            if (Store.Transfer.day>0)
                Choice("Previous book","이전 장부",-158,104,104,()=>ShowPage(Page.Transfer),Mint,15);
            string when=Store.Expanded ? "내일 또 확장할 수 있어요" : "하루에 한 가지를 골라요";
            Line($"보유 {Gold(Store.Cash)}골드    ·    {when}",63,16);
            for (int i=0;i<3;i++)
            {
                var item=FitOut.Floor+i;
                int level=Store.Level(item);
                string name=item==FitOut.Floor ? "증축" : item==FitOut.Staff ? "알바" : "지점";
                string price=level==2 ? "완료" : !Store.RoomFor(item) ?
                    (item==FitOut.Staff ? "증축 필요" : "채용 필요") : Store.ExpansionPrice(item)+"골드";
                var card=Paper(Leaf,"Grow "+item,art.Tool(Store.CanExpand(item) ? "mint" : "ivory"),
                    ()=>{ selection=item; ShowPage(Page.Contract); },(i-1)*141,-5,130,108);
                Art(card.transform,ProjectArt(item),0,25,38,36);
                InkAt(card.transform,$"{name}  {level}/2",18,0,-6,112,24);
                InkAt(card.transform,price,15,0,-30,108,21);
                card.interactable=level<2;
            }
            Choice("Team","알바 관리",-94,-94,174,()=>ShowPage(Page.Team),Mint);
            Choice("Dispatch","지점 납품",94,-94,174,()=>ShowPage(Page.Dispatch));
        }

        void ContractPage()
        {
            var item=selection;
            int price=Store.ExpansionPrice(item);
            Title(ProjectName(item));
            Art(Leaf,ProjectArt(item),-145,37,62,61);
            InkAt(Leaf,$"비용 {price}골드    ·    보유 {Gold(Store.Cash)}골드",18,34,51,283,29);
            string effect=item==FitOut.Floor ? "다음 날부터 손님이 2명 더 와요." :
                item==FitOut.Staff ? "일한 시간 20초마다 1골드예요." :
                $"{Name(BakeryBusiness.BranchBread(Store.Branches))} 한 개에 {BakeryBusiness.BranchPrice(Store.Branches)}골드를 받아요.";
            InkAt(Leaf,effect,16,34,19,281,26);
            string benefit=item==FitOut.Floor ? "작업 공간이 넓어지고 알바를 한 명 더 둘 수 있어요." :
                item==FitOut.Staff ? "계산 · 진열 · 반죽 · 재료 중 한 가지를 맡겨요." :
                $"본점에 진열된 빵을 하루 {BakeryBusiness.BranchLimit(Store.Branches)}개까지 보내요.";
            Line(benefit,-14,16);
            string prompt=Store.Expanded ? "오늘은 이미 확장했어요." :
                !Store.RoomFor(item) ? (item==FitOut.Staff ? "먼저 매장을 증축해 주세요." : "먼저 알바를 채용해 주세요.") :
                price>Store.Cash ? (price-Store.Cash)+"골드 더 모아 주세요." : "오늘의 확장 기회를 사용해요.";
            Line(prompt,-44,16);
            Choice("Keep shop","돌아가기",-92,-93,161,BackPage,Mint);
            Choice("Confirm growth",ProjectName(item),92,-93,166,()=>
            {
                if (!Store.Improve(item)) return;
                run.Cook.Expand(Store.FloorLevel);
                Post(Foley.Upgrade);
                ShowPage(Page.Growth);
            }).interactable=Store.CanExpand(item);
        }

        void TeamPage()
        {
            Title("알바 관리");
            Line($"오늘 예상 급여 {Store.Wages}골드    ·    어제 지급 {Store.YesterdayWages}골드",63,16);
            for (int i=0;i<2;i++)
            {
                int index=i;
                float y=22-64*i;
                bool hired=i<Store.Staff;
                Art(Leaf,StaffPortrait(i),-168,y,50,51);
                InkAt(Leaf,StaffName(i)+"   ·   "+(hired ? Jobs[(int)Store.Role(i)] : "채용 전"),18,-37,y+12,191,25);
                string detail=hired ? $"피로 {Store.Fatigue(i)}   효율 {Store.Efficiency(i)}%   {Store.Worker(i).tasks}회" :
                    (i+1)+"단계 증축 후 채용해요";
                InkAt(Leaf,detail,15,-37,y-13,203,22);
                bool busy=Store.AtWorkWithTray(i);
                Choice("Worker "+i,busy ? "이동 중" : hired ? "업무 선택" : "채용하기",134,y,128,()=>
                {
                    worker=index;
                    if (hired) ShowPage(Page.Duties);
                    else { selection=FitOut.Staff; ShowPage(Page.Contract); }
                },hired ? Mint : Honey).interactable=!busy && (hired || i==Store.Staff);
            }
            Line("자동 보충을 꺼도 매장에서는 일해요. 쉬는 동안 급여는 없어요.",-96,15);
        }

        void DutiesPage()
        {
            var current=Store.Role(worker);
            Title(StaffName(worker)+"의 업무");
            Line(JobTips[(int)current],60,16);
            for (int i=0;i<5;i++)
            {
                var job=(Duty)(i+1);
                bool swap=job!=Duty.Rest && Store.Employee(job)>=0 && job!=current;
                string label=Jobs[(int)job]+(current==job ? " 중" : swap ? " 교대" : "");
                float x=(i%3-1)*137;
                var button=Choice("Duty "+job,label,x,i<3 ? 12 : -47,127,()=>
                {
                    if (!Store.Assign(worker,job)) return;
                    Post();
                    ShowPage(Page.Duties);
                },job==current ? Mint : Honey);
                button.interactable=job!=current && !Store.AtWorkWithTray(Store.Employee(job));
            }
            Choice("Roster","알바 관리",137,-47,127,()=>ShowPage(Page.Team),art.Tool("rose"));
            Line("다른 알바가 맡은 업무를 고르면 서로 교대해요.",-98,16);
        }

        void DispatchPage()
        {
            Title("지점 납품");
            Choice("Street","마을 보기",-156,104,110,OpenVillage,Mint,16);
            string missing=null;
            for (int i=0;i<2;i++)
            {
                int site=i;
                float y=46-62*i;
                var id=BakeryBusiness.BranchBread(i);
                bool open=i<Store.Branches, auto=Store.AutoShip(i);
                bool waiting=auto && (!Store.Automatic || Store.Goal(id)==0);
                if (auto && Store.Goal(id)==0 && missing==null) missing=Name(id);
                Art(Leaf,art.MenuPicture(id),-181,y,44,41);
                InkAt(Leaf,SiteName(i)+" · "+(open ? $"{Store.Dispatches(i)}/{BakeryBusiness.BranchLimit(i)}" : "준비 중"),
                    17,-92,y+12,137,25);
                InkAt(Leaf,$"{Name(id)} {Store.Stock(id)}개 · {BakeryBusiness.BranchPrice(i)}골드",15,-92,y-13,139,22);
                string label=Store.CanShip(i) ? "1개 납품" : Store.Dispatches(i)>=BakeryBusiness.BranchLimit(i) ?
                    "오늘 완료" : Store.Stock(id)==0 ? "재고 없음" :
                    Store.Stock(id)==1 && Store.Wanted==id ? "손님 몫" : "지갑 가득";
                Choice("Ship "+i,open ? label : "출점하기",36,y,109,()=>
                {
                    if (!open) { selection=FitOut.Branch; ShowPage(Page.Contract); return; }
                    if (!Store.Ship(site)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Dispatch);
                },Honey,16).interactable=open ? Store.CanShip(i) : i==Store.Branches;
                Choice("Auto ship "+i,waiting ? "자동 대기" : auto ? "자동 켜짐" : "자동 꺼짐",151,y,111,()=>
                {
                    if (!Store.SetAutoShip(site,!auto)) return;
                    Post();
                    ShowPage(Page.Dispatch);
                },auto ? Mint : art.Tool("ivory"),15).interactable=open;
            }
            string tip=!Store.Automatic ? "자동 납품은 자동 보충을 켜야 시작해요." :
                missing!=null ? missing+" 목표를 1개 이상 정하면 자동 납품해요." :
                "목표가 있는 빵을 본점 판매마다 최대 1개 더 보내요.";
            Line(tip,-58,15);
            if (Store.Known(Bread.Loaf))
                Choice("Loaf goal","식빵 목표 "+Store.Goal(Bread.Loaf)+"개",-114,-100,181,()=>Select(Bread.Loaf),Mint,16);
            Choice("Cheese goal","치즈빵 목표 "+Store.Goal(Bread.Cheese)+"개",92,-100,199,()=>Select(Bread.Cheese),Mint,16);
        }

        void AddVillageButton()
        {
            // Clear the west extension at the top and the goal at the bottom
            // even on a narrow phone. The labelled island is one touch target.
            village=Press(service,"Village",art.villageButton,OpenVillage);
            Place(village.transform,0,.55f,33,0,60,66);
            village.image.preserveAspect=true;
            var plate=Art(village.transform,art.villageLeaf,0,-22,57,34,false);
            InkAt(plate.transform,"마을",15,0,-3,41,20);
        }

        void OpenVillage()
        {
            streetFrom=page;
            ShowPage(Page.Street);
        }

        public void Visit(int id)
        {
            if (page!=Page.Street || (uint)id>=addresses.Length) return;
            if (id==0) ShowPage(Page.Floor);
            else ShowPage(id<=Store.Branches ? Page.Dispatch : Page.Growth);
        }

        void StreetPage()
        {
            sheet.enabled=false;
            shade.gameObject.SetActive(false);
            Place(Leaf.Find("Close page"),1,1,-40,-31,70,52);
            Button Sign(string id,string text,float width,Sprite cloth,UnityEngine.Events.UnityAction hit)
            {
                var control=Paper(Leaf,id,cloth,hit,0,0,width,52);
                InkAt(control.transform,text,17,0,-5,width-12,25);
                return control;
            }
            var mode=Sign("Walk",Strolling ? "마을 지도" : "둘러보기",104,art.villageLeaf,
                ()=>ShowPage(Strolling ? Page.Street : Page.Stroll));
            Place(mode.transform,1,1,-133,-31,104,52);
            villageGuide=(RectTransform)mode.transform;
            if (Strolling) return;
            var sign=Art(Leaf,art.door,0,0,166,52,false);
            // Leave the whole train visible above the post office.
            Place(sign.transform,0,0,88,31,166,52);
            if (Store.Branches==0) InkAt(sign.transform,"치즈 마을",19,0,-5,132,26);
            else
            {
                Art(sign.transform,art.coin,-57,-5,28,28);
                InkAt(sign.transform,$"지점 매출 {Store.BranchIncome}골드",16,14,-5,119,26);
            }
            addresses[0]=Sign("Head office","본점",78,art.villageRose,()=>Visit(0));
            for (int i=0;i<2;i++)
            {
                int site=i;
                bool open=i<Store.Branches;
                string status=open ? $" {Store.Dispatches(i)}/{BakeryBusiness.BranchLimit(i)}" : " 준비";
                addresses[i+1]=Sign("Visit "+i,SiteName(i)+status,120,open ? art.door : art.villageLeaf,
                    ()=>Visit(site+1));
            }
        }

        void DrawAddresses(BakehouseView room)
        {
            sheet.rectTransform.sizeDelta=Safe.sizeDelta;
            if (Strolling)
            {
                // Both buttons share the top right anchor. Use the actual left
                // button and the same edge guide the HUD applies in Fit.
                var corner=last.max+(villageGuide.anchoredPosition+villageGuide.rect.min)*scale;
                room.FrameGreetings(given,corner);
                return;
            }
            for(int i=0;i<addresses.Length;i++)
            {
                var target=(RectTransform)addresses[i].transform;
                var at=(room.Address(i)-last.center)/scale;
                float edge=.5f*(Safe.sizeDelta.x-target.sizeDelta.x)-3;
                at.x=Mathf.Clamp(at.x,-edge,edge);
                float top=.5f*(Safe.sizeDelta.y-target.sizeDelta.y)-3;
                at.y=Mathf.Clamp(at.y,-top,top);
                target.anchoredPosition=at;
            }
        }

        void LeaveTransfer()
        {
            bool first=Store.Transfer.notice;
            Store.DismissTransfer();
            persist();
            ShowPage(first ? (Store.ReturnSlip.Pending ? Page.Return : Page.Floor) : Page.Growth);
        }

        void TransferPage()
        {
            var t=Store.Transfer;
            Title("이전 가게 장부");
            Line($"{t.day}일차 매출 {Gold(t.sales)}골드    ·    재료비 {Gold(t.materials)}골드",60);
            Line($"지점 {t.branchIncome} · 위탁 {t.awayIncome}골드는 매출에 포함됐어요.",29,16);
            Line($"남은 재료 {Gold(t.supplies)}골드어치를 먼저 사용해요.",-2,16);
            Line(t.pending>0 && !Store.CanClaimTransfer ? "지갑이 가득 찼어요. 골드를 쓴 뒤 받아 주세요." :
                t.notice ? "자동 보충은 꺼져 있어요. 매장에서 켤 수 있어요." :
                $"이전 장부의 투자 {Gold(t.purchases)}골드    ·    지급한 급여 {t.wages}골드",-35,16);
            Choice("Transfer claim",t.pending==0 ? "수령 완료" : Gold(t.pending)+"골드 받기",-96,-92,184,()=>
            {
                if (!Store.ClaimTransfer()) return;
                Post(Foley.Coins);
                ShowPage(Page.Transfer);
            }).interactable=Store.CanClaimTransfer;
            Choice("Transfer done",t.notice ? "영업 계속" : "돌아가기",96,-92,171,LeaveTransfer,Mint);
        }
    }
}
