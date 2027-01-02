using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // One active gesture per canvas. Buttons on a different page, even an
    // entirely different store, must not share static pointer state.
    internal sealed class PaperContact
    {
        Component owner;
        PointerEventData pointer;
        public bool Pinching;
        public bool Held => owner || Pinching;
        public System.Func<double> TestClock;
        public double Clock() => TestClock?.Invoke() ?? Time.realtimeSinceStartupAsDouble;
        public double PollInterval => TestClock==null ? Time.unscaledDeltaTime : 0;
        public PurchaseTap OpeningTap { get; private set; }

        // Buttons and storefronts share the opening gesture with controls
        // built during the click, never with another screen or later input.
        public Opening OpenFrom(Vector2 at) => new Opening(this,at);

        public readonly struct Opening : System.IDisposable
        {
            readonly PaperContact owner;
            readonly PurchaseTap previous;

            public Opening(PaperContact contact,Vector2 at)
            {
                owner=contact;
                previous=owner.OpeningTap;
                owner.OpeningTap=new PurchaseTap(owner.Clock(),at.x,at.y);
            }

            public void Dispose() => owner.OpeningTap=previous;
        }

        public bool Begin(Component control,PointerEventData touch)
        {
            // Let another disabled key replace a read-only hint. A live
            // control never takes over an active press or a pending slider.
            if (!Pinching && owner is PaperButton prior && prior.ShowingDisabledHint &&
                control is PaperButton next && !next.IsInteractable()) Interrupt();
            if (Pinching || owner)
            {
                touch.eligibleForClick=false;
                return false;
            }
            owner=control;
            pointer=touch;
            return true;
        }

        public void End(Component control)
        {
            if (owner!=control) return;
            owner=null;
            pointer=null;
        }

        // A phone call or leaving the app can swallow pointer-up. Restore
        // the selectable's internal state too, without sending a click.
        public void Interrupt()
        {
            if (!owner) return;
            pointer.eligibleForClick=false;
            if (owner is PaperButton key) key.CancelPress();
            if (owner is IPointerUpHandler target) target.OnPointerUp(pointer);
            owner=null;
            pointer=null;
        }
    }

    [RequireComponent(typeof(PaperSurface))]
    public class PaperButton : Button
    {
        PaperSurface paper;
        int? held, released;
        internal PaperContact Contact;
        // A quick drag can leave the portrait before BeginDrag. It still
        // belongs to this finger until release, even though a tap cannot fire.
        internal bool Owns(int pointerId) => held==pointerId && !hinting;
        internal bool ShowingDisabledHint => hinting && !IsInteractable();
        internal System.Action PressSound;
        internal bool RepeatPreview;
        float confirmationRadius;
        PurchaseTap openingTap;
        System.Action explainRepeat;

        internal void ProtectConfirmation(float radius,System.Action explain)
        {
            // Only bind a new confirmation created on the opening release.
            // The other keys on the same sheet don't reset the timer.
            confirmationRadius=radius;
            openingTap=Contact.OpeningTap;
            explainRepeat=explain;
            if (Application.isPlaying) StartCoroutine(FirstPaint());
        }

        // Start() can run before Unity has drawn the quote. On a slow
        // device, count from the end of that first render.
        System.Collections.IEnumerator FirstPaint()
        {
            yield return new WaitForEndOfFrame();
            openingTap=openingTap.ShownAt(Contact.Clock());
        }

        bool repeatedConfirmation;
        StepRepeat steps;
        bool cancelled;
        bool hinting;
        float start;
        int downFrame, flashed=-1;
        float HeldSeconds => Time.unscaledTime-start;
        internal bool Holding => held.HasValue && !cancelled && !hinting && IsInteractable() &&
            HeldSeconds>=PantryButton.HoldSeconds;
        // Unity may dispatch the click later than the release.
        protected float ReleasedSeconds { get; private set; }

        protected override void DoStateTransition(SelectionState state,bool instant)
        {
            // One state machine for keyboard, touch, disabled and hover. No Selectable tint multiplier.
            if (!paper) paper=GetComponent<PaperSurface>();
            bool disabled=state==SelectionState.Disabled;
            if (paper) paper.State(disabled ? held.HasValue && hinting && !cancelled :
                state==SelectionState.Pressed || flashed==Time.frameCount,disabled,
                state==SelectionState.Highlighted && Input.mousePresent && Input.touchCount==0);
        }

        public override void OnPointerDown(PointerEventData e)
        {
            if (e.button!=PointerEventData.InputButton.Left) return;
            if (held.HasValue) { e.eligibleForClick=false; return; }
            if (Contact!=null && !Contact.Begin(this,e)) return;
            held=e.pointerId;
            steps=default;
            released=null;
            cancelled=false;
            flashed=-1;
            downFrame=Time.frameCount;
            start=Time.unscaledTime;
            // Decide on press, not release. Holding the second tap does
            // not turn a stray press into confirmation.
            repeatedConfirmation=confirmationRadius>0 && IsInteractable() &&
                openingTap.Repeats(Contact.Clock(),e.position.x,e.position.y,confirmationRadius,Contact.PollInterval);
            base.OnPointerDown(e);
            PressSound?.Invoke();
            if (!IsInteractable())
            {
                e.eligibleForClick=false;
                if (paper && !string.IsNullOrEmpty(paper.Hint)) Explain();
                else cancelled=true;
            }
        }

        void Explain()
        {
            hinting=true;
            if (!IsInteractable()) paper.State(true,true,false);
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
            if (held.HasValue && HintDue(HeldSeconds)) Explain();
        }

        bool HintDue(float seconds) => !cancelled && !hinting && !RepeatPreview &&
            seconds>=PantryButton.HoldSeconds && paper && !string.IsNullOrEmpty(paper.Hint);

        void Clear(bool keepHint=false)
        {
            if (hinting && paper)
            {
                paper.HintText(null,keepHint);
                if (paper.Inactive) paper.State(false,true,false);
            }
            hinting=false;
            held=null;
            Contact?.End(this);
        }

        public override void OnPointerUp(PointerEventData e) => Release(e,HeldSeconds);

        internal void Release(PointerEventData e,float seconds)
        {
            if (held!=e.pointerId) return;
            // EventSystem can release the finger before Update on the
            // frame crossing 420 ms. That is still a read, never a sale.
            bool firstFrame=HintDue(seconds);
            if (firstFrame) Explain();
            if (hinting || cancelled || steps.Repeated) e.eligibleForClick=false;
            else
            {
                released=e.pointerId;
                ReleasedSeconds=seconds;
            }
            Clear(firstFrame || !IsInteractable() && !cancelled);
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
            if (repeatedConfirmation)
            {
                openingTap=openingTap.ShownAt(Contact.Clock());
                explainRepeat?.Invoke();
                return;
            }
            if (Contact==null) { Activate(e); return; }
            using (Contact.OpenFrom(e.position)) Activate(e);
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
