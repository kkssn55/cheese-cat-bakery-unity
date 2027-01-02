using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // The shop is the landing screen. Keep the centre free for actions: tap the prop,
    // or the matching ingredient on the lower rail. One pin points to the next stop.
    public sealed partial class ShopHud
    {
        ShopRun run;
        BakeryBusiness Store => run.Store;
        UnityAction persist, rush, audioSwitch, saveMusic;
        VillageMix mix;
        bool previewMusic;
        internal bool MusicWanted => StreetOpen || page==Page.Options && previewMusic;
        Action<float> chime;
        Action<Foley> foley;
        RectTransform service;
        BakeryText calendar, tillGold, projectName, projectNotice, guidance;
        Text recipeLabel, gateLabel, gateAmount, minutesLeft, ticketInfo, ticketExtra;
        BakeryText ticketDetail;
        PaperButton gate, ticket;
        Image pantryPad;
        Button manage;
        readonly PantryButton[] bins = new PantryButton[3];
        Image hotLoaf, nextMarker, timerPaper, timedFill, breadImage, timeIcon, timeTrack;
        float timeWidth;
        // What the guests waiting in line will ask for, held up in front of them.
        readonly Image[] cards = new Image[GuestLine.Places-1];
        readonly Image[] cardBreads = new Image[GuestLine.Places-1];
        readonly Image[] cardChecks = new Image[GuestLine.Places-1];
        readonly Image[] supplies = new Image[3];
        readonly Text[] ratios = new Text[3];
        readonly Image[] checks = new Image[3];
        bool quietBook, soundOn;
        float noticeLeft;

        int savedStep = -1, lastSecond = -1;
        WorkPlace direction;
        Text automationLabel, recipeTab;
        enum Page { Floor, Policy, Book, Portions, Ledger, Equipment, Price, Customer, Summary, Breakdown, Options,
            Tips, Upgrade, ReadOnly, Return, Mission, Growth, Contract, Team, Duties, Dispatch, Street, Transfer,
            Prepare, PickBread, Stroll, Advice, Plan, Tags, Schedule, Menu, Post, Window, Daily, Friends, Camera, Picture, Offers, Review, Supply, Introduce, Interiors, Fitting, Target, Pins, Investments, Reaction, Compare, CompareGoal, TicketGoal, ShelfGoal, Deal, Fair, Sign, Till, Alternative }
        Page page;
        Image sheet;
        public bool Blocked => page!=Page.Floor;
        Bread chosenBread;
        int offset;
        FitOut selection;
        Image tipPaper, goldCard, dateCard, balanceCoin;
        PantryButton recipeButton;
        Button optionsButton, journalButton;
        Image journalIcon, policyIcon;
        int shownGold=-1, targetGold;
        float countTime;
        int startGold;

        public void ConnectBakery(ShopRun owner,UnityAction save,Action<float> tone,Action<Foley> cue,UnityAction challenge,
            UnityAction back,UnityAction audio,VillageMix music,UnityAction rememberMusic)
        {
            run=owner;
            persist=save;
            rush=challenge;
            chime=tone;
            foley=cue;
            audioSwitch=audio;
            mix=music;
            saveMusic=rememberMusic;
            service=Layer("Storefront");
            var home=Key(welcome,"Return to bakery",back,0,0,U(176),ActionHeight,"가게로");
            Place(home.transform,1,0,-U(176)*.5f,ActionHeight/2,U(176),ActionHeight);

            Button calendarTab=Key(service,"Calendar",()=>ShowPage(Store.Continuous ? Page.Advice : Page.Ledger),0,0,0,0,null,PaperRole.Secondary,true);
            dateCard=calendarTab.GetComponent<Image>();
            Surface(calendarTab).Hint="다음 투자와 손님 대기";
            goldCard=Sheet(service,"Balance",PaperRole.Chip,0,0,true);
            calendar=Caption(Face(calendarTab),"",Theme.smallButton,.05f,.48f,.95f,.95f);
            projectNotice=Caption(Face(calendarTab),"",Theme.caption,.04f,.35f,.96f,.65f);
            projectNotice.gameObject.SetActive(false);
            projectName=Caption(Face(calendarTab),"",Theme.caption,.06f,.05f,.94f,.52f);
            balanceCoin=Symbol(goldCard.transform,art.Tool("coin"),0,0,U(36),Pigment.Cheese400);
            tillGold=Caption(goldCard.transform,"",Theme.smallButton,.29f,.47f,.93f,.95f);
            rate=Caption(goldCard.transform,"",Theme.caption,.26f,.05f,.935f,.51f);
            tipPaper=Sheet(service,"Task",PaperRole.Card,0,0,true);
            guidance=Caption(tipPaper.transform,"",Theme.body,.04f,.04f,.96f,.96f);
            manage=ShopTool("Ledger",()=>ShowPage(Store.Continuous ? Page.Policy : Page.Equipment),
                "직접 운영","자동 보충과 메뉴 설정",art.Tool("oven"),out policyIcon);
            automationLabel=manage.GetComponentInChildren<Text>(true);
            journalButton=ShopTool("Day",()=>ShowPage(Page.Ledger),"장부","오늘 장부",art.Tool("book"),out journalIcon);
            optionsButton=ShopTool("Options",()=>ShowPage(Page.Options),"설정","가게 설정",art.Tool("gear"),out _);
            AddMissionButton();
            AddVillageButton();

            for (int i=0;i<cards.Length;i++)
            {
                cards[i]=Sheet(service,"Next order "+(i+1),PaperRole.Card,CardWidth,CardHeight);
                cardBreads[i]=Draw(cards[i].transform,art.RecipePicture(Bread.Cheese),0,0,U(44),U(36));
                cardChecks[i]=Symbol(cards[i].transform,art.Tool("check"),U(20),U(12),U(24),Pigment.Mint500);
                cards[i].gameObject.SetActive(false);
            }
            // One thumb target for one tray. The recipe sheet also has
            // an explicit route to the same quantity / commission page.
            pantryPad=Tray("Ingredients");
            recipeButton=ButtonOn<PantryButton>(service,"Recipes",PaperRole.Secondary,()=>ShowPage(Page.Prepare),true);
            recipeButton.Measure=()=>ShowPage(Page.Portions);
            var order=Face(recipeButton);
            breadImage=Draw(order,art.RecipePicture(Bread.Cheese),0,0,1,1);
            recipeTab=Caption(order,"",Theme.caption,.32f,.50f,.94f,.86f);
            recipeTab.color=Theme[Pigment.Cocoa600];
            recipeLabel=Caption(order,"",Theme.smallButton,.32f,.14f,.94f,.50f);
            recipeLabel.name="Bread name";
            for(int k=0; k<3; k++)
            {
                var item=(WorkPlace)(k+1);
                var tap=ButtonOn<PantryButton>(service,"Bin "+item,PaperRole.Secondary,()=>Order(item),true);
                TrayKey(tap);
                tap.Measure=()=>Order(item,true);
                bins[k]=tap;
                var target=Face(tap);
                supplies[k]=Draw(target,art.IngredientPicture((Ingredient)k),0,0,1,1);
                ratios[k]=Label(target,"",Theme.smallButton,0,0,1,1);
                checks[k]=Symbol(target,art.Tool("check"),0,0,U(24),Pigment.Mint500);
            }
            gate=Key(service,"Shop door",DoorAction,0,0,0,0,null,PaperRole.Primary,true);
            gateLabel=Caption(Face(gate),"",Theme.button,.035f,.1f,.965f,.9f,TextAnchor.MiddleCenter,true);
            gateAmount=Caption(Face(gate),"",Theme.body,.05f,.055f,.95f,.50f);
            gateAmount.name="Payment";
            gateAmount.gameObject.SetActive(false);
            nextMarker=Picture(service,"Next stop",art.Tool("star"));
            nextMarker.material=stock.Print(2,Pigment.Cheese400);
            timerPaper=Sheet(service,"Baking",PaperRole.Card,0,0,true);
            timeIcon=Symbol(timerPaper.transform,art.Tool("clock"),0,0,U(36));
            timeTrack=Gauge(timerPaper.transform,"Oven track",-U(12),0,U(112),Theme.gaugeHeight,Pigment.Cream200);
            timedFill=Gauge(timeTrack.transform,"Bread rising",0,0,U(112),Theme.gaugeHeight,Pigment.Cheese400);
            minutesLeft=Label(timerPaper.transform,"",Theme.smallButton,U(80),0,U(64),U(40));
            ticket=Key(service,"Order",TicketPage,0,0,0,0,null,PaperRole.Card,true);
            hotLoaf=Draw(Face(ticket),art.RecipePicture(Bread.Cheese),-U(96),0,U(48),U(48));
            ticketInfo=Caption(Face(ticket),"",Theme.smallButton,.22f,.07f,.97f,.93f);
            ticketDetail=Caption(Face(ticket),"",Theme.caption,.05f,.06f,.95f,.5f);
            ticketDetail.name="Order detail";
            ticketDetail.gameObject.SetActive(false);
            ticketExtra=Caption(Face(ticket),"",Theme.caption,.39f,.62f,.93f,.96f);
            ticketExtra.name="Order note";
            ticketExtra.gameObject.SetActive(false);
            BuildTrade();
            FitBench();
        }

        // All four edge shortcuts print the same way. The picture and
        // caption share the moving face and stay aligned when Fit resizes it.
        Button ShopTool(string id,UnityAction action,string label,string hint,Sprite sprite,out Image icon)
        {
            var key=Key(service,id,action,0,0,Touch,Touch,null,PaperRole.Icon,true);
            Surface(key).Hint=hint;
            icon=PrintTool(key,label,sprite);
            return key;
        }

        Image PrintTool(Button key,string label,Sprite sprite)
        {
            var face=Face(key);
            var icon=Picture(face,"Tool",sprite);
            var box=icon.rectTransform;
            box.anchorMin=new Vector2(.23f,.46f);
            box.anchorMax=new Vector2(.77f,.94f);
            box.offsetMin=box.offsetMax=Vector2.zero;
            Caption(face,label,Theme.caption,.04f,.02f,.96f,.46f);
            return icon;
        }

        static void TrayKey(Button key)
        {
            var skin=Surface(key);
            skin.edge=Pigment.Cream200;
            skin.Paint(Pigment.Cream50);
            skin.Style(atEdge:true,noShadow:true);
        }

        Image Tray(string name)
        {
            var pad=Sheet(service,name,PaperRole.Card,1,1,true);
            var skin=Surface(pad);
            skin.edge=Pigment.Cocoa300;
            skin.Paint(Pigment.Cream200);
            skin.Style(atEdge:true);
            return pad;
        }

        bool shortRequest, foldedTicket, ticketColumn;
        int ticketNamePixels, ticketTimePixels;
        float ticketInset;
        // The tools on the right and left line up vertically at all widths.
        // The old day has no arrange key, so its ledger can use that space.
        float ToolLane => IconSize+Gap;
        float TicketTop => Mathf.Max(IconSize,U(68))+Gap;
        float TicketHeight => Mathf.Max(Touch,U(72));
        internal Rect BenchArea => Rect.MinMaxRect(last.xMin,last.yMin+ActionHeight*scale,
            last.xMax,last.yMax-IconSize*scale);
        internal Vector2 SlipSpace => new Vector2((Touch+Gap+ToolLane)*scale,
            (TicketTop+TicketHeight-IconSize)*scale);
        void FitBench()
        {
            float top=IconSize;
            float tile=Touch;
            float h=ActionHeight;
            float space=Safe.sizeDelta.x;
            float right=ToolLane;
            // Leave space for a goal and three digits inside the round
            // corners. Keep the money and recipe cues fixed for every plan.
            // Keep the status on one line, even where the text floor
            // outgrows a 64-unit desktop icon. Do not stretch the artwork.
            float autoWidth=Mathf.Max(top,U(BakeryTheme.FeatureArt));
            float left=space-right-autoWidth-3*Gap;
            float point=pixelsPerPoint/scale;
            float minimum=(height/pixelsPerPoint<=Acceptance.CompactHeight ? 92 : 128)*point;
            // Reserve enough width for two long numbers without moving
            // targets as the balance or day changes during a shift.
            float valueWidth=BakeryTheme.StandaloneLabel*point;
            float gold=Mathf.Min(U(200),left*.34f);
            float date=Mathf.Min(U(232),left*.33f);
            float task=left-date-gold;
            if (left<3*U(172))
            {
                float status=Mathf.Min(left*.34f,U(164));
                task=Mathf.Clamp(left-U(344),status,U(172));
                gold=(left-task)*.5f+U(BakeryTheme.Grid);
                date=left-task-gold;
            }
            if (task<minimum || Mathf.Min(gold,date)<valueWidth)
            {
                task=Mathf.Clamp(task,minimum,left-2*valueWidth);
                gold=date=(left-task)*.5f;
            }
            narrowCue=task<U(296) || Mathf.Min(task,U(344))*scale<192*pixelsPerPoint;
            savedStep=-1;
            // Keep balance, daily project and task on a common baseline.
            float pill=Mathf.Max(Touch,U(56));
            // The wallet is always a capsule. Instructions and both oven
            // rows use the same reading card, even when the copy wraps.
            Place(goldCard.transform,0,1,gold/2,-top/2,gold,pill);
            FitBalance();
            Place(dateCard.transform,0,1,gold+Gap+date/2,-top/2,date,top);
            FitCalendar();
            float taskW=Mathf.Min(task,U(344));
            // Balance the space between the wallet group and the two
            // tools. A shorter timer keeps the same centre as the task.
            float centre=date+gold+2*Gap+.5f*task;
            Place(tipPaper.transform,0,1,centre,-top/2,taskW,pill);
            float clock=Mathf.Min(task,Mathf.Max(U(280),minimum));
            // A narrow oven timer still has its clock. Share the space
            // between the gauge and its margins, never hide the icon.
            bool shortTimer=clock<U(204);
            float clockIcon=U(shortTimer ? BakeryTheme.Line : BakeryTheme.Line+BakeryTheme.Tight);
            float padding=U(shortTimer ? BakeryTheme.Tight : BakeryTheme.ReadingInset), count=U(60);
            Place(timerPaper.transform,0,1,centre,-top/2,clock,pill);
            Position(timeIcon.transform,-clock/2+padding+clockIcon*.43f,0,U(BakeryTheme.KeyArt),U(BakeryTheme.KeyArt));
            timeWidth=clock-2*padding-clockIcon-count;
            Position(timeTrack.transform,(clockIcon-count)/2,0,timeWidth,Theme.gaugeHeight);
            Position(minutesLeft.transform,(clock-count)/2-padding,0,count,U(40));
            Place(optionsButton.transform,1,1,-top/2,-top/2,top,top);
            FitJournal();
            Place(manage.transform,1,1,-right-autoWidth/2,-top/2,autoWidth,top);
            var icon=policyIcon.rectTransform;
            var reference=journalIcon.rectTransform;
            icon.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                top*(reference.anchorMax.x-reference.anchorMin.x));
            Place(village.transform,0,0,top/2,h+Gap+top/2,top,top);
            FitMissionButton();

            // Keep the three scoops and the action key in their old lanes.
            // Give the loaf the rest of the former two keys including their gap.
            float bin=Mathf.Max(tile,U(92)), action=Mathf.Max(U(180),88*point);
            float recipe=Mathf.Max(U(BakeryTheme.CardMeasure),BakeryTheme.Navigation*point);
            float room=space-4*Gap-3*bin;
            if (room<action+recipe)
            {
                action=Mathf.Clamp(room-recipe,tile,action);
                recipe=room-action;
            }
            float loaf=Mathf.Min(U(BakeryTheme.Loaf),recipe*.24f);
            Position(breadImage.transform,-recipe*.33f,0,loaf,loaf);
            float tab=U(BakeryTheme.Grid);
            float groupGap=Mathf.Min(U(BakeryTheme.Related),Mathf.Max(0,(room-action-recipe)*.5f));
            float cursor=0;
            void PlaceTray(Image pad,float w)
            {
                Place(pad.transform,1,0,-cursor-w*.5f,h*.5f,w+2*tab,h+2*tab);
            }
            void PlaceKey(Button key,float w)
            {
                Place(key.transform,1,0,-cursor-w*.5f,h*.5f,w,h);
                cursor+=w+Gap;
            }
            PlaceKey(gate,action);
            cursor+=groupGap;
            PlaceTray(pantryPad,bin*3+2*Gap);
            for (int i=2;i>=0;i--)
            {
                PlaceKey(bins[i],bin);
                Position(supplies[i].transform,0,h*.205f,U(32),h*.4f);
                Position(ratios[i].transform,0,-h*.215f,bin*.86f,h*.398f);
                Position(checks[i].transform,bin*.318f,h*.26f,U(24),U(24));
            }
            cursor+=groupGap;
            PlaceKey(recipeButton,recipe);
            Place(editTables.transform,1,0,-top/2,h+Gap+top/2,top,top);
            FitOvenStatus();
            WriteOvenStatus();
        }

        // A manual day has no room-arrangement key. Use its place for
        // the book so the customer slip can sit clear of the oven.
        void FitJournal()
        {
            float top=IconSize;
            if (Store.Continuous) Place(journalButton.transform,1,1,-top/2,-TicketTop-top/2,top,top);
            else Place(journalButton.transform,1,0,-top/2,ActionHeight+Gap+top/2,top,top);
        }

        // Keep the text inside the curved ends without shrinking the hit box.
        // A long date can include two separators and still has to fit above
        // the project name. Tabular digits keep an even advance within a row.
        void FitCalendar()
        {
            FitProject();
            var size=dateCard.rectTransform.rect.size;
            bool longDate=calendar.text.Length>=9;
            bool threeRows=projectNotice.gameObject.activeSelf;
            int caption=Type(Theme.caption);
            calendar.resizeTextMaxSize=threeRows ? calendar.resizeTextMinSize :
                Mathf.Max(calendar.resizeTextMinSize,longDate ? caption : Type(Theme.smallButton));
            projectNotice.resizeTextMaxSize=projectNotice.resizeTextMinSize;
            projectName.resizeTextMaxSize=threeRows ? projectName.resizeTextMinSize :
                Mathf.Max(projectName.resizeTextMinSize,caption);
            calendar.Tracking=longDate ? BakeryTheme.CompactTracking : 0;
            projectName.Tracking=projectNotice.Tracking=size.x<U(188) ? BakeryTheme.CompactTracking : 0;
        }

        // Leave the clock and calendar fixed as the total grows.
        // Six or more digits need a line of their own at 56 pt touch size.
        void FitBalance()
        {
            bool large=LongTotal(shownGold);
            var size=goldCard.rectTransform.rect.size;
            // Centre the coin and the amount together on phones. Leave one
            // stable slot per digit on the top row as the counter ticks.
            bool stacked=size.x<2*size.y;
            // Size the whole number, including separators, in tabular slots.
            // Leave one spare digit at each rounded end. Re-evaluate on
            // shrink as well as growth so a small balance is prominent again.
            float slotPixels=BakeryText.DigitWidth(BakeryTheme.BodyPoints*pixelsPerPoint);
            bool compact=large && (tillGold.text.Length+2)*slotPixels>size.x*scale;
            int points=compact ? BakeryTheme.LabelPoints : BakeryTheme.BodyPoints;
            int floor=PointSize(points);
            tillGold.MinimumPoints=points;
            tillGold.fontSize=Mathf.Max(floor,Type(large ? Theme.caption : Theme.body));
            tillGold.resizeTextMinSize=floor;
            if (lastRate!=int.MinValue) rate.text="분당 "+Signed(lastRate);
            float gap=U(BakeryTheme.Tight);
            const float lineOffset=.18f;
            float d=large || stacked ? U(BakeryTheme.KeyArt) : U(BakeryTheme.Line);
            // When the rate owns the coin, keep its top below the centre
            // line even in a wide, shallow capsule on a desktop or tablet.
            if (large) d=Mathf.Min(d,2*lineOffset*size.y);
            float pad=U(BakeryTheme.ReadingInset);
            float right=.96f;
            if (stacked)
            {
                float slot=BakeryText.DigitWidth(tillGold.resizeTextMinSize*scale)/scale;
                float print=large ? rate.preferredWidth+gap : Mathf.Max(2,tillGold.text.Length)*slot;
                pad=Mathf.Max(gap,(size.x-d-gap-print)*.5f);
                right=1-pad/size.x;
            }
            float coinY=(large ? -lineOffset : stacked ? lineOffset : 0)*size.y;
            Position(balanceCoin.transform,(d-size.x)*.5f+pad,coinY,d,d);
            float afterIcon=(d+pad+gap)/size.x;
            FitTotal(tillGold,large ? .02f : afterIcon,large);
            tillGold.rectTransform.anchorMax=new Vector2(large ? .98f : right,stacked ? .90f : .95f);
            rate.rectTransform.anchorMin=new Vector2(stacked && !large ? .04f : afterIcon,stacked ? .10f : .06f);
            rate.rectTransform.anchorMax=new Vector2(stacked && !large ? .96f : right,.54f);
            tillGold.Tracking=stacked ? -.04f : 0;
        }

        void ShowBalance(int amount)
        {
            int digits=tillGold.text.Length;
            tillGold.text=Count(shownGold=amount);
            if (digits!=tillGold.text.Length) FitBalance();
        }

        // A receipt or investment quote is a snapshot of spendable gold.
        // Let the coin keep flying, but do not show a halfway balance next
        // to a live quote, even if the player pressed during the count-up.
        bool ReadingQuote(PaperSurface owner) => owner &&
            ((dateCard && dateCard.gameObject==owner.gameObject) || (ticket && ticket.gameObject==owner.gameObject));

        void SetBalance(int amount)
        {
            // A refill can immediately spend the proceeds of a sale.
            // Show the spendable balance while choosing or pricing that tray.
            // Elsewhere the coin still counts up as it flies.
            if (shownGold<0 || amount<targetGold || heldPickup.Count>0 || batchQuote.ByHand || batchQuote.Blocked ||
                Store.Automatic && Store.Step==BakeStep.Empty ||
                ReadingQuote(hintOwner) || ReadingQuote(releasedHint))
            {
                targetGold=amount;
                if (shownGold!=amount) ShowBalance(amount);
                return;
            }
            if (amount==targetGold) return;
            startGold=shownGold;
            targetGold=amount;
            countTime=0;
        }

        void RollBalance(float dt)
        {
            if (shownGold<0 || shownGold==targetGold) return;
            countTime+=dt;
            float left=Mathf.Clamp01(1-countTime/.28f);
            int next=targetGold+Mathf.RoundToInt((startGold-targetGold)*left*left);
            if (next!=shownGold) ShowBalance(next);
        }

        public void MainStore(bool blockedSave)
        {
            quietBook=blockedSave;
            ResetTrade();
            SetBalance(Store.Cash);
            FitJournal();
            // One ledger entry in both modes. The legacy oven opens equipment
            // directly because this shop has no automation policy.
            Surface(manage).Hint=Store.Continuous ? "자동 보충과 메뉴 설정" : "진열대와 화덕 등 설비 바꾸기";
            // Keep the old passive date card
            // transparent to touches on the flour bin directly underneath.
            dateCard.raycastTarget=Store.Continuous;
            var date=Surface(dateCard);
            date.role=Store.Continuous ? PaperRole.Secondary : PaperRole.Card;
            date.edge=Store.Continuous ? Pigment.Cocoa300 : date.fill;
            date.Style(atEdge:true,noShadow:!Store.Continuous);
            noticeLeft=0;
            welcome.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
            ShowPage(quietBook ? Page.ReadOnly : Store.Transfer.notice ? Page.Transfer : Store.ReturnSlip.Pending ? Page.Return :
                Store.Hours==ShopHours.Closed ? Page.Summary : Page.Floor);
        }
        public void Challenge()
        {
            RemoveSheet();
            page=Page.Floor;
            service.gameObject.SetActive(false);
            Show(false);
        }

        public void Notify(string why)
        {
            Toast(why);
            noticeLeft=2f;
            savedStep=-1;
        }
        void Post(float tone = 1.22f)
        {
            savedStep=-1;
            chime(tone);
            persist();
        }
        void Post(Foley cue)
        {
            savedStep=-1;
            foley(cue);
            persist();
        }
        public void Order(WorkPlace target,bool measured=false)
        {
            if (Blocked) return;
            noticeLeft=0;
            if (target==WorkPlace.Display && Store.Step!=BakeStep.OnTray && run.Current!=WorkPlace.Oven)
            {
                if (Store.Customer==BuyerStep.Waiting) CustomerPage();
                else ShowPage(Page.Ledger);
                return;
            }
            // An ingredient key must not discard the commissioned route
            // when there is no editable bowl. The same screen as Batch
            // explains what is already paid and offers an explicit handoff.
            if (run.Commission!=Bread.None && ShopRun.Pantry(target))
            {
                ShowPage(Page.Portions);
                return;
            }
            if (target==WorkPlace.Board && Store.Step==BakeStep.Empty && run.Choices().Multiple)
            {
                ChooseBread(Bread.None);
                return;
            }
            if (target==WorkPlace.Board && Store.Step==BakeStep.Empty && run.Pending==0)
            {
                if (Store.Problem==BakeProblem.Full || Store.Problem==BakeProblem.Funds ||
                    Store.Trial!=null && run.Guide==null)
                {
                    ShowPage(Page.Portions);
                    return;
                }
                if (Store.Problem==BakeProblem.Locked) { Select(Store.MixResult.Id); return; }
            }
            // A jar tap uses the same loaf and ratios as the visible
            // recommendation. Browsing the recipes alone changes nothing.
            if (ShopRun.Pantry(target) ? run.PickIngredient(batchQuote,target,measured) : run.Queue(target))
                chime(1+run.Pending*.069f);
            else if (run.Notice!=null) Notify(run.Notice);
            savedStep=-1;
        }

        // After a deal the same button means something else at once. A second or late tap on the price
        // must not switch the refill off or open the ledger.
        const float GateRest=.6f;
        float gateRest;
        // Don't bind a press to text that changes every second. These are the
        // parts of the order that can change what a customer tap actually does.
        internal readonly struct TicketState
        {
            public readonly int Day, Guest, Deal;
            public readonly CounterBill Bill;
            readonly BuyerStep step;
            readonly Bread bread;

            public TicketState(BakeryBusiness store)
            {
                Day=store.Day;
                Guest=store.Completed;
                step=store.Customer;
                bread=store.Wanted;
                Deal=store.Deal;
                Bill=store.CurrentBill();
            }

            public bool SamePayment(TicketState other) =>
                Day==other.Day && Guest==other.Guest && bread==other.bread &&
                Bill.BreadPrice==other.Bill.BreadPrice && Bill.Drink==other.Bill.Drink &&
                Bill.Tips==other.Bill.Tips && Bill.Cost==other.Bill.Cost;

            public bool Matches(TicketState other) =>
                step==other.step && Deal==other.Deal && SamePayment(other);
        }

        internal TicketState Counter => new TicketState(Store);
        TicketState priorCounter;
        void TicketPage()
        {
            if (!priorCounter.Matches(Counter)) return;
            if (Store.CheckoutBranch>=0) ShowPage(Page.Dispatch);
            else CustomerPage();
        }
        // Only a direct trip to knead has a bill. Opening the recipe
        // picker, collecting ingredients and serving have their own terms.
        int KneadCharge(WorkPlace action) => action==WorkPlace.Board && !run.Choices().Multiple &&
            !Store.CanServe && Store.Problem==BakeProblem.None ? Store.Bill : -1;
        int kneadCost=-1;
        OpeningQuote batchQuote, otherLoaf, shelfOffer, heldPickup;
        bool batchOffer => batchQuote.Count>0;
        bool millOffer, narrowCue;
        int trayShortfall;

        void AskMill()
        {
            if (!run.AskMill(priorCounter.Day,priorCounter.Guest)) return;
            if (Blocked) ShowPage(Page.Floor);
            gateRest=GateRest;
            savedStep=-1;
            Post(Foley.Page);
            Notify("밀가루 가게에서 재료를 받았어요.");
        }

        void ResumeByHand()
        {
            if (shownCommission==Bread.None || shownCommission!=run.Commission) return;
            run.TakeOver();
            gateRest=GateRest;
            savedStep=-1;
            Post();
            Notify(Name(shownCommission)+(Store.Step==BakeStep.Empty ? " 이어받기 · 재료 유지" : " 이어받기 · 결제 완료"));
        }

        void DoorAction()
        {
            if (gateRest>0 || !priorCounter.Matches(Counter) || shownCommission!=run.Commission) return;
            if (shownCommission!=Bread.None)
            {
                ResumeByHand();
                return;
            }
            if (millOffer)
            {
                AskMill();
                return;
            }
            if (trayShortfall>0)
            {
                if (run.TrayShortfall!=trayShortfall) { savedStep=-1; return; }
                ShowPage(Page.Portions);
                return;
            }
            if (batchQuote.Blocked)
            {
                if (!batchQuote.Matches(run.BatchOffer)) { savedStep=-1; return; }
                if (shelfOffer.Count>0)
                {
                    if (!run.OfferFromShelf(batchQuote,shelfOffer)) { savedStep=-1; return; }
                    gateRest=GateRest;
                    Post(Foley.Coins);
                    return;
                }
                if (batchQuote.MissingGold==0) { CompareOrder(); return; }
                if (otherLoaf.Count>0)
                {
                    if (!otherLoaf.Matches(run.Alternative(batchQuote))) { savedStep=-1; return; }
                    OpenAlternative();
                    return;
                }
                // At the till, keep access to stock, the introduction
                // for the next guest and the option to turn a customer away.
            }
            if (heldPickup.Count>0)
            {
                if (!run.PickHeld(heldPickup)) { savedStep=-1; return; }
                HideNotice();
                gateRest=GateRest;
                Post();
                return;
            }
            if (batchOffer)
            {
                bool manual=batchQuote.ByHand;
                if (!run.StartFromOffer(batchQuote))
                {
                    savedStep=-1;
                    return;
                }
                gateRest=GateRest;
                Post();
                if (!manual) Notify("자동 보충 시작 · 위쪽 자동 운영에서 꺼요");
                return;
            }
            var action=ThumbAction();
            if (kneadCost!=KneadCharge(action) ||
                (kneadCost>=0 && (shownPlan!=Store.Target.Id || shownPortions!=Store.Portions)))
            {
                savedStep=-1;
                return;
            }
            if (HandOver()) return;
            if (action!=WorkPlace.Floor)
            {
                Order(action);
                if (kneadCost>=0 && run.Current==WorkPlace.Board) gateRest=GateRest;
                return;
            }
            if (Store.CanClose)
            {
                if (!Store.Close()) return;
                Post(1.56f);
                ShowPage(Page.Summary);
            }
            else if (Store.CanOpen)
            {
                if (!Store.Open()) return;
                noticeLeft=0;
                Post(1.6f);
            }
            else if (Store.Deal>0)
            {
                // One tap, or they leave. Their ticket still opens the other choices.
                int tag=Store.Price(Store.Wanted);
                if (Store.Haggle())
                {
                    gateRest=GateRest;
                    Post(Foley.Coins);
                    Notify($"이번만 할인 · 가격표 {tag}골드 유지");
                }
                else CustomerPage();
            }
            else if (run.Guide==null && Store.InBowl>0) ShowPage(Page.Portions);
            else if (Store.Customer==BuyerStep.Waiting) CustomerPage();
            else if (Store.InBowl>0 || ShopRun.Pantry(run.Current)) ShowPage(Page.Portions);
            // A second sale tap can land here if the clerk has already
            // finished. A changing service key never turns off the shop.
            else if (run.Pending>0 && !run.ManualRoute) ShowPage(Page.Policy);
            else if (run.Pending>0) { run.Cancel(); Notify("이동을 취소했어요"); }
            else ShowPage(Store.Continuous ? Page.Advice : Page.Ledger);
        }

        static string Gold(int value) => Count(value);
        static string Name(Bread id) => ShopMenu.Get(id).Name;
        bool Concealed(Recipe r) => r.Hidden && !Store.Known(r.Id);
        string BowlName(Recipe r) => Concealed(r) ? "숨은 조합" : r.Name;
        static string IngredientName(Ingredient kind) => kind==Ingredient.Flour ? "밀가루" :
            kind==Ingredient.Milk ? "우유" : "달걀";

        WorkPlace ThumbAction()
        {
            if (run.Pending!=0 || Store.CanClose || Store.Customer==BuyerStep.Waiting && Store.Stock(Store.Wanted)>0)
                return WorkPlace.Floor;
            if (Store.Step==BakeStep.Ready || Store.Step==BakeStep.Dough) return WorkPlace.Oven;
            if (Store.Step==BakeStep.OnTray) return WorkPlace.Display;
            if (Store.Step==BakeStep.Empty && run.Choices().Multiple) return WorkPlace.Board;
            return Store.Problem==BakeProblem.None && direction==WorkPlace.Board ? WorkPlace.Board : WorkPlace.Floor;
        }

        // A narrow phone has room for two short lines. Split at a phrase
        // boundary so a recipe, quantity or price stays together.
        string TaskText(string first,string second,string separator=" ") =>
            first+(narrowCue ? "\n" : separator)+second;

        string RefillCue()
        {
            if (heldPickup.Count>0) return TaskText(Name(heldPickup.Id)+" "+heldPickup.Count+"개",
                $"재료비 {heldPickup.Cost}골드"," · ");
            if (run.HoldingBowl) return TaskText("보충 대기","수량 확인"," · ");
            var next=Store.Refill();
            if (next.Count>0) return TaskText(Name(next.Id),"자동 "+next.Count+"개"," · ");
            if (Store.Stranded!=Bread.None) return TaskText(Name(Store.Stranded),narrowCue ? "손님 소개" : "다음 손님 소개"," · ");
            if (next.Problem==BakeProblem.Full) return TaskText("진열 공간","대기");
            if (next.Problem==BakeProblem.Funds) return "재료비 부족";
            if (Store.Wanted!=Bread.None && Store.Reserved(Store.Wanted)==0 && Store.Goal(Store.Wanted)==0)
                return TaskText(Name(Store.Wanted),"목표 0개");
            return TaskText("목표 충족","판매 대기"," · ");
        }

        bool priorManual, priorAuto, priorHold, priorMix;
        Bread shownPlan, shownCommission, shownReplacement;
        int shownPortions;
        int priorWait, priorQueue;
        // The yellow key can serve without taking a step. Never direct
        // the same free hand to the flour instead. A real route, reserved
        // recipe, occupied tray or oven keeps its own instruction.
        bool AtTill => (Store.CanServe || Store.Deal>0) && Store.Step==BakeStep.Empty &&
            Store.InBowl==0 && Store.Trial==null && run.NextRecipe==Bread.None &&
            !run.ManualRoute && !run.HoldingBowl &&
            Store.SideBatch.Empty && Store.Delivery.Empty && Store.PreviousBatches==0;

        string Cue(OpeningQuote first)
        {
            if (Arranging) return TaskText("탁자를","끌어요");
            if (shownCommission!=Bread.None)
            {
                string step=Store.Step==BakeStep.Empty ? run.Current==WorkPlace.Board ? "반죽하러 가요" : "재료 담는 중" :
                    Store.Step==BakeStep.Kneading ? "반죽 중" : Store.Step==BakeStep.Dough ? "화덕으로" :
                    Store.Step==BakeStep.InOven ? "굽는 중" : Store.Step==BakeStep.Ready ? "꺼내는 중" : "진열 중";
                return TaskText(Name(shownCommission),step," · ");
            }
            if (trayShortfall>0) return TaskText($"선택 {Store.Portions}개",$"{trayShortfall}골드 부족"," · ");
            if (millOffer) return TaskText("재료비 부족",narrowCue ? "치즈빵 지원" : "치즈빵 1개 지원"," · ");
            if (first.Count>0)
            {
                if (first.ByHand)
                {
                    // The tray always shows the name and count in the same
                    // two keys. Explain the suggested amount here, near its cost.
                    string label=first.Suggested ? $"예상 구매 {first.Buyers}명" : $"{Name(first.Id)} {first.Count}개";
                    string cost=$"재료비 {first.Cost}골드";
                    int room=Mathf.FloorToInt((guidance.rectTransform.rect.width-2*U(BakeryTheme.Grid))*scale);
                    if (first.Suggested && !FitsLabel(guidance,label,room))
                        label=$"수요 {first.Buyers}명";
                    if (!FitsLabel(guidance,cost,room)) cost=$"한 판 {first.Cost}골드";
                    string together=TaskText(label,cost," · ");
                    return !narrowCue && !FitsLabel(guidance,together,room) ? label+"\n"+cost : together;
                }
                return TaskText($"{Name(first.Id)} {first.Count}개",$"개당 {first.UnitPrice}골드"," · ");
            }
            if (first.Blocked)
            {
                // A wide phone may still have less room than a three-digit
                // tag. Measure the full line as well as each narrow line.
                int room=Mathf.FloorToInt((guidance.rectTransform.rect.width-2*U(BakeryTheme.Grid))*scale);
                string Money(string name,int value)
                {
                    string amount=value+"골드";
                    string line=name+" "+amount;
                    if (FitsLabel(guidance,line,room)) return line;
                    guidance.Tracking=BakeryTheme.CompactTracking;
                    return name+amount;
                }
                string Pair(string left,string right)
                {
                    string full=TaskText(left,right," · ");
                    return !narrowCue && FitsLabel(guidance,full,room) ? full : left+"\n"+right;
                }
                if (first.MissingGold==0)
                    return Pair(Money("예산",first.Limit),Money("빵값",first.UnitPrice));
                if (shelfOffer.Count>0) return TaskText(Name(shelfOffer.Id),"진열 완료"," · ");
                if (Store.InBowl>0 && otherLoaf.Count>0)
                    return Pair(Name(otherLoaf.Id),Money("원가",otherLoaf.Cost));
                return Pair(Money("원가",first.Cost),$"{first.MissingGold}골드 부족");
            }
            if (run.BetweenGuests)
            {
                if (Store.Completed==Store.Guests) return TaskText("오늘 판매",Store.Served+"개"," · ");
                var bread=Store.Upcoming(1);
                if (!Store.Known(bread)) return "다음 손님이 와요";
                bool ready=Store.InCase(1);
                if (!ready && Store.Reserved(bread)>0) return TaskText(Name(bread),"준비 중");
                if (!ready && Store.Space==0) return TaskText("진열대가","가득 찼어요");
                return TaskText(ready ? "진열 완료" : "다음 주문",Name(bread)," · ");
            }
            if (AtTill)
            {
                var due=priorCounter.Bill;
                if (Store.Deal>0) return due.BreadPrice==0 ? "금고 가득 참" :
                    TaskText("가격표 "+Gold(Store.Price(Store.Wanted)),
                    (due.Payment>due.BreadPrice ? "빵값 " : "이번만 ")+Gold(Store.Deal)," · ");
                if (shownGap>0) return TaskText("지금 사면","원가 "+shownGap+" 부족"," · ");
                if (due.Drink>0 && due.Tips>0)
                    return TaskText("세트 "+(due.BreadPrice+due.Drink),"팁 "+due.Tips," · ");
                if (due.Drink>0) return TaskText("빵 "+due.BreadPrice,"우유 "+due.Drink," · ");
                if (due.Tips>0) return TaskText("빵 "+due.BreadPrice,"팁 "+due.Tips," · ");
                return TaskText(Name(Store.Wanted),Gold(Store.Price(Store.Wanted))+"골드"," · ");
            }
            if (Store.PreviousBatches>0) return TaskText("이전 화덕","굽는 중");
            if (Store.Step==BakeStep.Ready && Store.RunnerCanCollect) return TaskText("곧 "+StaffName(Store.Runner)+"가","진열");
            if (!Store.Delivery.Empty && Store.Step==BakeStep.Empty && !run.ManualRoute)
                return TaskText(StaffName(Store.Runner),Store.Delivery.count+(narrowCue ? "개 진열" : "개 진열 중")," · ");
            if (Store.Automatic && !run.ManualRoute)
            {
                // Until the timer takes over, keep the paid tray upstairs.
                // The keys below always edit the owner's next bake.
                if (Store.Step==BakeStep.Kneading) return TaskText(Store.Batch.Name,Store.Count+"개 반죽 중");
                if (Store.Step==BakeStep.Dough) return TaskText(Store.Batch.Name,Store.Count+"개 넣기");
                if (Store.Step==BakeStep.Ready) return TaskText(Store.Batch.Name,Store.Count+"개 꺼내기");
                if (Store.Step==BakeStep.InOven) return TaskText("굽는 중","다음은 꺼내기"," · ");
                if (Store.Step==BakeStep.Empty && Store.InBowl==0 && Store.Trial==null)
                    return RefillCue();
            }
            if (Store.CanClose) return TaskText("오늘 매출을","확인해요");
            if (Store.Step==BakeStep.Kneading) return TaskText(Store.Batch.Name,"반죽 중");
            if (Store.Step==BakeStep.OnTray) return TaskText(Store.Batch.Name,Store.Count+"개 진열");
            if (Store.Step==BakeStep.Dough) return TaskText("화덕에","넣어요");
            if (Store.Step==BakeStep.Ready) return BakingReplacement ? TaskText(Name(shownReplacement),"꺼내기") : "빵 꺼내기";
            if (Store.Step==BakeStep.Empty && run.Choices().Multiple) return TaskText("만들 빵을","골라 주세요");
            if (run.Pending>0 && ShopRun.Pantry(run.Current))
                return TaskText(IngredientName(ShopRun.Type(run.Current)),"담으러 가요");
            if (Store.Step==BakeStep.InOven && run.Pending==0)
                return Store.InBowl>0 ? "다음 반죽 준비 중" :
                    Store.Trial!=null || Store.NextBake()!=null ? "다음은 "+BowlName(Store.Target) : "마지막 판을 구워요";
            if (Store.Customer==BuyerStep.Waiting && Store.Stock(Store.Wanted)>0) return TaskText("손님 예산은",Store.Limit+"골드");
            if (Store.InBowl>0 && run.Guide==null) return TaskText("빵을 꾹 눌러","재료를 빼요");
            if (Store.CanOpen && Store.InBowl==0 && run.Pending==0) return TaskText("진열 "+Store.OnDisplay+"개","문 열기","  ·  ");
            if (Store.Trial==null && Store.NextBake()==null && Store.InBowl==0 && run.Pending==0)
                return TaskText($"손님 {Store.Completed}/{Store.Guests}",$"진열 {Store.OnDisplay}개","  ·  ");
            if (Store.OnDisplay==Store.Capacity) return TaskText("진열대가","가득 찼어요");
            if (Store.Sample) return TaskText("치즈빵 1개","무료예요");
            if (direction==WorkPlace.Board)
            {
                if (Store.Problem==BakeProblem.Locked) return TaskText("노트에서","빵 배우기");
                if (Store.Problem==BakeProblem.Funds || Store.Problem==BakeProblem.Full) return TaskText("개수를","줄여 주세요");
                var match=Store.Match(run.Plan);
                return match==null ? "반죽대로" : TaskText(BowlName(match),"반죽하기");
            }
            if (ShopRun.Pantry(direction))
            {
                int missing=run.Missing(direction);
                if (missing>1) return TaskText(IngredientName(ShopRun.Type(direction)),narrowCue ? "꾹 눌러 "+missing+"개" : "꾹 누르면 "+missing+"개");
                if (direction==WorkPlace.Flour) return TaskText("밀가루를","눌러요");
                if (direction==WorkPlace.Milk) return TaskText("우유를","더해요");
                return TaskText("달걀을","담아요");
            }
            if (run.Pending>0) return TaskText("담으러","가는 중");
            if (Store.InBowl>0 && Store.MixResult==null) return TaskText("재료","확인하기");
            return TaskText($"진열 {Store.OnDisplay}/{Store.Capacity}",$"손님 {Store.Completed}/{Store.Guests}","  ·  ");
        }

        // During a manual handoff the bowl is available for the next
        // recipe. Name it separately from the loaf still in the oven.
        bool BakingReplacement => shownReplacement!=Bread.None && Store.Batch?.Id==shownReplacement;

        bool CarryingTray => !Store.Automatic && run.NextRecipe==Bread.None &&
            (Store.Step==BakeStep.Kneading || Store.Step==BakeStep.Dough);

        // The book is also reachable from the ledger and the town. Never
        // depend on the counter having rendered a previous frame.
        int TrayCount(OpeningQuote offer) => offer.Count>0 ? offer.Count :
            run.Commission!=Bread.None || run.CanAskMill || offer.Blocked ? 1 :
            CarryingTray ? Store.Count : Store.Portions;

        void RefreshBar(OpeningQuote first,OpeningQuote alternative,OpeningQuote displayed,OpeningQuote heldOrder)
        {
            UpdateMissionButton();
            automationLabel.text=!Store.Continuous ? "설비" : Store.Automatic ? "자동 운영" : "직접 운영";
            Surface(manage).Paint(Store.Automatic ? Pigment.Mint500 : Pigment.Cream100);
            bool assigned=run.Commission!=Bread.None;
            // A release on a newly open bowl must not collect ingredients
            // that were unavailable when the player pressed the key.
            if (priorMix!=Store.CanMix)
            {
                foreach (var bin in bins) bin.CancelPress();
                priorMix=Store.CanMix;
            }
            priorAuto=Store.Automatic;
            priorHold=run.HoldingBowl;
            if (shownCommission!=run.Commission || !first.Matches(batchQuote))
            {
                gate.CancelPress();
                foreach (var bin in bins) bin.CancelPress();
            }
            else if (!otherLoaf.Matches(alternative) || !shelfOffer.Matches(displayed)) gate.CancelPress();
            if (!heldPickup.Matches(heldOrder)) gate.CancelPress();
            heldPickup=heldOrder;
            shelfOffer=displayed;
            shownCommission=run.Commission;
            shownReplacement=run.Replacement;
            batchQuote=first;
            otherLoaf=alternative;
            SetBalance(Store.Cash);
            millOffer=run.CanAskMill;
            int shortage=run.TrayShortfall;
            if (trayShortfall!=shortage) gate.CancelPress();
            trayShortfall=shortage;
            guidance.Tracking=0;
            guidance.text=Cue(first);
            // The guest may want a different loaf from either of the
            // two trays. Bind the timer to what entered the oven.
            if (Store.Step==BakeStep.InOven)
            {
                bool identify=BakingReplacement || Store.Automatic;
                timeIcon.sprite=identify ? art.RecipePicture(Store.Batch.Id) : art.Tool("clock");
                timeIcon.material=identify ? breadImage.material : stock.Print(2,Pigment.Cheese600);
            }
            if (narrowCue || first.Blocked || tipPaper.rectTransform.rect.height>Mathf.Max(Touch,U(56)))
                tipPaper.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(Touch,guidance.text.Contains("\n") ? U(80) : U(56)));
            bool carrying=CarryingTray;
            var recipe=assigned ? ShopMenu.Get(shownCommission) :
                first.Id!=Bread.None ? ShopMenu.Get(first.Id) : carrying ? Store.Batch : run.Guide ?? Store.Target;
            var list=run.Plan;
            breadImage.sprite=Concealed(recipe) ? art.Tool("star") : art.RecipePicture(recipe.Id);
            string role=assigned ? "맡김" : first.Blocked ? "주문" : run.NextRecipe!=Bread.None ? "예약" :
                BakingReplacement && !carrying ? "다음 빵" : millOffer ? "지원" : Store.Automatic ? "직접" : "레시피";
            string order=role+" · "+TrayCount(first)+"개";
            string title=BowlName(recipe);
            // During the opening quote the offered count can mask a
            // change to the pinned portions. Both invalidate a held tray.
            if (recipeTab.text!=order || recipeLabel.text!=title ||
                shownPlan!=Store.Target.Id || shownPortions!=Store.Portions) recipeButton.CancelPress();
            recipeTab.text=order;
            recipeLabel.text=title;
            if (kneadCost>=0 && (shownPlan!=Store.Target.Id || shownPortions!=Store.Portions)) gate.CancelPress();
            shownPlan=Store.Target.Id;
            shownPortions=Store.Portions;
            for(int i=0; i<3; i++)
            {
                int need=ShopRun.Measure(recipe.Ingredients,(Ingredient)i);
                bool measured=carrying || assigned && Store.Step!=BakeStep.Empty;
                int held=measured ? need : ShopRun.Measure(Store.Bowl,(Ingredient)i);
                int plan=ShopRun.Measure(list,(Ingredient)i);
                int shown=measured ? held : plan;
                ratios[i].text=need>0 ? shown+"/"+need : shown.ToString();
                Surface(bins[i]).Paint(held>0 && held==need ? Pigment.Mint500 : Pigment.Cream50,plan>held);
                checks[i].gameObject.SetActive(held>0 && held==need);
            }
            bool waiting=Store.Customer==BuyerStep.Waiting;
            var action=ThumbAction();
            int bill=KneadCharge(action);
            if (kneadCost!=bill) gate.CancelPress();
            kneadCost=bill;
            var due=priorCounter.Bill;
            bool sell=displayed.Count>0;
            string actionText=sell ? "대신 권하기" : assigned ? "이어받기" : millOffer ? "무료 반죽" :
                trayShortfall>0 ? "수량 조절" : first.ByHand || heldOrder.Count>0 ? "재료 담기" :
                batchOffer ? "자동 켜기" : first.Blocked && first.MissingGold==0 ? "가격 비교" :
                otherLoaf.Count>0 ? "다른 빵 보기" : Store.CanServe ?
                due.Drink>0 ? "세트 건네기" : "빵 건네기" :
                action==WorkPlace.Board ? (run.Choices().Multiple ? "빵 고르기" : "반죽하기") :
                action==WorkPlace.Oven ? Store.Step==BakeStep.Dough ? "화덕에 넣기" : "빵 꺼내기" :
                action==WorkPlace.Display ? "진열하기" :
                Store.CanClose ? "오늘 결산" : Store.CanOpen ? "문 열기" :
                priorCounter.Deal>0 && due.Payment>0 ? "할인해 팔기" :
                run.Guide==null && Store.InBowl>0 && priorCounter.Deal==0 ? "재료 수정" : waiting ? "손님 응대" :
                Store.InBowl>0 || ShopRun.Pantry(run.Current) ? "재료 수정" :
                run.Pending>0 ? (run.ManualRoute ? "이동 취소" : "자동 설정") :
                Store.Hours==ShopHours.Preparing ? "주문 예상" : "영업 현황";
            // Charges and receipts share the same line. A pickup has
            // no bill until the player presses knead at the ready bowl.
            bool handCost=heldOrder.Count>0 && Store.Step==BakeStep.InOven;
            bool quote=handCost || !assigned && !first.ByHand && heldOrder.Count==0 && !millOffer &&
                (sell || batchOffer || bill>=0 || due.Payment>0);
            if (quote!=gateAmount.gameObject.activeSelf)
            {
                gateLabel.rectTransform.anchorMin=new Vector2(.035f,quote ? .48f : .1f);
                gateLabel.rectTransform.anchorMax=new Vector2(.965f,quote ? .96f : .9f);
                gateAmount.gameObject.SetActive(quote);
            }
            if (quote) gateAmount.text=handCost ? "원가 "+heldOrder.Cost : sell ? displayed.UnitPrice+"골드" :
                batchOffer ? "첫 판 "+Signed(-first.Cost) :
                bill>=0 ? (bill==0 ? "무료" : Signed(-bill)+"골드") : due.Payment+"골드";
            if (gateLabel.text!=actionText)
            {
                gate.CancelPress();
                bool secondary=assigned || actionText=="이동 취소" || actionText=="자동 설정";
                var key=Surface(gate);
                key.edge=secondary ? Pigment.Cocoa300 : Pigment.Cheese600;
                key.Paint(secondary ? Pigment.Cream100 : Pigment.Cheese400);
            }
            gateLabel.text=actionText;
            RefreshHint(Surface(gate),!assigned ? null : Store.Step==BakeStep.Empty ?
                "담은 재료로 직접 이어서 만들어요" : "이미 낸 재료비는 다시 안 내요");
            // Keep a receipt tappable until the guest actually leaves.
            // A change of Counter cancels presses from the previous customer.
            bool ticketOn=Store.Customer==BuyerStep.Looking || Store.Customer==BuyerStep.Waiting ||
                Store.Customer==BuyerStep.Leaving && Store.LastSale!=Bread.None;
            ticket.gameObject.SetActive(ticketOn);
            if (!ticketOn && releasedHint && releasedHint.transform==ticket.transform) HideNotice();
            if (ticketOn)
            {
                var id=Store.Wanted==Bread.None ? Store.LastSale : Store.Wanted;
                hotLoaf.sprite=art.RecipePicture(id);
                // The usable width depends on the oven's position. Typeset the
                // new order once, after the camera and the slip have settled.
                ticketNamePixels=-1;
            }
        }

        // Keep the preview above the player's finger. It never consumes
        // the release as an ordinary long-press explanation would.
        void PreviewTrayHold()
        {
            bool preview=recipeButton.Holding;
            if (!preview && !hintOwner) return;
            var face=Surface(recipeButton);
            if (preview)
            {
                if (hintOwner!=face) Toast(shownCommission==Bread.None ?
                    "손을 떼면 수량을 정할 수 있어요" : "손을 떼면 맡긴 내역이 열려요",face);
            }
            else if (hintOwner==face) HideNotice();
        }

        int priorCarried,priorSide;
        TicketPrep shownTicket;
        public void DrawBakery(BakehouseView room,float time,float dt,bool audible)
        {
            soundOn=audible;
            if (room.Visitor) counterCoat=room.Visitor==room.Shopper(0) ? Coat.Calico :
                room.Visitor==room.Shopper(1) ? Coat.Milk : Coat.Choco;
            if (StreetOpen) DrawAddresses(room);
            if (Scheduling) ShiftStatus();
            RollBalance(dt);
            if (Blocked) return;
            if (village.gameObject.activeSelf!=Store.Continuous) village.gameObject.SetActive(Store.Continuous);
            if (noticeLeft>0)
            {
                noticeLeft-=dt;
                if (noticeLeft<=0) savedStep=-1;
            }
            if (gateRest>0) gateRest-=dt;
            var now=Counter;
            bool changedOrder=!priorCounter.Matches(now);
            if (priorCounter.Deal>0 && now.Deal==0) gateRest=GateRest;
            DrawTrade(room,dt);
            var nextStation=run.Suggest();
            var planned=run.Current;
            int wait=Store.Continuous && Store.Customer==BuyerStep.Waiting ?
                (BakeryBusiness.Visit+BakeryBusiness.Patience-Store.VisitTime+999)/1000 : 0;
            int carried=Store.Delivery.count+Store.PreviousBatches;
            var ticketState=wait>0 ? run.Ticket : TicketPrep.Missing;
            var offer=run.BatchOffer;
            var held=run.HeldPickup;
            var alternative=run.Alternative(offer);
            var displayed=run.ShelfOffer(offer);
            if (shownCommission!=run.Commission || !batchQuote.Matches(offer) || !otherLoaf.Matches(alternative) ||
                !shelfOffer.Matches(displayed) || shownReplacement!=run.Replacement ||
                !heldPickup.Matches(held) || priorAuto!=Store.Automatic || priorHold!=run.HoldingBowl || priorMix!=Store.CanMix ||
                millOffer!=run.CanAskMill || trayShortfall!=run.TrayShortfall || shownTicket!=ticketState || priorSide!=Store.SideBatch.count || priorCarried!=carried || priorWait!=wait || priorManual!=run.ManualRoute ||
                priorQueue!=Store.WaitingBehind || priorReservation!=run.NextRecipe ||
                shownPlan!=Store.Target.Id || shownPortions!=Store.Portions ||
                kneadCost>=0 && kneadCost!=Store.Bill ||
                nextStation!=direction || run.Reached!=WorkPlace.Floor || savedStep!=(int)Store.Step ||
                changedOrder || wasWorking!=run.IsWorking || queueTip!=planned)
            {
                shownTicket=ticketState;
                priorSide=Store.SideBatch.count;
                priorReservation=run.NextRecipe;
                priorCarried=carried;
                priorWait=wait;
                priorQueue=Store.WaitingBehind;
                if (changedOrder)
                {
                    ticket.CancelPress();
                    // The old slip disappears when the next guest enters.
                    // That change alone must not swallow a press on the same
                    // unpaid tray for that guest. A new price, count, order
                    // or customer still cancels the press.
                    bool sameTray=(batchQuote.ByHand || batchQuote.Blocked) && batchQuote.Matches(offer);
                    if (!sameTray && !priorCounter.SamePayment(now))
                        gate.CancelPress();
                    priorCounter=now;
                }
                priorManual=run.ManualRoute;
                direction=nextStation;
                savedStep=(int)Store.Step;
                wasWorking=run.IsWorking;
                queueTip=planned;
                RefreshBar(offer,alternative,displayed,held);
            }
            PreviewTrayHold();
            DrawCards(room);
            FitMissionButton(room);
            var stop=planned==WorkPlace.Floor ? direction : planned;
            bool mark=!Arranging && shownCommission==Bread.None && heldPickup.Count==0 && !batchOffer && !batchQuote.Blocked && !millOffer && trayShortfall==0 &&
                !run.BetweenGuests && !AtTill &&
                stop!=WorkPlace.Floor && !run.IsWorking && !(stop==WorkPlace.Oven && Store.Step==BakeStep.InOven);
            nextMarker.gameObject.SetActive(mark);
            if (mark)
            {
                var centre=lensPosition(room,stop);
                // Keep the pointer between the jars, never on top of the ingredient.
                if (ShopRun.Pantry(stop)) centre.x+=stop==WorkPlace.Egg ? -U(40) : U(40);
                float offset=stop==WorkPlace.Board || stop==WorkPlace.Display ? U(64) : U(44);
                float y=Mathf.Min(centre.y+offset+Mathf.Sin(4.7f*time)*3,Safe.sizeDelta.y-IconSize-U(20));
                var goal=(RectTransform)missionButton.transform;
                if (missionButton.gameObject.activeSelf && centre.x<goal.sizeDelta.x+U(24) &&
                    Mathf.Abs(Safe.sizeDelta.y-y+goal.anchoredPosition.y)<goal.sizeDelta.y*.5f+U(24))
                    centre.x=goal.sizeDelta.x+U(24);
                bool visible=centre.x>=U(20) && centre.x<=Safe.sizeDelta.x-U(20) && y>=ActionHeight+U(24);
                nextMarker.gameObject.SetActive(visible);
                Place(nextMarker.transform,0,0,centre.x,y,U(44),U(44));
            }
            // Only one strip for the next action or the clock. The mouth of
            // the oven stays visible and tappable while the loaf rises.
            bool baking=!Arranging && Store.Step==BakeStep.InOven;
            timerPaper.gameObject.SetActive(baking);
            guidance.transform.parent.gameObject.SetActive(!baking);
            if (!Arranging && !baking && !Store.SideBatch.Empty) guidance.text=kitchenStatus.text;
            if (baking)
            {
                Level(timedFill,1f-(float)Store.Remaining/Store.BatchTime,timeWidth,Theme.gaugeHeight);
                int seconds=(Store.Remaining+999)/1000;
                if (seconds!=lastSecond) { minutesLeft.text=seconds+"초"; lastSecond=seconds; }
            }
            if (ticket.gameObject.activeSelf)
            {
                // Keep the price and order above the till. Leave the entire display,
                // the guest's face and the stock visible while the customer decides.
                var spot=room.WindowPoint(3.7f,1.25f,.85f);
                float end=Safe.sizeDelta.x-(Store.Continuous ? ToolLane : 0);
                // Keep a complete thumb target around the manual work stations.
                // On a short safe area the shelf can reach the order too.
                float h=TicketHeight;
                float guard=Touch*.5f+Gap;
                float start=Mathf.Max(IconSize+Gap,lensPosition(room,WorkPlace.Oven).x+guard);
                var shelf=lensPosition(room,WorkPlace.Display);
                if (!Store.Continuous && shelf.y+guard>Safe.sizeDelta.y-TicketTop-h)
                    start=Mathf.Max(start,shelf.x+guard);
                // Separate the live order from the book, but spend only
                // spare room. Always preserve the name and clock columns.
                if (Store.Continuous)
                {
                    float readable=BakeryTheme.StandaloneLabel*pixelsPerPoint/scale;
                    end-=Mathf.Clamp(end-start-readable,0,U(BakeryTheme.Related));
                }
                float w=Mathf.Clamp(end-start,Touch,U(328));
                float cx=Mathf.Clamp((spot.x-last.xMin)/scale,Mathf.Min(start+w*.5f,end-w*.5f),end-w*.5f);
                bool slim=w<U(280);
                // Keep the loaf, the state and the countdown legible side by
                // side even when a second wing brings the oven up to the book.
                bool folded=Store.Continuous && w*scale<BakeryTheme.Navigation*pixelsPerPoint;
                // A narrow slip has room for one number alongside the bread.
                // Split the queue and countdown instead of squeezing their digits.
                bool column=folded && (Store.CheckoutBranch>=0 || w*scale<BakeryTheme.SectionArt*pixelsPerPoint);
                // A first visit adds a full-width line even on a wide
                // receipt. Size the top row before centring its icon and sum.
                bool greeting=firstVisit.HasValue && Store.Customer==BuyerStep.Leaving;
                float picture=U(slim || greeting ? BakeryTheme.KeyArt : BakeryTheme.Loaf);
                float gutter=U(folded ? BakeryTheme.Grid : slim ? BakeryTheme.Tight : BakeryTheme.Related);
                float left=(picture+2*gutter)/w;
                float right=folded ? .94f : .97f;
                const float inset=.05f;
                int namePixels=Mathf.FloorToInt(w*(right-left)*scale);
                int timePixels=Mathf.FloorToInt(w*(1-2*inset)*scale);
                if (shortRequest!=slim || foldedTicket!=folded || ticketColumn!=column ||
                    ticketNamePixels!=namePixels || ticketTimePixels!=timePixels)
                {
                    shortRequest=slim;
                    foldedTicket=folded;
                    ticketColumn=column;
                    ticketNamePixels=namePixels;
                    ticketTimePixels=timePixels;
                    var id=Store.Wanted==Bread.None ? Store.LastSale : Store.Wanted;
                    PrintOrder(id,Store.Customer==BuyerStep.Waiting);
                    // Keep the loaf and its copy together on a wide slip.
                    // Centre the pair without moving the hit target. Reserve
                    // a grid on each side for pixel rounding in the font.
                    ticketInset=folded ? 0 : .5f*Mathf.Max(0,w*(right-left)-
                        ticketInfo.preferredWidth-2*U(BakeryTheme.Grid));
                }
                left+=ticketInset/w;
                right-=ticketInset/w;
                bool stacked=ticketDetail.gameObject.activeSelf;
                // At the tightest width the state and both numbers have
                // their own rows below the picture, in the same reading
                // order as a wide ticket. Move all three off the corners.
                bool queue=column && ShowQueueTime;
                if (column) picture=Mathf.Min(picture,h*.28f);
                float loafX=ticketExtra.gameObject.activeSelf ? -.23f*w : 0;
                Position(hotLoaf.transform,column ? loafX : (picture-w)*.5f+gutter+ticketInset,
                    column ? h*(queue ? .32f : .29f) : stacked ? h*.22f : 0,picture,picture);
                float startY=queue ? .36f : .32f;
                ticketInfo.rectTransform.anchorMin=column ? new Vector2(.05f,stacked ? startY : .06f) :
                    new Vector2(left,stacked ? .49f : .07f);
                ticketInfo.rectTransform.anchorMax=column ? new Vector2(.95f,.66f) :
                    new Vector2(right,.93f);
                ticketDetail.rectTransform.anchorMin=new Vector2(inset,queue ? .12f : .06f);
                ticketDetail.rectTransform.anchorMax=new Vector2(1-inset,column ? .36f : .5f);
                Place(ticket.transform,0,1,cx,-TicketTop-h/2,w,h);
            }
        }

        float CardWidth => U(60);
        float CardHeight => U(52);
        float QueueStart => Safe.sizeDelta.x-ToolLane-cards.Length*(CardWidth+1)-1;

        void DrawCards(BakehouseView room)
        {
            // Leave a lane for a sale or action hint at the bottom. A
            // new guest may move up during the two seconds it stays visible.
            var alert=message && message.gameObject.activeSelf ? message.rectTransform : null;
            float lane=Safe.sizeDelta.x*.5f;
            float hintEdge=alert ? lane+alert.rect.width*.5f+Gap : 0;
            float bar=Store.Continuous ? ToolLane : 0;
            if (alert && Store.Continuous)
            {
                // Keep the ink left of the queue and off the village key.
                float left=ToolLane;
                float edge=QueueStart-Gap;
                float width=alert.rect.width;
                float centre=Mathf.Max(left+width*.5f,Mathf.Min(lane,edge-width*.5f));
                var pos=alert.anchoredPosition;
                alert.anchoredPosition=new Vector2(centre-lane,pos.y);
                hintEdge=centre+width*.5f+Gap;
            }
            // The widest shop is drawn small enough for the two cards to touch.
            float free=float.NegativeInfinity;
            for (int i=0; i<cards.Length; i++)
            {
                int place=i+1;
                var spot=GuestLine.At(place,Store.LineTime);
                // The newcomer shows an order once in line. Before that it is a guest at the door.
                var id=spot.Shown && Store.Customer!=BuyerStep.None && (place==1 || spot.Pace==0) ?
                    Store.Upcoming(place) : Bread.None;
                if (cards[i].gameObject.activeSelf!=(id!=Bread.None)) cards[i].gameObject.SetActive(id!=Bread.None);
                if (id==Bread.None) continue;
                var picture=art.RecipePicture(id);
                if (cardBreads[i].sprite!=picture) cardBreads[i].sprite=picture;
                bool ready=Store.InCase(place);
                if (cardChecks[i].gameObject.activeSelf!=ready) cardChecks[i].gameObject.SetActive(ready);
                // A press can reveal its label after the camera has drawn
                // this frame. Reuse the current projection for that layout.
                Vector2 at=room==null ? cards[i].rectTransform.anchoredPosition :
                    ((Vector2)room.WindowPoint(spot.X,.17f,spot.Z)-last.min)/scale;
                // Keep both tickets in reading order even when the guest is outside
                // the zoomed viewport. Reserve room for the remaining card and stay
                // clear of the cash register and the bottom row of controls.
                float edge=CardWidth*.5f;
                float right=Safe.sizeDelta.x-bar-edge-2-(cards.Length-i-1)*(CardWidth+1);
                float min=Mathf.Min(hintEdge+edge,right);
                at.x=Mathf.Clamp(at.x,Mathf.Max(Mathf.Max(edge+IconSize+Gap,free),min),right);
                float strip=Mathf.Max(IconSize,U(68))+Mathf.Max(Touch,U(72))+2*Gap;
                at.y=Mathf.Clamp(at.y,ActionHeight+Gap+CardHeight*.5f,Safe.sizeDelta.y-strip-CardHeight*.5f);
                free=at.x+CardWidth+1;
                Place(cards[i].transform,0,0,at.x,at.y,CardWidth,CardHeight);
            }
        }

        public WorkPlace MarkerAt(Vector2 pixel)
        {
            if (!nextMarker.gameObject.activeInHierarchy ||
                !RectTransformUtility.RectangleContainsScreenPoint(nextMarker.rectTransform,pixel)) return WorkPlace.Floor;
            return run.Current==WorkPlace.Floor ? direction : run.Current;
        }

        Vector2 lensPosition(BakehouseView room,WorkPlace place) =>
            ((Vector2)room.Camera.WorldToScreenPoint(BakehouseView.Centre(place))-last.min)/scale;
        WorkPlace queueTip;
        Bread priorReservation;
        bool wasWorking;
    }
}
