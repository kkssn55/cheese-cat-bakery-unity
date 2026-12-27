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
