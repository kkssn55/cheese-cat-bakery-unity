using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        public string EndNote(bool brief=false)
        {
            var r=Store.Yesterday;
            string money="이익 "+Signed(Store.YesterdayProfit);
            if (r.tooDear>0) return money+" · 가격에 "+r.tooDear+"명 떠남";
            if (r.empty>0) return money+" · 품절 "+r.empty+"건";
            if (r.neighbour>0) return money+" · 단골 팁 +"+r.neighbour;
            if (r.cups>0) return money+" · 우유 세트 "+r.cups+"개";
            if (r.tips>0) return money+" · 추천 팁 +"+r.tips;
            if (r.premium>r.discounted) return money+" · 정가보다 "+Signed(r.premium-r.discounted);
            if (r.discounted>0) return money+" · 할인 "+r.discounted;
            return (brief ? "" : "어제 ")+$"매출 {Count(Store.YesterdaySales)} · "+money;
        }

        void TagsPage()
        {
            var id=chosenBread;
            var recipe=ShopMenu.Get(id);
            Panel(MenuW,2*Row+4*TextRow);
            Title(recipe.Name+" 가격 비교");
            int current=Store.PricePercent(id);
            var old=Store.Estimate(id,current);
            float w=Inner;
            var line=Line("",FirstY-.5f*TextRow);
            float y=FirstY-TextRow-Gap-ActionHeight/2;
            float edge=w/2-Touch/2;
            var minus=Key(Leaf,"Cheaper",()=>{},-edge,y,Touch,ActionHeight,"-");
            var plus=Key(Leaf,"Dearer",()=>{},edge,y,Touch,ActionHeight,"+");
            var bar=PaperSlider("Selling price",-edge+Touch/2+Gap,edge-Touch/2-Gap,y,ActionHeight,9);
            bar.SetValueWithoutNotify((current-70)/10);
            minus.onClick.AddListener(()=>bar.value--);
            plus.onClick.AddListener(()=>bar.value++);
            float middle=y-ActionHeight/2-Gap;
            float space=Inner*.39f;
            var quantities=new Text[2];
            var levels=new Image[2];
            for (int i=0;i<2;i++)
            {
                float row=middle-(i+.5f)*TextRow;
                Label(Leaf,i==0 ? "구매 예상" : "원가 뺀 이익",Theme.caption,-w*.388f,row,w*.222f,TextRow);
                var rail=Gauge(Leaf,i==0 ? "Buyers" : "Yield",-w*.065f,row,space,Theme.gaugeHeight,Pigment.Cream200);
                levels[i]=Gauge(rail.transform,"Estimate",0,0,space,Theme.gaugeHeight,i==0 ? Pigment.Mint500 : Pigment.Cheese400);
                quantities[i]=Label(Leaf,"",Theme.caption,w*.32f,row,.355f*w,TextRow,TextAnchor.MiddleRight);
            }
            var hint=Line("",middle-2.68f*TextRow,Theme.caption);
            int percent=current;
            Footer("Undo price","유지하기",BackPage,-1,false);
            var change=Footer("Apply price","가격 바꾸기",()=>
            {
                if (Store.SetTag(id,percent)) { Post(); ShowPage(Page.Price); }
            },1);
            void Refresh(float step)
            {
                percent=70+10*Mathf.RoundToInt(step);
                int price=BakeryBusiness.TagPrice(id,percent);
                line.text=$"적정가 {recipe.Price}골드   ·   {percent}%   ·   판매가 {price}골드";
                var plan=Store.Estimate(id,percent);
                quantities[0].text=$"{plan.Buyers}/{plan.Requests}명  ({Signed(plan.Buyers-old.Buyers)})";
                quantities[1].text=$"{Signed(plan.Margin)}  ({Signed(plan.Margin-old.Margin)})";
                Level(levels[0],(float)plan.Buyers/Mathf.Max(1,plan.Requests),space,Theme.gaugeHeight);
                int peak=Mathf.Max(1,(BakeryBusiness.TagPrice(id,160)+1-Store.Cost(recipe))*plan.Requests);
                Level(levels[1],(float)plan.Margin/peak,space,Theme.gaugeHeight);
                minus.interactable=step>0;
                plus.interactable=step<9;
                Surface(minus).Hint="적정가의 70%가 가장 낮아요";
                Surface(plus).Hint="적정가의 160%가 가장 높아요";
                change.interactable=current!=percent;
                Surface(change).Hint=change.interactable ? null : "지금 가격이에요";
                hint.text=plan.Requests==0 ? "오늘 이 빵을 찾는 손님이 더 없어요." :
                    Store.Cashier>=0 && percent>=130 ? $"예산 120% 이상만 흥정 · {plan.Requests-plan.Buyers}명은 예산 초과" :
                    Store.Cashier>=0 ? "계산 담당이 손님 예산에 맞춰 팔아요." :
                    $"남은 주문 기준 · 매출 {Count(plan.Receipts)}골드 · {plan.Requests-plan.Buyers}명은 예산 초과";
            }
            bar.onValueChanged.AddListener(Refresh);
            Refresh(bar.value);
        }
    }
}
