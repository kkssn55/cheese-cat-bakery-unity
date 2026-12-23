#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CheeseCat.Atelier
{
    // Ears, clothes and bags of the shop guests while the shop is running: every step of the walk to
    // the counter, of the wait and of the way out is measured on the joints that were just drawn, and
    // four moments are filmed frame after frame with the shop's own camera moved closer.
    public sealed partial class WorkshopEntry
    {
        const int FilmSide=240, FilmShots=8;

        // What the loose parts of one guest did so far, in degrees.
        sealed class SwayTrace
        {
            public float ear, cloth, kept, idle, rest, yaw;
            public int still, steps, quiet;
        }
        // One for each kind of guest while they are watched. Every step of the shop fills them in.
        SwayTrace[] swaying;

        // No part ever passes its stop. moving: this guest walks, hops or turns right now.
        static float Leaning(BakehouseView.VisitorRig rig,SoftKind kind,string who)
        {
            float most=0;
            foreach(var one in rig.Soft)
            {
                var part=one.Part;
                Need(one.Out>=-part.In-.01f && one.Out<=part.Out+.01f && Mathf.Abs(one.Side)<=part.Side+.01f,
                    $"{who} {part.Name} leans past its stop {one.Out:F1}/{one.Side:F1}");
                Need(!float.IsNaN(one.Joint.position.x) && (one.Joint.position-one.Joint.parent.position).magnitude<2,
                    $"{who} lost {part.Name}");
                if (part.Kind==kind) most=Mathf.Max(most,Mathf.Max(Mathf.Abs(one.Out),Mathf.Abs(one.Side)));
            }
            return most;
        }

        void MeasureSway()
        {
            var s=owner.Store;
            void Take(ShopLine.Guest g,bool moving)
            {
                if (g.Visit<0) return;
                var kind=BakeryBusiness.KindAt(g.Visit);
                var rig=bakery.GuestRig(SellingFloor.Look(kind));
                var t=swaying[(int)kind];
                float ear=Leaning(rig,SoftKind.Ear,kind.ToString()), cloth=Leaning(rig,SoftKind.Cloth,kind.ToString()),
                    kept=Leaning(rig,SoftKind.Kept,kind.ToString());
                // Turning on the spot swings everything too, and so does a look at a fresh tray.
                moving|=floor.Looking || Mathf.Abs(Mathf.DeltaAngle(t.yaw,g.Yaw))>.02f;
                t.yaw=g.Yaw;
                t.still=moving ? 0 : t.still+1;
                t.quiet=t.still>60 && ear<6 ? t.quiet+1 : 0;
                if (moving)
                {
                    t.steps++;
                    t.ear=Mathf.Max(t.ear,ear);
                    t.cloth=Mathf.Max(t.cloth,cloth);
                    t.kept=Mathf.Max(t.kept,kept);
                }
                // Two seconds after the last step only an ear may still twitch.
                else if (t.still>60)
                {
                    t.rest=Mathf.Max(t.rest,Mathf.Max(cloth,kept));
                    t.idle=Mathf.Max(t.idle,ear);
                }
            }
            // Whoever is tired of waiting steps on the spot and turns the head.
            for(int i=0;i<ShopCheer.Places;i++) Take(floor.Line.At(i),floor.Line.At(i).Stride>0 || floor.Fidgets(i));
            Take(floor.Line.Counter,floor.Line.Counter.Stride>0 || s.Customer==BuyerStep.Leaving || s.Impatient);
        }

        // The shop as it is drawn, at the same angle and from the same distance, with the guest in
        // the middle of a narrower view. The game's framing comes back with the next step.
        Color32[] CloseUp(Transform guest,RenderTexture target,Texture2D read,float half,float up)
        {
            var at=lens.transform.position;
            float size=lens.orthographicSize;
            var before=lens.targetTexture;
            try
            {
                var middle=guest.position+Vector3.up*up;
                lens.targetTexture=target;
                lens.orthographicSize=half;
                lens.transform.position=middle-lens.transform.forward*Vector3.Dot(middle-at,lens.transform.forward);
                return Grab(target,read);
            }
            finally
            {
                lens.targetTexture=before;
                lens.orthographicSize=size;
                lens.transform.position=at;
            }
        }

        // The time between two pictures: steps of the shop of a check, or frames of the running game
        // (WorkshopVisitCheck), of which the film itself takes one.
        IEnumerable<string> Passing(int every)
        {
            if (isolated) { foreach(var v in ShopWait(every)) yield return v; yield break; }
            for(int i=1;i<every;i++) yield return null;
        }

        // One strip of pictures in a row, every so many steps of a thirtieth of a second. half is half
        // the height of the view and up how far above the floor it looks. step: one step of a practice
        // round instead of the shop.
        IEnumerable<string> Film(string name,Transform guest,int every,float half=.86f,float up=.6f,Action step=null)
        {
            var target=new RenderTexture(FilmSide,FilmSide,24,RenderTextureFormat.ARGB32);
            var read=new Texture2D(FilmSide,FilmSide,TextureFormat.RGB24,false);
            var strip=new Texture2D(FilmSide*FilmShots,FilmSide,TextureFormat.RGB24,false);
            try
            {
                Color32[] last=null;
                float moved=float.PositiveInfinity;
                for(int i=0;i<FilmShots;i++)
                {
                    // A skinned mesh takes its pose once a frame: pose, wait, then draw.
                    yield return null;
                    Need(guest.gameObject.activeInHierarchy,"The guest left the film "+name);
                    var shot=CloseUp(guest,target,read,half,up);
                    strip.SetPixels32(i*FilmSide,0,FilmSide,FilmSide,shot);
                    if (last!=null) moved=Mathf.Min(moved,Changed(last,shot)/(float)shot.Length);
                    last=shot;
                    if (step!=null) for(int k=0;k<every;k++) step();
                    else foreach(var v in Passing(every)) yield return v;
                }
                Need(moved>=Acceptance.MinMovingPixelShare,$"The film {name} stands still: {moved*100:F2}% changes");
                File.WriteAllBytes(Path.Combine(captures,"review",name+".jpg"),strip.EncodeToJPG(90));
                Debug.Log($"Bakery sway {Screen.width} film {name} guest={guest.name} shots={FilmShots} every={every} moved={moved*100:F2}%");
            }
            finally
            {
                Destroy(target);
                Destroy(read);
                Destroy(strip);
            }
        }

        IEnumerable<string> InspectSway()
        {
            InspectShop(new ShopBook {day=3,cash=2000,opening=2000,regulars=2});
            yield return null;
            var s=owner.Store;
            var kinds=(CustomerKind[])Enum.GetValues(typeof(CustomerKind));
            var traces=swaying=kinds.Select(k=>new SwayTrace()).ToArray();
            var counter=floor.Line.Counter;
            Need(s.Promote(Bread.Loaf) && s.Refill(Bread.Loaf,6) && s.Open(),"Sway supplies");
            TickBakery(0);

            // In at the door and up to the counter.
            foreach(var v in ShopWait(300,()=>counter.Visit>=0 && counter.Stride>.95f)) yield return v;
            foreach(var v in Film("sway-walk",bakery.Visitor,3)) yield return v;

            // Standing: an ear that has been quiet for half a second twitches by itself. The film starts
            // with that ear still up, and shows it going down and coming back. Three guests stand
            // there, and whoever twitches the ear on the side of the camera is filmed.
            Transform Twitching()
            {
                foreach(var kind in kinds)
                {
                    if (traces[(int)kind].quiet<15) continue;
                    var rig=bakery.GuestRig(SellingFloor.Look(kind));
                    var near=rig.Soft.Where(one=>one.Part.Kind==SoftKind.Ear)
                        .OrderBy(one=>Vector3.Dot(one.Joint.position,lens.transform.forward)).First();
                    if (near.Out>0) return rig.Body;
                }
                return null;
            }
            foreach(var v in ShopWait(900,()=>Twitching())) yield return v;
            foreach(var v in Film("sway-idle",Twitching(),2,.46f,.98f)) yield return v;

            // Two trays of golden bread bring everybody in. The first guest who is delighted is filmed
            // on the hop, the turn and the way out.
            bool filmed=false;
            bool Delighted() => s.Customer==BuyerStep.Leaving && s.LastSale==Bread.Loaf &&
                ShopCheer.Mood(s.LastScore,true)==GuestMood.Delighted;
            for(int tray=0;tray<2;tray++)
            {
                foreach(var v in GoldenTray(Bread.Loaf,3)) yield return v;
                foreach(var v in ShopWait(200,()=>s.Step==BakeStep.OnTray)) yield return v;
                Reach(WorkPlace.Display);
                foreach(var v in ShopWait(240,()=>s.Step==BakeStep.Empty)) yield return v;
                if (filmed) continue;
                foreach(var v in ShopWait(600,Delighted)) yield return v;
                foreach(var v in Film("sway-joy",bakery.Visitor,3)) yield return v;
                filmed=true;

                // The scarf and the basket come in at the door, with their front to the camera.
                foreach(var v in ShopWait(600,()=>Enumerable.Range(0,ShopCheer.Places).Select(floor.Line.At).Any(g=>
                    g.Visit>=0 && BakeryBusiness.KindAt(g.Visit)==CustomerKind.Foodie && g.Stride>.6f))) yield return v;
                foreach(var v in Film("sway-scarf",bakery.GuestRig(SellingFloor.Look(CustomerKind.Foodie)).Body,2,.70f,.60f)) yield return v;
            }
            foreach(var v in ShopWait(1500,()=>traces.All(t=>t.steps>30 && t.rest>0))) yield return v;
            foreach(var kind in kinds)
            {
                var t=traces[(int)kind];
                bool dressed=bakery.GuestRig(SellingFloor.Look(kind)).Soft.Any(one=>one.Part.Kind==SoftKind.Cloth);
                Debug.Log($"Bakery sway {Screen.width} {kind} ear={t.ear:F1} cloth={t.cloth:F1} kept={t.kept:F1} rest={t.rest:F2} steps={t.steps}");
                Need(t.ear>=5,$"The ears of {kind} are stiff {t.ear:F1}");
                Need(t.kept>=2,$"What {kind} carries is stiff {t.kept:F1}");
                Need(!dressed || t.cloth>=4,$"The clothes of {kind} are stiff {t.cloth:F1}");
                Need(t.rest<=3,$"{kind} never comes to rest {t.rest:F1}");
            }

            // Less motion: everything stays as it was modelled.
            swaying=null;
            floor.Calm=true;
            float calm=0;
            for(int i=0;i<240;i++)
            {
                ShopStep();
                for(int look=0;look<kinds.Length;look++)
                    foreach(var one in bakery.GuestRig(look).Soft)
                        if (one.Joint.gameObject.activeInHierarchy) calm=Mathf.Max(calm,Mathf.Max(Mathf.Abs(one.Out),Mathf.Abs(one.Side)));
            }
            Need(calm==0,"Less motion still swings "+calm);
            floor.Calm=false;
            RoundTrip();
            Debug.Log($"Bakery sway {Screen.width} complete kinds={kinds.Length} strips=4 calm={calm:F1}");
        }
    }
}
#endif
