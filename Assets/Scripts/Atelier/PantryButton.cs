using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace CheeseCat.Atelier
{
    // PaperButton owns the pointer through release. A cancelled hold, a second finger
    // or a slide off and back cannot accidentally queue a single scoop.
    public sealed class PantryButton : PaperButton
    {
        public const float HoldSeconds=.42f;
        public UnityAction Measure;
        protected override void Activate(PointerEventData data)
        {
            if (!IsActive() || !IsInteractable()) return;
            if (ReleasedSeconds>=HoldSeconds) Measure?.Invoke();
            else base.Activate(data);
        }
    }
}
