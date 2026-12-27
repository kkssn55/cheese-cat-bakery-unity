using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    [RequireComponent(typeof(PaperSurface))]
    public class PaperButton : Button
    {
        PaperSurface paper;
        int? held, released;
        internal System.Action PressSound;
        internal bool RepeatPreview;
        StepRepeat steps;
        bool cancelled;
        bool hinting;
        float start;
        int downFrame, flashed=-1;
        protected float HeldSeconds => Time.unscaledTime-start;

        protected override void DoStateTransition(SelectionState state,bool instant)
        {
            // One state machine for keyboard, touch, disabled and hover. No Selectable tint multiplier.
            if (!paper) paper=GetComponent<PaperSurface>();
            if (paper) paper.State(state==SelectionState.Pressed ||
                flashed==Time.frameCount && state!=SelectionState.Disabled,state==SelectionState.Disabled,
                state==SelectionState.Highlighted && Input.mousePresent && Input.touchCount==0);
        }

        public override void OnPointerDown(PointerEventData e)
        {
            if (e.button!=PointerEventData.InputButton.Left || held.HasValue) return;
            held=e.pointerId;
            steps=default;
            released=null;
            cancelled=false;
            flashed=-1;
            downFrame=Time.frameCount;
            start=Time.unscaledTime;
            base.OnPointerDown(e);
            PressSound?.Invoke();
            if (!IsInteractable() && paper && !string.IsNullOrEmpty(paper.Hint)) Explain();
        }

        void Explain()
        {
            hinting=true;
            paper.HintText(paper.Hint);
        }

        void Update()
        {
            if (flashed>=0 && flashed!=Time.frameCount)
            {
                flashed=-1;
                DoStateTransition(currentSelectionState,true);
            }
            if (RepeatPreview && held.HasValue && !cancelled && !hinting)
            {
                if (Input.touchCount>1) CancelPress();
                else if (IsInteractable() && steps.Tick(HeldSeconds)) onClick.Invoke();
                return;
            }
            if (held.HasValue && !cancelled && !hinting && paper && !string.IsNullOrEmpty(paper.Hint) &&
                Time.unscaledTime-start>=PantryButton.HoldSeconds) Explain();
        }

        void Clear()
        {
            if (hinting && paper) paper.HintText(null);
            hinting=false;
            held=null;
        }

        public override void OnPointerUp(PointerEventData e)
        {
            if (held!=e.pointerId) return;
            if (hinting || cancelled || steps.Repeated) e.eligibleForClick=false;
            else released=e.pointerId;
            Clear();
            base.OnPointerUp(e);
        }

        // A live control can be rebound between pointer-down and pointer-up.
        // Keep ownership until release, but never forward it to the new action.
        internal void CancelPress()
        {
            released=null;
            if (flashed>=0)
            {
                flashed=-1;
                DoStateTransition(currentSelectionState,true);
            }
            if (!held.HasValue) return;
            cancelled=true;
            if (hinting && paper) paper.HintText(null);
            hinting=false;
            if (paper) paper.State(false,!IsInteractable(),false);
        }

        public override void OnPointerExit(PointerEventData e)
        {
            if (held==e.pointerId)
            {
                e.eligibleForClick=false;
                CancelPress();
                base.OnPointerUp(e);
            }
            base.OnPointerExit(e);
        }

        public override void OnPointerClick(PointerEventData e)
        {
            if (released!=e.pointerId || cancelled) return;
            released=null;
            // Touch-down and release can arrive in one rendering frame. Show the
            // press once without extending pointer ownership or delaying its action.
            if (Application.isPlaying && downFrame==Time.frameCount && IsActive() && IsInteractable())
            {
                flashed=downFrame;
                DoStateTransition(currentSelectionState,true);
            }
            Activate(e);
        }

        protected virtual void Activate(PointerEventData e) => base.OnPointerClick(e);

        protected override void OnDisable()
        {
            released=null;
            flashed=-1;
            Clear();
            if (paper) paper.State(false,false,false);
            base.OnDisable();
        }
    }
}
