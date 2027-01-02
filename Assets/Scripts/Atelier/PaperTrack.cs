using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Accept one finger and keep the entire track stationary. Only the
    // printed knob reacts. A second finger cannot capture a drag in flight.
    public sealed class PaperTrack : Slider
    {
        internal PaperSurface Knob;
        internal PaperContact Contact;
        internal System.Action PressSound;
        int? active;

        public override void OnPointerDown(PointerEventData e)
        {
            if (active.HasValue || e.button!=PointerEventData.InputButton.Left || !IsInteractable()) return;
            if (Contact!=null && !Contact.Begin(this,e)) return;
            active=e.pointerId;
            if (Knob) Knob.State(true,false,false);
            PressSound?.Invoke();
            base.OnPointerDown(e);
        }

        public override void OnDrag(PointerEventData e)
        {
            if (active==e.pointerId) base.OnDrag(e);
        }

        public override void OnPointerUp(PointerEventData e)
        {
            if (active!=e.pointerId) return;
            Release();
            base.OnPointerUp(e);
        }

        void Release()
        {
            active=null;
            Contact?.End(this);
            if (Knob) Knob.State(false,false,false);
        }

        protected override void OnDisable()
        {
            Release();
            base.OnDisable();
        }
    }
}
