using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        WindowStyle tryStyle;
        Page styleOrigin;
        internal WindowStyle? TryingStyle => page==Page.Fitting ? tryStyle : (WindowStyle?)null;
        static string StyleName(WindowStyle style) => style==WindowStyle.FlowerShop ? "꽃집 창가" :
            style==WindowStyle.TeaRoom ? "오후 다과실" : "원래 창가";
        Sprite StyleArt(WindowStyle style) =>
            art.Tool(style==WindowStyle.TeaRoom ? "dessert_counter" : "round_table");

        void OpenStyles()
        {
            styleOrigin=page;
            ShowPage(Page.Interiors);
        }

        void TryOn(WindowStyle style)
        {
            tryStyle=style;
            ShowPage(Page.Fitting);
        }

        // Count only tips on orders the current trays and refill policy can
        // cover. A manual shop sees the extra batch it would need to earn more.
        static string WindowTips(WindowQuote q)
        {
            int earned=q.Sales.CoveredStyleTips, more=q.Sales.UncoveredStyleTips;
            string when=q.Tomorrow ? "내일" : "남은";
            return more>0 ? $"{when} 팁 {earned} · 구우면 +{more}" :
                $"{when} 주문 팁 +{earned}골드";
        }

        string WindowAdvice(out bool low)
        {
            var next=Store.NextStyle;
            var flowers=Store.QuoteWindow(WindowStyle.FlowerShop);
            var tea=Store.QuoteWindow(WindowStyle.TeaRoom);
            var plan=next==WindowStyle.TeaRoom ? tea : flowers;
            low=next!=WindowStyle.Original && plan.Missing>0;
            string when=plan.Tomorrow ? "내일 " : "";
            if (low) return $"{StyleName(next)} 구매 시 {when}원가 {plan.Missing}골드 부족";
            int a=flowers.Sales.CoveredStyleTips,b=tea.Sales.CoveredStyleTips;
            bool bake=a==0 && b==0;
            if (bake)
            {
                a=flowers.Sales.UncoveredStyleTips;
                b=tea.Sales.UncoveredStyleTips;
                if (a==0 && b==0) return when+"팁을 받을 주문이 없어요.";
            }
            string cost=next==WindowStyle.Original ? "교체 무료" :
                (next==WindowStyle.FlowerShop ? "꽃집" : "다과실")+
                (plan.Balance<0 ? $"까지 {-plan.Balance}골드" : $" 구매 후 {Count(plan.Available)}골드");
            string tips=bake ? "구우면 팁" : "예상 팁";
            return $"{when}{tips} 꽃집 {a} · 다과실 {b} / {cost}";
        }

        void InteriorsPage()
        {
            Panel(MenuW,U(296));
            Title("창가 꾸미기");
            Line($"보유 {Count(Store.Cash)}골드   ·   오늘 창가 팁 {Store.Report.StyleTips}골드",FirstY-U(16),Theme.caption);
            float w=(Inner-Theme.cardGap)/2;
            void StyleCard(WindowStyle style,int side)
            {
                var quote=Store.QuoteWindow(style);
                int cost=quote.Price;
                bool dressed=Store.Decor==style;
                var card=Key(Leaf,"Try "+style,()=>TryOn(style),side*(w+Theme.cardGap)/2,FirstY-U(144),
                    w,U(196),null,PaperRole.Card);
                Selected(card,dressed);
                var face=Face(card);
                Draw(face,StyleArt(style),-w*.31f,U(52),U(60),U(60));
                Label(face,StyleName(style),Theme.body,w*.065f,U(68),w*.53f,TextRow);
                if (cost>0)
                    QuoteCost(face,cost,w*.065f,U(24),w*.53f);
                else Label(face,dressed ? "사용 중" : "보유 중",Theme.caption,w*.065f,U(24),w*.53f,TextRow);
                string perk=side<0 ? "빵만 사면 팁 2골드" : "우유 세트에 팁 3골드";
                Label(face,perk,Theme.caption,0,-U(16),w-U(24),TextRow);
                Label(face,WindowTips(quote),Theme.caption,0,-U(60),w-U(24),TextRow);
                Surface(card).Hint=StyleName(style)+" 미리 보기";
            }
            StyleCard(WindowStyle.FlowerShop,-1);
            StyleCard(WindowStyle.TeaRoom,1);
            Line("카드를 누르면 미리 봐요. 한 번 사면 교체는 무료예요.",FirstY-U(268),Theme.body);
            bool plain=Store.Decor==WindowStyle.Original;
            Footer("Original room",plain ? "돌아가기" : "원래 창가",()=>
            {
                if (plain) BackPage();
                else TryOn(WindowStyle.Original);
            },-1,false);
            Footer("Offer milk","우유 세트 설정",
                ()=>ShowPage(Page.Window),1);
        }

        void FittingPage()
        {
            // Keep all four real tables visible under the receipt. The same mesh
            // toggles as a purchase are used, without changing the ledger or its save.
            SetShade(false);
            Panel(MenuW,ActionHeight,false);
            Position(Leaf,0,(Safe.sizeDelta.y-PanelH)/2,PanelW,PanelH);
            var style=tryStyle;
            var quote=Store.QuoteWindow(style);
            int cost=quote.Price, after=quote.Balance;
            bool same=style==Store.Decor;
            string amount=same ? "지금 쓰고 있어요" : cost==0 ? "무료 교체" :
                after<0 ? $"{Count(-after)}골드 부족" :
                quote.Missing>0 ? (quote.Tomorrow ? "내일 " : "")+$"재료비 {quote.Missing}골드 부족" :
                quote.Wages>0 ? $"급여 후 {Count(quote.Available)}골드" : $"구매 후 {Count(after)}골드";
            titleLine=Label(Leaf,StyleName(style)+"   ·   "+amount,Theme.body,-(Touch+Gap)/2,HeadingY,
                Inner-Touch-Gap,TextRow,TextAnchor.MiddleCenter,true);
            Footer("Compare rooms","다시 고르기",BackPage,-1,false);
            string apply=same ? "이대로 두기" : cost==0 ? "교체하기" : Count(cost)+"골드로 꾸미기";
            void Apply()
            {
                if (!same)
                {
                    if (!Store.Decorate(style,cost)) return;
                    Post(cost>0 ? Foley.Upgrade : Foley.Page);
                    focusAfterClose=FitOut.Tables;
                }
                ShowPage(Page.Floor);
                if (!same) Notify(StyleName(style)+(cost==0 ? " · 무료 교체" : " · "+Count(cost)+"골드 사용"));
            }
            string blocked=after<0 ? "보유 "+Count(Store.Cash)+"골드 · 다른 창가와 비교해요." : null;
            var confirm=cost>0 ? Payment("Apply style",apply,Apply,1,quote.Missing==0,blocked) :
                Footer("Apply style",apply,Apply,1);
            if (after>=0 && quote.Missing>0)
                Surface(confirm).Hint=$"구매 후 {Count(quote.Available)}골드가 남아요.";
        }
    }
}
