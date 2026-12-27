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
            "", "130%부터는 넉넉한 손님만 깎아 줘요.",
            "빵이 다 구워지고 2초 뒤에 대신 꺼내요.", "치즈가 반죽하는 시간을 최대 0.5초 줄여요.",
            "한 판에 최대 5골드까지 재료비를 아껴요.", "급여를 받지 않고 피로를 풀어요."
        };

        string Forecast(Bread id)
        {
            int guests=Store.Demand(id);
            if (Store.Branches==2 && Store.Contract(0).Bread==id && Store.Contract(1).Bread==id)
            {
                int pieces=Store.Contract(0).Pieces+Store.Contract(1).Pieces-Store.Dispatches(0)-Store.Dispatches(1);
                return $"본점 {guests}명 · 두 지점에 {pieces}개 남음";
            }
            for (int i=0;i<Store.Branches;i++)
            {
                if (Store.Contract(i).Bread!=id) continue;
                int left=Store.Contract(i).Pieces-Store.Dispatches(i);
                string offer=left==0 ? "오늘 완료" : $"{left}개 남음 · 개당 {Store.Contract(i).Price}골드";
                return $"본점 {guests}명 · {SiteName(i)} {offer}";
            }
            if (guests==0) return "이 빵을 찾는 손님이 없어요";
            if (Store.Continuous)
            {
                var plan=Store.Estimate(id,Store.PricePercent(id));
                return $"예상 {plan.Buyers}/{plan.Requests}명   ·   매출 {Count(plan.Receipts)}   ·   마진 {Signed(plan.Margin)}";
            }
            return Store.Cashier>=0 ? $"손님 {guests}명 · 계산 담당이 흥정해요" :
                $"이 가격에 살 손님  {guests}명 중 {Store.Demand(id,true)}명";
        }

        Sprite StaffPortrait(int index) => art.Tool(index==0 ? "crew_cookie" : "crew_pepper");
        Sprite ProjectArt(FitOut item) => item==FitOut.Floor ? art.Tool("shop") : item==FitOut.Staff ?
            StaffPortrait(Store.Staff) : art.Tool("outlet");
        string ProjectName(FitOut item) => item==FitOut.Floor ? "매장 증축" :
            item==FitOut.Staff ? StaffName(Store.Staff)+" 채용" : SiteName(Store.Branches)+" 열기";

        void GrowthPage()
        {
            Panel(GridW,U(266));
            Title("우리 가게 키우기");
            if (Store.Transfer.day>0) TopLink("Previous book","이전 장부",()=>ShowPage(Page.Transfer));
            string when=Store.Expanded ? "내일 또 확장할 수 있어요" : "하루에 한 가지를 골라요";
            Budget(when);
            for (int i=0;i<3;i++)
            {
                var item=FitOut.Floor+i;
                int level=Store.Level(item);
                string name=item==FitOut.Floor ? "증축" : item==FitOut.Staff ? "알바" : "지점";
                bool complete=level==2, locked=!complete && !Store.RoomFor(item);
                int price=Store.ExpansionPrice(item);
                var card=Key(Leaf,"Grow "+item,()=>{ selection=item; ShowPage(Page.Contract); },
                    StepX*(i-1),FirstY-U(152),CardW,U(204),null,PaperRole.Card);
                var face=Face(card);
                var picture=Draw(face,ProjectArt(item),0,U(54),U(63),U(63));
                Label(face,$"{name}  {level}/2",Theme.body,0,0,CardW-24,TextRow);
                if (complete)
                {
                    Label(face,"완료",Theme.caption,0,-U(52),CardW-24,TextRow);
                    Selected(card,true);
                    Disabled(card,"두 단계 모두 마쳤어요");
                }
                else if (locked)
                {
                    picture.material=stock.Print(2,Pigment.Cocoa300);
                    Symbol(face,Theme.padlock,-CardW*.30f,U(53),U(38),Pigment.Cocoa600);
                    Label(face,item==FitOut.Staff ? "증축 필요" : "채용 필요",Theme.caption,0,-U(52),CardW-24,TextRow);
                }
                else Amount(face,price,0,-U(52),price>Store.Cash);
            }
            Footer("Team","알바 관리",()=>ShowPage(Page.Team),-1,false);
            Footer("Dispatch","지점 납품",()=>ShowPage(Page.Dispatch),1);
        }

        void ContractPage()
        {
            var item=selection;
            int price=Store.ExpansionPrice(item);
            Panel(DialogW,U(273));
            Title(ProjectName(item));
            Draw(Leaf,ProjectArt(item),0,FirstY-U(40),U(76),U(76));
            Line($"비용 {Count(price)}골드   ·   보유 {Gold(Store.Cash)}골드",FirstY-U(105));
            string effect=item==FitOut.Floor ? "다음 날부터 손님이 2명 더 와요." :
                item==FitOut.Staff ? "일한 시간 20초마다 1골드예요." :
                $"{Name(BakeryBusiness.BranchBread(Store.Branches))} 한 개에 {BakeryBusiness.BranchPrice(Store.Branches)}골드를 받아요.";
            Line(effect,FirstY-U(148),Theme.caption);
            string benefit=item==FitOut.Floor ? "매장이 넓어져서 알바를 한 명 더 둘 수 있어요." :
                item==FitOut.Staff ? "계산, 진열, 반죽, 재료 중 하나를 맡겨요." :
                $"진열된 빵을 하루 {BakeryBusiness.BranchLimit(Store.Branches)}개까지 보내요.";
            Line(benefit,FirstY-U(185),Theme.caption);
            string prompt=Store.Expanded ? "오늘은 이미 확장했어요." :
                !Store.RoomFor(item) ? (item==FitOut.Staff ? "먼저 매장을 증축해 주세요." : "먼저 알바를 채용해 주세요.") :
                price>Store.Cash ? Count(price-Store.Cash)+"골드 더 모아 주세요." : "오늘의 확장 기회를 사용해요.";
            Ribbon(prompt,FirstY-U(236));
            Footer("Keep shop","돌아가기",BackPage,-1,false);
            var buy=Footer("Confirm growth",ProjectName(item),()=>
            {
                if (!Store.Improve(item)) return;
                Purchased(item);
                ShowPage(Page.Growth);
                PurchaseNotice(item==FitOut.Staff ? StaffName(Store.Staff-1)+" 출근" : "확장 완료",price);
            },1);
            if (!Store.CanExpand(item)) Disabled(buy,prompt);
        }

        void TeamPage()
        {
            float h=Mathf.Max(U(120),ActionHeight+2*Theme.padding);
            Panel(MenuW,2*h+3*TextRow+Theme.cardGap,false);
            Title("알바 관리");
            if (Store.Staff>0) TopLink("Schedule","업무 배치",()=>ShowPage(Page.Schedule));
            Line($"오늘 예상 급여 {Count(Store.Wages)}골드   ·   어제 지급 {Count(Store.YesterdayWages)}골드",
                FirstY-.5f*TextRow,Theme.caption);
            for (int i=0;i<2;i++)
            {
                int index=i;
                float y=FirstY-TextRow-Gap-h*.5f-(h+Theme.cardGap)*i;
                bool hired=i<Store.Staff;
                var card=Note("Worker row "+i,0,y,Inner,h);
                var row=card.transform;
                var portrait=Draw(row,StaffPortrait(i),-Inner*.411f,0,U(79),U(79));
                if (!hired)
                {
                    portrait.material=stock.Print(2,Pigment.Cocoa300);
                    Symbol(row,Theme.padlock,-Inner*.375f,-U(22),U(31),Pigment.Cocoa600);
                }
                string detail=hired ? $"피로 {Store.Fatigue(i)}   효율 {Store.Efficiency(i)}%   {Store.Worker(i).tasks}회" :
                    (i+1)+"단계 증축 후 채용해요";
                Caption(row,StaffName(i)+"   ·   "+(hired ? Jobs[(int)Store.Role(i)] : "채용 전"),Theme.body,
                    .18f,.5f,.665f,.88f,TextAnchor.MiddleLeft);
                Caption(row,detail,Theme.caption,.18f,.11f,.665f,.5f,TextAnchor.MiddleLeft);
                bool busy=Store.AtWorkWithTray(i);
                var edit=Key(row,"Worker "+i,()=>
                {
                    worker=index;
                    if (hired) ShowPage(Page.Duties);
                    else { selection=FitOut.Staff; ShowPage(Page.Contract); }
                },Inner*.327f,0,Inner*.274f,ActionHeight,busy ? "이동 중" : hired ? "업무 선택" : "채용하기");
                if (busy || !hired && i!=Store.Staff) Disabled(edit,busy ? "빵을 옮기는 중이에요" : "쿠키부터 채용해요");
            }
            Line("자동 보충을 꺼도 일해요. 쉴 때는 급여가 나가지 않아요.",-Top+.62f*TextRow,Theme.caption);
        }

        void SchedulePage()
        {
            Panel(MenuW,3*Row+2*TextRow,false);
            Title("업무 배치");
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            bool active=worker<Store.Staff;
            if (!active) worker=0;
            if (Store.Staff==0)
            {
                Line("증축 후 쿠키를 채용해요.",FirstY-TextRow);
                Footer("Start hiring","계약 보기",()=>{ selection=FitOut.Staff; ShowPage(Page.Contract); });
                return;
            }
            hintLine=Line("얼굴을 끌어 놓거나 알바와 업무를 차례로 눌러요.",FirstY-TextRow/2,Theme.caption);
            var targets=new Button[5];
            void Assign(int index,Duty job)
            {
                bool moved=Store.Assign(index,job);
                if (moved) { worker=index; Post(Foley.Page); }
                ShowPage(Page.Schedule);
                if (moved) Toast(StaffName(index)+" · "+Jobs[(int)job]);
            }
            for (int i=0;i<Store.Staff;i++)
            {
                int index=i;
                var hit=Key(Leaf,"Assign "+index,()=>{ worker=index; ShowPage(Page.Schedule); },
                    Store.Staff==1 ? 0 : (i-.5f)*StepX,y,CardW,ActionHeight,null,PaperRole.Card);
                var portrait=Draw(Face(hit),StaffPortrait(i),-CardW*.32f,0,U(58),U(58));
                Caption(Face(hit),StaffName(i)+" · "+Jobs[(int)Store.Role(i)],Theme.caption,.28f,.04f,.96f,.96f);
                Surface(hit).Paint(worker==i ? Pigment.Cheese400 : Pigment.Cream100,worker==i);
                if (Store.AtWorkWithTray(i)) Disabled(hit,"빵을 옮기는 중이에요");
                var drag=hit.gameObject.AddComponent<RosterDrag>();
                drag.picture=portrait;
                drag.targets=targets;
                drag.assign=d=>Assign(index,d);
            }
            for (int i=0;i<targets.Length;i++)
            {
                Duty job=(Duty)(i+1);
                int on=Store.Employee(job);
                string label=Jobs[(int)job]+(on<0 ? "" : " · "+StaffName(on));
                var hit=targets[i]=Key(Leaf,"Slot "+job,()=>Assign(worker,job),
                    StepX*(i%3-1),y-Row*(1+i/3),CardW,ActionHeight,null,PaperRole.Tab);
                Caption(Face(hit),label,Theme.smallButton,.33f,.07f,.96f,.93f);
                Symbol(Face(hit),on<0 ? art.Tool("check") : StaffPortrait(on),-CardW*.326f,0,U(43),
                    on<0 ? Pigment.Cocoa300 : Pigment.Cocoa600);
                if (Store.AtWorkWithTray(on)) Disabled(hit,"빵을 옮기는 중이에요");
            }
            Key(Leaf,"Go to work",()=>ShowPage(Page.Floor),StepX,y-2*Row,CardW,ActionHeight,"영업 계속",PaperRole.Primary);
            Line("빈자리는 바로 배치하고, 담당이 있으면 서로 교대해요.",-Top+.55f*TextRow,Theme.caption);
        }

        void DutiesPage()
        {
            var current=Store.Role(worker);
            Panel(GridW,2*Row+3*TextRow,false);
            Title(StaffName(worker)+"의 업무");
            Line(JobTips[(int)current],FirstY-TextRow*.5f,Theme.caption);
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            for (int i=0;i<5;i++)
            {
                var job=(Duty)(i+1);
                bool swap=job!=Duty.Rest && Store.Employee(job)>=0 && job!=current;
                string label=Jobs[(int)job]+(current==job ? " 중" : swap ? " 교대" : "");
                var hit=Key(Leaf,"Duty "+job,()=>
                {
                    if (!Store.Assign(worker,job)) return;
                    Post();
                    ShowPage(Page.Duties);
                },(i%3-1)*StepX,i<3 ? y : y-Row,CardW,ActionHeight,label,PaperRole.Tab);
                if (job==current) Surface(hit).Paint(Pigment.Cheese400,true);
                else if (Store.AtWorkWithTray(Store.Employee(job))) Disabled(hit,"빵을 옮기는 중이에요");
            }
            Key(Leaf,"Roster",()=>ShowPage(Page.Team),StepX,y-Row,CardW,ActionHeight,"알바 관리",PaperRole.Primary);
            Line("다른 알바가 맡은 업무를 고르면 서로 교대해요.",-Top+TextRow*.65f,Theme.caption);
        }

        void DispatchPage()
        {
            float h=Mathf.Max(U(97),ActionHeight+Theme.padding);
            Panel(MenuW,2*h+Theme.cardGap+2*TextRow);
            Title("지점 납품");
            TopLink("Street","마을 보기",OpenVillage);
            string missing=null;
            Bread low=Bread.None;
            for (int i=0;i<2;i++)
            {
                int site=i;
                var id=Store.Contract(i).Bread;
                bool open=i<Store.Branches, auto=Store.AutoShip(i);
                bool waiting=auto && (!Store.Automatic || Store.Goal(id)==0);
                if (auto && Store.Dispatches(i)<Store.Contract(i).Pieces && Store.Goal(id)<Store.DispatchGoal(id))
                {
                    if (Store.DispatchGoal(id)>1) low=id;
                    else if (missing==null) missing=Name(id);
                }
                var row=Note("Branch "+i,0,FirstY-h/2-(h+Theme.cardGap)*i,Inner,h).transform;
                if (open)
                {
                    var offers=Key(row,"Orders "+site,()=>
                    {
                        outlet=site;
                        proposedOrder=Store.Orders(site).next;
                        raiseTarget=false;
                        ShowPage(Page.Offers);
                    },-Inner*.42f,0,Mathf.Max(U(88),Touch),ActionHeight,null,PaperRole.Tab);
                    Draw(Face(offers),art.MenuPicture(id),0,ActionHeight*.155f,U(41),U(35));
                    Caption(Face(offers),"조건",Theme.minimum,.03f,.03f,.97f,.42f);
                    Surface(offers).Hint="메뉴와 납품 조건 고르기";
                    if (Store.Orders(i).current!=Store.Orders(i).next) Surface(offers).Paint(Pigment.Cheese400,true);
                }
                else Draw(row,art.MenuPicture(id),-Inner*.424f,0,U(58),U(56));
                Caption(row,SiteName(i)+"   ·   "+(open ? $"{Store.Dispatches(i)}/{Store.Contract(i).Pieces}" : "준비 중"),
                    Theme.body,.167f,.5f,.517f,.92f,TextAnchor.MiddleLeft);
                Caption(row,$"{Name(id)} {Store.Stock(id)}개   ·   {Store.Contract(i).Price}골드",Theme.caption,
                    .167f,.08f,.517f,.5f,TextAnchor.MiddleLeft);
                string label=Store.CanShip(i) ? "1개 납품" : Store.Dispatches(i)>=Store.Contract(i).Pieces ?
                    "오늘 완료" : Store.Stock(id)==0 ? "재고 없음" :
                    Store.Spare(id)==0 ? "손님 몫" : "지갑 가득";
                float w=(Inner*.45f-Gap)/2;
                var send=Key(row,"Ship "+i,()=>
                {
                    if (!open) { selection=FitOut.Branch; ShowPage(Page.Contract); return; }
                    if (!Store.Ship(site)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Dispatch);
                },Inner*.25f-(w+Gap)/2,0,w,ActionHeight,open ? label : "출점하기");
                if (open ? !Store.CanShip(i) : i!=Store.Branches)
                    Disabled(send,open ? label : "역 앞점부터 열어요");
                var deliver=Key(row,"Auto ship "+i,()=>
                {
                    if (!Store.SetAutoShip(site,!auto)) return;
                    Post();
                    ShowPage(Page.Dispatch);
                },Inner*.25f+(w+Gap)/2,0,w,ActionHeight,waiting ? "자동 대기" : auto ? "자동 켜짐" : "자동 꺼짐",
                    PaperRole.Tab);
                if (!open) Disabled(deliver,"먼저 지점을 열어요");
                else if (auto) Surface(deliver).Paint(Pigment.Cheese400,true);
            }
            string tip=!Store.Automatic ? "자동 납품은 자동 보충을 켜야 시작해요." :
                low!=Bread.None ? $"본점도 {Name(low)}만 팔아요 · 납품하려면 목표 {Store.DispatchGoal(low)}개를 추천해요." :
                missing!=null ? missing+" 목표를 1개 이상 정하면 자동 납품해요." :
                "목표가 있는 빵을 본점 판매마다 최대 1개 더 보내요.";
            Line(tip,FooterY+ActionHeight/2+TextRow,Theme.caption);
            var rail=Store.Contract(0).Bread;
            var park=Store.Contract(1).Bread;
            bool two=Store.Known(rail) && rail!=park;
            if (two)
                Footer("Loaf goal",Name(rail)+" 목표 "+Store.Goal(rail)+"개",()=>Select(rail),-1,false);
            Footer("Cheese goal",Name(park)+" 목표 "+Store.Goal(park)+"개",()=>Select(park),two ? 1 : 0);
        }

        void AddVillageButton()
        {
            village=Key(service,"Village",OpenVillage,0,0,0,0,null,PaperRole.Icon,true);
            var face=Face(village);
            Draw(face,art.Tool("shop"),0,IconSize*.16f,IconSize*.60f,IconSize*.50f);
            Caption(face,"마을",Theme.caption,.05f,.025f,.95f,.45f);
            Surface(village).Hint="마을 지도와 산책";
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
            shade.gameObject.SetActive(false);
            float s=IconSize;
            var close=Close(Leaf,"Close page",BackPage);
            Place(close.transform,1,1,-s/2,-s/2,s,s);
            float modeWidth=Mathf.Max(U(164),s);
            var mode=Key(Leaf,"Walk",()=>ShowPage(Strolling ? Page.Street : Page.Stroll),
                0,0,modeWidth,s,Strolling ? "마을 지도" : "둘러보기",PaperRole.Secondary,true);
            Place(mode.transform,1,1,-s-Gap-modeWidth/2,-s/2,modeWidth,s);
            villageGuide=(RectTransform)mode.transform;
            if (Strolling) return;
            float w=Store.Branches==0 ? U(170) : U(272);
            var sign=Sheet(Leaf,"Village balance",PaperRole.Chip,w,U(56),true);
            Place(sign.transform,0,0,w/2,U(28),w,U(56));
            if (Store.Branches==0) Caption(sign.transform,"치즈 마을",Theme.body,.05f,.08f,.95f,.92f);
            else
            {
                Symbol(sign.transform,art.Tool("coin"),-w*.37f,0,U(36),Pigment.Cheese400);
                Caption(sign.transform,$"지점 매출 {Count(Store.BranchIncome)}골드",Theme.smallButton,.19f,.05f,.95f,.95f);
            }
            addresses[0]=Key(Leaf,"Head office",()=>Visit(0),0,0,U(108),Touch,"본점",PaperRole.Chip,true);
            for (int i=0;i<2;i++)
            {
                int site=i;
                bool open=i<Store.Branches;
                string status=open ? $" {Store.Dispatches(i)}/{Store.Contract(i).Pieces}" : " 준비";
                var address=Key(Leaf,"Visit "+i,()=>Visit(site+1),0,0,U(184),Touch,
                    SiteName(i)+status,PaperRole.Chip,true);
                if (open) Surface(address).Paint(Pigment.Cream50);
                addresses[i+1]=address;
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
                if (i==0)
                {
                    // Keep the roof label beside the doorway on a short screen.
                    float gap=(room.Door(0).y-last.center.y)/scale;
                    if (at.y-gap<(target.sizeDelta.y+Touch)*.5f)
                        at.x-=target.sizeDelta.x*.5f+Touch*.5f+Gap;
                }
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
            Panel(DialogW,TextRow*5);
            Title("이전 가게 장부");
            Line($"{t.day}일차 매출 {Gold(t.sales)}골드   ·   재료비 {Gold(t.materials)}골드",FirstY-.55f*TextRow);
            Line($"지점 {Count(t.branchIncome)} · 위탁 {Count(t.awayIncome)}골드 포함",FirstY-1.65f*TextRow,Theme.caption);
            Line($"남은 재료 {Gold(t.supplies)}골드어치부터 사용해요.",FirstY-2.75f*TextRow,Theme.caption);
            Line(t.pending>0 && !Store.CanClaimTransfer ? "골드를 먼저 써 주세요." :
                t.notice ? "자동 보충은 가게에서 켤 수 있어요." :
                $"이전 투자 {Gold(t.purchases)}골드   ·   급여 {Count(t.wages)}골드",FirstY-3.85f*TextRow,Theme.caption);
            bool claim=Store.CanClaimTransfer;
            var collect=Footer("Transfer claim",t.pending==0 ? "수령 완료" : Gold(t.pending)+"골드 받기",()=>
            {
                if (!Store.ClaimTransfer()) return;
                Post(Foley.Coins);
                ShowPage(Page.Transfer);
            },claim ? 1 : -1,claim);
            if (!claim) Disabled(collect,t.pending==0 ? "이미 받았어요" : "먼저 지갑을 비워 주세요");
            Footer("Transfer done",t.notice ? "영업 계속" : "돌아가기",LeaveTransfer,claim ? -1 : 1,!claim);
        }
    }
}
