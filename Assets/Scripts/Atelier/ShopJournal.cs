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
            else if (page==Page.Return) LeaveReturn(Page.Floor);
            else if (page==Page.Transfer) LeaveTransfer();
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
            RemoveSheet();
            page=nextPage;
            if (page!=Page.Options) previewMusic=false;
            service.gameObject.SetActive(!Blocked);
            savedStep=-1;
            if (!Blocked) return;
            shade.gameObject.SetActive(true);
            sheet=Picture(Safe,"Bakery "+page,art.shopBoard);
            sheet.raycastTarget=true;
            Place(sheet.transform,.5f,.5f,0,0,478,PaperHeight);
            if (page!=Page.Summary && page!=Page.ReadOnly)
            {
                var close=Paper(Leaf,"Close page",StreetOpen ? art.villageRose : Ivory,BackPage,197,100,50,50);
                if (StreetOpen) InkAt(close.transform,"닫기",17,0,-5,54,25);
                else Art(close.transform,art.Tool("close"),0,2,26,26);
            }
            switch (page)
            {
                case Page.Return: ReturnPage(); break;
                case Page.Growth: GrowthPage(); break;
                case Page.Contract: ContractPage(); break;
                case Page.Team: TeamPage(); break;
                case Page.Duties: DutiesPage(); break;
                case Page.Dispatch: DispatchPage(); break;
                case Page.Street: case Page.Stroll: StreetPage(); break;
                case Page.Transfer: TransferPage(); break;
                case Page.Mission: MissionPage(); break;
                case Page.Policy: PolicyPage(); break;
                case Page.Book: case Page.Prepare: Recipes(); break;
                case Page.PickBread: BreadChoices(); break;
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
            Paper(Leaf,id,artPaper ? artPaper : Honey,click,x,y,w,52,label,size);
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
            Title("치즈의 자동 보충");
            Choice("Automation",Store.Automatic ? "자동 끄기" : "자동 켜기",-139,48,128,()=>
            {
                run.Automate(!Store.Automatic);
                noticeLeft=0;
                Post();
                ShowPage(Page.Policy);
            },Store.Automatic ? Mint : Honey);
            Choice("Targets","메뉴 · 재고",0,48,128,OpenBook);
            Choice("Growth","매장 확장",139,48,128,()=>ShowPage(Page.Growth),Mint);
            Line("목표를 누르면 1개씩 늘고 최대 다음은 0개(중지)예요.",3,16);
            Line(!Store.HasSettlement ? "마지막 손님이 나가면 다음 날이 시작돼요." :
                $"어제 매출 {Store.YesterdaySales}  ·  이익 {Store.YesterdayProfit}  ·  투자 {Store.YesterdayPurchases}",-30,16);
            Choice("Ledger today","오늘 장부",-139,-88,128,()=>ShowPage(Page.Ledger));
            Choice("Small goals","짧은 목표",0,-88,128,()=>ShowPage(Page.Mission),art.Tool("rose"));
            Choice("Profit today","빵별 손익",139,-88,128,()=>{ reportFrom=0; ShowPage(Page.Breakdown); },Mint);
        }

        void RecipeDetails()
        {
            var r=ShopMenu.Get(chosenBread);
            bool secret=r.Hidden && !Store.Known(r.Id);
            Title(secret ? "숨은 레시피" : r.Name);
            if (secret)
            {
                Art(Leaf,art.Tool("star"),0,44,56,56);
                Line(r.Hint,-6,19);
                Line("이대로 담아 반죽대에서 섞어 보세요.",-38,16);
                var follow=Choice("Try recipe", Store.CanMix ? "직접 담기" : "지금은 담을 수 없어요",0,-87,205,()=>
                {
                    if (!Store.FollowHint(r.Id)) return;
                    noticeLeft=0;
                    Post();
                    ShowPage(Page.Floor);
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
                float x=-79+place++*83;
                Art(Leaf,supplies[i].sprite,x,48,43,42);
                InkAt(Leaf,n+"개",16,x+35,45,34,27);
            }
            string stats = Store.Available(r.Id)
                ? $"원가 {Store.Cost(r)}   ·   이익 {Signed(Store.Price(r.Id)-Store.Cost(r))}   ·   굽기 {Store.Seconds(r)}초"
                : $"한 개 원가 {Store.Cost(r)}골드   ·   굽기 {Store.Seconds(r)}초";
            InkAt(Leaf,stats,16,39,18,306,22);
            if (!Store.Available(r.Id))
            {
                Line($"판매가 {r.Price}골드    ·    보유 {Gold(Store.Cash)}골드",-32);
                bool funds=Store.Cash>=r.UnlockCost;
                var study=Choice("Learn",!Store.CanManage ? "영업 준비 중에 배워요" :
                    Store.Step!=BakeStep.Empty ? "진열 후 배울 수 있어요" :
                    funds ? $"{r.UnlockCost}골드로 배우기" : $"{r.UnlockCost}골드 필요",0,-87,243,()=>
                {
                    if (!Store.Learn(r.Id)) return;
                    Post(Foley.Upgrade);
                    ShowPage(Page.Price);
                });
                study.interactable=funds && Store.CanManage && Store.Step==BakeStep.Empty;
                return;
            }
            InkAt(Leaf,Forecast(r.Id),15,39,-3,307,21);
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
                },on ? Mint : Ivory);
                if (on) Art(price.transform,art.Tool("check"),-37,3,18,18);
            }
            bool featured=Store.Featured.Id==r.Id;
            if (Store.Continuous)
            {
                int goal=Store.Goal(r.Id);
                Choice("Goal","목표 "+goal+"개",-141,-92,128,()=>
                {
                    Store.SetGoal(r.Id,(goal+1)%(Store.Capacity+1));
                    Post();
                    ShowPage(Page.Price);
                },art.Tool("sky"));
            }
            var sign=Choice("Promote",featured ? "오늘의 빵" : "오늘의 빵으로",
                Store.Continuous ? -5 : -95,-92,Store.Continuous ? 134 : 177,()=>
            {
                if (!Store.Promote(r.Id)) return;
                Post(1.47f);
                ShowPage(Page.Price);
            },art.Tool("rose"));
            sign.interactable=Store.CanManage && !featured;
            Choice("Pin recipe",run.CanReserve ? "다음 판 예약" : run.CanPrepare ? "재료 자동 담기" : "작업 중",Store.Continuous ? 135 : 94,
                -92,Store.Continuous ? 137 : 171,()=>ChooseBread(r.Id),Mint).interactable=run.CanPrepare;
        }

        void BatchSize()
        {
            var r=run.Guide;
            Title("한 번에 구울 수량");
            int space=Store.Space;
            Line(r==null ? (Store.Trial?.Hint ?? "아직 맞는 조합이 없어요. 재료를 바꿔 보세요.") :
                $"{BowlName(r)}    ·    진열대 빈자리 {space}칸    ·    보유 {Gold(Store.Cash)}골드",55);
            for(int i=1;i<=Store.BatchLimit;i++)
            {
                int n=i;
                float x=(n-(Store.BatchLimit+1)*.5f)*83;
                var count=Choice("Quantity "+n,n+"개",x,8,78,()=>
                {
                    if (!Store.SetPortions(n)) return;
                    run.HoldBowl();
                    Post();
                    ShowPage(Page.Floor);
                },n==Store.Portions ? Mint : Honey);
                bool free=Store.Sample && r?.Id==Bread.Cheese && n==1;
                int cost=free || r==null ? 0 : Store.BatchCost(r,n);
                count.interactable=r!=null && n<=space && cost<=Store.Cash;
                if (r!=null) InkAt(Leaf,free ? "무료" : cost+"골드",15,x,-31,78,22);
            }
            var planned=run.Plan;
            if (planned.flour+planned.milk+planned.egg>0)
            {
                InkAt(Leaf,"하나씩 빼기",14,-88,-54,205,18);
                for (int i=0;i<3;i++)
                {
                    var item=(Ingredient)i;
                    int n=ShopRun.Measure(planned,item);
                    float x=-159+72*i;
                    var back=Paper(Leaf,"Remove "+item,art.Tool("ivory"),()=>
                    {
                        if (!run.PutBack(item)) return;
                        Post(1.01f);
                        ShowPage(Page.Portions);
                    },x,-90,67,50);
                    Art(back.transform,supplies[i].sprite,-10,2,27,26);
                    InkAt(back.transform,n.ToString(),16,15,2,21,25);
                    back.interactable=n>0;
                    if (n==0) back.image.color=new Color(.95f,.93f,.89f,1);
                }
                Choice("Clear bowl","전부 빼기",110,-89,153,()=>
                {
                    run.Cancel();
                    Store.ReturnIngredients();
                    Post();
                    ShowPage(Page.Floor);
                    Notify("재료를 돌려놨어요");
                },art.Tool("rose"));
            }
            else if (run.NextRecipe!=Bread.None)
                Choice("Cancel reservation",Name(run.NextRecipe)+" 예약 취소",0,-85,205,()=>
                {
                    run.CancelReservation();
                    Post();
                    ShowPage(Page.Floor);
                    Notify("다음 판 예약을 취소했어요");
                },art.Tool("rose"));
            else Line("재료비는 반죽할 때 한 번만 나가요.",-85,16);
        }

        List<Bread> Menu()
        {
            var menu=new List<Bread>();
            foreach (var r in ShopMenu.All) if (Store.Known(r.Id)) menu.Add(r.Id);
            return menu;
        }

        void LedgerPage()
        {
            Title($"{Store.Day}일차  ·  가게 장부");
            if (Store.Continuous)
                Choice("Growth","확장",-158,104,94,()=>ShowPage(Page.Growth),Mint);
            var list=Menu();
            if (offset>=list.Count) offset=0;
            int shown=Mathf.Min(4,list.Count-offset);
            Line(Store.Staff==0 ?
                $"손님 {Store.Guests-Store.Completed}명 남음     매출 {Gold(Store.Sales)}     재료비 {Gold(Store.Materials)}     이익 {Gold(Store.Profit)}" :
                $"매출 {Gold(Store.Sales)}   재료비 {Store.Materials}   급여 {Store.Wages}   예상 이익 {Store.Profit}",65,16);
            for (int j=0;j<shown;j++)
            {
                Bread id=list[offset+j];
                float x=(j-(shown-1)*.5f)*104;
                var pick=Paper(Leaf,"Details "+id,art.Tool(id==Store.Featured.Id ? "mint" : "ivory"),()=>Select(id),x,4,99,95);
                Art(pick.transform,art.MenuPicture(id),0,21,43,34);
                if(id==Store.Featured.Id) Art(pick.transform,art.Tool("star"),32,32,23,23);
                InkAt(pick.transform,Name(id),16,0,-6,84,21);
                InkAt(pick.transform,Store.Price(id)+"골드",14,0,-24,79,21);
                InkAt(Leaf,$"진열 {Store.Stock(id)}  주문 {Store.Demand(id)}",14,x,-56,103,22);
            }
            if (list.Count>4)
                Choice("More loaves",offset+4<list.Count?"다음 빵":"처음으로",-157,-101,98,()=>
                {
                    offset=offset+4<list.Count ? offset+4 : 0;
                    ShowPage(Page.Ledger);
                },art.Tool("rose"));
            var book=Choice("Ledger recipes","레시피 노트",list.Count>4 ? -36 : -86,-101,133,OpenBook);
            book.image.preserveAspect=false;
            Choice("Equipment","설비 바꾸기",list.Count>4 ? 113 : 84,-101,145,()=>ShowPage(Page.Equipment),Mint);
        }

        static string UpgradeLabel(FitOut option) => option==FitOut.Showcase ? "진열대" :
            option==FitOut.Mixer ? "반죽기" : "화덕";
        static string UpgradeEffect(FitOut option) => option==FitOut.Showcase ? "진열 6개에서 10개" :
            option==FitOut.Mixer ? "한 판 3개에서 5개" : "굽는 시간 단축";
        Sprite UpgradeArt(FitOut option) => option==FitOut.Showcase ? art.Tool("basket") :
            option==FitOut.Mixer ? supplies[0].sprite : art.Tool("oven");

        void EquipmentPage()
        {
            Title("가게 설비");
            Line($"보유 {Gold(Store.Cash)}골드",61);
            for (int i=0;i<3;i++)
            {
                var item=(FitOut)i;
                float x=(i-1)*141;
                Art(Leaf,UpgradeArt(item),x,18,49,47);
                InkAt(Leaf,UpgradeLabel(item),19,x,-20,126,28);
                InkAt(Leaf,UpgradeEffect(item),15,x,-47,135,24);
                var button=Choice("Improve "+item,Store.Owns(item) ? "설치함" : BakeryBusiness.UpgradePrice(item)+"골드",x,-91,124,
                    ()=>{ selection=item; ShowPage(Page.Upgrade); },Store.Owns(item) ? Mint : Honey);
                button.interactable=!Store.Owns(item);
            }
        }

        void PurchasePage()
        {
            Title(UpgradeLabel(selection)+" 바꾸기");
            Art(Leaf,UpgradeArt(selection),0,39,67,60);
            Line(UpgradeEffect(selection),-14,18);
            int cost=BakeryBusiness.UpgradePrice(selection);
            Line(Store.CanManage && Store.Step==BakeStep.Empty ?
                $"보유 {Gold(Store.Cash)}골드    ·    설비비 {cost}골드" : "굽는 빵이 없을 때 바꿀 수 있어요.",-45,16);
            Choice("Cancel","돌아가기",-92,-90,140,()=>ShowPage(Page.Equipment),Mint);
            var buy=Choice("Buy equipment",cost>Store.Cash ? "골드 부족" : "설치하기",82,-90,161,()=>
            {
                if (!Store.Improve(selection)) return;
                Post(Foley.Upgrade);
                ShowPage(Page.Equipment);
            });
            buy.interactable=Store.Step==BakeStep.Empty && Store.CanManage && cost<=Store.Cash;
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
            Title("카운터의 손님");
            Art(Leaf,art.MenuPicture(id),-129,47,69,57);
            InkAt(Leaf,Name(id)+" 주세요",20,41,60,258,28);
            InkAt(Leaf,$"예산 {Store.Limit}골드   ·   판매가 {Store.Price(id)}골드",16,41,31,286,26);
            bool stocked=Store.Stock(id)>0;
            int tier=BakeryBusiness.BudgetTier(id,Store.Limit);
            if (stocked)
                Choice("Match budget",BakeryBusiness.Quote(id,tier)+"골드로 가격 바꾸기",0,-23,243,()=>
                {
                    if (!Store.SetPrice(id,tier) || !Store.Offer(id)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Floor);
                });
            else
                Choice("Make order",run.CanPrepare ? Name(id)+" 재료 담기" : "먼저 작업을 마쳐요",
                    0,-23,226,()=>ChooseBread(id)).interactable=run.CanPrepare;
            var substitute=Bread.None;
            foreach (var r in ShopMenu.All)
                if (r.Id!=id && Store.CanOffer(r.Id) && (substitute==Bread.None || Store.Price(r.Id)>Store.Price(substitute)))
                    substitute=r.Id;
            if (substitute!=Bread.None)
                Choice("Offer",Name(substitute)+" 권하기",-94,-88,201,()=>
                {
                    if (!Store.Offer(substitute)) return;
                    Post(Foley.Coins);
                    ShowPage(Page.Floor);
                },Mint);
            Choice("Goodbye","손님 보내기",substitute==Bread.None ? 0 : 112,-88,152,()=>
            {
                if (!Store.LetGo()) return;
                Post(.84f);
                ShowPage(Page.Floor);
            },art.Tool("rose"));
        }

        static string Signed(int n) => n>0 ? "+"+n : n.ToString();
        void Receipt()
        {
            Title(Store.Day+"일차 영업 마감");
            Art(Leaf,art.Tool("coin"),-145,39,48,48);
            InkAt(Leaf,"영업이익  "+Signed(Store.Profit)+"골드",23,30,51,288,37);
            InkAt(Leaf,$"매출 {Store.Sales}    재료비 {Store.Materials}    설비·배움 {Store.Purchases}",16,30,20,320,26);
            Line($"판매 {Store.UnitsSold}개    놓친 손님 {Store.Missed}명    단골 {Signed(Store.NextRegulars-Store.Regulars)}명",-13);
            Line(Store.OnDisplay>0 ? $"남은 빵 {Store.OnDisplay}개는 이웃과 나눠요." :
                Store.PriceLosses>0 ? $"{Store.PriceLosses}명은 예산보다 빵이 비쌌어요." :
                Store.Missed>0 ? "다음엔 주문 예상을 보고 수량을 맞춰 봐요." : "오늘 준비한 빵이 다 팔렸어요.",-47,16);
            Choice("Results","빵별 손익",-98,-94,157,()=>{ reportFrom=0; ShowPage(Page.Breakdown); });
            Choice("Tomorrow", "내일 준비하기",89,-94,194,()=>
            {
                run.Cancel();
                if (!Store.Tomorrow()) return;
                Post(1.61f);
                ShowPage(Page.Floor);
                Notify(Special());
            },Mint,19);
        }

        int reportFrom;
        void Breakdown()
        {
            Title(Store.Transfer.active ? "이관 후 빵별 손익" : Store.Day+"일차  ·  빵별 손익");
            // Use the prices paid at the register, including price changes and
            // substitutions. The whole batch was paid for even if some was left.
            var menu = Menu();
            menu.RemoveAll(id=>Store.Made(id)==0 && Store.Spent(id)==0);
            if (menu.Count==0) Line("아직 만든 빵이 없어요.",0);
            int count=Math.Min(4,menu.Count-reportFrom);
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
                Choice("Flip",reportFrom+4<menu.Count ? "다음 빵" : "처음으로",-85,-101,125,()=>
                {
                    reportFrom=reportFrom+4<menu.Count ? reportFrom+4 : 0;
                    ShowPage(Page.Breakdown);
                });
            Choice("Back to receipt",Store.Continuous ? "자동 보충" : "결산으로",menu.Count>4 ? 77 : 0,-101,154,()=>ShowPage(Store.Continuous ? Page.Policy : Page.Summary),Mint);
        }

        string Special()
        {
            var ingredient=(Ingredient)((Store.Day-2)%3);
            return IngredientName(ingredient)+" "+Store.Unit(ingredient)+"골드 특가";
        }

        void Options()
        {
            Title("가게 설정");
            // Preserve the buttons and their raycast targets across rapid taps.
            var volume=InkAt(Leaf,"",19,0,48,180,29);
            var hint=Line("",-99,16);
            Button mute=null,listen=null,master=null;
            void SetLabel(Button button,string words,Sprite paper)
            {
                button.GetComponentInChildren<Text>().text=words;
                button.image.sprite=paper;
                Glaze(button.image,52);
            }
            void Refresh()
            {
                volume.text=$"마을 음악 {mix.Percent}%";
                SetLabel(mute,mix.Muted ? "음소거 해제" : "음악 음소거",mix.Muted ? art.Tool("rose") : Ivory);
                SetLabel(listen,previewMusic ? "듣기 중지" : "미리 듣기",previewMusic ? Mint : Honey);
                listen.interactable=previewMusic || soundOn && mix.Audible;
                SetLabel(master,soundOn ? "전체 소리 켜짐" : "전체 소리 꺼짐",soundOn ? Mint : Honey);
                hint.text=quietBook ? "체험 중인 영업은 저장되지 않아요." :
                    !soundOn ? "미리 들으려면 전체 소리를 켜세요." :
                    mix.Muted ? "음악만 껐어요. 효과음은 그대로예요." :
                    mix.Percent==0 ? "미리 들으려면 음악을 키우세요." :
                    "오븐 러시는 1분씩 세 판, 가게와 따로 저장돼요.";
            }
            void Change(UnityAction change)
            {
                change();
                saveMusic();
                Refresh();
            }
            Choice("Music down","줄이기",-149,47,104,()=>Change(mix.Quieter));
            Choice("Music up","키우기",149,47,104,()=>Change(mix.Louder));
            mute=Choice("Mute music","",-140,-7,131,()=>Change(mix.ToggleMute));
            listen=Choice("Preview music","",0,-7,129,()=>
            {
                previewMusic=!previewMusic;
                Refresh();
            });
            master=Choice("Switch sound","",140,-7,131,()=>
            {
                soundOn=!soundOn;
                audioSwitch();
                Refresh();
            },Honey,16);
            Refresh();
            Choice("Help","영업 안내",-96,-61,178,()=>ShowPage(Page.Tips));
            Choice("Rush","오븐 러시",96,-61,178,()=>{ previewMusic=false; rush(); },art.Tool("rose"));
        }

        void Tips()
        {
            Title("영업 안내");
            Line("레시피에서 빵을 고르면 치즈가 재료를 담아요.",54);
            Line("직접 더 담아도 돼요. 반죽대에서 만들 빵을 골라요.",21,16);
            Line(Store.Continuous ? "빵이 없으면 30초, 비싸면 14초 기다려요." : "다 구운 빵을 진열하고 문을 열면 손님이 와요.",-12);
            Line(Store.Continuous ? "자동 보충을 켜면 치즈가 알아서 빵을 채워요." : "단골이 늘면 더 많은 손님이 찾아와요.",-45);
            Choice("Read recipes","레시피 노트",0,-93,163,OpenBook);
        }
    }
}
