using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        const int PaperHeight = 294;
        Transform Leaf => sheet.transform;
        Page prior;
        void RemoveSheet()
        {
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
            if (!Blocked) ShowPage(Page.Options);
            else if (page==Page.MixRecipe || page==Page.Portions || page==Page.Market && buyingForMix)
            {
                buyingForMix=false;
                ShowPage(Page.Mix);
            }
            else if (page==Page.WelcomeBack) FinishReturn();
            else if (page==Page.Desk || page==Page.Books)
                ShowPage(Store.Hours==ShopHours.Closed ? Page.Summary : Page.Floor);
            else if (page==Page.Calendar) ShowPage(Page.Desk);
            else if (page==Page.Season) ShowPage(Store.Hours==ShopHours.Closed ? Page.Books : Page.Desk);
            else if (page==Page.Ending) ShowPage(Page.Summary);
            else if (page==Page.Patrons) ShowPage(Page.People);
            else if (page==Page.StockLot) ShowPage(Page.Supplies);
            else if (page==Page.Replenish) ShowPage(Page.Market);
            else if (page==Page.Supplies || page==Page.People || page==Page.Decor ||
                page==Page.Progress || page==Page.Shifts) ShowPage(Store.Hours==ShopHours.Closed ? Page.Books : Page.Desk);
            else if (page==Page.TableMenu) ShowPage(Page.Table);
            else if (page==Page.Price) ShowPage(prior);
            else if (page==Page.Upgrade) ShowPage(Page.Equipment);
            else if (page==Page.Tips) ShowPage(Page.Options);
            else if (page==Page.Breakdown || page==Page.Equipment && Store.Hours==ShopHours.Closed) ShowPage(Page.Summary);
            else if (page!=Page.Summary && page!=Page.ReadOnly) ShowPage(Page.Floor);
        }

        void ShowPage(Page nextPage)
        {
            RemoveSheet();
            page=nextPage;
            if (page==Page.Floor) { mixing=null; buyingForMix=false; }
            service.gameObject.SetActive(!Blocked);
            savedStep=-1;
            if (!Blocked) return;
            shade.gameObject.SetActive(true);
            bool tall=page==Page.Summary || page==Page.Ending, dock=HasDock;
            sheet=Picture(Safe,"Bakery "+page,tall ? longPaper : art.Tool("album"));
            sheet.raycastTarget=true;
            Place(sheet.transform,.5f,.5f,0,dock ? 27 : 0,478,tall ? LongPaper : PaperHeight);
            if (tall)
            {
                sheet.type=Image.Type.Sliced;
                sheet.pixelsPerUnitMultiplier=longPaper.rect.height/PaperHeight;
                // On a very low screen only the empty rim of the paper leaves the safe area.
                sheet.transform.localScale=Vector3.one*Mathf.Min(1,Safe.sizeDelta.y/312);
            }
            if (OnStreet)
            {
                shade.gameObject.SetActive(false);
                sheet.enabled=false;
                Network();
                return;
            }
            if (!tall && page!=Page.ReadOnly)
            {
                var close=Paper(Leaf,"Close page",art.Tool("close"),BackPage,200,106,50,50);
                close.image.preserveAspect=true;
            }
            if (dock) Dock();
            switch (page)
            {
                case Page.Desk: DeskPage(); break;
                case Page.Calendar: CalendarPage(); break;
                case Page.Season: SeasonPage(); break;
                case Page.Ending: EndingPage(); break;
                case Page.Patrons: PatronsPage(); break;
                case Page.People: VisitorsPage(); break;
                case Page.Supplies: SuppliesPage(); break;
                case Page.StockLot: LotPage(); break;
                case Page.Replenish: ReplenishPage(); break;
                case Page.Decor: DecorPage(); break;
                case Page.Shifts: TeamPage(); break;
                case Page.Progress: GoalsPage(); break;
                case Page.Books: AuditPage(); break;
                case Page.WelcomeBack: ReturnPage(); break;
                case Page.Table: TablePage(); break;
                case Page.TableMenu: MixRecipes(); break;
                case Page.Mix: MixingPage(); break;
                case Page.MixRecipe: MixRecipes(); break;
                case Page.Market: PurchaseIngredients(); break;
                case Page.Trays: OpeningTrays(); break;
                case Page.Goals: Checklist(); break;
                case Page.Book: Recipes(); break;
                case Page.Price: RecipeDetails(); break;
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
                    Title("저장한 장부를 열 수 없어요");
                    InkAt(Leaf,"기존 장부는 그대로 보관했어요.\n지금부터의 영업은 저장되지 않아요.",17,0,8,372,86);
                    Choice("Play temporarily","저장 없이 둘러보기",0,-81,218,()=>ShowPage(Page.Floor));
                    break;
            }
        }

        void Title(string title) => InkAt(Leaf,title,23,0,101,336,37);
        Text Line(string words,float y,int font=17) => InkAt(Leaf,words,font,0,y,413,28);
        Button Choice(string id,string label,float x,float y,float w,UnityAction click,Sprite artPaper=null,int size=17,float h=52) =>
            Paper(Leaf,id,artPaper ? artPaper : art.honey,click,x,y,w,h,label,size);
        void OpenBook() => ShowPage(Page.Book);
        // The rules slow a worn oven by three tenths until it is repaired.
        string BakeTime(int seconds) => Store.OvenTrouble ?
            (seconds*1.3f).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture) : seconds.ToString();
        public void Today() => Select(Store.Featured.Id);
        void Select(Bread id)
        {
            prior=page;
            chosenBread=id;
            ShowPage(Page.Price);
        }

        void Recipes()
        {
            Title("레시피 노트");
            for(int i=0;i<BakeryMenu.All.Count;i++)
            {
                Recipe r=BakeryMenu.All[i];
                float x=i<5 ? (i-2)*86 : (i-6.5f)*99;
                float y=i<5 ? 29 : -68;
                bool hidden=r.Hidden && !Store.Known(r.Id);
                bool available=Store.Available(r.Id);
                var cell=Paper(Leaf,"Recipe "+r.Id,art.Tool(r.Id==Store.Target.Id ? "tab_on" : "tab"),
                    ()=>Select(r.Id),x,y,83,85);
                Art(cell.transform,hidden ? art.Tool("pin_star") : art.MenuPicture(r.Id),0,6,50,43);
                InkAt(cell.transform,hidden ? "숨은 레시피" : r.Name,14,0,-24,75,22);
                if (!available) Art(cell.transform,art.coin,32,26,21,21);
                if (r.Id==Store.Target.Id) Art(cell.transform,art.Tool("check"),-31,26,23,23);
            }
        }

        void RecipeDetails()
        {
            var r=BakeryMenu.Get(chosenBread);
            bool secret=r.Hidden && !Store.Known(r.Id);
            Title(secret ? "숨은 레시피" : r.Name);
            if (secret)
            {
                Art(Leaf,art.Tool("pin_star"),0,44,56,56);
                Line(r.Hint,-6,19);
                Line("이대로 담아 반죽대에서 섞어 보세요.",-38,16);
                var follow=Choice("Try recipe", Store.CanMix ? "직접 담기" : "지금은 담을 수 없어요",0,-87,205,()=>
                {
                    if (!Store.FollowHint(r.Id)) return;
                    noticeLeft=0;
                    Post();
                    if (Store.Packs(r.Id)==0) Market(r.Id);
                    else ShowPage(Page.Floor);
                });
                follow.interactable=Store.CanMix;
                return;
            }
            Art(Leaf,art.MenuPicture(r.Id),-170,55,78,62);
            int place=0;
            for (int i=0;i<4;i++)
            {
                int slot=i<3 ? i : IngredientStock.Special(r.Id);
                int n=IngredientStock.Need(r.Id,slot);
                if (n==0) continue;
                float x=-108+65*place++;
                Art(Leaf,SupplyIcon(slot),x,67,28,27);
                InkAt(Leaf,n+"개",15,x+29,66,28,20,TextAnchor.MiddleLeft);
            }
            int cost=Store.KitPrice(r.Id);
            InkAt(Leaf,"원가 "+cost+"G",16,-82,40,80,21,TextAnchor.MiddleLeft);
            InkAt(Leaf,"굽기 "+BakeTime(Store.Seconds(r))+"초",16,10,40,80,21,TextAnchor.MiddleLeft)
                .color=Store.OvenTrouble ? RoseInk : Ink;
            int now=Store.PriceLevel(r.Id);
            if (!Store.Available(r.Id))
            {
                InkAt(Leaf,"판매가 "+r.Price+"G",16,135,40,150,21,TextAnchor.MiddleRight).color=LeafInk;
                Line("한 개 팔면 "+(r.Price-cost)+"G 남아요. 가진 돈 "+Gold(Store.Cash)+"G",-18,16);
                bool funds=Store.Cash>=r.UnlockCost;
                var study=Choice("Learn",Store.Hours!=ShopHours.Preparing ? "영업 준비 중에 배워요" :
                    Store.Step!=BakeStep.Empty ? "진열 후 배울 수 있어요" :
                    funds ? $"{r.UnlockCost}G로 배우기" : $"{r.UnlockCost}G 필요",0,-87,243,()=>
                {
                    if (!Store.Learn(r.Id)) return;
                    Post(1.63f);
                    ShowPage(Page.Price);
                });
                study.interactable=funds && Store.Hours==ShopHours.Preparing && Store.Step==BakeStep.Empty;
                return;
            }
            bool closed=Store.Hours==ShopHours.Closed;
            int looking=Store.Orders(r.Id,now);
            InkAt(Leaf,closed ? "오늘은 마감했어요" : looking>0 ? (Store.Hours==ShopHours.Preparing ? "오늘 주문 " : "남은 주문 ")+looking+"개" : "찾는 손님이 없어요",16,135,40,150,21,TextAnchor.MiddleRight).color=LeafInk;
            // Who buys, what is left over and what the tag does to the mood stand on the three
            // tags themselves: a price is compared, not tried out.
            for(int i=-1;i<=1;i++)
            {
                int tier=i;
                bool on=now==tier;
                int tag=BakeryBusiness.Quote(r.Id,tier), buyers=Store.Takings(r.Id,tier,out int income), asking=Store.Orders(r.Id,tier);
                int mood=BakeryBusiness.PriceMood(tier);
                long gain=income-(long)buyers*cost;
                var price=Paper(Leaf,"Price "+tier,on ? art.mint : art.honey,()=>
                {
                    if (!Store.SetPrice(r.Id,tier)) return;
                    Post();
                    ShowPage(Page.Price);
                },i*140,-24,134,92);
                price.interactable=!closed;
                if (on) Art(price.transform,art.Tool("check"),-51,28,20,20);
                InkAt(price.transform,tag+"G",21,-12,28,58,27);
                Art(price.transform,art.heart,28,28,16,16);
                InkAt(price.transform,mood==0 ? "0" : Signed(mood),14,52,28,24,18,TextAnchor.MiddleLeft).color=mood<0 ? RoseInk : LeafInk;
                if (closed)
                {
                    // Nobody else comes today. What one loaf leaves is still worth comparing.
                    InkAt(price.transform,"한 개 팔면",15,0,-5,104,20);
                    InkAt(price.transform,Gain(tag-cost)+"G",18,0,-26,104,24).color=Money(tag-cost);
                    continue;
                }
                Meter(price.transform,0,7,114,11,asking>0 ? Part(buyers,asking) : 0,buyers<asking ? BarRose : BarLeaf);
                InkAt(price.transform,asking>0 ? buyers+"/"+asking+"개 팔려요" : "손님 없음",15,0,-10,104,20).color=buyers<asking ? RoseInk : Ink;
                InkAt(price.transform,"예상 "+Gain(gain)+"G",16,0,-29,104,21).color=Money(gain);
            }
            InkAt(Leaf,closed ? "하트는 만족도예요. 값은 내일 아침에 정해요." : Store.Cashier<0 ? "하트는 만족도, 막대는 그 값에 팔리는 주문이에요." :
                "하트는 만족도예요. 계산 담당이 깎아 줄 값까지 셌어요.",14,0,-81,405,18);
            bool featured=Store.Featured.Id==r.Id;
            var sign=Choice("Promote",featured ? "오늘의 빵" : "오늘의 빵으로",-105,-115.5f,203,()=>
            {
                if (!Store.Promote(r.Id)) return;
                Post(1.47f);
                ShowPage(Page.Price);
            },art.Tool("pill_pink"),17,50);
            sign.interactable=Store.Hours==ShopHours.Preparing && !featured;
            var next=Choice("Pin recipe",Store.Packs(r.Id)>0 ? "이 빵 준비하기" : "재료 사기",105,-115.5f,203,()=>
            {
                // Selection never spends money and never discards a partially mixed bowl.
                if (!Store.SetPlan(r.Id)) return;
                Post();
                if (Store.Packs(r.Id)==0) Market(r.Id);
                else
                {
                    ShowPage(Page.Floor);
                    Notify(r.Name+"  ·  "+Store.Portions+"개 준비");
                }
            },null,17,50);
            next.interactable=!closed;
        }

        void BatchSize()
        {
            var r=mixing.Recipe;
            Title("한 판에 몇 개 구울까요?");
            Line($"{BowlName(r)}    ·    빈자리 {Store.Space}개    ·    재료 {Store.Packs(r.Id)}개분",56);
            for(int i=1;i<=Store.BatchLimit;i++)
            {
                int n=i;
                float x=(n-(Store.BatchLimit+1)*.5f)*83;
                var count=Choice("Quantity "+n,n+"개",x,6,78,()=>
                {
                    if (mixing.Portions(n)) ShowPage(Page.Mix);
                },n==mixing.Count ? art.mint : art.honey);
                bool free=Store.FreePortion(r.Id,n);
                count.interactable=n<=Store.Space;
                InkAt(Leaf,free ? "무료" : n>Store.Space ? "자리 부족" : "원가 "+Store.Cost(r)*n+"G",15,x,-35,81,22);
            }
            Line("수량이 늘어도 한 판의 재료 비율은 같아요.",-84,16);
        }

        List<Bread> Menu()
        {
            var menu=new List<Bread>();
            foreach (var r in BakeryMenu.All) if (Store.Known(r.Id)) menu.Add(r.Id);
            return menu;
        }

        void LedgerPage()
        {
            bool prep=Store.Hours==ShopHours.Preparing, closed=Store.Hours==ShopHours.Closed;
            Title(prep ? "오늘의 빵과 가격" : "오늘의 진열과 가격");
            var list=Menu();
            if (offset>=list.Count) offset=0;
            int shown=Mathf.Min(4,list.Count-offset);
            for (int j=0;j<shown;j++)
            {
                Bread id=list[offset+j];
                float x=shown==1 ? 0 : j%2==0 ? -105 : 105, y=j==2 && shown==3 ? -16 : 46-62*(j/2);
                if (j==2 && shown==3) x=0;
                bool today=id==Store.Featured.Id;
                int asking=Store.Demand(id), stock=Store.Stock(id), buyers=Store.Takings(id,Store.PriceLevel(id),out _);
                var pick=Paper(Leaf,"Details "+id,today ? art.mint : art.Tool("pill_pink"),()=>Select(id),x,y,203,58);
                Art(pick.transform,art.MenuPicture(id),-74,2,44,40);
                if (today) Art(pick.transform,art.Tool("star"),-92,18,17,17);
                InkAt(pick.transform,Name(id),16,-3,13,86,21,TextAnchor.MiddleLeft);
                InkAt(pick.transform,Store.Price(id)+"G",17,63,13,46,22,TextAnchor.MiddleRight);
                bool lost=prep && buyers<asking;
                InkAt(pick.transform,prep ? "주문" : "진열",14,-31,-12,30,18,TextAnchor.MiddleLeft);
                Meter(pick.transform,9,-12,46,9,asking==0 ? prep ? 0 : 1 : Part(prep ? buyers : stock,asking),
                    lost || !prep && stock<asking ? BarRose : BarLeaf);
                InkAt(pick.transform,(prep ? buyers : stock)+"/"+asking+"개",15,60,-12,52,19,TextAnchor.MiddleRight).color=lost ? RoseInk : Ink;
            }
            InkAt(Leaf,prep ? "막대는 이 값에 팔리는 주문이에요. 빵을 눌러 값을 정해요." :
                $"남은 손님 {Store.Guests-Store.Completed}명, 매출 {Count(Store.Sales)}G, 이익 {Gain(Store.Profit)}G",prep ? 14 : 16,0,-59,405,21)
                .color=prep ? Ink : Money(Store.Profit);
            bool pages=list.Count>4;
            if (pages)
                Choice("More loaves",offset+4<list.Count?"다음 빵":"처음 빵",-162,-101,88,()=>
                {
                    offset=offset+4>=list.Count ? 0 : offset+4;
                    ShowPage(Page.Ledger);
                },art.Tool("pill_pink"),16,50);
            float left=pages ? -69 : -136, room=pages ? 88 : 148;
            if (closed) { left=pages ? 48 : 0; room=pages ? 318 : 413; }
            Choice("Ledger recipes","레시피",left,-101,room,OpenBook,art.mint,16,50);
            if (!closed) Choice("Go market","재료 사기",pages ? 95 : 78,-101,pages ? 230 : 264,()=>Market(NeedPack()),null,17,50);
        }

        string UpgradeLabel(FitOut option)
        {
            switch (option)
            {
                case FitOut.Showcase: return "진열대";
                case FitOut.Mixer: return "반죽기";
                case FitOut.Oven: return "2번 오븐";
                case FitOut.Floor: return Store.FloorLevel==0 ? "본점 증축" : "본점 확장";
                case FitOut.Staff: return Store.Staff==0 ? "쿠키 고용" : "후추 고용";
                default: return Store.Branches==0 ? "역 앞점" : "공원점";
            }
        }
        string UpgradeEffect(FitOut option)
        {
            switch (option)
            {
                case FitOut.Showcase: return "진열 6개에서 10개";
                case FitOut.Mixer: return "한 판 3개에서 5개";
                case FitOut.Oven: return "개점 전 두 판 배정";
                case FitOut.Floor: return Store.FloorLevel==0 ? "좌석 +1 · 재료 선반" : "좌석 +1 · 납품대";
                case FitOut.Staff: return Store.Staff==0 ? "예산 맞춰 판매" : "빵 꺼내서 진열";
                default: return Store.Branches==0 ? "식빵 하루 3개 납품" : "치즈냥 식빵 5개 납품";
            }
        }
        Sprite UpgradeArt(FitOut option)
        {
            switch (option)
            {
                case FitOut.Showcase: return art.Tool("bag");
                case FitOut.Mixer: return supplies[0].sprite;
                case FitOut.Oven: return art.Tool("brick_oven");
                case FitOut.Floor: return art.home;
                case FitOut.Staff: return art.coats[Store.Staff==0 ? 0 : 3];
                default: return art.Tool("pin_bread");
            }
        }

        bool AllBuilt
        {
            get
            {
                for (var item=FitOut.Showcase;item<=FitOut.Branch;item++) if (!Store.FullyBuilt(item)) return false;
                return true;
            }
        }
        void EquipmentPage()
        {
            bool open=Store.Hours!=ShopHours.Closed;
            Title(showFacilities ? "가게 설비" : "매장 키우기");
            Line("가진 돈 "+Count(Store.Cash)+"G. "+
                (Store.Arrears>0 ? "밀린 임대료 "+Count(Store.Arrears)+"G는 다음 마감 때 내요." : AllBuilt ? "모든 확장을 마쳤어요." : Store.Expanded ? "오늘은 확장을 마쳤어요." : open ? "마감 뒤에 하나를 골라요." : "오늘 하나를 고를 수 있어요."),73,16);
            for (int i=0;i<3;i++)
            {
                var item=(FitOut)(i+(showFacilities ? 0 : 3));
                float x=(i-1)*140;
                bool full=Store.FullyBuilt(item), possible=Store.RoomFor(item);
                Art(Leaf,UpgradeArt(item),x,44,46,39);
                InkAt(Leaf,UpgradeLabel(item),18,x,12,126,25);
                InkAt(Leaf,full ? "모두 갖췄어요" : UpgradeEffect(item),15,x,-9,137,21);
                // The bar is the purse against the price: how near the next step is.
                if (!full && possible) Meter(Leaf,x,-25,112,9,Part(Store.Cash,Store.UpgradePrice(item)),
                    Store.Cash<Store.UpgradePrice(item) ? BarHoney : BarLeaf);
                string why=full ? "완료" : possible ? Store.UpgradePrice(item)+"G" :
                    item==FitOut.Staff ? "증축 먼저" : "고용 먼저";
                var button=Choice("Improve "+item,why,x,-56,125,
                    ()=>{ selection=item; ShowPage(Page.Upgrade); },full ? art.mint : art.honey,17,50);
                button.interactable=!full;
            }
            Choice("Swap upgrades",showFacilities ? "증축, 고용, 지점" : "오븐, 진열대, 반죽기",0,-109,230,()=>
            {
                showFacilities=!showFacilities;
                ShowPage(Page.Equipment);
            },art.mint,16,50);
        }

        void PurchasePage()
        {
            string name=UpgradeLabel(selection);
            string effect=UpgradeEffect(selection);
            Title(name);
            Art(Leaf,UpgradeArt(selection),0,49,63,57);
            Line(effect,4,19);
            int cost=Store.UpgradePrice(selection);
            string status=!Store.RoomFor(selection) ? selection==FitOut.Staff ? "먼저 본점을 넓혀 주세요." : "알바를 먼저 고용해 주세요." :
                Store.Arrears>0 ? "밀린 임대료 "+Count(Store.Arrears)+"G를 다음 마감 때 내면 고를 수 있어요." :
                Store.Expanded ? "다음 영업이 끝나면 또 고를 수 있어요." :
                Store.Hours!=ShopHours.Closed ? "영업을 마치면 선택할 수 있어요." :
                Store.Cash<cost ? (cost-Store.Cash)+"G 더 모으면 돼요." :
                (selection==FitOut.Staff ? "고용 후 " : selection==FitOut.Branch ? "개점 후 " : "투자 후 ")+Gold(Store.Cash-cost)+"G 남아요.";
            Line("보유 "+Gold(Store.Cash)+"G    ·    비용 "+cost+"G",-24,17);
            Line(status,-51,16);
            Choice("Cancel","돌아가기",-92,-96,140,()=>ShowPage(Page.Equipment),art.mint);
            var buy=Choice("Buy equipment",selection==FitOut.Staff ? "고용하기" : selection==FitOut.Branch ? "개점하기" :
                selection==FitOut.Floor ? "넓히기" : "설치하기",82,-96,161,()=>
            {
                if (!Store.Improve(selection)) return;
                investmentName=name;
                investmentEffect=effect;
                run.Cook.Expand(Store.FloorLevel);
                Post(1.55f);
                ShowPage(selection==FitOut.Branch ? Page.Network : Page.Floor);
            });
            buy.interactable=Store.CanImprove(selection);
        }

        public void CustomerPage()
        {
            if (Store.Customer==BuyerStep.Looking)
            {
                Notify("예산은 "+Store.Limit+"골드예요");
                return;
            }
            if (Store.Wanted==Bread.None || Store.Customer!=BuyerStep.Waiting) ShowPage(Page.Ledger);
            else ShowPage(Page.Customer);
        }
        void Buyer()
        {
            var id=Store.Wanted;
            int visit=Store.Completed, order=Store.OrderSize(visit);
            var profile=Store.Profile(visit);
            var patron=Store.PatronAt(visit);
            string who=patron==Patron.Picky && Store.CriticDay ? "비평가" : patron==Patron.Casual ? GuestName(profile.kind) : PatronName(patron);
            Title(who+(Store.Overpriced ? ", 예산 초과" : Store.Impatient ? ", 기다리는 중" : ""));
            Art(Leaf,art.MenuPicture(id),-148,46,100,80);
            if (patron!=Patron.Casual) Art(Leaf,PatronIcon(patron),-196,82,26,26);
            InkAt(Leaf,Name(id)+(order>1 ? " "+order+"개" : "")+" 주세요",19,62,68,300,26,TextAnchor.MiddleLeft);
            InkAt(Leaf,Store.Overpriced ? "조금 더 싼 빵은 없나요?" : PatronWish(visit,patron,profile.kind),15,62,45,300,20,TextAnchor.MiddleLeft);
            InkAt(Leaf,"예산",14,-70,21,36,18,TextAnchor.MiddleLeft);
            InkAt(Leaf,Store.Limit+"G",18,-22,21,56,23,TextAnchor.MiddleLeft).color=LeafInk;
            InkAt(Leaf,"판매가",14,52,21,48,18,TextAnchor.MiddleLeft);
            InkAt(Leaf,Store.Price(id)+"G",18,108,21,60,23,TextAnchor.MiddleLeft).color=Store.Price(id)>Store.Limit ? RoseInk : LeafInk;
            // A bargain runs on its own clock, and someone who came for one thing leaves without it.
            int left=Store.Negotiating ? Store.NegotiationLeft : Store.WillLeave ? Store.LeavesIn : Math.Max(0,profile.patienceMs-Store.Waited);
            int whole=Store.WillLeave && !Store.Negotiating ? 2*profile.patienceMs : profile.patienceMs;
            bool hurry=Store.Impatient || Store.Negotiating || left*3<whole;
            InkAt(Leaf,Store.WillLeave ? "떠나기까지" : "기다림",14,-57,-2,62,18,TextAnchor.MiddleLeft);
            Meter(Leaf,54,-2,146,12,Part(left,whole),hurry ? BarRose : BarLeaf);
            InkAt(Leaf,(left+999)/1000+"초",16,158,-2,52,21,TextAnchor.MiddleLeft).color=hurry ? RoseInk : Ink;
            bool stocked=Store.OrderReady;
            int tier=BakeryBusiness.BudgetTier(id,Store.Limit);
            if (stocked)
                Choice("Match budget",BakeryBusiness.Quote(id,tier)+"G로 가격 바꾸기",0,-47,254,()=>
                {
                    if (!Store.SetPrice(id,tier) || !Store.Offer(id)) return;
                    Post(1.65f);
                    ShowPage(Page.Floor);
                },null,17,50);
            else
                Choice("Make order",Store.Overpriced ? Name(id)+" "+BakeryBusiness.Quote(id,tier)+"G로 준비" : Name(id)+" 준비하기",0,-47,254,()=>
                {
                    if (!Store.SetPlan(id)) return;
                    if (Store.Overpriced) Store.SetPrice(id,tier);
                    Post();
                    if (Store.Packs(id)<Math.Max(1,order-Store.Reserved(id))) Market(id);
                    else ShowPage(Page.Floor);
                },null,17,50);
            var substitute=Bread.None;
            foreach (var r in BakeryMenu.All)
                if (r.Id!=id && Store.CanOffer(r.Id) && (substitute==Bread.None || Store.Price(r.Id)>Store.Price(substitute)))
                    substitute=r.Id;
            if (substitute!=Bread.None)
                Choice("Offer",Name(substitute)+" 권하기",-94,-103,201,()=>
                {
                    if (!Store.Offer(substitute)) return;
                    Post(1.52f);
                    ShowPage(Page.Floor);
                },art.mint,17,50);
            Choice("Goodbye","손님 보내기",substitute==Bread.None ? 0 : 112,-103,152,()=>
            {
                if (!Store.LetGo()) return;
                Post(.84f);
                ShowPage(Page.Floor);
            },art.Tool("pill_pink"),17,50);
        }

        static string Signed(int n) => n>0 ? "+"+n : n.ToString();
        void NextDay()
        {
            run.Cancel();
            if (!Store.Tomorrow()) return;
            noticeLeft=0;
            Post(1.61f);
            ShowPage(Page.Floor);
        }

        int reportFrom;
        void Breakdown()
        {
            Title("빵별 손익");
            // Use the prices paid at the register, including price changes and
            // substitutions. The whole batch was paid for even if some was left.
            var menu = Menu();
            menu.RemoveAll(id=>Store.Made(id)==0);
            int count=Math.Min(4,menu.Count-reportFrom);
            if (count==0) Line("오늘은 구운 빵이 없어요.",13);
            for(int i=0;i<count;i++)
            {
                var id=menu[reportFrom+i];
                float x=(i-(count-1)*.5f)*105;
                long gain=(long)Store.Revenue(id)-Store.Spent(id);
                Art(Leaf,art.MenuPicture(id),x,60,47,38);
                InkAt(Leaf,Name(id),16,x,30,99,21);
                Meter(Leaf,x,13,82,9,Part(Store.Sold(id),Store.Made(id)),Store.Sold(id)<Store.Made(id) ? BarRose : BarLeaf);
                InkAt(Leaf,$"{Store.Sold(id)}/{Store.Made(id)}개 판매",14,x,-3,99,19);
                InkAt(Leaf,"매출 "+Store.Revenue(id)+"G",15,x,-22,99,20);
                InkAt(Leaf,"원가 "+Store.Spent(id)+"G",15,x,-41,99,20);
                InkAt(Leaf,Gain(gain)+"G",18,x,-62,101,24).color=Money(gain);
            }
            if (menu.Count>4)
                Choice("Flip",reportFrom+4<menu.Count ? "다음 빵" : "처음 빵",-85,-103,125,()=>
                {
                    reportFrom=reportFrom+4>=menu.Count ? 0 : reportFrom+4;
                    ShowPage(Page.Breakdown);
                });
            Choice("Back to receipt","정산으로",menu.Count>4 ? 77 : 0,-103,154,()=>ShowPage(Page.Summary),art.mint);
        }

        void Options()
        {
            Title("가게 설정");
            Choice("Switch sound",soundOn ? "소리 켜짐" : "소리 꺼짐",-92,42,167,()=>
            {
                soundOn=!soundOn;
                audioSwitch();
                ShowPage(Page.Options);
            },soundOn ? art.mint : art.honey);
            Choice("Help","영업 안내",92,42,167,()=>ShowPage(Page.Tips));
            Choice("Owners","가게 경영",-92,-82,167,OpenDesk,art.mint);
            Choice("Resume","가게로 돌아가기",92,-82,167,()=>ShowPage(Page.Floor));
            if (quietBook) Line("이 장부에는 저장할 수 없어요.",-19,16);
            else Choice("Consign",Store.AcceptConsignment ? "부재 중 위탁 판매 켜짐" : "부재 중 위탁 판매 꺼짐",0,-20,348,()=>
            {
                Store.ToggleConsignment();
                Post();
                ShowPage(Page.Options);
            },Store.AcceptConsignment ? art.mint : art.honey,16);
        }

        void Tips()
        {
            Title("영업 안내");
            Line("아침에는 손님이 찾을 빵을 보고 재료를 사요.",54);
            Line("반죽대를 누르면 재료를 보고 양을 맞출 수 있어요.",21);
            Line("다 구운 뒤 2초 안에 꺼내면 25% 더 받아요.",-12);
            Line("오늘 번 돈은 문을 닫고 가게를 넓힐 때 써요.",-45);
            Choice("Read recipes","레시피 노트",0,-93,163,OpenBook);
        }
    }
}
