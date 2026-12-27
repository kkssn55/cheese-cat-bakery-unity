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
            Title(quick ? "미리 만들 빵" : "메뉴와 가격");
            var mode=Paper(Leaf,"Recipe mode",quick ? Ivory : Mint,
                ()=>ShowPage(quick ? Page.Book : Page.Prepare),-151,100,122,50);
            Art(mode.transform,art.Tool("book"),-37,2,29,29);
            InkAt(mode.transform,quick ? "가격·목표" : "미리 준비",16,14,2,73,25);
            Line(!quick ? "빵을 눌러 가격이나 목표 재고를 바꿔요." :
                run.CanReserve ? "지금 하는 일을 마치고 다음 재료를 담아요." :
                run.CanPrepare ? "빵을 고르면 치즈가 재료를 담아요." : "작업 중에는 레시피를 확인할 수 있어요.",65,15);
            int count=Store.Known(Bread.Loaf) ? ShopMenu.All.Count : Recipe.All.Count;
            for (int i=0;i<count;i++)
            {
                var r=ShopMenu.All[i];
                bool ready=quick && run.CanPrepare && Store.Known(r.Id);
                var cell=RecipeCard(r,i,count,r.Id==Store.Target.Id,()=>
                {
                    if (ready) ChooseBread(r.Id);
                    else Select(r.Id);
                });
                if (count>8) continue;
                if (!Store.Available(r.Id)) Art(cell.transform,art.Tool("coin"),31,23,19,19);
                if (r.Id==Store.Target.Id) Art(cell.transform,art.Tool("check"),-31,23,20,20);
            }
        }

        Button RecipeCard(Recipe r,int index,int count,bool current,UnityEngine.Events.UnityAction tap)
        {
            bool costing=page==Page.PickBread;
            bool compact=count>8 || costing;
            int columns=compact ? 3 : 4;
            int row=index/columns;
            int inRow=System.Math.Min(columns,count-row*columns);
            float x=(index%columns-(inRow-1)*.5f)*(compact ? 140 : 106);
            float y=compact ? (count>6 ? 25-row*58 : 8-row*69) : 12-row*85;
            var cell=Paper(Leaf,(costing ? "Choose " : "Recipe ")+r.Id,
                current ? Mint : Ivory,tap,x,y,compact ? 134 : 99,compact ? 53 : 79);
            bool hidden=Concealed(r);
            var icon=hidden ? art.Tool("star") : art.MenuPicture(r.Id);
            Art(cell.transform,icon,compact ? -40 : 0,compact ? 2 : 11,compact ? 39 : 54,compact ? 38 : 44);
            InkAt(cell.transform,hidden ? "숨은 레시피" : r.Name,16,
                compact ? 18 : 0,costing ? 11 : compact ? 2 : -18,compact ? 80 : 82,22);
            if (costing) InkAt(cell.transform,QuoteBatch(r),14,18,-7,80,19);
            return cell;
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
            Title("어떤 빵을 만들까요?");
            bool few=choices.Count<=3;
            Line(requested==Bread.None ? "고른 빵으로 반죽을 시작해요." :
                Name(requested)+" 재료에 여분이 있어요.",62,16);
            int index=0;
            foreach (var r in ShopMenu.All)
            {
                if (!choices.Includes(r.Id)) continue;
                bool selected=r.Id==(requested==Bread.None ? Store.Target.Id : requested);
                if (few)
                {
                    float x=(index-(choices.Count-1)*.5f)*137;
                    var hit=Paper(Leaf,"Choose "+r.Id,selected ? Mint : Ivory,
                        ()=>StartRecipe(requested,r.Id),x,-16,127,122);
                    Art(hit.transform,art.MenuPicture(r.Id),0,25,66,53);
                    InkAt(hit.transform,r.Name,18,0,-13,109,25);
                    InkAt(hit.transform,QuoteBatch(r),15,0,-36,111,22);
                }
                else RecipeCard(r,index,choices.Count,selected,()=>StartRecipe(requested,r.Id));
                index++;
            }
            if (few) Line("남는 재료는 돌려놔요. 재료비는 반죽할 때만 내요.",-94,16);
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
