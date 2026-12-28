using System.Collections.Generic;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    // Issue #14: the investment card and the settlement card's investment button keep the shop's paper
    // rules (contrast 4.5 on opaque paper, 56 pt targets, nothing overlapping or leaving its card) at
    // both check sizes, and show only the reviewed bread pictures.
    public sealed class InvestPaperTests
    {
        static Rect Bounds(Component c)
        {
            var v = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(v);
            return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
        }

        // The first round closes with nobody served: a settlement card, and a wallet to spend.
        static OvenDay Settled(int gold)
        {
            var day = new OvenDay();
            day.Advance(OvenDay.RoundMs);
            Assert.That(day.Phase, Is.EqualTo(Service.Recess));
            if (gold > 0) Assert.That(day.Earn(gold));
            return day;
        }

        [TestCase(Acceptance.CompactWidth, Acceptance.CompactHeight, Acceptance.CompactCutout)]
        [TestCase(Acceptance.WideWidth, Acceptance.WideHeight, Acceptance.WideCutout)]
        public void InvestmentCardsUseReviewedPaperReadableLetteringAndClearSpace(int width, int height, int cutout)
        {
            var parent = new GameObject("Investment review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            var paper = new PaperContrast();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    using var hud = new ShopHud(parent.transform, art, () => { }, () => { });
                    int opened = 0, bought = 0, closed = 0;
                    PaperContrast.Fit(hud,new Rect(cutout,Acceptance.BottomInset,width-2*cutout,height-Acceptance.BottomInset),width,height,1);
                    hud.Connect(() => { }, () => { }, () => { }, () => { });
                    hud.ConnectLessons(() => { }, () => { }, () => { });
                    hud.ConnectInvest(() => opened++, index => hud.Pick(index), () => bought++, () => closed++);
                    hud.SoundLabel(true);
                    hud.HapticsLabel(true);
                    hud.Show(true);
                    var lessons = Onboarding.Finished();
                    var day = Settled(1500);
                    var receipt = hud.Safe.Find("Shift/Till receipt");
                    var ledger = hud.Safe.Find("Shift/Invest card");
                    Assert.That(ledger.GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Panel));
                    Assert.That(hud.Invest.GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Secondary));
                    Assert.That(hud.Buy.GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Primary));
                    Assert.That(hud.Back.GetComponent<PaperSurface>().role,Is.EqualTo(PaperRole.Secondary));

                    void Check(Transform card)
                    {
                        hud.Display(day,view,0);
                        hud.ShowLessons(lessons,day,true);
                        Canvas.ForceUpdateCanvases();
                        Assert.That(card.gameObject.activeInHierarchy, card.name);
                        foreach (var t in hud.Safe.GetComponentsInChildren<Text>())
                        {
                            Assert.That(t.text, Is.Not.Empty, t.transform.parent.name);
                            paper.Check(t,art.theme);
                        }
                        var buttons = hud.Safe.GetComponentsInChildren<Button>();
                        var boxes = new List<Rect>();
                        foreach (var b in buttons)
                        {
                            var r = Bounds(b);
                            Assert.That(Mathf.Min(r.width,r.height),Is.GreaterThanOrEqualTo(art.theme.touch-.01f), b.name);
                            foreach (var other in boxes) Assert.That(PaperBox.Overlap(r,other), Is.False, b.name);
                            boxes.Add(r);
                        }
                        // Nothing leaves the card, and no lettering sits on other lettering or a button. The
                        // rule for an overlap is the shared one (PaperBox), the same as in the player check.
                        var sheet = Bounds(card);
                        foreach (var g in card.GetComponentsInChildren<Graphic>())
                        {
                            if (g.transform==card || g==card.GetComponent<PaperSurface>().Shadow) continue;
                            var r = Bounds(g);
                            Assert.That(r.xMin >= sheet.xMin && r.xMax <= sheet.xMax && r.yMin >= sheet.yMin && r.yMax <= sheet.yMax,
                                Is.True, g.name + " of " + g.transform.parent.name);
                        }
                        var texts = card.GetComponentsInChildren<Text>().Where(t => t.transform.parent == card).ToList();
                        for (int a = 0; a < texts.Count; a++)
                        {
                            var r = Bounds(texts[a]);
                            for (int b = a+1; b < texts.Count; b++)
                                Assert.That(PaperBox.Overlap(r,Bounds(texts[b])), Is.False, texts[a].text + " / " + texts[b].text);
                            foreach (var b in buttons)
                                Assert.That(PaperBox.Overlap(r,Bounds(b)), Is.False, texts[a].text + " / " + b.name);
                        }
                        foreach (var image in hud.Safe.parent.GetComponentsInChildren<Image>(true))
                            Assert.That(image.sprite, Is.Not.Null, image.name);
                    }

                    string[] Words(Transform card) => card.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();
                    string Label(Button b) => b.GetComponentInChildren<Text>().text;
                    float Centre(Component c) => Bounds(c).center.x;

                    // Settlement card: the investment button beside the round button.
                    Check(receipt);
                    Assert.That(hud.Investing, Is.False);
                    Assert.That(ledger.gameObject.activeSelf, Is.False);
                    Assert.That(hud.Invest.gameObject.activeInHierarchy);
                    Assert.That(Label(hud.Invest), Is.EqualTo(ShopHud.InvestWords));
                    Assert.That(Label(hud.Tomorrow), Is.EqualTo("다음 판 시작"));
                    Assert.That(Bounds(hud.Invest).xMax, Is.LessThan(Bounds(hud.Tomorrow).xMin));
                    Assert.That(Words(receipt), Does.Contain(ShopHud.Receipt(day,out _,out _)));
                    Assert.That(ShopHud.Receipt(day,out _,out _), Does.Contain("다음 투자: 멜론빵 300골드"));
                    Assert.That(hud.Safe.GetComponentsInChildren<Button>(), Is.EquivalentTo(new[] { hud.Invest, hud.Tomorrow }));

                    // During the first settlement of the onboarding the card keeps its one gift button.
                    var first = new Onboarding();
                    var firstDay = new OvenDay();
                    Assert.That(first.Begin("보리",Coat.Cheese));
                    firstDay.Advance(OvenDay.RoundMs);
                    Assert.That(first.Follow(firstDay));
                    Assert.That(firstDay.Earn(1500));
                    hud.Display(firstDay,view,0);
                    hud.ShowLessons(first,firstDay,true);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(first.Step, Is.EqualTo(Lesson.Payday));
                    Assert.That(hud.Invest.gameObject.activeInHierarchy, Is.False);
                    Assert.That(Label(hud.Tomorrow), Is.EqualTo(ShopHud.PaydayWords));
                    Assert.That(Centre(hud.Tomorrow), Is.EqualTo(Centre(receipt)).Within(.01f));

                    // Investment card: three reviewed pictures, one picked, and what the purchase does.
                    Check(receipt);
                    hud.OpenInvest(day);
                    Check(ledger);
                    Assert.That(hud.Investing);
                    Assert.That(receipt.gameObject.activeSelf, Is.False);
                    Assert.That(hud.Shelf.Length, Is.EqualTo(3));
                    Assert.That(art.loaves.Length, Is.EqualTo(3));
                    string[] pictures = { "Atelier/MelonPanDeep", "Interface/breads/baguette", "Interface/breads/choco_donut" };
                    for (int i = 0; i < hud.Shelf.Length; i++)
                    {
                        var bread=hud.Shelf[i].transform.Find("Paper/Bread").GetComponent<Image>();
                        Assert.That(bread.sprite,Is.SameAs(art.loaves[i]));
                        Assert.That(bread.preserveAspect);
                        Assert.That(bread.material.shader,Is.SameAs(art.theme.print));
                        Assert.That(UnityEditor.AssetDatabase.GetAssetPath(art.loaves[i]),
                            Is.EqualTo("Assets/Art/" + pictures[i] + ".png"));
                        Assert.That(hud.Shelf[i].transform.Find("Paper/Chosen").GetComponent<PaperSurface>().fill, Is.EqualTo(Pigment.Mint500));
                    }
                    bool[] Ticks() => hud.Shelf.Select(s => s.transform.Find("Paper/Chosen").gameObject.activeSelf).ToArray();
                    Assert.That(hud.Picked, Is.Zero);
                    Assert.That(Ticks(), Is.EqualTo(new[] { true, false, false }));
                    Assert.That(Words(ledger), Does.Contain("가게 투자 · 지갑 1,500골드"));
                    Assert.That(Words(ledger), Does.Contain("300골드"));
                    Assert.That(Words(ledger), Does.Contain("1,200골드"));
                    Assert.That(Words(ledger), Does.Contain("4,000골드"));
                    Assert.That(Words(ledger), Does.Contain("멜론빵 · 1개 30골드 · 굽기 12초\n다음 판부터 주문 · 모든 빵 판매가 +15%"));
                    Assert.That(Label(hud.Buy), Is.EqualTo("300골드로 투자"));
                    Assert.That(hud.Buy.interactable);
                    Assert.That(Label(hud.Back), Is.EqualTo(ShopHud.BackWords));
                    Assert.That(hud.Safe.GetComponentsInChildren<Button>(),
                        Is.EquivalentTo(new[] { hud.Shelf[0], hud.Shelf[1], hud.Shelf[2], hud.Buy, hud.Back,
                            ledger.Find("Close invest").GetComponent<Button>() }));

                    // A bread out of reach is shown with what is missing, on a disabled button.
                    hud.Shelf[2].onClick.Invoke();
                    Check(ledger);
                    Assert.That(hud.Picked, Is.EqualTo(2));
                    Assert.That(Ticks(), Is.EqualTo(new[] { false, false, true }));
                    Assert.That(Label(hud.Buy), Is.EqualTo("2,500골드 더 모으기"));
                    Assert.That(hud.Buy.interactable, Is.False);
                    Assert.That(Words(ledger), Does.Contain("초코 도넛 · 1개 75골드 · 굽기 20초\n다음 판부터 주문 · 모든 빵 판매가 +15%"));
                    hud.Shelf[1].onClick.Invoke();
                    Check(ledger);
                    Assert.That(Label(hud.Buy), Is.EqualTo("1,200골드로 투자"));
                    Assert.That(hud.Buy.interactable);
                    hud.Invest.onClick.Invoke();
                    hud.Buy.onClick.Invoke();
                    hud.Back.onClick.Invoke();
                    Assert.That(new[] { opened, bought, closed }, Is.EqualTo(new[] { 1, 1, 1 }));

                    // After the purchase the card shows it, and the same bread cannot be bought again.
                    hud.Pick(0);
                    Assert.That(day.Invest(Bread.Melon));
                    Check(ledger);
                    Assert.That(Words(ledger), Does.Contain("가게 투자 · 지갑 1,200골드"));
                    Assert.That(Words(ledger), Does.Contain(ShopHud.OwnedWords));
                    Assert.That(Words(ledger), Does.Contain("멜론빵 · 1개 30골드 · 굽기 12초\n다음 판부터 손님이 주문해요"));
                    Assert.That(Label(hud.Buy), Is.EqualTo(ShopHud.OwnedWords));
                    Assert.That(hud.Buy.interactable, Is.False);

                    // Back on the settlement card: the new menu line, and the button while more is left.
                    hud.CloseInvest();
                    Check(receipt);
                    Assert.That(ShopHud.Receipt(day,out _,out _), Does.Contain("지갑 1,200\n새 메뉴: 멜론빵 · 판매가 +15%"));
                    Assert.That(hud.Invest.gameObject.activeInHierarchy);
                    // Reopened, it starts on the next bread the wallet can pay for.
                    hud.OpenInvest(day);
                    Check(ledger);
                    Assert.That(hud.Picked, Is.EqualTo(1));
                    Assert.That(day.Invest(Bread.Baguette));
                    Assert.That(day.Earn(4000));
                    Assert.That(day.Invest(Bread.Donut));
                    Check(ledger);
                    // Three price labels and the purchase button of the picked, bought bread.
                    Assert.That(Words(ledger).Count(w => w == ShopHud.OwnedWords), Is.EqualTo(4));
                    Assert.That(Words(ledger), Does.Contain("바게트 · 1개 48골드 · 굽기 16초\n다음 판부터 손님이 주문해요"));
                    // Everything bought: the settlement card is back to its single, centred button.
                    hud.CloseInvest();
                    Check(receipt);
                    Assert.That(hud.Invest.gameObject.activeInHierarchy, Is.False);
                    Assert.That(Centre(hud.Tomorrow), Is.EqualTo(Centre(receipt)).Within(.01f));
                    Assert.That(ShopHud.Receipt(day,out _,out _), Does.Contain("새 메뉴 3종 · 판매가 +45%"));
                    Assert.That(hud.Safe.GetComponentsInChildren<Button>(), Is.EquivalentTo(new[] { hud.Tomorrow }));

                    // The next settlement: what was bought before is an ordinary menu item.
                    Assert.That(day.NextRound());
                    day.Advance(OvenDay.RoundMs * 3);
                    Assert.That(day.Phase, Is.EqualTo(Service.Recess));
                    Assert.That(ShopHud.Receipt(day,out _,out _), Does.Contain("모든 메뉴를 열었어요"));
                    Assert.That(ShopHud.Detail(day,OvenDay.Investments[0]),
                        Is.EqualTo("멜론빵 · 1개 30골드 · 굽기 12초\n손님이 주문하는 메뉴예요"));
                    Check(receipt);

                    // A card left open closes when the round starts.
                    var next = Settled(300);
                    day = next;
                    Check(receipt);
                    hud.OpenInvest(day);
                    Check(ledger);
                    Assert.That(day.NextRound());
                    hud.Display(day,view,0);
                    Assert.That(hud.Investing, Is.False);
                    Assert.That(receipt.gameObject.activeSelf, Is.False);
                    // And it cannot be opened while guests are served.
                    hud.OpenInvest(day);
                    Assert.That(hud.Investing, Is.False);
                    paper.Report();
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void BoughtBreadsShowTheirReviewedPicturesOnTheTray()
        {
            var parent = new GameObject("Bread picture review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    var safe = new Rect(0,0,Acceptance.CompactWidth,Acceptance.CompactHeight);
                    view.Frame(1,safe,safe.width,safe.height);
                    var counter = new CounterScene(view,art.loaves);
                    var path = new BakerPath();
                    string[] models = { "MilkRoll", "Crescent", "BerryTart" };
                    Transform Model(string name) => view.Root.Find(name);

                    // The pictures are the three reviewed files, unchanged. None of them has a face. The
                    // melon bread is the deepened copy of its reviewed file (OrderPictureToneTests).
                    string[] digests =
                    {
                        "0e13da730064deb9c130a9680f269e14ddf547d9308b8d3aacd6fee468a227cb",
                        "569ebbb7e831421750516479c6ebe52867382c5b8a1403cee7ab2e1848399ca3",
                        "dd107700abcad9523ad70638fca36a2d88bf9578b1482f7d2e2d61c69c09be15"
                    };
                    for (int i = 0; i < art.loaves.Length; i++)
                    {
                        string file = UnityEditor.AssetDatabase.GetAssetPath(art.loaves[i]);
                        using var sha = System.Security.Cryptography.SHA256.Create();
                        string hash = System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(file)));
                        Assert.That(hash.Replace("-","").ToLowerInvariant(), Is.EqualTo(digests[i]), file);
                    }

                    // A guest who ordered each bought bread, from the oven to the hand-over.
                    for (int i = 0; i < OvenDay.Investments.Count; i++)
                    {
                        var bread = OvenDay.Investments[i].Id;
                        var save = new OvenDay().Snapshot(path);
                        save.learned = 1 << (int)bread;
                        save.queue[0].bread = (int)bread;
                        var day = OvenDay.Restore(save,path);
                        Assert.That(day.Ticket.Id, Is.EqualTo(bread));
                        counter.Draw(day,path,0,0);
                        Assert.That(counter.PictureFor(bread), Is.Null, "Picture before the bread is baked");
                        Assert.That(day.Use(Station.Board));
                        day.Advance(OvenDay.KneadMs);
                        counter.Draw(day,path,0,0);
                        Assert.That(counter.PictureFor(bread), Is.Null, "Picture while the dough is carried");
                        Assert.That(day.Use(Station.Hearth));
                        day.Advance(day.BakeMs);
                        foreach (bool taken in new[] { false, true })
                        {
                            if (taken) Assert.That(day.Use(Station.Hearth));
                            counter.Draw(day,path,0,0);
                            var picture = counter.PictureFor(bread);
                            Assert.That(picture, Is.Not.Null, bread.ToString());
                            var sprite = picture.GetComponent<SpriteRenderer>();
                            Assert.That(sprite.sprite, Is.SameAs(art.loaves[i]));
                            Assert.That(sprite.color, Is.EqualTo(Color.white));
                            Assert.That(sprite.sharedMaterial.shader.name, Is.EqualTo("Sprites/Default"));
                            // It faces the camera and takes about the room of a 3D pastry on the tray.
                            Assert.That(Quaternion.Angle(picture.rotation,camera.transform.rotation), Is.LessThan(.01f));
                            var size = Vector2.Scale(art.loaves[i].bounds.size,picture.localScale);
                            Assert.That(size.x, Is.InRange(.25f,.47f), bread.ToString());
                            Assert.That(size.y, Is.InRange(.2f,.35f), bread.ToString());
                            foreach (var other in OvenDay.Investments)
                                if (other.Id != bread) Assert.That(counter.PictureFor(other.Id), Is.Null);
                            foreach (var model in models) Assert.That(Model(model).gameObject.activeSelf, Is.False, model);
                        }
                    }

                    // The opening menu keeps its 3D models and never shows a picture.
                    var plain = new OvenDay();
                    Assert.That(plain.Use(Station.Board));
                    plain.Advance(OvenDay.KneadMs);
                    Assert.That(plain.Use(Station.Hearth));
                    plain.Advance(plain.BakeMs);
                    Assert.That(plain.Use(Station.Hearth));
                    counter.Draw(plain,path,0,0);
                    Assert.That(Model("MilkRoll").gameObject.activeSelf);
                    foreach (var recipe in OvenDay.Investments) Assert.That(counter.PictureFor(recipe.Id), Is.Null);
                    counter.Hide();
                    Assert.That(view.Root.GetComponentsInChildren<SpriteRenderer>(), Is.Empty);
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
