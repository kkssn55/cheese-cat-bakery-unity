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
            sheet=Picture(Safe,"Bakery "+page,art.Tool("album"));
            sheet.raycastTarget=true;
            Place(sheet.transform,.5f,.5f,0,0,478,PaperHeight);
            if (OnStreet)
            {
                shade.gameObject.SetActive(false);
                sheet.enabled=false;
                Network();
                return;
            }
            if (page!=Page.Summary && page!=Page.ReadOnly)
            {
                var close=Paper(Leaf,"Close page",art.Tool("close"),BackPage,200,106,50,50);
                close.image.preserveAspect=true;
            }
            switch (page)
            {
                case Page.Desk: DeskPage(); break;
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
        Button Choice(string id,string label,float x,float y,float w,UnityAction click,Sprite artPaper=null,int size=17) =>
            Paper(Leaf,id,artPaper ? artPaper : art.honey,click,x,y,w,52,label,size);
        void OpenBook() => ShowPage(Store.Hours==ShopHours.Closed ? Page.Summary : Page.Book);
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
            Art(Leaf,art.MenuPicture(r.Id),-157,39,89,71);
            int place=0;
            for (int i=0;i<3;i++)
            {
                int n=ShopRun.Measure(r.Ingredients,(Ingredient)i);
                if (n==0) continue;
                float x=-87+place++*66;
                Art(Leaf,supplies[i].sprite,x,50,34,35);
                InkAt(Leaf,n+"개",15,x+32,48,31,24);
            }
            int included=IngredientStock.Special(r.Id);
            Art(Leaf,SupplyIcon(included),112,50,33,32);
            InkAt(Leaf,SupplyName(included)+" 포함",14,171,47,81,23);
            string stats = Store.Available(r.Id)
                ? $"원가 {Store.Cost(r)}   ·   이익 {Signed(Store.Margin(r.Id,Store.PriceLevel(r.Id)))}   ·   굽기 {Store.Seconds(r)}초"
                : $"한 개 원가 {Store.Cost(r)}골드   ·   굽기 {Store.Seconds(r)}초";
            InkAt(Leaf,stats,16,39,18,306,22);
            if (!Store.Available(r.Id))
            {
                Line($"판매가 {r.Price}골드    ·    보유 {Gold(Store.Cash)}골드",-32);
                bool funds=Store.Cash>=r.UnlockCost;
                var study=Choice("Learn",Store.Hours!=ShopHours.Preparing ? "영업 준비 중에 배워요" :
                    Store.Step!=BakeStep.Empty ? "진열 후 배울 수 있어요" :
                    funds ? $"{r.UnlockCost}골드로 배우기" : $"{r.UnlockCost}골드 필요",0,-87,243,()=>
                {
                    if (!Store.Learn(r.Id)) return;
                    Post(1.63f);
                    ShowPage(Page.Price);
                });
                study.interactable=funds && Store.Hours==ShopHours.Preparing && Store.Step==BakeStep.Empty;
                return;
            }
            int looking=Store.Demand(r.Id);
            int tierNow=Store.PriceLevel(r.Id);
            InkAt(Leaf,looking>0 ? (Store.Cashier>=0 ? "가격 조정 전 " : "구매 예상  ")+
                $"{Store.Buyers(r.Id,tierNow)}/{looking}명  ·  {Store.Chance(r.Id,tierNow)}%" :
                "이 빵을 찾는 손님이 없어요",15,39,-3,307,20).color=tierNow>0 ? RoseInk : LeafInk;
            InkAt(Leaf,"판매가",16,-170,-39,68,24);
            for(int i=-1;i<=1;i++)
            {
                int tier=i;
                bool on=Store.PriceLevel(r.Id)==tier;
                var price=Choice("Price "+tier,BakeryBusiness.Quote(r.Id,tier)+"골드",34+i*111,-38,105,()=>
                {
                    if (!Store.SetPrice(r.Id,tier)) return;
                    Post();
                    ShowPage(Page.Price);
                },on ? art.mint : art.honey);
                if (on) Art(price.transform,art.Tool("check"),-39,10,24,24);
            }
            bool featured=Store.Featured.Id==r.Id;
            var sign=Choice("Promote",featured ? "오늘의 빵" : "오늘의 빵으로",-95,-92,177,()=>
            {
                if (!Store.Promote(r.Id)) return;
                Post(1.47f);
                ShowPage(Page.Price);
            },art.Tool("pill_pink"));
            sign.interactable=Store.Hours==ShopHours.Preparing && !featured;
            Choice("Pin recipe",Store.Packs(r.Id)>0 ? "이 빵 준비하기" : "재료 사기",94,-92,171,()=>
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
            },art.mint);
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
                InkAt(Leaf,free ? "무료" : n>Store.Space ? "자리 부족" : Store.Cost(r)*n+"G",15,x,-35,81,22);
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
            Title(Store.Day+"일차  ·  가게 장부");
            var list=Menu();
            if (offset>=list.Count) offset=0;
            int shown=Mathf.Min(4,list.Count-offset);
            Line($"손님 {Store.Guests-Store.Completed}명 남음     매출 {Gold(Store.Sales)}     재료비 {Gold(Store.Materials)}     이익 {Gold(Store.Profit)}",67,16);
            for (int j=0;j<shown;j++)
            {
                Bread id=list[offset+j];
                float x=(j-(shown-1)*.5f)*104;
                var pick=Paper(Leaf,"Details "+id,art.Tool(id==Store.Featured.Id ? "tab_on" : "tab"),()=>Select(id),x,4,99,95);
                Art(pick.transform,art.MenuPicture(id),0,15,45,36);
                if(id==Store.Featured.Id) Art(pick.transform,art.Tool("star"),32,32,23,23);
                InkAt(pick.transform,Name(id),16,0,-13,84,21);
                InkAt(pick.transform,Store.Price(id)+"골드",14,0,-31,79,21);
                InkAt(Leaf,$"진열 {Store.Stock(id)}  주문 {Store.Demand(id)}",14,x,-56,103,22);
            }
            bool pages=list.Count>4;
            if (pages)
                Choice("More loaves",offset+4<list.Count?"다음 빵":"처음 빵",-169,-101,78,()=>
                {
                    offset=offset+4>=list.Count ? 0 : offset+4;
                    ShowPage(Page.Ledger);
                },art.Tool("pill_pink"));
            Choice("Ledger recipes","레시피",pages ? -85 : -156,-101,pages ? 78 : 99,OpenBook);
            Choice("Seat ledger","창가석",pages ? 0 : -53,-101,pages ? 78 : 99,()=>VisitTable(0),art.mint);
            Choice("Equipment","확장",pages ? 85 : 52,-101,pages ? 78 : 99,()=>ShowPage(Page.Equipment),art.mint);
            Choice("Visit shops","지점",pages ? 169 : 155,-101,pages ? 78 : 99,()=>ShowPage(Page.Network));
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

        void EquipmentPage()
        {
            bool open=Store.Hours!=ShopHours.Closed;
            Title(showFacilities ? "가게 설비" : "매장 키우기");
            Line("보유 "+Gold(Store.Cash)+"G   ·   "+
                (Store.Expanded ? "오늘 확장 완료" : open ? "마감 뒤 하나를 골라요" : "오늘은 한 가지만 골라요"),65,16);
            for (int i=0;i<3;i++)
            {
                var item=(FitOut)(i+(showFacilities ? 0 : 3));
                float x=(i-1)*140;
                bool full=Store.FullyBuilt(item);
                Art(Leaf,UpgradeArt(item),x,30,46,39);
                InkAt(Leaf,UpgradeLabel(item),18,x,-5,126,25);
                InkAt(Leaf,full ? "모두 갖췄어요" : UpgradeEffect(item),15,x,-27,137,21);
                string why=full ? "완료" : Store.RoomFor(item) ? Store.UpgradePrice(item)+"G" :
                    item==FitOut.Staff ? "증축 먼저" : "고용 먼저";
                var button=Choice("Improve "+item,why,x,-60,125,
                    ()=>{ selection=item; ShowPage(Page.Upgrade); },full ? art.mint : art.honey);
                button.interactable=!full;
            }
            Choice("Swap upgrades",showFacilities ? "증축 · 고용 · 지점" : "오븐 · 진열대 · 반죽기",0,-113,230,()=>
            {
                showFacilities=!showFacilities;
                ShowPage(Page.Equipment);
            },art.mint,16);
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
            var profile=Store.Profile(Store.Completed);
            Title(GuestName(profile.kind)+"  ·  "+(Store.Overpriced ? "예산 초과" : Store.Impatient ? "기다리는 중" : "주문"));
            InkAt(Leaf,Store.Negotiating ? ((Store.NegotiationLeft+999)/1000)+"초 남음" :
                $"{Store.Waited/1000}초 / {profile.patienceMs/1000}초",15,-129,4,130,21).color=Store.Impatient || Store.Negotiating ? RoseInk : LeafInk;
            Art(Leaf,art.MenuPicture(id),-129,47,69,57);
            InkAt(Leaf,Store.Overpriced ? "조금 더 싼 빵은 없나요?" : Name(id)+" 주세요",19,41,60,258,28);
            InkAt(Leaf,Wish(profile.kind),15,49,5,230,21);
            InkAt(Leaf,$"예산 {Store.Limit}골드   ·   판매가 {Store.Price(id)}골드",16,41,31,286,26);
            bool stocked=Store.Stock(id)>0;
            int tier=BakeryBusiness.BudgetTier(id,Store.Limit);
            if (stocked)
                Choice("Match budget",BakeryBusiness.Quote(id,tier)+"골드로 가격 바꾸기",0,-35,243,()=>
                {
                    if (!Store.SetPrice(id,tier) || !Store.Offer(id)) return;
                    Post(1.65f);
                    ShowPage(Page.Floor);
                });
            else
                Choice("Make order",Store.Overpriced ? Name(id)+" "+BakeryBusiness.Quote(id,tier)+"G로 준비" : Name(id)+" 준비하기",0,-35,254,()=>
                {
                    if (!Store.SetPlan(id)) return;
                    if (Store.Overpriced) Store.SetPrice(id,tier);
                    Post();
                    if (Store.Packs(id)==0) Market(id);
                    else ShowPage(Page.Floor);
                });
            var substitute=Bread.None;
            foreach (var r in BakeryMenu.All)
                if (r.Id!=id && Store.CanOffer(r.Id) && (substitute==Bread.None || Store.Price(r.Id)>Store.Price(substitute)))
                    substitute=r.Id;
            if (substitute!=Bread.None)
                Choice("Offer",Name(substitute)+" 권하기",-94,-96,201,()=>
                {
                    if (!Store.Offer(substitute)) return;
                    Post(1.52f);
                    ShowPage(Page.Floor);
                },art.mint);
            Choice("Goodbye","손님 보내기",substitute==Bread.None ? 0 : 112,-96,152,()=>
            {
                if (!Store.LetGo()) return;
                Post(.84f);
                ShowPage(Page.Floor);
            },art.Tool("pill_pink"));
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
            Title(Store.Day+"일차  ·  빵별 손익");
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
                Art(Leaf,art.MenuPicture(id),x,60,47,38);
                InkAt(Leaf,Name(id),16,x,29,99,20);
                InkAt(Leaf,$"판매 {Store.Sold(id)}/{Store.Made(id)}",15,x,7,99,20);
                InkAt(Leaf,"매출 "+Store.Revenue(id),15,x,-14,99,20);
                InkAt(Leaf,"원가 "+Store.Spent(id),15,x,-35,99,20);
                InkAt(Leaf,Signed(Store.Revenue(id)-Store.Spent(id))+"골드",18,x,-60,101,24);
            }
            if (menu.Count>4)
                Choice("Flip",reportFrom+4<menu.Count ? "다음 빵" : "처음 빵",-85,-101,125,()=>
                {
                    reportFrom=reportFrom+4>=menu.Count ? 0 : reportFrom+4;
                    ShowPage(Page.Breakdown);
                });
            Choice("Back to receipt","결산으로",menu.Count>4 ? 77 : 0,-101,154,()=>ShowPage(Page.Summary),art.mint);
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
