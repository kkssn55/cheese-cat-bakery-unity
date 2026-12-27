#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        int villageInk, walkFrame;

        void WriteWalkFrame()
        {
            string folder=Path.Combine(captures,"village");
            if (walkFrame==0) Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,$"walk-{walkFrame++:D3}.jpg"),frame.EncodeToJPG(92));
        }

        void TapBuilding(int id)
        {
            var p=bakery.Door(id);
            Need(Safe.Contains(p) && !HitsHud(p) && bakery.Destination(p)==id,"Village door obscured "+id);
            bakeryInput.Pointer(p,true,false,Safe,HitsHud);
            bakeryInput.Pointer(p,false,true,Safe,HitsHud);
            TickBakery(0);
            Need(!hud.StreetOpen,"Building did not open "+id);
        }

        IEnumerable<string> InspectVillage()
        {
            var shop=new BakeryBusiness();
            shop.StartService();
            owner=new ShopRun(shop);
            hud.InspectBusiness(owner);
            TickBakery(0);
            yield return null;
            ShopClick("Village");
            foreach (var v in Shot("village-first")) yield return v;
            TapBuilding(1);
            Need(hud.Blocked && shop.Branches==0,"A platform tap bought a shop");
            yield return null;
            ShopClick("Close page");
            Need(!hud.Blocked,"No way back from proposed branch");
            Need(shop.Add(Ingredient.Flour) && shop.Add(Ingredient.Milk) && shop.Knead(),"Village dough");
            shop.Advance(shop.Remaining);
            Need(shop.UseOven() && owner.Prepare(Bread.Croissant),"Village prep");
            TickBakery(.05f);
            foreach (var v in Shot("village-entry")) yield return v;
            int pending=owner.Pending;
            string frozen=Serialize(owner);
            ShopClick("Village");
            yield return null;
            bakery.ReduceVillageMotion(true);
            var start=bakery.Neighbour(2).position;
            var clock=bakery.RiverClock;
            for(int i=0;i<24;i++) TickBakery(.05f);
            Need(start==bakery.Neighbour(2).position && clock==bakery.RiverClock,
                "Reduced motion moved a neighbour or the stream");
            bakery.ReduceVillageMotion(false);
            for(int i=0;i<40;i++) TickBakery(.05f);
            Need(Vector3.Distance(start,bakery.Neighbour(2).position)>.5f && bakery.RiverClock>clock,
                "Village motion did not resume");
            ShopClick("Close page");
            Need(!hud.Blocked && Serialize(owner)==frozen && pending>0 && owner.Pending==pending,
                "A village visit changed the sale, oven, bowl or route");
            TickBakery(.05f);
            Need(shop.Step==BakeStep.InOven && shop.Remaining>0 && Serialize(owner)!=frozen,"Oven never resumed");
            RoundTrip();
            yield return null;
            ShopClick("Village");
            yield return null;
            TapBuilding(0);
            Need(!hud.Blocked && shop.Step==BakeStep.InOven,"Bakery door did not return to the same shop");
            yield return null;
        }

        sealed class Gait
        {
            readonly int id;
            readonly Transform paw, knee, arm, head, tail;
            readonly Quaternion kneeStep, armStep, headStep, tailStep;
            readonly SkinnedMeshRenderer skin;
            Vector3 prior;
            bool planted;
            public float Slip, Bend, Wave, Look, Swish;
            public int Contacts;

            public Gait(BakehouseView view,int id)
            {
                this.id=id;
                skin=view.Neighbour(id).GetComponentInChildren<SkinnedMeshRenderer>();
                Need(skin && skin.bones.Length==15 && skin.sharedMesh.bindposes.Length==15,"Unbound village skin "+id);
                var bones=skin.bones;
                Transform Joint(string name)=>System.Array.Find(bones,t=>t.name==name);
                paw=Joint("Paw L");
                knee=Joint("Knee L");
                arm=Joint(id%2==0 ? "Elbow L" : "Elbow R");
                head=Joint("Look");
                tail=Joint("Tail end");
                kneeStep=knee.localRotation;
                armStep=arm.localRotation;
                headStep=head.localRotation;
                tailStep=tail.localRotation;
            }

            public void Read(float t)
            {
                var at=VillageSquare.Walk(id,t);
                bool contact=Mathf.Repeat(6*at.Steps,1)<.5f && at.Pace>.999f;
                var point=paw.position;
                if (planted && contact)
                {
                    Contacts++;
                    Slip=Mathf.Max(Slip,Vector2.Distance(new Vector2(prior.x,prior.z),new Vector2(point.x,point.z)));
                }
                planted=contact;
                prior=point;
                Bend=Mathf.Max(Bend,Quaternion.Angle(kneeStep,knee.localRotation));
                Wave=Mathf.Max(Wave,Quaternion.Angle(armStep,arm.localRotation));
                Look=Mathf.Max(Look,Quaternion.Angle(headStep,head.localRotation));
                Swish=Mathf.Max(Swish,Quaternion.Angle(tailStep,tail.localRotation));
            }

            public void Verify()
            {
                Debug.Log($"Bakery village {Screen.width} cat={id} contacts={Contacts} slip={Slip:F5} "+
                    $"knee={Bend:F1} elbow={Wave:F1} head={Look:F1} tail={Swish:F1}");
                Need(Contacts>100 && Slip<.012f,"Slipping stance "+id);
                Need(Bend>16 && Look>7 && Swish>16,"Frozen village joints "+id);
                if (id!=5) Need(Wave>10,"Frozen elbow "+id);
            }
        }

        IEnumerable<string> InspectWalk()
        {
            var scene=bakery.Root.Find("Riverside village");
            var frozen=Serialize(owner);
            int elapsedFrames=0;
            var gait=new Gait[VillageSquare.Residents];
            for (int i=0;i<gait.Length;i++) gait[i]=new Gait(bakery,i);
            foreach (string v in VillageTour())
            {
                if (v!=WalkFrame)
                {
                    foreach (var shot in Shot(v)) yield return shot;
                    continue;
                }
                foreach (var trace in gait) trace.Read(bakery.RiverClock);
                bool tablet=Screen.width==Acceptance.TabletWidth && elapsedFrames>=126 && elapsedFrames<246;
                elapsedFrames++;
                if (Screen.width==Acceptance.WideWidth || tablet) yield return WalkFrame;
            }
            Need(elapsedFrames==WalkLength && Serialize(owner)==frozen,"Village changed business state");
            if (Screen.width==Acceptance.WideWidth) Need(walkFrame==WalkLength,"Incomplete village film");
            if (Screen.width==Acceptance.TabletWidth) Need(walkFrame==120,"Incomplete tablet greeting");
            foreach (var trace in gait) trace.Verify();
            yield return null;
            ShopClick("Close page");
            Need(hud.Blocked && !hud.StreetOpen && !scene.gameObject.activeSelf,"No dispatch to return to");
            yield return null;
            ShopClick("Street");
            Need(scene==bakery.Root.Find("Riverside village"),"Village rebuilt");
            yield return null;
            TapBuilding(2);
            Need(Serialize(owner)==frozen,"Exploring a shop spent money or stock");
            yield return null;
            ShopClick("Street");
            yield return null;
        }
    }
}
#endif
