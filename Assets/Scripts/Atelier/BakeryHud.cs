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
        UnityAction persist, audioSwitch;
        Action<float> chime;
        RectTransform service;
        Text calendar, tillGold, guidance, recipeLabel, number, gateLabel, minutesLeft, ticketInfo;
        Button gate, ticket;
        readonly Button[] bins = new Button[3];
        Image hotLoaf, nextMarker, timerPaper, timedFill, breadImage;
        readonly Image[] supplies = new Image[3];
        readonly Text[] ratios = new Text[3];
        readonly Image[] checks = new Image[3];
        bool quietBook, soundOn;
        float noticeLeft;
        string note;
        int savedStep = -1, lastSecond = -1;
        WorkPlace direction;
        enum Page { Floor, Book, Portions, Ledger, Equipment, Price, Customer, Summary, Breakdown, Options, Tips, Upgrade, ReadOnly, Market, Goals, Network, Trays, Mix, MixRecipe, Table, TableMenu,
            Desk, Supplies, StockLot, Replenish, People, Shifts, Decor, Progress, Books, WelcomeBack,
            Calendar, Season, Ending, Patrons }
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
            Place(hit.transform,.5f,.5f,x,y,w,h);
            if (text!=null) Caption(hit.transform,text,size,.055f,.14f,.945f,.88f);
            Dress(hit,sprite);
            return hit;
        }

        Text goalProgress,goalLabel,deskLabel;
        RectTransform prepBench,liveBench,closingBench;
        readonly Image[] forecastIcons=new Image[3];
        readonly Text[] forecastCounts=new Text[3];
        readonly Bread[] forecastBread=new Bread[3];
        Button marketButton,planTrays;
        readonly Button[] ovens=new Button[2];
        readonly Text[] bells=new Text[2];
        readonly Image[] ovenIcons=new Image[2];
        Text marketLabel,closeLabel;
        int second=-1, previousBell=-1;
        public bool OnStreet => page==Page.Network;

        public void ConnectBakery(ShopRun owner,UnityAction save,Action<float> tone,UnityAction audio)
        {
            run=owner;
            persist=save;
            audioSwitch=audio;
            chime=tone;
            service=Layer("Storefront");
            BindPapers();
            BuildReservations();
            var day=Press(service,"Ledger",art.honey,()=>ShowPage(Store.Hours==ShopHours.Closed ? Page.Summary : Page.Ledger));
            Cloth(day.image,Color.white);
            Place(day.transform,0,1,74,-30,142,51);
            Art(day.transform,art.Tool("calendar"),-57,11,17,17);
            calendar=InkAt(day.transform,"",16,-26,11,45,21);
            Art(day.transform,art.coin,7,11,17,17);
            tillGold=InkAt(day.transform,"",16,41,11,49,21);
            Art(day.transform,art.heart,-57,-9,16,16);
            fame=Meter(day.transform,-6,-9,FameBar,9,0,BarLeaf);
            fameLabel=InkAt(day.transform,"",15,50,-9,30,19);
            var help=Press(service,"Management",linen,OpenDesk).image;
            Cloth(help,Biscuit);
            newsCard=help.transform;
            newsIcon=Art(help.transform,art.Tool("calendar"),-70,2,24,24);
            deskLabel=InkAt(help.transform,"",14,12,10,134,18);
            guidance=InkAt(help.transform,"",15,12,-9,134,19);
            planTrays=Press(service,"Plan trays",art.mint,PlanTrays);
            Cloth(planTrays.image,Butter);
            Place(planTrays.transform,.5f,1,23,-30,115,52);
            Art(planTrays.transform,art.Tool("brick_oven"),-36,0,30,27);
            InkAt(planTrays.transform,"첫 두 판\n고르기",15,18,0,68,40);
            SplitNews(false);
            var goals=Press(service,"Goals",art.mint,()=>ShowPage(Page.Goals));
            Cloth(goals.image,Sage);
            Place(goals.transform,1,1,-108,-30,101,52);
            goalProgress=InkAt(goals.transform,"",16,0,10,83,19);
            goalLabel=InkAt(goals.transform,"",14,0,-8,88,18);
            var options=Press(service,"Options",art.Tool("gear"),()=>ShowPage(Page.Options));
            Place(options.transform,1,1,-29,-30,50,50);
            options.image.preserveAspect=true;

            var rail=Picture(service,"Baking bench",art.Tool("tray"));
            Cloth(rail,Color.white,56);
            Place(rail.transform,0,0,161.5f,37,319,70);
            prepBench=Stretch(rail.transform,"Forecast");
            liveBench=Stretch(rail.transform,"Kitchen");
            closingBench=Stretch(rail.transform,"After closing");
            var recipe=Paper(rail.transform,"Recipes",art.mint,OpenBook,-110,2,89,55);
            breadImage=Art(recipe.transform,art.MenuPicture(Bread.Loaf),-22,10,22,19);
            InkAt(recipe.transform,"레시피",14,12,10,43,18);
            recipeLabel=InkAt(recipe.transform,"",15,0,-9,78,19);
            for(int k=0;k<3;k++)
            {
                int index=k;
                float px=-28+71*k;
                var item=(WorkPlace)(k+1);
                var prediction=Paper(prepBench,"Forecast "+k,art.Tool("tab"),()=>Select(forecastBread[index]),px,2,68,56);
                forecastIcons[k]=Art(prediction.transform,art.MenuPicture(Bread.Loaf),0,10,36,27);
                forecastCounts[k]=InkAt(prediction.transform,"",14,0,-13,61,19);
                float x=-37+53*k;
                var tap=Press<PantryButton>(liveBench,"Bin "+item,art.Tool("tab"),()=>Order(item));
                tap.Measure=()=>Order(item,true);
                Place(tap.transform,.5f,.5f,x,2,52,55);
                bins[k]=tap;
                supplies[k]=Art(tap.transform,art.Tool(new[] { "flour","milk","egg" }[k]),0,10,30,25);
                ratios[k]=InkAt(tap.transform,"",16,0,-12,43,19);
                checks[k]=Art(tap.transform,art.Tool("check"),15,14,17,17);
            }
            var count=Paper(liveBench,"Batch",art.honey,()=>OpenMix(),123,2,53,55);
            InkAt(count.transform,"조합",15,0,11,40,18);
            number=InkAt(count.transform,"",16,0,-8,41,21);
            closeLabel=InkAt(closingBench,"",16,47,0,201,44);

            marketButton=Press(service,"Stockroom",art.mint,Stockroom);
            Cloth(marketButton.image,Biscuit);
            Place(marketButton.transform,1,0,-159,38,67,54);
            marketLabel=InkAt(marketButton.transform,"",16,0,1,49,26);
            gate=Press(service,"Shop door",art.honey,DoorAction);
            Place(gate.transform,1,0,-63,39,117,54);
            Instant(gate);
            gateLabel=Caption(gate.transform,"",18,.055f,.15f,.945f,.89f);
            nextMarker=Picture(service,"Next stop",art.paw);
            nextMarker.preserveAspect=true;
            timerPaper=Picture(service,"Baking",art.bar);
            timedFill=Picture(timerPaper.transform,"Bread rising",shopStripes);
            timedFill.type=Image.Type.Filled;
            timedFill.fillMethod=Image.FillMethod.Horizontal;
            Place(timedFill.transform,0,0,81,22,46,16);
            minutesLeft=Caption(timerPaper.transform,"",16,.69f,.25f,.91f,.56f);
            for (int i=0;i<2;i++)
            {
                int slot=i;
                var pan=ovens[i]=Press(service,"Oven "+i,art.mint,()=>OvenTap(slot));
                Place(pan.transform,.5f,1,-49+86*i,-30,84,53);
                ovenIcons[i]=Art(pan.transform,art.Tool("brick_oven"),-16,-2,22,21);
                bells[i]=InkAt(pan.transform,"",15,14,-2,39,25);
                pan.gameObject.SetActive(false);
            }
            ticket=Press(service,"Order",art.speech,CustomerPage);
            ticket.image.type=Image.Type.Sliced;
            ticket.image.pixelsPerUnitMultiplier=art.speech.rect.height/57;
            hotLoaf=Art(ticket.transform,art.MenuPicture(Bread.Cheese),-57,1,28,28);
            ticketInfo=InkAt(ticket.transform,"",16,11,1,103,23);
            patience=Meter(ticket.transform,0,-9,76,8,0,BarLeaf);
            patronIcon=Art(ticket.transform,art.heart,48,-7,17,17);
        }

        public void MainStore(bool blockedSave)
        {
            quietBook=blockedSave;
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
            if (welcome) welcome.gameObject.SetActive(false);
            if (shop) shop.gameObject.SetActive(false);
#endif
            noticeLeft=0;
            ShowPage(quietBook ? Page.ReadOnly : Store.Hours==ShopHours.Closed ? Page.Summary : Page.Floor);
        }
        // A book that cannot be saved still settles its day: the warning belongs to the entrance.
        public void CloseDay()
        {
            noticeLeft=0;
            ShowPage(Page.Summary);
        }
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
        public void Challenge()
        {
            RemoveSheet();
            page=Page.Floor;
            service.gameObject.SetActive(false);
            Show(false);
        }

#endif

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
        public void Order(WorkPlace target,bool measured=false)
        {
            if (Blocked) return;
            noticeLeft=0;
            if (Store.Hours==ShopHours.Closed) { ShowPage(Page.Summary); return; }
            if (ShopRun.TableStop(target)) { VisitTable(target-WorkPlace.Window); return; }
            if (Store.TableRun>=0)
            {
                if (target==WorkPlace.PickUp || target==WorkPlace.Display) run.ResumeTable();
                else Notify((Store.TableRun+1)+"번 테이블로 가져가요");
                return;
            }
            if (ShopRun.Service(target))
            {
                if (!run.Queue(target)) Notify(run.Notice ?? "영업이 끝났어요");
                return;
            }
            if (Store.Hours==ShopHours.Preparing)
            {
                if (target==WorkPlace.Display) ShowPage(Page.Ledger);
                else if (target==WorkPlace.Oven && Store.CanPlanTrays) PlanTrays();
                else if (ShopRun.Pantry(target)) Market();
                else Notify(Store.CanOpen ? "영업을 시작해요" : "재료부터 사요");
                return;
            }
            if (MixingSheet.WouldExceed(run,target) ||
                target==WorkPlace.Board && MixingSheet.Editable(run) &&
                (!Store.Target.Ingredients.Matches(run.Plan) || Store.Problem==BakeProblem.Full))
            {
                OpenMix(target);
                return;
            }
            if (target==WorkPlace.Display && Store.Step!=BakeStep.OnTray && run.Current!=WorkPlace.Oven)
            {
                if (Store.Customer==BuyerStep.Waiting) CustomerPage();
                else ShowPage(Page.Ledger);
                return;
            }
            if (target==WorkPlace.Board && Store.HandsFree && run.Pending==0 && Store.Problem==BakeProblem.Supplies)
            {
                OpenMix();
                return;
            }
            // A tray taken in its golden time has its own notes (SellingFloor).
            if (measured ? run.MeasureBin(target) : run.Queue(target))
            {
                if (target!=WorkPlace.Oven || !run.ClaimedGolden) chime(1+run.Pending*.069f);
            }
            else if (run.Notice!=null) Notify(run.Notice);
            savedStep=-1;
        }

        public void VisitDesk(WorkPlace desk)
        {
            if (desk==WorkPlace.Stockroom) Market();
            else ShowPage(Page.Network);
        }

        void Stockroom()
        {
            if (Store.Hours==ShopHours.Closed) { ShowPage(Page.Summary); return; }
            if (Store.Branches>0) ShowPage(Page.Network);
            else if (Store.Hours==ShopHours.Preparing && !Store.CanOpen) ShowPage(Page.Ledger);
            else Market();
        }

        enum ActionKey { Shop, Open, Gather, Make, Knead, Load, Take, Display, Adjust, Buyer, Ledger, Moving, Deliver, Tomorrow }
        ActionKey NextAction()
        {
            if (Store.Hours==ShopHours.Closed) return ActionKey.Tomorrow;
            if (run.CanCollect) return ActionKey.Take;
            if (run.Pending>0) return ActionKey.Moving;
            if (Store.TableRun>=0) return ActionKey.Deliver;
            if (Store.Hours==ShopHours.Preparing) return Store.CanOpen ? ActionKey.Open : ActionKey.Shop;
            if (Store.Step==BakeStep.Dough) return ActionKey.Load;
            if (Store.Step==BakeStep.OnTray) return ActionKey.Display;
            if (Store.Customer==BuyerStep.Waiting && Store.OrderReady) return ActionKey.Buyer;
            if (!Store.Serving || Store.Step==BakeStep.Kneading) return ActionKey.Ledger;
            if (Store.InBowl>0 && run.Guide!=Store.Target) return ActionKey.Adjust;
            if (Store.FreeOven<0 && run.CanGather) return ActionKey.Gather;
            if (Store.Space==0 || Store.FreeOven<0)
                return Store.Customer==BuyerStep.Waiting && !OrderCovered ?
                    ActionKey.Buyer : ActionKey.Ledger;
            if (Store.InBowl>0 && Store.Problem==BakeProblem.None &&
                run.Guide==Store.MixResult) return ActionKey.Knead;
            if (run.Guide!=null && Store.Supplied(run.Guide.Id,Store.Portions))
                return Store.Portions<=Store.Space ? ActionKey.Make : ActionKey.Adjust;
            if (Store.Wanted!=Bread.None && OrderCovered) return ActionKey.Ledger;
            if (Store.InBowl>0 && !Store.Available(run.Guide.Id)) return ActionKey.Adjust;
            return ActionKey.Shop;
        }

        void OvenTap(int slot)
        {
            var pan=Store.Oven(slot);
            if (pan.Empty)
            {
                if (NextAction()==ActionKey.Make || NextAction()==ActionKey.Load) DoorAction();
                else OpenBook();
                return;
            }
            if (!pan.Ready) { Notify(Name(pan.bread)+" 굽는 중"); return; }
            if (run.Queue(WorkPlace.Oven,slot))
            {
                run.Queue(WorkPlace.Display);
                noticeLeft=0;
                savedStep=-1;
                if (!run.ClaimedGolden) chime(1.34f);
            }
            else Notify(Store.Step==BakeStep.OnTray ? "먼저 빵을 진열해요" : "하던 일을 마쳐요");
        }

        void DoorAction()
        {
            noticeLeft=0;
            switch (NextAction())
            {
                case ActionKey.Shop: Market(NeedPack()); break;
                case ActionKey.Open:
                    if (!Store.Open()) return;
                    Post(1.6f);
                    break;
                case ActionKey.Gather:
                    if (run.Gather()) { savedStep=-1; chime(1.12f); }
                    break;
                case ActionKey.Make:
                    if (run.PrepareBatch()) { savedStep=-1; chime(1.12f); }
                    else OpenMix();
                    break;
                case ActionKey.Knead: Order(WorkPlace.Board); break;
                case ActionKey.Load: Order(WorkPlace.Oven); break;
                case ActionKey.Take: OvenTap(Store.Focus); break;
                case ActionKey.Display: Order(WorkPlace.Display); break;
                case ActionKey.Adjust: OpenMix(); break;
                case ActionKey.Deliver: run.ResumeTable(); savedStep=-1; break;
                case ActionKey.Buyer: CustomerPage(); break;
                case ActionKey.Moving: break;
                case ActionKey.Tomorrow: if (SeasonOver) ShowPage(Page.Ending); else NextDay(); break;
                default: ShowPage(Page.Ledger); break;
            }
        }

        // A group takes three at once: one loaf on the counter does not cover its order.
        bool OrderCovered => Store.Reserved(Store.Request(Store.Completed))>=Store.OrderSize(Store.Completed);
        Bread NeedPack() => Store.InBowl>0 && run.Guide!=null ? run.Guide.Id :
            Store.Hours==ShopHours.Open && Store.Serving && Store.Completed<Store.Guests &&
            !OrderCovered ? Store.Request(Store.Completed) : Store.Target.Id;
        static string Gold(int value) => value<10000 ? value.ToString() :
            value>=100000000 ? (value/100000000f).ToString("0.#")+"억" :
            (value/10000f).ToString(value>=100000 ? "0" : "0.#")+"만";
        static string Name(Bread id) => BakeryMenu.Get(id).Name;
        bool Concealed(Recipe r) => r.Hidden && !Store.Known(r.Id);
        string BowlName(Recipe r) => Concealed(r) ? "숨은 조합" : r.Name;
        static string IngredientName(Ingredient kind) => kind==Ingredient.Flour ? "밀가루" :
            kind==Ingredient.Milk ? "우유" : "달걀";
        string Weather => Store.Weather==Forecast.Sunny ? "맑음" : Store.Weather==Forecast.Rain ? "비" : "쌀쌀함";
        string ForecastTitle => Weather+", "+Name(Store.Trend)+" 인기";

        const int FameBar=78;
        Image fame,patience,newsIcon,patronIcon;
        Text fameLabel;
        Transform newsCard;
        bool newsSplit;

        // Two ovens to fill before opening share the place of the news. The news keeps its picture
        // and one word: an order to accept or an oven to repair is gone once the door is open.
        void SplitNews(bool split)
        {
            newsSplit=split;
            planTrays.gameObject.SetActive(split);
            guidance.gameObject.SetActive(!split);
            Place(newsCard,.5f,1,split ? -65 : -6,-30,split ? 55 : 173,52);
            // The one word of the small card stands clear of the stitches and leaves along the lower edge.
            float picture=split ? 19 : 24;
            Place(newsIcon.transform,.5f,.5f,split ? 0 : -70,split ? 12 : 2,picture,picture);
            Place(deskLabel.transform,.5f,.5f,split ? 0 : 12,split ? -7 : 10,split ? 51 : 134,18);
            savedStep=-1;
        }

        // What today is about, above the hint of the moment. While the door is open and nothing
        // special is due, the line counts the guests and the profit.
        void News()
        {
            bool open=Store.Hours==ShopHours.Open;
            void Say(string icon,string words,bool alarm=false,string brief=null)
            {
                newsIcon.sprite=icon=="coin" ? art.coin : art.Tool(icon);
                deskLabel.text=!newsSplit ? words : brief!=null ? brief : icon=="gear" ? "고장" : icon=="gift" ? "주문" : icon=="bell" ? "재료" :
                    icon=="search" ? "비평가" : icon=="home" ? "임대료" : Store.MarketSlot>=0 ? "시세" : "오늘";
                deskLabel.color=alarm ? RoseInk : LeafInk;
            }
            if (Store.Hours==ShopHours.Closed) Say("coin","마감 장부");
            // Only as long as it is so, and then there is still time to bake for them.
            else if (Store.Tired(0) || Store.Tired(1)) Say("tabby_cat_grey","줄 손님이 지쳤어요",true);
            else if (Store.OvenTrouble) Say("gear",open ? "오븐이 느려요" : "오븐이 고장 났어요",true);
            else if (PartyWaits) Say("gift","단체 주문이 왔어요");
            else if (CalendarOpens) Say("calendar","달력이 열렸어요",false,"달력");
            else if (RentTonight) Say("home","오늘 임대료를 내요",Store.RentGap>0);
            else if (Store.Expiring>0) Say("bell","오늘까지인 재료 "+Store.Expiring+"개",true);
            else if (open && Store.PartyState==PartyOrder.Booked)
                Say("gift","단체 "+Name(Store.PartyBread)+" "+Store.PartyStock+"/"+BakeryBusiness.PartySize);
            else if (Store.CriticDay && Store.TodaysVerdict==Verdict.None) Say("search",open ? "비평가는 5번째 손님" : "오늘 비평가가 와요");
            else if (open) Say("coin",$"손님 {Store.Completed}/{Store.Guests}, 이익 {Gain(Store.Profit)}G",Store.Profit<0);
            else if (ShopCheer.Gathering(Store)) Say("calendar","손님 둘이 기다려요");
            else if (Store.Arrears>0) Say("home","임대료가 밀렸어요",true);
            else if (Store.Seasoned && !Store.RentWaived && Store.RentIn<=3)
                Say("home","임대료 "+Store.RentIn+"일 전",Store.RentGap>0);
            else if (Store.MarketSlot>=0)
                Say("calendar",WeekDay(Store.Day)+"요일, "+SupplyName(Store.MarketSlot)+(Store.MarketDelta<0 ? " 할인" : " 값 오름"),Store.MarketDelta>0);
            else Say("calendar",WeekDay(Store.Day)+"요일, "+EventName);
        }

        // The wait of the guest at the counter. It runs down with the clock, not with the text.
        void ShowPatience(float width,bool tight)
        {
            bool waiting=Store.Customer==BuyerStep.Waiting && Store.Wanted!=Bread.None;
            var patron=waiting ? Store.PatronAt(Store.Completed) : Patron.Casual;
            float words=width-(tight ? 46 : 58), room=words-(patron!=Patron.Casual ? 20 : 0), x=6-(patron!=Patron.Casual ? 10 : 0);
            // The upper right corner of the bubble belongs to its paw.
            Place(ticketInfo.transform,.5f,.5f,waiting ? 2.5f : 9,waiting ? 7 : -2,waiting ? words-6 : words+10,waiting ? 19 : 24);
            for (int i=0;i<ticket.transform.childCount;i++)
            {
                var part=ticket.transform.GetChild(i);
                if (part.name!="Meter") continue;
                part.gameObject.SetActive(waiting);
                Place(part,.5f,.5f,x+Mathf.Sign(part.localScale.x)*room*.25f,-9,room*.5f,8);
            }
            patience.gameObject.SetActive(waiting);
            patronIcon.gameObject.SetActive(patron!=Patron.Casual);
            if (!waiting) return;
            int whole=Store.Profile(Store.Completed).patienceMs;
            float left=Store.Negotiating ? Part(Store.NegotiationLeft,whole) : Store.WillLeave ? Part(Store.LeavesIn,2*whole) :
                Part(whole-Store.Waited,whole);
            patience.rectTransform.anchoredPosition=new Vector2(x-room*.5f+.31f*8,-9);
            Pour(patience,room-.62f*8,left,left<.34f ? BarRose : BarLeaf);
            if (patron==Patron.Casual) return;
            patronIcon.sprite=PatronIcon(patron);
            Place(patronIcon.transform,.5f,.5f,6+words*.5f-7,-8,17,17);
        }

        int goldenRow;
        bool praise;
        Bread found;
        public void Cheer(bool answered,int row,Bread discovery)
        {
            // The words end with the answer, not with the next second of the shop clock.
            if (praise!=answered || goldenRow!=row || found!=discovery) savedStep=-1;
            praise=answered;
            goldenRow=row;
            found=discovery;
        }

        string Cue(ActionKey action)
        {
            if (run.ClaimedGolden || praise) return "황금 타이밍!";
            if (Store.Hours==ShopHours.Closed) return (Store.Expanded ? "투자 후 " : "금고에 ")+Gold(Store.Cash)+"G";
            if (Store.Hours==ShopHours.Open && Store.Step==BakeStep.Ready && Store.Oven(Store.Focus).Golden) return "황금빵 판매가 +25%";
            if (noticeLeft>0) return note;
            if (Store.TableRun>=0) return Store.PickingUp ? "진열대에서 빵을 챙겨요" : (Store.TableRun+1)+"번 테이블로";
            if (run.Current==WorkPlace.Stockroom) return "재료 선반으로 가요";
            if (run.Current==WorkPlace.Dispatch) return "납품대로 가요";
            if (Store.Hours==ShopHours.Preparing && Store.Expiring>0) return Weather+", "+EventName;
            if (Store.Hours==ShopHours.Preparing) return Store.Sample ? "식빵 한 개는 무료예요" :
                Store.InProgress+Store.OnDisplay>0 ? "준비한 빵이 있어요" :
                Store.CanOpen ? $"재료 {Store.TotalPacks}개분 준비" : ForecastTitle;
            if (Store.Step==BakeStep.Kneading) return found!=Bread.None ? Name(found)+" 발견!" : "반죽을 빚고 있어요";
            if (Store.Step==BakeStep.OnTray) return !Store.TrayGolden ? "진열대에 놓아요" :
                goldenRow>1 ? "황금빵 "+goldenRow+"판 연속!" : "황금빵 "+Store.Count+"개 완성!";
            if (Store.Step==BakeStep.Dough) return "오븐에 넣어요";
            if (Store.Step==BakeStep.Ready) return "갓 구운 빵을 꺼내요";
            if (run.Pending>0 && ShopRun.Pantry(run.Current))
                return IngredientName(ShopRun.Type(run.Current))+" 가지러 가는 중";
            if (Store.Negotiating) return "말풍선에서 가격 조정";
            if (Store.Customer==BuyerStep.Waiting && Store.OrderReady) return "손님 예산은 "+Store.Limit+"G";
            if (action==ActionKey.Adjust) return "반죽대에서 맞춰요";
            if (Store.OnDisplay==Store.Capacity) return "진열대가 가득 찼어요";
            if (action==ActionKey.Shop) return BowlName(BakeryMenu.Get(NeedPack()))+" 재료 사기";
            if (action==ActionKey.Make) return BowlName(run.Guide)+" "+Store.Portions+"개 준비";
            if (action==ActionKey.Knead) return BowlName(Store.MixResult)+" 반죽하기";
            return $"진열 {Store.OnDisplay}개, 남은 자리 {Store.Space}개";
        }

        string GateLabel(ActionKey action)
        {
            switch (action)
            {
                case ActionKey.Shop: return "재료 사기";
                case ActionKey.Open: return "영업 시작";
                case ActionKey.Gather: return "다음 재료";
                case ActionKey.Make: return "한 판 준비";
                case ActionKey.Knead: return "반죽하기";
                case ActionKey.Load: return "오븐에 쏙";
                case ActionKey.Take: return Store.Oven(Store.Focus).Golden ? (controlWidth<521 ? "꺼내기" : "지금 꺼내기") : "빵 꺼내기";
                case ActionKey.Display: return "진열하기";
                case ActionKey.Adjust: return "재료 맞추기";
                case ActionKey.Buyer: return "손님 응대";
                case ActionKey.Deliver: return "서빙 계속";
                case ActionKey.Moving: return Store.TableRun>=0 ? "서빙 중" : run.Current==WorkPlace.Board ? "반죽 준비 중" :
                    run.Current==WorkPlace.Oven ? "오븐으로" : run.Current==WorkPlace.Display ? "진열대로" :
                    ShopRun.Pantry(run.Current) ? "담는 중" : "가는 중";
                case ActionKey.Tomorrow: return SeasonOver ? "시즌 결산" : "내일 준비";
                default: return "영업 현황";
            }
        }
        void RefreshBar()
        {
            bool open=Store.Hours==ShopHours.Open;
            bool prep=Store.Hours==ShopHours.Preparing;
            int time=(Store.TimeLeft+999)/1000;
            calendar.text=open ? (time/60)+":"+(time%60).ToString("00") :
                Store.Day<10 ? Store.Day+"일차" : Gold(Store.Day)+"일";
            tillGold.text=Gold(Store.Cash);
            goalProgress.text="목표 "+Store.Goals+"/3";
            goalLabel.text=!Store.Goal(0) ? "첫 판매" : !Store.Goal(1) ?
                (Store.Trend==Bread.Cheese ? "치즈냥" : Name(Store.Trend))+" "+Store.Sold(Store.Trend)+"/2" :
                Store.Goals==3 ? "모두 달성" : $"이익 {Count(Store.Profit)}/{Store.TargetProfit}";
            var action=NextAction();
            guidance.text=Cue(action);
            News();
            bool unloved=Store.Reputation<40;
            Pour(fame,FameBar-.62f*9,Store.Reputation*.01f,unloved ? BarRose : BarLeaf);
            fameLabel.text=Store.Reputation.ToString();
            fameLabel.color=unloved ? RoseInk : LeafInk;
            prepBench.gameObject.SetActive(prep);
            liveBench.gameObject.SetActive(open);
            closingBench.gameObject.SetActive(!open && !prep);
            bool carrying=Store.Step==BakeStep.Kneading || Store.Step==BakeStep.Dough;
            var recipe=carrying ? Store.Batch : Store.Target;
            breadImage.sprite=Concealed(recipe) ? art.Tool("pin_star") : art.MenuPicture(recipe.Id);
            recipeLabel.text=BowlName(recipe);
            if (prep)
            {
                forecastBread[0]=Store.Featured.Id;
                forecastBread[1]=Store.Trend==forecastBread[0] ? Store.WeatherBread : Store.Trend;
                forecastBread[2]=Bread.None;
                for(int i=0;i<3;i++)
                {
                    var next=BakeryMenu.All[i].Id;
                    if (next!=forecastBread[0] && next!=forecastBread[1] &&
                        (forecastBread[2]==Bread.None || Store.Demand(next)>Store.Demand(forecastBread[2])))
                        forecastBread[2]=next;
                }
                for(int i=0;i<3;i++)
                {
                    var id=forecastBread[i];
                    forecastIcons[i].sprite=art.MenuPicture(id);
                    int demand=Store.Demand(id);
                    bool marked=Store.PriceLevel(id)!=0;
                    int buyers=Store.Takings(id,Store.PriceLevel(id),out _);
                    forecastCounts[i].text=marked ? buyers+"/"+demand+"개" : "예상 "+demand+"개";
                    forecastCounts[i].color=marked && buyers<demand ? RoseInk : Ink;
                }
            }
            else if (open)
            {
                number.text=(carrying ? Store.Count : Store.Portions)+"개";
                var list=run.Plan;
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
            }
            else closeLabel.text=investmentName!=null ? investmentName+"\n"+investmentEffect : "오늘 영업을 마쳤어요\n정산에서 내일을 준비해요";
            marketLabel.text=!open && !prep ? "정산" : Store.Branches>0 ? "지점 "+Store.Branches :
                prep && !Store.CanOpen ? "장부" : "재료";
            bool moving=action==ActionKey.Moving;
            gate.interactable=!moving;
            bool primary=!moving && action!=ActionKey.Ledger;
            Cloth(gate.image,primary ? Teal : moving ? Biscuit : Sage,44);
            gateLabel.color=primary ? Ivory : Ink;
            gateLabel.text=GateLabel(action);
            bool waiting=Store.Customer==BuyerStep.Waiting;
            bool ticketOn=Store.Customer==BuyerStep.Looking || waiting ||
                Store.Customer==BuyerStep.Leaving && Store.LastSale!=Bread.None;
            ticket.gameObject.SetActive(ticketOn);
            if (ticketOn)
            {
                var id=Store.Wanted==Bread.None ? Store.LastSale : Store.Wanted;
                hotLoaf.sprite=art.MenuPicture(id);
                ticketInfo.color=waiting && (Store.Overpriced || Store.Impatient) ? RoseInk : Ink;
                ticketInfo.text=Store.Wanted==Bread.None ? (Store.LastGolden ? "황금빵 +" : "+")+Store.LastPrice+"G" :
                    Store.Negotiating ? Store.Limit+"G · "+((Store.NegotiationLeft+999)/1000)+"초" :
                    waiting && Store.Overpriced ? Store.Limit+"G까지만요" :
                    waiting && Store.Impatient ? "아직 멀었나요?" :
                    waiting && Store.OrderReady ? Store.Limit+"G까지요" :
                    waiting && Store.OrderSize(Store.Completed)>1 ? Name(id)+" "+Store.OrderSize(Store.Completed)+"개" :
                    id==Bread.Cheese ? "치즈냥 식빵" :
                    Name(id).Length>3 ? Name(id)+"요" : Name(id)+" 주세요";
            }
        }

        float controlWidth;
        void FitActions()
        {
            if (controlWidth==Safe.sizeDelta.x) return;
            controlWidth=Safe.sizeDelta.x;
            // Keep the 59pt side guides on a 568pt phone. Reflow the two text
            // actions only, leaving all four ingredient targets at their original scale.
            bool compact=controlWidth<521;
            Place(marketButton.transform,1,0,compact ? -137.5f : -159,38,compact ? 57 : 67,54);
            Place(gate.transform,1,0,compact ? -55 : -63,39,compact ? 104 : 117,54);
            gateLabel.fontSize=compact ? 16 : 18;
            savedStep=-1;
        }

        public void DrawBakery(BakehouseView room,float time,float dt,bool audible)
        {
            soundOn=audible;
            FitActions();
            if (Blocked) return;
            if (noticeLeft>0)
            {
                noticeLeft-=dt;
                if (noticeLeft<=0) savedStep=-1;
            }
            PositionReservations(room);
            bool plan=Store.CanPlanTrays && noticeLeft<=0;
            if (plan!=newsSplit) SplitNews(plan);
            var nextStation=run.Suggest();
            var planned=run.Current;
            int now=(Store.TimeLeft+999)/1000;
            int bell=Store.Focus<0 ? -1 : Store.Focus+(Store.Oven(Store.Focus).Golden?2:0);
            if (nextStation!=direction || run.Reached!=WorkPlace.Floor || savedStep!=(int)Store.Step ||
                priorBuyer!=Store.Customer || wasWorking!=run.IsWorking || queueTip!=planned ||
                second!=now || previousBell!=bell)
            {
                direction=nextStation;
                second=now;
                previousBell=bell;
                savedStep=(int)Store.Step;
                priorBuyer=Store.Customer;
                wasWorking=run.IsWorking;
                queueTip=planned;
                RefreshBar();
            }
            var stop=planned==WorkPlace.Floor ? direction : planned;
            bool mark=stop!=WorkPlace.Floor && !run.IsWorking && (Store.Hours==ShopHours.Open || ShopRun.Service(stop)) &&
                !(stop==WorkPlace.Oven && Store.Step==BakeStep.InOven);
            nextMarker.gameObject.SetActive(mark);
            if (mark)
            {
                var centre=lensPosition(room,stop);
                if (ShopRun.Pantry(stop)) centre.x+=stop==WorkPlace.Egg ? -27 : 27;
                float jump=stop==WorkPlace.Board || stop==WorkPlace.Display ? 41 : 26;
                float y=Mathf.Min(centre.y+jump+Mathf.Sin(4.7f*time)*3,Safe.sizeDelta.y-69);
                nextMarker.sprite=planned==WorkPlace.Floor ? art.paw : art.Tool("pin_star");
                Place(nextMarker.transform,0,0,centre.x,y,29,31);
            }
            bool twin=Store.Hours==ShopHours.Open && Store.OvenCount==2 && Store.Focus>=0 && noticeLeft<=0;
            for(int i=0;i<2;i++)
            {
                var pan=Store.Oven(i);
                var hit=ovens[i];
                if (hit.gameObject.activeSelf!=twin) hit.gameObject.SetActive(twin);
                if (!twin) continue;
                Cloth(hit.image,pan.Ready ? Butter : Sage);
                ovenIcons[i].sprite=pan.Empty ? art.Tool("brick_oven") : art.MenuPicture(pan.bread);
                bells[i].text=pan.Empty ? "빈 칸" : pan.Golden ? "+25%" : pan.Ready ? "완성" :
                    (pan.left+999)/1000+"초";
            }
            bool baking=Store.Hours==ShopHours.Open && !twin && Store.Step==BakeStep.InOven && noticeLeft<=0;
            timerPaper.gameObject.SetActive(baking);
            newsCard.gameObject.SetActive(!baking && !twin);
            if (baking)
            {
                Place(timerPaper.transform,.5f,1,-6,-30,164,55);
                timedFill.fillAmount=1f-(float)Store.Remaining/Store.BatchTime;
                int seconds=(Store.Remaining+999)/1000;
                if (seconds!=lastSecond) { minutesLeft.text=seconds+"초"; lastSecond=seconds; }
            }
            if (ticket.gameObject.activeSelf)
            {
                var spot=room.WindowPoint(3.7f,1.25f,.85f);
                // Expansion shifts the ovens right. Keep the order outside the
                // oven touch area even on short 16:9 phones with a dense display.
                bool narrow=Safe.sizeDelta.x<614;
                float clear=lensPosition(room,WorkPlace.Oven).x
                    +StationHalfSize/scale+5;
                float width=Mathf.Clamp(Safe.sizeDelta.x-clear-3,108,narrow ? 149 : 168);
                bool tight=width<146;
                float margin=width*.5f+3;
                float cx=Mathf.Min(Safe.sizeDelta.x-margin,
                    Mathf.Max((spot.x-last.xMin)/scale,clear+margin-3));
                Place(ticket.transform,0,1,cx,-86,width,57);
                Place(hotLoaf.transform,.5f,.5f,-width*.5f+(tight ? 18 : 23),0,tight ? 19 : 26,26);
                ticketInfo.fontSize=tight ? 14 : narrow ? 15 : 16;
                ShowPatience(width,tight);
                ticket.gameObject.SetActive(Store.Customer!=BuyerStep.Leaving ||
                    Store.VisitTime < -BakeryBusiness.Exit/3);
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
