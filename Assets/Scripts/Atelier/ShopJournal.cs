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
        float TextRow => U(BakeryTheme.Line);
        float Header => Touch+Theme.gap;
        // Let the three columns use the available width before wrapping the
        // longest bread name on a phone. A tablet stops at the design width.
        float CardW => Mathf.Min((Safe.sizeDelta.x-2*(Theme.padding+Theme.cardGap))/3,
            Mathf.Max(Theme.cardWidth,U(BakeryTheme.CardMeasure)));
        float StepX => CardW+Theme.cardGap;
        float GridW => 3*StepX-Theme.cardGap+2*Theme.padding;
        float Row => ActionHeight+Gap;
        float MenuW => Mathf.Max(GridW,U(760));
        float DialogW => Mathf.Min(Safe.sizeDelta.x,Mathf.Max(Theme.popupWidth,U(BakeryTheme.DialogMeasure)));

        void Panel(float w,float content,bool footer=true)
        {
            var h=2*Theme.padding+Header+content+(footer ? Row : 0);
            sheet.rectTransform.sizeDelta=new Vector2(Mathf.Min(w,Safe.sizeDelta.x),Mathf.Min(h,PanelLimit));
        }

        float LinkWidth => Mathf.Max(Touch,U(148));

        void Title(string words)
        {
            // The navigation row is packed after the optional controls
            // (price comparison, today's record, letters) have been built.
            titleLine=Label(Leaf,words,Theme.title,0,HeadingY,Inner,Touch,TextAnchor.MiddleLeft,true);
        }

        Sprite SectionPicture() => page switch
        {
            Page.Options => art.Tool("gear"),
            Page.Mission or Page.Daily or Page.Fair => Theme.calendar,
            Page.Book or Page.Menu or Page.Ledger or Page.Review or Page.Breakdown or Page.Summary => art.Tool("book"),
            Page.Prepare or Page.PickBread or Page.Portions => art.Tool("basket"),
            Page.Policy or Page.Equipment or Page.Investments => art.Tool("oven"),
            Page.Advice or Page.Growth or Page.Plan or Page.Offers => art.Tool("shop"),
            Page.Contract => selection==FitOut.Floor ? art.Tool("shop") :
                selection==FitOut.Staff ? art.Tool("round_table") : art.Tool("outlet"),
            Page.Dispatch or Page.Transfer => art.Tool("outlet"),
            Page.ReadOnly or Page.Return or Page.Schedule => art.Tool("clock"),
            Page.Reaction or Page.Post or Page.Friends => Theme.letter,
            Page.Interiors or Page.Duties or Page.Pins or Page.Team => art.Tool("round_table"),
            _ => null
        };

        // Reserve navigation slots from the fixed upper-right exit inwards.
        // No title needs to know whether a letter, link or counter is visible.
        float headerReserve, headingIndent;
        Button HeaderKey(string id,string words,UnityAction action,float width,PaperRole role)
        {
            float x=Inner*.5f-headerReserve-width*.5f;
            headerReserve+=width+Gap;
            // Header text keeps its own measure, including when the touch
            // target grows taller than a normal action on a small phone.
            var key=Key(Leaf,id,action,x,HeadingY,width,Touch,null,role);
            if (words!=null) Caption(Face(key),words,Theme.smallButton,.06f,.07f,.94f,.93f);
            return key;
        }

        void ArrangeHeading()
        {
            float end=Inner*.5f-headerReserve;
            float left=-Inner*.5f;
            float sizeArt=Mathf.Min(Touch,U(BakeryTheme.HeadingArt));
            float indent=sizeArt+U(BakeryTheme.Related);
            var artForSection=SectionPicture();
            bool show=artForSection && end-left-indent>=titleLine.preferredWidth;
            headingIndent=show ? indent : 0;
            left+=headingIndent;
            Position(titleLine.transform,(left+end)*.5f,HeadingY,end-left,Touch);
            if (show)
            {
                var symbol=Symbol(titleLine.transform,artForSection,0,0,sizeArt);
                Place(symbol.transform,0,.5f,-indent+sizeArt*.5f,0,sizeArt,sizeArt);
            }
        }

        Text Line(string words,float y,int size=BakeryTheme.BodyText) =>
            Label(Leaf,words,size,0,y,Inner,TextRow);

        Text ReadingLine(string words,float y,int size=BakeryTheme.BodyText) =>
            Label(Leaf,words,size,0,y,Inner,TextRow,TextAnchor.MiddleLeft);

        Button Footer(string id,string words,UnityAction action,int side=0,bool primary=true)
        {
            // A lesson pairs up to five price digits and a lock with its verb.
            // Keep that column fixed even when unlocking removes the lock.
            float w=side==0 ? Mathf.Min(Inner,U(id=="Learn" ? BakeryTheme.LessonAction : BakeryTheme.SoloAction)) :
                (Inner-Gap)*.5f;
            return Key(Leaf,id,action,side*(w+Gap)*.5f,FooterY,w,ActionHeight,words,
                primary ? PaperRole.Primary : PaperRole.Secondary);
        }

        Button Payment(string id,string words,UnityAction action,int side=0,bool primary=true,string blocked=null)
        {
            var key=(PaperButton)Footer(id,words,action,side,primary && blocked==null);
            if (blocked!=null)
            {
                WithSymbol(key,Theme.padlock);
                Disabled(key,blocked);
                return key;
            }
            key.ProtectConfirmation(2*FingerRadius,()=>Notify("한 번 더 눌러 확인해요"));
            return key;
        }

        // Moving to another page is a button. Reserve the pill for an
        // on-page choice such as including the dispatch in the stock goal.
        Button TopLink(string id,string words,UnityAction action,PaperRole role=PaperRole.Secondary) =>
            HeaderKey(id,words,action,LinkWidth,role);

        Button SplitLink(string id,string label,string amount,UnityAction action)
        {
            var key=TopLink(id,null,action);
            var face=Face(key);
            // Keep both lines inside the double rim at 96% press scale.
            Caption(face,label,Theme.smallButton,.06f,.5f,.94f,.84f);
            Caption(face,amount,Theme.caption,.06f,.16f,.94f,.5f);
            return key;
        }

        Image Note(string id,float x,float y,float w,float h)
        {
            var card=Sheet(Leaf,id,PaperRole.Card,w,h);
            Position(card.transform,x,y,w,h);
            return card;
        }

        void ComparisonLabel(Transform parent,Sprite item,string heading,float width,bool current=false,
            int height=BakeryTheme.KeyArt+BakeryTheme.Tight)
        {
            // Show the existing choice in the same ink as the recipe grid.
            // The paper stays flat. Only the matching footer changes the decision.
            if (current)
            {
                parent.name="Current offer";
                Selected(parent,true,smallBadge:true);
            }
            // Keep the picture and its caption together when the paper grows.
            // Reserve the same margin on both sides, then centre the pair
            // around the column of amounts below it.
            float side=U(BakeryTheme.KeyArt+BakeryTheme.Tight);
            float gap=U(BakeryTheme.Tight);
            float room=width-side-gap-2*U(BakeryTheme.Related);
            float y=U(height);
            var picture=Draw(parent,item,0,y,side,side,"Choice");
            var title=Label(parent,heading,Theme.body,(side+gap)*.5f,y,room,
                TextRow,TextAnchor.MiddleCenter,true);
            title.name="Choice label";
            float line=Mathf.Min(room,title.preferredWidth+U(BakeryTheme.ReadingInset));
            Position(picture.transform,-(line+gap)*.5f,y,side,side);
        }

        // The price and target share a thumb, hit area, row grid and
        // footer. Changing the quantity must not move the confirm key.
        float PreviewTrackY => FirstY-TextRow-Gap-ActionHeight*.5f;
        float PreviewNoteY => FooterY+ActionHeight*.5f+Gap+.5f*TextRow;
        float PreviewRow(int index)
        {
            float top=PreviewTrackY-ActionHeight*.5f-Gap;
            float step=(top-PreviewNoteY-.5f*TextRow)*.5f;
            return top-(index+.5f)*step;
        }

        void PreviewPanel() => Panel(MenuW,Row+4*TextRow+3*Gap+U(BakeryTheme.ReadingInset));

        // A quiet key says why it is unavailable without requiring a tap.
        // Name the commitment on the live key, even with a thumb on the rail.
        Action<string> PreviewActions(string cancelId,string applyId,UnityAction apply,string idleHint)
        {
            var cancel=Footer(cancelId,"돌아가기",BackPage,-1,false);
            var commit=Footer(applyId,"변경 없음",apply,1);
            var back=Face(cancel).GetComponentInChildren<Text>();
            var label=Face(commit).GetComponentInChildren<Text>();
            var paper=Surface(commit);
            return words=>
            {
                bool pending=!string.IsNullOrEmpty(words);
                back.text=pending ? "취소" : "돌아가기";
                label.text=words ?? "변경 없음";
                commit.interactable=pending;
                paper.Hint=pending ? null : idleHint;
            };
        }

        Slider PreviewTrack(string name,int minimum,int maximum,int value,string lessId,string moreId,
            out PaperButton less,out PaperButton more)
        {
            float edge=(Inner-Touch)*.5f;
            less=Key(Leaf,lessId,()=>{},-edge,PreviewTrackY,Touch,ActionHeight,"-");
            more=Key(Leaf,moreId,()=>{},edge,PreviewTrackY,Touch,ActionHeight,"+");
            float span=edge-Touch*.5f-Gap;
            var bar=PaperSlider(name,-span,span,PreviewTrackY,ActionHeight,maximum);
            bar.minValue=minimum;
            bar.SetValueWithoutNotify(value);
            less.RepeatPreview=more.RepeatPreview=true;
            less.onClick.AddListener(()=>bar.value--);
            more.onClick.AddListener(()=>bar.value++);
            return bar;
        }

        // The same labelled bread row sits above the price, stock and batch
        // controls. Keep the picture out of the slider's hit area and retain
        // the original words even while the value changes during a drag.
        Action<string> BreadRow(Bread bread,int size=BakeryTheme.BodyText)
        {
            float row=FirstY-.5f*TextRow;
            float side=U(32), slot=side+U(12);
            var sprite=Concealed(ShopMenu.Get(bread)) ? art.Tool("star") : art.RecipePicture(bread);
            var item=Draw(Leaf,sprite,0,row,side,side,"Recipe picture");
            var text=Label(Leaf,"",size,0,row,Inner-slot,TextRow,TextAnchor.MiddleCenter,true);
            return words=>
            {
                text.text=words;
                float w=Mathf.Min(Inner-slot,text.preferredWidth+U(page==Page.Portions && LongTotal(Store.Cash) ? 28 : BakeryTheme.ReadingInset));
                Position(item.transform,-(w+slot-side)*.5f,row,side,side);
                Position(text.transform,slot*.5f,row,w,TextRow);
            };
        }

        // Price and coin always travel together on the paper, including
        // a disabled purchase, a quantity quote or a two-digit selling price.
        void CoinLabel(Transform parent,string words,float x,float y,float width,float diameter,
            int typeSize,float height,bool leading=false)
        {
            float slot=diameter+U(BakeryTheme.Tight);
            // Extra room for the fixed-width digits in grouped totals.
            var tag=Label(parent,words,typeSize,0,0,width-slot,height);
            if (leading) tag.alignment=TextAnchor.MiddleLeft;
            float w=leading ? width-slot : Mathf.Min(width-slot,tag.preferredWidth+
                U(words.Length>=7 ? BakeryTheme.ReadingInset : BakeryTheme.Tight));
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

        Text Ribbon(string text,float y)
        {
            var bar=Note("Next",0,y,Inner,U(Theme.chipHeight));
            return Label(bar.transform,text,Theme.body,0,0,Inner-2*U(BakeryTheme.ReadingInset),TextRow);
        }

        bool lookingAtProfit;
        Page prior, scheduleFrom, ticketFrom, trayFrom, compareFrom=Page.Reaction, editFrom=Page.Price;
        void RemoveSheet()
        {
            HideNotice();
            guestLine=null;
            ReleasePhoto();
            titleLine=hintLine=blockedNote=null;
            headingIndent=0;
            receiptCoin=null;
            spending=false;
            roster=null;
            if (sheet)
            {
                sheet.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(sheet.gameObject);
                else UnityEngine.Object.DestroyImmediate(sheet.gameObject);
                sheet=null;
            }
            SetShade(false);
        }

        public void BackPage()
        {
            if (exposing) return;
            if (!Blocked && Arranging) ToggleLayout();
            else if (!Blocked) ShowPage(Page.Options);
            else if (page==Page.Return) LeaveReturn(Page.Floor);
            else if (page==Page.Transfer) LeaveTransfer();
            else if (page==Page.Tags || page==Page.Target) ShowPage(editFrom);
            else if (page==Page.Sign) ShowPage(Page.Price);
            else if (page==Page.Review && lookingAtProfit)
            {
                lookingAtProfit=false;
                ShowPage(Page.Review);
            }
            else if (page==Page.Review) ShowPage(Page.Policy);
            else if (page==Page.CompareGoal) ShowPage(Page.Compare);
            else if (page==Page.ShelfGoal) ShowPage(shelfFrom);
            else if (page==Page.TicketGoal) ShowPage(Store.Customer==BuyerStep.Waiting ? ticketFrom : Page.Floor);
            else if (page==Page.Deal) ShowPage(Store.Deal>0 ? Page.Customer : Page.Floor);
            else if (page==Page.Compare) ShowPage(compareFrom);
            else if (page==Page.Interiors) ShowPage(styleOrigin);
            else if (page==Page.Fitting) ShowPage(Page.Interiors);
            else if (page==Page.Supply) ShowPage(Page.Menu);
            else if (page==Page.Introduce || page==Page.Alternative) ShowPage(choiceOrigin);
            else if (page==Page.Menu) ShowPage(menuFrom);
            else if (page==Page.Plan || page==Page.Investments || page==Page.Reaction || page==Page.Post || page==Page.Window) ShowPage(Page.Advice);
            else if (page==Page.Camera || page==Page.Picture) ShowPage(Page.Friends);
            else if (page==Page.Daily) ShowPage(Page.Mission);
            else if (page==Page.Friends || page==Page.Fair) ShowPage(Page.Daily);
            else if (page==Page.Offers) ShowPage(offersFrom);
            else if (page==Page.Schedule) ShowPage(scheduleFrom);
            else if (page==Page.Pins) ShowPage(pinFrom);
            else if (page==Page.Till) ShowPage(Page.Duties);
            else if (page==Page.Duties) ShowPage(Page.Team);
            else if (page==Page.Stroll) ShowPage(Page.Street);
            else if (page==Page.Street) ShowPage(streetFrom);
            else if (page==Page.Contract && requestedContract.HasValue)
            {
                selection=requestedContract.Value;
                requestedContract=null;
                ShowPage(Page.Contract);
            }
            else if (page==Page.Contract) ShowPage(contractFrom);
            else if (page==Page.Team || page==Page.Dispatch) ShowPage(Page.Growth);
            else if (page==Page.PickBread) ShowPage(choiceOrigin);
            else if (page==Page.Portions) ShowPage(trayFrom);
            else if (page==Page.Price) ShowPage(prior);
            else if (page==Page.Upgrade) ShowPage(Page.Equipment);
            else if (page==Page.Tips) ShowPage(Page.Options);
            else if (page==Page.Breakdown) ShowPage(Store.Continuous ? Page.Policy : Page.Summary);
            else if (page!=Page.Summary && page!=Page.ReadOnly) ShowPage(Page.Floor);
        }

        void ShowPage(Page nextPage)
        {
            if (nextPage!=Page.Review || page!=Page.Review) lookingAtProfit=false;
            // Cancel a direct review in one step. A redraw for a safe-area
            // change keeps the original caller. Confirmed edits still open
            // the recipe, with the report one step behind it.
            if ((nextPage==Page.Tags || nextPage==Page.Target) && nextPage!=page)
                editFrom=nextPage==Page.Tags && (page==Page.Floor || page==Page.Customer) ? page :
                    page==Page.Review ? Page.Review :
                    nextPage==Page.Target && (page==Page.Dispatch || page==Page.Deal) ? page : Page.Price;
            // The price/menu preview has two entry points. A refill preview
            // below it must not overwrite the route back to its caller.
            if (nextPage==Page.Compare && (page==Page.Advice || page==Page.Reaction))
                compareFrom=page;
            // Pricing a tray is a preview. Keep the book open underneath it, even
            // after a safe-area redraw or a detour to a cheaper recipe. A hold
            // from the counter still returns straight to the counter.
            if (nextPage==Page.Portions && page!=Page.Portions && page!=Page.Alternative)
                trayFrom=page==Page.Prepare ? Page.Prepare : Page.Floor;
            // A prerequisite and a change of safe area rebuild the same
            // estimate. Neither may replace the page the player came from.
            if (nextPage==Page.Contract && page!=Page.Contract)
            {
                contractFrom=page==Page.Street ? streetFrom : page;
                requestedContract=null;
            }
            if (nextPage==Page.Schedule && page!=Page.Schedule && page!=Page.Pins && page!=Page.Contract)
                scheduleFrom=page==Page.Growth || page==Page.Advice ? page : Page.Team;
            // Redrawing, changing a proposed item or returning from supply
            // must not change the destination of Cancel or Apply.
            if (nextPage==Page.Menu && page!=Page.Menu && page!=Page.Supply)
            {
                differentBread=null;
                plannedPrice=null;
                menuFrom=page==Page.Growth ? Page.Growth : Page.Advice;
            }
            if (nextPage!=Page.Dispatch && nextPage!=Page.Street && nextPage!=Page.Stroll &&
                nextPage!=Page.Target && nextPage!=Page.Offers) mapStop=-1;
            if (nextPage==Page.Offers && page!=Page.Offers)
                offersFrom=page==Page.Growth ? Page.Growth : Page.Dispatch;
            bool enteringDispatch=page!=Page.Dispatch;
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
            SetShade(true);
            sheet=Sheet(Safe,"Bakery "+page,page==Page.Customer ? PaperRole.Dialogue : PaperRole.Panel,1,1);
            sheet.raycastTarget=true;
            headerReserve=0;
            if (page!=Page.Summary && page!=Page.ReadOnly && page!=Page.Customer)
            {
                Close(Leaf,"Close page",BackPage);
                headerReserve=Touch+Gap;
            }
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
                case Page.Alternative: AlternativePage(); break;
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
                case Page.Dispatch: DispatchPage(enteringDispatch); break;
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
                    var reason=LeadPicture(Note("Saved book",0,FirstY-1.5f*TextRow,Inner,3*TextRow).transform,
                        art.Tool("pose_surprise"),3*TextRow);
                    Label(reason,"기존 장부는 보관했어요.",Theme.body,0,.5f*TextRow,reason.rect.width,TextRow,TextAnchor.MiddleLeft);
                    Label(reason,"새 영업은 저장되지 않아요.",Theme.body,0,-.5f*TextRow,reason.rect.width,TextRow,TextAnchor.MiddleLeft);
                    Footer("Play temporarily","저장 없이 둘러보기",()=>ShowPage(Page.Floor));
                    break;
            }
            if (titleLine && page!=Page.Fitting) ArrangeHeading();
        }

        // The lettering and its awning share a centre, including layouts
        // with a wide navigation tab or a narrow confirmation panel.
        void BakerySign(Text title,float topInset,bool inside=false)
        {
            RectTransform box=title.rectTransform;
            var panel=(RectTransform)box.parent;
            float room=(inside ? -Theme.panelEdge : (Safe.rect.height-panel.rect.height)*.5f)+topInset-U(24);
            float h=Mathf.Min(U(68),room,(box.rect.width+U(8))*stock.Awning.rect.height/stock.Awning.rect.width);
            if (h<U(16)) return;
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

        RectTransform LeadPicture(Transform card,Sprite picture,float height)
        {
            float inset=U(BakeryTheme.ReadingInset);
            float size=Mathf.Min(U(BakeryTheme.FeatureArt),height-U(BakeryTheme.Related));
            Draw(card,picture,-Inner*.5f+inset+size*.5f,0,size,size,"Cheese");
            var column=Box(card,"Details");
            Position(column,(size+inset)*.5f,0,Inner-size-3*inset,height);
            return column;
        }

        void PolicyPage()
        {
            float middle=Mathf.Max(Touch,U(BakeryTheme.FeatureArt));
            Panel(GridW,2*Row+middle,false);
            Title("치즈의 자동 보충");
            TopLink("Trade","영업 현황",()=>ShowPage(Page.Advice));
            float y=FirstY-middle-Gap-ActionHeight*.5f;
            var toggle=Key(Leaf,"Automation",()=>
            {
                run.Automate(!Store.Automatic);
                noticeLeft=0;
                Post();
                ShowPage(Page.Policy);
            },-StepX,y,CardW,ActionHeight,Store.Automatic ? "자동 끄기" : "자동 켜기",
                Store.Automatic ? PaperRole.Secondary : PaperRole.Primary);
            WithSymbol(toggle,art.Tool("oven"));
            WithSymbol(Key(Leaf,"Targets",OpenBook,0,y,CardW,ActionHeight,"메뉴와 재고",
                Store.Automatic ? PaperRole.Primary : PaperRole.Secondary),art.Tool("basket"));
            WithSymbol(Key(Leaf,"Growth",()=>ShowPage(Page.Growth),StepX,y,CardW,ActionHeight,"매장 확장"),art.Tool("shop"));
            if (Store.HasSettlement) LastShift(middle);
            else
            {
                var note=Note("Baker",0,FirstY-middle*.5f,Inner,middle).transform;
                var words=LeadPicture(note,art.Tool(Store.Automatic ? "pose_serve" : "pose_idle"),middle);
                Label(words,Store.Automatic ? "모자란 빵은 치즈가 채워요." : "오늘은 직접 구워요.",
                    Theme.button,0,TextRow*.5f,words.rect.width,TextRow,TextAnchor.MiddleLeft);
                var detail=Label(words,Store.Automatic ? "보충 목표가 0개인 빵은 쉬어요." : "자동을 켜면 정해 둔 수량까지 채워요.",
                    Theme.body,0,-TextRow*.5f,words.rect.width,TextRow,TextAnchor.MiddleLeft);
                detail.color=Theme[Pigment.Cocoa600];
            }
            WithSymbol(Key(Leaf,"Ledger today",()=>ShowPage(Page.Ledger),-StepX,FooterY,CardW,ActionHeight,"오늘 장부"),art.Tool("book"));
            WithSymbol(Key(Leaf,"Small goals",()=>ShowPage(Page.Mission),0,FooterY,CardW,ActionHeight,"짧은 목표"),Theme.gift);
            WithSymbol(Key(Leaf,"Profit today",()=>{ reportFrom=0; ShowPage(Page.Breakdown); },
                StepX,FooterY,CardW,ActionHeight,"빵별 손익"),art.Tool("coin"));
        }

        // The three bands are for one bread. Keep the shop-wide change
        // separate, using the same unit before and after the actual tap.
        static string SignForecast(SignImpact change,bool labeled=false)
        {
            string scope=(change.Tomorrow ? "내일 " : "")+(change.Limited ? "재고·보충 이익" : labeled ? "이익" : "전체 이익");
            if (change.Difference==0) return $"{scope} {Count(change.Before)} 유지";
            return $"{scope} {Count(change.Before)}→{Count(change.After)} ({Signed(change.Difference)})";
        }

        static string SignResult(string action,SignImpact change)
        {
            string result=change.Difference==0 ? "유지" :
                Count(Mathf.Abs(change.Difference))+"골드 "+(change.Difference>0 ? "증가" : "감소");
            string scope=change.Tomorrow ? "내일 예상 이익" : change.Limited ? "재고·보충 이익" : "전체 예상 이익";
            return $"{action} · {scope} {result}";
        }

        // Keep the forecast for this bread and a change to the entire
        // menu in separate, aligned rows. Only the first is the current offer.
        Text PriceReading(string scope,string value,float y,bool current=false)
        {
            var parent=current ? Note("Next",0,y,Inner,U(Theme.chipHeight)).transform : Leaf;
            float row=current ? 0 : y;
            float inset=U(BakeryTheme.ReadingInset), key=U(BakeryTheme.SectionArt);
            float edge=-Inner*.5f+inset, start=edge+key+U(BakeryTheme.Related);
            float width=-edge-start;
            var label=Label(parent,scope,Theme.caption,edge+key*.5f,row,key,TextRow,TextAnchor.MiddleLeft);
            label.color=Theme[Pigment.Cocoa600];
            return Label(parent,value,current ? Theme.body : Theme.caption,
                start+width*.5f,row,width,TextRow,TextAnchor.MiddleLeft);
        }

        // A bigger tip per sale can still reduce profit for the whole shop.
        void SignLine(float y,string action,bool special,bool featured,SignImpact impact)
        {
            string forecast=SignForecast(impact,true);
            if (featured) { PriceReading("가게",action+" 시 "+forecast,y); return; }
            string previous=Name(Store.Featured.Id);
            string change=previous+(special ? " 대신 추천" : " 대신 올리면")+" · "+forecast;
            var line=PriceReading("가게",change,y);
            int room=Mathf.FloorToInt(line.rectTransform.rect.width*scale);
            if (FitsLabel(line,change,room)) return;
            string scope=impact.Tomorrow ? "내일 이익" : impact.Limited ? "보충 이익" : "이익";
            line.text=previous+" 대신 · "+scope+" "+Count(impact.Before)+"→"+Count(impact.After);
        }

        string PriceOutcome(MenuEstimate offer)
        {
            if (offer.Requests==0) return "주문 없음";
            if (offer.Buyers==0) return "예산 초과";
            int buyers=ProjectedSales(offer);
            return buyers==0 ? "재고 없음" : $"{buyers}명 · 이익 {Signed(ProjectedProfit(offer))}";
        }

        void PriceBand(Button key,int quote,MenuEstimate offer,float height)
        {
            var face=Face(key);
            float width=CardW-2*U(BakeryTheme.ReadingInset);
            // At desktop scale a 32-unit coin would intrude into the line below.
            float line=height*.4f, shift=(line+U(BakeryTheme.Grid))*.5f;
            CoinLabel(face,quote+"골드",0,shift,width,Mathf.Min(line,U(BakeryTheme.KeyArt)),
                Theme.smallButton,line);
            Label(face,PriceOutcome(offer),Theme.caption,0,-shift,width,line);
        }

        void ChangeTag(Bread id,int percent)
        {
            int oldPrice=Store.Price(id);
            var before=Store.Estimate(id,Store.PricePercent(id));
            if (!Store.SetTag(id,percent)) return;
            var after=Store.Estimate(id,percent);
            Post();
            ShowPage(page==Page.Tags && (editFrom==Page.Floor || editFrom==Page.Customer) ? Page.Floor : Page.Price);
            string price=$"{oldPrice}→{Store.Price(id)}골드";
            if (after.Requests==0) Toast(price+" · 주문 없음");
            else if (before.Buyers==after.Buyers) Toast(price+$" · 수요 {after.Buyers}명 유지");
            else Toast(price+$" · 수요 {before.Buyers}→{after.Buyers}명");
        }

        void RecipeDetails()
        {
            var r=ShopMenu.Get(chosenBread);
            if (Concealed(r))
            {
                Panel(DialogW,U(168));
                Title("숨은 레시피");
                Symbol(Leaf,art.Tool("star"),0,FirstY-U(40),U(64));
                Line(r.Hint,FirstY-U(100));
                Line("이대로 담아 반죽대에서 섞어 보세요.",FirstY-U(140),Theme.body);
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
            Panel(GridW,known ? U(196)+Row : U(212));
            float squeeze=known ? Mathf.Max(0,U(192)-(FirstY-FooterY-Row-Mathf.Max(Touch,Theme.tabHeight)*.5f)) : 0;
            Title(r.Name);
            // A single start line for the recipe and the cost. Reserve a
            // square at the leading edge for the actual bread, not a second
            // heading icon in the open centre of the ingredient row.
            float lift=known && Store.Continuous ? U(BakeryTheme.Grid) : 0;
            float depth=U(BakeryTheme.FeatureArt)-squeeze-lift;
            float diameter=Mathf.Min(U(BakeryTheme.StandaloneLabel),depth-U(BakeryTheme.Tight));
            float left=-Inner*.5f+U(BakeryTheme.ReadingInset);
            Draw(Leaf,art.RecipePicture(r.Id),left+diameter*.5f,FirstY-depth*.5f,diameter,diameter);
            left+=diameter+U(Theme.padding);
            float item=Mathf.Min(U(BakeryTheme.Loaf),depth*.5f);
            float x=left+item*.5f, ingredients=FirstY-depth*.28f;
            for (int i=0;i<3;i++)
            {
                int n=ShopRun.Measure(r.Ingredients,(Ingredient)i);
                if (n==0) continue;
                Draw(Leaf,supplies[i].sprite,x,ingredients,item,item);
                Label(Leaf,n+"개",Theme.smallButton,x+item*.5f+U(BakeryTheme.KeyArt),ingredients,
                    U(BakeryTheme.Loaf),TextRow,TextAnchor.MiddleLeft);
                x+=U(BakeryTheme.Navigation);
            }
            string when=Store.PreviewTomorrow ? "내일 " : "";
            var lesson=known ? default : Store.EstimateLesson(r);
            int cost=known ? Store.ForecastCost(r) : lesson.Ingredients;
            string stats=known ?
                $"{when}원가 {cost}   ·   개당 {Signed(Store.Price(r.Id)-cost)}   ·   굽기 {Store.Seconds(r)}초" :
                $"기본가 {lesson.Price} · {when}원가 {cost} · 개당 {Signed(lesson.Margin)} · {Store.Seconds(r)}초";
            float details=Inner*.5f-left;
            Label(Leaf,stats,Theme.caption,left+details*.5f,FirstY-depth*.76f,details,TextRow,TextAnchor.MiddleLeft);
            if (!known)
            {
                bool idle=Store.CanManage && Store.Step==BakeStep.Empty;
                string why=!Store.CanManage ? "영업 준비 중에 배워요" : !idle ? "진열 후 배울 수 있어요" :
                    lesson.Shortfall>0 ? $"첫 빵 재료비로 {lesson.FirstBill}골드도 남겨 두세요." : null;
                string money=lesson.Shortfall>0 ? Count(lesson.Shortfall)+"골드 부족" :
                    lesson.Wages>0 ? "급여 후 "+Count(lesson.Available)+"골드" :
                    "배운 뒤 "+Count(lesson.Remaining)+"골드";
                Line($"보유 {Gold(Store.Cash)}골드 · {money}",FirstY-U(144));
                bool low=lesson.FirstBatchGap>0;
                string result=lesson.Pieces==0 ? "현재 원가로는 수업료를 회수하기 어려워요." :
                    $"이 가격에 {Count(lesson.Pieces)}개 팔면 수업료만큼 남아요.";
                string risk=$"첫 빵 재료비 {lesson.FirstBatchGap}골드 부족 · 수업료 회수 {Count(lesson.Pieces)}개";
                blockedNote=hintLine=Line(!idle ? why : low ? risk : result,FirstY-U(184));
                Payment("Learn",Count(lesson.Tuition)+"골드로 배우기",()=>
                {
                    if (!Store.Learn(r.Id)) return;
                    Post(Foley.Upgrade);
                    ShowPage(Page.Price);
                    PurchaseNotice("새 메뉴 · "+r.Name,r.UnlockCost);
                },primary:!low,blocked:why);
                return;
            }
            float readingY=FirstY-U(132)+squeeze+lift;
            if (Store.Continuous) PriceReading("이 빵",Forecast(r.Id),readingY,true);
            else Ribbon(Forecast(r.Id),readingY);
            float y=FooterY+Row;
            bool featured=Store.Featured.Id==r.Id;
            bool special=Store.Continuous && !Store.PreviewTomorrow && Store.SuggestSpecial==r.Id;
            bool active=special && Store.Special==r.Id;
            int percent=Store.PricePercent(r.Id);
            bool preset=percent==80 || percent==100 || percent==120;
            // The checked tab already gives the price. A custom slider
            // setting has no checked tab and needs its own amount.
            SignChoice signs=default;
            bool compareSign=active && Store.CompareSpecial(out signs);
            bool listed=Store.Listed(r.Id);
            string action=active ? "해제" : special ? "추천" : "교체";
            SignImpact impact=default;
            float changeY=FirstY-U(176)+squeeze+lift;
            if (!Store.Continuous) Line("판매가",changeY,Theme.caption);
            else if (compareSign) PriceReading("가게",$"{Name(signs.Previous)} 대신 추천 중 · 해제 전 비교해요",changeY);
            else if (listed && (special || !featured))
            {
                impact=Store.CompareSign(r.Id,special && !active);
                SignLine(changeY,action,special,featured,impact);
            }
            else PriceReading("안내",listed ? "다른 가격을 누르면 바로 바뀌어요" : "메뉴판에 올려야 새 주문이 들어와요",changeY);
            if (Store.Continuous && (!preset || special))
            {
                string note=!preset ? $"직접 설정 {Store.Price(r.Id)}골드" :
                    active ? "추천 중 · 팁 +1" : "추천 판매당 팁 1";
                float end=Inner*.5f-U(BakeryTheme.ReadingInset);
                float start=x-item*.5f-U(BakeryTheme.KeyArt);
                var detail=Label(Leaf,note,Theme.caption,(start+end)*.5f,ingredients,end-start,TextRow,
                    TextAnchor.MiddleRight);
                detail.color=Theme[Pigment.Cocoa600];
            }
            if (Store.Continuous) TopLink("Fine price","가격 비교",()=>ShowPage(Page.Tags));
            for(int i=-1;i<=1;i++)
            {
                int tier=i;
                bool on=percent==100+20*tier;
                int quote=BakeryBusiness.Quote(r.Id,tier);
                float height=Mathf.Max(Touch,Theme.tabHeight);
                var price=Key(Leaf,"Price "+tier,()=>
                {
                    if (on)
                    {
                        Toast("지금 판매가 · "+Gold(Store.Price(r.Id))+"골드");
                        return;
                    }
                    if (Store.Continuous)
                    {
                        ChangeTag(r.Id,100+20*tier);
                        return;
                    }
                    if (!Store.SetPrice(r.Id,tier)) return;
                    Post();
                    ShowPage(Page.Price);
                },StepX*i,y,CardW,height,Store.Continuous ? null : quote+"골드",PaperRole.Card);
                if (Store.Continuous) PriceBand(price,quote,Store.Estimate(r.Id,100+20*tier),height);
                else WithSymbol(price,art.Tool("coin"));
                Selected(price,on,true);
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
                if (Store.Continuous) Toast(SignResult(action,impact));
            },Store.Continuous ? 0 : -StepX/2,FooterY,CardW,ActionHeight,
                special ? active ? compareSign ? "추천 바꾸기" : "추천 해제" : "추천하기" : Store.PreviewTomorrow ?
                    featured ? "내일의 빵" : "내일의 빵으로" : featured ? "오늘의 빵" : "오늘의 빵으로");
            if (!listed) Disabled(sign,"영업 현황에서 메뉴판에 먼저 올려요");
            else if (!Store.CanManage || featured && !special)
                Disabled(sign,featured ? Store.PreviewTomorrow ? "내일 첫 손님이 찾을 빵이에요" : "오늘의 빵이에요" : "영업 준비 중에 골라요");
            if (sign.interactable && Store.Continuous)
                Surface(sign).Hint=compareSign ? "이전 빵으로 돌아가거나 추천만 내려요" :
                    special && !active ? "추천한 빵을 팔 때마다 팁 1골드" :
                    active ? "오늘의 빵은 두고 추천만 내려요" : "처음과 마지막 주문이 달라져요";
            WithSymbol(sign,art.Tool("star"));
            if (active) Surface(sign).Paint(Pigment.Mint500,true);
            var pin=Key(Leaf,"Pin recipe",()=>ChooseBread(r.Id),Store.Continuous ? StepX : StepX/2,
                FooterY,CardW,ActionHeight,run.CanReserve ? "다음 판 예약" : run.CanPrepare ? "재료 자동 담기" : "작업 중",PaperRole.Primary);
            WithSymbol(pin,art.IngredientPicture(Ingredient.Flour));
            if (!run.CanPrepare) Disabled(pin,"작업이 끝나면 담을 수 있어요");
        }

        void SignPage()
        {
            if (!Store.CompareSpecial(out var offer)) { ShowPage(Page.Price); return; }
            Panel(MenuW,U(280));
            Title("추천을 내리면?");
            int now=offer.Remove(true).Before;
            Line($"지금 · {Name(offer.Active)} 추천 · 예상 이익 {Count(now)}골드",
                FirstY-U(20),Theme.caption);
            float w=(Inner-Theme.cardGap)/2;
            void Option(int side,Bread bread,MenuEstimate forecast)
            {
                var impact=offer.Remove(side<0);
                string name=Name(bread);
                var card=Note(name,side*(w+Theme.cardGap)/2,FirstY-U(112),w,U(140)).transform;
                ComparisonLabel(card,art.RecipePicture(bread),name,w);
                string amount=Count(impact.After);
                string delta=impact.Difference==0 ? "유지" : Signed(impact.Difference);
                string value=$"이익 {amount}골드 ({delta})";
                float room=w-U(20);
                var label=Label(card,value,Theme.body,0,0,room,TextRow);
                if (!FitsLabel(label,value,Mathf.FloorToInt(room*scale)))
                    label.text=$"{amount}골드 ({delta})";
                string stock=offer.Automatic ? $"최대 {forecast.Covered}명 판매" :
                    forecast.Uncovered>0 ? $"{forecast.Uncovered}개 더 굽기" :
                    forecast.Buyers==0 ? "가격 확인" : "준비 완료";
                Label(card,$"수요 {forecast.Buyers}명 · {stock}",
                    Theme.caption,0,-U(40),room,TextRow);
            }
            Option(-1,offer.Previous,offer.Original);
            Option(1,offer.Active,offer.Plain);
            Ribbon((offer.Automatic ? "재고와 자동 보충 기준" : "모두 구울 때 기준")+" · 받은 주문은 유지해요.",
                FirstY-U(228));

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
                int gain=offer.Remove(restore).Difference;
                string outcome=gain==0 ? "유지" : Signed(gain)+"골드";
                Notify((restore ? Name(chosenBread)+" 복원" : "추천 해제")+" · 예상 이익 "+outcome);
            }
            Payment("Restore sign",Name(offer.Previous)+" 복원",()=>Choose(true),-1,false);
            Payment("Clear tip","추천만 해제",()=>Choose(false),1,false);
        }

        // Do not offer quantity buttons for a committed single loaf.
        // Looking at the price does not interrupt the ongoing trip.
        void CommissionPage()
        {
            var id=run.Commission;
            Panel(MenuW,3*TextRow);
            Title("치즈에게 맡긴 빵");
            BreadRow(id)($"{Name(id)} 한 개 · 진열까지 맡겼어요");
            string cost=Store.Step==BakeStep.Empty ? "반죽할 때 결제" : "결제 완료";
            Line($"재료비 {run.CommissionCost}골드 · {cost}",FirstY-1.5f*TextRow,Theme.body);
            Line("진열한 빵은 손님에게 직접 권해요.",FirstY-2.5f*TextRow,Theme.body);
            Footer("Take over","이어받기",()=>{ ShowPage(Page.Floor); ResumeByHand(); },-1,false);
            Footer("Keep baking","계속 맡기기",()=>ShowPage(Page.Floor),1);
        }

        void BatchSize()
        {
            if (run.Commission!=Bread.None) { CommissionPage(); return; }
            var shown=run.BatchOffer;
            var r=shown.Id!=Bread.None ? ShopMenu.Get(shown.Id) : run.Guide;
            int amount=shown.Count>0 ? shown.Count : shown.Blocked ? 0 : Store.Sample && r?.Id==Bread.Cheese ? 1 : Store.Portions;
            int space=Store.Space;
            float counts=Store.BatchLimit*Touch+(Store.BatchLimit-1)*Gap;
            var planned=run.Plan;
            bool inBowl=planned.flour+planned.milk+planned.egg>0;
            // Reserve the price line even for an invalid recipe. Fixing
            // a mix must not slide the next removal or the exit under a finger.
            float detail=inBowl ? 3*TextRow : 2*TextRow;
            Panel(Mathf.Max(GridW,counts+2*Theme.padding),Row+detail+2*Gap);
            int shortage=run.TrayShortfall;
            bool resize=shortage>0;
            Title(resize ? "구울 수량 줄이기" : Store.Automatic ? "직접 구울 수량과 재료비" : "구울 수량과 재료비");
            if (shown.MissingGold>0 && otherLoaf.Count==1)
            {
                SplitLink("Affordable loaf",Name(otherLoaf.Id),otherLoaf.Cost+"골드로",()=>OpenAlternative());
            }
            string correction=null;
            if (r==null)
            {
                correction=run.TryBowlFix(out var extra,out var bread) ?
                    $"{IngredientName(extra)} 하나를 빼면 {Name(bread)} 반죽이 돼요." :
                    Store.Trial?.Hint ?? "아래에서 재료를 빼고 다시 골라요.";
                Line(correction,FirstY-.5f*TextRow,Theme.body);
            }
            else if (resize)
                BreadRow(r.Id)($"{BowlName(r)} {amount}개 선택  ·  빈자리 {space}칸  ·  {Gold(Store.Cash)}골드 보유");
            else
                BreadRow(r.Id)($"{BowlName(r)}  ·  빈자리 {space}칸  ·  {Gold(Store.Cash)}골드 보유");
            float step=(Inner+Gap)/Store.BatchLimit;
            int available=0;
            // Quantity and its total are one decision. Give the whole
            // amount the same hit area, pressed state and check as the count.
            float option=ActionHeight+TextRow;
            float y=FirstY-TextRow-Gap-option/2;
            for(int i=1;i<=Store.BatchLimit;i++)
            {
                int n=i;
                float x=(n-(Store.BatchLimit+1)*.5f)*step;
                var count=Key(Leaf,"Quantity "+n,()=>
                {
                    if (!run.SelectPortions(shown,n))
                    {
                        ShowPage(Page.Portions);
                        Notify("수량과 재료비를 다시 확인해요");
                        return;
                    }
                    Post();
                    ShowPage(Page.Floor);
                    if (Store.Automatic && run.HoldingBowl && run.NextRecipe==Bread.None)
                        Notify(run.HeldPickup.Count>0 ? "직접 준비 · 재료 담기를 눌러요" : "직접 준비 · 다음 보충 대기");
                },x,y,step-Gap,option,null,PaperRole.Card);
                var face=Face(count);
                Caption(face,n+"개",Theme.button,.06f,r==null ? .1f : resize ? .65f : .50f,.94f,resize ? .95f : .90f);
                bool free=Store.Sample && r?.Id==Bread.Cheese && n==1;
                int cost=free || r==null ? 0 : Store.BatchCost(r,n);
                if (r==null || n>space || cost>Store.Cash)
                {
                    int need=cost-Store.Cash;
                    string reason=r==null ? correction : n>space ?
                        $"빈자리 {n-space}칸이 더 필요해요" : $"재료비 {need}골드가 더 필요해요";
                    Disabled(count,reason);
                    float size=U(BakeryTheme.Check);
                    float inset=size*.5f+U(BakeryTheme.Tight);
                    var mark=Symbol(face,Theme.padlock,0,0,size,Pigment.Cocoa600);
                    Place(mark.transform,1,1,-inset,-inset,size,size);
                }
                else
                {
                    available=n;
                    Selected(count,n==amount);
                }
                if (resize)
                {
                    Caption(face,Count(cost)+"골드",Theme.body,.04f,.34f,.96f,.65f);
                    int remainder=Store.Cash-cost;
                    string outcome=remainder<0 ? Count(-remainder)+"골드 부족" : Count(remainder)+"골드 남음";
                    Caption(face,outcome,Theme.caption,.04f,.04f,.96f,.34f);
                }
                else if (r!=null)
                    Caption(face,free ? "무료" : Count(cost)+"골드",Theme.body,.04f,.10f,.96f,.50f);
            }
            if (inBowl)
            {
                float w=(Inner-CardW-3*Gap)/3;
                if (resize)
                    blockedNote=Line($"{available}개까지 가능해요 · 아래 재료를 누르면 하나씩 빼요",
                        FooterY+ActionHeight/2+TextRow*.82f,Theme.caption);
                else Label(Leaf,"하나씩 빼기",Theme.body,-StepX/2,FooterY+ActionHeight/2+TextRow*.82f,CardW,TextRow);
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
                    Draw(Face(back),supplies[i].sprite,-w*.15f,0,U(40),U(40));
                    Caption(Face(back),n.ToString(),Theme.body,.48f,.1f,.88f,.9f);
                    if (n==0) Disabled(back,"이미 비었어요");
                }
                Key(Leaf,"Clear bowl",()=>
                {
                    run.Cancel();
                    Store.ReturnIngredients();
                    Post();
                    ShowPage(Page.Floor);
                    Notify("재료를 돌려놨어요");
                },StepX,FooterY,CardW,ActionHeight,"전부 빼기",PaperRole.Secondary);
            }
            else if (Store.Automatic && run.HoldingBowl && run.NextRecipe==Bread.None)
                Footer("Resume refill","자동 보충 계속",()=>
                {
                    if (!run.ReleaseBowl()) { ShowPage(Page.Portions); return; }
                    Post();
                    ShowPage(Page.Floor);
                    Notify("직접 준비를 풀었어요");
                },0,false);
            else if (run.NextRecipe!=Bread.None)
                Footer("Cancel reservation",Name(run.NextRecipe)+" 예약 취소",()=>
                {
                    run.CancelReservation();
                    Post();
                    ShowPage(Page.Floor);
                    Notify("다음 판 예약을 취소했어요");
                },0,false);
            else
            {
                string note;
                // Show a way back to play even if none of the cards can be picked.
                if (space==0)
                    note=Store.CanOpen ? "문을 열고 빵을 팔면 자리가 생겨요." :
                        "빵을 팔면 진열대에 자리가 생겨요.";
                else if (Store.Sample && r?.Id==Bread.Cheese)
                    note="밀가루 가게가 치즈빵 1개를 지원해요.";
                else if (r!=null && Store.BatchCost(r,1)>Store.Cash)
                    note=$"1개를 구우려면 {Store.BatchCost(r,1)-Store.Cash}골드가 더 필요해요.";
                else if (resize)
                    note=$"{available}개까지 구울 수 있어요 · 재료비는 반죽할 때 나가요.";
                else if (Store.Automatic && available>0 && available<amount)
                    note=available==space ? $"빈자리가 {space}칸이라 {available}개까지 구워요." :
                        $"재료비로 {available}개까지 가능해요 · {amount}개는 {Store.BatchCost(r,amount)-Store.Cash}골드 부족";
                else if (Store.Automatic && available>0)
                    note="수량을 고르면 다음 자동 보충이 기다려요.";
                else if (shown.Match>0)
                    note=$"예산 {shown.Limit}골드 · 판매가 {shown.UnitPrice}골드 · 직접 구울 수 있어요.";
                else if (shown.Suggested)
                    note=$"추천 {shown.Count}개 · 판매가 {shown.UnitPrice}골드 · 예상 구매 {shown.Buyers}명";
                else
                    note="재료비는 반죽할 때 한 번만 나가요.";
                blockedNote=Ribbon(note,FooterY);
            }
        }

        List<Bread> Menu()
        {
            var menu=new List<Bread>();
            foreach (var r in ShopMenu.All) if (Store.Known(r.Id)) menu.Add(r.Id);
            return menu;
        }

        void LedgerCard(Bread id,float x,float y,float width,float height,bool wide,bool finished)
        {
            var pick=Key(Leaf,"Details "+id,()=>Select(id),x,y,width,height,null,PaperRole.Card);
            var face=Face(pick);
            var sale=Store.SalesFor(id);
            // Centre the illustration and its two labels as a single group.
            // Reserve two rows below it regardless of the number of recipes.
            float pad=U(BakeryTheme.ReadingInset);
            float gap=U(BakeryTheme.Tight);
            float inner=width-2*pad;
            float shelf=-height*.5f+pad+TextRow*.5f;
            float volume=shelf+TextRow;
            float banner=height-2*pad-2*TextRow-gap;
            float middle=(height-banner)*.5f-pad;
            float size=U(wide ? BakeryTheme.FeatureArt : BakeryTheme.SectionArt);
            var name=Label(face,Name(id),Theme.body,0,0,inner,TextRow,TextAnchor.MiddleLeft);
            float words=Mathf.Max(U(BakeryTheme.StandaloneLabel),name.preferredWidth);
            float picture=Mathf.Min(size,banner,inner-gap-words);
            float mid=(picture+gap)*.5f;
            Draw(face,art.RecipePicture(id),-(words+gap)*.5f,middle,picture,picture);
            Position(name.transform,mid,middle+TextRow*.5f,words,TextRow);
            CoinLabel(face,Count(sale.Price),mid,middle-TextRow*.5f,words,U(Theme.body),
                Theme.smallButton,TextRow,true);

            string units=sale.Shipped==0 ? $"판매 {sale.Counter}개" :
                $"매장 {sale.Counter}   납품 {sale.Shipped}";
            Label(face,units,Theme.body,0,volume,inner,TextRow);
            // After the last checkout every demand is zero. Use receipts
            // instead, never today's tag multiplied by the number sold.
            string status=finished ? $"매출 {Count(sale.Receipts)}" : $"남은 주문 {sale.Orders}";
            Label(face,$"진열 {sale.Stock}   {status}",Theme.caption,0,shelf,inner,TextRow);
            Selected(pick,id==Store.Featured.Id);
        }

        void LedgerPage()
        {
            float note=Store.Transfer.active ? TextRow : 0;
            Panel(GridW,TextRow+U(244)+note);
            if (Store.HasLetter)
            {
                // Keep the ledger shortcut stable. A letter never intercepts a
                // trip to equipment or expansion, including after a reload.
                var post=HeaderKey("Open letter",null,()=>ShowPage(Page.Post),Touch,PaperRole.Icon);
                PrintTool(post,"편지",Theme.letter);
                Surface(post).Paint(Pigment.Mint500);
                Surface(post).Hint="단골 편지";
            }
            Title(Store.HasLetter || Store.Day>=100000 ? $"{Count(Store.Day)}일차 장부" : $"{Count(Store.Day)}일차 가게 장부");
            if (Store.Continuous) TopLink("Growth","확장",()=>ShowPage(Page.Growth));
            var list=Menu();
            if (offset>=list.Count) offset=0;
            int shown=Mathf.Min(3,list.Count-offset);
            // Profit is the result. Its components stay on the same baseline
            // and can never push it away when another employee is hired.
            float gutter=Theme.cardGap;
            float result=CardW;
            float stats=Inner-result-gutter;
            float top=FirstY-TextRow*.5f;
            int pending=Store.Guests-Store.Completed;
            string service=pending>0 ? $"손님 {pending}명 남음" :
                Store.Missed>0 ? $"놓친 손님 {Store.Missed}명" : "모두 구매";
            string cost=Store.Staff==0 ?
                $"{service}   매출 {Gold(Store.Sales)}   재료비 {Gold(Store.Materials)}" :
                $"매출 {Gold(Store.Sales)}   재료비 {Count(Store.Materials)}   급여 {Count(Store.Wages)}";
            Label(Leaf,(Store.Staff==0 ? "이익 " : "예상 이익 ")+Gold(Store.Profit)+"골드",
                Theme.body,(result-Inner)*.5f,top,result,TextRow,TextAnchor.MiddleLeft);
            Label(Leaf,cost,Theme.caption,(Inner-stats)*.5f,top,stats,TextRow,TextAnchor.MiddleRight);

            if (Store.Transfer.active)
                ReadingLine($"이전 매출 {Count(Store.Transfer.sales)} 포함   ·   빵별 기록은 이관 후부터예요.",
                    top-TextRow,Theme.caption);

            // Last pages can have just one or two loaves. Centre the
            // same cards as the first morning, keeping footer targets fixed.
            int columns=Mathf.Max(2,shown);
            float width=(Inner+gutter)/columns-gutter;
            float h=FirstY-TextRow-note-FooterY-ActionHeight*.5f-2*Gap;
            float y=FirstY-TextRow-note-Gap-h*.5f;
            for (int j=0;j<shown;j++)
            {
                Bread id=list[offset+j];
                float x=(j-(shown-1)*.5f)*(width+gutter);
                LedgerCard(id,x,y,width,h,columns==2,pending==0);
            }
            if (shown==0) ReadingLine("레시피 노트에서 판매할 빵을 골라요.",y);
            float action=list.Count>2 ? CardW : width;
            if (list.Count>3)
            {
                string turn=offset+3<list.Count ? "다음 빵" : "처음으로";
                Key(Leaf,"More loaves",()=>
                {
                    offset=offset+3<list.Count ? offset+3 : 0;
                    ShowPage(Page.Ledger);
                },-StepX,FooterY,action,ActionHeight,$"{turn}  {offset/3+1}/{(list.Count+2)/3}");
            }
            float right=list.Count==3 ? (action+gutter)*.5f : (Inner-action)*.5f;
            WithSymbol(Key(Leaf,"Ledger recipes",OpenBook,right-action-gutter,FooterY,action,ActionHeight,"레시피 노트"),art.Tool("book"));
            WithSymbol(Key(Leaf,"Equipment",()=>ShowPage(Page.Equipment),right,FooterY,action,ActionHeight,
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
            Panel(GridW,U(292)+Row,false);
            Title("가게 설비");
            Budget("");
            float h=U(216)+ActionHeight;
            for (int i=0;i<3;i++)
            {
                var item=(FitOut)i;
                var card=Note(UpgradeLabel(item),StepX*(i-1),FirstY-U(BakeryTheme.HeadingArt)-Gap-h/2,CardW,h);
                float y=h/2;
                Draw(card.transform,UpgradeArt(item),0,y-U(48),U(56),U(56));
                Label(card.transform,UpgradeLabel(item),Theme.body,0,y-U(100),CardW-24,TextRow);
                string detail=item==FitOut.Showcase && Store.Continuous ? ShelfSummary() : UpgradeEffect(item);
                Label(card.transform,detail,Theme.caption,0,y-U(136),CardW-24,TextRow);
                bool owned=Store.Owns(item);
                int cost=BakeryBusiness.UpgradePrice(item);
                if (owned) CoinLabel(card.transform,Count(cost),0,y-U(176),U(132),U(24),Theme.caption,TextRow);
                else QuoteCost(card.transform,cost,0,y-U(176),CardW-U(12));
                var change=Key(card.transform,"Improve "+item,()=>{ selection=item; ShowPage(Page.Upgrade); },
                    0,-y+ActionHeight/2+Theme.padding,CardW-2*Theme.padding,ActionHeight,owned ? "설치함" : "설치 보기");
                if (owned) Disabled(change,"이미 설치했어요");
            }
        }

        // Price and the balance after buying are in the same place whether
        // the player came from the ledger, expansion or the day's advice.
        void EstimateRow(Sprite item,int cost,bool pinned=false)
        {
            float h=U(BakeryTheme.StandaloneLabel);
            float gutter=U(BakeryTheme.ReadingInset), d=h-gutter, y=FirstY-h*.5f;
            float start=-Inner*.5f+gutter;
            Draw(Leaf,item,start+d*.5f,y,d,d);
            float width=Inner-3*gutter-d;
            float x=(d+gutter)*.5f;
            int after=Store.Cash-cost;
            var title=(pinned ? "내 목표   ·   " : "")+$"비용 {Count(cost)}골드";
            string result=after<0 ? $"{Count(-after)}골드 부족" : $"구매 후 {Count(after)}골드";
            // A wallet can hold nine digits plus the grouping separators.
            // Stack the amounts before shrinking or abbreviating a balance.
            if (page!=Page.Plan && LongTotal(Store.Cash))
            {
                Label(Leaf,title,Theme.button,x,y+TextRow,width,TextRow+U(BakeryTheme.Grid),TextAnchor.MiddleLeft);
                Label(Leaf,$"보유 {Gold(Store.Cash)}골드",Theme.caption,x,y,width,TextRow,TextAnchor.MiddleLeft);
                Label(Leaf,result,Theme.body,x,y-TextRow,width,TextRow+U(BakeryTheme.Grid),TextAnchor.MiddleLeft);
                return;
            }
            Label(Leaf,title,Theme.button,x,y+.5f*TextRow,width,TextRow,TextAnchor.MiddleLeft);
            string wallet=page==Page.Plan ? $"보유 {Gold(Store.Cash)}골드" :
                $"보유 {Gold(Store.Cash)}   ·   {result}";
            Label(Leaf,wallet,Theme.caption,x,y-.5f*TextRow,width,TextRow,TextAnchor.MiddleLeft);
        }

        void PurchasePage()
        {
            int cost=BakeryBusiness.UpgradePrice(selection);
            bool idle=Store.CanManage && Store.Step==BakeStep.Empty;
            string warning=idle ? IngredientWarning(selection) : null;
            bool shelf=selection==FitOut.Showcase && Store.Continuous;
            Panel(DialogW,U(!idle || warning!=null ? 204 : 152));
            Title(UpgradeLabel(selection)+" 바꾸기");
            if (shelf) ShelfLink();
            EstimateRow(UpgradeArt(selection),cost);
            blockedNote=ReadingLine(shelf ? ShelfImpact() : UpgradeEffect(selection),FirstY-U(124),shelf ? Theme.caption : Theme.body);
            if (!idle) blockedNote=ReadingLine("굽는 빵이 없을 때 바꿀 수 있어요.",FirstY-U(168));
            else if (warning!=null) Ribbon(warning,FirstY-U(172));
            Footer("Cancel","돌아가기",()=>ShowPage(Page.Equipment),-1,false);
            string blocked=!idle ? "먼저 진열을 마쳐 주세요" : cost>Store.Cash ? Count(cost-Store.Cash)+"골드 더 모아 주세요." : null;
            Payment("Buy equipment","설치하기",()=>
            {
                if (!Store.Improve(selection)) return;
                Purchased(selection);
                ShowPage(Page.Equipment);
                PurchaseNotice(UpgradeLabel(selection)+" 설치",cost);
            },1,blocked:blocked);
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
        CounterDialogue guestLine;

        static string SaleDetail(CounterRemainder sale)
        {
            string stock=sale.Stock==0 ? "품절" : Count(sale.Stock)+"개 남음";
            string buyers=sale.Buyers==0 ? "오늘 더 살 손님은 없어요" : "오늘 더 살 손님 "+Count(sale.Buyers)+"명";
            return Name(sale.Bread)+" 판매 후 "+stock+"\n"+buyers;
        }

        Coat counterCoat;
        void Buyer()
        {
            var choice=Store.Choices;
            var id=choice.Order;
            if (id==Bread.None) { ShowPage(Page.Floor); return; }
            float row=Mathf.Max(Touch,64);
            float w=Mathf.Min(.8f*width/scale,Safe.sizeDelta.x);
            float size=Mathf.Min(w*.6f,U(BakeryTheme.LessonAction));
            float room=Safe.sizeDelta.y-3*(row+Gap);
            float h=Mathf.Min(U(Theme.dialogueHeight),room);
            Place(Leaf,.5f,0,0,h/2,w,h);
            var exit=Close(Leaf,"Close page",BackPage);
            string state=choice.Stock==0 ? (Store.Reserved(id)>0 ? "준비 중" : "품절") :
                choice.Price>choice.Limit ? Count(choice.Price-choice.Limit)+"골드 초과" : "계산";
            float nameWidth=Mathf.Min(w-size-2*Gap,U(BakeryTheme.SoloAction));
            var tag=Sheet(Leaf,"Guest",PaperRole.Chip,nameWidth,U(48));
            Place(tag.transform,0,1,Theme.padding+nameWidth*.5f,U(8),nameWidth,U(48));
            Surface(tag).Paint(Pigment.Cheese400);
            var speaker=Caption(tag.transform,"손님 · "+state,Theme.body,.05f,.08f,.95f,.92f);
            float d=Mathf.Min(U(Theme.portrait),h-2*Theme.padding);
            var frame=Sheet(Leaf,"Portrait",PaperRole.Chip,d,d);
            Position(frame.transform,-w/2+Theme.padding+d/2,0,d,d);
            Draw(frame.transform,art.coats[(int)counterCoat],0,0,d*.89f,d*.89f);
            float start=2*Theme.padding+d;
            float end=w/2-Touch-2*Theme.padding;
            // Keep the order visible from the first character on every
            // screen. Use the final price line to pick the spacing once,
            // so the picture never moves as the guest speaks.
            float picture=U(BakeryTheme.HeadingArt);
            var loaf=Draw(Leaf,art.RecipePicture(id),end-picture*.5f,0,picture,picture,"Order picture");
            end-=picture+Gap;
            float textWidth=w/2+end-start;
            bool inspect=choice.Other!=Bread.None || choice.Stock>0 && choice.Deal==0 && !choice.WaitForClerk &&
                Store.CanTakePayment(choice.Sale);
            float center=end-textWidth*.5f;
            float foot=inspect ? U(BakeryTheme.Loaf) : 0;
            var speech=Label(Leaf,"",Theme.button,center,foot*.5f,textWidth,U(108),TextAnchor.MiddleLeft);
            Text guide=null;
            if (inspect)
            {
                guide=Label(Leaf,"꾹 누르면 판매 후 재고가 보여요",Theme.body,
                    center,-U(BakeryTheme.HeadingArt),textWidth,foot,TextAnchor.MiddleLeft);
                guide.color=Theme[Pigment.Cocoa600];
            }
            string budget="예산 "+Count(choice.Limit)+"골드";
            string price="판매가 "+Count(choice.Price)+"골드";
            string terms=budget+"   ·   "+price;
            if (!FitsLabel(speech,terms,Mathf.FloorToInt(textWidth*scale))) terms=budget+" · "+price;
            string line=Name(id)+" 주세요.\n"+terms;
            var talk=sheet.gameObject.AddComponent<CounterDialogue>();
            guestLine=talk;
            talk.Header(speaker,loaf,guide);
            talk.Hint(exit,"대화 닫기","주문은 그대로 두고\n주방으로 돌아가요");
            talk.Contact=contact;
            talk.PressSound=ClickSound;
            talk.Begin(speech,line,Theme.charactersPerSecond,BackPage);

            float y=h/2+Gap+row/2;
            void Changed()
            {
                ShowPage(Page.Floor);
                Notify("손님과 가격표를 다시 확인해요");
            }
            PaperButton Answer(string key,string label,UnityAction act,bool main=false)
            {
                var option=Key(Leaf,key,act,(w-size)*.5f,y,size,row,label,main ? PaperRole.Primary : PaperRole.Secondary);
                y+=row+Gap;
                return option;
            }
            // Centre the drawing and both lines as a group, on the same
            // left edge for both offers. Do not let a shorter action move
            // the drawing or make the amount look like another price tag.
            float icon=Mathf.Max(U(BakeryTheme.HeadingArt),BakeryTheme.LockPoints*pixelsPerPoint/scale);
            float gap=U(BakeryTheme.Related);
            float inset=U(BakeryTheme.ReadingInset);
            float labelWidth=Mathf.Min(size-icon-gap-2*inset,U(BakeryTheme.CardMeasure));
            void Loaf(Button option,Bread bread,int amount,string action)
            {
                var face=Face(option);
                var title=Caption(face,Name(bread)+" "+Count(amount)+"골드",Theme.button,0,.50f,1,.90f,TextAnchor.MiddleLeft);
                var detail=Caption(face,action,Theme.body,0,.10f,1,.50f,TextAnchor.MiddleLeft);
                float x=(icon+gap)*.5f;
                Position(title.transform,x,row*.2f,labelWidth,row*.4f);
                Position(detail.transform,x,-row*.2f,labelWidth,row*.4f);
                Draw(face,art.RecipePicture(bread),-(labelWidth+gap)*.5f,0,icon,icon,"Sale picture");
            }
            void OnSale(Button key,bool instead)
            {
                if (!Store.InspectSale(choice,instead,out var sale)) return;
                string title=(instead ? "대신 판매" : "판매")+" · "+Count(sale.Price)+"골드";
                talk.Hint(key,title,SaleDetail(sale),art.RecipePicture(sale.Bread));
            }
            var leave=Answer("Goodbye","손님 보내기",()=>
            {
                if (!Store.DeclineOrder(choice)) { Changed(); return; }
                Post(.84f);
                ShowPage(Page.Floor);
            });
            talk.Hint(leave,"손님 보내기","지금 손님은 떠나요\n진열한 빵은 그대로예요");
            leave.ProtectConfirmation(2*FingerRadius,()=>Notify("손님을 보내려면 다시 눌러요"));
            bool useStock=choice.Other!=Bread.None && batchQuote.MissingGold>0;
            if (choice.Other!=Bread.None)
            {
                var order=batchQuote;
                var display=shelfOffer;
                var offer=Answer("Offer",null,()=>
                {
                    bool sold=useStock ? display.Id==choice.Other && Store.StillWaiting(choice) &&
                        run.OfferFromShelf(order,display) : Store.OfferInstead(choice);
                    if (!sold)
                    {
                        Changed();
                        return;
                    }
                    gateRest=GateRest;
                    Post(Foley.Coins);
                    ShowPage(Page.Floor);
                },useStock);
                Loaf(offer,choice.Other,choice.OtherPrice,"대신 팔기");
                OnSale(offer,true);
                offer.ProtectConfirmation(2*FingerRadius,()=>Notify("대신 팔 빵과 가격을 확인해요"));
            }
            // Never promote an unaffordable batch above a sale from stock.
            if (useStock) return;
            if (choice.Stock>0 && !Store.CanTakePayment(choice.Sale))
            {
                var full=Answer("Till full","금고 가득 참",()=>{});
                Disabled(full,"금고가 가득 찼어요. 먼저 골드를 써요.");
            }
            else if (choice.Deal>0)
            {
                var compare=Answer("Compare discount",null,()=>
                {
                    if (Store.StillWaiting(choice)) ShowPage(Page.Deal);
                    else Changed();
                },true);
                Loaf(compare,id,choice.Deal,"할인 방법 비교");
                talk.Hint(compare,"할인 비교","할인 방법을 먼저 골라요\n아직 결제하지 않아요");
            }
            else if (choice.WaitForClerk)
                Answer("Wait for cashier","알바에게 계산 맡기기",()=>ShowPage(Page.Floor),true);
            else if (choice.Stock>0)
            {
                var sell=Answer("Match budget",null,()=>
                {
                    if (!Store.AcceptOrder(choice)) { Changed(); return; }
                    Post(Foley.Coins);
                    ShowPage(Page.Floor);
                },true);
                Loaf(sell,id,choice.Sale,choice.ChangeTag ? "가격표 바꿔 팔기" : "이대로 팔기");
                OnSale(sell,false);
                sell.ProtectConfirmation(2*FingerRadius,()=>Notify(choice.ChangeTag ? "바뀔 가격표를 확인해요" : "판매가를 확인해요"));
            }
            else if (run.Replacement!=Bread.None)
            {
                var follow=Answer("View substitute",null,()=>ShowPage(Page.Floor),true);
                Caption(Face(follow),Name(run.Replacement)+" 준비 중",Theme.button,.06f,.50f,.94f,.90f);
                Caption(Face(follow),"주방으로 돌아가기",Theme.body,.06f,.10f,.94f,.50f);
            }
            else if (run.CanAskMill && id==Bread.Cheese)
                Answer("Mill order","무료 재료로 치즈빵 반죽",AskMill,true);
            else if (batchQuote.Match>0 && batchQuote.MissingGold==0)
                Answer("Check budget","판매가와 예산 비교",CompareOrder,true);
            else if (otherLoaf.Count>0)
                Answer("Check other","다른 빵 보기",()=>OpenAlternative(),true);
            else if (run.Ticket!=TicketPrep.Missing && !batchQuote.Blocked)
                Answer("Continue order",FollowTicket(),ContinueTicket,true);
            else if (Store.Stranded!=Bread.None)
                Answer("Window pick","다음 손님에게 소개",Introduce,true);
            else if (batchQuote.MissingGold>0)
                Answer("Check costs","다른 레시피 보기",()=>ShowPage(Page.Prepare),true);
            else
            {
                var make=Answer("Make order",run.CanPrepare ? Name(id)+" 재료 담기" : "먼저 작업을 마쳐요",
                    ()=>ChooseBread(id),true);
                if (!run.CanPrepare) Disabled(make,"먼저 작업을 마쳐요");
                // Keep the primary manual response and any available
                // substitute. A dialogue never has more than three answers.
                if (choice.Other==Bread.None && run.CanRefillTicket)
                    Answer("Refill order","보충 목표 정하기",TicketGoal);
            }
        }

        static string Signed(long n) => n>0 ? "+"+Count(n) : Count(n);
        void Receipt()
        {
            Panel(DialogW,U(240));
            Title(Count(Store.Day)+"일차 영업 마감");
            var highlight=Note("Net",0,FirstY-U(40),Inner,U(80));
            Symbol(highlight.transform,art.Tool("coin"),-Inner*.39f,0,U(40),Pigment.Cheese400);
            Caption(highlight.transform,"영업이익  "+Signed(Store.Profit)+"골드",Theme.button,.14f,0,.96f,1,
                TextAnchor.MiddleCenter,true);
            Line($"매출 {Count(Store.Sales)}   ·   재료비 {Count(Store.Materials)}   ·   설비와 배움 {Count(Store.Purchases)}",FirstY-U(116),Theme.caption);
            Line($"판매 {Store.UnitsSold}개   ·   놓친 손님 {Store.Missed}명   ·   단골 {Signed(Store.NextRegulars-Store.Regulars)}명",FirstY-U(156),Theme.caption);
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
            Panel(GridW,U(304));
            Title(Store.Transfer.active ? "이관 후 빵별 손익" : Count(Store.Day)+"일차 빵별 손익");
            var menu=Menu();
            menu.RemoveAll(id=>Store.Made(id)==0 && Store.Spent(id)==0);
            if (menu.Count==0)
            {
                Draw(Leaf,art.Tool("pose_idle"),0,FirstY-U(88),U(144),U(144),"Cheese");
                Line("아직 만든 빵이 없어요.",FirstY-U(192));
                Line("빵을 진열하면 판매 수량과 이익을 여기서 볼 수 있어요.",FirstY-U(236),Theme.body);
            }
            if (reportFrom>=menu.Count) reportFrom=0;
            int count=Math.Min(3,menu.Count-reportFrom);
            for(int i=0;i<count;i++)
            {
                var id=menu[reportFrom+i];
                var cell=Note("Balance "+id,(i-(count-1)*.5f)*StepX,FirstY-U(148),CardW,U(288));
                Draw(cell.transform,art.RecipePicture(id),0,U(100),U(56),U(56));
                void Detail(string words,float y,int size=BakeryTheme.CaptionText) =>
                    Label(cell.transform,words,size,0,U(y),CardW-Theme.padding,TextRow);
                Detail(Name(id),48,Theme.body);
                Detail($"판매 {Store.Sold(id)}/{Store.Made(id)}",12);
                Detail("매출 "+Count(Store.Revenue(id)),-24);
                Detail("원가 "+Count(Store.Spent(id)),-60);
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
                Draw(Leaf,picture,-Inner*.5f+U(24),y,U(32),U(32));
                Label(Leaf,words,Theme.body,U(32),y,Inner-U(60),TextRow,TextAnchor.MiddleLeft);
            }
            Tip(art.Tool("book"),0,"빵을 고르면 치즈가 재료를 담아요.");
            Tip(art.IngredientPicture(Ingredient.Flour),1,"더 담았다면 반죽대에서 빵을 골라요.");
            Tip(art.Tool("clock"),2,Store.Continuous ? "품절은 30초, 비싸면 14초 기다려요." :
                "빵을 진열하고 문을 열면 손님이 와요.");
            Tip(art.Tool("basket"),3,Store.Continuous ? "자동 보충을 켜면 치즈가 빵을 채워요." :
                "단골이 늘면 손님이 더 찾아와요.");
            WithSymbol(Footer("Read recipes","레시피 노트",OpenBook),art.Tool("book"));
        }
    }
}
