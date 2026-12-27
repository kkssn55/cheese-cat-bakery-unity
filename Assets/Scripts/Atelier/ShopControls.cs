using System;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Project the pointer into the actual room rather than relying on screen fractions.
    public sealed class ShopControls
    {
        static readonly Bounds Board = new Bounds(BakehouseView.World(-2.48f,.49f,.35f), new Vector3(2.2f,1.2f,1.49f));
        static readonly Bounds Oven = new Bounds(BakehouseView.World(BakerPath.HearthX,1.14f,-1.78f), new Vector3(2.64f,2.3f,1.71f));
        static readonly Bounds Pass = new Bounds(BakehouseView.World(2.09f,.5f,.47f), new Vector3(1.18f,1.1f,2.28f));
        static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);
        readonly BakehouseView view;
        readonly BakerPath path;
        readonly Action<Vector2,bool> touchKitchen;
        readonly Action<Station> request;
        internal Action<Vector2> Begin;
        internal Action End;
        internal Func<Vector2,bool,bool,bool> Gesture;
        int finger = -1;
        bool pressed, dragging;
        Vector2 origin;
        float pressedAt;
        internal Func<float> Seconds=()=>Time.unscaledTime;
        public bool Held => pressed && !dragging && Seconds()-pressedAt >= PantryButton.HoldSeconds;

        public ShopControls(BakehouseView view, BakerPath path, Action<Station> request)
        {
            this.view = view;
            this.path = path;
            this.request = request;
        }

        public ShopControls(Action<Vector2,bool> kitchen)
        {
            touchKitchen = kitchen;
        }

        public void Release()
        {
            if (pressed) End?.Invoke();
            finger = -1;
            pressed = dragging = false;
        }

        public Station Hit(Vector2 position)
        {
            var ray = view.Camera.ScreenPointToRay(position);
            if (Board.IntersectRay(ray)) return Station.Board;
            if (Oven.IntersectRay(ray)) return Station.Hearth;
            if (Pass.IntersectRay(ray)) return Station.Counter;
            if (view.Visitor && new Bounds(view.Visitor.position + Vector3.up * .71f,
                    new Vector3(1.12f,1.42f,.89f)).IntersectRay(ray)) return Station.Counter;
            return Station.None;
        }

        public void Aim(Vector2 position, bool groundOnly)
        {
            if (touchKitchen != null)
            {
                touchKitchen(position,groundOnly);
                return;
            }
            var station = groundOnly ? Station.None : Hit(position);
            if (station != Station.None)
            {
                request(station);
                return;
            }
            var ray = view.Camera.ScreenPointToRay(position);
            if (Ground.Raycast(ray, out float hit))
            {
                var floor = ray.GetPoint(hit);
                path.Floor(-floor.x, floor.z);
            }
        }

        public void Pointer(Vector2 point, bool down, bool up, Rect safe, Func<Vector2, bool> onUI)
        {
            if (down)
            {
                if (pressed) Release();
                pressed = safe.Contains(point) && !onUI(point);
                origin = point;
                pressedAt = Seconds();
                dragging = false;
                if (pressed) Begin?.Invoke(point);
            }
            if (!pressed) return;
            if (!safe.Contains(point) || !down && onUI(point)) { Release(); return; }
            dragging |= Vector2.Distance(origin,point) > safe.height * .026f;
            if (Gesture==null || !Gesture(point,dragging,up))
            {
                if (dragging) Aim(point,true);
                else if (up) Aim(point,false);
            }
            if (up) Release();
        }

        public Vector2 Read(Rect safe, Func<Vector2, bool> onUI)
        {
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var t = Input.GetTouch(i);
                    if (finger < 0 && t.phase == TouchPhase.Began) finger = t.fingerId;
                    if (t.fingerId != finger) continue;
                    if (t.phase == TouchPhase.Canceled) Release();
                    else
                    {
                        Pointer(t.position,t.phase == TouchPhase.Began,t.phase == TouchPhase.Ended,safe,onUI);
                        if (t.phase == TouchPhase.Ended) Release();
                    }
                    break;
                }
            }
            else
            {
                if (finger >= 0) Release();
                if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
                    Pointer(Input.mousePosition, Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0), safe, onUI);
            }
            int x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) -
                    (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            int z = (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0) -
                    (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0);
            return new Vector2(x,z);
        }
    }
}
