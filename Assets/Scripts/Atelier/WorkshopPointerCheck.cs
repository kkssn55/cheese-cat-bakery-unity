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
