using System;
using CheeseCat;
using UnityEngine;
using UnityEngine.UI;
using static BakeryWidgets;

// A single set of controls survives the counter ticks. Page changes never rebuild a touched node.
public sealed partial class BakeryPanel
{
    enum Page { Shop, Notes, Investment, Shift, Receipt, Offline }
    Page page;
    readonly BakeryLoop loop;
    readonly BakeryArt art;
    readonly BakeryWidgets ui;
    readonly Action save;
    readonly Func<long> clock;
    readonly RectTransform root, shop, mix, result;
    readonly Image plant, bread;
    readonly Text gold, hint, resultText;
    readonly Text[] counts = new Text[3];
    readonly Button action, goal, practice;
    string feedback;
    AwayReceipt receipt;
    long lastFrameMs;

    public BakeryPanel(Transform safe, BakeryArt art, Texture2D cheese, Font font, BakeryLoop loop,
                       Func<long> clock, Action save, Action home)
    {
        this.loop = loop;
        this.art = art;
        this.save = save;
        this.clock = clock;
        ui = new BakeryWidgets(font);
        root = Box(safe, "Bakery counter", 0, 0, 640, 360);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
        shop = Box(root, "Shop", 0, 0, 640, 360);

        ui.Tap(shop, "Home", art.home, 6, 5, 56, 56, home);
        Art(shop, "Wallet", art.gold, 68, 7, 124, 52, false);
        Art(shop, "Coin", art.coin, 74, 14, 38, 38);
        gold = ui.Label(shop, "Gold", 112, 18, 69, 32, 19);
        goal = ui.Tap(shop, "Goal", art.guide, 198, 5, 292, 56, Goal, "");
        ui.Tap(shop, "Notes", art.pink, 496, 5, 138, 56, () => Open(Page.Notes), "레시피 노트", 17);

        plant = Art(shop, "Flower pot", art.plant, 69, 167, 75, 69);
        var cat = Box(shop, "치즈", 164, 84, 150f * cheese.width / cheese.height, 150)
            .gameObject.AddComponent<RawImage>();
        cat.texture = cheese;
        cat.raycastTarget = false;
        Art(shop, "Order bubble", art.hint, 294, 64, 250, 108);
        hint = ui.Label(shop, "Order", 324, 94, 182, 55, 17);
        practice = ui.Tap(shop, "Practice", art.mint, 445, 174, 179, 56, StartShift, "60초 주문 연습", 17);

        Art(shop, "Worktop", art.tray, 5, 230, 630, 126, false);
        mix = Box(shop, "Ingredients", 0, 0, 640, 360);
        IngredientButton(Ingredient.Flour, "밀가루", art.flour);
        IngredientButton(Ingredient.Milk, "우유", art.milk);
        IngredientButton(Ingredient.Egg, "달걀", art.egg);
        ui.Tap(mix, "Clear", art.pink, 295, 275, 105, 58, () => Change(loop.Clear()), "비우기", 17);

        result = Box(shop, "Batch", 0, 0, 640, 360);
        bread = Art(result, "Bread", art.cheese, 52, 268, 83, 72);
        resultText = ui.Label(result, "Result", 142, 268, 258, 72, 18);
        action = ui.Tap(shop, "Oven", art.gold, 409, 271, 189, 66, Oven, "");
        MakePages();
        receipt = loop.Away;
        Open(receipt.Visible ? Page.Offline : Page.Shop);
    }

    void IngredientButton(Ingredient id, string name, Sprite sprite)
    {
        int index = (int)id;
        var slot = ui.Tap(mix, name, art.slot, 39 + 84 * index, 263, 78, 78, () =>
        {
            if (!loop.Change(id, 1))
            {
                feedback = "재료가 가득해요\n비우기로 다시 담아요";
                Refresh();
                return;
            }
            Change(true);
        });
        Art(slot.transform, "Ingredient", sprite, 23, 15, 32, 32);
        counts[index] = ui.Label(slot.transform, "Amount", 8, 45, 62, 20, 14);
    }

    public void Arrange(float width, float height)
    {
        float scale = Mathf.Min(width / 640, height / 360);
        root.localScale = new Vector3(scale, scale, 1);
    }

    public void SetVisible(bool visible)
    {
        root.gameObject.SetActive(visible);
        if (!visible) shift = null;
        else Open(Page.Shop);
    }

    public bool Back()
    {
        if (page == Page.Shop) return false;
        Open(Page.Shop);
        return true;
    }

    public void Resume(long now)
    {
        loop.Resume(now);
        save();
        if (loop.Away.Visible)
        {
            receipt = loop.Away;
            Open(Page.Offline);
        }
        else Update(now, true);
    }

    public void Update(long now, bool force = false)
    {
        if (!force && now >= lastFrameMs && now - lastFrameMs < 100) return;
        lastFrameMs = now;
        bool checkpoint = loop.Advance(now);
        if (checkpoint) save();
        if (page == Page.Shift) UpdateShift(now);
        else if (force || checkpoint || now / 1000 != lastSecond || loop.BakeSeconds != lastBake ||
                 loop.NextTickSeconds != lastTick) Refresh();
    }

    long lastSecond = -1;
    int lastBake = -1, lastTick = -1;
    static void Caption(Button button, string value) => button.GetComponentInChildren<Text>(true).text = value;

    void Change(bool success, string message = null)
    {
        if (success) save();
        feedback = message;
        Refresh();
    }

    void Oven()
    {
        loop.Advance(clock());
        if (loop.Ready)
        {
            string name = loop.Batch.Name;
            Change(loop.Serve(), name + " 잘 먹었어!\n다음 빵도 부탁해");
        }
        else if (loop.Batch == null)
        {
            if (loop.Candidate == null)
                Change(loop.Fill(Bread.Cheese));
            else if (!loop.Available(loop.Candidate.Id))
                Open(Page.Notes, (int)loop.Candidate.Menu - 1);
            else
                Change(loop.Bake());
        }
    }

    void Goal()
    {
        loop.Advance(clock());
        if (!loop.IncomeClaimed)
        {
            if (loop.ClaimIncome()) Change(true, "첫 목표 달성!\n작은 화분을 놓아 봐");
            else Change(false, "계산대에 8초마다\n골드가 들어와");
        }
        else if (!loop.Plant) Change(loop.BuyPlant(), "가게가 화사해졌어!\n꾸미기 보상을 받아 봐");
        else if (!loop.PlantClaimed) Change(loop.ClaimPlant(), "계산대와 새 메뉴 중\n어디에 투자할까?");
        else Open(Page.Investment);
    }

    void Refresh()
    {
        lastSecond = lastFrameMs / 1000;
        lastBake = loop.BakeSeconds;
        lastTick = loop.NextTickSeconds;
        if (page != Page.Shop)
        {
            RefreshPage();
            return;
        }
        gold.text = Money(loop.Gold);
        Caption(goal, !loop.IncomeClaimed ? loop.Ticks < BakeryLoop.FirstGoal
                ? $"계산대 {loop.Ticks}/3   다음 수입 {loop.NextTickSeconds}초"
                : $"첫 목표 받기   +{BakeryLoop.IncomeReward}골드"
            : !loop.Plant ? $"작은 화분 놓기   {BakeryLoop.PlantCost}골드"
            : !loop.PlantClaimed ? $"꾸미기 보상   +{BakeryLoop.PlantReward}골드"
            : $"가게 투자   다음 수입 {loop.NextTickSeconds}초");
        plant.gameObject.SetActive(loop.Plant);
        practice.gameObject.SetActive(loop.Discovered(Bread.Cheese) && loop.Batch == null);

        bool baking = loop.Batch != null;
        mix.gameObject.SetActive(!baking);
        result.gameObject.SetActive(baking);
        action.interactable = !baking || loop.Ready;
        if (baking)
        {
            Recipe r = loop.Batch;
            bread.sprite = art.Picture(r.Id);
            hint.text = !loop.Ready ? "맛있는 냄새가 나!\n조금만 기다려 줘"
                : loop.First ? "달콤한 발견\n노트에 남겨 뒀어" : "따끈할 때 건네줘!";
            resultText.text = loop.Ready ? $"{r.Name} · {r.Grade}\n무료 시식 · 참고가 {r.Price}골드"
                                        : $"{r.Name} 굽는 중\n{loop.BakeSeconds}초 남았어";
            Caption(action, loop.Ready ? "손님에게 건네기" : "굽는 중");
            return;
        }
        var m = loop.Ingredients;
        counts[0].text = "밀가루 " + m.flour;
        counts[1].text = "우유 " + m.milk;
        counts[2].text = "달걀 " + m.egg;
        Recipe recipe = loop.Candidate;
        bool locked = recipe != null && !loop.Available(recipe.Id);
        bool empty = m.Matches(default);
        hint.text = feedback ?? (recipe == null ? "치즈빵 부탁해!\n밀가루 1  우유 1"
            : locked ? "아직 배우지 않은\n메뉴야"
            : recipe.Hidden && !loop.Discovered(recipe.Id) ? "어떤 빵이 될까?\n숨은 레시피 같아!"
            : $"{recipe.Name} 준비 끝!\n{recipe.Seconds}초 동안 구워 줘");
        Caption(action, empty ? "재료를 골라 담기" : recipe == null ? "치즈빵 분량 담기"
            : locked ? "레시피 노트" : "오븐에 쏙");
    }

    static string Money(long amount) => amount < 1000000 ? amount.ToString() :
        amount < 100000000 ? (amount / 10000) + "만" :
        amount < 1000000000000 ? (amount / 100000000) + "억" : "1조 이상";
}
