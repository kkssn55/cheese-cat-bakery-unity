using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Issue #14: the shop investments, opened from a settlement card. The player picks one of the
    // breads that are not on the menu yet and pays for it with the wallet. Everything here is reviewed
    // paper art (panel, pills, the tick) and the reviewed bread pictures, which have no faces; the
    // lettering is Jua. Nothing is drawn in code.
    public sealed partial class ShopHud
    {
        public const string InvestWords = "가게 투자", BackWords = "돌아가기", OwnedWords = "투자 완료";
        public Button Invest { get; private set; }
        public Button Buy { get; private set; }
        public Button Back { get; private set; }
        public Button[] Shelf { get; private set; }
        // The bread picked on the investment card, as an index into OvenDay.Investments.
        public int Picked { get; private set; }
        public bool Investing => ledger != null && ledger.gameObject.activeSelf;
        Image ledger;
        Text purse, detail, buyLabel;
        Text[] prices;
        string cachedLedger;
        // Set by the onboarding: its first settlement keeps the card to the one gift button.
        bool guided;
        int offered = -1;

        public void ConnectInvest(UnityAction open, UnityAction<int> pick, UnityAction buy, UnityAction back)
        {
            Invest=Key(report.transform,"Invest",open,0,0,U(184),ActionHeight,InvestWords);
            Invest.gameObject.SetActive(false);

            float chrome=ActionHeight+Touch+2*Theme.padding;
            float h=Mathf.Min(U(352)+chrome,Safe.sizeDelta.y);
            float tileH=Mathf.Min(U(200),h-chrome-U(88)-3*Gap);
            float detailH=h-chrome-tileH-3*Gap;
            ledger=Sheet(shop,"Invest card",PaperRole.Panel,GridW,h);
            Close(ledger.transform,"Close invest",back);
            purse=Label(ledger.transform,InvestWords,Theme.title,0,h/2-Theme.padding-Touch/2,GridW-2*Touch-3*Theme.padding,
                Touch,TextAnchor.MiddleCenter,true);
            BakerySign(purse,Theme.padding+Touch*.5f,true);
            int count=OvenDay.Investments.Count;
            Shelf=new Button[count];
            prices=new Text[count];
            for (int i=0;i<count;i++)
            {
                int index=i;
                var recipe=OvenDay.Investments[i];
                float x=(i-(count-1)*.5f)*StepX;
                float y=h/2-Theme.padding-Touch-Gap-tileH/2;
                var tile=Key(ledger.transform,"Loaf "+recipe.Id,()=>pick(index),x,y,CardW,tileH,null,PaperRole.Card);
                Draw(Face(tile),art.loaves[i],0,tileH*.245f,U(84),tileH*.36f,"Bread");
                Label(Face(tile),recipe.Name,Theme.body,0,-tileH*.075f,CardW-24,TextRow);
                Symbol(Face(tile),art.Tool("coin"),-CardW*.28f,-tileH*.295f,U(32),Pigment.Cheese400);
                prices[i]=Label(Face(tile),Count(recipe.UnlockCost)+"골드",Theme.caption,CardW*.08f,-tileH*.295f,CardW*.59f,TextRow);
                Shelf[i]=tile;
                Selected(tile,true);
            }
            detail=Label(ledger.transform,"",Theme.caption,0,-h/2+Theme.padding+ActionHeight+Gap+detailH/2,GridW-2*Theme.padding,detailH);
            float wy=-h/2+Theme.padding+ActionHeight/2;
            Buy=Key(ledger.transform,"Buy",buy,StepX*.5f,wy,CardW,ActionHeight,null,PaperRole.Primary);
            buyLabel=Caption(Face(Buy),"",Theme.button,.05f,.06f,.95f,.94f,TextAnchor.MiddleCenter,true);
            Back=Key(ledger.transform,"Back",back,-StepX*.5f,wy,CardW,ActionHeight,BackWords);
            ledger.gameObject.SetActive(false);
        }

        // The first bread the wallet can pay for; without one, the first that is not bought yet.
        static int FirstOffer(OvenDay day)
        {
            int open = -1;
            for (int i = 0; i < OvenDay.Investments.Count; i++)
            {
                var bread = OvenDay.Investments[i].Id;
                if (day.CanInvest(bread)) return i;
                if (open < 0 && !day.Owns(bread)) open = i;
            }
            return Mathf.Max(0,open);
        }

        public void OpenInvest(OvenDay day)
        {
            if (ledger == null || !day.Settling) return;
            Picked = FirstOffer(day);
            cachedLedger = null;
            ledger.gameObject.SetActive(true);
            report.gameObject.SetActive(false);
            ShowInvest(day);
        }

        public void CloseInvest()
        {
            if (ledger != null) ledger.gameObject.SetActive(false);
        }

        public void Pick(int index)
        {
            if (Shelf == null || index < 0 || index >= Shelf.Length) return;
            Picked = index;
            cachedLedger = null;
        }

        public static string Detail(OvenDay day, Recipe recipe)
        {
            string facts = $"{recipe.Name} · 1개 {recipe.Price}골드 · 굽기 {recipe.Seconds}초\n";
            if (!day.Owns(recipe.Id)) return facts + $"다음 판부터 주문 · 모든 빵 판매가 +{OvenDay.MenuBonusPercent}%";
            return facts + (day.Fresh(recipe.Id) ? "다음 판부터 손님이 주문해요" : "손님이 주문하는 메뉴예요");
        }

        public static string Heading(OvenDay day) => $"{InvestWords} · 지갑 {Count(day.Gold)}골드";

        public static string BuyWords(OvenDay day, Recipe recipe) =>
            day.Owns(recipe.Id) ? OwnedWords : day.Gold < recipe.UnlockCost
                ? $"{Count(recipe.UnlockCost-day.Gold)}골드 더 모으기" : $"{Count(recipe.UnlockCost)}골드로 투자";

        void ShowInvest(OvenDay day)
        {
            var recipe = OvenDay.Investments[Picked];
            string key = $"{day.Gold} {day.MenuSize} {Picked} {(day.Fresh(recipe.Id) ? 1 : 0)}";
            Buy.interactable = day.CanInvest(recipe.Id);
            if (key == cachedLedger) return;
            cachedLedger = key;
            purse.text = Heading(day);
            for (int i = 0; i < Shelf.Length; i++)
            {
                var item = OvenDay.Investments[i];
                prices[i].text = day.Owns(item.Id) ? OwnedWords : Count(item.UnlockCost)+"골드";
                Selected(Shelf[i],i==Picked);
            }
            detail.text = Detail(day,recipe);
            buyLabel.text = BuyWords(day,recipe);
            Surface(Buy).Hint=Buy.interactable ? null : buyLabel.text;
        }

        // Called by Display every frame, and again by the onboarding once it knows its step.
        void ShowOffers(OvenDay day)
        {
            if (ledger == null) return;
            bool settling = day.Settling;
            if (Investing && !settling) CloseInvest();
            bool investing = Investing;
            if (investing)
            {
                report.gameObject.SetActive(false);
                ShowInvest(day);
            }
            // Beside the round button while there is something left to buy. The onboarding's first
            // settlement keeps its single gift button.
            int offer = settling && day.HasOffers && !guided ? 1 : 0;
            if (offer == offered) return;
            offered = offer;
            Invest.gameObject.SetActive(offer == 1);
            float w=(ReceiptWidth-2*Theme.padding-Gap)/2;
            Place(Tomorrow.transform,.5f,0,offer==1 ? (w+Gap)/2 : 0,Theme.padding+ActionHeight/2,w,ActionHeight);
            if (offer==1) Place(Invest.transform,.5f,0,-(w+Gap)/2,Theme.padding+ActionHeight/2,w,ActionHeight);
        }

        void GuideOffers(OvenDay day, bool lessonsActive)
        {
            guided = lessonsActive;
            ShowOffers(day);
        }

        bool OverInvest(Vector2 point) => Over(ledger,point);
    }
}
