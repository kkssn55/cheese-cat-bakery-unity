#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        internal Func<double> InputClock { set => contact.TestClock=value; }
        internal string ActivePage => page.ToString();
        internal Texture2D PhotoPrint => print;
        internal float FirstFrameDrop(Transform target) =>
            sheet && target.IsChildOf(sheet.transform) ? PaperTravel*Safe.lossyScale.y : 0;

        internal void InspectBusiness(ShopRun fixture)
        {
            run=fixture;
            offset=0;
            MainStore(false);
        }
    }

    // Use the same UI hit test in the Linux player and the simulator review.
    public sealed partial class WorkshopEntry
    {
        static void Need(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        static Rect BoundsOf(Component c)
        {
            var v = new Vector3[4];
            ((RectTransform)c.transform).GetWorldCorners(v);
            return Rect.MinMaxRect(v[0].x,v[0].y,v[2].x,v[2].y);
        }

        float minTouch = float.PositiveInfinity, minText1080 = float.PositiveInfinity;
        float edgeLeft = float.PositiveInfinity, edgeRight = float.NegativeInfinity;

        void CheckVisibleHud(float density)
        {
            density=Mathf.Max(density,hud.PixelDensity);
            var rects=new List<(Rect box,string name,Transform target)>();
            var interior=BoundsOf(hud.Safe);
            float scale=hud.Safe.lossyScale.x;
            int overlaps = 0;
            float guide = ShopHud.EdgeGuide(density);
            var balance=hud.StreetOpen && !hud.Strolling ? hud.Safe.Find("Village/Village balance") : null;
            if (hud.StreetOpen && !hud.Strolling) Need(balance,"No village balance");
            foreach (var button in hud.Safe.GetComponentsInChildren<Selectable>())
            {
                var r = BoundsOf(button);
                if (balance)
                {
                    var sign=BoundsOf(balance);
                    float clear=art.theme.gap*scale;
                    Need(r.xMin>=sign.xMax+clear || r.yMax<=sign.yMin-clear,
                        "Village balance touches "+button.name);
                }
                float target = Mathf.Min(r.width,r.height);
                minTouch = Mathf.Min(minTouch,target);
                Need(target+.01f>=art.theme.touch*density,$"Small target {button.name} {target:F2}");
                Need(r.xMin >= Safe.xMin && r.xMax <= Safe.xMax && r.yMin >= Safe.yMin && r.yMax <= Safe.yMax,
                    "Unsafe target " + button.name);
                Need(r.xMin >= guide && r.xMax <= Screen.width-guide, $"Target past the {guide}pt edge guide {button.name} {r}");
                edgeLeft = Mathf.Min(edgeLeft,r.xMin);
                edgeRight = Mathf.Max(edgeRight,r.xMax);
                Need(r.xMin>=interior.xMin-.1f && r.yMin>=interior.yMin-.1f &&
                    r.xMax<=interior.xMax+.1f && r.yMax<=interior.yMax+.1f,
                    $"Margin missing on {button.name} {r} vs {interior}");
                // The rest of the transition stays between these two endpoints.
                Need(r.yMin-hud.FirstFrameDrop(button.transform)>=interior.yMin-.1f,
                    $"First frame outside margin on {button.name}");
                foreach (var other in rects)
                {
                    if (other.box.Overlaps(r)) overlaps++;
                    float gap=Mathf.Max(0,Mathf.Max(r.xMin-other.box.xMax,other.box.xMin-r.xMax),
                        Mathf.Max(r.yMin-other.box.yMax,other.box.yMin-r.yMax));
                    Need(gap+.1f>=art.theme.gap*scale,
                        $"Gap {other.name} {button.name} = {gap:F2}px {other.box} vs {r}");
                }
                rects.Add((r,button.name,button.transform));
            }
            Need(rects.Count > 0 && overlaps <= Acceptance.MaxLayoutViolations,"Overlapping controls");
            foreach (var t in hud.Safe.GetComponentsInChildren<Text>())
            {
                var box = BoundsOf(t);
                var gen = t.cachedTextGenerator;
                // A valid text box may still be hidden by another button. Use
                // actual glyph bounds, not the typically much larger text area.
                if (t.enabled && !string.IsNullOrEmpty(t.text))
                    foreach (var touch in rects)
                    {
                        if (!touch.box.Overlaps(box) || t.transform.IsChildOf(touch.target)) continue;
                        var vertices=gen.verts;
                        for (int i=0;i+3<vertices.Count;i+=4)
                        {
                            var p=t.transform.TransformPoint(vertices[i].position/t.pixelsPerUnit);
                            var q=t.transform.TransformPoint(vertices[i+2].position/t.pixelsPerUnit);
                            float w=Mathf.Min(touch.box.xMax,Mathf.Max(p.x,q.x))-Mathf.Max(touch.box.xMin,Mathf.Min(p.x,q.x));
                            float h=Mathf.Min(touch.box.yMax,Mathf.Max(p.y,q.y))-Mathf.Max(touch.box.yMin,Mathf.Min(p.y,q.y));
                            if (w<=1 || h<=1) continue;
                            Need(false,"Text under "+touch.name+" on "+hud.ActivePage+": "+t.text);
                            break;
                        }
                    }
                Need(box.xMin >= Safe.xMin && box.xMax <= Safe.xMax && box.yMin >= Safe.yMin && box.yMax <= Safe.yMax,
                    "Text outside safe area " + t.transform.parent.name);
                Need(box.xMin >= guide && box.xMax <= Screen.width-guide, $"Text past the {guide}pt edge guide {t.transform.parent.name}");
                Need(gen.characterCountVisible >= t.text.Count(x => x != '\n') &&
                    gen.lineCount <= t.text.Count(x => x == '\n')+1, "Text cut off or wrapped " + t.transform.parent.name + " " + t.text + " " + box + " " + gen.characterCountVisible + "/" + t.text.Length);
                int size=t.resizeTextForBestFit ? gen.fontSizeUsedForBestFit : Mathf.RoundToInt(t.fontSize*t.pixelsPerUnit);
                // TextGenerator reports the raster before the button moves.
                // Check the actual letters, including the press and any parent scale.
                float reference = size/scale * (t.transform.lossyScale.y/scale);
                if (t is BakeryText printed)
                {
                    float points=reference*scale/hud.PixelDensity;
                    Need(points+.0001f>=printed.MinimumPoints,
                        $"Small text on {t.transform.parent.name} {points:F2}pt < {printed.MinimumPoints}pt {t.text}");
                }
                minText1080 = Mathf.Min(minText1080,reference);
                Need(reference+.0001f>=art.theme.minimum,
                    $"Small text {t.transform.parent.name} {size}px ({reference:F2}px at 1080p) {t.text}");
            }
        }

        static double Relative(Color32 c)
        {
            double Linear(byte n)
            {
                double v=n/255.0;
                return v<=.04045 ? v/12.92 : Math.Pow((v+.055)/1.055,2.4);
            }
            return .2126*Linear(c.r)+.7152*Linear(c.g)+.0722*Linear(c.b);
        }

        // The label rectangle on a pill includes its transparent corners.
        // A moving ear or a fence behind them isn't under the letters. Read the
        // final quads after Jua tracking, tabular alignment and press scaling.
        static Rect[] PrintedQuads(Text label)
        {
            if (string.IsNullOrEmpty(label.text)) return Array.Empty<Rect>();
            var mesh=label.canvasRenderer.GetMesh();
            Need(mesh && mesh.vertexCount>0 && mesh.vertexCount%4==0,"Missing text mesh "+label.text);
            var vertices=mesh.vertices;
            var boxes=new Rect[vertices.Length/4];
            for (int i=0;i<vertices.Length;i+=4)
            {
                var p=label.transform.TransformPoint(vertices[i]);
                var q=label.transform.TransformPoint(vertices[i+2]);
                boxes[i/4]=Rect.MinMaxRect(Mathf.Min(p.x,q.x),Mathf.Min(p.y,q.y),
                    Mathf.Max(p.x,q.x),Mathf.Max(p.y,q.y));
            }
            return boxes;
        }

        static (Text label,Rect[] glyphs)[] LiftInk(Transform root)
        {
            var marked=root.GetComponentsInChildren<Text>().Where(t=>t.enabled)
                .Select(t=>(label:t,glyphs:PrintedQuads(t))).ToArray();
            foreach (var mark in marked) mark.label.enabled=false;
            return marked;
        }

        // Compare the pixels in every glyph against the same view without type.
        // Outside the glyphs, changes to the scenery cannot bias this result.
        static double TextContrast((Text label,Rect[] glyphs)[] letters,Color32[] printed,Color32[] desk,string inkPage,out string at)
        {
            double lowest=double.PositiveInfinity;
            at="";
            foreach (var pair in letters) pair.label.enabled=true;
            foreach (var (label,glyphs) in letters)
            {
                if (label.text.Length==0) continue;
                double front=Relative(label.color);
                var group=label.GetComponentInParent<CanvasGroup>();
                double alpha=label.color.a*(group ? group.alpha : 1);
                int changed=0;
                foreach (var box in glyphs)
                {
                    if (box.width==0 || box.height==0) continue;
                    Need(box.xMin>=0 && box.xMax<=Screen.width && box.yMin>=0 && box.yMax<=Screen.height,
                        "Glyph off screen "+inkPage+" "+label.text);
                    for (int y=Mathf.FloorToInt(box.yMin);y<Mathf.CeilToInt(box.yMax);y++)
                    for (int x=Mathf.FloorToInt(box.xMin);x<Mathf.CeilToInt(box.xMax);x++)
                    {
                        int i=y*Screen.width+x;
                        var p=printed[i];
                        var b=desk[i];
                        if (Math.Abs(p.r-b.r)+Math.Abs(p.g-b.g)+Math.Abs(p.b-b.b)<32) continue;
                        changed++;
                        double back=Relative(b);
                        double ink=front*alpha+back*(1-alpha);
                        double ratio=(Math.Max(ink,back)+.05)/(Math.Min(ink,back)+.05);
                        if (ratio<lowest) { lowest=ratio; at=label.text+" at "+x+","+y; }
                    }
                }
                Need(changed>0,"Invisible text "+label.text+" on "+inkPage);
            }
            Need(!double.IsInfinity(lowest) && Acceptance.Readable(lowest),$"Text contrast {inkPage} {at} {lowest:F3}");
            return lowest;
        }

        readonly List<double> presses=new List<double>();
        void ReportPresses()
        {
            presses.Sort();
            if (presses.Count==0) return;
            Debug.Log($"Bakery presses {Screen.width} count={presses.Count} p95={presses[(presses.Count-1)*95/100]:F3}ms peak={presses[presses.Count-1]:F3}ms");
        }
        // Go through the same dispatch route as the touch module. Even a
        // queued click after the original control regains focus must do nothing.
        void OtherFinger(string id,int pointer=21)
        {
            var key=hud.Safe.GetComponentsInChildren<PaperButton>().Single(b=>b.name==id);
            var second=new PointerEventData(EventSystem.current)
                { pointerId=pointer,position=BoundsOf(key).center,eligibleForClick=true };
            ExecuteEvents.Execute(key.gameObject,second,ExecuteEvents.pointerDownHandler);
            Need(!second.eligibleForClick && !key.GetComponent<PaperSurface>().Pressed,
                "A second control took the active finger: "+id);
            ExecuteEvents.Execute(key.gameObject,second,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(key.gameObject,second,ExecuteEvents.pointerClickHandler);
        }

        // The review drives several different purchases in one frame.
        // Supply explicit tap intervals even on a very fast renderer.
        double pointerTime;

        void Click(Button button,Vector2? at=null,double elapsedSeconds=.65,float? hold=null)
        {
            pointerTime+=elapsedSeconds;
            hud.InputClock=()=>pointerTime;
            Canvas.ForceUpdateCanvases();
            var point = at ?? BoundsOf(button).center;
            Need(button.isActiveAndEnabled && button.IsInteractable(), "Inactive control " + button.name);
            var click = new PointerEventData(EventSystem.current) { position = point };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click,hits);
            Need(hits.Count > 0 && hits[0].gameObject == button.gameObject, "Covered control " + button.name + " by " +
                (hits.Count > 0 ? hits[0].gameObject.name : "nothing") + " in " + day.Phase);
            var paper=button.GetComponent<PaperSurface>();
            var hitBox=BoundsOf(button);
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            ExecuteEvents.Execute(button.gameObject,click,ExecuteEvents.pointerDownHandler);
            double elapsed=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-start)/System.Diagnostics.Stopwatch.Frequency;
            presses.Add(elapsed);
            Need(paper && paper.Pressed && Mathf.Approximately(paper.Face.localScale.x,art.theme.pressScale) &&
                BoundsOf(button)==hitBox,"Press changed hit area or no feedback on "+button.name);
            if (hold.HasValue) ((PaperButton)button).Release(click,hold.Value);
            else ExecuteEvents.Execute(button.gameObject,click,ExecuteEvents.pointerUpHandler);
            Need(!paper.Pressed && paper.Face.localScale==Vector3.one,"Stuck button "+button.name);
            ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler);
        }

        void HoldTray()
        {
            var key=hud.Safe.Find("Storefront/Recipes").GetComponent<PantryButton>();
            Click(key,hold:PantryButton.HoldSeconds);
            if (managing) TickBakery(0);
            Need(hud.ActivePage=="Portions","Holding the tray did not open the quantity page");
        }

        void ShopClick(string id)
        {
            var target=hud.Safe.GetComponentsInChildren<Button>().SingleOrDefault(button=>button.name==id);
            Need(target, "Missing bakery button "+id);
            Click(target);
            if (managing) TickBakery(0);
        }
    }
}
#endif
