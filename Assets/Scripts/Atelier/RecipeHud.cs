using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        Page choiceOrigin;
        Bread requested;

        // A shelf tap in preparation mode is an order. The same tap from management
        // is only a preview, so checking prices never sends Cheese across the room.
        void Recipes()
        {
            bool quick=page==Page.Prepare;
            int count=Store.Known(Bread.Loaf) ? ShopMenu.All.Count : Recipe.All.Count;
            var shown=quick ? run.BatchOffer : default;
            bool shortWallet=shown.MissingGold>0;
            var swap=shortWallet ? run.Alternative(shown) : default;
            var manual=shortWallet ? run.Alternative(shown,true) : default;
            Grid(count,quick ? "미리 만들 빵" : "메뉴와 가격",!quick ? "빵을 눌러 가격과 목표 재고를 정해요." :
                run.Commission!=Bread.None ? Name(run.Commission)+" 한 개 · 진열까지 맡겼어요." :
                shortWallet ? $"보유 {Store.Cash}골드 · 한 개 재료비를 보고 골라요." :
                run.CanPrepare && Store.Customer==BuyerStep.Waiting && run.Ticket==TicketPrep.Missing ?
                    "손님 주문 · "+Name(Store.Wanted)+"   만들 빵을 골라요." :
                run.CanReserve ? "지금 하는 일을 마치고 다음 재료를 담아요." :
                run.CanPrepare ? "빵을 고르면 재료를 담아요. 수량은 위에서 정해요." : "작업 중에는 레시피를 확인할 수 있어요.");
            var selected=quick && run.Commission!=Bread.None ? run.Commission :
                shortWallet ? Bread.None : shown.Id!=Bread.None ? shown.Id : Store.Target.Id;
            if (quick)
            {
                bool assigned=run.Commission!=Bread.None;
                SplitLink("Batch",assigned ? "맡긴 빵" : "수량",
                    assigned ? "내역" : TrayCount(shown)+"개",()=>ShowPage(Page.Portions));
            }
            TopLink("Recipe mode",quick ? "가격과 목표" : "미리 준비",
                ()=>ShowPage(quick ? Page.Book : Page.Prepare));
            for (int i=0;i<count;i++)
            {
                var r=ShopMenu.All[i];
                bool ready=quick && run.CanPrepare && Store.Known(r.Id);
                RecipeCard(r,i,count,r.Id==selected,()=>
                {
                    if (ready && (r.Id==swap.Id || r.Id==manual.Id))
                    {
                        if (!swap.Matches(run.Alternative(shown)) || !manual.Matches(run.Alternative(shown,true)))
                        {
                            ShowPage(Page.Prepare);
                            Notify("주문과 재료비를 다시 확인해요");
                            return;
                        }
                        OpenAlternative(r.Id!=swap.Id);
                    }
                    else if (ready && r.Id==shown.Id)
                    {
                        if (!run.PickQuotedRecipe(shown))
                        {
                            ShowPage(Page.Prepare);
                            Notify("재료비와 주문을 다시 확인해요");
                            return;
                        }
                        FinishRecipe(r.Id,r.Id);
                    }
                    else if (ready) ChooseBread(r.Id);
                    else Select(r.Id);
                },shortWallet);
            }
        }

        float recipeHeight, recipeTop;
        void Grid(int count,string title,string hint)
        {
            int rows=(count+2)/3;
            float gap=Theme.cardGap;
            float available=PanelLimit-2*Theme.padding-Header-TextRow-Theme.gap;
            recipeHeight=Mathf.Min(U(rows==1 ? 224 : 184),(available-(rows-1)*gap)/rows);
            Panel(GridW,rows*recipeHeight+(rows-1)*gap+TextRow+Theme.gap,false);
            Title(title);
            hintLine=Line(hint,FirstY-TextRow/2,Theme.body);
            hintLine.alignment=TextAnchor.MiddleLeft;
            hintLine.color=Theme[Pigment.Cocoa600];
            recipeTop=FirstY-TextRow-Theme.gap-recipeHeight/2;
        }

        // One ingredient is already in the clue. Reveal neither the name,
        // the finished loaf nor the quantities until the player opens it.
        static string SecretHint(Bread id) => id==Bread.Pudding ? "우유 힌트" : "밀가루 힌트";

        void RecipeCard(Recipe r,int index,int count,bool current,UnityEngine.Events.UnityAction tap,
            bool showCost=false)
        {
            bool costing=page==Page.PickBread;
            bool listing=page==Page.Menu;
            int row=index/3;
            int inRow=Mathf.Min(3,count);
            float x=(index%3-(inRow-1)*.5f)*StepX;
            float y=recipeTop-row*(recipeHeight+Theme.cardGap);
            var tile=Key(Leaf,(costing ? "Choose " : "Recipe ")+r.Id,tap,x,y,CardW,recipeHeight,null,PaperRole.Card);
            var face=Face(tile);
            bool hidden=Concealed(r), locked=!Store.Available(r.Id);
            var icon=hidden ? art.Tool("star") : art.RecipePicture(r.Id);
            string name=hidden ? "숨은 레시피" : r.Name;
            string price=page==Page.Supply ? (current ? "목표 1개" : "목표 0개") : listing ? $"목표 {Store.Goal(r.Id)}개" : costing ? QuoteBatch(r) : hidden ? SecretHint(r.Id) : locked ?
                Count(r.UnlockCost)+"골드" : page==Page.Book ? $"목표 {Store.Goal(r.Id)}개" :
                page==Page.Prepare && Store.Customer==BuyerStep.Waiting && r.Id==Store.Wanted &&
                run.Ticket==TicketPrep.Missing ? $"주문 · {Store.Seconds(r)}초" : $"{Store.Seconds(r)}초";
            // Give the art the first column and the loaf name the next.
            // On small phones, use a full-width price row under both.
            float pad=U(BakeryTheme.Related);
            float line=TextRow;
            float symbol=U(Theme.body);
            float left=-CardW*.5f+pad;
            bool narrow=CardW<U(BakeryTheme.PriceMeasure) || recipeHeight<U(BakeryTheme.Navigation) || SmallScreenScale<1 || height/pixelsPerPoint<=Acceptance.CompactHeight;
            float d=narrow ? Mathf.Min(U(BakeryTheme.Loaf),recipeHeight*.5f,CardW*.17f) :
                Mathf.Min(U(BakeryTheme.FeatureArt),recipeHeight-2*pad,CardW*.35f);
            float textX=left+d+U(BakeryTheme.Tight);
            float textW=CardW*.5f-pad-textX;
            float baseY=Mathf.Min(line*.6f,(recipeHeight-line)*.5f-pad*.5f);
            var picture=Draw(face,icon,left+d*.5f,narrow ? baseY : 0,d,d);
            if (locked)
            {
                picture.material=stock.Print(2,Pigment.Cocoa300);
                float lockY=(recipeHeight-symbol)*.5f-pad;
                Symbol(face,Theme.padlock,(CardW-symbol)*.5f-pad,narrow ? -lockY : lockY,
                    symbol,Pigment.Cocoa600);
            }
            // Reserve the actual badge and its gap. On a narrow card
            // the lock moves next to the price, clear of the loaf name.
            float mark=narrow ? (current ? U(Theme.body) : 0) :
                current || locked ? U(BakeryTheme.KeyArt+BakeryTheme.Tight) : 0;
            if (baseY+line*.5f<recipeHeight*.5f-mark) mark=0;
            Label(face,name,Theme.body,textX+(textW-mark)*.5f,baseY,textW-mark,line,TextAnchor.MiddleLeft);
            if (narrow)
            {
                textX=left;
                textW=CardW-2*pad-(locked ? symbol : 0);
            }
            float center=textX+textW*.5f;
            if (showCost && !hidden && !locked)
            {
                int cost=Store.BatchCost(r,1);
                int shortfall=cost-Store.Cash;
                string words=shortfall>0 ? $"{shortfall}골드 부족" : $"재료비 {cost}골드";
                CoinLabel(face,words,center,-baseY,textW,symbol,Theme.caption,line,true);
                if (shortfall>0) Disabled(tile,$"{Name(r.Id)} 재료비는 {cost}골드예요");
            }
            else if (hidden)
                Label(face,price,Theme.caption,center,-baseY,textW,line,TextAnchor.MiddleLeft);
            else
            {
                string words=locked || costing ? price : Count(Store.Price(r.Id))+" · "+price;
                CoinLabel(face,words,center,-baseY,textW,symbol,Theme.caption,line,true);
            }
            Selected(tile,current,smallBadge:narrow);
        }

        string QuoteBatch(Recipe recipe)
        {
            int pieces=requested==Bread.None ? Store.Portions : Store.SuggestedPortions(recipe.Id);
            int cost=Store.Sample && recipe.Id==Bread.Cheese && pieces==1 ? 0 : Store.BatchCost(recipe,pieces);
            return $"{pieces}개 {cost}골드";
        }

        void ChooseBread(Bread request)
        {
            var options=run.Choices(request);
            if (!options.Multiple) { StartRecipe(request,options.First); return; }
            requested=request;
            choiceOrigin=page;
            ShowPage(Page.PickBread);
        }

        void BreadChoices()
        {
            var choices=run.Choices(requested);
            Grid(choices.Count,"어떤 빵을 만들까요?",requested==Bread.None ?
                "남는 재료는 돌려놓고 고른 빵만 반죽해요." : Name(requested)+" 재료가 더 있어요. 남는 건 돌려놓을게요.");
            int index=0;
            foreach (var r in ShopMenu.All)
            {
                if (!choices.Includes(r.Id)) continue;
                bool selected=r.Id==(requested==Bread.None ? Store.Target.Id : requested);
                RecipeCard(r,index++,choices.Count,selected,()=>StartRecipe(requested,r.Id));
            }
        }

        void StartRecipe(Bread request,Bread choice)
        {
            if (!run.Prepare(request,choice))
            {
                var reason=run.Notice;
                ShowPage(Page.Floor);
                Notify(reason ?? "재료를 다시 확인해요");
                return;
            }
            FinishRecipe(request,choice);
        }

        void FinishRecipe(Bread request,Bread choice)
        {
            Post();
            ShowPage(Page.Floor);
            if (request!=Bread.None)
                Notify(Name(choice)+(run.NextRecipe!=Bread.None ? " 다음 판 예약" :
                    run.Pending>0 ? " 재료 담는 중" : " 재료 준비 끝"));
        }
    }
}
