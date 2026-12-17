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
                    var hud = new ShopHud(parent.transform, art, () => { }, () => { });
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
                    for (int n = 0; n < OvenDay.Orders; n++)
                    {
                        hud.Display(day,view,0);
                        Check();
                        Assert.That(day.Use(Station.Board));
                        day.Advance(OvenDay.KneadMs);
                        Assert.That(day.Use(Station.Hearth));
                        day.Advance(day.BakeMs);
                        hud.Display(day,view,0);
                        Check();
                        Assert.That(hud.Safe.GetComponentsInChildren<Text>().Count(
                            label => label.text == day.Ticket.Grade + " 완성"), Is.EqualTo(1));
                        Assert.That(day.Use(Station.Hearth));
                        Assert.That(day.Use(Station.Counter));
                        day.Advance(OvenDay.ServeMs+OvenDay.CheerMs);
                    }
                    hud.Display(day,view,0);
                    Check();
                    Assert.That(hud.Tomorrow.gameObject.activeInHierarchy);
                    paper.Report();
                }
            }
            finally { Object.DestroyImmediate(parent); }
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
