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
            Grid(count,quick ? "미리 만들 빵" : "메뉴와 가격",!quick ? "빵을 눌러 가격과 목표 재고를 정해요." :
                run.CanPrepare && Store.Customer==BuyerStep.Waiting && run.Ticket==TicketPrep.Missing ?
                    "손님 주문 · "+Name(Store.Wanted)+"   만들 빵을 골라요." :
                run.CanReserve ? "지금 하는 일을 마치고 다음 재료를 담아요." :
                run.CanPrepare ? "빵을 고르면 치즈가 재료를 담아요." : "작업 중에는 레시피를 확인할 수 있어요.");
            TopLink("Recipe mode",quick ? "가격과 목표" : "미리 준비",
                ()=>ShowPage(quick ? Page.Book : Page.Prepare));
            for (int i=0;i<count;i++)
            {
                var r=ShopMenu.All[i];
                bool ready=quick && run.CanPrepare && Store.Known(r.Id);
                RecipeCard(r,i,count,r.Id==Store.Target.Id,()=>
                {
                    if (ready) ChooseBread(r.Id);
                    else Select(r.Id);
                });
            }
        }

        float recipeHeight, recipeTop;
        void Grid(int count,string title,string hint)
        {
            int rows=(count+2)/3;
            float gap=Theme.cardGap;
            float available=Safe.sizeDelta.y-2*Theme.padding-Header-TextRow-Theme.gap;
            recipeHeight=UnityEngine.Mathf.Min(U(rows==1 ? 224 : 184),(available-(rows-1)*gap)/rows);
            Panel(GridW,rows*recipeHeight+(rows-1)*gap+TextRow+Theme.gap,false);
            Title(title,page!=Page.PickBread);
            Line(hint,FirstY-TextRow/2,Theme.caption);
            recipeTop=FirstY-TextRow-Theme.gap-recipeHeight/2;
        }

        void RecipeCard(Recipe r,int index,int count,bool current,UnityEngine.Events.UnityAction tap)
        {
            bool costing=page==Page.PickBread;
            bool listing=page==Page.Menu;
            int row=index/3;
            int inRow=System.Math.Min(3,count-row*3);
            float x=(index%3-(inRow-1)*.5f)*StepX;
            float y=recipeTop-row*(recipeHeight+Theme.cardGap);
            var tile=Key(Leaf,(costing ? "Choose " : "Recipe ")+r.Id,tap,x,y,CardW,recipeHeight,null,PaperRole.Card);
            var face=Face(tile);
            bool hidden=Concealed(r), locked=!Store.Available(r.Id);
            var icon=hidden ? art.Tool("star") : art.MenuPicture(r.Id);
            string name=hidden ? "숨은 레시피" : r.Name;
            string price=page==Page.Supply ? (current ? "목표 1개" : "목표 0개") : listing ? $"목표 {Store.Goal(r.Id)}개" : costing ? QuoteBatch(r) : hidden ? "힌트 보기" : locked ?
                Count(r.UnlockCost)+"골드" : page==Page.Book ? $"목표 {Store.Goal(r.Id)}개" :
                page==Page.Prepare && Store.Customer==BuyerStep.Waiting && r.Id==Store.Wanted &&
                run.Ticket==TicketPrep.Missing ? $"주문 · {Store.Seconds(r)}초" : $"{Store.Seconds(r)}초";
            bool landscape=recipeHeight<U(150);
            // Short screens used to drop the entire selling price. Keep the
            // drawing beside the name and reserve a full row for the same
            // coin and figures on either layout. Never reveal a hidden sale.
            float size=landscape ? UnityEngine.Mathf.Min(U(50),recipeHeight*.47f) : U(56);
            var picture=Draw(face,icon,landscape ? -CardW*.317f : 0,
                recipeHeight*(landscape ? .185f : .245f),size,size);
            if (locked)
            {
                picture.material=stock.Print(2,Pigment.Cocoa300);
                Symbol(face,Theme.padlock,CardW*(landscape ? .385f : -.35f),recipeHeight*.28f,U(30),Pigment.Cocoa600);
            }
            if (landscape)
                Caption(face,name,Theme.body,.315f,.48f,current || locked ? .815f : .965f,.895f);
            else Caption(face,name,Theme.body,.04f,.34f,.96f,.56f);

            if (hidden)
                Caption(face,price,Theme.caption,.04f,.06f,.96f,.365f);
            else
            {
                string words=locked || costing ? price : Count(Store.Price(r.Id))+" · "+price;
                float d=U(landscape ? 24 : 28), slot=d+U(7);
                var tag=Label(face,words,Theme.caption,0,0,CardW-slot-U(16),TextRow);
                float width=UnityEngine.Mathf.Min(CardW-slot-U(16),tag.preferredWidth+U(9));
                float yPrice=-recipeHeight*.265f;
                Symbol(face,art.Tool("coin"),-(width+slot-d)*.5f,yPrice,d,Pigment.Cheese400);
                Position(tag.transform,slot*.5f,yPrice,width,TextRow);
            }
            Selected(tile,current);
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
            Post();
            ShowPage(Page.Floor);
            if (request!=Bread.None)
                Notify(Name(choice)+(run.NextRecipe!=Bread.None ? " 다음 판 예약" :
                    run.Pending>0 ? " 재료 담는 중" : " 재료 준비 끝"));
        }
    }
}
