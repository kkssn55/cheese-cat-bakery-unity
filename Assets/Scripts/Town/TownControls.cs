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
        Vector2 last, pressed;
        readonly System.Action<Vector2> tap;
        bool single;
        float held;
        public const float WheelStep = 1.1f;

        public TownControls(ITownLens view,System.Action<Vector2> tap=null)
        {
            this.view = view;
            this.tap=tap;
        }

        public void Cancel()
        {
            single=false;
            Feed(0,default,default,0);
        }

        // Pointers down right now, in pixels with y running down. The player check feeds the same.
        public void Feed(int count, Vector2 first, Vector2 second, float dt)
        {
            if (count >= 2)
            {
                single=false;
                var middle = (first + second) * .5f;
                float span = (first - second).magnitude;
                if (fingers < 2) view.PinchStart(middle.x, middle.y, span);
                else view.Pinch(middle.x, middle.y, span);
            }
            else if (count == 1)
            {
                // A new finger, or the one left over from a pinch, takes hold where the camera is.
                if (fingers != 1)
                {
                    view.Grab();
                    pressed=first;
                    single=fingers==0 && tap!=null;
                    held=0;
                }
                else
                {
                    held+=dt;
                    if (held>TownPlan.TapSeconds || (first-pressed).sqrMagnitude>TownPlan.TapSlop*TownPlan.TapSlop)
                        single=false;
                    view.Drag(first.x - last.x, first.y - last.y, dt);
                }
                last = first;
            }
            else if (fingers > 0)
            {
                view.Release();
                if (single) tap(last);
                single=false;
            }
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
                if (Input.GetTouch(0).phase==TouchPhase.Canceled) { Cancel(); return; }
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
