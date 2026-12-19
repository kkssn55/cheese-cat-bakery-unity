#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Issue #14: buying a bread on the settlement card. Played after the onboarding pass at both widths:
    // the settlement card with its investment button, the investment card, the purchase, and the next
    // round, where a guest orders the bought bread and it is served. The shots go to invest/ and
    // docs/renders/invest/, never to the numbered sequence, the oven crops or the motion frames.
    public sealed partial class WorkshopEntry
    {
        public static readonly string[] InvestShots =
        {
            "invest-receipt", "invest-shelf", "invest-bought", "invest-settled", "invest-order", "invest-serve"
        };
        // Share of its own pixels the picture on the tray keeps, and its least width on screen. A pixel
        // counts as shown only where the picture changes the frame, so a pale crumb over pale paper is
        // not counted; the share is therefore lower than for a 3D model.
        const float MinPictureShown = .6f, MinPicturePixels = 14;
        bool investRun;
        int investShots;
        string investNote = string.Empty;

        // Two rounds without drawing: the same rules, driven directly, so the card that is checked
        // settles a round that was really played. Every order is taken at once and baked perfectly.
        static void PlayUnseen(OvenDay d)
        {
            int walk = 0;
            for (int guard = 0; guard < 400000 && !d.Settling; guard++)
            {
                if (walk > 0)
                {
                    int step = Math.Min(walk,33);
                    walk -= step;
                    d.Advance(step);
                    continue;
                }
                switch (d.Phase)
                {
                    case Service.Order: Need(d.Use(Station.Board),"Unseen order"); walk = 900; break;
                    case Service.Dough: Need(d.Use(Station.Hearth),"Unseen dough"); walk = 900; break;
                    case Service.Baking:
                        if (d.CanFan) Need(d.Use(Station.Hearth),"Unseen fan");
                        else if (d.CanTake && d.Elapsed >= d.BakeMs)
                        {
                            Need(d.Use(Station.Hearth),"Unseen take");
                            walk = 1200;
                        }
                        else d.Advance(33);
                        break;
                    case Service.Bread: Need(d.Use(Station.Counter),"Unseen serve"); break;
                    default: d.Advance(33); break;
                }
            }
            Need(d.Settling,"Unseen round did not settle");
        }

        Transform InvestCard => hud.Safe.Find("Shift/Invest card");
        Transform ReceiptCard => hud.Safe.Find("Shift/Till receipt");
        string[] Lettering(Transform card) => card.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        // Everything on a card stays inside its paper.
        void Inside(Transform card, string name)
        {
            var paper = BoundsOf(card);
            foreach (var t in card.GetComponentsInChildren<Graphic>())
            {
                if (t.transform == card) continue;
                var box = BoundsOf(t);
                Need(box.xMin >= paper.xMin && box.xMax <= paper.xMax && box.yMin >= paper.yMin && box.yMax <= paper.yMax,
                    $"{t.name} of {t.transform.parent.name} leaves the {name} {box} {paper}");
            }
        }

        // Two boxes that only share an edge cover no pixel together: the edge comes out of the
        // layout as two floats that can differ in their last digits.
        const float SharedEdge = .01f;

        static bool Covers(Rect a, Rect b) =>
            Mathf.Min(a.xMax,b.xMax) - Mathf.Max(a.xMin,b.xMin) > SharedEdge &&
            Mathf.Min(a.yMax,b.yMax) - Mathf.Max(a.yMin,b.yMin) > SharedEdge;

        // No lettering sits on another lettering, a button or a picture of the same card.
        void Apart(Transform card, string name)
        {
            var texts = card.GetComponentsInChildren<Text>().Where(t => t.transform.parent == card).ToList();
            var buttons = card.GetComponentsInChildren<Button>().ToList();
            for (int a = 0; a < texts.Count; a++)
            {
                var box = BoundsOf(texts[a]);
                for (int b = a+1; b < texts.Count; b++)
                    Need(!Covers(box,BoundsOf(texts[b])),
                        $"Lettering overlaps on the {name}: {texts[a].text} / {texts[b].text} {box} {BoundsOf(texts[b])}");
                foreach (var button in buttons)
                    Need(!Covers(box,BoundsOf(button)),
                        $"Lettering under a button on the {name}: {texts[a].text} / {button.name} {box} {BoundsOf(button)}");
            }
        }

        void CheckShelf(int picked)
        {
            Need(hud.Investing && InvestCard.gameObject.activeInHierarchy && !ReceiptCard.gameObject.activeInHierarchy,
                "Investment card is not the only card");
            Need(hud.Picked == picked, $"Picked {hud.Picked} instead of {picked}");
            Need(hud.Shelf.Length == OvenDay.Investments.Count && hud.Shelf.Length == art.loaves.Length, "Shelf size");
            var words = Lettering(InvestCard);
            for (int i = 0; i < hud.Shelf.Length; i++)
            {
                var item = OvenDay.Investments[i];
                // The reviewed picture itself, whole, and nothing generated in its place.
                Need(hud.Shelf[i].image.sprite == art.loaves[i] && hud.Shelf[i].image.preserveAspect &&
                    hud.Shelf[i].image.color == Color.white, "Not the reviewed picture of " + item.Name);
                Need(hud.Shelf[i].transform.Find("Chosen").gameObject.activeSelf == (i == picked), "Wrong tick on " + item.Name);
                Need(words.Contains(item.Name), "Missing name " + item.Name);
                Need(words.Contains(day.Owns(item.Id) ? ShopHud.OwnedWords : item.UnlockCost + "골드"), "Missing price of " + item.Name);
            }
            var chosen = OvenDay.Investments[picked];
            Need(words.Contains(ShopHud.Heading(day)) && ShopHud.Heading(day).EndsWith($"지갑 {day.Gold}골드"),
                "Wallet is not on the investment card");
            Need(words.Contains(ShopHud.Detail(day,chosen)), "Missing what the purchase does");
            Need(Words(hud.Buy).text == ShopHud.BuyWords(day,chosen), "Wrong purchase button " + Words(hud.Buy).text);
            Need(hud.Buy.IsInteractable() == day.CanInvest(chosen.Id), "Purchase button does not follow the wallet");
            Need(Words(hud.Back).text == ShopHud.BackWords, "Missing way back");
            Inside(InvestCard,"investment card");
            Apart(InvestCard,"investment card");
        }

        void CheckReceipt(bool offer)
        {
            Need(!hud.Investing && ReceiptCard.gameObject.activeInHierarchy && !InvestCard.gameObject.activeInHierarchy,
                "Settlement card is not the only card");
            Need(hud.Invest.gameObject.activeInHierarchy == offer, "Investment button shown: " + !offer);
            var words = Lettering(ReceiptCard);
            Need(words.Contains(ShopHud.Receipt(day,out var title,out var button)) && words.Contains(title) &&
                words.Contains(button), "Settlement card lettering");
            if (offer)
            {
                Need(Words(hud.Invest).text == ShopHud.InvestWords, "Investment button lettering");
                // Side by side on the card's bottom row.
                var a = BoundsOf(hud.Invest);
                var b = BoundsOf(hud.Tomorrow);
                Need(a.xMax < b.xMin && Mathf.Abs(a.center.y - b.center.y) < 1, $"Buttons are not side by side {a} {b}");
            }
            else Need(Mathf.Abs(BoundsOf(hud.Tomorrow).center.x - BoundsOf(ReceiptCard).center.x) < 1, "Round button off centre");
            Inside(ReceiptCard,"settlement card");
            Apart(ReceiptCard,"settlement card");
        }

        // The bought bread on the tray: its reviewed picture, in view and not hidden.
        void CheckPicture(Bread bread)
        {
            var picture = counter.PictureFor(bread);
            Need(picture != null && picture.gameObject.activeInHierarchy, "No picture on the tray for " + bread);
            var sprite = picture.GetComponent<SpriteRenderer>();
            int index = Enumerable.Range(0,OvenDay.Investments.Count).First(i => OvenDay.Investments[i].Id == bread);
            Need(sprite != null && sprite.sprite == art.loaves[index] && sprite.color == Color.white,
                "Not the reviewed picture on the tray");
            Need(sprite.sharedMaterial != null && sprite.sharedMaterial.shader != null &&
                sprite.sharedMaterial.shader.name == "Sprites/Default", "Picture shader missing from the build");
            foreach (var model in new[] { "MilkRoll", "Crescent", "BerryTart" })
                Need(!view.Root.Find(model).gameObject.activeSelf, model + " drawn with the bought bread");
            var box = ScreenBox(picture,"bread picture");
            Need(box.width >= MinPicturePixels && box.height >= MinPicturePixels * .5f, $"Bread picture too small {box}");
            var target = new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32);
            var read = new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var lensTarget = lens.targetTexture;
            float share;
            try
            {
                lens.targetTexture = target;
                share = Shown(picture,target,read);
            }
            finally
            {
                lens.targetTexture = lensTarget;
                RenderTexture.active = null;
                Destroy(target);
                Destroy(read);
            }
            Need(share >= MinPictureShown, $"Bread picture hidden: {share:F2}");
            investNote = $"picture={box.xMin:F0}..{box.xMax:F0}x{box.yMin:F0}..{box.yMax:F0} shown={share:F2}";
        }

        void InvestShot(string label)
        {
            if (label == null) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            var folder = Directory.CreateDirectory(Path.Combine(captures,"invest"));
            File.WriteAllBytes(Path.Combine(folder.FullName,label + ".png"),frame.EncodeToPNG());
            var review = Directory.CreateDirectory(Path.Combine(captures,"docs","renders","invest"));
            File.WriteAllBytes(Path.Combine(review.FullName,label + ".jpg"),frame.EncodeToJPG(80));
            Need(label == InvestShots[investShots], "Investment shot out of order " + label);
            investShots++;
            var pixels = frame.GetPixels32();
            Need(pixels.Count(c => c.r > 248 && c.b > 248 && c.g < 10) <= Acceptance.MaxMissingShaderPixels, "Missing shader " + label);
            Need(pixels.Where((c,i) => i%149==0).Select(c => c.r).Distinct().Count() >= Acceptance.MinRedLevels,"Empty frame " + label);
            CheckLayout();
            investNote = string.Empty;
            switch (label)
            {
                case "invest-receipt":
                case "invest-settled": CheckReceipt(true); break;
                case "invest-shelf":
                case "invest-bought": CheckShelf(0); break;
                case "invest-order":
                    var ticket = hud.Safe.Find("Shift/Ticket");
                    Need(ticket.gameObject.activeInHierarchy && Words(ticket).text == ShopHud.Request(day) &&
                        Words(ticket).text.Contains(Recipe.Get(Bread.Melon).Name), "The bought bread is not in the order bubble");
                    break;
                case "invest-serve": CheckPicture(Bread.Melon); break;
            }
            Debug.Log($"Bakery invest shot {Screen.width} {label} {day.Phase} round={day.Round} gold={day.Gold} " +
                      $"menu={day.MenuSize} bonus={day.BonusPercent} {investNote}".TrimEnd());
        }

        // One step of the baker by the bottom button only, taking each tray out perfect.
        bool ButtonStep()
        {
            var before = day.Phase;
            if (!path.Travelling && !day.Busy)
            {
                switch (day.Phase)
                {
                    case Service.Order:
                    case Service.Dough:
                    case Service.Bread: Click(hud.Action); break;
                    case Service.Baking:
                        if (day.CanFan || day.CanTake && day.Heat == BakeGrade.Perfect && day.Elapsed >= day.BakeMs)
                            Click(hud.Action);
                        break;
                }
            }
            Simulate();
            return before != day.Phase || day.CanFan;
        }

        IEnumerable<string> InvestRound()
        {
            investRun = true;
            minTouch = minText1080 = float.PositiveInfinity;
            SetOpen(false);
            // Rounds one and two of a first day, with a gift of 1,500 gold in the wallet.
            var played = new OvenDay();
            Need(played.Earn(1500),"Could not fill the wallet");
            PlayUnseen(played);
            Need(played.Phase == Service.Recess && played.NextRound(),"Round one did not settle");
            PlayUnseen(played);
            Need(played.Phase == Service.Recess && played.Round == 2 && played.RoundTally.orders > 0 && played.MenuSize == 3,
                "Round two did not settle");
            day = played;
            lessons = Onboarding.Finished();
            path.Restore(0,1.22f,0);
            partialMs = 0;
            for (int i = 0; i < 30; i++) Simulate();
            yield return null;
            Click(hud.Open);
            for (int i = 0; i < 53; i++) Simulate();
            yield return null;

            // The settlement card: what it suggests, and the investment button beside the round button.
            int wallet = day.Gold;
            var melon = Recipe.Get(Bread.Melon);
            Need(day.Candidate == melon && wallet >= melon.UnlockCost + Recipe.Get(Bread.Baguette).UnlockCost &&
                wallet < Recipe.Get(Bread.Donut).UnlockCost, "Unexpected wallet " + wallet);
            Need(ShopHud.Receipt(day,out _,out _).EndsWith($"다음 투자: {melon.Name} {melon.UnlockCost}골드"), "Card does not suggest the melon bread");
            yield return "invest-receipt";

            // The investment card. The first bread the wallet can pay for is picked.
            Click(hud.Invest);
            Simulate();
            yield return null;
            CheckShelf(0);
            // A bread the wallet cannot pay for can be looked at, not bought.
            Click(hud.Shelf[2]);
            Simulate();
            yield return null;
            CheckShelf(2);
            Need(!hud.Buy.IsInteractable() && Words(hud.Buy).text == $"{Recipe.Get(Bread.Donut).UnlockCost - wallet}골드 더 모으기",
                "Donut should be out of reach");
            // The round cannot be started from under the card.
            Tomorrow();
            Need(day.Phase == Service.Recess && day.Round == 2, "Round started under the investment card");
            Click(hud.Shelf[0]);
            Simulate();
            yield return "invest-shelf";

            // Buy the melon bread: paid once, on the menu, and the card stays to show it.
            Click(hud.Buy);
            Need(day.Gold == wallet - melon.UnlockCost && day.Owns(Bread.Melon) && day.Fresh(Bread.Melon) &&
                day.MenuSize == 4 && day.BonusPercent == OvenDay.MenuBonusPercent, "Purchase did not go through");
            Simulate();
            yield return null;
            Need(!hud.Buy.IsInteractable() && Words(hud.Buy).text == ShopHud.OwnedWords, "Bought bread can be bought again");
            BuyInvest();
            Need(day.Gold == wallet - melon.UnlockCost && day.MenuSize == 4, "Bought twice");
            yield return "invest-bought";

            // Back on the settlement card: the new menu line, the smaller wallet, and more to buy.
            Click(hud.Back);
            Simulate();
            yield return null;
            Need(ShopHud.Receipt(day,out _,out _).EndsWith($"지갑 {wallet - melon.UnlockCost}\n새 메뉴: {melon.Name} · 판매가 +{OvenDay.MenuBonusPercent}%"),
                "Card does not show the purchase");
            yield return "invest-settled";

            // The next round: a guest orders the melon bread.
            Click(hud.Tomorrow);
            Need(day.Round == 3 && !day.Fresh(Bread.Melon) && day.Owns(Bread.Melon) && day.Gold == wallet - melon.UnlockCost,
                "Round three did not start with the purchase");
            Simulate();
            yield return null;
            int n = 0;
            while (!(day.Phase == Service.Order && day.Ticket.Id == Bread.Melon && view.Visitor != null && !counter.Line.HeadWalking))
            {
                Need(++n <= 2400 && !day.Settling, $"No guest ordered the bought bread: {day.Phase} {day.Ticket.Id}");
                Need(day.Sells(day.Ticket.Id), "Order outside the menu " + day.Ticket.Id);
                // The melon guest may still be walking up: wait for them instead of taking the order.
                bool walkingUp = day.Phase == Service.Order && day.Ticket.Id == Bread.Melon;
                if (walkingUp) Simulate();
                if (walkingUp ? n % 5 == 0 : ButtonStep() || n % 15 == 0) yield return null;
            }
            // Let the guest reach the counter before the picture is taken.
            for (int i = 0; i < 40; i++)
            {
                Simulate();
                if (i % 8 == 0) yield return null;
            }
            Need(day.Phase == Service.Order && day.Ticket.Id == Bread.Melon, "The melon order did not wait");
            int count = day.Count, before = day.RoundTally.gold;
            yield return "invest-order";

            // Bake it perfectly and hand it over: its picture is on the tray.
            for (n = 0; !(day.Phase == Service.Serving && day.Elapsed >= 820); n++)
            {
                Need(n <= 2400 && !day.Settling && day.Ticket.Id == Bread.Melon, "Stalled with the bought bread " + day.Phase);
                if (day.Phase == Service.Baking && day.Elapsed > 0)
                    Need(counter.PictureFor(Bread.Melon) != null, "No picture in the oven");
                if (ButtonStep() || n % 15 == 0) yield return null;
            }
            yield return "invest-serve";
            for (n = 0; day.Phase == Service.Serving; n++)
            {
                Need(n <= 200, "Serving did not end");
                Simulate();
            }
            // Paid with the sales bonus of one bought bread, tips included.
            int combo = Math.Min(OvenDay.MaxComboTipPercent, OvenDay.ComboTipPercent * (day.Combo / OvenDay.ComboStep));
            long menu = 100 + OvenDay.MenuBonusPercent;
            int sale = (int)(melon.Price * count * Grading.Percent(BakeGrade.Perfect) * menu / 10000);
            int tip = (int)(melon.Price * count * OvenDay.TipPercent * (100 + combo) * menu / 1000000);
            Need(day.Grade == BakeGrade.Perfect && day.RoundTally.gold - before == sale + tip && sale > melon.Price * count * 3 / 2,
                $"Melon bread paid {day.RoundTally.gold - before}, expected {sale}+{tip}");
            Need(investShots == InvestShots.Length, "Missing investment shots");
            Debug.Log($"Bakery invest {Screen.width} complete shots={investShots} bought={melon.Id} count={count} " +
                      $"paid={sale}+{tip} minText1080={minText1080:F2} minTouch={minTouch:F2}");
            investRun = false;
        }
    }
}
#endif
