using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    [RequireComponent(typeof(PaperSurface))]
    public class PaperButton : Button
    {
        PaperSurface paper;
        int? held;
        bool hinting;
        float start;

        protected override void DoStateTransition(SelectionState state,bool instant)
        {
            // One state machine for keyboard, touch, disabled and hover. No Selectable tint multiplier.
            if (!paper) paper=GetComponent<PaperSurface>();
            if (paper) paper.State(state==SelectionState.Pressed,state==SelectionState.Disabled,
                state==SelectionState.Highlighted && Input.mousePresent && Input.touchCount==0);
        }

        public override void OnPointerDown(PointerEventData e)
        {
            base.OnPointerDown(e);
            if (e.button!=PointerEventData.InputButton.Left || held!=null || !paper ||
                string.IsNullOrEmpty(paper.Hint)) return;
            held=e.pointerId;
            start=Time.unscaledTime;
            if (!IsInteractable()) Explain();
        }

        void Explain()
        {
            hinting=true;
            paper.HintText(paper.Hint);
        }

        void Update()
        {
            if (held.HasValue && !hinting && Time.unscaledTime-start>=.42f) Explain();
        }

        void Clear()
        {
            if (hinting && paper) paper.HintText(null);
            hinting=false;
            held=null;
        }

        public override void OnPointerUp(PointerEventData e)
        {
            if (held==e.pointerId)
            {
                if (hinting) e.eligibleForClick=false;
                Clear();
            }
            base.OnPointerUp(e);
        }

        public override void OnPointerExit(PointerEventData e)
        {
            if (held==e.pointerId) Clear();
            base.OnPointerExit(e);
        }

        protected override void OnDisable()
        {
            Clear();
            if (paper) paper.State(false,false,false);
            base.OnDisable();
        }
    }
}
