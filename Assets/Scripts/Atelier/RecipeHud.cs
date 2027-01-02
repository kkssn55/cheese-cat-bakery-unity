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
            bool quoting=quick && run.CanPrepare;
            bool full=quoting && Store.Space==0;
            var hint=!quick ? "빵을 눌러 가격과 목표 재고를 정해요." :
                run.Commission!=Bread.None ? Name(run.Commission)+" 한 개 · 진열까지 맡겼어요." :
                !quoting ? "작업 중에는 레시피를 확인할 수 있어요." :
                full ? FullShelfHint() :
                shortWallet ? $"보유 {Store.Cash}골드 · 한 개 재료비를 보고 골라요." :
                Store.Sample ? "치즈빵 한 개는 밀가루 가게에서 지원해요." :
                Store.Customer==BuyerStep.Waiting && run.Ticket==TicketPrep.Missing ?
                    "손님 주문 · "+Name(Store.Wanted)+"   한 판 재료비와 시간을 확인해요." :
                run.CanReserve ? "다음 판 재료비예요. 빵을 누르면 예약해요." :
                "한 판 재료비와 굽는 시간이에요. 빵을 골라요.";
            Grid(count,quick ? "미리 만들 빵" : "메뉴와 가격",hint);
            var selected=quick && run.Commission!=Bread.None ? run.Commission :
                shortWallet ? Bread.None : shown.Id!=Bread.None ? shown.Id : Store.Target.Id;
            if (quick)
            {
                bool assigned=run.Commission!=Bread.None;
                var bowl=shown.Id!=Bread.None ? ShopMenu.Get(shown.Id) : run.Guide;
                SplitLink("Batch",assigned ? "맡긴 빵" : bowl!=null ? BowlName(bowl) : "재료",
                    assigned ? "내역" : "수량",()=>ShowPage(Page.Portions));
            }
            TopLink("Recipe mode",quick ? "가격과 목표" : "미리 준비",
                ()=>ShowPage(quick ? Page.Book : Page.Prepare));
            for (int i=0;i<count;i++)
            {
                var r=ShopMenu.All[i];
                bool ready=quoting && Store.Known(r.Id);
                var offer=r.Id==swap.Id ? swap : r.Id==manual.Id ? manual : shown;
                var tray=ready ? run.PreviewTray(r.Id,r.Id,offer) : default;
                RecipeCard(r,i,count,r.Id==selected && tray.Problem==BakeProblem.None,()=>
                {
                    if (ready && (!run.CanPrepare || !shown.Matches(run.BatchOffer) ||
                        !tray.Matches(run.PreviewTray(r.Id,r.Id,offer))))
                    {
                        ShowPage(Page.Prepare);
                        Notify("재료비와 주문을 다시 확인해요");
                        return;
                    }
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
                },tray,shortWallet);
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
            TrayQuote tray=default,bool showCost=false)
        {
            bool costing=page==Page.PickBread;
            bool listing=page==Page.Menu;
            int row=index/3;
            int inRow=Mathf.Min(3,count);
            float x=page==Page.Supply && count==1 ? -StepX : (index%3-(inRow-1)*.5f)*StepX;
            float y=recipeTop-row*(recipeHeight+Theme.cardGap);
            var tile=Key(Leaf,(costing ? "Choose " : "Recipe ")+r.Id,tap,x,y,CardW,recipeHeight,null,PaperRole.Card);
            var face=Face(tile);
            bool hidden=Concealed(r), locked=!Store.Available(r.Id);
            var icon=hidden ? art.Tool("star") : art.RecipePicture(r.Id);
            string name=hidden ? "숨은 레시피" : r.Name;
            // A locked lesson, a known recipe, and a new tray have different
            // amounts. The page that owns the action also owns the amount.
            // Give the art the first column and the loaf name the next.
            // On small phones, use a full-width price row under both.
            float pad=U(BakeryTheme.Related);
            float line=TextRow;
            float symbol=U(Theme.body);
            float left=-CardW*.5f+pad;
            // Keep the entire second line for the price and stock goal. With
            // fewer rows we can put a larger illustration above the two lines.
            // The badge stays in its corner when a loaf is selected.
            float room=recipeHeight-2*(pad+line)-U(BakeryTheme.Tight);
            bool stacked=room>=U(BakeryTheme.HeadingArt);
            float d=stacked ? Mathf.Min(U(BakeryTheme.StandaloneLabel),room) :
                Mathf.Min(U(BakeryTheme.Loaf),recipeHeight*.5f,CardW*.17f);
            float baseY=stacked ? (d+U(BakeryTheme.Tight)+line)*.5f :
                Mathf.Min(line*.6f,(recipeHeight-line)*.5f-pad*.5f);
            var picture=Draw(face,icon,stacked ? 0 : left+d*.5f,stacked ? line+U(BakeryTheme.Grid) : baseY,d,d);
            if (locked) picture.material=stock.Print(2,Pigment.Cocoa300);
            float textW=CardW-2*pad;
            if (stacked)
                Label(face,name,Theme.body,0,line-baseY,textW,line);
            else
            {
                float start=left+d+U(BakeryTheme.Tight);
                float mark=current && baseY+line*.5f>=recipeHeight*.5f-U(Theme.body) ? U(Theme.body) : 0;
                float width=CardW*.5f-pad-start-mark;
                Label(face,name,Theme.body,start+width*.5f,baseY,width,line,TextAnchor.MiddleLeft);
            }
            const float center=0;
            float textX=left;
            if (page==Page.Prepare && tray.Id!=Bread.None)
            {
                if (tray.Problem==BakeProblem.Full)
                {
                    int onShelf=Store.Stock(r.Id);
                    Label(face,onShelf>0 ? $"진열 중 {onShelf}개" : "진열 없음",
                        Theme.caption,center,-baseY,textW,line,TextAnchor.MiddleLeft);
                    Disabled(tile,FullShelfHint());
                }
                else
                {
                    string words=tray.MissingGold>0 ? $"{tray.MissingGold}골드 부족" :
                        tray.Sample ? $"무료 · 1개 · {tray.Seconds}초" :
                        showCost && tray.Count==1 ? $"재료비 {tray.Cost}골드" :
                        $"{tray.Cost}골드  {tray.Count}개  {tray.Seconds}초";
                    CoinLabel(face,words,center,-baseY,textW,symbol,Theme.caption,line,true);
                    if (tray.MissingGold>0) Disabled(tile,$"{Name(r.Id)} 재료비는 {tray.Cost}골드예요");
                }
            }
            else if (hidden)
                Label(face,SecretHint(r.Id),Theme.caption,center,-baseY,textW,line,TextAnchor.MiddleLeft);
            else if (locked)
            {
                // Keep one icon against its price. A lesson cannot be mistaken
                // for the next tray's ingredients, even on the smallest phone.
                float seal=U(BakeryTheme.KeyArt);
                float slot=seal+U(BakeryTheme.Tight);
                Symbol(face,Theme.padlock,textX+seal*.5f,-baseY,seal,Pigment.Cocoa600);
                Label(face,"수업 "+Count(r.UnlockCost)+"골드",Theme.caption,center+slot*.5f,-baseY,textW-slot,line,TextAnchor.MiddleLeft);
            }
            else
            {
                string detail=page==Page.Supply ? (current ? "목표 1개" : "목표 0개") :
                    listing || page==Page.Book ? $"목표 {Store.Goal(r.Id)}개" : $"{Store.Seconds(r)}초";
                string words=costing ? $"{tray.Count}개 {tray.Cost}골드" : Count(BoardTag(r.Id))+" · "+detail;
                CoinLabel(face,words,center,-baseY,textW,symbol,Theme.caption,line,!stacked);
            }
            Selected(tile,current,smallBadge:!stacked);
        }

        string FullShelfHint() => Store.CanOpen ? "진열대가 꽉 찼어요. 문을 열고 빵을 팔아요." :
            "진열대가 꽉 찼어요. 빵을 먼저 팔아요.";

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
                var order=requested;
                var tray=run.PreviewTray(order,r.Id);
                RecipeCard(r,index++,choices.Count,selected,()=>
                {
                    if (!tray.Matches(run.PreviewTray(order,r.Id)))
                    {
                        // Return to the source if the mix no longer admits two loaves.
                        ShowPage(run.Choices(order).Multiple ? Page.PickBread : choiceOrigin);
                        Notify("수량과 재료비를 다시 확인해요");
                        return;
                    }
                    StartRecipe(order,r.Id);
                },tray);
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
