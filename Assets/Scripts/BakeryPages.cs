#if UNITY_EDITOR // Preserved only for the CounterStudy regression fixture.
using System;
using CheeseCat;
using UnityEngine;
using UnityEngine.UI;
using static BakeryWidgets;

public sealed partial class BakeryPanel
{
    RectTransform book, practicePage;
    Text heading, detail, order, score;
    Image sample;
    Button previous, select, next;
    readonly Button[] ovens = new Button[OrderShift.Count];
    readonly Image[] portions = new Image[OrderShift.Count];
    int index;
    OrderShift shift;
    long began;

    void MakePages()
    {
        book = Box(root, "Sheet", 0, 0, 640, 360);
        Art(book, "Paper", art.panel, 28, 6, 584, 348, false);
        ui.Tap(book, "Close", art.close, 529, 37, 56, 56, () => Open(Page.Shop));
        heading = ui.Label(book, "Title", 110, 69, 405, 32, 24);
        sample = Art(book, "Sample", art.cheese, 100, 112, 126, 110);
        detail = ui.Label(book, "Recipe details", 240, 104, 304, 125, 19);
        previous = ui.Tap(book, "Previous", art.mint, 84, 238, 114, 60, () => Move(-1), "이전");
        select = ui.Tap(book, "Select", art.gold, 205, 238, 230, 60, Select, "");
        next = ui.Tap(book, "Next", art.mint, 442, 238, 114, 60, () => Move(1), "다음");

        practicePage = Box(root, "Order practice", 0, 0, 640, 360);
        Art(practicePage, "Paper", art.panel, 28, 6, 584, 348, false);
        ui.Tap(practicePage, "Leave", art.close, 529, 37, 56, 56, () => Open(Page.Shop));
        order = ui.Label(practicePage, "Guest order", 105, 69, 412, 32, 23);
        score = ui.Label(practicePage, "Score", 100, 102, 440, 30, 17);
        for (int i = 0; i < ovens.Length; i++)
        {
            int lane = i;
            int x = 102 + i * 228;
            portions[i] = Art(practicePage, "Bread " + i, art.cheese, x + 46, 134, 112, 88);
            ovens[i] = ui.Tap(practicePage, "Oven " + i, art.gold, x, 229, 206, 62, () => TapLane(lane), "");
        }
    }

    void Open(Page nextPage, int item = 0)
    {
        feedback = null;
        page = nextPage;
        index = item;
        if (page != Page.Shift && page != Page.Receipt) shift = null;
        shop.gameObject.SetActive(page == Page.Shop);
        practicePage.gameObject.SetActive(page == Page.Shift);
        book.gameObject.SetActive(page != Page.Shop && page != Page.Shift);
        Refresh();
    }

    void Move(int delta)
    {
        int count = page == Page.Notes ? Recipe.All.Count : 2;
        index = (index + delta + count) % count;
        RefreshPage();
    }

    void RefreshPage()
    {
        bool pages = page == Page.Notes || page == Page.Investment;
        previous.gameObject.SetActive(pages);
        next.gameObject.SetActive(pages);
        select.interactable = true;
        switch (page)
        {
            case Page.Notes:
                ShowRecipe(Recipe.All[index]);
                break;
            case Page.Investment:
                if (index == 0)
                    Offer(art.coin, "계산대 강화", "계산대 수입 12% 증가", BakeryLoop.CounterCost, loop.CounterUp);
                else
                {
                    var r = Recipe.Get(Bread.Croissant);
                    Offer(art.croissant, r.Name, "새 메뉴로 수입 15% 증가", r.UnlockCost, loop.Available(r.Id));
                }
                break;
            case Page.Receipt:
                heading.text = "오늘의 주문 정산";
                detail.text = $"주문 {shift.Orders}건  서빙 {shift.Served}개\n놓친 빵 {shift.Missed}개  {shift.Score}점\n내 최고 기록 {loop.BestScore}점\n계산대 잔액 {Money(loop.Gold)}골드";
                sample.sprite = art.cheese;
                Caption(select, "한 번 더 연습");
                break;
            case Page.Offline:
                heading.text = "다녀왔어?";
                var away = receipt;
                detail.text = $"비운 시간 중 {away.Seconds / 60}분 정산\n평균 청결도 {Math.Round(away.AverageClean)}%\n{away.Coins}골드가 들어왔어";
                sample.sprite = art.coin;
                Caption(select, "가게로 돌아가기");
                break;
            case Page.Shift:
                UpdateShift(clock());
                break;
        }
    }

    void Offer(Sprite picture, string name, string effect, int cost, bool owned)
    {
        heading.text = $"가게 투자   {index + 1} / 2";
        sample.sprite = picture;
        detail.text = $"{name}\n{effect}\n보유 {Money(loop.Gold)}골드";
        Caption(select, owned ? "투자 완료" : loop.Gold < cost ? $"{cost - loop.Gold}골드 더 모으기" :
            $"{cost}골드로 투자");
        select.interactable = !owned && loop.Gold >= cost;
    }

    void ShowRecipe(Recipe r)
    {
        bool found = loop.Discovered(r.Id);
        bool hidden = r.Hidden && !found;
        heading.text = $"레시피 노트   {index + 1} / {Recipe.All.Count}";
        sample.sprite = hidden ? art.slot : art.Picture(r.Id);
        var m = r.Ingredients;
        detail.text = hidden ? $"숨은 레시피\n{r.Hint}\n직접 조합해 구워 봐" :
            $"{r.Name}  {(found ? "기록 완료" : "첫 시식 전")}\n밀가루 {m.flour}   우유 {m.milk}   달걀 {m.egg}\n{r.Grade}  {r.Seconds}초\n참고가 {r.Price}골드";
        if (!loop.Available(r.Id))
        {
            var basis = Recipe.Get(r.Menu);
            if (!loop.PlantClaimed)
            {
                Caption(select, "첫 꾸미기 후 열려요");
                select.interactable = false;
            }
            else
            {
                bool enough = loop.Gold >= basis.UnlockCost;
                string offer = hidden ? $"{basis.Name} 열기 {basis.UnlockCost}골드" : $"{basis.UnlockCost}골드로 배우기";
                Caption(select, enough ? offer : $"{basis.UnlockCost - loop.Gold}골드 더 모으기");
                select.interactable = enough;
            }
        }
        else if (loop.Batch != null) Caption(select, "오븐으로 돌아가기");
        else Caption(select, hidden ? "직접 조합하기" : "재료를 골라 담기");
    }

    void Select()
    {
        loop.Advance(clock());
        switch (page)
        {
            case Page.Investment:
                bool bought = index == 0 ? loop.UpgradeCounter() : loop.Unlock(Bread.Croissant);
                if (bought)
                {
                    save();
                    string notice = index == 0 ? "계산대가 좋아졌어!\n수입이 늘었어" : "크루아상을 배웠어!\n노트를 열어 봐";
                    Open(Page.Shop);
                    Change(false, notice);
                }
                break;
            case Page.Notes:
                var r = Recipe.All[index];
                if (!loop.Available(r.Id))
                {
                    if (loop.Unlock(r.Menu)) save();
                    RefreshPage();
                    return;
                }
                if (loop.Batch == null)
                {
                    if (r.Hidden && !loop.Discovered(r.Id)) loop.Clear();
                    else loop.Fill(r.Id);
                    save();
                }
                Open(Page.Shop);
                if (r.Hidden && !loop.Discovered(r.Id) && loop.Batch == null)
                    Change(false, "숨은 레시피\n" + r.Hint);
                break;
            case Page.Receipt:
                StartShift();
                break;
            case Page.Offline:
                Open(Page.Shop);
                break;
        }
    }

    void StartShift()
    {
        began = clock();
        shift = new OrderShift(loop.Available(Bread.Croissant));
        Open(Page.Shift);
    }

    void UpdateShift(long now)
    {
        shift.Advance((int)Math.Min(OrderShift.DurationMs, Math.Max(0, now - began)));
        if (shift.Ended)
        {
            loop.Record(shift);
            save();
            Open(Page.Receipt);
            return;
        }
        order.text = $"{shift.Ticket.Name} {shift.Remaining}개 부탁해!   {shift.SecondsLeft}초";
        score.text = $"{shift.Score}점   {shift.Combo}연속   놓친 빵 {shift.Missed}개";
        for (int i = 0; i < ovens.Length; i++)
        {
            bool ready = shift.Done(i);
            bool available = shift.CanStart(i);
            portions[i].sprite = art.Picture(shift.Ticket.Id);
            portions[i].gameObject.SetActive(shift.Baking(i) || available);
            ovens[i].image.sprite = ready ? art.mint : art.gold;
            ovens[i].interactable = ready || available;
            Caption(ovens[i], ready ? "지금 건네기" : available ? "오븐에 쏙" :
                shift.Baking(i) ? $"굽는 중   {shift.WaitSeconds(i)}초" : "주문 대기");
        }
    }

    void TapLane(int lane)
    {
        long now = clock();
        Update(now, true);
        if (page != Page.Shift) return;
        shift.Tap(lane);
        UpdateShift(now);
    }
}
#endif
