using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Commit on release, so a cancelled touch, slide outside or interruption
    // cannot measure ingredients. Keyboard submit keeps the single-scoop action.
    public sealed class PantryButton : PaperButton
    {
        public const float HoldSeconds = .42f;
        public UnityAction Measure;
        float pressedAt;
        int? pointer;

        public override void OnPointerDown(PointerEventData data)
        {
            base.OnPointerDown(data);
            if (data.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
            pointer = data.pointerId;
            pressedAt = Time.unscaledTime;
        }

        public override void OnPointerExit(PointerEventData data)
        {
            if (pointer == data.pointerId) pointer = null;
            base.OnPointerExit(data);
        }

        protected override void OnDisable()
        {
            pointer = null;
            base.OnDisable();
        }

        public override void OnPointerClick(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !IsActive() || !IsInteractable()) return;
            bool held = pointer == data.pointerId && Time.unscaledTime - pressedAt >= HoldSeconds;
            pointer = null;
            if (held) Measure();
            else base.OnPointerClick(data);
        }
    }
}
