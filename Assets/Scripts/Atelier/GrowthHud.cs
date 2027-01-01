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
            "", "빵값이 130% 이상이면 예산이 120% 이상일 때만 할인해요.",
            "빵이 다 구워지고 2초 뒤에 대신 꺼내요.", "치즈가 반죽하는 시간을 최대 0.5초 줄여요.",
            "한 판에 최대 5골드까지 재료비를 아껴요.", "급여를 받지 않고 피로를 풀어요."
        };

        string Forecast(Bread id)
        {
            if (Store.PreviewTomorrow)
            {
                return PriceForecast(id,"내일 ");
            }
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
            if (Store.Continuous) return PriceForecast(id,"");
            return Store.Cashier>=0 ? $"손님 {guests}명 · 계산 담당이 흥정해요" :
                $"이 가격에 살 손님  {guests}명 중 {Store.Demand(id,true)}명";
        }

        string PriceForecast(Bread id,string when)
        {
            var plan=Store.Estimate(id,Store.PricePercent(id));
            if (plan.Requests==0) return "내일은 이 빵을 찾는 손님이 없어요.";
            if (plan.Buyers==0)
                return Store.FirstBuyerBelow(id,Store.PricePercent(id),out int tag,out var lower)
                    ? $"{when}{plan.Requests}명 모두 예산 초과 · {tag}골드면 {lower.Buyers}명"
                    : $"{when}{plan.Requests}명 모두 예산 초과";
            if (Store.Automatic && plan.Uncovered>0)
                return $"{when}수요 {plan.Buyers}명 · 판매 최대 {plan.Covered}명 · {plan.Uncovered}개 부족";
            string basis=!Store.Automatic && plan.Uncovered>0 ? "다 구우면" : "예상 판매";
            return $"{when}{basis} {plan.Buyers}/{plan.Requests}명   ·   매출 {Count(plan.Receipts)}   ·   이익 {Signed(plan.Margin)}";
        }

        Sprite StaffPortrait(int index) => art.Tool(index==0 ? "crew_cookie" : "crew_pepper");
        Sprite ProjectArt(FitOut item) => item==FitOut.Floor ? art.Tool("shop") : item==FitOut.Staff ?
            StaffPortrait(Store.Staff) : art.Tool("outlet");
        string ProjectName(FitOut item) => item==FitOut.Floor ? "매장 증축" :
            item==FitOut.Staff ? StaffName(Store.Staff)+" 채용" : SiteName(Store.Branches)+" 열기";

        // The second tier is a permanent milestone. Keep its check mark
        // and turn the same card into a shortcut to the work it unlocked.
        int OutletToReview()
        {
            for (int i=0;i<Store.Branches;i++)
                if (Store.Dispatches(i)<Store.Contract(i).Pieces) return i;
            return 0;
        }

        string GrowthStatus(FitOut item)
        {
            if (item==FitOut.Floor)
                return Store.MenuSelection==0 ? $"기본 메뉴 · {Store.MenuCapacity}칸" :
                    $"메뉴 {BakeryBusiness.MenuCount(Store.MenuSelection)}/{Store.MenuCapacity}종";
            if (item==FitOut.Staff)
                return Jobs[(int)Store.Role(0)]+" · "+Jobs[(int)Store.Role(1)];
            int done=Store.Dispatches(0)+Store.Dispatches(1);
            return $"납품 {done}/{Store.Contract(0).Pieces+Store.Contract(1).Pieces}개";
        }

        void GrowthPage()
        {
            Panel(GridW,U(296));
            Title("우리 가게 키우기");
            if (Store.Transfer.day>0) TopLink("Previous book","이전 장부",()=>ShowPage(Page.Transfer));
            Budget(!Store.NextOutletStep.HasValue ? "두 지점 모두 영업 중" :
                Store.Expanded ? "오늘은 확장을 마쳤어요" : "확장은 하루에 한 번이에요");
            // On a 360pt display with a home bar the panel can reach
            // its height limit before the art does. Reserve both rows of
            // controls before laying out the drawing and the three lines.
            float top=FirstY-U(BakeryTheme.HeadingArt+BakeryTheme.ReadingInset);
            float space=top-FooterY-ActionHeight*.5f-Gap;
            bool shortCard=space<U(224);
            float height=Mathf.Min(space,U(shortCard ? 200 : 224));
            float iconY=U(shortCard ? 64 : 72);
            for (int i=0;i<3;i++)
            {
                var item=FitOut.Floor+i;
                int level=Store.Level(item);
                string name=item==FitOut.Floor ? "증축" : item==FitOut.Staff ? "알바" : "지점";
                bool complete=level==2, locked=!complete && !Store.RoomFor(item);
                float width=CardW-2*U(BakeryTheme.Related);
                int site=complete && item==FitOut.Branch ? OutletToReview() : 0;
                void Open()
                {
                    if (!complete) { selection=item; ShowPage(Page.Contract); }
                    else if (item==FitOut.Floor) { proposed=Store.MenuSelection; ShowPage(Page.Menu); }
                    else if (item==FitOut.Staff) ShowPage(Page.Schedule);
                    else OpenOrders(site);
                }
                var card=Key(Leaf,"Grow "+item,Open,
                    StepX*(i-1),top-height*.5f,CardW,height,null,PaperRole.Card);
                var face=Face(card);
                float image=U(shortCard ? BakeryTheme.Loaf : BakeryTheme.HeadingArt);
                var picture=Draw(face,ProjectArt(item),0,iconY,image,image);
                Label(face,$"{name}  {level}/2",Theme.body,0,U(shortCard ? 12 : 16),width,TextRow);
                string benefit=complete ? GrowthStatus(item) :
                    item==FitOut.Floor ? $"메뉴 {Store.MenuCapacity}→{Store.MenuCapacity+2}칸" :
                    item==FitOut.Staff ? StaffName(level)+" · "+Jobs[(int)Store.HiringRole] :
                    SiteName(level)+" · "+Name(Store.Contract(level).Bread);
                Label(face,benefit,Theme.caption,0,-U(28),width,TextRow);
                float status=-iconY;
                if (complete)
                {
                    string action=item==FitOut.Floor ? "메뉴판 편집" :
                        item==FitOut.Staff ? "업무 배치" : SiteName(site)+" 계약";
                    Label(face,action,Theme.caption,0,status,width,TextRow);
                    Selected(card,true);
                }
                else if (locked)
                {
                    picture.material=stock.Print(2,Pigment.Cocoa300);
                    Symbol(face,Theme.padlock,-CardW*.30f,iconY,U(40),Pigment.Cocoa600);
                    Label(face,item==FitOut.Staff ? "증축 필요" : "채용 필요",Theme.caption,0,status,width,TextRow);
                }
                else QuoteCost(face,Store.ExpansionPrice(item),0,status,CardW-U(BakeryTheme.Related));
            }
            WithSymbol(Footer("Team",Store.Staff==0 ? "알바 관리" : "급여와 피로",()=>ShowPage(Page.Team),-1,false),art.Tool("crew_cookie"));
            WithSymbol(Footer("Dispatch",Store.Branches==0 ? "지점 납품" : "빵 보내기",()=>ShowPage(Page.Dispatch),1,Store.Branches>0),art.Tool("outlet"));
        }

        Page contractFrom=Page.Growth;
        FitOut? requestedContract;

        void ContractPage()
        {
            var item=selection;
            int price=Store.ExpansionPrice(item);
            bool ready=Store.CanExpand(item);
            bool trackable=Store.CanTrack(item);
            var tracked=Store.TrackedProject;
            bool pinned=tracked==item;
            bool replacing=tracked.HasValue && !pinned;
            Panel(DialogW,U(248));
            Title(ProjectName(item));
            if (trackable)
                TopLink("Track expansion",pinned ? "목표 해제" :
                    replacing ? "목표 변경" : "달력에 표시",()=>
                {
                    if (!Store.TrackProject(pinned ? (FitOut?)null : item)) return;
                    Post(Foley.Page);
                    ShowPage(Page.Contract);
                },!ready && !tracked.HasValue ? PaperRole.Primary : PaperRole.Secondary);
            EstimateRow(ProjectArt(item),price);
            string effect=item==FitOut.Floor ? "다음 날부터 손님이 2명 더 와요." :
                item==FitOut.Staff ? "일한 시간 20초마다 1골드예요." :
                $"{Name(Store.Contract(Store.Branches).Bread)} 한 개에 {Store.Contract(Store.Branches).Price}골드를 받아요.";
            ReadingLine(effect,FirstY-U(124));
            string benefit=item==FitOut.Floor ? $"메뉴 {Store.MenuCapacity}→{Store.MenuCapacity+2}칸 · 알바 한 자리 추가" :
                item==FitOut.Staff ? $"{Jobs[(int)Store.HiringRole]}부터 맡아요. 업무는 바꿀 수 있어요." :
                $"진열된 빵을 하루 {Store.Contract(Store.Branches).Pieces}개까지 보내요.";
            ReadingLine(benefit,FirstY-U(160));
            Footer("Keep shop","돌아가기",BackPage,-1,false);

            // A locked outlet can depend on both a floor and a hire. Open
            // the first reachable estimate, with a separate guarded payment.
            if (Store.ExpansionStep(item) is FitOut step && step!=item)
            {
                string reason=step==FitOut.Floor ? "먼저 매장을 넓혀요." :
                    StaffName(Store.Staff)+" 채용이 먼저예요.";
                Ribbon(reason,FirstY-U(216));
                Footer("Required estimate",step==FitOut.Floor ? "증축 견적" : "채용 견적",()=>
                {
                    requestedContract=item;
                    selection=step;
                    ShowPage(Page.Contract);
                },1);
                return;
            }

            string blocked=ready ? null : !trackable ? "지금은 확장할 수 없어요." :
                Store.Expanded ? "다음 영업일에 확장할 수 있어요." :
                Count(price-Store.Cash)+"골드 더 모아 주세요.";
            string prompt=ready ? IngredientWarning(item) ?? "오늘의 확장 기회를 사용해요." :
                !trackable || Store.Expanded ? blocked : ExpansionIncome(item);
            blockedNote=Ribbon(prompt,FirstY-U(216));
            Payment("Confirm growth",ProjectName(item),()=>
            {
                if (!Store.Improve(item)) return;
                Purchased(item);
                ShowPage(Page.Growth);
                PurchaseNotice(item==FitOut.Staff ? StaffName(Store.Staff-1)+" 출근" : "확장 완료",price);
            },1,blocked:blocked);
        }

        // A ready ticket is a cash delta (ingredients are already paid).
        // A board estimate instead deducts production costs. Neither reserves
        // money, credits a sale or predicts how quickly the shop can bake.
        string ExpansionIncome(FitOut item)
        {
            if (Store.SaleBeforeProject(item,out var sale))
                return (sale.Discount ? "이번만 할인하면 " : "지금 팔면 ")+Signed(sale.Net)+"골드";
            var board=Store.EstimateBoard(Store.MenuSelection);
            if (board.Requests==0) return "다음 주문을 기다려요.";
            if (board.Buyers==0) return "손님 예산에 맞춰 가격을 내려 보세요.";
            int buyers=ProjectedSales(board);
            if (buyers==0) return $"{Name(board.FirstMissing)} 보충 목표를 확인해요.";
            string when=Store.PreviewTomorrow ? "내일" : "오늘";
            return $"{when} {buyers}개 팔면 예상 이익 {Signed(ProjectedProfit(board))}골드";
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
                var portrait=Draw(row,StaffPortrait(i),-Inner*.411f,0,U(80),U(80));
                if (!hired)
                {
                    portrait.material=stock.Print(2,Pigment.Cocoa300);
                    Symbol(row,Theme.padlock,-Inner*.375f,-U(24),U(32),Pigment.Cocoa600);
                }
                string detail=hired ? $"피로 {Store.Fatigue(i)}   효율 {Store.Efficiency(i)}%   오늘 {Store.Worker(i).tasks}번" :
                    (i+1)+"단계 증축 후 채용해요";
                var record=Store.Record(i);
                string badge=record.Pin==0 ? "" : "   ·   "+Jobs[(int)record.favourite]+(record.Pin==2 ? " 금배지" : " 배지");
                Caption(row,StaffName(i)+"   ·   "+(hired ? Jobs[(int)Store.Role(i)]+badge : "채용 전"),Theme.body,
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
            Line("자동 보충을 꺼도 일해요. 쉴 때는 급여가 나가지 않아요.",-Top+.62f*TextRow,Theme.body);
        }

        void DutiesPage()
        {
            var current=Store.Role(worker);
            bool compare=Store.Continuous && !Store.PreviewTomorrow &&
                (current==Duty.Register || Store.Cashier<0) && !Store.AtWorkWithTray(worker);
            if (compare) Panel(GridW,2*Row+TextRow+Gap);
            else Panel(GridW,2*Row+3*TextRow,false);
            Title(StaffName(worker)+"의 업무");
            TopLink("Skill pins","일솜씨",()=>SeePins(worker));
            Line(JobTips[(int)current],FirstY-TextRow*.5f,Theme.body);
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            for (int i=0;i<5;i++)
            {
                var job=(Duty)(i+1);
                bool swap=job!=Duty.Rest && Store.Employee(job)>=0 && job!=current;
                string label=Jobs[(int)job]+(current==job ? " 중" : swap ? " 교대" : "");
                var hit=Key(Leaf,"Duty "+job,()=>
                {
                    if (job==Store.Role(worker))
                    {
                        Toast(StaffName(worker)+" · "+Jobs[(int)job]+" 중이에요");
                        return;
                    }
                    if (!Store.Assign(worker,job)) return;
                    Post();
                    ShowPage(Page.Duties);
                },(i%3-1)*StepX,i<3 ? y : y-Row,CardW,ActionHeight,label,PaperRole.Tab);
                WithSymbol(hit,JobPicture(job));
                if (job==current) Selected(hit,true,true);
                else if (Store.AtWorkWithTray(Store.Employee(job))) Disabled(hit,"빵을 옮기는 중이에요");
            }
            WithSymbol(Key(Leaf,"Roster",()=>ShowPage(Page.Team),StepX,y-Row,CardW,ActionHeight,"알바 관리"),StaffPortrait(worker));
            if (compare) Footer("Compare till","자동 할인 비교",()=>ShowPage(Page.Till),0,false);
            else Line("다른 알바가 맡은 업무를 고르면 서로 교대해요.",-Top+TextRow*.65f,Theme.body);
        }

        // A closed outlet previews the route to opening it. Only active
        // contracts get a stock target or can compete for the same tray.
        void OutletProject()
        {
            if (Store.NextOutletStep is FitOut item)
            {
                selection=item;
                ShowPage(Page.Contract);
            }
        }

        string DispatchBlock(Bread id,GoalEstimate plan)
        {
            if (plan.Missing==0) return null;
            if (plan.FreeSpace==0) return "진열대가 가득 찼어요. 먼저 빵을 팔아 자리를 비워요.";
            if (plan.MissingGold>0 && plan.Batch>0)
                return $"지금은 {plan.Batch}개만 가능 · {plan.Batch+1}개엔 {plan.MissingGold}골드 더 필요해요.";
            if (plan.MissingGold>0) return $"{Name(id)} 한 개를 구우려면 {plan.MissingGold}골드 더 필요해요.";
            if (plan.SpaceAtTargets<0) return $"전체 목표까지 진열 {-plan.SpaceAtTargets}칸 부족 · 팔리면 보충해요.";
            return null;
        }

        string OutletTip(Bread low)
        {
            if (Store.Branches==0)
                return Store.NextOutletStep==FitOut.Floor ? "매장 증축 · 쿠키 채용 · 역 앞점 열기 순으로 준비해요." :
                    Store.NextOutletStep==FitOut.Staff ? "쿠키가 오면 역 앞점을 열 수 있어요." :
                    "문을 열면 본점에 진열한 빵을 나눠 팔 수 있어요.";
            if (Store.PreviewTomorrow)
                return "내일 첫 손님이 고른 빵은 한 개 남겨 두고 보내요.";
            bool any=false, auto=false, ready=false, wallet=false;
            Bread waiting=Bread.None;
            for (int i=0;i<Store.Branches;i++)
            {
                var offer=Store.Contract(i);
                if (Store.Dispatches(i)>=offer.Pieces) continue;
                any=true;
                var id=offer.Bread;
                ready|=Store.CanShip(i);
                wallet|=Store.Spare(id)>0 && !Store.CanTakePayment(offer.Price);
                if (!Store.AutoShip(i)) continue;
                auto=true;
                if (Store.Reserved(id)==0 && (waiting==Bread.None || i==mapStop)) waiting=id;
            }
            if (!any) return "오늘 납품을 마쳤어요. 조건을 누르면 내일 보낼 빵을 골라요.";
            if (!ready && wallet) return "지갑이 가득 찼어요. 먼저 골드를 써야 납품할 수 있어요.";
            var rail=Store.Contract(0);
            var park=Store.Contract(1);
            if (Store.Branches==2 && rail.Bread==park.Bread && Store.CanShip(0) && Store.CanShip(1))
            {
                int free=Store.Spare(rail.Bread);
                int gap=park.Price-rail.Price;
                if (gap!=0 && free<rail.Pieces+park.Pieces-Store.Dispatches(0)-Store.Dispatches(1))
                    return $"{Name(rail.Bread)} 여유 {free}개 · {SiteName(gap>0 ? 1 : 0)}은 개당 {Mathf.Abs(gap)}골드 더 줘요.";
            }
            if (!Store.Automatic)
            {
                if (!ready) return "보낼 빵이 없어요. 직접 굽거나 가게에서 자동 보충을 켜세요.";
                return "자동 보충이 꺼져 있어요. 지금은 직접 보내 주세요.";
            }
            if (!auto && !ready) return "보낼 빵이 없어요. 먼저 굽거나 오른쪽에서 자동 납품을 켜세요.";
            if (low!=Bread.None)
            {
                int goal=Store.DispatchGoal(low);
                string obstacle=DispatchBlock(low,Store.EstimateGoal(low,goal));
                if (obstacle!=null) return obstacle;
                if (goal==1) return $"{Name(low)} 목표가 0개예요. 아래에서 1개로 바꿔 보세요.";
                return goal==2 ? $"{Name(low)} · 본점 손님 몫까지 2개를 추천해요." :
                    $"{Name(low)}만 파는 날은 한 판 {goal}개를 추천해요.";
            }

            if (!ready && waiting!=Bread.None)
            {
                string obstacle=DispatchBlock(waiting,Store.EstimateGoal(waiting,Store.Goal(waiting)));
                if (obstacle!=null) return obstacle;
            }
            return auto ? "본점에서 빵이 팔릴 때마다 여유분을 한 개씩 보내요." :
                "직접 한 개씩 보내거나 오른쪽에서 자동 납품을 켜세요.";
        }

        int mapStop=-1;

        void DispatchPage(bool entering)
        {
            // On tablets a full tap can be shorter than the text and its
            // switch. Give each its own line and centre the pair as a unit.
            float track=U(Theme.toggleHeight), inset=U(BakeryTheme.Grid);
            float toggleHeight=Mathf.Max(ActionHeight,TextRow+track+2*inset);
            float h=Mathf.Max(toggleHeight,Mathf.Max(U(96),ActionHeight+Theme.padding));
            float space=PanelLimit-2*Theme.padding-Header-Row-Theme.cardGap;
            // Preserve full-size keys. Trim the inner card padding before the
            // shipping note and the second row can collide on a short screen.
            h=Mathf.Clamp((space-1.5f*TextRow)*.5f,toggleHeight,h);
            Panel(MenuW,2*h+Theme.cardGap+2*TextRow);
            Title(Store.Branches==0 ? "지점 열기" : $"지점 매출 {Count(Store.BranchIncome)}골드");
            TopLink("Street","마을 보기",OpenVillage);
            Bread low=Store.DispatchShortage(mapStop);
            var step=Store.NextOutletStep;
            string next=step is FitOut item ? $"{ProjectName(item)} · {Store.ExpansionPrice(item)}골드" : "";
            for (int i=0;i<2;i++)
            {
                int site=i;
                var offer=Store.Contract(i);
                var id=offer.Bread;
                var row=Note("Branch "+i,0,FirstY-h/2-(h+Theme.cardGap)*i,Inner,h).transform;
                if (i>=Store.Branches)
                {
                    Draw(row,art.RecipePicture(id),-Inner*.424f,0,U(60),U(56));
                    Caption(row,SiteName(i)+"   ·   준비 중",Theme.body,.167f,.5f,.517f,.92f,TextAnchor.MiddleLeft);
                    Caption(row,$"{Name(id)} {offer.Price}골드 × {offer.Pieces}개",Theme.caption,
                        .167f,.08f,.517f,.5f,TextAnchor.MiddleLeft);
                    if (Store.Branches==0)
                        Caption(row,i==0 ? $"첫 출점 {Store.ExpansionPrice(FitOut.Branch)}골드" : "역 앞점을 연 다음",Theme.body,
                            .51f,.08f,.98f,.92f);
                    else Key(row,"Next outlet",OutletProject,Inner*.25f,0,Inner*.45f,ActionHeight,next);
                    continue;
                }
                bool auto=Store.AutoShip(i);
                bool waiting=Store.DispatchWaiting(i);
                var offers=Key(row,"Orders "+site,()=>OpenOrders(site),
                    -Inner*.42f,0,Mathf.Max(U(88),Touch),ActionHeight);
                Draw(Face(offers),art.RecipePicture(id),0,ActionHeight*.155f,U(40),U(36));
                bool changed=Store.Orders(i).current!=Store.Orders(i).next;
                Caption(Face(offers),changed ? "예약" : "조건",Theme.minimum,.03f,.03f,.97f,.42f);
                Surface(offers).Hint=changed ? "내일 납품할 빵 바꾸기" : "메뉴와 납품 조건 고르기";
                if (changed) Surface(offers).Paint(Pigment.Mint500,true);
                Caption(row,$"{SiteName(i)}   ·   {Store.Dispatches(i)}/{offer.Pieces}",
                    Theme.body,.167f,.5f,.517f,.92f,TextAnchor.MiddleLeft);
                Caption(row,$"{Name(id)} {Store.Stock(id)}개   ·   {offer.Price}골드",Theme.caption,
                    .167f,.08f,.517f,.5f,TextAnchor.MiddleLeft);
                if (mapStop==i)
                {
                    // Highlight the location without making the row itself
                    // an action or implying any bread has shipped.
                    Surface(row).Paint(Pigment.Cream200);
                }
                string label=Store.CanShip(i) ? "1개 납품" : Store.Dispatches(i)>=offer.Pieces ?
                    "오늘 완료" : Store.Stock(id)==0 ? "재고 없음" :
                    Store.Spare(id)>0 ? "지갑 가득" : Store.PreviewTomorrow ? "내일 몫" : "손님 몫";
                float w=(Inner*.45f-Gap)/2;
                var send=Key(row,"Ship "+i,()=>
                {
                    if (!Store.Ship(site)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Dispatch);
                    Toast($"{SiteName(site)} · {Name(id)} 한 개 +{offer.Price}골드");
                },Inner*.25f-(w+Gap)/2,0,w,ActionHeight,label);
                if (!Store.CanShip(i)) Disabled(send,label);
                else if (entering) send.ProtectConfirmation(2*FingerRadius,()=>Notify("보낼 지점을 확인해요"));
                var deliver=Key(row,"Auto ship "+i,()=>
                {
                    if (!Store.SetAutoShip(site,!auto)) return;
                    Post();
                    ShowPage(Page.Dispatch);
                },Inner*.25f+(w+Gap)/2,0,w,toggleHeight,null,PaperRole.Chip);
                deliver.ProtectConfirmation(2*FingerRadius,()=>Notify("자동 납품을 확인해요"));
                var face=Face(deliver);
                Surface(deliver).Style(noShadow:true,pressOnly:true);
                string status=waiting ? "자동 대기" : auto ? "자동 켜짐" : "자동 꺼짐";
                Label(face,"",Theme.caption,0,(track+inset)*.5f,w-2*inset,TextRow).name="State";
                ToggleArt(face,0,-(TextRow+inset)*.5f);
                UpdateSwitch(deliver,auto,status);
            }
            float textTop=FirstY-2*h-Theme.cardGap;
            float textBottom=FooterY+ActionHeight/2;
            Line(OutletTip(low),(textBottom+textTop-inset)*.5f,Theme.body);
            if (Store.Branches==0)
            {
                Footer("Next outlet",next,OutletProject);
                return;
            }
            var rail=Store.Contract(0).Bread;
            var park=Store.Contract(1).Bread;
            bool two=Store.Branches==2 && rail!=park;
            // Lead with the goal mentioned in the hint. If there is no
            // shortage, keep the location chosen on the map in focus.
            bool first=!two || (low==Bread.None ? mapStop==0 : low==rail);
            Footer("Loaf goal",Name(rail)+" 목표 "+Store.Goal(rail)+"개",()=>DispatchTarget(rail),two ? -1 : 0,first);
            if (two) Footer("Cheese goal",Name(park)+" 목표 "+Store.Goal(park)+"개",()=>DispatchTarget(park),1,!first);
        }

        void DispatchTarget(Bread id)
        {
            chosenBread=id;
            ShowPage(Page.Target);
        }

        void AddVillageButton() =>
            village=ShopTool("Village",OpenVillage,"마을","마을 지도와 산책",art.Tool("shop"),out _);

        void OpenVillage()
        {
            streetFrom=page;
            ShowPage(Page.Street);
        }

        // Tapping a painted doorway can put a payment or a switch beneath
        // that same finger just as tapping a paper address can.
        internal void VisitDoor(int id,Vector2 pixel)
        {
            using (contact.OpenFrom(pixel)) Visit(id);
        }

        public void Visit(int id)
        {
            if (page!=Page.Street || (uint)id>=addresses.Length) return;
            if (id==0) ShowPage(Page.Floor);
            else if (id<=Store.Branches)
            {
                mapStop=id-1;
                ShowPage(Page.Dispatch);
            }
            else if (id==Store.Branches+1)
            {
                // Open the same estimate as the delivery book. Leave the
                // project unpinned and every purchase behind confirmation.
                OutletProject();
            }
            else ShowPage(Page.Growth);
        }

        void StreetPage()
        {
            SetShade(false);
            float s=IconSize;
            var close=Close(Leaf,"Close page",BackPage);
            Place(close.transform,1,1,-s/2,-s/2,s,s);
            float modeWidth=Mathf.Max(U(164),s);
            var mode=Key(Leaf,"Walk",()=>ShowPage(Strolling ? Page.Street : Page.Stroll),
                0,0,modeWidth,s,Strolling ? "마을 지도" : "둘러보기",PaperRole.Secondary,true);
            Place(mode.transform,1,1,-s-Gap-modeWidth/2,-s/2,modeWidth,s);
            villageGuide=(RectTransform)mode.transform;
            if (Strolling) return;
            // On short phones the home marker moves left of the door. Reserve
            // its full width, a finger over the door, and both gaps before
            // giving the passive balance label its preferred measure.
            float room=Safe.sizeDelta.x*.5f-Mathf.Max(U(108),Touch)-Touch*.5f-2*Gap;
            float w=Store.Branches==0 ? U(208) : Mathf.Min(room,U(272));
            // A transferred v5 day may include four digits. Keep the income
            // label and coin when the small sign cannot fit both on one line.
            bool twoLines=Store.BranchIncome>=100 && w<U(272);
            float height=U(twoLines ? BakeryTheme.SectionArt : BakeryTheme.HeadingArt);
            var sign=Sheet(Leaf,"Village balance",PaperRole.Chip,w,height,true);
            Place(sign.transform,0,1,w/2,-height/2,w,height);
            if (Store.Branches==0)
            {
                Draw(sign.transform,art.Tool("shop"),-U(68),0,U(40),U(40));
                Caption(sign.transform,"치즈 마을",Theme.body,.29f,.08f,.95f,.92f);
            }
            else
            {
                Symbol(sign.transform,art.Tool("coin"),-w*.38f,0,U(36),Pigment.Cheese400);
                string amount=Count(Store.BranchIncome)+"골드";
                if (twoLines)
                {
                    Caption(sign.transform,"지점 매출",Theme.caption,.20f,.49f,.94f,.94f);
                    Caption(sign.transform,amount,Theme.smallButton,.20f,.06f,.94f,.51f);
                }
                else Caption(sign.transform,"지점 매출 "+amount,Theme.smallButton,.20f,.05f,.96f,.95f);
            }
            addresses[0]=Key(Leaf,"Head office",()=>Visit(0),0,0,U(108),Touch,"본점",PaperRole.Secondary,true);
            for (int i=0;i<2;i++) addresses[i+1]=VillageAddress(i);
        }

        PaperButton VillageAddress(int site)
        {
            float w=U(240);
            var key=Key(Leaf,"Visit "+site,()=>Visit(site+1),0,0,w,Touch,null,PaperRole.Secondary,true);
            var face=Face(key);
            string detail,hint;
            Sprite picture;
            if (site<Store.Branches)
            {
                var order=Store.Contract(site);
                picture=art.RecipePicture(order.Bread);
                int sent=Store.Dispatches(site);
                string state=sent==order.Pieces ? "완료" : !Store.AutoShip(site) ? "납품" :
                    Store.DispatchWaiting(site) ? "대기" : "자동";
                detail=$"{state} {sent}/{order.Pieces}";
                hint=$"{SiteName(site)} · {Name(order.Bread)} {sent}/{order.Pieces}개 납품";
            }
            else if (site==Store.Branches && Store.NextOutletStep is FitOut step)
            {
                picture=ProjectArt(step);
                int price=Store.ExpansionPrice(step);
                string action=step==FitOut.Floor ? "증축" : step==FitOut.Staff ? "채용" : "출점";
                detail=Store.Expanded ? "내일 "+action : step==FitOut.Floor ? "증축 필요" :
                    step==FitOut.Staff ? "알바 채용" : Store.Cash<price ? $"{price-Store.Cash}골드 부족" : $"{price}골드";
                hint=ProjectName(step)+" 견적 보기";
            }
            else
            {
                picture=Theme.padlock;
                detail="역 앞점 먼저";
                hint="역 앞점을 먼저 열어요";
            }
            Surface(key).Hint=hint;
            Draw(face,picture,-U(76),0,U(BakeryTheme.HeadingArt),U(BakeryTheme.HeadingArt));
            Caption(face,SiteName(site),Theme.body,.36f,.48f,.96f,.94f,TextAnchor.MiddleLeft);
            Caption(face,detail,Theme.caption,.36f,.08f,.96f,.48f,TextAnchor.MiddleLeft).color=Theme[Pigment.Cocoa600];
            return key;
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
                // Leave a strip of grass between the walking lane and the
                // labels. House taps and portraits stay above the hit area.
                if (i>0) at.y-=U(BakeryTheme.SmallCheck);
                float edge=.5f*(Safe.sizeDelta.x-target.sizeDelta.x)-BakeryTheme.Grid;
                at.x=Mathf.Clamp(at.x,-edge,edge);
                float top=.5f*(Safe.sizeDelta.y-target.sizeDelta.y)-BakeryTheme.Grid;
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
            Line($"남은 재료 {Gold(t.supplies)}골드어치부터 사용해요.",FirstY-2.75f*TextRow,Theme.body);
            Line(t.pending>0 && !Store.CanClaimTransfer ? "골드를 먼저 써 주세요." :
                t.notice ? "자동 보충은 가게에서 켤 수 있어요." :
                $"이전 투자 {Gold(t.purchases)}골드   ·   급여 {Count(t.wages)}골드",FirstY-3.85f*TextRow,Theme.body);
            bool claim=Store.CanClaimTransfer;
            var collect=Footer("Transfer claim",t.pending==0 ? "수령 완료" : Gold(t.pending)+"골드 받기",()=>
            {
                if (!Store.ClaimTransfer()) return;
                Post(Foley.Coins);
                ShowPage(Page.Transfer);
            },claim ? 1 : -1,claim);
            WithSymbol(collect,art.Tool("coin"));
            if (!claim) Disabled(collect,t.pending==0 ? "이미 받았어요" : "먼저 지갑을 비워 주세요");
            Footer("Transfer done",t.notice ? "영업 계속" : "돌아가기",LeaveTransfer,claim ? -1 : 1,!claim);
        }
    }
}
