using UnityEngine;

namespace CheeseCat.Atelier
{
    // Fingers and the mouse steer the town camera: one finger drags, two pinch, the wheel zooms.
    // Shared by the island and the bakery's village walk. Only the labelled
    // map, not the walk, uses ShopControls to reach a building.
    public sealed class TownControls
    {
        readonly ITownLens view;
        int fingers;
        Vector2 last;
        public const float WheelStep = 1.1f;

        public TownControls(ITownLens view)
        {
            this.view = view;
        }

        // Pointers down right now, in pixels with y running down. The player check feeds the same.
        public void Feed(int count, Vector2 first, Vector2 second, float dt)
        {
            if (count >= 2)
            {
                var middle = (first + second) * .5f;
                float span = (first - second).magnitude;
                if (fingers < 2) view.PinchStart(middle.x, middle.y, span);
                else view.Pinch(middle.x, middle.y, span);
            }
            else if (count == 1)
            {
                // A new finger, or the one left over from a pinch, takes hold where the camera is.
                if (fingers != 1) view.Grab();
                else view.Drag(first.x - last.x, first.y - last.y, dt);
                last = first;
            }
            else if (fingers > 0) view.Release();
            fingers = Mathf.Min(count, 2);
        }

        public void Wheel(Vector2 at, float notches)
        {
            if (notches != 0) view.Wheel(at.x, at.y, Mathf.Pow(WheelStep, notches));
        }

        static Vector2 Down(Vector2 pixel) => new Vector2(pixel.x, Screen.height - pixel.y);

        public void Poll(float dt)
        {
            if (Input.touchCount > 0)
            {
                Vector2 a = Down(Input.GetTouch(0).position);
                Vector2 b = Input.touchCount > 1 ? Down(Input.GetTouch(1).position) : a;
                Feed(Input.touchCount, a, b, dt);
                return;
            }
            Vector2 mouse = Down(Input.mousePosition);
            Feed(Input.GetMouseButton(0) ? 1 : 0, mouse, mouse, dt);
            if (!Input.GetMouseButton(0)) Wheel(mouse, Input.mouseScrollDelta.y);
        }
    }
}
