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
        enum Page { Floor, Book, Portions, Ledger, Equipment, Price, Customer, Summary, Breakdown, Options, Tips, Upgrade, ReadOnly, Market, Goals, Network, Trays }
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

        Text goalProgress,goalLabel;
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

        public void ConnectBakery(ShopRun owner,UnityAction save,Action<float> tone,UnityAction challenge,
            UnityAction back,UnityAction audio)
        {
            run=owner;
            persist=save;
            rush=challenge;
            audioSwitch=audio;
            chime=tone;
            service=Layer("Storefront");
            var home=Press(welcome,"Return to bakery",art.mint,back);
            Place(home.transform,1,0,-66,34,118,51);
            Caption(home.transform,"가게로",17,.24f,.2f,.86f,.76f);

            var day=Press(service,"Ledger",art.honey,()=>ShowPage(Store.Hours==ShopHours.Closed ? Page.Summary : Page.Ledger));
            Place(day.transform,0,1,74,-30,142,51);
            calendar=InkAt(day.transform,"",17,-18,-2,48,23);
            Art(day.transform,art.coin,13,-2,19,19);
            tillGold=InkAt(day.transform,"",16,42,-2,40,24);
            var help=Picture(service,"Task",art.Tool("pill_green_long"));
            Place(help.transform,.5f,1,-6,-30,173,49);
            guidance=Caption(help.transform,"",16,.116f,.175f,.94f,.774f);
            planTrays=Press(service,"Plan trays",art.mint,PlanTrays);
            Place(planTrays.transform,.5f,1,-6,-30,173,52);
            Art(planTrays.transform,art.Tool("brick_oven"),-48,-2,30,27);
            InkAt(planTrays.transform,"첫 두 판 고르기",16,21,-2,110,24);
            planTrays.gameObject.SetActive(false);
            var goals=Press(service,"Goals",art.mint,()=>ShowPage(Page.Goals));
            Place(goals.transform,1,1,-108,-30,101,52);
            goalProgress=InkAt(goals.transform,"",15,5,8,76,17);
            goalLabel=InkAt(goals.transform,"",14,5,-9,76,17);
            var options=Press(service,"Options",art.Tool("gear"),()=>ShowPage(Page.Options));
            Place(options.transform,1,1,-29,-30,50,50);
            options.image.preserveAspect=true;

            var rail=Picture(service,"Baking bench",art.Tool("tray"));
            Place(rail.transform,0,0,161.5f,37,319,70);
            prepBench=Stretch(rail.transform,"Forecast");
            liveBench=Stretch(rail.transform,"Kitchen");
            closingBench=Stretch(rail.transform,"After closing");
            var recipe=Paper(rail.transform,"Recipes",art.mint,OpenBook,-110,2,89,57);
            breadImage=Art(recipe.transform,art.MenuPicture(Bread.Loaf),-15,8,24,20);
            InkAt(recipe.transform,"레시피",14,14,6,38,18);
            recipeLabel=InkAt(recipe.transform,"",15,4,-11,77,19);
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
            var count=Paper(liveBench,"Batch",art.Tool("tab_on"),()=>ShowPage(Page.Portions),123,2,53,55);
            InkAt(count.transform,"수량",14,0,7,40,18);
            number=InkAt(count.transform,"",18,0,-12,41,23);
            closeLabel=InkAt(closingBench,"",16,47,0,201,44);

            marketButton=Press(service,"Stockroom",art.mint,Stockroom);
            Place(marketButton.transform,1,0,-159,38,67,54);
            marketLabel=InkAt(marketButton.transform,"",15,5,-1,48,26);
            gate=Press(service,"Shop door",art.honey,DoorAction);
            Place(gate.transform,1,0,-63,39,117,54);
            gateLabel=Caption(gate.transform,"",18,.207f,.17f,.94f,.72f);
            nextMarker=Picture(service,"Next stop",art.paw);
            nextMarker.preserveAspect=true;
            timerPaper=Picture(service,"Baking",art.bar);
            timedFill=Picture(timerPaper.transform,"Bread rising",stripes);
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
        }

        public void MainStore(bool blockedSave)
        {
            quietBook=blockedSave;
            welcome.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
            noticeLeft=0;
            ShowPage(quietBook ? Page.ReadOnly : Store.Hours==ShopHours.Closed ? Page.Summary : Page.Floor);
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
        public void Order(WorkPlace target,bool measured=false)
        {
            if (Blocked) return;
            noticeLeft=0;
            if (Store.Hours==ShopHours.Closed) { ShowPage(Page.Summary); return; }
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
            if (target==WorkPlace.Display && Store.Step!=BakeStep.OnTray && run.Current!=WorkPlace.Oven)
            {
                if (Store.Customer==BuyerStep.Waiting) CustomerPage();
                else ShowPage(Page.Ledger);
                return;
            }
            if (target==WorkPlace.Board && Store.HandsFree && run.Pending==0)
            {
                if (Store.Problem==BakeProblem.Supplies) { Market(Store.MixResult.Id); return; }
                if (Store.Problem==BakeProblem.Full || Store.Trial!=null && run.Guide==null)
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

        enum ActionKey { Shop, Open, Gather, Make, Knead, Load, Take, Display, Adjust, Buyer, Ledger, Cancel, Tomorrow }
        ActionKey NextAction()
        {
            if (Store.Hours==ShopHours.Closed) return ActionKey.Tomorrow;
            if (run.CanCollect) return ActionKey.Take;
            if (run.Pending>0) return ActionKey.Cancel;
            if (Store.Hours==ShopHours.Preparing) return Store.CanOpen ? ActionKey.Open : ActionKey.Shop;
            if (Store.Step==BakeStep.Dough) return ActionKey.Load;
            if (Store.Step==BakeStep.OnTray) return ActionKey.Display;
            if (Store.Customer==BuyerStep.Waiting && Store.Stock(Store.Wanted)>0) return ActionKey.Buyer;
            if (!Store.Serving || Store.Step==BakeStep.Kneading) return ActionKey.Ledger;
            if (Store.InBowl>0 && run.Guide==null) return ActionKey.Adjust;
            if (Store.FreeOven<0 && run.CanGather) return ActionKey.Gather;
            if (Store.Space==0 || Store.FreeOven<0)
                return Store.Customer==BuyerStep.Waiting && Store.Reserved(Store.Wanted)==0 ?
                    ActionKey.Buyer : ActionKey.Ledger;
            if (Store.InBowl>0 && Store.Problem==BakeProblem.None &&
                run.Guide==Store.MixResult) return ActionKey.Knead;
            if (run.Guide!=null && Store.Supplied(run.Guide.Id,Store.Portions))
                return Store.Portions<=Store.Space ? ActionKey.Make : ActionKey.Adjust;
            if (Store.Wanted!=Bread.None && Store.Reserved(Store.Wanted)>0) return ActionKey.Ledger;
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
                chime(1.34f);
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
                    else ShowPage(Page.Portions);
                    break;
                case ActionKey.Knead: Order(WorkPlace.Board); break;
                case ActionKey.Load: Order(WorkPlace.Oven); break;
                case ActionKey.Take: OvenTap(Store.Focus); break;
                case ActionKey.Display: Order(WorkPlace.Display); break;
                case ActionKey.Adjust: ShowPage(Page.Portions); break;
                case ActionKey.Buyer: CustomerPage(); break;
                case ActionKey.Cancel: run.Cancel(); Notify("이동을 멈췄어요"); break;
                case ActionKey.Tomorrow: NextDay(); break;
                default: ShowPage(Page.Ledger); break;
            }
        }

        Bread NeedPack() => Store.InBowl>0 && run.Guide!=null ? run.Guide.Id :
            Store.Hours==ShopHours.Open && Store.Serving && Store.Completed<Store.Guests &&
            Store.Reserved(Store.Request(Store.Completed))==0 ? Store.Request(Store.Completed) : Store.Target.Id;
        static string Gold(int value) => value<10000 ? value.ToString() :
            value>=100000000 ? (value/100000000f).ToString("0.#")+"억" :
            (value/10000f).ToString(value>=100000 ? "0" : "0.#")+"만";
        static string Name(Bread id) => BakeryMenu.Get(id).Name;
        bool Concealed(Recipe r) => r.Hidden && !Store.Known(r.Id);
        string BowlName(Recipe r) => Concealed(r) ? "숨은 조합" : r.Name;
        static string IngredientName(Ingredient kind) => kind==Ingredient.Flour ? "밀가루" :
            kind==Ingredient.Milk ? "우유" : "달걀";
        string Weather => Store.Weather==Forecast.Sunny ? "맑음" : Store.Weather==Forecast.Rain ? "비" : "쌀쌀함";
        string ForecastTitle => Weather+"  ·  "+Name(Store.Trend)+" 인기";

        string Cue(ActionKey action)
        {
            if (Store.Hours==ShopHours.Closed) return "투자 후 "+Gold(Store.Cash)+"G";
            if (Store.Hours==ShopHours.Open && Store.Step==BakeStep.Ready && Store.Oven(Store.Focus).Golden) return "황금빵 판매가 +25%";
            if (noticeLeft>0) return note;
            if (run.Current==WorkPlace.Stockroom) return "재료 선반으로 가요";
            if (run.Current==WorkPlace.Dispatch) return "납품대로 가요";
            if (Store.Hours==ShopHours.Preparing) return Store.Sample ? "식빵 한 개는 무료예요" :
                Store.InProgress+Store.OnDisplay>0 ? "준비한 빵이 있어요" :
                Store.CanOpen ? $"재료 {Store.TotalPacks}개분 · 02:30" : ForecastTitle;
            if (Store.Step==BakeStep.Kneading) return "반죽을 빚고 있어요";
            if (Store.Step==BakeStep.OnTray) return Store.TrayGolden ? "황금빵 "+Store.Count+"개 완성!" : "진열대에 놓아요";
            if (Store.Step==BakeStep.Dough) return "오븐에 넣어요";
            if (Store.Step==BakeStep.Ready) return "갓 구운 빵을 꺼내요";
            if (run.Pending>0 && ShopRun.Pantry(run.Current))
                return IngredientName(ShopRun.Type(run.Current))+" 가지러 가는 중";
            if (Store.Customer==BuyerStep.Waiting && Store.Stock(Store.Wanted)>0) return "손님 예산은 "+Store.Limit+"G";
            if (action==ActionKey.Adjust) return "수량에서 재료 수정";
            if (Store.OnDisplay==Store.Capacity) return "진열대가 가득 찼어요";
            if (action==ActionKey.Shop) return BowlName(BakeryMenu.Get(NeedPack()))+" 재료 사기";
            if (action==ActionKey.Make) return BowlName(run.Guide)+" "+Store.Portions+"개 준비";
            if (action==ActionKey.Knead) return BowlName(Store.MixResult)+" 반죽하기";
            return $"진열 {Store.OnDisplay}개  ·  이익 {Signed(Store.Profit)}G";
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
                case ActionKey.Adjust: return "수량 조절";
                case ActionKey.Buyer: return "손님 응대";
                case ActionKey.Cancel: return "이동 취소";
                case ActionKey.Tomorrow: return "내일 준비";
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
                Store.Goals==3 ? "모두 달성" : $"이익 {Store.TargetProfit}G";
            var action=NextAction();
            guidance.text=Cue(action);
            prepBench.gameObject.SetActive(prep);
            liveBench.gameObject.SetActive(open);
            closingBench.gameObject.SetActive(!open && !prep);
            bool carrying=Store.Step==BakeStep.Kneading || Store.Step==BakeStep.Dough;
            var recipe=carrying ? Store.Batch : run.Guide ?? Store.Target;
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
                    forecastCounts[i].text="예상 "+Store.Demand(id)+"개";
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
            else closeLabel.text=investmentName+"\n"+investmentEffect;
            marketLabel.text=!open && !prep ? "정산" : Store.Branches>0 ? "지점 "+Store.Branches :
                prep && !Store.CanOpen ? "장부" : "재료";
            gate.image.sprite=action==ActionKey.Ledger || action==ActionKey.Cancel ? art.mint : art.honey;
            gateLabel.text=GateLabel(action);
            bool waiting=Store.Customer==BuyerStep.Waiting;
            bool ticketOn=Store.Customer==BuyerStep.Looking || waiting ||
                Store.Customer==BuyerStep.Leaving && Store.LastSale!=Bread.None;
            ticket.gameObject.SetActive(ticketOn);
            if (ticketOn)
            {
                var id=Store.Wanted==Bread.None ? Store.LastSale : Store.Wanted;
                hotLoaf.sprite=art.MenuPicture(id);
                ticketInfo.text=Store.Wanted==Bread.None ? (Store.LastGolden ? "황금빵 +" : "+")+Store.LastPrice+"G" :
                    waiting && Store.Stock(id)>0 ? Store.Limit+"G까지요" :
                    id==Bread.Cheese ? "치즈냥 식빵이요" :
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
                hit.image.sprite=pan.Ready ? art.honey : art.mint;
                ovenIcons[i].sprite=pan.Empty ? art.Tool("brick_oven") : art.MenuPicture(pan.bread);
                bells[i].text=pan.Empty ? "빈 칸" : pan.Golden ? "+25%" : pan.Ready ? "완성" :
                    (pan.left+999)/1000+"초";
            }
            bool baking=Store.Hours==ShopHours.Open && !twin && Store.Step==BakeStep.InOven && noticeLeft<=0;
            timerPaper.gameObject.SetActive(baking);
            bool plan=Store.CanPlanTrays && noticeLeft<=0;
            planTrays.gameObject.SetActive(plan);
            guidance.transform.parent.gameObject.SetActive(!baking && !twin && !plan);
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
                bool tight=Safe.sizeDelta.x<530;
                float width=tight ? 136 : narrow ? 150 : 168;
                float margin=width*.5f+3;
                float cx=narrow ? Safe.sizeDelta.x-margin :
                    Mathf.Clamp((spot.x-last.xMin)/scale,margin,Safe.sizeDelta.x-margin);
                Place(ticket.transform,0,1,cx,-86,width,57);
                Place(hotLoaf.transform,.5f,.5f,tight ? -47 : narrow ? -52 : -57,0,tight ? 20 : narrow ? 23 : 28,28);
                ticketInfo.fontSize=tight ? 14 : narrow ? 15 : 16;
                Place(ticketInfo.transform,.5f,.5f,narrow ? 10 : 11,-2,tight ? 94 : 103,23);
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
