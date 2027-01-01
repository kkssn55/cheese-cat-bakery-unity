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
            // Keep the decision and its outcome here. Investments belong
            // to the separate cash entry on the statement below.
            Label(face,$"매출 {Count(Store.YesterdaySales)}골드   ·   이익 {Signed(Store.YesterdayProfit)}골드",
                Theme.caption,0,-.5f*TextRow,face.rect.width,TextRow,TextAnchor.MiddleLeft);
        }

        void ReviewPage()
        {
            var r=Store.Yesterday;
            bool price=r.priceMiss!=Bread.None, stock=r.stockMiss!=Bread.None;
            bool both=price && stock;
            int missed=r.tooDear+r.empty;
            Panel(MenuW,(both || lookingAtProfit ? 8 : 7)*TextRow+U(BakeryTheme.Tight));
            if (lookingAtProfit)
            {
                DayStatement(r);
                return;
            }
            TopLink("Review money","손익 내역",()=>
            {
                lookingAtProfit=true;
                ShowPage(Page.Review);
            });
            Title(missed>0 ? $"어제 놓친 주문 {missed}건" : "어제의 빵 판매");
            if (!price && !stock)
            {
                ReviewSummary(r,missed>0);
                Footer("Back to policy","돌아가기",BackPage);
                return;
            }

            // A cause counts all misses. Name only its last ticket. A missing
            // recipe in an older book must never link to an invented example.
            var pricing=Store.ReviewOrders(r.priceMiss);
            var supply=Store.ReviewOrders(r.stockMiss);
            string when=pricing.Tomorrow || supply.Tomorrow ? "내일" : "오늘";
            string buying=pricing.Requests==0 ? (pricing.Listed ? "주문 없음" : "메뉴에 없음") :
                $"구매 의향 {pricing.Buyers}/{pricing.Requests}명";
            string demand=supply.Requests==0 ? (supply.Listed ? "남은 주문 없음" : "메뉴에 없음") :
                supply.Buyers==0 ? "모두 예산 초과" :
                supply.Short==0 ? "준비한 빵으로 충분" :
                $"수요 {supply.Buyers}명 · {supply.Short}개 부족";
            float pad=U(BakeryTheme.ReadingInset);
            float gap=U(BakeryTheme.Tight);
            float w=both ? (Inner-Gap)*.5f : Inner;
            float h=AlbumSpace-TextRow-gap;
            float y=FirstY-TextRow-gap-h*.5f;
            string mode=Store.Automatic ? "자동 운영" : "직접 운영";
            string caption=both ? $"원인별 마지막 주문   ·   {mode}" :
                !price && r.tooDear>0 ? $"예산 초과 {r.tooDear}명은 빵 이름이 남아 있지 않아요." :
                !stock && r.empty>0 ? $"품절 {r.empty}명은 빵 이름이 남아 있지 않아요." :
                stock && !Store.Automatic ? "직접 운영 중이에요. 목표는 자동을 켜면 적용돼요." :
                $"마지막으로 놓친 주문   ·   {mode}";
            ReadingLine(caption,FirstY-.5f*TextRow,Theme.caption);
            void Cause(int side,Bread id,int count,string title,string detail,string forecast)
            {
                var card=Note(title,both ? side*(w+Gap)*.5f : 0,y,w,h).transform;
                string reason=$"{title} {count}명";
                if (!both)
                {
                    ReviewPicture(card,art.RecipePicture(id),h,Name(id)+"   ·   "+title,detail,forecast);
                    return;
                }
                float inside=w-2*pad;
                float step=(h-TextRow-2*gap)/3;
                Label(card,reason,Theme.body,0,1.5f*step,inside,TextRow);
                ComparisonLabel(card,art.RecipePicture(id),Name(id),w,height:BakeryTheme.KeyArt);
                Label(card,detail,Theme.caption,0,-.5f*step,inside,TextRow);
                Label(card,forecast,Theme.caption,0,-1.5f*step,inside,TextRow);
            }
            if (price) Cause(-1,r.priceMiss,r.tooDear,"예산 초과",
                $"빵값 {BakeryBusiness.TagPrice(r.priceMiss,r.refusedTag)}골드 · 예산 {r.refusedLimit}골드",
                $"{when} {Store.Price(r.priceMiss)}골드 · {buying}");
            if (stock) Cause(1,r.stockMiss,r.empty,"품절",
                $"준비 {supply.Ready}개 · 보충 목표 {supply.Target}개",
                $"{when} {demand}");

            void OpenReview(Bread bread,Page editor)
            {
                prior=Page.Review;
                chosenBread=bread;
                ShowPage(editor);
            }
            // Never promote an automatic refill while baking manually or
            // when another batch can't start. A trial is always available.
            bool budget=pricing.OverBudget>0;
            bool needs=supply.CanRestart;
            if (price) Footer("Review price","가격 비교",()=>OpenReview(r.priceMiss,Page.Tags),
                stock ? -1 : 0,budget && !needs);
            if (stock) Footer("Review stock","보충 목표 보기",()=>OpenReview(r.stockMiss,Page.Target),
                price ? 1 : 0,needs && !budget);
        }

        // Centre the picture plus the widest line, rather than centring
        // each line independently or leaving a wide empty right column.
        void ReviewPicture(Transform card,Sprite artWork,float height,string title,string detail,string outcome,
            bool compare=false)
        {
            float inset=U(BakeryTheme.ReadingInset),gap=U(BakeryTheme.Tight);
            float size=Mathf.Min(U(BakeryTheme.FeatureArt),height-2*gap);
            float max=((RectTransform)card).rect.width-3*inset-size;
            float step=TextRow+gap;
            // Either side of a side-by-side choice may become read-only.
            // Use one type measure so the picture and text hold their positions.
            Text RowLabel(string text,int type,float y) =>
                Label(card,text,type,0,y,max,TextRow,TextAnchor.MiddleLeft,matchButton:compare);
            var heading=RowLabel(title,Theme.body,step);
            var history=RowLabel(detail,compare ? Theme.body : Theme.caption,0);
            if (compare) history.color=Theme[Pigment.Cocoa600];
            var next=RowLabel(outcome,Theme.body,-step);
            float w=Mathf.Min(max,Mathf.Max(heading.preferredWidth,
                Mathf.Max(history.preferredWidth,next.preferredWidth))+gap);
            float x=(size+inset)*.5f;
            Draw(card,artWork,-(w+inset)*.5f,0,size,size,"Review picture");
            Position(heading.transform,x,step,w,TextRow);
            Position(history.transform,x,0,w,TextRow);
            Position(next.transform,x,-step,w,TextRow);
        }

        void ReviewSummary(CounterReport r,bool old)
        {
            float gap=U(BakeryTheme.Tight);
            float height=AlbumSpace-TextRow-gap;
            var card=Note("Yesterday",0,FirstY-height*.5f,Inner,height).transform;
            string sales=$"매출 {Count(Store.YesterdaySales)}골드";
            string profit=$"이익 {Signed(Store.YesterdayProfit)}골드";
            if (old)
                ReviewPicture(card,art.Tool("pose_surprise"),height,
                    $"예산 초과 {r.tooDear}명   ·   품절 {r.empty}명",
                    sales,profit);
            else ReviewPicture(card,art.Tool("pose_wave"),height,sales,
                $"직접 서빙 {r.assists}명   ·   정가와 차이 {Signed(r.premium-r.discounted)}골드",profit);
            Line(old ? "이전 장부에는 빵 이름이 없어요" :
                $"팁 {r.AllTips}골드   ·   우유 {r.cups}잔   ·   우유 매출 {r.drinks}골드",
                FirstY-height-gap-TextRow*.5f,Theme.caption);
        }

        // The counter, tips and milk are already included in sales. A shop
        // expansion spends cash but leaves the operating result unchanged.
        void DayStatement(CounterReport r)
        {
            Title("어제 이익  "+Signed(Store.YesterdayProfit)+"골드");
            float gap=U(BakeryTheme.Tight);
            float w=(Inner-Gap)*.5f;
            float h=AlbumSpace-2*TextRow-gap;
            float y=FirstY-h*.5f;
            var muted=Theme[Pigment.Cocoa600];
            void Column(int side,string id,Sprite icon,string heading,long total,string detail,string other)
            {
                var card=Note(id,side*(w+Gap)*.5f,y,w,h).transform;
                float inside=w-2*U(BakeryTheme.ReadingInset);
                float step=(h-TextRow-2*gap)/3;
                float top=1.5f*step;
                float size=U(BakeryTheme.KeyArt);
                var title=Label(card,heading,Theme.caption,0,top,inside-size-gap,TextRow);
                float span=title.preferredWidth+gap;
                Position(title.transform,(size+gap)*.5f,top,span,TextRow);
                Draw(card,icon,-(span+gap)*.5f,top,size,size,"Statement heading");
                Label(card,Count(total)+"골드",Theme.body,0,.5f*step,inside,TextRow);
                Label(card,detail,Theme.caption,0,other==null ? -step : -.5f*step,inside,TextRow).color=muted;
                if (other!=null) Label(card,other,Theme.caption,0,-1.5f*step,inside,TextRow).color=muted;
            }
            string milk=r.cups>0 ? $"우유 {r.cups}잔 · {r.drinks}골드 포함" : null;
            string tips=r.AllTips>0 ? $"팁 {r.AllTips}골드 포함" : null;
            string materials=Store.YesterdayMaterials>0 ? $"재료비 {Count(Store.YesterdayMaterials)}골드" : null;
            string wages=Store.YesterdayWages>0 ? $"급여 {Count(Store.YesterdayWages)}골드" : null;
            Column(-1,"Day income",art.Tool("coin"),"매출",Store.YesterdaySales,
                tips ?? milk ?? (Store.YesterdaySales>0 ? "팁과 우유 내역 없음" : "판매 없음"),tips==null ? null : milk);
            Column(1,"Day expense",art.IngredientPicture(Ingredient.Flour),"영업 비용",Store.YesterdayExpenses,
                materials ?? wages ?? "재료비와 급여 없음",materials==null ? null : wages);
            float lower=FirstY-h-gap;
            Line(DayContext(r),lower-.5f*TextRow,Theme.caption).color=muted;
            int carried=Store.OpeningLoaves;
            string handoff=carried==0 ? "오늘로 넘긴 빵 없음" : $"오늘로 넘긴 빵 {carried}개";
            string note=Store.YesterdayPurchases>0 ? $"투자 {Count(Store.YesterdayPurchases)}골드는 별도예요." :
                carried>0 ? "작업 중인 빵 포함" : null;
            StockHandoff(handoff,note,lower-1.5f*TextRow);
            Footer("Back to orders",r.tooDear+r.empty>0 ? "놓친 주문 보기" : "판매 내역 보기",BackPage);
        }

        string DayContext(CounterReport r)
        {
            string detail=Store.YesterdayAdjustment!=0 ? "이관 조정 "+Signed(Store.YesterdayAdjustment)+"골드" :
                r.assists>0 ? $"직접 서빙 {r.assists}명" : null;
            if (r.premium+r.discounted>0)
                return $"정가와 차이 {Signed(r.premium-r.discounted)}골드"+(detail==null ? "" : "   ·   "+detail);
            if (detail!=null) return detail;
            if (Store.YesterdayMaterials>0) return "빵 재료비는 반죽을 시작한 날에 내요.";
            if (Store.YesterdayWages>0) return "급여는 영업일이 바뀔 때 정산해요.";
            return Store.YesterdaySales>0 ? "어제 매출이 모두 이익으로 남았어요." : "어제는 매출과 영업 비용이 없었어요.";
        }

        // Align the basket, quantity and optional note as one line. A long
        // investment figure can use the remaining width after the count.
        void StockHandoff(string handoff,string note,float y)
        {
            float side=U(BakeryTheme.KeyArt);
            float gap=U(BakeryTheme.Tight);
            float inset=side+gap;
            float space=note==null ? 0 : U(BakeryTheme.ReadingInset);
            var count=Label(Leaf,handoff,Theme.body,0,y,Inner-inset,TextRow);
            float width=count.preferredWidth+gap;
            Text remark=null;
            float tail=0;
            if (note!=null)
            {
                float room=Inner-inset-width-space;
                remark=Label(Leaf,note,Theme.caption,0,y,room,TextRow);
                remark.color=Theme[Pigment.Cocoa600];
                tail=Mathf.Min(room,remark.preferredWidth+gap);
            }
            float left=-(inset+width+space+tail)*.5f;
            Draw(Leaf,art.Tool("basket"),left+side*.5f,y,side,side,"Opening basket");
            Position(count.transform,left+inset+width*.5f,y,width,TextRow);
            if (remark) Position(remark.transform,-left-tail*.5f,y,tail,TextRow);
        }

        // Every price control compares the same visitors and supply. In
        // manual play the player can still bake the missing pieces. In auto
        // mode a zero target limits the forecast to the paid batch on hand.
        int ProjectedSales(MenuEstimate plan) => Store.Automatic ? plan.Covered : plan.Buyers;
        int ProjectedProfit(MenuEstimate plan) => Store.Automatic ? plan.CoveredMargin : plan.Margin;

        // A larger order count can cost more to fill than the extra cash
        // coming in. Explain the two totals behind the bars, in gold.
        static string PriceBreakdown(SalesComparison difference)
        {
            string revenue=difference.Receipts==0 ? "매출 유지" : $"매출 {Signed(difference.Receipts)}";
            return $"{revenue} · 재료비 {Signed(difference.Materials)} · 이익 {Signed(difference.Margin)}골드";
        }

        static string SupplyNote(PriceSupply supply,int buyers,string over)
        {
            int missing=supply.Short(buyers);
            string count=$"{missing}개 더 필요 · ";
            if (supply.FreeSpace==0) return count+"진열 자리 없음"+over;
            if (supply.MissingGold>0) return count+$"재료비 {supply.MissingGold}골드 부족"+over;
            if (supply.FreeSample) return count+"무료 반죽 1개 직접 요청"+over;
            if (supply.Automatic && supply.ToTarget==0)
                return count+$"목표 {supply.Target}개 · 판매 후 보충"+over;
            int first=supply.FirstTray(buyers);
            if (first<missing)
            {
                if (supply.Automatic && first==supply.ToTarget) return count+$"목표까지 {first}개"+over;
                if (first==supply.TrayLimit) return count+$"한 판 최대 {first}개"+over;
                if (first==supply.FreeSpace) return count+$"빈자리 {first}개"+over;
                return count+$"잔액으로 {first}개 가능"+over;
            }
            return $"준비 {supply.Ready}개 · {missing}개 더 필요"+over;
        }

        string YesterdayComparison(Bread id,BudgetChoice offer)
        {
            var difference=new SalesComparison(offer.Keep,offer.Change,Store.Automatic);
            int people=difference.Buyers, profit=difference.Margin;
            string price=$"어제 예산 {offer.Gold}골드";
            if (offer.Change.Buyers==0 && offer.Keep.Buyers==0 &&
                Store.FirstBuyerBelow(id,offer.Match,out var lower,out var more))
            {
                string shortage=more.Uncovered>0 ? $" · {more.Uncovered}개 부족" : "";
                return $"{price}도 0명 · {lower}골드면 {more.Buyers}명"+shortage;
            }
            if (difference.Limited)
            {
                if (people==0 && profit==0)
                    return $"{price} · 재고로는 {offer.Change.Covered}명까지 팔아요";
                return $"{price} · 판매 {Signed(people)}명 · 이익 {Signed(profit)}골드";
            }
            if (offer.Change.Uncovered>0)
            {
                string missing=$" · {offer.Change.Uncovered}개 부족";
                if (people==0 && profit==0) return price+" · 수요와 이익 유지"+missing;
                return $"{offer.Gold}골드면 수요 {Signed(people)}명 · 이익 {Signed(profit)}"+missing;
            }
            if (difference.MoreSalesForLessProfit)
                return $"{price}면 {people}개 더 팔아도 이익은 {Count(-profit)}골드 줄어요";
            if (people==0 && profit==0) return price+" · 수요와 이익이 같아요";
            return $"{price} · 수요 {Signed(people)}명 · 이익 {Signed(profit)}골드";
        }

        // One pair of labels and one check position for price and bread
        // comparisons. Only the primary key commits the owner's choice.
        System.Action<bool> TrialKey(string name,string context,string label,string checkedTitle,
            string why,string undo,UnityEngine.Events.UnityAction tap)
        {
            var button=HeaderKey(name,null,tap,LinkWidth+U(2*BakeryTheme.ReadingInset),PaperRole.Secondary);
            var face=Face(button);
            var source=Caption(face,context,Theme.caption,.06f,.5f,.94f,.84f);
            source.color=Theme[Pigment.Cocoa600];
            var caption=Caption(face,label,Theme.smallButton,.06f,.16f,.94f,.5f);
            var paper=Surface(button);
            return on=>
            {
                Selected(button,on,true);
                source.rectTransform.offsetMax=on ? Vector2.left*U(BakeryTheme.SmallCheck) : Vector2.zero;
                source.text=on ? checkedTitle : context;
                caption.text=on ? "되돌리기" : label;
                paper.Hint=on ? undo : why;
            };
        }

        System.Action<int> PriceTrial(string name,int tick,int gold,int posted,string context,
            string why,UnityEngine.Events.UnityAction tap)
        {
            var paint=TrialKey(name,context,$"{gold}골드 보기",$"{gold}골드",why,
                $"판매가 {posted}골드로 돌아가요",tap);
            return value=>paint(value==tick);
        }

        void TagsPage()
        {
            var id=chosenBread;
            var recipe=ShopMenu.Get(id);
            PreviewPanel();
            bool live=editFrom==Page.Floor || editFrom==Page.Customer;
            if (live && (batchQuote.Match==0 || batchQuote.Id!=id || !batchQuote.Matches(run.BatchOffer)))
            {
                ShowPage(Page.Floor);
                Notify("손님 주문을 다시 확인해요");
                return;
            }
            BudgetChoice yesterday=default;
            bool compare=!live && Store.CompareLostOrder(id,out yesterday);
            int current=Store.PricePercent(id);
            int reachable=0;
            MenuEstimate example=default;
            bool canTry=!live && Store.FirstBuyerStep(id,current,out reachable,out example) &&
                (!compare || reachable!=yesterday.Match);
            int posted=Store.Price(id);
            // Two comparison keys fit beside the title. Keep order recovery
            // first, then offer the last price only if it is a distinct choice.
            int priorTick=0;
            bool tryPrior=!live && !(canTry && compare) && Store.TryPreviousPrice(id,out priorTick);
            int priorGold=tryPrior ? BakeryBusiness.TagPrice(id,priorTick) : 0;
            if (compare && priorGold==yesterday.Gold ||
                canTry && priorGold==BakeryBusiness.TagPrice(id,reachable)) tryPrior=false;
            bool paired=canTry && compare || tryPrior && (compare || canTry);
            string sub=paired ? " 가격" : " 가격 비교";
            Title((Store.PreviewTomorrow ? "내일 " : "")+recipe.Name+sub);
            var old=compare ? yesterday.Keep : Store.Estimate(id,current);
            float w=Inner;
            var line=BreadRow(id);
            var bar=PreviewTrack("Selling price",0,(BakeryBusiness.MaxPercent-BakeryBusiness.MinPercent)/10,
                (current-BakeryBusiness.MinPercent)/10,"Cheaper","Dearer",out var minus,out var plus);
            // Read each measure as a pair. The two amounts start on one
            // grid line. Leave space to the right for the longest gain.
            float pad=U(BakeryTheme.ReadingInset);
            float edgeLeft=-w*.5f+pad;
            float heading=U(BakeryTheme.Navigation);
            float gap=U(BakeryTheme.Related);
            float column=edgeLeft+heading+gap;
            float numbers=(w-2*pad-2*gap-heading)*.5f;
            float space=numbers;
            var quantities=new Text[2];
            var levels=new Image[2];
            var supply=Store.SupplyAtCounter(id);
            string sales=live ? "남은 수요" : Store.Automatic ? "판매 최대" : "구매 의향";
            Text earnings=null;
            for (int i=0;i<2;i++)
            {
                float row=PreviewRow(i);
                var caption=Label(Leaf,i==0 ? sales : "",Theme.caption,edgeLeft+heading*.5f,row,heading,TextRow,
                    TextAnchor.MiddleRight);
                if (i==1) earnings=caption;
                quantities[i]=Label(Leaf,"",Theme.body,column+numbers*.5f,row,numbers,TextRow,TextAnchor.MiddleLeft);
                var rail=Gauge(Leaf,i==0 ? "Buyers" : "Yield",w*.5f-pad-space*.5f,row,space,
                    Theme.gaugeHeight,Pigment.Cream200);
                levels[i]=Gauge(rail.transform,"Estimate",0,0,space,Theme.gaugeHeight,
                    i==0 ? Pigment.Mint500 : Pigment.Cheese400);
            }
            var hint=Line("",PreviewNoteY,Theme.body);
            string comparison=compare ? YesterdayComparison(id,yesterday) : null;
            int percent=current;
            System.Action<int> Trial(string name,int tick,int gold,string context,string why) =>
                PriceTrial(name,tick,gold,posted,context,why,()=>
                {
                    int next=percent==tick ? current : tick;
                    bar.value=(next-BakeryBusiness.MinPercent)/10;
                });
            var budget=live ? Trial("Try order",batchQuote.Match,batchQuote.Limit,"손님 예산",
                "이 손님의 예산에 맞춘 가격을 미리 봐요") :
                compare ? Trial("Try budget",yesterday.Match,yesterday.Gold,"어제 예산",
                "어제 놓친 주문의 예산으로 비교해요") : null;
            var demand=canTry ? Trial("Try demand",reachable,BakeryBusiness.TagPrice(id,reachable),
                $"수요 {example.Buyers}명","손님이 살 수 있는 가격으로 비교해요") : null;
            var previous=tryPrior ? Trial("Try prior",priorTick,priorGold,"직전 가격",
                "바꾸기 전 가격을 남은 주문과 재고로 다시 비교해요") : null;
            var confirm=PreviewActions("Undo price","Apply price",()=>
            {
                if (live && !batchQuote.Matches(run.BatchOffer))
                {
                    ShowPage(Page.Floor);
                    Notify("손님 주문을 다시 확인해요");
                    return;
                }
                ChangeTag(id,percent);
            },"지금 가격이에요");
            void Refresh(float value)
            {
                percent=BakeryBusiness.MinPercent+10*Mathf.RoundToInt(value);
                int price=BakeryBusiness.TagPrice(id,percent);
                string quote=percent==current ? $"판매가 {posted}골드" : $"{posted} → {price}골드";
                line($"적정가 {recipe.Price}골드   ·   {percent}%   ·   {quote}");
                var plan=percent==current ? old :
                    canTry && percent==reachable ? example :
                    compare && percent==yesterday.Match ? yesterday.Change : Store.Estimate(id,percent);
                int buyers=ProjectedSales(plan), margin=ProjectedProfit(plan);
                var difference=new SalesComparison(old,plan,Store.Automatic);
                int delta=difference.Buyers, gain=difference.Margin;
                earnings.text=supply.Short(buyers)>0 ? "보충 시 이익" : "원가 뺀 이익";
                quantities[0].text=$"{buyers}/{plan.Requests}명"+(delta==0 || buyers==delta ? "" : $"  ({Signed(delta)})");
                quantities[1].text=Count(margin)+"골드"+(gain==0 || margin==gain ? "" : $"  ({Signed(gain)})");
                Level(levels[0],(float)buyers/Mathf.Max(1,plan.Requests),space,Theme.gaugeHeight);
                // Keep the scale fixed across tags. A drink and the chosen
                // room can increase the per-ticket ceiling used for the graph.
                int drink=Store.OfferMilk ? BakeryBusiness.MilkPrice(id)-Store.ForecastMilkCost : 0;
                int tip=Store.Decor==WindowStyle.FlowerShop ? 2 :
                    Store.Decor==WindowStyle.TeaRoom && drink>0 ? 3 : 0;
                int peak=Mathf.Max(1,(BakeryBusiness.TagPrice(id,160)+1+drink+tip-Store.ForecastCost(recipe))*plan.Requests);
                Level(levels[1],(float)margin/peak,space,Theme.gaugeHeight);
                minus.interactable=value>bar.minValue;
                plus.interactable=value<bar.maxValue;
                Surface(minus).Hint="적정가의 70%가 가장 낮아요";
                Surface(plus).Hint="적정가의 160%가 가장 높아요";
                confirm(current==percent ? null : $"{price}골드로 바꾸기");
                previous?.Invoke(percent);
                demand?.Invoke(percent);
                budget?.Invoke(percent);
                if (live)
                {
                    // The chart includes the whole queue. The decision here
                    // concerns the next unpaid guest, including a clerk's match.
                    int limit=batchQuote.Limit;
                    int paying=Store.OrderPayment(batchQuote,percent);
                    string effect=paying==0 ? $"{price-limit}골드 초과" : paying<price ?
                        $"직원이 {paying}골드에 판매" : "구매 가능";
                    hint.text=$"이 손님 예산 {limit}골드 · {effect}";
                    return;
                }
                if (difference.MoreSalesForLessProfit)
                {
                    hint.text=PriceBreakdown(difference);
                    return;
                }
                int lost=plan.Requests-plan.Buyers;
                string over=lost>0 ? $" · 예산 초과 {lost}명" : "";
                if (supply.Short(buyers)>0)
                {
                    hint.text=SupplyNote(supply,buyers,over);
                    return;
                }
                if (compare && (percent==current || percent==yesterday.Match))
                {
                    hint.text=comparison;
                    return;
                }
                if (plan.Requests>0 && plan.Buyers==0 &&
                    Store.FirstBuyerBelow(id,percent,out var nextPrice,out var lower))
                {
                    string more=lower.Uncovered>0 ? $" · 빵 {lower.Uncovered}개 부족" : "";
                    hint.text=$"{plan.Requests}명 모두 예산 초과 · {nextPrice}골드면 {lower.Buyers}명"+more;
                    return;
                }
                hint.text=plan.Requests==0 ? (Store.PreviewTomorrow ? "내일은 이 빵을 찾는 손님이 없어요." : "오늘 이 빵을 찾는 손님이 더 없어요.") :
                    plan.Uncovered>0 && Store.Automatic ? $"수요 {plan.Buyers}명 · 목표 0개 · {plan.Uncovered}개 부족" :
                    Store.Cashier>=0 && percent>=130 ? "예산 120% 이상만 흥정"+over :
                    Store.Cashier>=0 ? "계산 담당이 손님 예산에 맞춰 팔아요." :
                    $"예상 매출 {Count(plan.Receipts)}골드"+over;
            }
            bar.onValueChanged.AddListener(Refresh);
            Refresh(bar.value);
        }
    }
}
