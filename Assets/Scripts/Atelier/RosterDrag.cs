using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // A portrait remains a button for taps and keyboard navigation. A drag commits
    // only onto one of the live duty buttons and never also produces a click.
    public sealed class RosterDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Image picture;
        internal Button[] targets;
        internal Action<Duty> assign;
        internal Action<Duty> preview;
        internal Rect safe;
        internal RosterDrag[] peers;
        internal bool Dragging => finger.HasValue;
        internal bool Over(Duty duty) => destination==(int)duty-1;
        RectTransform plane;
        Vector2 home;
        int? finger;
        int destination=-1;
        Pigment previousFill;
        bool previousChoice;

        public void OnBeginDrag(PointerEventData e)
        {
            var key=GetComponent<PaperButton>();
            if (e.button!=PointerEventData.InputButton.Left || finger.HasValue ||
                !key.IsInteractable() || !key.Owns(e.pointerId)) return;
            e.eligibleForClick=false;
            foreach (var drag in peers) if (drag && drag.Dragging) return;
            finger=e.pointerId;
            home=picture.rectTransform.anchoredPosition;
            plane=(RectTransform)picture.transform.parent;
            picture.transform.SetParent(plane.GetComponentInParent<Canvas>().transform,true);
            picture.transform.SetAsLastSibling();
            var alpha=picture.GetComponent<CanvasGroup>();
            if (!alpha) alpha=picture.gameObject.AddComponent<CanvasGroup>();
            alpha.alpha=.75f;
            alpha.blocksRaycasts=false;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (finger!=e.pointerId) return;
            int hit=-1;
            for (int i=0;i<targets.Length;i++)
                if (targets[i].IsInteractable() && RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)targets[i].transform,e.position,e.pressEventCamera)) hit=i;
            if (hit>=0)
            {
                var box=(RectTransform)targets[hit].transform;
                picture.transform.position=box.TransformPoint(new Vector3(-.326f*box.rect.width,0));
            }
            else
            {
                Vector2 extent=picture.rectTransform.rect.size*(picture.canvas.scaleFactor*.51f);
                var cutout=safe;
                Vector2 pos=e.position;
                pos.x=Mathf.Clamp(pos.x,cutout.xMin+extent.x,cutout.xMax-extent.x);
                pos.y=Mathf.Clamp(pos.y,cutout.yMin+extent.y,cutout.yMax-extent.y);
                picture.transform.position=pos;
            }
            if (hit==destination) return;
            Highlight(false);
            destination=hit;
            Highlight(true);
            preview((Duty)(hit+1));
        }

        void Highlight(bool on)
        {
            if (destination<0 || !targets[destination]) return;
            var paper=targets[destination].GetComponent<PaperSurface>();
            if (on)
            {
                previousFill=paper.fill;
                previousChoice=paper.Chosen;
                paper.Paint(Pigment.Mint500,true);
            }
            else paper.Paint(previousFill,previousChoice);
        }

        void ResetPortrait()
        {
            if (!finger.HasValue) return;
            Highlight(false);
            destination=-1;
            finger=null;
            preview(Duty.Automatic);
            if (!picture) return;
            if (!plane) { Destroy(picture.gameObject); return; }
            picture.transform.SetParent(plane,false);
            picture.rectTransform.anchoredPosition=home;
            var alpha=picture.GetComponent<CanvasGroup>();
            if (alpha) alpha.alpha=1;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (finger!=e.pointerId) return;
            for (int i=0;i<Input.touchCount;i++)
            {
                var touch=Input.GetTouch(i);
                if (touch.fingerId==finger && touch.phase==TouchPhase.Canceled) { ResetPortrait(); return; }
            }
            OnDrag(e);
            int selected=destination;
            ResetPortrait();
            if (selected>=0) assign((Duty)(selected+1));
        }

        internal void StopDrag() => ResetPortrait();
        void OnDisable() => ResetPortrait();
    }
}
