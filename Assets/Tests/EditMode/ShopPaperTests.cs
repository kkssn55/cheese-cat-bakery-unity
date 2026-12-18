using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    public sealed class ShopPaperTests
    {
        [Test]
        public void CaptionsStayOnOpaquePaperWithPressedAndDisabledColours()
        {
            var parent = new GameObject("HUD review");
            var camera = parent.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            var paper = new PaperContrast();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    var day = new OvenDay();
                    using var hud = new ShopHud(parent.transform, art, () => { }, () => { });
                    hud.Connect(() => { }, () => { }, () => { });
                    hud.Fit(new Rect(0,0,Acceptance.CompactWidth, Acceptance.CompactHeight),
                        Acceptance.CompactWidth, Acceptance.CompactHeight,1);
                    hud.SoundLabel(true);
                    void Check()
                    {
                        Canvas.ForceUpdateCanvases();
                        var labels = hud.Safe.GetComponentsInChildren<Text>();
                        Assert.That(labels, Is.Not.Empty);
                        foreach (var t in labels)
                        {
                            Assert.That(t.text, Is.Not.Empty);
                            var under = t.transform.parent.GetComponent<Image>();
                            Assert.That(under, Is.Not.Null, t.name);
                            paper.Check(t,under);
                        }
                    }
                    Check();
                    paper.Check(art.down,Rect.MinMaxRect(.18f,.18f,.82f,.52f),ShopHud.Ink,Color.white);
                    hud.Show(true);
                    var meter = hud.Safe.Find("Shift/Oven timer");
                    var heat = meter.Find("Heat").GetComponent<Image>();
                    var band = meter.Find("Perfect interval").GetComponent<RawImage>();
                    var shade = hud.Safe.parent.Find("Receipt shade").GetComponent<Image>();
                    Assert.That(meter.GetComponent<Image>().sprite, Is.SameAs(art.bar));
                    const string paperPath = "Assets/Art/Interface/interface/";
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(art.bar.texture), Is.EqualTo(paperPath+"oven_track.png"));
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(art.fill.texture), Is.EqualTo(paperPath+"oven_fill.png"));
                    var remainder = meter.Find("Remainder").GetComponent<RawImage>();
                    Assert.That(remainder.texture, Is.SameAs(art.remainder.texture));
                    Assert.That(band.texture, Is.SameAs(art.perfect.texture));
                    Assert.That(shade.sprite, Is.SameAs(art.receiptPaper));
                    Assert.That(shade.raycastTarget, Is.True);
                    foreach (var segment in new[] { remainder, band })
                    {
                        Assert.That(segment.texture.width, Is.EqualTo(art.bar.texture.width), segment.name);
                        Assert.That(segment.texture.height, Is.EqualTo(art.bar.texture.height), segment.name);
                        Assert.That(segment.uvRect, Is.EqualTo(new Rect(.38f,.195f,.434f,.43f)), segment.name);
                        Assert.That(segment.color, Is.EqualTo(Color.white), segment.name);
                        Assert.That(segment.raycastTarget, Is.False, segment.name);
                    }
                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<Image>(true))
                        Assert.That(image.sprite, Is.Not.Null, image.name);
                    foreach (var image in hud.Safe.parent.GetComponentsInChildren<RawImage>(true))
                        Assert.That(image.texture, Is.Not.Null, image.name);
                    Assert.That(heat.sprite.texture, Is.SameAs(art.fill.texture));
                    Assert.That(heat.type, Is.EqualTo(Image.Type.Filled));
                    Assert.That(heat.fillMethod, Is.EqualTo(Image.FillMethod.Horizontal));
                    var stamp = hud.Safe.Find("Shift/Goal").GetComponent<Image>();
                    void CheckStep(string action)
                    {
                        hud.Display(day,view,0);
                        Check();
                        Assert.That(shade.gameObject.activeInHierarchy, Is.EqualTo(day.Closed));
                        Assert.That(meter.gameObject.activeInHierarchy, Is.EqualTo(day.Phase == Service.Baking));
                        Assert.That(hud.Action.gameObject.activeInHierarchy, Is.EqualTo(action.Length > 0));
                        Assert.That(hud.Action.GetComponentInChildren<Text>(true).text, Is.EqualTo(action));
                        if (day.CanFan || day.Phase == Service.Baked)
                        {
                            Assert.That(hud.Action.image.rectTransform.anchorMin.x, Is.EqualTo(.5f));
                            Assert.That(hud.Action.image.rectTransform.anchoredPosition.x, Is.Zero);
                        }
                        if (day.Phase != Service.Baking) return;
                        Assert.That(heat.fillAmount, Is.EqualTo((float)day.Elapsed/day.BakeMs).Within(.0001f));
                        Assert.That(meter.GetComponentInChildren<Text>().text,
                            Is.EqualTo(Mathf.CeilToInt(day.RemainingMs/1000f)+"초"));
                    }
                    for (int n = 0; n < OvenDay.Orders; n++)
                    {
                        CheckStep("반죽하기");
                        Assert.That(day.Use(Station.Board));
                        CheckStep("");
                        day.Advance(OvenDay.KneadMs);
                        CheckStep("오븐에 쏙");
                        Assert.That(day.Use(Station.Hearth));
                        CheckStep("");
                        day.Advance(730);
                        CheckStep("");
                        day.Advance(OvenDay.FanGapMs-730);
                        CheckStep("부채질");
                        Assert.That(day.Use(Station.Hearth));
                        CheckStep("");
                        day.Advance(day.RemainingMs-501);
                        CheckStep("부채질");
                        Assert.That(heat.color.g, Is.GreaterThan(.7f));
                        Assert.That(heat.color.b, Is.LessThan(.4f));
                        day.Advance(1);
                        CheckStep("부채질");
                        Assert.That(heat.color.r, Is.GreaterThan(.8f));
                        Assert.That(heat.color.g, Is.LessThan(.4f));
                        day.Advance(499);
                        CheckStep("부채질");
                        day.Advance(1);
                        CheckStep("빵 꺼내기");
                        Assert.That(hud.Safe.GetComponentsInChildren<Text>().Count(
                            label => label.text == day.Ticket.Grade + " 완성"), Is.EqualTo(1));
                        Assert.That(hud.Action.image.sprite, Is.SameAs(art.mint));
                        day.Advance(1499);
                        CheckStep("빵 꺼내기");
                        Assert.That(stamp.color, Is.EqualTo(Color.white));
                        day.Advance(1);
                        CheckStep("빵 꺼내기");
                        Assert.That(stamp.color.g, Is.LessThan(.4f));
                        var tint = hud.Action.image.color;
                        Assert.That(tint.r, Is.GreaterThan(tint.g));
                        paper.Check(art.honey,Rect.MinMaxRect(.24f,.23f,.89f,.74f),ShopHud.Ink,
                            tint * hud.Action.colors.pressedColor);
                        Assert.That(day.Use(Station.Hearth));
                        CheckStep("건네기");
                        Assert.That(stamp.color, Is.EqualTo(Color.white));
                        Assert.That(hud.Action.image.color, Is.EqualTo(Color.white));
                        Assert.That(day.Use(Station.Counter));
                        CheckStep("");
                        day.Advance(OvenDay.ServeMs);
                        CheckStep("");
                        day.Advance(OvenDay.CheerMs);
                    }
                    CheckStep("");
                    Assert.That(hud.Tomorrow.gameObject.activeInHierarchy);
                    Assert.That(shade.color.a, Is.EqualTo(.35f).Within(.001f));
                    Assert.That(shade.transform.GetSiblingIndex(), Is.LessThan(hud.Safe.GetSiblingIndex()));
                    Assert.That(hud.Safe.GetComponentsInChildren<Button>(), Is.EquivalentTo(new[] { hud.Tomorrow }));
                    hud.Show(false);
                    Assert.That(shade.gameObject.activeInHierarchy, Is.False);
                    hud.Show(true);
                    Assert.That(day.Tomorrow());
                    CheckStep("반죽하기");
                    paper.Report();
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void ShiftUsesTheReviewedPaperAndUntintedStitches()
        {
            var art = WorkshopArt.Load();
            void Verify(Sprite sprite, string name, string digest)
            {
                string path = UnityEditor.AssetDatabase.GetAssetPath(sprite.texture);
                Assert.That(path, Is.EqualTo("Assets/Art/Atelier/" + name + ".png"));
                var settings = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
                Assert.That(settings.textureCompression, Is.EqualTo(UnityEditor.TextureImporterCompression.Uncompressed));
                Assert.That(settings.mipmapEnabled, Is.False);
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Bilinear));
                using var sha = System.Security.Cryptography.SHA256.Create();
                string hash = System.BitConverter.ToString(sha.ComputeHash(System.IO.File.ReadAllBytes(path)));
                Assert.That(hash.Replace("-","").ToLowerInvariant(), Is.EqualTo(digest), path);
            }
            Verify(art.remainder, "OvenRemainder", "71676bea01701e896fd861c32b5daab8e104120a9d3d0e9cf9dd8b5ca11432fc");
            Verify(art.perfect, "OvenPerfect", "f078c375dda589a48d6353fbd06cdd30d7de56661860816aef9108e9b2a60ae9");
            Verify(art.receiptPaper, "ReceiptPaper", "f341b0a58e5f7d7065ca0729de18bf193ca133cb4fd1b844eee962bb3c021940");

            // Palette is now baked into the pixels. Check colour and constant chroma
            // throughout the interior, not the RawImage's (white) vertex colour.
            foreach (var sprite in new[] { art.remainder, art.perfect })
            {
                var png = new Texture2D(2,2,TextureFormat.RGBA32,false);
                try
                {
                    string path = UnityEditor.AssetDatabase.GetAssetPath(sprite.texture);
                    Assert.That(png.LoadImage(System.IO.File.ReadAllBytes(path)), Is.True);
                    var pixels = png.GetPixels32();
                    var interior = pixels.Where((p,i) => i%png.width >= 133 && i%png.width < 285 &&
                        i/png.width >= 34 && i/png.width < 75).ToArray();
                    Assert.That(interior, Is.Not.Empty);
                    Assert.That(interior.All(p => p.a == 255), Is.True);
                    Assert.That(interior.Max(p => p.g) - interior.Min(p => p.g), Is.GreaterThan(15));
                    Assert.That(interior.Max(p => p.g-p.r) - interior.Min(p => p.g-p.r), Is.LessThanOrEqualTo(1));
                    Assert.That(interior.Max(p => p.g-p.b) - interior.Min(p => p.g-p.b), Is.LessThanOrEqualTo(1));
                    if (sprite == art.perfect)
                        Assert.That(interior.All(p => p.g > p.r+30 && p.g > p.b+20), Is.True);
                    else
                        Assert.That(interior.All(p => Mathf.Abs(p.r-p.g)<24 && Mathf.Abs(p.g-p.b)<24 && p.r<160), Is.True);
                }
                finally { Object.DestroyImmediate(png); }
            }
        }

        [Test]
        public void JsonCheckpointResumesWithDoughAndMatchingLocation()
        {
            var day = new OvenDay();
            var path = new BakerPath();
            path.Restore(BakerPath.BoardX, BakerPath.BoardZ, -90);
            day.Use(Station.Board);
            day.Advance(OvenDay.KneadMs);
            var json = JsonUtility.ToJson(day.Snapshot(path));
            var resume = new BakerPath();
            var copy = OvenDay.Restore(JsonUtility.FromJson<DaySave>(json),resume);
            Assert.That(copy.Phase, Is.EqualTo(Service.Dough));
            Assert.That(copy.Target, Is.EqualTo(Station.Hearth));
            Assert.That(resume.X, Is.EqualTo(path.X));
            Assert.That(resume.Z, Is.EqualTo(path.Z));
            Assert.That(resume.Yaw, Is.EqualTo(path.Yaw));
        }
    }
}
