#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Issue #14: the bread picture in the guest's order bubble. Played after the investment pass at both
    // widths: a guest orders each bread a shop can sell, and the frame the player sees is compared with
    // the same frame without the picture, so the picture is judged on its own pixels: there, whole,
    // standing out from the paper, and nowhere outside its box. The shots go to bubble/ and
    // docs/renders/bubble/, never to the numbered sequence. The layout of the bubble itself
    // (CheckBubble) is also asked on every other shot of the shop that shows an order.
    public sealed partial class WorkshopEntry
    {
        // How many of each bread (OvenDay.Orderable) the guests of this pass order. One cake is the
        // longest order of all.
        static readonly int[] BubbleCounts = { 1, 2, 1, 3, 1, 1 };
        // The clear paper inside speech.png's stitches, as shares of the paper's own picture from the
        // bottom left. The paw badge is in the paper's right end (its border).
        const float StitchLeft = .06f, StitchBottom = .25f, StitchTop = .785f;
        // The ring round the picture's box that must stay as it was, in pixels from the box.
        const int RingNear = 2, RingFar = 5;
        bool bubbleRun;
        int bubbleShots, bubblesSeen;
        Color32[] bubbleShown;
        Rect bubbleBox;
        string bubbleOrder;
        float minOrderLong = float.PositiveInfinity, minOrderShort = float.PositiveInfinity;
        float minOrderShown = float.PositiveInfinity, maxOrderGap, minOrderInk = float.PositiveInfinity;
        float minOrderStrength = float.PositiveInfinity, minOrderOutline = float.PositiveInfinity;

        static string BubbleName(Bread bread) => "bubble-" + bread.ToString().ToLowerInvariant();

        static bool Within(Rect inner, Rect outer, float slack = .01f) =>
            inner.xMin >= outer.xMin - slack && inner.xMax <= outer.xMax + slack &&
            inner.yMin >= outer.yMin - slack && inner.yMax <= outer.yMax + slack;

        // A box of the screen as shares of the bubble's rectangle.
        static Rect ShareOf(Rect box, Rect bubble) => Rect.MinMaxRect(
            (box.xMin - bubble.xMin) / bubble.width, (box.yMin - bubble.yMin) / bubble.height,
            (box.xMax - bubble.xMin) / bubble.width, (box.yMax - bubble.yMin) / bubble.height);

        // The order bubble, wherever it is shown: the reviewed paper, the order in words, and the
        // reviewed picture of that bread, whole, beside the words and clear of the stitches and the paw
        // badge. Keeps the box the picture is drawn in (bubbleBox), empty when no order is shown.
        void CheckBubble()
        {
            bubbleBox = default;
            var ticket = hud.Safe.Find("Shift/Ticket");
            if (ticket == null || !ticket.gameObject.activeInHierarchy) return;
            var paper = ticket.GetComponent<Image>();
            Need(paper.sprite == art.speech && paper.type == Image.Type.Sliced && paper.hasBorder &&
                paper.color == Color.white, "Order bubble is not the reviewed paper");
            var words = Words(ticket);
            Need(words.text == ShopHud.Request(day) && words.text.Contains(day.Ticket.Name),
                $"Order bubble says {words.text} for {day.Ticket.Name}");
            var picture = art.OrderPicture(day.Ticket.Id);
            Need(picture != null, "No reviewed picture for an order of " + day.Ticket.Id);
            var loaf = ticket.Find("Loaf").GetComponent<Image>();
            // The reviewed picture itself, whole and untinted, and nothing generated in its place.
            Need(loaf.gameObject.activeInHierarchy && loaf.sprite == picture && loaf.preserveAspect &&
                loaf.type == Image.Type.Simple && loaf.color == Color.white && loaf.material == loaf.defaultMaterial,
                "Not the reviewed picture of " + day.Ticket.Name);
            Need(ticket.GetComponentsInChildren<Graphic>().Length == 3, "Something else is drawn in the order bubble");

            var bubble = BoundsOf(ticket);
            var ink = BoundsOf(words);
            var box = PaperBox.Drawn(loaf,BoundsOf(loaf));
            Need(Within(bubble,Safe), $"Order bubble leaves the safe area {bubble}");
            Need(Within(box,BoundsOf(loaf)) && Within(BoundsOf(loaf),bubble) && Within(ink,bubble),
                $"Order bubble does not hold its picture and lettering {box} {ink} {bubble}");
            Need(!PaperBox.Overlap(BoundsOf(loaf),ink) && BoundsOf(loaf).xMax <= ink.xMin + Acceptance.SharedEdgePixels,
                $"Bread picture under the lettering {BoundsOf(loaf)} {ink}");
            // On the paper itself: inside the stitches, and left of the paper's right end with the badge.
            float badge = 1 - paper.sprite.border.z / paper.sprite.rect.width;
            foreach (var part in new[] { BoundsOf(loaf), ink })
            {
                var under = PaperBox.Under(paper,ShareOf(part,bubble));
                Need(under.xMin >= StitchLeft && under.yMin >= StitchBottom && under.yMax <= StitchTop,
                    $"Order bubble content on the stitches {under}");
                Need(under.xMax <= badge + .001f, $"Order bubble content under the paw badge {under.xMax:F3} > {badge:F3}");
            }
            Need(Acceptance.FitsOrderPicture(box.width,box.height,Screen.height),
                $"Bread picture too small in the order bubble {box.width:F1}x{box.height:F1}");
            float scale = (float)Acceptance.ReferenceHeight / Screen.height;
            minOrderLong = Mathf.Min(minOrderLong,Mathf.Max(box.width,box.height) * scale);
            minOrderShort = Mathf.Min(minOrderShort,Mathf.Min(box.width,box.height) * scale);
            minOrderInk = Mathf.Min(minOrderInk,words.cachedTextGenerator.fontSizeUsedForBestFit * scale);
            bubblesSeen++;
            bubbleBox = box;
        }

        static int Change(Color32 a, Color32 b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);

        // The frame with the picture against the same frame without it.
        void ProveBubble(Color32[] bare)
        {
            int w = Screen.width, h = Screen.height;
            var box = bubbleBox;
            int x0 = Mathf.FloorToInt(box.xMin), x1 = Mathf.CeilToInt(box.xMax);
            int y0 = Mathf.FloorToInt(box.yMin), y1 = Mathf.CeilToInt(box.yMax);
            Need(x0 - RingFar >= 0 && y0 - RingFar >= 0 && x1 + RingFar <= w && y1 + RingFar <= h, "Bread picture at the edge of the screen");
            int own = 0, spill = 0, left = int.MaxValue, right = int.MinValue, bottom = int.MaxValue, top = int.MinValue;
            int outlined = 0;
            long strength = 0;
            for (int y = y0 - RingFar; y < y1 + RingFar; y++)
            for (int x = x0 - RingFar; x < x1 + RingFar; x++)
            {
                int change = Change(bubbleShown[y*w + x],bare[y*w + x]);
                bool inside = x >= x0 && x < x1 && y >= y0 && y < y1;
                if (inside)
                {
                    if (change < Acceptance.OrderPictureContrast) continue;
                    own++;
                    strength += change;
                    // Dark enough against the paper under it to be an outline.
                    var drawn = bubbleShown[y*w + x];
                    var under = bare[y*w + x];
                    if (PictureTone.Contrast(PictureTone.Luminance(drawn.r,drawn.g,drawn.b),
                            PictureTone.Luminance(under.r,under.g,under.b)) >= Acceptance.GraphicContrast) outlined++;
                    left = Math.Min(left,x); right = Math.Max(right,x);
                    bottom = Math.Min(bottom,y); top = Math.Max(top,y);
                }
                else if (x < x0 - RingNear || x >= x1 + RingNear || y < y0 - RingNear || y >= y1 + RingNear)
                {
                    // Outside its box, and beyond the soft edge of its filtering, nothing changes.
                    if (change >= Acceptance.OrderPictureContrast) spill++;
                }
            }
            Need(own > 0, "The bread picture draws nothing in " + bubbleOrder);
            float shown = own / (box.width * box.height);
            float[] gaps = { left - box.xMin, box.xMax - (right + 1), bottom - box.yMin, box.yMax - (top + 1) };
            Need(shown >= Acceptance.MinOrderPictureShown, $"Bread picture faint or hidden in {bubbleOrder}: {shown:F2}");
            float mean = (float)strength / own, outline = (float)outlined / own;
            Need(Acceptance.StandsOut(mean), $"Bread picture too pale for the paper in {bubbleOrder}: {mean:F0}");
            Need(Acceptance.ReachesEdge(gaps[0],box.width) && Acceptance.ReachesEdge(gaps[1],box.width) &&
                Acceptance.ReachesEdge(gaps[2],box.height) && Acceptance.ReachesEdge(gaps[3],box.height),
                $"Bread picture cut off in {bubbleOrder}: gaps {gaps[0]:F1} {gaps[1]:F1} {gaps[2]:F1} {gaps[3]:F1} of {box.width:F1}x{box.height:F1}");
            Need(spill == 0, $"Bread picture drawn outside its box in {bubbleOrder}: {spill}");
            minOrderShown = Mathf.Min(minOrderShown,shown);
            minOrderStrength = Mathf.Min(minOrderStrength,mean);
            minOrderOutline = Mathf.Min(minOrderOutline,outline);
            maxOrderGap = Mathf.Max(maxOrderGap,gaps.Max());
            var bubble = BoundsOf(hud.Safe.Find("Shift/Ticket"));
            var words = Words(hud.Safe.Find("Shift/Ticket"));
            Debug.Log($"Bakery bubble shot {w} {bubbleOrder} words={words.text.Replace(' ','_')} " +
                      $"font={words.cachedTextGenerator.fontSizeUsedForBestFit} bubble={bubble.xMin:F1}..{bubble.xMax:F1}x{bubble.yMin:F1}..{bubble.yMax:F1} " +
                      $"picture={box.width:F1}x{box.height:F1} at={box.xMin:F1},{box.yMin:F1} shown={shown:F2} " +
                      $"strength={mean:F0} outline={outline:F2} gaps={gaps[0]:F1},{gaps[1]:F1},{gaps[2]:F1},{gaps[3]:F1} spill={spill}");
        }

        void BubbleShot(string label)
        {
            if (label == null) return;
            frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            frame.Apply(false);
            var pixels = frame.GetPixels32();
            if (label == "bare")
            {
                Need(bubbleShown != null, "No frame with the picture");
                ProveBubble(pixels);
                bubbleShown = null;
                return;
            }
            var folder = Directory.CreateDirectory(Path.Combine(captures,"bubble"));
            File.WriteAllBytes(Path.Combine(folder.FullName,label + ".png"),frame.EncodeToPNG());
            var review = Directory.CreateDirectory(Path.Combine(captures,"docs","renders","bubble"));
            File.WriteAllBytes(Path.Combine(review.FullName,label + ".jpg"),frame.EncodeToJPG(80));
            Need(label == BubbleName(OvenDay.Orderable[bubbleShots].Id), "Bubble shot out of order " + label);
            bubbleShots++;
            Need(pixels.Count(c => c.r > 248 && c.b > 248 && c.g < 10) <= Acceptance.MaxMissingShaderPixels, "Missing shader " + label);
            Need(pixels.Where((c,i) => i%149==0).Select(c => c.r).Distinct().Count() >= Acceptance.MinRedLevels,"Empty frame " + label);
            // CheckLayout asks CheckBubble, which keeps the picture's box for the frame without it.
            CheckLayout();
            Need(bubbleBox.width > 0, "No order bubble in " + label);
            // The bubble alone, lossless, for a close look: its rectangle and a little of the room round it.
            var bubble = BoundsOf(hud.Safe.Find("Shift/Ticket"));
            int x = Mathf.Max(0,Mathf.FloorToInt(bubble.xMin) - 4), y = Mathf.Max(0,Mathf.FloorToInt(bubble.yMin) - 4);
            int cw = Mathf.Min(Screen.width,Mathf.CeilToInt(bubble.xMax) + 4) - x, ch = Mathf.Min(Screen.height,Mathf.CeilToInt(bubble.yMax) + 4) - y;
            var crop = new Texture2D(cw,ch,TextureFormat.RGB24,false);
            try
            {
                crop.SetPixels(frame.GetPixels(x,y,cw,ch));
                crop.Apply(false);
                File.WriteAllBytes(Path.Combine(review.FullName,label + "-close.png"),crop.EncodeToPNG());
            }
            finally { Destroy(crop); }
            bubbleShown = pixels;
            bubbleOrder = label;
        }

        IEnumerable<string> BubbleRound()
        {
            bubbleRun = true;
            Need(BubbleCounts.Length == OvenDay.Orderable.Count && art.orders.Length == OvenDay.Orderable.Count,
                "A bread a guest can order has no picture");
            int learned = 0;
            foreach (var r in OvenDay.Investments) learned |= 1 << (int)r.Id;
            for (int i = 0; i < OvenDay.Orderable.Count; i++)
            {
                var recipe = OvenDay.Orderable[i];
                SetOpen(false);
                // A shop that has bought every bread, with one guest at the door who wants this one.
                path.Restore(0,1.22f,0);
                var save = new OvenDay().Snapshot(path);
                save.learned = learned;
                save.queue[0].bread = (int)recipe.Id;
                save.queue[0].count = BubbleCounts[i];
                day = OvenDay.Restore(save,path);
                Need(day.Phase == Service.Order && day.Waiting == 1 && day.Ticket == recipe && day.Count == BubbleCounts[i],
                    "Could not set up an order of " + recipe.Name);
                lessons = Onboarding.Finished();
                partialMs = 0;
                for (int n = 0; n < 30; n++) Simulate();
                yield return null;
                Click(hud.Open);
                for (int n = 0; n < 53; n++) Simulate();
                yield return null;
                // Let the guest reach the counter before the picture is taken.
                for (int n = 0; view.Visitor == null || counter.Line.HeadWalking; n++)
                {
                    Need(n <= 2400 && !day.Settling, "The guest did not reach the counter for " + recipe.Name);
                    Simulate();
                    if (n % 5 == 0) yield return null;
                }
                for (int n = 0; n < 40; n++)
                {
                    Simulate();
                    if (n % 8 == 0) yield return null;
                }
                Need(day.Phase == Service.Order && day.Ticket == recipe && day.Waiting == 1, "The order did not wait: " + recipe.Name);
                yield return BubbleName(recipe.Id);
                // The same frame without the picture. Nothing is simulated in between.
                var loaf = hud.Safe.Find("Shift/Ticket/Loaf").GetComponent<Image>();
                loaf.enabled = false;
                yield return "bare";
                loaf.enabled = true;
                yield return null;
            }
            Need(bubbleShots == OvenDay.Orderable.Count && bubbleShown == null, "Missing order bubble shots");
            Debug.Log($"Bakery bubble {Screen.width} complete shots={bubbleShots} seen={bubblesSeen} " +
                      $"minPicture1080={minOrderLong:F1}x{minOrderShort:F1} minShown={minOrderShown:F2} maxGap={maxOrderGap:F1} " +
                      $"minInk1080={minOrderInk:F2} minStrength={minOrderStrength:F0} minOutline={minOrderOutline:F2}");
            bubbleRun = false;
        }
    }
}
#endif
