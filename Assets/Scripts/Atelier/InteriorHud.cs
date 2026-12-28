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

        void InteriorsPage()
        {
            Panel(MenuW,U(296));
            Title("창가 꾸미기");
            Line($"보유 {Count(Store.Cash)}골드   ·   오늘 창가 팁 {Store.Report.StyleTips}골드",FirstY-U(15),Theme.caption);
            float w=(Inner-Theme.cardGap)/2;
            void StyleCard(WindowStyle style,int side)
            {
                int cost=Store.StyleCost(style);
                var offer=Store.EstimateBoard(Store.MenuSelection,style:style);
                bool dressed=Store.Decor==style;
                var card=Key(Leaf,"Try "+style,()=>TryOn(style),side*(w+Theme.cardGap)/2,FirstY-U(143),
                    w,U(194),null,PaperRole.Card);
                Selected(card,dressed);
                var face=Face(card);
                Draw(face,StyleArt(style),-w*.31f,U(50),U(58),U(58));
                Label(face,StyleName(style),Theme.body,w*.065f,U(62),w*.53f,TextRow);
                if (cost>0)
                    CoinLabel(face,Count(cost),w*.065f,U(30),w*.53f,U(24),Theme.caption,TextRow,cost>Store.Cash);
                else Label(face,dressed ? "사용 중" : "보유 중",Theme.caption,w*.065f,U(30),w*.53f,TextRow);
                string perk=side<0 ? "빵만 사면 팁 2골드" : "우유 세트에 팁 3골드";
                Label(face,perk,Theme.caption,0,-U(15),w-U(22),TextRow);
                string orders=Store.PreviewTomorrow ? "내일 주문" : "남은 주문";
                Label(face,$"{orders} 팁 +{offer.StyleTips}골드",Theme.caption,0,-U(59),w-U(22),TextRow);
                Surface(card).Hint=StyleName(style)+" 미리 보기";
            }
            StyleCard(WindowStyle.FlowerShop,-1);
            StyleCard(WindowStyle.TeaRoom,1);
            Line("카드를 누르면 미리 봐요. 한 번 사면 교체는 무료예요.",FirstY-U(267),Theme.caption);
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
            shade.gameObject.SetActive(false);
            Panel(MenuW,ActionHeight,false);
            Position(Leaf,0,(Safe.sizeDelta.y-PanelH)/2,PanelW,PanelH);
            var style=tryStyle;
            int cost=Store.StyleCost(style), after=Store.Cash-cost;
            bool same=style==Store.Decor;
            string amount=same ? "지금 쓰고 있어요" : cost==0 ? "무료 교체" :
                after>=0 ? $"구매 후 {Count(after)}골드" : $"{Count(-after)}골드 부족";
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
            var confirm=cost>0 ? Payment("Apply style",apply,Apply,1) : Footer("Apply style",apply,Apply,1);
            if (after<0) Disabled(confirm,amount);
        }
    }
}
