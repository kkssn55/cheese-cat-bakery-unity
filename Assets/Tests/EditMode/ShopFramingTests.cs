using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    // Issue #4 section 8, cropping at the top edge. The standard is the props: every prop of the shop
    // is whole inside the safe area, on every side, from the first screen to the open shop, at both
    // check sizes. The shell of the room (walls, chimney, window and door frames, lamp cords) is
    // taller than any phone's window and runs on past the top edge; it is not a prop.
    public sealed class ShopFramingTests
    {
        // The props that are part of the room model. The six furniture models are separate files.
        static readonly string[] RoomProps = { "BackDresser", "KneadingTable", "MarketBasket", "Service", "Saffron" };

        [TestCase(1334,750,0,0,0,326f/160)]
        [TestCase(2360,1640,0,40,20,2)]
        [TestCase(2340,1080,150,63,0,3)]
        [TestCase(1920,1080,0,0,0,1)]
        [TestCase(640,360,44,21,0,1)]
        public void AllThreePlacesClearTheSameEdgeGuideAsTheirCards(int width,int height,
            int cutout,int bottom,int top,float density)
        {
            var parent=new GameObject("Queue framing");
            var eye=new GameObject("Queue camera");
            var camera=eye.AddComponent<Camera>();
            camera.enabled=false;
            try
            {
                using (var view=new BakehouseView(WorkshopArt.Load(),parent.transform,camera))
                {
                    var safe=new Rect(cutout,bottom,width-2*cutout,height-top-bottom);
                    view.Frame(1,safe,width,height,density);
                    float pixels=height/(2*camera.orthographicSize);
                    for (int place=0;place<WaitingLine.Places;place++)
                    for (int side=-1;side<=1;side+=2)
                    for (int end=-1;end<=1;end+=2)
                    {
                        var corner=BakehouseView.World(WaitingLine.PlaceX[place]+side*WaitingLine.Reach,
                            WaitingLine.Top,WaitingLine.PlaceZ[place]+end*WaitingLine.Reach);
                        float x=width*.5f+camera.transform.InverseTransformPoint(corner).x*pixels;
                        Assert.That(Mathf.Min(x,width-x),Is.GreaterThanOrEqualTo(ShopHud.EdgeGuide(density)),
                            $"Guest {place} at {width}x{height}");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(eye);
            }
        }

        [TestCase(Acceptance.CompactWidth, Acceptance.CompactHeight, Acceptance.CompactCutout)]
        [TestCase(Acceptance.WideWidth, Acceptance.WideHeight, Acceptance.WideCutout)]
        public void EveryPropIsWholeInsideTheSafeAreaFromWelcomeToOpen(int width, int height, int cutout)
        {
            var parent = new GameObject("Framing review");
            // The camera stands beside the room, as in the game: Frame moves it, and the room stays.
            var eye = new GameObject("Framing camera");
            var camera = eye.AddComponent<Camera>();
            camera.enabled = false;
            var art = WorkshopArt.Load();
            try
            {
                using (var view = new BakehouseView(art, parent.transform, camera))
                {
                    // The player check's safe area: a cutout on both sides and the home bar below.
                    var safe = new Rect(cutout,Acceptance.BottomInset,width-2*cutout,height-Acceptance.BottomInset);
                    var placed = view.Root.GetComponentsInChildren<MeshFilter>();
                    var room = art.shop.GetComponentsInChildren<MeshFilter>(true);
                    var meshes = art.furniture.Select(f => f.GetComponentInChildren<MeshFilter>().sharedMesh)
                        .Concat(RoomProps.Select(name => room.Single(p => p.name == name).sharedMesh)).ToArray();
                    Assert.That(meshes.Length, Is.EqualTo(11));
                    var props = meshes.Select(mesh => placed.Single(p => p.sharedMesh == mesh)).ToArray();
                    // The camera moves from the welcome framing to the shop framing as the shop opens.
                    for (int step = 0; step <= 8; step++)
                    {
                        view.Frame(step / 8f,safe,width,height);
                        float pixels = height / (2 * camera.orthographicSize);
                        foreach (var prop in props)
                        {
                            float left = float.PositiveInfinity, right = left, top = left, bottom = left;
                            bool behind = false;
                            // Every vertex, not the corners of a box around them.
                            foreach (var v in prop.sharedMesh.vertices)
                            {
                                var seen = camera.transform.InverseTransformPoint(prop.transform.TransformPoint(v));
                                float x = width * .5f + seen.x * pixels, y = height * .5f + seen.y * pixels;
                                behind |= seen.z <= camera.nearClipPlane;
                                left = Mathf.Min(left,x - safe.xMin);
                                right = Mathf.Min(right,safe.xMax - x);
                                bottom = Mathf.Min(bottom,y - safe.yMin);
                                top = Mathf.Min(top,safe.yMax - y);
                            }
                            Assert.That(behind, Is.False, prop.name + " behind the camera");
                            Assert.That(Mathf.Min(Mathf.Min(left,right),Mathf.Min(top,bottom)), Is.GreaterThanOrEqualTo(0),
                                $"{prop.name} is cropped at {width}x{height} opening {step}/8: " +
                                $"left {left:F1} right {right:F1} top {top:F1} bottom {bottom:F1}");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(parent);
                Object.DestroyImmediate(eye);
            }
        }
    }
}
