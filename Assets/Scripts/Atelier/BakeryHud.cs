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
        BakeryText calendar, tillGold, projectName;
        Text guidance, recipeLabel, number, gateLabel, minutesLeft, ticketInfo;
        PaperButton gate, ticket;
        Button manage;
        readonly Button[] bins = new Button[3];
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
            Prepare, PickBread, Stroll, Advice, Plan, Tags, Schedule, Menu, Post, Window, Daily, Friends, Camera, Picture, Offers, Review, Supply, Introduce, Interiors, Fitting, Target, Pins, Investments, Reaction, Compare, CompareGoal, TicketGoal, ShelfGoal, Deal, Fair, Sign, Till }
        Page page;
        Image sheet;
        public bool Blocked => page!=Page.Floor;
        Bread chosenBread;
        int offset;
        FitOut selection;
        Image tipPaper, goldCard, dateCard, balanceCoin;
        Button recipeButton, batchButton, optionsButton, mail;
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
            var home=Key(welcome,"Return to bakery",back,0,0,U(175),ActionHeight,"가게로");
            Place(home.transform,1,0,-U(87.5f),ActionHeight/2,U(175),ActionHeight);

            Button calendarTab=Key(service,"Calendar",()=>ShowPage(Store.Continuous ? Page.Advice : Page.Ledger),0,0,0,0,null,PaperRole.Chip,true);
            dateCard=calendarTab.GetComponent<Image>();
            Surface(calendarTab).Hint="다음 투자와 손님 대기";
            goldCard=Sheet(service,"Balance",PaperRole.Chip,0,0,true);
            calendar=Caption(Face(calendarTab),"",Theme.smallButton,.05f,.48f,.95f,.95f);
            projectName=Caption(Face(calendarTab),"",Theme.caption,.06f,.05f,.94f,.52f);
            balanceCoin=Symbol(goldCard.transform,art.Tool("coin"),0,0,U(36),Pigment.Cheese400);
            tillGold=Caption(goldCard.transform,"",Theme.body,.29f,.47f,.93f,.95f);
            rate=Caption(goldCard.transform,"",Theme.caption,.26f,.05f,.935f,.51f);
            tipPaper=Sheet(service,"Task",PaperRole.Chip,0,0,true);
            guidance=Caption(tipPaper.transform,"",Theme.caption,.05f,.08f,.95f,.92f);
            manage=Key(service,"Ledger",()=>ShowPage(Store.Continuous ? Page.Policy : Page.Ledger),
                0,0,0,Touch,null,PaperRole.Tab,true);
            automationLabel=Caption(Face(manage),"",Theme.smallButton,.07f,.09f,.93f,.91f);
            mail=Key(service,"Day",()=>ShowPage(Page.Ledger),0,0,0,0,null,PaperRole.Icon,true);
            Surface(mail).Hint="오늘 장부";
            Symbol(Face(mail),Theme.letter,0,0,U(40));
            optionsButton=Key(service,"Options",()=>ShowPage(Page.Options),0,0,0,0,null,PaperRole.Icon,true);
            Surface(optionsButton).Hint="가게 설정";
            Symbol(Face(optionsButton),art.Tool("gear"),0,0,U(40),Pigment.Cocoa600);
            AddMissionButton();
            AddVillageButton();

            for (int i=0;i<cards.Length;i++)
            {
                cards[i]=Sheet(service,"Next order "+(i+1),PaperRole.Card,CardWidth,CardHeight);
                cardBreads[i]=Draw(cards[i].transform,art.MenuPicture(Bread.Cheese),0,0,U(42),U(37));
                cardChecks[i]=Symbol(cards[i].transform,art.Tool("check"),U(18),U(12),U(23),Pigment.Mint500);
                cards[i].gameObject.SetActive(false);
            }
            recipeButton=Key(service,"Recipes",()=>ShowPage(Page.Prepare),0,0,0,0,null,PaperRole.Secondary,true);
            breadImage=Draw(Face(recipeButton),art.MenuPicture(Bread.Cheese),-U(49),0,U(52),U(50));
            recipeTab=Caption(Face(recipeButton),"레시피",Theme.caption,.4f,.5f,.96f,.95f);
            recipeTab.color=Theme[Pigment.Cocoa600];
            recipeLabel=Caption(Face(recipeButton),"",Theme.smallButton,.36f,.045f,.97f,.5f);
            recipeLabel.name="Bread name";
            for(int k=0; k<3; k++)
            {
                var item=(WorkPlace)(k+1);
                var tap=ButtonOn<PantryButton>(service,"Bin "+item,PaperRole.Secondary,()=>Order(item),true);
                tap.Measure=()=>Order(item,true);
                bins[k]=tap;
                var target=Face(tap);
                supplies[k]=Draw(target,art.Tool(new[] { "flour","milk","egg" }[k]),0,0,1,1);
                ratios[k]=Label(target,"",Theme.smallButton,0,0,1,1);
                checks[k]=Symbol(target,art.Tool("check"),0,0,U(24),Pigment.Mint500);
            }
            batchButton=Key(service,"Batch",()=>ShowPage(Page.Portions),0,0,0,0,null,PaperRole.Secondary,true);
            Caption(Face(batchButton),"수량",Theme.caption,.05f,.49f,.95f,.94f);
            number=Caption(Face(batchButton),"",Theme.smallButton,.05f,.055f,.95f,.52f);
            gate=Key(service,"Shop door",DoorAction,0,0,0,0,null,PaperRole.Primary,true);
            gateLabel=Caption(Face(gate),"",Theme.button,.06f,.1f,.94f,.9f,TextAnchor.MiddleCenter,true);
            nextMarker=Picture(service,"Next stop",art.Tool("star"));
            nextMarker.material=stock.Print(2,Pigment.Cheese400);
            timerPaper=Sheet(service,"Baking",PaperRole.Chip,0,0,true);
            timeIcon=Symbol(timerPaper.transform,art.Tool("clock"),0,0,U(35));
            timeTrack=Gauge(timerPaper.transform,"Oven track",-U(10),0,U(112),Theme.gaugeHeight,Pigment.Cream200);
            timedFill=Gauge(timeTrack.transform,"Bread rising",0,0,U(112),Theme.gaugeHeight,Pigment.Cheese400);
            minutesLeft=Label(timerPaper.transform,"",Theme.smallButton,U(81),0,U(62),U(40));
            ticket=Key(service,"Order",TicketPage,0,0,0,0,null,PaperRole.Card,true);
            hotLoaf=Draw(Face(ticket),art.MenuPicture(Bread.Cheese),-U(95),0,U(48),U(48));
            ticketInfo=Caption(Face(ticket),"",Theme.smallButton,.27f,.1f,.95f,.9f);
            BuildTrade();
            FitBench();
        }

        bool raisedLayout;
        void FitBench()
        {
            float top=IconSize;
            float tile=Touch;
            float h=ActionHeight;
            float space=Safe.sizeDelta.x;
            float right=2*top+2*Gap;
            // Leave space for a goal and three digits inside the round
            // corners. Keep the money and recipe cues fixed for every plan.
            float autoWidth=Mathf.Max(tile,U(113));
            float date=U(172), gold=U(174);
            float task=space-right-autoWidth-3*Gap-date-gold;
            // Share a narrow top edge before the two-line cue loses a word.
            float squeeze=Mathf.Min(date-Mathf.Max(tile,U(139)),(Mathf.Max(U(122),1.18f*tile)-task)*.5f);
            if (squeeze>0f)
            {
                date-=squeeze;
                gold-=squeeze;
                task+=2*squeeze;
            }
            narrowCue=task<U(250);
            savedStep=-1;
            // Coin first on every HUD. Keep the guidance in the same row as the
            // project, even when a high-density display grows the touch layer.
            float pill=Mathf.Max(Touch,U(56));
            Place(goldCard.transform,0,1,gold/2,-top/2,gold,pill);
            FitBalance();
            Place(dateCard.transform,0,1,gold+Gap+date/2,-top/2,date,pill);
            FitCalendar();
            Place(tipPaper.transform,0,1,date+gold+2*Gap+task/2,-top/2,Mathf.Min(task,U(360)),pill);
            float clock=Mathf.Min(task,U(260));
            float clockIcon=clock>=U(202) ? U(44) : 0;
            float padding=U(17), count=U(58);
            Place(timerPaper.transform,0,1,date+gold+2*Gap+task/2,-top/2,clock,U(56));
            timeIcon.gameObject.SetActive(clockIcon>0);
            Position(timeIcon.transform,-clock/2+padding+clockIcon*.43f,0,U(33),U(33));
            timeWidth=clock-2*padding-clockIcon-count;
            Position(timeTrack.transform,(clockIcon-count)/2,0,timeWidth,Theme.gaugeHeight);
            Position(minutesLeft.transform,(clock-count)/2-padding,0,count,U(40));
            Place(optionsButton.transform,1,1,-top/2,-top/2,top,top);
            Place(mail.transform,1,1,-top*1.5f-Gap,-top/2,top,top);
            Place(manage.transform,1,1,-right-autoWidth/2,-top/2,autoWidth,top);
            Place(village.transform,0,0,top/2,h+Gap+top/2,top,top);
            FitMissionButton();

            // Five actions share the bottom-right row. Quantity is a separate setting at left.
            float bin=Mathf.Max(tile,U(94)), action=U(179), recipe=U(186);
            float batch=Mathf.Max(tile,U(106)), arrange=Mathf.Max(tile,U(94));
            float room=space-6*Gap-3*bin-batch-arrange;
            // With a very narrow safe area, keep quantities, ingredients and
            // the bake key in place. Move the layout key above the bake key,
            // clear of both the tables and the incoming order cards.
            raisedLayout=room<tile*2;
            if (raisedLayout) room+=arrange+Gap;
            if (room<action+recipe)
            {
                action=Mathf.Max(tile,room*.49f);
                recipe=Mathf.Max(tile,room-action);
            }
            // Keep the loaf beside its name. On a shorter row make room for
            // long bread names without shrinking the touch target.
            bool shortKey=recipe<U(156);
            float loaf=shortKey ? .226f : .274f;
            Position(breadImage.transform,recipe*(shortKey ? -.34f : -.31f),0,recipe*loaf,U(50));
            recipeLabel.rectTransform.anchorMin=new Vector2(shortKey ? .3f : .36f,.045f);
            float cursor=0;
            void PlaceKey(Button key,float w)
            {
                Place(key.transform,1,0,-cursor-w*.5f,h*.5f,w,h);
                cursor+=w+Gap;
            }
            PlaceKey(gate,action);
            for (int i=2;i>=0;i--)
            {
                PlaceKey(bins[i],bin);
                Position(supplies[i].transform,0,h*.205f,U(33),h*.4f);
                Position(ratios[i].transform,0,-h*.215f,bin*.86f,h*.398f);
                Position(checks[i].transform,bin*.318f,h*.26f,U(22),U(22));
            }
            PlaceKey(recipeButton,recipe);
            Place(batchButton.transform,0,0,batch/2,h/2,batch,h);
            if (raisedLayout) Place(editTables.transform,1,0,-arrange/2,h+Gap+top/2,arrange,top);
            else Place(editTables.transform,0,0,batch+Gap+arrange/2,h/2,arrange,h);
            FitOvenStatus();
            WriteOvenStatus();
        }

        // Keep the text inside the curved ends without shrinking the hit box.
        // A long date can include two separators and still has to fit above
        // the project name. Tabular digits keep an even advance within a row.
        void FitCalendar()
        {
            var size=dateCard.rectTransform.rect.size;
            bool round=size.x<1.5f*size.y;
            bool longDate=calendar.text.Length>=9;
            calendar.resizeTextMaxSize=Mathf.Max(calendar.resizeTextMinSize,
                Type(longDate ? Theme.caption : Theme.smallButton));
            bool tight=longDate && size.x<2.5f*size.y;
            calendar.rectTransform.anchorMin=new Vector2(.05f,round ? .31f : tight ? .36f : .48f);
            projectName.rectTransform.anchorMin=new Vector2(.06f,round ? .22f : .05f);
            calendar.Tracking=longDate ? -.055f : 0;
            projectName.Tracking=round ? -.055f : 0;
        }

        // Leave the clock and calendar fixed as the total grows.
        // Six or more digits need a line of their own at 56 pt touch size.
        void FitBalance()
        {
            bool large=LongTotal(shownGold);
            float d=U(large ? 22 : 36);
            Position(balanceCoin.transform,large ? -U(57) : -U(52),
                large ? -.24f*goldCard.rectTransform.rect.height : 0,d,d);
            FitTotal(tillGold,large ? .07f : .29f,large);
            var size=goldCard.rectTransform.rect.size;
            bool round=size.x<1.5f*size.y;
            tillGold.rectTransform.anchorMin=new Vector2(tillGold.rectTransform.anchorMin.x,round && large ? .32f : .47f);
            tillGold.Tracking=round && large ? -.04f : 0;
        }

        void ShowBalance(int amount)
        {
            bool resize=shownGold<0 || LongTotal(amount)!=LongTotal(shownGold);
            tillGold.text=Count(shownGold=amount);
            if (resize) FitBalance();
        }

        void SetBalance(int amount)
        {
            if (shownGold<0)
            {
                ShowBalance(targetGold=amount);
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
            // The legacy day uses the ledger key. Keep its old passive date chip
            // transparent to touches on the flour bin directly underneath.
            dateCard.raycastTarget=Store.Continuous;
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
            if (measured ? run.MeasureBin(target) : run.Queue(target)) chime(1+run.Pending*.069f);
            else if (run.Notice!=null) Notify(run.Notice);
            savedStep=-1;
        }

        // After a deal the same button means something else at once. A second or late tap on the price
        // must not switch the refill off or open the ledger.
        const float GateRest=.6f;
        float gateRest;
        // Don't bind a press to text that changes every second. These are the
        // parts of the order that can change what a customer tap actually does.
        internal (int day,int guest,BuyerStep step,bool ready,int deal) Counter =>
            (Store.Day,Store.Completed,Store.Customer,Store.CanServe,Store.Deal);
        (int day,int guest,BuyerStep step,bool ready,int deal) priorCounter;
        void TicketPage()
        {
            if (priorCounter!=Counter) return;
            if (Store.CheckoutBranch>=0) ShowPage(Page.Dispatch);
            else CustomerPage();
        }
        bool openingOffer, millOffer, narrowCue;

        void AskMill()
        {
            if (!run.AskMill(priorCounter.day,priorCounter.guest)) return;
            if (Blocked) ShowPage(Page.Floor);
            gateRest=GateRest;
            savedStep=-1;
            Post(Foley.Page);
            Notify("밀가루 가게에서 재료를 받았어요.");
        }

        void DoorAction()
        {
            if (gateRest>0 || priorCounter!=Counter) return;
            if (millOffer)
            {
                AskMill();
                return;
            }
            if (openingOffer)
            {
                if (run.OpeningBatch.Count==0) return;
                run.Automate(true);
                gateRest=GateRest;
                Post();
                Notify("자동 보충 시작 · 위에서 끌 수 있어요");
                return;
            }
            if (HandOver()) return;
            var action=ThumbAction();
            if (action!=WorkPlace.Floor) { Order(action); return; }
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
                if (Store.Haggle()) { gateRest=GateRest; Post(Foley.Coins); }
                else CustomerPage();
            }
            else if (run.Guide==null && Store.InBowl>0) ShowPage(Page.Portions);
            else if (Store.Customer==BuyerStep.Waiting) CustomerPage();
            else if (Store.InBowl>0 || ShopRun.Pantry(run.Current)) ShowPage(Page.Portions);
            else if (run.Pending>0 && !run.ManualRoute)
            {
                // Clearing the route alone would dispatch the same trip on the next tick.
                run.Automate(false);
                Post();
                Notify("자동 보충을 껐어요");
            }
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
            if (run.HoldingBowl) return TaskText("직접 준비","바닥 탭 해제"," · ");
            var next=Store.Refill();
            if (next.Count>0) return TaskText(Name(next.Id),next.Count+"개 반죽");
            if (Store.Stranded!=Bread.None) return TaskText(Name(Store.Stranded),"다음 손님 소개"," · ");
            if (next.Problem==BakeProblem.Full) return "진열 공간 대기";
            if (next.Problem==BakeProblem.Funds) return "재료비 부족";
            if (Store.Wanted!=Bread.None && Store.Reserved(Store.Wanted)==0 && Store.Goal(Store.Wanted)==0)
                return TaskText(Name(Store.Wanted),"목표 0개");
            return TaskText("목표 충족","판매 대기"," · ");
        }

        bool priorManual;
        int priorWait;
        string Cue(RefillPlan first)
        {
            if (Arranging) return "탁자를 끌어요";
            if (millOffer) return TaskText("재료비 부족",narrowCue && SmallScreenScale<1 ? "치즈빵 지원" : "치즈빵 한 개 지원"," · ");
            if (first.Count>0)
            {
                int cost=Store.BatchCost(ShopMenu.Get(first.Id),first.Count);
                return TaskText($"{Name(first.Id)} {first.Count}개",$"원가 {Count(cost)}골드"," · ");
            }
            if (Store.Deal>0) return TaskText(Gold(Store.Price(Store.Wanted))+"골드는","비싸대요");
            if (Store.PreviousBatches>0) return TaskText("이전 화덕에서","굽는 중");
            if (Store.Step==BakeStep.Ready && Store.RunnerCanCollect) return "곧 "+StaffName(Store.Runner)+"가 진열";
            if (!Store.Delivery.Empty && Store.Step==BakeStep.Empty && !run.ManualRoute)
                return TaskText(StaffName(Store.Runner),Store.Delivery.count+"개 진열 중"," · ");
            if (Store.Automatic && !run.ManualRoute)
            {
                if (Store.Step==BakeStep.InOven) return "굽는 중 · 다음은 꺼내기";
                if (Store.Step==BakeStep.Empty && Store.InBowl==0 && Store.Trial==null)
                    return RefillCue();
            }
            if (Store.CanClose) return TaskText("오늘 매출을","확인해요");
            if (Store.Step==BakeStep.Kneading) return TaskText(Store.Batch.Name,"반죽 중");
            if (Store.Step==BakeStep.OnTray) return TaskText(Store.Batch.Name,Store.Count+"개 진열");
            if (Store.Step==BakeStep.Dough) return "화덕에 넣어요";
            if (Store.Step==BakeStep.Ready) return "빵 꺼내기";
            if (Store.Step==BakeStep.Empty && run.Choices().Multiple) return TaskText("만들 빵을","골라 주세요");
            if (run.Pending>0 && ShopRun.Pantry(run.Current))
                return TaskText(IngredientName(ShopRun.Type(run.Current)),"담으러 가요");
            if (Store.Step==BakeStep.InOven && run.Pending==0)
                return Store.InBowl>0 ? "다음 반죽 준비 중" :
                    Store.Trial!=null || Store.NextBake()!=null ? "다음은 "+BowlName(Store.Target) : "마지막 판을 구워요";
            if (Store.Customer==BuyerStep.Waiting && Store.Stock(Store.Wanted)>0) return TaskText("손님 예산은",Store.Limit+"골드");
            if (Store.InBowl>0 && run.Guide==null) return TaskText("수량에서","재료를 빼요");
            if (Store.CanOpen && Store.InBowl==0 && run.Pending==0) return TaskText("진열 "+Store.OnDisplay+"개","문 열기","  ·  ");
            if (Store.Trial==null && Store.NextBake()==null && Store.InBowl==0 && run.Pending==0)
                return TaskText($"손님 {Store.Completed}/{Store.Guests}",$"진열 {Store.OnDisplay}개","  ·  ");
            if (Store.OnDisplay==Store.Capacity) return TaskText("진열대가","가득 찼어요");
            if (Store.Sample) return TaskText("치즈빵 한 개는","무료예요");
            if (direction==WorkPlace.Board)
            {
                if (Store.Problem==BakeProblem.Locked) return TaskText("노트에서","레시피 배우기");
                if (Store.Problem==BakeProblem.Funds || Store.Problem==BakeProblem.Full) return TaskText("개수를","줄여 주세요");
                var match=Store.Match(run.Plan);
                return match==null ? "반죽대로" : TaskText(BowlName(match),"반죽하기");
            }
            if (ShopRun.Pantry(direction))
            {
                int missing=run.Missing(direction);
                if (missing>1) return TaskText(IngredientName(ShopRun.Type(direction)),"꾹 누르면 "+missing+"개");
                if (direction==WorkPlace.Flour) return TaskText("밀가루 자루를","눌러요");
                if (direction==WorkPlace.Milk) return "우유를 더해요";
                return "달걀을 담아요";
            }
            if (run.Pending>0) return "담으러 가는 중";
            if (Store.InBowl>0 && Store.MixResult==null) return "재료 확인하기";
            return TaskText($"진열 {Store.OnDisplay}/{Store.Capacity}",$"손님 {Store.Completed}/{Store.Guests}","  ·  ");
        }

        void RefreshBar()
        {
            UpdateMissionButton();
            automationLabel.text=!Store.Continuous ? "가게 장부" : Store.Automatic ? "자동 켜짐" : "자동 꺼짐";
            Surface(manage).Paint(Store.Automatic ? Pigment.Mint500 : Pigment.Cream100);
            SetBalance(Store.Cash);
            var first=run.OpeningBatch;
            openingOffer=first.Count>0;
            millOffer=run.CanAskMill;
            guidance.text=Cue(first);
            if (narrowCue)
                tipPaper.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(Touch,guidance.text.Contains("\n") ? U(81) : U(56)));
            bool carrying=run.NextRecipe==Bread.None && (Store.Step==BakeStep.Kneading || Store.Step==BakeStep.Dough);
            var recipe=carrying ? Store.Batch : run.Guide ?? Store.Target;
            var list=run.Plan;
            breadImage.sprite=Concealed(recipe) ? art.Tool("star") : art.MenuPicture(recipe.Id);
            recipeTab.text=run.NextRecipe==Bread.None ? "레시피" : "예약";
            recipeLabel.text=BowlName(recipe);
            number.text=(carrying ? Store.Count : Store.Portions)+"개";
            for(int i=0; i<3; i++)
            {
                int need=ShopRun.Measure(recipe.Ingredients,(Ingredient)i);
                int held=carrying ? need : ShopRun.Measure(Store.Bowl,(Ingredient)i);
                int plan=ShopRun.Measure(list,(Ingredient)i);
                int shown=carrying ? held : plan;
                ratios[i].text=need>0 ? shown+"/"+need : shown.ToString();
                Surface(bins[i]).Paint(held>0 && held==need ? Pigment.Mint500 : Pigment.Cream100,plan>held);
                checks[i].gameObject.SetActive(held>0 && held==need);
            }
            bool waiting=Store.Customer==BuyerStep.Waiting;
            var action=ThumbAction();
            string actionText=millOffer ? "무료 반죽" : openingOffer ? "첫 판 자동" : Store.CanServe ?
                Store.WindowOrder(Store.Wanted,Store.Price(Store.Wanted))>0 ? "세트 건네기" : "빵 건네기" :
                action==WorkPlace.Board ? (run.Choices().Multiple ? "빵 고르기" : "반죽하기") :
                action==WorkPlace.Oven ? Store.Step==BakeStep.Dough ? "화덕에 넣기" : "빵 꺼내기" :
                action==WorkPlace.Display ? "진열하기" :
                Store.CanClose ? "오늘 결산" : Store.CanOpen ? "문 열기" :
                Store.Deal>0 ? "깎아 팔기" : run.Guide==null && Store.InBowl>0 ? "재료 수정" : waiting ? "손님 응대" : Store.InBowl>0 || ShopRun.Pantry(run.Current) ? "재료 수정" :
                run.Pending>0 ? (run.ManualRoute ? "이동 취소" : "자동 끄기") :
                Store.Hours==ShopHours.Preparing ? "주문 예상" : "영업 현황";
            if (gateLabel.text!=actionText) gate.CancelPress();
            gateLabel.text=actionText;
            bool ticketOn=Store.Customer==BuyerStep.Looking || Store.Customer==BuyerStep.Waiting ||
                Store.Customer==BuyerStep.Leaving && Store.LastSale!=Bread.None;
            ticket.gameObject.SetActive(ticketOn);
            if (ticketOn)
            {
                var id=Store.Wanted==Bread.None ? Store.LastSale : Store.Wanted;
                hotLoaf.sprite=art.MenuPicture(id);
                ticketInfo.text=TicketLine(id,waiting);
            }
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
            if (priorCounter.deal>0 && now.deal==0) gateRest=GateRest;
            DrawCards(room);
            DrawTrade(room,dt);
            var nextStation=run.Suggest();
            var planned=run.Current;
            int wait=Store.Continuous && Store.Customer==BuyerStep.Waiting ?
                (BakeryBusiness.Visit+BakeryBusiness.Patience-Store.VisitTime+999)/1000 : 0;
            int carried=Store.Delivery.count+Store.PreviousBatches;
            var ticketState=wait>0 ? run.Ticket : TicketPrep.Missing;
            if (millOffer!=run.CanAskMill || shownTicket!=ticketState || priorSide!=Store.SideBatch.count || priorCarried!=carried || priorWait!=wait || priorManual!=run.ManualRoute ||
                priorReservation!=run.NextRecipe ||
                nextStation!=direction || run.Reached!=WorkPlace.Floor || savedStep!=(int)Store.Step ||
                priorCounter!=now || wasWorking!=run.IsWorking || queueTip!=planned)
            {
                shownTicket=ticketState;
                priorSide=Store.SideBatch.count;
                priorReservation=run.NextRecipe;
                priorCarried=carried;
                priorWait=wait;
                if (priorCounter!=now)
                {
                    ticket.CancelPress();
                    if (priorCounter.day!=now.day || priorCounter.guest!=now.guest)
                        gate.CancelPress();
                    priorCounter=now;
                }
                priorManual=run.ManualRoute;
                direction=nextStation;
                savedStep=(int)Store.Step;
                wasWorking=run.IsWorking;
                queueTip=planned;
                RefreshBar();
            }
            FitMissionButton(room);
            var stop=planned==WorkPlace.Floor ? direction : planned;
            bool mark=!Arranging && !openingOffer && !millOffer && stop!=WorkPlace.Floor && !run.IsWorking && !(stop==WorkPlace.Oven && Store.Step==BakeStep.InOven);
            nextMarker.gameObject.SetActive(mark);
            if (mark)
            {
                var centre=lensPosition(room,stop);
                // Keep the pointer between the jars, never on top of the ingredient.
                if (ShopRun.Pantry(stop)) centre.x+=stop==WorkPlace.Egg ? -U(40) : U(40);
                float offset=stop==WorkPlace.Board || stop==WorkPlace.Display ? U(62) : U(45);
                float y=Mathf.Min(centre.y+offset+Mathf.Sin(4.7f*time)*3,Safe.sizeDelta.y-IconSize-U(20));
                var goal=(RectTransform)missionButton.transform;
                if (missionButton.gameObject.activeSelf && centre.x<goal.sizeDelta.x+U(23) &&
                    Mathf.Abs(Safe.sizeDelta.y-y+goal.anchoredPosition.y)<goal.sizeDelta.y*.5f+U(23))
                    centre.x=goal.sizeDelta.x+U(23);
                bool visible=centre.x>=U(21) && centre.x<=Safe.sizeDelta.x-U(21) && y>=ActionHeight+U(22);
                nextMarker.gameObject.SetActive(visible);
                Place(nextMarker.transform,0,0,centre.x,y,U(42),U(42));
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
                float half=U(135);
                float cx=Mathf.Clamp((spot.x-last.xMin)/scale,IconSize+Gap+half,Safe.sizeDelta.x-half);
                float h=Mathf.Max(Touch,U(70));
                Place(ticket.transform,0,1,cx,-Mathf.Max(IconSize,U(68))-Gap-h/2,2*half,h);
                ticket.gameObject.SetActive(Store.Customer!=BuyerStep.Leaving ||
                    Store.VisitTime < -BakeryBusiness.Exit/3);
            }
        }

        float CardWidth => U(59);
        float CardHeight => U(51);
        void DrawCards(BakehouseView room)
        {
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
                var picture=art.MenuPicture(id);
                if (cardBreads[i].sprite!=picture) cardBreads[i].sprite=picture;
                bool ready=Store.InCase(place);
                if (cardChecks[i].gameObject.activeSelf!=ready) cardChecks[i].gameObject.SetActive(ready);
                Vector2 at=((Vector2)room.WindowPoint(spot.X,.17f,spot.Z)-last.min)/scale;
                // Keep both tickets in reading order even when the guest is outside
                // the zoomed viewport. Reserve room for the remaining card and stay
                // clear of the cash register and the bottom row of controls.
                float edge=CardWidth*.5f;
                float inset=raisedLayout && Store.Continuous ? Mathf.Max(Touch,U(94))+Gap : 0;
                float right=Safe.sizeDelta.x-inset-edge-2-(cards.Length-i-1)*(CardWidth+1);
                at.x=Mathf.Clamp(at.x,Mathf.Max(edge+IconSize+Gap,free),right);
                float strip=Mathf.Max(IconSize,U(68))+Mathf.Max(Touch,U(70))+2*Gap;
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
