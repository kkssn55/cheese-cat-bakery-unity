using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    // Issue #14: the guest's order bubble shows the reviewed picture of the bread beside the order in
    // words, for every bread and count a guest can order, at both check sizes. The picture and the
    // lettering stay on the clear paper: inside the stitches, apart from each other, and left of the paw
    // badge. What the player really sees (the picture's own pixels, the lettering's fit) is the player
    // check's part (WorkshopBubbleCheck.cs).
    public sealed class OrderBubblePaperTests
    {
        // The clear paper inside speech.png's stitches, as shares of the paper's own picture.
        const float StitchLeft = .06f, StitchBottom = .25f, StitchTop = .785f;

        static Rect Bounds(Component c)
        {
            var v = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(v);
            return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
        }

        static bool Within(Rect inner, Rect outer) =>
            inner.xMin >= outer.xMin - .01f && inner.xMax <= outer.xMax + .01f &&
            inner.yMin >= outer.yMin - .01f && inner.yMax <= outer.yMax + .01f;

        [Test]
        public void EveryOrderHasAReviewedPictureWithoutAFace()
        {
            var art = WorkshopArt.Load();
            // The six reviewed files, unchanged. None of them has a face. The melon bread is shown as the
            // deepened copy of its reviewed file; OrderPictureToneTests ties that copy to the original.
            (Bread bread, string file, string digest)[] reviewed =
            {
                (Bread.Cheese, "Interface/breads/cheese_bread", "f60cf6e63c53d6aa58387f3effab29e640f84325a9eb921530c7793fe2a669a1"),
                (Bread.Croissant, "Interface/breads/croissant", "8b38e44268197244c5e25917aa106dd6b5d7e58c73cdc1b3e3f5604c05f377f5"),
                (Bread.Cake, "Interface/breads/strawberry_cake", "0f449e2152c7bb9e7abaf7f448e6d2c8a4a1618845176d792e325620334e67bd"),
                (Bread.Melon, "Atelier/MelonPanDeep", "0e13da730064deb9c130a9680f269e14ddf547d9308b8d3aacd6fee468a227cb"),
                (Bread.Baguette, "Interface/breads/baguette", "569ebbb7e831421750516479c6ebe52867382c5b8a1403cee7ab2e1848399ca3"),
                (Bread.Donut, "Interface/breads/choco_donut", "dd107700abcad9523ad70638fca36a2d88bf9578b1482f7d2e2d61c69c09be15")
            };
            Assert.That(OvenDay.Orderable.Select(r => r.Id), Is.EqualTo(reviewed.Select(r => r.bread)));
            Assert.That(art.orders.Length, Is.EqualTo(reviewed.Length));
            for (int i = 0; i < reviewed.Length; i++)
            {
                string file = UnityEditor.AssetDatabase.GetAssetPath(art.orders[i]);
                Assert.That(file, Is.EqualTo("Assets/Art/" + reviewed[i].file + ".png"));
                using var sha = System.Security.Cryptography.SHA256.Create();
                string hash = System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(file)));
                Assert.That(hash.Replace("-","").ToLowerInvariant(), Is.EqualTo(reviewed[i].digest), file);
                Assert.That(art.OrderPicture(reviewed[i].bread), Is.SameAs(art.orders[i]));
            }
            // A bought bread has the same picture in the bubble, on the investment card and on the tray.
            for (int i = 0; i < OvenDay.Investments.Count; i++)
                Assert.That(art.OrderPicture(OvenDay.Investments[i].Id), Is.SameAs(art.loaves[i]));
            // No guest can order a hidden bread, and none has a picture.
            foreach (var r in Recipe.All)
                Assert.That(art.OrderPicture(r.Id) != null, Is.EqualTo(OvenDay.Orderable.Contains(r)), r.Name);
            Assert.That(art.OrderPicture(Bread.None), Is.Null);
        }

        [TestCase(Acceptance.CompactWidth, Acceptance.CompactHeight, Acceptance.CompactCutout)]
        [TestCase(Acceptance.WideWidth, Acceptance.WideHeight, Acceptance.WideCutout)]
        public void TheOrderBubbleShowsThePictureBesideTheLetteringOnClearPaper(int width, int height, int cutout)
        {
            var parent = new GameObject("Order bubble review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            var paper = new PaperContrast();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    using var hud = new ShopHud(parent.transform, art, () => { }, () => { });
                    hud.Connect(() => { }, () => { }, () => { }, () => { });
                    hud.ConnectLessons(() => { }, () => { }, () => { });
                    hud.ConnectInvest(() => { }, index => hud.Pick(index), () => { }, () => { });
                    // The player check's safe area: a cutout on both sides and the home bar below.
                    var safe = new Rect(cutout,Acceptance.BottomInset,width-2*cutout,height-Acceptance.BottomInset);
                    hud.Fit(safe,width,height,1);
                    hud.SoundLabel(true);
                    hud.HapticsLabel(true);
                    hud.Show(true);
                    var lessons = Onboarding.Finished();
                    var ticket = hud.Safe.Find("Shift/Ticket");
                    var sheet = ticket.GetComponent<Image>();
                    var loaf = ticket.Find("Loaf").GetComponent<Image>();
                    var words = ticket.GetComponentInChildren<Text>();

                    // The reviewed paper. Its two ends keep their shape: the same on both sides, so the
                    // tail stays under the bubble's middle, and wide enough to hold the whole paw badge.
                    Assert.That(sheet.sprite, Is.SameAs(art.speech));
                    Assert.That(sheet.type, Is.EqualTo(Image.Type.Sliced));
                    Assert.That(sheet.color, Is.EqualTo(Color.white));
                    Assert.That(art.speech.border, Is.EqualTo(new Vector4(146,0,146,0)));
                    Assert.That(sheet.pixelsPerUnitMultiplier, Is.EqualTo(art.speech.rect.height / ShopHud.BubbleHeight).Within(.0001f));
                    float perUnit = sheet.pixelsPerUnit * sheet.pixelsPerUnitMultiplier;
                    Assert.That(Acceptance.SlicedColumn(ShopHud.BubbleWidth/2,ShopHud.BubbleWidth,art.speech.rect.width,146,146,perUnit),
                        Is.EqualTo(art.speech.rect.width/2).Within(.01f));
                    float badge = 1 - art.speech.border.z / art.speech.rect.width;
                    Assert.That(ticket.GetComponentsInChildren<Graphic>(true).Length, Is.EqualTo(3));

                    int learned = 0;
                    foreach (var r in OvenDay.Investments) learned |= 1 << (int)r.Id;
                    var path = new BakerPath();
                    float least = float.PositiveInfinity;
                    for (int i = 0; i < OvenDay.Orderable.Count; i++)
                    for (int count = 1; count <= OvenDay.MaxCount; count++)
                    {
                        var recipe = OvenDay.Orderable[i];
                        string order = recipe.Name + " x" + count;
                        var save = new OvenDay().Snapshot(path);
                        save.learned = learned;
                        save.queue[0].bread = (int)recipe.Id;
                        save.queue[0].count = count;
                        var day = OvenDay.Restore(save,path);
                        Assert.That(day.Phase == Service.Order && day.Ticket == recipe && day.Count == count, order);
                        hud.Display(day,view,0);
                        hud.ShowLessons(lessons,day,true);
                        Canvas.ForceUpdateCanvases();

                        Assert.That(ticket.gameObject.activeInHierarchy, order);
                        Assert.That(words.text, Is.EqualTo(ShopHud.Request(day)));
                        Assert.That(words.text, Does.Contain(recipe.Name));
                        Assert.That(words.text, Is.EqualTo(count > 1 ? $"{recipe.Name} {count}개" : recipe.Name + " 주세요"));
                        // The reviewed picture itself, whole and untinted.
                        Assert.That(loaf.gameObject.activeInHierarchy, order);
                        Assert.That(loaf.sprite, Is.SameAs(art.orders[i]), order);
                        Assert.That(loaf.preserveAspect && loaf.type == Image.Type.Simple && loaf.color == Color.white, order);

                        var bubble = Bounds(ticket);
                        var ink = Bounds(words);
                        var frame = Bounds(loaf);
                        var box = PaperBox.Drawn(loaf,frame);
                        // The bubble keeps its height (the oven gauge is just above it) and is whole inside
                        // the safe area.
                        Assert.That(bubble.height * ShopHud.BubbleWidth, Is.EqualTo(bubble.width * ShopHud.BubbleHeight).Within(.05f), order);
                        Assert.That(Within(bubble,safe), order + " " + bubble);
                        Assert.That(Within(box,frame) && Within(frame,bubble) && Within(ink,bubble), order);
                        Assert.That(PaperBox.Overlap(frame,ink), Is.False, order);
                        Assert.That(frame.xMax, Is.LessThanOrEqualTo(ink.xMin + Acceptance.SharedEdgePixels), order);
                        Assert.That(box.center.x, Is.EqualTo(frame.center.x).Within(.01f), order);
                        Assert.That(box.center.y, Is.EqualTo(frame.center.y).Within(.01f), order);
                        Assert.That(box.width / box.height, Is.EqualTo(art.orders[i].rect.width / art.orders[i].rect.height).Within(.001f), order);
                        // On the paper itself: inside the stitches and left of the end with the paw badge.
                        foreach (var part in new[] { frame, ink })
                        {
                            var under = PaperBox.Under(sheet,Rect.MinMaxRect(
                                (part.xMin - bubble.xMin) / bubble.width,(part.yMin - bubble.yMin) / bubble.height,
                                (part.xMax - bubble.xMin) / bubble.width,(part.yMax - bubble.yMin) / bubble.height));
                            Assert.That(under.xMin, Is.GreaterThanOrEqualTo(StitchLeft), order);
                            Assert.That(under.yMin, Is.GreaterThanOrEqualTo(StitchBottom), order);
                            Assert.That(under.yMax, Is.LessThanOrEqualTo(StitchTop), order);
                            Assert.That(under.xMax, Is.LessThanOrEqualTo(badge + .001f), order);
                        }
                        // Large enough to read as a bread, and the lettering keeps its contrast on the paper
                        // that is really under it.
                        Assert.That(Acceptance.FitsOrderPicture(box.width,box.height,height), Is.True, $"{order} {box.width}x{box.height}");
                        least = Mathf.Min(least,Mathf.Min(box.width,box.height));
                        paper.Check(words,sheet);
                    }
                    Assert.That(least * Acceptance.ReferenceHeight / height, Is.GreaterThanOrEqualTo(Acceptance.MinOrderPictureShort));

                    // With nobody at the counter there is no bubble.
                    var idle = new OvenDay();
                    idle.Advance(OvenDay.RoundMs);
                    hud.Display(idle,view,0);
                    Assert.That(ticket.gameObject.activeInHierarchy, Is.False);
                }
                paper.Report();
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
