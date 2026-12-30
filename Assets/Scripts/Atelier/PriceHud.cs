using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        public string EndNote()
        {
            var r=Store.Yesterday;
            string money="이익 "+Signed(Store.YesterdayProfit);
            string difference="빵값 차이 "+Signed(r.premium-r.discounted);
            if (r.tooDear>0) return (r.premium==r.discounted ? money : difference)+" · 예산 초과 "+r.tooDear+"명";
            if (r.empty>0) return money+" · 품절 "+r.empty+"건";
            if (r.StyleTips>0) return money+" · 창가 팁 +"+r.StyleTips;
            if (r.neighbour>0) return money+" · 단골 팁 +"+r.neighbour;
            if (r.cups>0) return money+" · 우유 세트 "+r.cups+"개";
            if (r.tips>0) return money+" · 추천 팁 +"+r.tips;
            if (r.premium!=r.discounted) return money+" · "+difference;
            return $"매출 {Count(Store.YesterdaySales)} · "+money;
        }

        void LastShift(float height)
        {
            var row=Key(Leaf,"Last shift",()=>ShowPage(Page.Review),0,FirstY-height*.5f,
                Inner,height,null,PaperRole.Card);
            var r=Store.Yesterday;
            var face=LeadPicture(Face(row),art.Tool(r.empty+r.tooDear>0 ? "pose_surprise" : "pose_wave"),height);
            string tip=r.tooDear+r.empty>0 ? $"예산 초과 {r.tooDear}명 · 품절 {r.empty}명" :
                $"직접 서빙 {r.assists}명 · 팁 {r.AllTips}골드";
            Label(face,"어제 장부 보기   ·   "+tip,Theme.smallButton,0,.5f*TextRow,face.rect.width,TextRow,
                TextAnchor.MiddleLeft);
            Label(face,$"매출 {Count(Store.YesterdaySales)}   ·   이익 {Signed(Store.YesterdayProfit)}   ·   투자 {Count(Store.YesterdayPurchases)}",
                Theme.caption,0,-.5f*TextRow,face.rect.width,TextRow,TextAnchor.MiddleLeft);
        }

        void ReviewPage()
        {
            var r=Store.Yesterday;
            bool price=r.priceMiss!=Bread.None, stock=r.stockMiss!=Bread.None;
            Panel(MenuW,U(296));
            Title(r.tooDear+r.empty>0 ? "어제 놓친 주문" : "어제의 빵 판매");
            int paid=r.premium-r.discounted;
            Line($"팔린 빵은 정가 대비 {Signed(paid)}골드   ·   팁 {r.AllTips}골드   ·   우유 {r.drinks}골드",
                FirstY-U(20),Theme.caption);
            float w=(Inner-Theme.cardGap)*.5f,h=Mathf.Min(U(188),AlbumSpace-U(100));
            float y=FirstY-U(48)-h*.5f;
            void Cause(int side,Bread id,int count,string title,string amount)
            {
                var card=Note(title,side*(w+Theme.cardGap)*.5f,y,w,h).transform;
                Label(card,title+"   "+count+"명",Theme.body,0,h/2-U(28),w-U(12),U(36),TextAnchor.MiddleCenter,true);
                if (id!=Bread.None)
                {
                    float size=Mathf.Min(U(64),h-U(100));
                    Draw(card,art.RecipePicture(id),-w*.30f,0,size,size);
                    Label(card,Name(id),Theme.body,w*.10f,0,w*.72f,TextRow);
                }
                else Label(card,count==0 ? "한 명도 놓치지 않았어요" : "이전 장부에는 빵 이름이 없어요",
                    Theme.caption,0,-U(8),w-U(12),TextRow);
                Label(card,amount,Theme.caption,0,-h/2+U(28),w-U(16),TextRow);
            }
            Cause(-1,r.priceMiss,r.tooDear,"예산 초과",price ?
                $"빵값 {BakeryBusiness.TagPrice(r.priceMiss,r.refusedTag)}골드 · 예산 {r.refusedLimit}골드" : "");
            Cause(1,r.stockMiss,r.empty,"품절",stock ?
                $"지금 {Store.Stock(r.stockMiss)}개 · 보충 목표 {Store.Goal(r.stockMiss)}개" : "");
            Line(!price && !stock ? $"어제 이익 {Signed(Store.YesterdayProfit)}골드" :
                "이유별로 마지막 주문을 적었어요.",y-h*.5f-U(28),Theme.body);
            if (price) Footer("Review price","가격 비교",()=>
            {
                prior=Page.Review;
                chosenBread=r.priceMiss;
                ShowPage(Page.Tags);
            },stock ? -1 : 0);
            if (stock) Footer("Review stock","보충 목표 보기",()=>Select(r.stockMiss),price ? 1 : 0,!price);
            if (!price && !stock) Footer("Back to policy","돌아가기",BackPage);
        }

        // Every price control compares the same visitors and supply. In
        // manual play the player can still bake the missing pieces. In auto
        // mode a zero target limits the forecast to the paid batch on hand.
        int ProjectedSales(MenuEstimate plan) => Store.Automatic ? plan.Covered : plan.Buyers;
        int ProjectedProfit(MenuEstimate plan) => Store.Automatic ? plan.CoveredMargin : plan.Margin;

        string YesterdayComparison(Bread id,BudgetChoice offer)
        {
            int people=ProjectedSales(offer.Change)-ProjectedSales(offer.Keep);
            int profit=ProjectedProfit(offer.Change)-ProjectedProfit(offer.Keep);
            string price=$"어제 예산 {offer.Gold}골드";
            if (offer.Change.Buyers==0 && offer.Keep.Buyers==0 &&
                Store.FirstBuyerBelow(id,offer.Match,out var lower,out var more))
            {
                string shortage=more.Uncovered>0 ? $" · {more.Uncovered}개 더 구워요" : "";
                return $"{price}도 0명 · {lower}골드면 {more.Buyers}명"+shortage;
            }
            if (Store.Automatic && (offer.Keep.Uncovered>0 || offer.Change.Uncovered>0))
            {
                if (people==0 && profit==0)
                    return $"{price} · 재고로는 {offer.Change.Covered}명까지 팔아요";
                return $"{price} · 판매 {Signed(people)}명 · 이익 {Signed(profit)}골드";
            }
            string stock=offer.Change.Uncovered>0 ? $" · 빵 {offer.Change.Uncovered}개 부족" : "";
            if (people==0 && profit==0) return price+"로 바꿔도 수요와 이익은 같아요"+stock;
            return $"{price}로 바꾸면 수요 {Signed(people)}명 · 이익 {Signed(profit)}골드"+stock;
        }

        void TagsPage()
        {
            var id=chosenBread;
            var recipe=ShopMenu.Get(id);
            Panel(MenuW,2*Row+4*TextRow);
            bool compare=Store.CompareLostOrder(id,out var yesterday);
            Title((Store.PreviewTomorrow ? "내일 " : "")+recipe.Name+" 가격 비교");
            int current=Store.PricePercent(id);
            var old=compare ? yesterday.Keep : Store.Estimate(id,current);
            float w=Inner;
            var line=BreadRow(id);
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            float edge=w/2-Touch/2;
            var minus=Key(Leaf,"Cheaper",()=>{},-edge,y,Touch,ActionHeight,"-");
            var plus=Key(Leaf,"Dearer",()=>{},edge,y,Touch,ActionHeight,"+");
            var bar=PaperSlider("Selling price",-edge+Touch/2+Gap,edge-Touch/2-Gap,y,ActionHeight,9);
            bar.SetValueWithoutNotify((current-70)/10);
            minus.RepeatPreview=plus.RepeatPreview=true;
            minus.onClick.AddListener(()=>bar.value--);
            plus.onClick.AddListener(()=>bar.value++);
            float middle=y-ActionHeight/2-Gap;
            float space=Inner*.39f;
            var quantities=new Text[2];
            var levels=new Image[2];
            string sales=Store.Automatic && Store.Goal(id)==0 ? "판매 최대" : "구매 예상";
            for (int i=0;i<2;i++)
            {
                float row=middle-(i+.5f)*TextRow;
                Label(Leaf,i==0 ? sales : "원가 뺀 이익",Theme.caption,-w*.388f,row,w*.222f,TextRow);
                var rail=Gauge(Leaf,i==0 ? "Buyers" : "Yield",-w*.065f,row,space,Theme.gaugeHeight,Pigment.Cream200);
                levels[i]=Gauge(rail.transform,"Estimate",0,0,space,Theme.gaugeHeight,i==0 ? Pigment.Mint500 : Pigment.Cheese400);
                quantities[i]=Label(Leaf,"",Theme.caption,w*.32f,row,.355f*w,TextRow,TextAnchor.MiddleRight);
            }
            var hint=Line("",middle-2.68f*TextRow,Theme.body);
            string comparison=compare ? YesterdayComparison(id,yesterday) : null;
            int percent=current;
            Text jump=null;
            PaperSurface budgetKey=null;
            if (compare)
            {
                var button=HeaderKey("Try budget","어제 예산",()=>
                {
                    int next=percent==yesterday.Match ? current : yesterday.Match;
                    bar.value=(next-BakeryBusiness.MinPercent)/10;
                },LinkWidth+U(BakeryTheme.ReadingInset),PaperRole.Tab);
                jump=Face(button).GetComponentInChildren<Text>();
                budgetKey=Surface(button);
            }
            Footer("Undo price","유지하기",BackPage,-1,false);
            var change=Footer("Apply price","가격 바꾸기",()=>
            {
                ChangeTag(id,percent);
            },1);
            void Refresh(float step)
            {
                percent=70+10*Mathf.RoundToInt(step);
                int price=BakeryBusiness.TagPrice(id,percent);
                line($"적정가 {recipe.Price}골드   ·   {percent}%   ·   판매가 {price}골드");
                var plan=percent==current ? old :
                    compare && percent==yesterday.Match ? yesterday.Change : Store.Estimate(id,percent);
                int buyers=ProjectedSales(plan), margin=ProjectedProfit(plan);
                int delta=buyers-ProjectedSales(old), gain=margin-ProjectedProfit(old);
                quantities[0].text=$"{buyers}/{plan.Requests}명"+(delta==0 ? "" : $"  ({Signed(delta)})");
                quantities[1].text=Signed(margin)+(gain==0 ? "" : $"  ({Signed(gain)})");
                Level(levels[0],(float)buyers/Mathf.Max(1,plan.Requests),space,Theme.gaugeHeight);
                // Keep the scale fixed across tags. A drink and the chosen
                // room can increase the per-ticket ceiling used for the graph.
                int drink=Store.OfferMilk ? BakeryBusiness.MilkPrice(id)-Store.ForecastMilkCost : 0;
                int tip=Store.Decor==WindowStyle.FlowerShop ? 2 :
                    Store.Decor==WindowStyle.TeaRoom && drink>0 ? 3 : 0;
                int peak=Mathf.Max(1,(BakeryBusiness.TagPrice(id,160)+1+drink+tip-Store.ForecastCost(recipe))*plan.Requests);
                Level(levels[1],(float)margin/peak,space,Theme.gaugeHeight);
                minus.interactable=step>0;
                plus.interactable=step<9;
                Surface(minus).Hint="적정가의 70%가 가장 낮아요";
                Surface(plus).Hint="적정가의 160%가 가장 높아요";
                change.interactable=current!=percent;
                Surface(change).Hint=change.interactable ? null : "지금 가격이에요";
                if (compare)
                {
                    bool matched=percent==yesterday.Match;
                    jump.text=matched ? $"현재 {Store.Price(id)}골드" : $"예산 {yesterday.Gold}골드";
                    budgetKey.Hint=matched ? "현재 가격으로 돌아가요" : "어제 놓친 주문의 예산으로 비교해요";
                    if (percent==current || percent==yesterday.Match)
                    {
                        hint.text=comparison;
                        return;
                    }
                }
                if (plan.Requests>0 && plan.Buyers==0 &&
                    Store.FirstBuyerBelow(id,percent,out var nextPrice,out var lower))
                {
                    string more=lower.Uncovered>0 ? $" · 빵 {lower.Uncovered}개 부족" : "";
                    hint.text=$"{plan.Requests}명 모두 예산 초과 · {nextPrice}골드면 {lower.Buyers}명"+more;
                    return;
                }
                int lost=plan.Requests-plan.Buyers;
                string over=lost>0 ? $" · 예산 초과 {lost}명" : "";
                hint.text=plan.Requests==0 ? (Store.PreviewTomorrow ? "내일은 이 빵을 찾는 손님이 없어요." : "오늘 이 빵을 찾는 손님이 더 없어요.") :
                    plan.Uncovered>0 && Store.Automatic ? $"수요 {plan.Buyers}명 · 목표 0개 · {plan.Uncovered}개 부족" :
                    plan.Uncovered>0 ? $"전부 팔려면 {plan.Uncovered}개 더 구워요"+over :
                    Store.Cashier>=0 && percent>=130 ? "예산 120% 이상만 흥정"+over :
                    Store.Cashier>=0 ? "계산 담당이 손님 예산에 맞춰 팔아요." :
                    $"예상 매출 {Count(plan.Receipts)}골드"+over;
            }
            bar.onValueChanged.AddListener(Refresh);
            Refresh(bar.value);
        }
    }
}
