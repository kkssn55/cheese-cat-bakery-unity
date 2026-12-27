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
            var rects = new List<Rect>();
            int overlaps = 0;
            float guide = ShopHud.EdgeGuide(Screen.dpi/160);
            foreach (var button in hud.Safe.GetComponentsInChildren<Selectable>())
            {
                var r = BoundsOf(button);
                float target = Mathf.Min(r.width,r.height);
                minTouch = Mathf.Min(minTouch,target);
                Need(Acceptance.FitsTouch(target,density), $"Small target {button.name} {target:F2}");
                Need(r.xMin >= Safe.xMin && r.xMax <= Safe.xMax && r.yMin >= Safe.yMin && r.yMax <= Safe.yMax,
                    "Unsafe target " + button.name);
                Need(r.xMin >= guide && r.xMax <= Screen.width-guide, $"Target past the {guide}pt edge guide {button.name} {r}");
                edgeLeft = Mathf.Min(edgeLeft,r.xMin);
                edgeRight = Mathf.Max(edgeRight,r.xMax);
                overlaps += rects.Count(other => other.Overlaps(r));
                rects.Add(r);
            }
            Need(rects.Count > 0 && overlaps <= Acceptance.MaxLayoutViolations,"Overlapping controls");
            foreach (var t in hud.Safe.GetComponentsInChildren<Text>())
            {
                var box = BoundsOf(t);
                var gen = t.cachedTextGenerator;
                Need(box.xMin >= Safe.xMin && box.xMax <= Safe.xMax && box.yMin >= Safe.yMin && box.yMax <= Safe.yMax,
                    "Text outside safe area " + t.transform.parent.name);
                Need(box.xMin >= guide && box.xMax <= Screen.width-guide, $"Text past the {guide}pt edge guide {t.transform.parent.name}");
                Need(gen.characterCountVisible >= t.text.Count(x => x != '\n') &&
                    gen.lineCount <= t.text.Count(x => x == '\n')+1, "Text cut off or wrapped " + t.transform.parent.name);
                int size = gen.fontSizeUsedForBestFit;
                float reference = (float)size * Acceptance.ReferenceHeight / Screen.height;
                minText1080 = Mathf.Min(minText1080,reference);
                Need(Acceptance.FitsText(size,Screen.height),
                    $"Small text {t.transform.parent.name} {size}px ({reference:F2}px at 1080p)");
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

        // Read the actual paper behind each glyph on a second frame with the same
        // time and camera. The anti-aliased edge is not the intended foreground colour.
        static double TextContrast(Text[] letters,Color32[] printed,Color32[] desk,string inkPage,out string at)
        {
            double lowest=double.PositiveInfinity;
            at="";
            foreach (var label in letters)
            {
                label.enabled=true;
                if (label.text.Length==0) continue;
                var box=BoundsOf(label);
                double front=Relative(label.color);
                int changed=0;
                for (int y=Mathf.FloorToInt(box.yMin);y<Mathf.CeilToInt(box.yMax);y++)
                for (int x=Mathf.FloorToInt(box.xMin);x<Mathf.CeilToInt(box.xMax);x++)
                {
                    int i=y*Screen.width+x;
                    var p=printed[i];
                    var b=desk[i];
                    if (Math.Abs(p.r-b.r)+Math.Abs(p.g-b.g)+Math.Abs(p.b-b.b)<32) continue;
                    changed++;
                    double back=Relative(b);
                    double ratio=(Math.Max(front,back)+.05)/(Math.Min(front,back)+.05);
                    if (ratio<lowest) { lowest=ratio; at=label.text+" at "+x+","+y; }
                }
                Need(changed>0,"Invisible text "+label.text+" on "+inkPage);
            }
            Need(!double.IsInfinity(lowest) && Acceptance.Readable(lowest),$"Text contrast {inkPage} {at} {lowest:F3}");
            return lowest;
        }

        void Click(Button button)
        {
            var point = BoundsOf(button).center;
            Need(button.isActiveAndEnabled && button.IsInteractable(), "Inactive control " + button.name);
            var click = new PointerEventData(EventSystem.current) { position = point };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click,hits);
            Need(hits.Count > 0 && hits[0].gameObject == button.gameObject, "Covered control " + button.name + " by " +
                (hits.Count > 0 ? hits[0].gameObject.name : "nothing") + " in " + day.Phase);
            ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler);
        }

        void ShopClick(string id)
        {
            Canvas.ForceUpdateCanvases();
            var target=hud.Safe.GetComponentsInChildren<Button>().SingleOrDefault(button=>button.name==id);
            Need(target, "Missing bakery button "+id);
            Click(target);
            if (managing) TickBakery(0);
        }
    }
}
#endif
