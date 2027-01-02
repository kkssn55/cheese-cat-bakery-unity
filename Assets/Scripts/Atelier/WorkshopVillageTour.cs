#if !UNITY_EDITOR && (UNITY_STANDALONE_LINUX || (UNITY_IOS && BAKERY_SIMULATOR_REVIEW))
using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        internal TownControls WalkingInput => gestures;
        internal VillageCamera WalkingLens => stroll;
        internal float Response(int i) => neighbours[i].Reply;
        internal SpriteRenderer ReplyPicture(int i) => details.Heart(i);
        internal float GreetingTime(int i) => neighbours[i].GreetedAt;
        internal Transform Neighbour(int i) => walkers[i];
        internal void ReduceVillageMotion(bool reduced) => still=reduced;
        internal float RiverClock => square.GetFloat(ClockId);
    }

    public sealed partial class WorkshopEntry
    {
        const float WalkStep=1f/24;
        const int WalkLength=576;
        const string WalkFrame="Record real village camera";

        // One set of gesture samples for all aspect ratios on both platforms.
        // Only the capture cadence differs between the player and Simulator.
        IEnumerable<string> Traverse(int duration,System.Action<float> gesture=null)
        {
            for (int i=1;i<=duration;i++)
            {
                gesture?.Invoke(Mathf.SmoothStep(0,1,(float)i/duration));
                TickBakery(WalkStep);
                yield return WalkFrame;
            }
        }

        Vector2 WalkCentre => new Vector2(Safe.center.x,Screen.height-Safe.center.y);

        void RequireFramed(string path)
        {
            var subject=bakery.Root.Find("Riverside village/"+path);
            Need(subject,"Missing "+path);
            FramedBounds(subject.GetComponent<Renderer>());
        }

        Rect FramedBounds(Renderer picture)
        {
            var bounds=picture.localBounds;
            var box=new Rect();
            for (int i=0;i<8;i++)
            {
                var signs=new Vector3((i&1)==0 ? -1 : 1,(i&2)==0 ? -1 : 1,(i&4)==0 ? -1 : 1);
                var corner=bounds.center+Vector3.Scale(signs,bounds.extents);
                Vector2 pixel=lens.WorldToScreenPoint(picture.transform.TransformPoint(corner));
                Need(Safe.Contains(pixel),$"Village camera cut off {picture.name} at {pixel}");
                if (i==0) box.position=pixel;
                box.min=Vector2.Min(box.min,pixel);
                box.max=Vector2.Max(box.max,pixel);
            }
            return box;
        }

        void CheckHeart(int id)
        {
            var heart=bakery.ReplyPicture(id);
            Need(heart.enabled && heart.color.a>.5f,"Invisible heart "+id);
            var box=FramedBounds(heart);
            Canvas.ForceUpdateCanvases();
            foreach (var control in hud.Safe.GetComponentsInChildren<UnityEngine.UI.Selectable>())
                Need(!box.Overlaps(BoundsOf(control)),$"Heart {id} under {control.name} at {box}");
        }

        IEnumerable<string> PinchVillage(int frames,float zoom,float? focusZ=null)
        {
            var controls=bakery.WalkingInput;
            var centre=WalkCentre;
            float factor=zoom/bakery.WalkingLens.Zoom;
            var finger=Vector2.right*60;
            var lens=bakery.WalkingLens;
            var start=centre+Vector2.up*((focusZ??lens.Z)-lens.Z)*lens.Pixels*VillageCamera.Tilt;
            controls.Feed(2,start-finger,start+finger,WalkStep);
            foreach (var name in Traverse(frames,t=>
            {
                var span=finger*Mathf.Lerp(1,factor,t);
                var focus=Vector2.Lerp(start,centre,t);
                controls.Feed(2,focus-span,focus+span,WalkStep);
            })) yield return name;
            controls.Feed(0,centre,centre,WalkStep);
            Need(Mathf.Abs(zoom-bakery.WalkingLens.Zoom)<.002f,"Village pinch ignored");
        }

        IEnumerable<string> DragVillage(int frames,float x,float z)
        {
            var controls=bakery.WalkingInput;
            var lens=bakery.WalkingLens;
            var delta=new Vector2(lens.X-x,(lens.Z-z)*VillageCamera.Tilt)*lens.Pixels;
            var start=WalkCentre-delta*.5f;
            controls.Feed(1,start,start,WalkStep);
            foreach (var name in Traverse(frames,t=>controls.Feed(1,start+delta*t,start,WalkStep)))
                yield return name;
            controls.Feed(0,start,start,WalkStep);
        }

        IEnumerable<string> VillageTour()
        {
            Need(Mathf.Abs(bakery.RiverClock-2)<.001f,"Unexpected start of village walk");
            foreach (var v in Traverse(18)) yield return v;
            ShopClick("Walk");
            Need(hud.Strolling,"Missing village walk");
            var eye=lens.transform.position;
            foreach (var v in PinchVillage(16,1.6f)) yield return v;
            foreach (var v in DragVillage(29,-6.16f,-4.56f)) yield return v;
            Need(Vector3.Distance(eye,lens.transform.position)>1,"Village drag ignored");
            RequireFramed("Flower express");
            RequireFramed("Carriage");
            yield return "village-walk";
            foreach (var v in Traverse(39)) yield return v;
            foreach (var v in DragVillage(26,-4.89f,-1.1f)) yield return v;
            foreach (var v in PinchVillage(27,3)) yield return v;

            // A tap at the head of the approaching neighbour should be the
            // first manual greeting. Pinches and drags never count as taps.
            for (int i=0;i<VillageSquare.Residents;i++) Need(bakery.GreetingTime(i)<0,"Gesture greeted cat "+i);
            void TapResident()
            {
                Vector2 at=lens.WorldToScreenPoint(bakery.Neighbour(0).position+Vector3.up*.93f);
                Need(Safe.Contains(at),"Resident outside safe area");
                at.y=Screen.height-at.y;
                bakery.WalkingInput.Feed(1,at,at,WalkStep);
                bakery.WalkingInput.Feed(0,at,at,WalkStep);
            }
            TapResident();
            float first=bakery.GreetingTime(0);
            foreach (var v in Traverse(12)) yield return v;
            Need(first>0 && bakery.Response(0)>.9f,"Missing paw wave");
            CheckHeart(0);
            TapResident();
            Need(bakery.GreetingTime(0)==first,"A second tap interrupted the wave");
            yield return "village-hello";
            foreach (var v in Traverse(37)) yield return v;
            Need(bakery.Response(0)>.5f && bakery.Response(3)>.5f,"Neighbours did not greet each other");
            CheckHeart(0);
            CheckHeart(3);
            yield return "village-pair";
            foreach (var v in Traverse(17)) yield return v;
            foreach (var v in PinchVillage(19,1.39f)) yield return v;
            foreach (var v in DragVillage(31,0,-4.18f)) yield return v;
            yield return "village-fountain";
            foreach (var v in DragVillage(52,6.66f,-4.25f)) yield return v;
            foreach (var v in Traverse(26)) yield return v;
            yield return "village-park";
            foreach (var v in DragVillage(50,0,4.55f)) yield return v;
            foreach (var v in PinchVillage(20,3,6.08f)) yield return v;
            RequireFramed("Banks and buildings/"+VillageSquare.Bridge);
            Need(bakery.Neighbour(VillageSquare.BridgeWalker).localPosition.y>.35f,"Walker left the bridge");
            yield return "village-bridge";
            foreach (var v in DragVillage(55,0,7.26f)) yield return v;
            foreach (var v in Traverse(11)) yield return v;
            foreach (var v in PinchVillage(22,2.05f)) yield return v;
            foreach (var v in DragVillage(40,0,0)) yield return v;
            foreach (var v in Traverse(12)) yield return v;
            ShopClick("Walk");
            foreach (var v in Traverse(17)) yield return v;
        }
    }
}
#endif
