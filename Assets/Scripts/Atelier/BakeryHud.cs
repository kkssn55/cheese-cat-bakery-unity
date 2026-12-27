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
        UnityAction persist, rush, audioSwitch;
        Action<float> chime;
        Action<Foley> foley;
        RectTransform service;
        Text calendar, tillGold, guidance, recipeLabel, number, gateLabel, minutesLeft, ticketInfo;
        Button gate, ticket;
        readonly Button[] bins = new Button[3];
        Image hotLoaf, nextMarker, timerPaper, timedFill, breadImage;
        // What the guests waiting in line will ask for, held up in front of them.
        readonly Image[] cards = new Image[GuestLine.Places-1];
        readonly Image[] cardBreads = new Image[GuestLine.Places-1];
        readonly Image[] cardChecks = new Image[GuestLine.Places-1];
        readonly Image[] supplies = new Image[3];
        readonly Text[] ratios = new Text[3];
        readonly Image[] checks = new Image[3];
        bool quietBook, soundOn;
        float noticeLeft;
        string note;
        int savedStep = -1, lastSecond = -1;
        WorkPlace direction;
        Text automationLabel;
        enum Page { Floor, Policy, Book, Portions, Ledger, Equipment, Price, Customer, Summary, Breakdown, Options,
            Tips, Upgrade, ReadOnly, Return, Mission, Growth, Contract, Team, Duties, Dispatch, Street, Transfer }
        Page page;
        Image sheet;
        public bool Blocked => page!=Page.Floor;
        Bread chosenBread;
        int offset;
        FitOut selection;

        static RectTransform Stretch(Transform parent,string name)
        {
            var obj=Box(parent,name);
            obj.anchorMin=Vector2.zero;
            obj.anchorMax=Vector2.one;
            obj.sizeDelta=Vector2.zero;
            return obj;
        }

        Image Art(Transform parent,Sprite sprite,float x,float y,float w,float h,bool preserve=true)
        {
            var picture=Picture(parent,sprite.name,sprite);
            Place(picture.transform,.5f,.5f,x,y,w,h);
            picture.preserveAspect=preserve;
            return picture;
        }

        Text InkAt(Transform parent,string message,int font,float x,float y,float w,float h,
            TextAnchor align=TextAnchor.MiddleCenter)
        {
            var label=Caption(parent,message,font,0,0,1,1);
            Place(label.transform,.5f,.5f,x,y,w,h);
            label.alignment=align;
            return label;
        }

        Button Paper(Transform parent,string id,Sprite sprite,UnityAction call,float x,float y,float w,float h,
            string text=null,int size=17)
        {
            var hit=Press(parent,id,sprite,call);
            // A newly bound row may already be sold out or selected. Apply its state
            // on the first frame instead of fading the paper under static lettering.
            var palette=hit.colors;
            palette.fadeDuration=0;
            hit.colors=palette;
            Place(hit.transform,.5f,.5f,x,y,w,h);
            if (text!=null) Caption(hit.transform,text,size,.18f,.20f,.90f,.75f);
            return hit;
        }

        public void ConnectBakery(ShopRun owner,UnityAction save,Action<float> tone,Action<Foley> cue,UnityAction challenge,
            UnityAction back,UnityAction audio)
        {
            run=owner;
            persist=save;
            rush=challenge;
            chime=tone;
            foley=cue;
            audioSwitch=audio;
            service=Layer("Storefront");
            var home=Press(welcome,"Return to bakery",art.mint,back);
            Place(home.transform,1,0,-66,34,118,51);
            Caption(home.transform,"가게로",17,.24f,.2f,.86f,.76f);

            var day=Press(service,"Day",art.honey,()=>ShowPage(Page.Ledger));
            Place(day.transform,0,1,80,-30,151,51);
            calendar=InkAt(day.transform,"",16,-21,-2,43,23);
            Art(day.transform,art.coin,12,-2,20,20);
            tillGold=InkAt(day.transform,"",17,46,-2,39,24);
            var help=Picture(service,"Task",art.Tool("pill_green_long"));
            Place(help.transform,.5f,1,-4,-30,179,44);
            guidance=Caption(help.transform,"",16,.114f,.18f,.942f,.765f);
            var manage=Press(service,"Ledger",art.mint,()=>ShowPage(Store.Continuous ? Page.Policy : Page.Ledger));
            Place(manage.transform,1,1,-107,-30,99,51);
            automationLabel=Caption(manage.transform,"가게 장부",16,.19f,.18f,.91f,.78f);
            var options=Press(service,"Options",art.Tool("gear"),()=>ShowPage(Page.Options));
            Place(options.transform,1,1,-29,-30,50,50);
            options.image.preserveAspect=true;

            // Below the rail and the buttons, so a guest never covers anything to tap.
            for (int i=0; i<cards.Length; i++)
            {
                cards[i]=Picture(service,"Next order "+(i+1),art.Tool("tab"));
                cardBreads[i]=Art(cards[i].transform,art.MenuPicture(Bread.Cheese),0,-2,23,19);
                cardChecks[i]=Art(cards[i].transform,art.Tool("check"),11,8,13,13);
                cards[i].gameObject.SetActive(false);
            }
            var rail=Picture(service,"Baking bench",art.Tool("tray"));
            Place(rail.transform,0,0,188,36,370,70);
            var recipe=Paper(rail.transform,"Recipes",art.mint,OpenBook,-129,2,101,57);
            breadImage=Art(recipe.transform,art.MenuPicture(Bread.Cheese),-16,8,24,20);
            InkAt(recipe.transform,"레시피",14,15,6,39,18);
            recipeLabel=InkAt(recipe.transform,"",16,4,-11,78,19);
            for(int k=0; k<3; k++)
            {
                var item=(WorkPlace)(k+1);
                float x=-45+63*k;
                var tap=Press<PantryButton>(rail.transform,"Bin "+item,art.Tool("tab"),()=>Order(item));
                tap.Measure=()=>Order(item,true);
                Place(tap.transform,.5f,.5f,x,2,59,55);
                bins[k]=tap;
                supplies[k]=Art(tap.transform,art.Tool(new[] { "flour","milk","egg" }[k]),0,7,32,29);
                ratios[k]=InkAt(tap.transform,"",16,0,-14,43,19);
                checks[k]=Art(tap.transform,art.Tool("check"),18,14,18,18);
            }
            var count=Paper(rail.transform,"Batch",art.Tool("tab_on"),()=>ShowPage(Page.Portions),146,2,60,55);
            InkAt(count.transform,"수량",14,0,7,40,18);
            number=InkAt(count.transform,"",18,0,-12,41,23);

            AddMissionButton();
            gate=Press(service,"Shop door",art.honey,DoorAction);
            Place(gate.transform,1,0,-63,39,117,54);
            gateLabel=Caption(gate.transform,"",18,.187f,.2f,.9f,.76f);
            nextMarker=Picture(service,"Next stop",art.paw);
            nextMarker.preserveAspect=true;
            timerPaper=Picture(service,"Baking",art.bar);
            timedFill=Picture(timerPaper.transform,"Bread rising",stripes);
            timedFill.type=Image.Type.Filled;
            timedFill.fillMethod=Image.FillMethod.Horizontal;
            Place(timedFill.transform,0,0,81,22,46,16);
            minutesLeft=Caption(timerPaper.transform,"",16,.69f,.25f,.91f,.56f);
            ticket=Press(service,"Order",art.speech,CustomerPage);
            ticket.image.type=Image.Type.Sliced;
            ticket.image.pixelsPerUnitMultiplier=art.speech.rect.height/57;
            hotLoaf=Art(ticket.transform,art.MenuPicture(Bread.Cheese),-53,1,32,30);
            ticketInfo=InkAt(ticket.transform,"",16,10,1,94,23);
        }

        public void MainStore(bool blockedSave)
        {
            quietBook=blockedSave;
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
            note=why;
            noticeLeft=2.3f;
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
        int priorDeal;
        void DoorAction()
        {
            if (gateRest>0) return;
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
            else ShowPage(Page.Ledger);
        }

        static string Gold(int value) => value<10000 ? value.ToString() :
            value>=100000000 ? (value/100000000f).ToString("0.#")+"억" :
            (value/10000f).ToString(value>=100000 ? "0" : "0.#")+"만";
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
            return Store.Problem==BakeProblem.None && direction==WorkPlace.Board ? WorkPlace.Board : WorkPlace.Floor;
        }

        string RefillCue()
        {
            if (run.HoldingBowl) return "직접 준비 · 바닥 탭 해제";
            var next=Store.Refill();
            if (next.Count>0) return Name(next.Id)+" "+next.Count+"개 반죽";
            if (next.Problem==BakeProblem.Full) return "진열 공간 대기";
            if (next.Problem==BakeProblem.Funds) return "재료비 부족";
            return "목표 충족 · 판매 대기";
        }

        bool priorManual;
        int priorDay, priorWait;
        string Cue()
        {
            if (noticeLeft>0) return note;
            if (Store.Deal>0) return Gold(Store.Price(Store.Wanted))+"골드는 비싸대요";
            if (Store.PreviousBatches>0) return "이전 화덕에서 굽는 중";
            if (Store.Step==BakeStep.Ready && Store.RunnerCanCollect) return "직접 꺼내거나 알바에게";
            if (!Store.Delivery.Empty && Store.Step==BakeStep.Empty && !run.ManualRoute)
                return StaffName(Store.Runner)+" · "+Store.Delivery.count+"개 진열 중";
            if (Store.Automatic && !run.ManualRoute)
            {
                if (Store.Step==BakeStep.InOven) return "굽는 중 · 다음은 꺼내기";
                if (Store.Step==BakeStep.Empty && Store.InBowl==0 && Store.Trial==null)
                    return RefillCue();
            }
            if (Store.CanClose) return "오늘의 매출을 확인해요";
            if (Store.Step==BakeStep.Kneading) return Store.Batch.Name+" 반죽 중";
            if (Store.Step==BakeStep.OnTray) return Store.Batch.Name+" "+Store.Count+"개 진열";
            if (Store.Step==BakeStep.Dough) return "화덕에 넣어요";
            if (Store.Step==BakeStep.Ready) return "빵 꺼내기";
            if (run.Pending>0 && ShopRun.Pantry(run.Current))
                return IngredientName(ShopRun.Type(run.Current))+" 가지러 가는 중";
            if (Store.Step==BakeStep.InOven && run.Pending==0)
                return Store.InBowl>0 ? "다음 반죽 준비 중" :
                    Store.Trial!=null || Store.NextBake()!=null ? "다음은 "+BowlName(Store.Target) : "마지막 판을 구워요";
            if (Store.Customer==BuyerStep.Waiting && Store.Stock(Store.Wanted)>0) return "손님 예산은 "+Store.Limit+"골드";
            if (Store.InBowl>0 && run.Guide==null) return "수량에서 재료를 빼요";
            if (Store.CanOpen && Store.InBowl==0 && run.Pending==0) return "진열 "+Store.OnDisplay+"개  ·  문 열기";
            if (Store.Trial==null && Store.NextBake()==null && Store.InBowl==0 && run.Pending==0)
                return $"손님 {Store.Completed}/{Store.Guests}  ·  진열 {Store.OnDisplay}개";
            if (Store.OnDisplay==Store.Capacity) return "진열대가 가득 찼어요";
            if (Store.Sample) return "치즈빵 한 개는 무료예요";
            if (direction==WorkPlace.Board)
            {
                if (Store.Problem==BakeProblem.Locked) return "노트에서 레시피 배우기";
                if (Store.Problem==BakeProblem.Funds || Store.Problem==BakeProblem.Full) return "개수를 줄여 주세요";
                var match=Store.Match(run.Plan);
                return match==null ? "반죽대로" : BowlName(match)+" 반죽하기";
            }
            if (ShopRun.Pantry(direction))
            {
                int missing=run.Missing(direction);
                if (missing>1) return IngredientName(ShopRun.Type(direction))+" 꾹 누르면 "+missing+"개";
                if (direction==WorkPlace.Flour) return "밀가루 자루를 눌러요";
                if (direction==WorkPlace.Milk) return "우유를 더해요";
                return "달걀을 담아요";
            }
            if (run.Pending>0) return "담으러 가는 중";
            if (Store.InBowl>0 && Store.MixResult==null) return "재료 확인하기";
            return $"진열 {Store.OnDisplay}/{Store.Capacity}  ·  손님 {Store.Completed}/{Store.Guests}";
        }

        void RefreshBar()
        {
            UpdateMissionButton();
            automationLabel.text=!Store.Continuous ? "가게 장부" : Store.Automatic ? "자동 켜짐" : "자동 꺼짐";
            calendar.text=Store.Day<100 ? Store.Day+"일차" : Gold(Store.Day)+"일";
            tillGold.text=Gold(Store.Cash);
            guidance.text=Cue();
            bool carrying=Store.Step==BakeStep.Kneading || Store.Step==BakeStep.Dough;
            var recipe=carrying ? Store.Batch : run.Guide ?? Store.Target;
            var list=run.Plan;
            breadImage.sprite=Concealed(recipe) ? art.Tool("pin_star") : art.MenuPicture(recipe.Id);
            recipeLabel.text=BowlName(recipe);
            number.text=(carrying ? Store.Count : Store.Portions)+"개";
            for(int i=0; i<3; i++)
            {
                int need=ShopRun.Measure(recipe.Ingredients,(Ingredient)i);
                int held=carrying ? need : ShopRun.Measure(Store.Bowl,(Ingredient)i);
                int plan=ShopRun.Measure(list,(Ingredient)i);
                int shown=carrying ? held : plan;
                ratios[i].text=need>0 ? shown+"/"+need : shown.ToString();
                bins[i].image.sprite=art.Tool(plan>held || held>0 ? "tab_on" : "tab");
                checks[i].gameObject.SetActive(held>0 && held==need);
                supplies[i].color=plan>held ? new Color(1,.82f,.63f) : Color.white;
            }
            bool waiting=Store.Customer==BuyerStep.Waiting;
            var action=ThumbAction();
            gate.image.sprite=action!=WorkPlace.Floor || Store.CanOpen || Store.CanClose || waiting ? art.honey : art.mint;
            gateLabel.text=action==WorkPlace.Board ? "반죽하기" :
                action==WorkPlace.Oven ? Store.Step==BakeStep.Dough ? "화덕에 넣기" : "빵 꺼내기" :
                action==WorkPlace.Display ? "진열하기" :
                Store.CanClose ? "오늘 결산" : Store.CanOpen ? "문 열기" :
                Store.Deal>0 ? "깎아 팔기" : run.Guide==null && Store.InBowl>0 ? "재료 수정" : waiting ? "손님 응대" : Store.InBowl>0 || ShopRun.Pantry(run.Current) ? "재료 수정" :
                run.Pending>0 ? (run.ManualRoute ? "이동 취소" : "자동 끄기") :
                Store.Hours==ShopHours.Preparing ? "주문 예상" : "영업 현황";
            bool ticketOn=Store.Customer==BuyerStep.Looking || Store.Customer==BuyerStep.Waiting ||
                Store.Customer==BuyerStep.Leaving && Store.LastSale!=Bread.None;
            ticket.gameObject.SetActive(ticketOn);
            if (ticketOn)
            {
                var id=Store.Wanted==Bread.None ? Store.LastSale : Store.Wanted;
                hotLoaf.sprite=art.MenuPicture(id);
                ticketInfo.text=Store.Wanted==Bread.None ? "+"+Store.LastPrice+" 골드" :
                    priorWait>0 ? (Store.Stock(id)>0 ? Store.Limit+"골드" : Name(id))+" "+priorWait+"초" :
                    waiting && Store.Stock(id)>0 ? Store.Limit+"골드까지요" : Name(id)+" 주세요";
            }
        }

        int priorCarried;
        public void DrawBakery(BakehouseView room,float time,float dt,bool audible)
        {
            soundOn=audible;
            if (Blocked) return;
            if (lastRailWidth!=Safe.sizeDelta.x) FitMissionButton();
            if (noticeLeft>0)
            {
                noticeLeft-=dt;
                if (noticeLeft<=0) savedStep=-1;
            }
            if (gateRest>0) gateRest-=dt;
            if (priorDeal>0 && Store.Deal==0) gateRest=GateRest;
            priorDeal=Store.Deal;
            DrawCards(room);
            var nextStation=run.Suggest();
            var planned=run.Current;
            int wait=Store.Continuous && Store.Customer==BuyerStep.Waiting ?
                (BakeryBusiness.Visit+BakeryBusiness.Patience-Store.VisitTime+999)/1000 : 0;
            int carried=Store.Delivery.count+Store.PreviousBatches;
            if (priorCarried!=carried || priorWait!=wait || priorDay!=Store.Day || priorManual!=run.ManualRoute ||
                nextStation!=direction || run.Reached!=WorkPlace.Floor || savedStep!=(int)Store.Step ||
                priorBuyer!=Store.Customer || wasWorking!=run.IsWorking || queueTip!=planned)
            {
                priorCarried=carried;
                priorWait=wait;
                priorDay=Store.Day;
                priorManual=run.ManualRoute;
                direction=nextStation;
                savedStep=(int)Store.Step;
                priorBuyer=Store.Customer;
                wasWorking=run.IsWorking;
                queueTip=planned;
                RefreshBar();
            }
            var stop=planned==WorkPlace.Floor ? direction : planned;
            bool mark=stop!=WorkPlace.Floor && !run.IsWorking && !(stop==WorkPlace.Oven && Store.Step==BakeStep.InOven);
            nextMarker.gameObject.SetActive(mark);
            if (mark)
            {
                var centre=lensPosition(room,stop);
                // Keep the pointer between the jars, never on top of the ingredient.
                if (ShopRun.Pantry(stop)) centre.x+=stop==WorkPlace.Egg ? -27 : 27;
                float offset=stop==WorkPlace.Board || stop==WorkPlace.Display ? 41 : 26;
                float y=Mathf.Min(centre.y+offset+Mathf.Sin(4.7f*time)*3,Safe.sizeDelta.y-69);
                nextMarker.sprite=planned==WorkPlace.Floor ? art.paw : art.Tool("pin_star");
                Place(nextMarker.transform,0,0,centre.x,y,29,31);
            }
            // Only one strip for the next action or the clock. The mouth of
            // the oven stays visible and tappable while the loaf rises.
            bool baking=Store.Step==BakeStep.InOven && noticeLeft<=0;
            timerPaper.gameObject.SetActive(baking);
            guidance.transform.parent.gameObject.SetActive(!baking);
            if (baking)
            {
                Place(timerPaper.transform,.5f,1,-4,-30,164,55);
                timedFill.fillAmount=1f-(float)Store.Remaining/Store.BatchTime;
                int seconds=(Store.Remaining+999)/1000;
                if (seconds!=lastSecond) { minutesLeft.text=seconds+"초"; lastSecond=seconds; }
            }
            if (ticket.gameObject.activeSelf)
            {
                // Keep the price and order above the till. Leave the entire display,
                // the guest's face and the stock visible while the customer decides.
                var spot=room.WindowPoint(3.7f,1.25f,.85f);
                float cx=Mathf.Clamp((spot.x-last.xMin)/scale,88,Safe.sizeDelta.x-88);
                Place(ticket.transform,0,1,cx,-91,168,57);
                ticket.gameObject.SetActive(Store.Customer!=BuyerStep.Leaving ||
                    Store.VisitTime < -BakeryBusiness.Exit/3);
            }
        }

        const float CardWidth=33, CardHeight=28;
        void DrawCards(BakehouseView room)
        {
            // The widest shop is drawn small enough for the two cards to touch.
            float free=float.NegativeInfinity;
            for (int i=0; i<cards.Length; i++)
            {
                int place=i+1;
                var spot=GuestLine.At(place,Store.VisitTime);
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
                at.x=Mathf.Max(at.x,free);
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
        BuyerStep priorBuyer;
        bool wasWorking;
    }
}
