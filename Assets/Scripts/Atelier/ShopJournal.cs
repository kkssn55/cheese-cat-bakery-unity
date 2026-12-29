using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Transform Leaf => sheet.transform;
        float PanelW => sheet.rectTransform.rect.width;
        float PanelH => sheet.rectTransform.rect.height;
        float Inner => PanelW-2*Theme.padding;
        float Top => PanelH*.5f-Theme.padding;
        // When a home bar pushes into the last row, the panel border can
        // extend into the 48-unit margin. The controls keep the full inset.
        float PanelLimit => Safe.sizeDelta.y+Mathf.Min(2*Theme.padding,
            Mathf.Max(0,(Mathf.Min(height,pixelsPerPoint*CompactHeight)-given.height)/scale));
        float FooterY => -Top+ActionHeight*.5f;
        float HeadingY => Top-Touch*.5f;
        float FirstY => Top-Touch-Theme.gap;
        float TextRow => U(36);
        float Header => Touch+Theme.gap;
        float CardW => Mathf.Max(Theme.cardWidth,200*Mathf.Max(Unit,TypeUnit));
        float StepX => CardW+Theme.cardGap;
        float GridW => 3*StepX-Theme.cardGap+2*Theme.padding;
        float Row => ActionHeight+Gap;
        float MenuW => Mathf.Max(GridW,U(760));
        float DialogW => Theme.popupWidth;

        void Panel(float w,float content,bool footer=true)
        {
            var h=2*Theme.padding+Header+content+(footer ? Row : 0);
            sheet.rectTransform.sizeDelta=new Vector2(Mathf.Min(w,Safe.sizeDelta.x),Mathf.Min(h,PanelLimit));
        }

        float LinkWidth => Mathf.Max(Touch,U(148));

        void Title(string words,bool link=false)
        {
            bool exit=page!=Page.Summary && page!=Page.ReadOnly;
            float side=exit ? Touch+Gap : 0;
            float left=link ? LinkWidth+Gap : side;
            // If both margins fit, centre the title on the paper.
            if (Inner-2*left>=U(Theme.title*words.Length*.91f)) side=left;
            else if (!link && Compact && PanelW<=DialogW && Inner-2*side<U(Theme.body*words.Length))
                left=0;
            titleLine=Label(Leaf,words,Theme.title,(left-side)/2,HeadingY,Inner-left-side,
                Mathf.Min(Touch,U(52)),TextAnchor.MiddleCenter,true);
        }

        Text Line(string words,float y,int size=24) =>
            Label(Leaf,words,size,0,y,Inner,TextRow);

        Button Footer(string id,string words,UnityAction action,int side=0,bool primary=true)
        {
            float w=side==0 ? Mathf.Min(Inner,U(320)) : (Inner-Gap)*.5f;
            return Key(Leaf,id,action,side*(w+Gap)*.5f,FooterY,w,ActionHeight,words,
                primary ? PaperRole.Primary : PaperRole.Secondary);
        }

        Button Payment(string id,string words,UnityAction action,int side=0,bool primary=true)
        {
            var key=(PaperButton)Footer(id,words,action,side,primary);
            key.ProtectPayment(2*FingerRadius,()=>Notify("한 번 더 눌러 확인해요"));
            return key;
        }

        Button TopLink(string id,string words,UnityAction action)
        {
            float w=LinkWidth;
            return Key(Leaf,id,action,-Inner*.5f+w*.5f,HeadingY,w,Touch,words,PaperRole.Tab);
        }

        Image Note(string id,float x,float y,float w,float h)
        {
            var card=Sheet(Leaf,id,PaperRole.Card,w,h);
            Position(card.transform,x,y,w,h);
            return card;
        }

        void ComparisonLabel(Transform parent,Sprite item,string heading,float width)
        {
            float inset=U(52);
            Draw(parent,item,-width*.5f+inset*.75f,U(38),U(39),U(39),"Choice");
            Label(parent,heading,Theme.body,inset*.35f,U(40),width-1.85f*inset,
                TextRow,TextAnchor.MiddleCenter,true);
        }

        // The same labelled bread row sits above the price, stock and batch
        // controls. Keep the picture out of the slider's hit area and retain
        // the original words even while the value changes during a drag.
        Action<string> BreadRow(Bread bread,int size=24)
        {
            float row=FirstY-.5f*TextRow;
            float side=U(32), slot=side+U(12);
            var sprite=Concealed(ShopMenu.Get(bread)) ? art.Tool("star") : art.MenuPicture(bread);
            var item=Draw(Leaf,sprite,0,row,side,side,"Recipe picture");
            var text=Label(Leaf,"",size,0,row,Inner-slot,TextRow,TextAnchor.MiddleCenter,true);
            return words=>
            {
                text.text=words;
                float w=Mathf.Min(Inner-slot,text.preferredWidth+U(page==Page.Portions && LongTotal(Store.Cash) ? 26 : 16));
                Position(item.transform,-(w+slot-side)*.5f,row,side,side);
                Position(text.transform,slot*.5f,row,w,TextRow);
            };
        }

        // Price and coin always travel together on the paper, including
        // a disabled purchase, a quantity quote or a two-digit selling price.
        void CoinLabel(Transform parent,string words,float x,float y,float width,float diameter,
            int typeSize,float height)
        {
            float slot=diameter+U(7);
            // Extra room for the fixed-width digits in grouped totals.
            var tag=Label(parent,words,typeSize,0,0,width-slot,height);
            float w=Mathf.Min(width-slot,tag.preferredWidth+U(words.Length>=7 ? 16 : 9));
            Symbol(parent,art.Tool("coin"),x-(w+slot-diameter)*.5f,y,diameter,Pigment.Cheese400);
            Position(tag.transform,x+slot*.5f,y,w,height);
        }

        // A preview stays available even when payment is disabled. Keep the
        // same yellow coin and print how much is missing next to the full cost.
        void QuoteCost(Transform parent,int cost,float x,float y,float width)
        {
            int missing=cost-Store.Cash;
            string words=missing>0 ? $"{Count(cost)} · {Count(missing)} 부족" : Count(cost);
            CoinLabel(parent,words,x,y,width,U(24),Theme.caption,TextRow);
        }

        void Ribbon(string text,float y,float reserveRight=0,bool information=false)
        {
            float w=Inner-reserveRight;
            var bar=Sheet(Leaf,"Next",PaperRole.Chip,w,TextRow+10);
            Surface(bar).Style(noShadow:true);
            if (information) Surface(bar).Paint(Pigment.Sky400);
            Position(bar.transform,-reserveRight*.5f,y,w,TextRow+10);
            Caption(bar.transform,text,Theme.caption,.04f,.03f,.96f,.97f);
        }

        Page prior, scheduleFrom, ticketFrom;
        void RemoveSheet()
        {
            HideNotice();
            ReleasePhoto();
            titleLine=hintLine=panelGold=null;
            roster=null;
            if (sheet)
            {
                sheet.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(sheet.gameObject);
                else UnityEngine.Object.DestroyImmediate(sheet.gameObject);
                sheet=null;
            }
            shade.gameObject.SetActive(false);
        }

        public void BackPage()
        {
            if (exposing) return;
            if (!Blocked && Arranging) ToggleLayout();
            else if (!Blocked) ShowPage(Page.Options);
            else if (page==Page.Return) LeaveReturn(Page.Floor);
            else if (page==Page.Transfer) LeaveTransfer();
            else if (page==Page.Tags || page==Page.Target || page==Page.Sign) ShowPage(Page.Price);
            else if (page==Page.Review) ShowPage(Page.Policy);
            else if (page==Page.CompareGoal) ShowPage(Page.Compare);
            else if (page==Page.ShelfGoal) ShowPage(shelfFrom);
            else if (page==Page.TicketGoal) ShowPage(Store.Customer==BuyerStep.Waiting ? ticketFrom : Page.Floor);
            else if (page==Page.Deal) ShowPage(Store.Deal>0 ? Page.Customer : Page.Floor);
            else if (page==Page.Compare) ShowPage(Page.Reaction);
            else if (page==Page.Interiors) ShowPage(styleOrigin);
            else if (page==Page.Fitting) ShowPage(Page.Interiors);
            else if (page==Page.Supply) ShowPage(Page.Menu);
            else if (page==Page.Introduce) ShowPage(choiceOrigin);
            else if (page==Page.Plan || page==Page.Investments || page==Page.Reaction || page==Page.Menu || page==Page.Post || page==Page.Window) ShowPage(Page.Advice);
            else if (page==Page.Camera || page==Page.Picture) ShowPage(Page.Friends);
            else if (page==Page.Daily) ShowPage(Page.Mission);
            else if (page==Page.Friends || page==Page.Fair) ShowPage(Page.Daily);
            else if (page==Page.Offers) ShowPage(Page.Dispatch);
            else if (page==Page.Schedule) ShowPage(scheduleFrom);
            else if (page==Page.Pins) ShowPage(pinFrom);
            else if (page==Page.Till) ShowPage(Page.Duties);
            else if (page==Page.Duties) ShowPage(Page.Team);
            else if (page==Page.Stroll) ShowPage(Page.Street);
            else if (page==Page.Street) ShowPage(streetFrom);
            else if (page==Page.Contract || page==Page.Team || page==Page.Dispatch) ShowPage(Page.Growth);
            else if (page==Page.PickBread) ShowPage(choiceOrigin);
            else if (page==Page.Price) ShowPage(prior);
            else if (page==Page.Upgrade) ShowPage(Page.Equipment);
            else if (page==Page.Tips) ShowPage(Page.Options);
            else if (page==Page.Breakdown) ShowPage(Store.Continuous ? Page.Policy : Page.Summary);
            else if (page!=Page.Summary && page!=Page.ReadOnly) ShowPage(Page.Floor);
        }

        void ShowPage(Page nextPage)
        {
            if (nextPage==Page.Schedule && page!=Page.Schedule && page!=Page.Pins)
                scheduleFrom=page==Page.Advice ? Page.Advice : Page.Team;
            RemoveSheet();
            page=nextPage;
            if (page!=Page.Options) previewMusic=false;
            service.gameObject.SetActive(!Blocked);
            savedStep=-1;
            if (!Blocked) return;
            if (page==Page.Camera || page==Page.Picture)
            {
                PhotoPage();
                return;
            }
            if (StreetOpen)
            {
                sheet=Picture(Safe,"Village",art.receiptPaper);
                sheet.enabled=false;
                Position(sheet.transform,0,0,Safe.sizeDelta.x,Safe.sizeDelta.y);
                StreetPage();
                return;
            }
            shade.gameObject.SetActive(true);
            sheet=Sheet(Safe,"Bakery "+page,page==Page.Customer ? PaperRole.Dialogue : PaperRole.Panel,1,1);
            sheet.raycastTarget=true;
            if (page!=Page.Summary && page!=Page.ReadOnly && page!=Page.Customer)
                Close(Leaf,"Close page",BackPage);
            switch (page)
            {
                case Page.Advice: TradePage(); break;
                case Page.Offers: OffersPage(); break;
                case Page.Menu: MenuPage(); break;
                case Page.Supply: SupplyPage(); break;
                case Page.Introduce: IntroductionPage(); break;
                case Page.Post: PostPage(); break;
                case Page.Window: WindowPage(); break;
                case Page.Interiors: InteriorsPage(); break;
                case Page.Fitting: FittingPage(); break;
                case Page.Plan: ProjectPage(); break;
                case Page.Investments: InvestmentsPage(); break;
                case Page.Reaction: ReactionPage(); break;
                case Page.Compare: CompareReaction(); break;
                case Page.Deal: DealPage(); break;
                case Page.CompareGoal:
                case Page.ShelfGoal:
                case Page.TicketGoal:
                case Page.Target: TargetPage(); break;
                case Page.Tags: TagsPage(); break;
                case Page.Review: ReviewPage(); break;
                case Page.Schedule: SchedulePage(); break;
                case Page.Return: ReturnPage(); break;
                case Page.Growth: GrowthPage(); break;
                case Page.Contract: ContractPage(); break;
                case Page.Team: TeamPage(); break;
                case Page.Pins: PinsPage(); break;
                case Page.Duties: DutiesPage(); break;
                case Page.Till: TillPage(); break;
                case Page.Dispatch: DispatchPage(); break;
                case Page.Transfer: TransferPage(); break;
                case Page.Mission: MissionPage(); break;
                case Page.Daily: DailyPage(); break;
                case Page.Fair: FairPage(); break;
                case Page.Friends: FriendsPage(); break;
                case Page.Policy: PolicyPage(); break;
                case Page.Book: case Page.Prepare: Recipes(); break;
                case Page.PickBread: BreadChoices(); break;
                case Page.Price: RecipeDetails(); break;
                case Page.Sign: SignPage(); break;
                case Page.Portions: BatchSize(); break;
                case Page.Ledger: LedgerPage(); break;
                case Page.Equipment: EquipmentPage(); break;
                case Page.Upgrade: PurchasePage(); break;
                case Page.Customer: Buyer(); break;
                case Page.Summary: Receipt(); break;
                case Page.Breakdown: Breakdown(); break;
                case Page.Options: Options(); break;
                case Page.Tips: Tips(); break;
                case Page.ReadOnly:
                    Panel(DialogW,3*TextRow);
                    Title("저장한 장부를 열 수 없어요");
                    Draw(Leaf,art.Tool("pose_surprise"),-Inner*.5f+U(47),FirstY-1.5f*TextRow,U(82),U(82),"Cheese");
                    Label(Leaf,"기존 장부는 그대로 보관했어요.",Theme.body,U(50),FirstY-TextRow,Inner-U(108),TextRow);
                    Label(Leaf,"지금부터의 영업은 저장되지 않아요.",Theme.caption,U(50),FirstY-2*TextRow,Inner-U(108),TextRow);
                    Footer("Play temporarily","저장 없이 둘러보기",()=>ShowPage(Page.Floor));
                    break;
            }
            if (titleLine && page!=Page.Fitting) BakerySign(titleLine,Theme.padding+Touch*.5f);
        }

        // The lettering and its awning share a centre, including layouts
        // with a wide navigation tab or a narrow confirmation panel.
        void BakerySign(Text title,float topInset,bool inside=false)
        {
            RectTransform box=title.rectTransform;
            var panel=(RectTransform)box.parent;
            float room=(inside ? -Theme.panelEdge : (Safe.rect.height-panel.rect.height)*.5f)+topInset-U(25);
            float h=Mathf.Min(U(66),room,(box.rect.width+U(8))*stock.Awning.rect.height/stock.Awning.rect.width);
            if (h<U(15)) return;
            float w=h*stock.Awning.rect.width/stock.Awning.rect.height;
            var sign=Draw(panel,stock.Awning,box.anchoredPosition.x,
                box.anchoredPosition.y+U(24)+h*.5f,w,h,"Shop awning");
            sign.material=stock.Print(3,Pigment.Cheese400,Illustration.Awning);
        }

        void OpenBook() => ShowPage(Page.Book);
        public void Today() => Select(Store.Featured.Id);
        void Select(Bread id)
        {
            prior=page;
            chosenBread=id;
            ShowPage(Page.Price);
        }

        void PolicyPage()
        {
            float middle=3*TextRow;
            if (Store.HasSettlement) middle=Mathf.Max(middle,Touch);
            Panel(GridW,2*Row+middle,false);
            Title("치즈의 자동 보충",true);
            TopLink("Trade","영업 현황",()=>ShowPage(Page.Advice));
            float y=FirstY-ActionHeight*.5f;
            var toggle=Key(Leaf,"Automation",()=>
            {
                run.Automate(!Store.Automatic);
                noticeLeft=0;
                Post();
                ShowPage(Page.Policy);
            },-StepX,y,CardW,ActionHeight,Store.Automatic ? "자동 끄기" : "자동 켜기",PaperRole.Primary);
            WithSymbol(toggle,art.Tool("oven"));
            WithSymbol(Key(Leaf,"Targets",OpenBook,0,y,CardW,ActionHeight,"메뉴와 재고"),art.Tool("basket"));
            WithSymbol(Key(Leaf,"Growth",()=>ShowPage(Page.Growth),StepX,y,CardW,ActionHeight,"매장 확장"),art.Tool("shop"));
            if (Store.HasSettlement) LastShift();
            else
            {
                var note=Note("Baker",0,FirstY-Row-1.43f*TextRow,Inner,2.76f*TextRow).transform;
                Draw(note,art.Tool(Store.Automatic ? "pose_serve" : "pose_idle"),-Inner*.5f+U(64),0,U(78),U(78),"Cheese");
                Label(note,Store.Automatic ? "모자란 빵은 치즈가 채워요." : "오늘은 직접 구워요.",
                    Theme.body,U(49),.49f*TextRow,Inner-U(146),TextRow);
                Label(note,Store.Automatic ? "보충 목표가 0개인 빵은 쉬어요." : "자동을 켜면 정해 둔 수량까지 채워요.",
                    Theme.caption,U(49),-.49f*TextRow,Inner-U(146),TextRow);
            }
            WithSymbol(Key(Leaf,"Ledger today",()=>ShowPage(Page.Ledger),-StepX,FooterY,CardW,ActionHeight,"오늘 장부"),art.Tool("book"));
            WithSymbol(Key(Leaf,"Small goals",()=>ShowPage(Page.Mission),0,FooterY,CardW,ActionHeight,"짧은 목표"),Theme.gift);
            WithSymbol(Key(Leaf,"Profit today",()=>{ reportFrom=0; ShowPage(Page.Breakdown); },
                StepX,FooterY,CardW,ActionHeight,"빵별 손익"),art.Tool("coin"));
        }

        string MarginChange(Bread id,bool recommend)
        {
            var before=Store.EstimateBoard(Store.MenuSelection);
            var after=Store.EstimateSign(id,recommend);
            if (Store.Automatic && (before.Uncovered>0 || after.Uncovered>0))
                return $"보충 기준 {Signed(before.CoveredMargin)}→{Signed(after.CoveredMargin)}";
            return $"전체 마진 {Signed(before.Margin)}→{Signed(after.Margin)}";
        }

        void RecipeDetails()
        {
            var r=ShopMenu.Get(chosenBread);
            if (Concealed(r))
            {
                Panel(DialogW,U(168));
                Title("숨은 레시피");
                Symbol(Leaf,art.Tool("star"),0,FirstY-U(40),U(64));
                Line(r.Hint,FirstY-U(101));
                Line("이대로 담아 반죽대에서 섞어 보세요.",FirstY-U(140),Theme.caption);
                var follow=Footer("Try recipe",Store.CanMix ? "직접 담기" : "작업 중",()=>
                {
                    if (!Store.FollowHint(r.Id)) return;
                    noticeLeft=0;
                    Post();
                    ShowPage(Page.Floor);
                });
                if (!Store.CanMix) Disabled(follow,"진열을 마치고 다시 담아요");
                return;
            }
            bool known=Store.Available(r.Id);
            Panel(GridW,known ? U(197)+Row : U(211));
            float squeeze=known ? Mathf.Max(0,U(190)-(FirstY-FooterY-Row-Mathf.Max(Touch,Theme.tabHeight)*.5f)) : 0;
            Title(r.Name,Store.Continuous && known);
            Draw(Leaf,art.MenuPicture(r.Id),-Inner*.35f,FirstY-U(58)+squeeze*.5f,U(96),U(85));
            float x=-Inner*.15f;
            for (int i=0;i<3;i++)
            {
                int n=ShopRun.Measure(r.Ingredients,(Ingredient)i);
                if (n==0) continue;
                Draw(Leaf,supplies[i].sprite,x,FirstY-U(32),U(51),U(49));
                Label(Leaf,n+"개",Theme.smallButton,x+U(53),FirstY-U(32),U(54),TextRow);
                x+=Inner*.20f;
            }
            string when=Store.PreviewTomorrow ? "내일 " : "";
            int cost=Store.ForecastCost(r);
            string stats=known ?
                $"{when}원가 {cost}   ·   이익 {Signed(Store.Price(r.Id)-cost)}   ·   굽기 {Store.Seconds(r)}초" :
                $"한 개 원가 {Store.Cost(r)}골드   ·   굽기 {Store.Seconds(r)}초";
            Label(Leaf,stats,Theme.caption,Inner*.117f,FirstY-U(91)+squeeze*.65f,Inner*.684f,TextRow);
            if (!known)
            {
                Line($"판매가 {r.Price}골드    ·    보유 {Gold(Store.Cash)}골드",FirstY-U(142));
                bool funds=Store.Cash>=r.UnlockCost;
                string why=!Store.CanManage ? "영업 준비 중에 배워요" : Store.Step!=BakeStep.Empty ?
                    "진열 후 배울 수 있어요" : !funds ? Count(r.UnlockCost-Store.Cash)+"골드 더 필요해요" : "";
                if (why!="") hintLine=Line(why,FirstY-U(182),Theme.caption);
                var study=Payment("Learn",Count(r.UnlockCost)+"골드로 배우기",()=>
                {
                    if (!Store.Learn(r.Id)) return;
                    Post(Foley.Upgrade);
                    ShowPage(Page.Price);
                    PurchaseNotice("새 메뉴 · "+r.Name,r.UnlockCost);
                });
                if (why!="") Disabled(study,why);
                return;
            }
            Ribbon(Forecast(r.Id),FirstY-U(133)+squeeze);
            float y=FooterY+Row;
            bool featured=Store.Featured.Id==r.Id;
            bool special=Store.Continuous && !Store.PreviewTomorrow && Store.SuggestSpecial==r.Id;
            bool active=special && Store.Special==r.Id;
            string priceLine=Store.Continuous ? $"적정가 {r.Price} · 판매가 {Store.Price(r.Id)}" : "판매가";
            bool compareSign=active && Store.CompareSpecial(out _);
            if (compareSign)
                priceLine+=" · 추천 해제 전 두 빵을 비교해요";
            else if (Store.Continuous && Store.Listed(r.Id) && (special || !featured))
            {
                string action=active ? "해제" : special ? "추천" : "교체";
                priceLine+=" · "+action+" 시 "+MarginChange(r.Id,special && !active);
            }
            Line(priceLine,FirstY-U(174)+squeeze,Theme.caption);
            if (Store.Continuous) TopLink("Fine price","가격 비교",()=>ShowPage(Page.Tags));
            for(int i=-1;i<=1;i++)
            {
                int tier=i;
                bool on=Store.PricePercent(r.Id)==100+20*tier;
                var price=Key(Leaf,"Price "+tier,()=>
                {
                    if (!Store.SetPrice(r.Id,tier)) return;
                    Post();
                    ShowPage(Page.Price);
                },StepX*i,y,CardW,Mathf.Max(Touch,Theme.tabHeight),
                    BakeryBusiness.Quote(r.Id,tier)+"골드",PaperRole.Tab);
                WithSymbol(price,art.Tool("coin"));
                if (on) Surface(price).Paint(Pigment.Cheese400,true);
            }
            if (Store.Continuous)
            {
                int goal=Store.Goal(r.Id);
                WithSymbol(Key(Leaf,"Goal",()=>ShowPage(Page.Target),-StepX,FooterY,CardW,ActionHeight,
                    "보충 목표 "+goal+"개"),art.Tool("basket"));
            }
            var sign=Key(Leaf,"Promote",()=>
            {
                if (compareSign) { ShowPage(Page.Sign); return; }
                if (!(special && !active ? Store.Recommend(r.Id) : Store.Promote(r.Id))) return;
                Post(1.47f);
                ShowPage(Page.Price);
            },Store.Continuous ? 0 : -StepX/2,FooterY,CardW,ActionHeight,
                special ? active ? compareSign ? "추천 바꾸기" : "추천 해제" : "추천 팁 +1" : Store.PreviewTomorrow ?
                    featured ? "내일의 빵" : "내일의 빵으로" : featured ? "오늘의 빵" : "오늘의 빵으로");
            if (!Store.Listed(r.Id)) Disabled(sign,"영업 현황에서 메뉴판에 먼저 올려요");
            else if (!Store.CanManage || featured && !special)
                Disabled(sign,featured ? Store.PreviewTomorrow ? "내일 첫 손님이 찾을 빵이에요" : "오늘의 빵이에요" : "영업 준비 중에 골라요");
            WithSymbol(sign,art.Tool("star"));
            if (active) Surface(sign).Paint(Pigment.Mint500,true);
            var pin=Key(Leaf,"Pin recipe",()=>ChooseBread(r.Id),Store.Continuous ? StepX : StepX/2,
                FooterY,CardW,ActionHeight,run.CanReserve ? "다음 판 예약" : run.CanPrepare ? "재료 자동 담기" : "작업 중",PaperRole.Primary);
            WithSymbol(pin,art.Tool("flour"));
            if (!run.CanPrepare) Disabled(pin,"작업이 끝나면 담을 수 있어요");
        }

        void SignPage()
        {
            if (!Store.CompareSpecial(out var offer)) { ShowPage(Page.Price); return; }
            Panel(MenuW,U(280));
            Title("추천을 내리면?");
            int Gain(MenuEstimate estimate) => offer.Automatic ? estimate.CoveredMargin : estimate.Margin;
            Line($"지금 · {Name(offer.Active)} 추천 · 예상 이익 {Signed(Gain(offer.Keep))}골드",
                FirstY-U(18),Theme.caption);
            float w=(Inner-Theme.cardGap)/2;
            void Option(int side,Bread bread,MenuEstimate forecast)
            {
                string name=Name(bread);
                var card=Note(name,side*(w+Theme.cardGap)/2,FirstY-U(111),w,U(138)).transform;
                ComparisonLabel(card,art.MenuPicture(bread),name,w);
                Label(card,$"예상 이익 {Signed(Gain(forecast))}골드",Theme.body,0,0,w-U(20),TextRow);
                Label(card,$"수요 {forecast.Buyers}명 · 판매 가능 {forecast.Covered}명",
                    Theme.caption,0,-U(41),w-U(20),TextRow);
            }
            Option(-1,offer.Previous,offer.Original);
            Option(1,offer.Active,offer.Plain);
            Ribbon((offer.Automatic ? "자동 보충 기준" : "모두 구울 때 기준")+" · 이미 받은 주문은 그대로예요.",
                FirstY-U(227));

            void Choose(bool restore)
            {
                if (!Store.EndSpecial(offer,restore))
                {
                    ShowPage(Page.Price);
                    Notify("주문이 달라졌어요. 다시 비교해요.");
                    return;
                }
                chosenBread=Store.Featured.Id;
                Post(1.47f);
                ShowPage(Page.Price);
                Notify(restore ? "오늘의 빵 · "+Name(chosenBread) : "추천만 내렸어요.");
            }
            Payment("Restore sign","이전 빵으로",()=>Choose(true),-1,false);
            Payment("Clear tip","추천만 해제",()=>Choose(false),1,false);
        }

        void BatchSize()
        {
            var r=run.Guide;
            int space=Store.Space;
            float counts=Store.BatchLimit*Touch+(Store.BatchLimit-1)*Gap;
            Panel(Mathf.Max(GridW,counts+2*Theme.padding),U(165)+Row);
            Title("한 번에 구울 수량");
            if (r==null)
                Line(Store.Trial?.Hint ?? "아직 맞는 조합이 없어요. 재료를 바꿔 보세요.",FirstY-.5f*TextRow,Theme.caption);
            else
                BreadRow(r.Id,Theme.caption)($"{BowlName(r)}   ·   진열대 빈자리 {space}칸   ·   보유 {Gold(Store.Cash)}골드");
            float step=(Inner+Gap)/Store.BatchLimit;
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            for(int i=1;i<=Store.BatchLimit;i++)
            {
                int n=i;
                float x=(n-(Store.BatchLimit+1)*.5f)*step;
                var count=Key(Leaf,"Quantity "+n,()=>
                {
                    if (!Store.SetPortions(n)) return;
                    run.HoldBowl();
                    Post();
                    ShowPage(Page.Floor);
                },x,y,step-Gap,ActionHeight,n+"개",PaperRole.Tab);
                bool free=Store.Sample && r?.Id==Bread.Cheese && n==1;
                int cost=free || r==null ? 0 : Store.BatchCost(r,n);
                if (r==null || n>space || cost>Store.Cash)
                    Disabled(count,r==null ? "먼저 레시피를 골라요" : n>space ? "진열대에 자리가 없어요" : "재료비가 부족해요");
                else if (n==Store.Portions) Surface(count).Paint(Pigment.Cheese400,true);
                if (r!=null) Label(Leaf,free ? "무료" : Count(cost)+"골드",Theme.caption,x,
                    y-ActionHeight/2-TextRow*.66f,step-Gap,TextRow);
            }
            var planned=run.Plan;
            if (planned.flour+planned.milk+planned.egg>0)
            {
                float w=(Inner-CardW-3*Gap)/3;
                Label(Leaf,"하나씩 빼기",Theme.caption,-StepX/2,FooterY+ActionHeight/2+TextRow*.82f,CardW,TextRow);
                for (int i=0;i<3;i++)
                {
                    var item=(Ingredient)i;
                    int n=ShopRun.Measure(planned,item);
                    float x=-Inner/2+w/2+i*(w+Gap);
                    var back=Key(Leaf,"Remove "+item,()=>
                    {
                        if (!run.PutBack(item)) return;
                        Post(1.01f);
                        ShowPage(Page.Portions);
                    },x,FooterY,w,ActionHeight);
                    Draw(Face(back),supplies[i].sprite,-w*.15f,0,U(38),U(38));
                    Caption(Face(back),n.ToString(),Theme.smallButton,.48f,.1f,.88f,.9f);
                    if (n==0) Disabled(back,"이미 비었어요");
                }
                Key(Leaf,"Clear bowl",()=>
                {
                    run.Cancel();
                    Store.ReturnIngredients();
                    Post();
                    ShowPage(Page.Floor);
                    Notify("재료를 돌려놨어요");
                },StepX,FooterY,CardW,ActionHeight,"전부 빼기",PaperRole.Primary);
            }
            else if (run.NextRecipe!=Bread.None)
                Footer("Cancel reservation",Name(run.NextRecipe)+" 예약 취소",()=>
                {
                    run.CancelReservation();
                    Post();
                    ShowPage(Page.Floor);
                    Notify("다음 판 예약을 취소했어요");
                });
            else Ribbon("재료비는 반죽할 때 한 번만 나가요.",FooterY);
        }

        List<Bread> Menu()
        {
            var menu=new List<Bread>();
            foreach (var r in ShopMenu.All) if (Store.Known(r.Id)) menu.Add(r.Id);
            return menu;
        }

        void LedgerPage()
        {
            Panel(GridW,TextRow+U(242));
            if (Store.HasLetter)
            {
                // Keep the ledger shortcut stable. A letter never intercepts a
                // trip to equipment or expansion, including after a reload.
                titleLine=Label(Leaf,$"{Count(Store.Day)}일차 장부",Theme.title,0,HeadingY,
                    Inner-2*(U(155)+Gap),Mathf.Min(Touch,U(52)),TextAnchor.MiddleCenter,true);
                var post=Key(Leaf,"Open letter",()=>ShowPage(Page.Post),Inner/2-1.5f*Touch-Gap,
                    HeadingY,Touch,Touch,null,PaperRole.Icon);
                Symbol(Face(post),Theme.letter,0,0,U(36));
                Surface(post).Paint(Pigment.Cheese400);
                Surface(post).Hint="단골 편지";
            }
            else Title(Store.Day>=100000 ? $"{Count(Store.Day)}일차 장부" : $"{Count(Store.Day)}일차 가게 장부",Store.Continuous);
            if (Store.Continuous) TopLink("Growth","확장",()=>ShowPage(Page.Growth));
            var list=Menu();
            if (offset>=list.Count) offset=0;
            int shown=Mathf.Min(3,list.Count-offset);
            Line(Store.Staff==0 ?
                $"남은 손님 {Store.Guests-Store.Completed}명   매출 {Gold(Store.Sales)}   재료비 {Gold(Store.Materials)}   이익 {Gold(Store.Profit)}" :
                $"매출 {Gold(Store.Sales)}   재료비 {Count(Store.Materials)}   급여 {Count(Store.Wages)}   예상 이익 {Count(Store.Profit)}",
                FirstY-.5f*TextRow,Theme.caption);
            for (int j=0;j<shown;j++)
            {
                Bread id=list[offset+j];
                float x=(j-(shown-1)*.5f)*StepX;
                float h=U(215);
                var pick=Key(Leaf,"Details "+id,()=>Select(id),x,FirstY-TextRow-U(126),CardW,h,null,PaperRole.Card);
                var face=Face(pick);
                Draw(face,art.MenuPicture(id),0,U(62),U(62),U(58));
                Label(face,Name(id),Theme.body,0,U(11),CardW-24,TextRow);
                CoinLabel(face,Count(Store.Price(id)),0,-U(27),U(130),U(32),Theme.smallButton,TextRow);
                Label(face,$"진열 {Store.Stock(id)}   주문 {Store.Demand(id)}",Theme.caption,0,-U(70),CardW-24,TextRow);
                Selected(pick,id==Store.Featured.Id);
            }
            if (list.Count>3)
                Key(Leaf,"More loaves",()=>
                {
                    offset=offset+3<list.Count ? offset+3 : 0;
                    ShowPage(Page.Ledger);
                },-StepX,FooterY,CardW,ActionHeight,offset+3<list.Count?"다음 빵":"처음으로");
            float split=list.Count>3 ? StepX : StepX/2;
            WithSymbol(Key(Leaf,"Ledger recipes",OpenBook,split-StepX,FooterY,CardW,ActionHeight,"레시피 노트"),art.Tool("book"));
            WithSymbol(Key(Leaf,"Equipment",()=>ShowPage(Page.Equipment),split,FooterY,CardW,ActionHeight,
                "설비 바꾸기",PaperRole.Primary),art.Tool("oven"));
        }

        static string UpgradeLabel(FitOut option) => option==FitOut.Showcase ? "진열대" :
            option==FitOut.Mixer ? "반죽기" : "화덕";
        static string UpgradeEffect(FitOut option) => option==FitOut.Showcase ? "진열 6개에서 10개" :
            option==FitOut.Mixer ? "한 판 3개에서 5개" : "굽는 시간 단축";
        Sprite UpgradeArt(FitOut option) => option==FitOut.Showcase ? art.Tool("dessert_counter") :
            option==FitOut.Mixer ? art.Tool("pose_kneading") : art.Tool("oven");

        void EquipmentPage()
        {
            Panel(GridW,U(270)+Row,false);
            Title("가게 설비");
            Budget("");
            float h=U(214)+ActionHeight;
            for (int i=0;i<3;i++)
            {
                var item=(FitOut)i;
                var card=Note(UpgradeLabel(item),StepX*(i-1),FirstY-TextRow-Gap-h/2,CardW,h);
                float y=h/2;
                Draw(card.transform,UpgradeArt(item),0,y-U(48),U(56),U(56));
                Label(card.transform,UpgradeLabel(item),Theme.body,0,y-U(100),CardW-24,TextRow);
                string detail=item==FitOut.Showcase && Store.Continuous ? ShelfSummary() : UpgradeEffect(item);
                Label(card.transform,detail,Theme.caption,0,y-U(136),CardW-24,TextRow);
                bool owned=Store.Owns(item);
                int cost=BakeryBusiness.UpgradePrice(item);
                if (owned) CoinLabel(card.transform,Count(cost),0,y-U(174),U(130),U(24),Theme.caption,TextRow);
                else QuoteCost(card.transform,cost,0,y-U(174),CardW-U(12));
                var change=Key(card.transform,"Improve "+item,()=>{ selection=item; ShowPage(Page.Upgrade); },
                    0,-y+ActionHeight/2+Theme.padding,CardW-2*Theme.padding,ActionHeight,owned ? "설치함" : "설치 보기");
                if (owned) Disabled(change,"이미 설치했어요");
            }
        }

        void PurchasePage()
        {
            int cost=BakeryBusiness.UpgradePrice(selection);
            bool idle=Store.CanManage && Store.Step==BakeStep.Empty;
            string warning=idle ? IngredientWarning(selection) : null;
            Panel(DialogW,U(warning==null ? 174 : 228));
            bool shelf=selection==FitOut.Showcase && Store.Continuous;
            Title(UpgradeLabel(selection)+" 바꾸기",shelf && ShelfLink());
            Draw(Leaf,UpgradeArt(selection),0,FirstY-U(45),U(80),U(80));
            Line(shelf ? ShelfImpact() : UpgradeEffect(selection),FirstY-U(113),shelf ? Theme.caption : Theme.body);
            Line(idle ? $"보유 {Gold(Store.Cash)}골드   ·   설비비 {Count(cost)}골드" :
                "굽는 빵이 없을 때 바꿀 수 있어요.",FirstY-U(153),Theme.caption);
            if (warning!=null) Ribbon(warning,FirstY-U(198));
            Footer("Cancel","돌아가기",()=>ShowPage(Page.Equipment),-1,false);
            var buy=Payment("Buy equipment",cost>Store.Cash ? "골드 부족" : "설치하기",()=>
            {
                if (!Store.Improve(selection)) return;
                Purchased(selection);
                ShowPage(Page.Equipment);
                PurchaseNotice(UpgradeLabel(selection)+" 설치",cost);
            },1);
            if (!idle || cost>Store.Cash) Disabled(buy,idle ? "골드가 부족해요" : "먼저 진열을 마쳐 주세요");
        }

        public void CustomerPage()
        {
            if (HandOver()) return;
            if (Store.Customer==BuyerStep.Looking)
            {
                Notify("예산은 "+Store.Limit+"골드예요");
                return;
            }
            if (Store.Wanted==Bread.None || Store.Customer!=BuyerStep.Waiting) ShowPage(Page.Ledger);
            else ShowPage(Page.Customer);
        }
        Coat counterCoat;
        void Buyer()
        {
            var id=Store.Wanted;
            float row=Mathf.Max(Touch,64);
            float w=Mathf.Min(.8f*width/scale,Safe.sizeDelta.x);
            float room=Safe.sizeDelta.y-3*(row+Gap);
            float h=Mathf.Min(U(Theme.dialogueHeight),room);
            Place(Leaf,.5f,0,0,h/2,w,h);
            Close(Leaf,"Close page",BackPage);
            var tag=Sheet(Leaf,"Guest",PaperRole.Chip,U(150),U(48));
            Place(tag.transform,0,1,U(131),U(6),U(150),U(48));
            Surface(tag).Paint(Pigment.Cheese400);
            Caption(tag.transform,"손님",Theme.body,.05f,.08f,.95f,.92f);
            float d=Mathf.Min(U(Theme.portrait),h-2*Theme.padding);
            var frame=Sheet(Leaf,"Portrait",PaperRole.Chip,d,d);
            Position(frame.transform,-w/2+Theme.padding+d/2,0,d,d);
            Draw(frame.transform,art.coats[(int)counterCoat],0,0,d*.89f,d*.89f);
            float start=2*Theme.padding+d;
            float end=w/2-Touch-2*Theme.padding;
            float textWidth=w/2+end-start;
            // The item can be recognised at a glance, even while the two
            // spoken lines are still being written.
            float picture=U(56);
            if (textWidth>=U(560))
            {
                Draw(Leaf,art.MenuPicture(id),end-picture*.5f,0,picture,picture,"Order picture");
                end-=picture+Gap;
                textWidth-=picture+Gap;
            }
            var speech=Label(Leaf,"",Theme.button,end-textWidth/2,0,textWidth,U(108),TextAnchor.MiddleLeft);
            string line=Name(id)+" 주세요.\n예산 "+Count(Store.Limit)+"골드   ·   판매가 "+Count(Store.Price(id))+"골드";
            var talk=sheet.gameObject.AddComponent<CounterDialogue>();
            talk.Contact=contact;
            talk.PressSound=ClickSound;
            talk.Begin(speech,line,Theme.charactersPerSecond,BackPage);

            bool stocked=Store.Stock(id)>0;
            int tier=BakeryBusiness.BudgetTier(id,Store.Limit);
            var substitute=Store.Substitute;
            float y=h/2+Gap+row/2;
            float size=U(332);
            Button Answer(string key,string label,UnityAction act,bool main=false)
            {
                var option=Key(Leaf,key,act,(w-size)*.5f,y,size,row,label,main ? PaperRole.Primary : PaperRole.Secondary);
                y+=row+Gap;
                return option;
            }
            Answer("Goodbye","손님 보내기",()=>
            {
                if (!Store.LetGo()) return;
                Post(.84f);
                ShowPage(Page.Floor);
            });
            if (substitute!=Bread.None)
                Answer("Offer",Name(substitute)+" 권하기",()=>
                {
                    if (!Store.Offer(substitute)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Floor);
                });
            if (stocked && Store.Deal>0)
                Answer("Compare discount","이번 할인과 가격표 비교",()=>ShowPage(Page.Deal),true);
            else if (stocked)
                Answer("Match budget",BakeryBusiness.Quote(id,tier)+"골드로 가격 바꾸기",()=>
                {
                    if (!Store.SetPrice(id,tier) || !Store.Offer(id)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Floor);
                },true);
            else if (run.CanAskMill && id==Bread.Cheese)
                Answer("Mill order","무료 재료로 치즈빵 반죽",AskMill,true);
            else if (run.Ticket!=TicketPrep.Missing)
                Answer("Continue order",FollowTicket(),ContinueTicket,true);
            else if (Store.Stranded!=Bread.None)
                Answer("Window pick","다음 손님에게 소개",Introduce,true);
            else
            {
                var make=Answer("Make order",run.CanPrepare ? Name(id)+" 재료 담기" : "먼저 작업을 마쳐요",
                    ()=>ChooseBread(id),true);
                if (!run.CanPrepare) Disabled(make,"먼저 작업을 마쳐요");
                // Keep the primary manual response and any available
                // substitute. A dialogue never has more than three answers.
                if (substitute==Bread.None && run.CanRefillTicket)
                    Answer("Refill order","보충 목표 정하기",TicketGoal);
            }
        }

        static string Signed(int n) => n>0 ? "+"+Count(n) : Count(n);
        void Receipt()
        {
            Panel(DialogW,U(241));
            Title(Count(Store.Day)+"일차 영업 마감");
            var highlight=Note("Net",0,FirstY-U(40),Inner,U(80));
            Symbol(highlight.transform,art.Tool("coin"),-Inner*.39f,0,U(41),Pigment.Cheese400);
            Caption(highlight.transform,"영업이익  "+Signed(Store.Profit)+"골드",Theme.button,.14f,0,.96f,1,
                TextAnchor.MiddleCenter,true);
            Line($"매출 {Count(Store.Sales)}   ·   재료비 {Count(Store.Materials)}   ·   설비와 배움 {Count(Store.Purchases)}",FirstY-U(114),Theme.caption);
            Line($"판매 {Store.UnitsSold}개   ·   놓친 손님 {Store.Missed}명   ·   단골 {Signed(Store.NextRegulars-Store.Regulars)}명",FirstY-U(155),Theme.caption);
            Ribbon(Store.OnDisplay>0 ? $"남은 빵 {Store.OnDisplay}개는 이웃과 나눠요." :
                Store.PriceLosses>0 ? $"{Store.PriceLosses}명은 빵값이 예산을 넘었어요." :
                Store.Missed>0 ? "내일은 예상 주문을 보고 수량을 맞춰 봐요." : "오늘 준비한 빵을 다 팔았어요.",FirstY-U(204));
            WithSymbol(Footer("Results","빵별 손익",()=>{ reportFrom=0; ShowPage(Page.Breakdown); },-1,false),
                art.Tool("book"));
            Footer("Tomorrow","내일 준비하기",()=>
            {
                run.Cancel();
                if (!Store.Tomorrow()) return;
                Post(1.61f);
                ShowPage(Page.Floor);
                Notify(Special());
            },1);
        }

        int reportFrom;
        void Breakdown()
        {
            Panel(GridW,U(302));
            Title(Store.Transfer.active ? "이관 후 빵별 손익" : Count(Store.Day)+"일차 빵별 손익");
            var menu=Menu();
            menu.RemoveAll(id=>Store.Made(id)==0 && Store.Spent(id)==0);
            if (menu.Count==0)
            {
                Draw(Leaf,art.Tool("pose_idle"),0,FirstY-U(89),U(142),U(142),"Cheese");
                Line("아직 만든 빵이 없어요.",FirstY-U(193));
                Line("빵을 진열하면 판매 수량과 이익을 여기서 볼 수 있어요.",FirstY-U(236),Theme.caption);
            }
            if (reportFrom>=menu.Count) reportFrom=0;
            int count=Math.Min(3,menu.Count-reportFrom);
            for(int i=0;i<count;i++)
            {
                var id=menu[reportFrom+i];
                var cell=Note("Balance "+id,(i-(count-1)*.5f)*StepX,FirstY-U(147),CardW,U(286));
                Draw(cell.transform,art.MenuPicture(id),0,U(99),U(56),U(56));
                void Detail(string words,float y,int size=20) =>
                    Label(cell.transform,words,size,0,U(y),CardW-Theme.padding,TextRow);
                Detail(Name(id),49,Theme.body);
                Detail($"판매 {Store.Sold(id)}/{Store.Made(id)}",12);
                Detail("매출 "+Count(Store.Revenue(id)),-23);
                Detail("원가 "+Count(Store.Spent(id)),-58);
                Detail(Signed(Store.Revenue(id)-Store.Spent(id))+"골드",-104,Theme.body);
            }
            if (menu.Count>3)
                Footer("Flip",reportFrom+3<menu.Count ? "다음 빵" : "처음으로",()=>
                {
                    reportFrom=reportFrom+3<menu.Count ? reportFrom+3 : 0;
                    ShowPage(Page.Breakdown);
                },-1,false);
            Footer("Back to receipt",Store.Continuous ? "자동 보충" : "결산으로",
                ()=>ShowPage(Store.Continuous ? Page.Policy : Page.Summary),menu.Count>3 ? 1 : 0);
        }

        string Special()
        {
            var ingredient=(Ingredient)((Store.Day-2)%3);
            return IngredientName(ingredient)+" "+Store.Unit(ingredient)+"골드 특가";
        }

        void Tips()
        {
            Panel(DialogW,TextRow*5.5f);
            Title("영업 안내");
            void Tip(Sprite picture,int row,string words)
            {
                float y=FirstY-(.65f+1.26f*row)*TextRow;
                Draw(Leaf,picture,-Inner*.5f+U(25),y,U(32),U(32));
                Label(Leaf,words,Theme.caption,U(30),y,Inner-U(60),TextRow,TextAnchor.MiddleLeft);
            }
            Tip(art.Tool("book"),0,"빵을 고르면 치즈가 재료를 담아요.");
            Tip(art.Tool("flour"),1,"더 담았다면 반죽대에서 빵을 골라요.");
            Tip(art.Tool("clock"),2,Store.Continuous ? "품절은 30초, 비싸면 14초 기다려요." :
                "빵을 진열하고 문을 열면 손님이 와요.");
            Tip(art.Tool("basket"),3,Store.Continuous ? "자동 보충을 켜면 치즈가 빵을 채워요." :
                "단골이 늘면 손님이 더 찾아와요.");
            WithSymbol(Footer("Read recipes","레시피 노트",OpenBook),art.Tool("book"));
        }
    }
}
