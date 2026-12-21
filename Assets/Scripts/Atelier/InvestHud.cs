#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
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
        // Card and bottom row, in points. The settlement card keeps its own size; only its button moves
        // aside while there is something left to buy.
        const float LedgerWidth = 430, LedgerHeight = 300, ShelfStep = 112;
        public Button Invest { get; private set; }
        public Button Buy { get; private set; }
        public Button Back { get; private set; }
        public Button[] Shelf { get; private set; }
        // The bread picked on the investment card, as an index into OvenDay.Investments.
        public int Picked { get; private set; }
        public bool Investing => ledger != null && ledger.gameObject.activeSelf;
        Image ledger;
        Image[] picks;
        Text purse, detail, buyLabel;
        Text[] prices;
        string cachedLedger;
        // Set by the onboarding: its first settlement keeps the card to the one gift button.
        bool guided;
        int offered = -1;

        public void ConnectInvest(UnityAction open, UnityAction<int> pick, UnityAction buy, UnityAction back)
        {
            Invest = Press(report.transform,"Invest",art.mint,open);
            Caption(Invest.transform,InvestWords,17,.24f,.23f,.89f,.74f);
            Invest.gameObject.SetActive(false);

            ledger = Picture(shop,"Invest card",art.paper);
            Place(ledger.transform,.5f,.5f,0,0,LedgerWidth,LedgerHeight);
            // One heading: the card's name and what there is to spend.
            purse = Caption(ledger.transform,InvestWords,20,.12f,.775f,.88f,.885f);
            int count = OvenDay.Investments.Count;
            Shelf = new Button[count];
            picks = new Image[count];
            prices = new Text[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var recipe = OvenDay.Investments[i];
                float x = (i - (count-1)*.5f) * ShelfStep, centre = .5f + x/LedgerWidth;
                // The bread's own picture is the button, like the coat portraits of the onboarding.
                Shelf[i] = Press(ledger.transform,"Loaf " + recipe.Id,art.loaves[i],() => pick(index));
                Shelf[i].image.preserveAspect = true;
                Place(Shelf[i].transform,.5f,0,x,196,100,62);
                picks[i] = Picture(Shelf[i].transform,"Chosen",art.tick);
                Place(picks[i].transform,1,0,-8,8,22,22);
                Caption(ledger.transform,recipe.Name,16,centre-.125f,.46f,centre+.125f,.535f);
                prices[i] = Caption(ledger.transform,recipe.UnlockCost + "골드",14,centre-.125f,.39f,centre+.125f,.455f);
            }
            detail = Caption(ledger.transform,"",15,.08f,.26f,.92f,.38f);
            Buy = Press(ledger.transform,"Buy",art.honey,buy);
            Place(Buy.transform,.5f,0,-56,46,196,56);
            buyLabel = Caption(Buy.transform,"",18,.24f,.23f,.89f,.74f);
            Back = Press(ledger.transform,"Back",art.mint,back);
            Place(Back.transform,.5f,0,104,46,104,50);
            Caption(Back.transform,BackWords,15,.24f,.23f,.89f,.74f);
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

        public static string Heading(OvenDay day) => $"{InvestWords} · 지갑 {day.Gold}골드";

        public static string BuyWords(OvenDay day, Recipe recipe) =>
            day.Owns(recipe.Id) ? OwnedWords : day.Gold < recipe.UnlockCost
                ? $"{recipe.UnlockCost - day.Gold}골드 더 모으기" : $"{recipe.UnlockCost}골드로 투자";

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
                prices[i].text = day.Owns(item.Id) ? OwnedWords : item.UnlockCost + "골드";
                picks[i].gameObject.SetActive(i == Picked);
            }
            detail.text = Detail(day,recipe);
            buyLabel.text = BuyWords(day,recipe);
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
            Place(Tomorrow.transform,.5f,0,offer == 1 ? 69 : 0,58,187,56);
            if (offer == 1) Place(Invest.transform,.5f,0,-98,58,130,52);
        }

        void GuideOffers(OvenDay day, bool lessonsActive)
        {
            guided = lessonsActive;
            ShowOffers(day);
        }

        bool OverInvest(Vector2 point) => Over(ledger,point);
    }
}
#endif
