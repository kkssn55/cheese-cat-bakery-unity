using System;
using System.Collections.Generic;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    // The skeleton of the shop guests and the employees on the imported cats and what they wear.
    // Every cat goes through a walk, a sudden turn, a hop and a stop, sixty times a second.
    public sealed class VisitorRigTests
    {
        sealed class Cat
        {
            public string name;
            public Transform body;
            public BakehouseView.VisitorRig rig;
            public SkinnedMeshRenderer[] skins;
            // The five shop guests wear or carry something, the employees do not.
            public bool guest;
        }

        static void InTheShop(Action<BakehouseView,List<Cat>> check)
        {
            var art=WorkshopArt.Load();
            var parent=new GameObject("Guests test");
            var camera=parent.AddComponent<Camera>();
            camera.enabled=false;
            var staff=new List<GameObject>();
            try
            {
                using (var view=new BakehouseView(art,parent.transform,camera,true))
                {
                    var cats=new List<Cat>();
                    for (int i=0;i<Enum.GetValues(typeof(CustomerKind)).Length;i++)
                    {
                        view.Guest(i);
                        cats.Add(new Cat { name=view.Visitor.name, body=view.Visitor, rig=view.GuestRig(i), guest=true });
                    }
                    foreach (var one in art.team)
                    {
                        var body=new GameObject(one.name);
                        staff.Add(body);
                        body.transform.SetParent(parent.transform,false);
                        Object.Instantiate(one,body.transform,false);
                        var size=body.GetComponentInChildren<Renderer>().bounds.size;
                        body.transform.localScale=Vector3.one*(1.08f/Mathf.Max(size.x,size.y,size.z));
                        cats.Add(new Cat { name=one.name, body=body.transform, rig=new BakehouseView.VisitorRig(view,body.transform) });
                    }
                    foreach (var cat in cats) cat.skins=cat.body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    check(view,cats);
                }
            }
            finally
            {
                foreach (var one in staff) Object.DestroyImmediate(one);
                Object.DestroyImmediate(parent);
            }
        }

        const int Rate=60;
        // One second of walking, a turn of 130 degrees in a fifth of a second, a hop, then two seconds still.
        static IEnumerable<float> Act(Cat cat)
        {
            for (int i=0;i<3.6f*Rate;i++)
            {
                float t=i/(float)Rate, way=Mathf.SmoothStep(0,1,t);
                float stride=way<=0 || way>=1 ? 0 : Mathf.Clamp01(Mathf.Sin(Mathf.PI*way)*2.7f);
                float hop=t>1.2f && t<1.42f ? .085f*Mathf.Sin(Mathf.PI*(t-1.2f)/.22f) : 0;
                cat.body.SetPositionAndRotation(new Vector3(.4f*way,hop,2.4f*way),
                    Quaternion.Euler(0,130*Mathf.SmoothStep(0,1,(t-1)*5),0));
                cat.rig.Draw(t,way,1,stride,0,.35f);
                yield return t;
            }
        }

        // The points of a skin as its joints hold them now. The bounds of a skin leave room around it,
        // and the rigid model under it stays where it was built.
        internal static Vector3[] Posed(SkinnedMeshRenderer skin)
        {
            var joints=skin.bones.Zip(skin.sharedMesh.bindposes,(bone,rest) => bone.localToWorldMatrix*rest).ToArray();
            var weights=skin.sharedMesh.boneWeights;
            return skin.sharedMesh.vertices.Select((v,i) =>
                joints[weights[i].boneIndex0].MultiplyPoint3x4(v)*weights[i].weight0+joints[weights[i].boneIndex1].MultiplyPoint3x4(v)*weights[i].weight1+
                joints[weights[i].boneIndex2].MultiplyPoint3x4(v)*weights[i].weight2+joints[weights[i].boneIndex3].MultiplyPoint3x4(v)*weights[i].weight3).ToArray();
        }

        static float Most(Cat cat,SoftKind kind) => cat.rig.Soft.Where(o => o.Part.Kind==kind)
            .Select(o => Mathf.Max(Mathf.Abs(o.Out),Mathf.Abs(o.Side))).DefaultIfEmpty(0).Max();

        [Test]
        public void EveryLoosePartHoldsSurfaceOfTheModelAndTheWeightsAddUp() => InTheShop((view,cats) =>
        {
            Assert.That(cats.Count,Is.EqualTo(7));
            foreach (var cat in cats)
            {
                Assert.That(cat.skins.Length,Is.EqualTo(cat.guest ? 2 : 1),cat.name);
                Assert.That(cat.rig.Soft.Count(o => o.Part.Kind==SoftKind.Ear),Is.EqualTo(2),cat.name);
                Assert.That(cat.rig.Soft.Any(o => o.Part.Kind==SoftKind.Kept),Is.EqualTo(cat.guest),cat.name);
                foreach (var skin in cat.skins)
                {
                    Assert.That(skin.quality,Is.EqualTo(SkinQuality.Bone4));
                    var held=new float[skin.bones.Length];
                    foreach (var w in skin.sharedMesh.boneWeights)
                    {
                        Assert.That(w.weight0+w.weight1+w.weight2+w.weight3,Is.EqualTo(1).Within(.001f),skin.name);
                        Assert.That(w.weight0>=w.weight1 && w.weight1>=w.weight2 && w.weight2>=w.weight3 && w.weight3>=0,skin.name);
                        held[w.boneIndex0]+=w.weight0;
                        held[w.boneIndex1]+=w.weight1;
                        held[w.boneIndex2]+=w.weight2;
                        held[w.boneIndex3]+=w.weight3;
                    }
                    foreach (var one in cat.rig.Soft)
                    {
                        int bone=Array.IndexOf(skin.bones,one.Joint);
                        if (bone>=0) Assert.That(held[bone],Is.GreaterThan(4),$"{cat.name}: nothing hangs on {one.Part.Name}");
                    }
                }
                foreach (var one in cat.rig.Soft)
                    Assert.That(cat.skins.Count(s => s.bones.Contains(one.Joint)),Is.EqualTo(1),cat.name+" "+one.Part.Name);
            }
        });

        [Test]
        public void EarsClothesAndBagsSwingWithTheWalkAndComeToRest() => InTheShop((view,cats) =>
        {
            foreach (var cat in cats)
            {
                float ear=0, cloth=0, kept=0, late=0;
                foreach (float t in Act(cat))
                {
                    foreach (var one in cat.rig.Soft)
                    {
                        Assert.That(one.Out,Is.InRange(-one.Part.In-.01f,one.Part.Out+.01f),cat.name+" "+one.Part.Name);
                        Assert.That(Mathf.Abs(one.Side),Is.LessThanOrEqualTo(one.Part.Side+.01f),cat.name+" "+one.Part.Name);
                    }
                    ear=Mathf.Max(ear,Most(cat,SoftKind.Ear));
                    cloth=Mathf.Max(cloth,Most(cat,SoftKind.Cloth));
                    kept=Mathf.Max(kept,Most(cat,SoftKind.Kept));
                    if (t>3.3f) late=Mathf.Max(late,Mathf.Max(Most(cat,SoftKind.Cloth),Most(cat,SoftKind.Kept)));
                }
                Assert.That(ear,Is.GreaterThan(6),"ears of "+cat.name);
                if (cat.rig.Soft.Any(o => o.Part.Kind==SoftKind.Cloth)) Assert.That(cloth,Is.GreaterThan(4),"clothes of "+cat.name);
                if (cat.guest) Assert.That(kept,Is.GreaterThan(4),"what "+cat.name+" carries");
                Assert.That(late,Is.LessThan(3),cat.name+" keeps swinging");
            }
        });

        // The cats are one skin each. A part that swings must not tear it, nor may a paw pull at the
        // tail or the belly: no edge of the mesh grows by more than a fifth of the cat.
        [Test]
        public void NothingTearsWhileEverythingSwings() => InTheShop((view,cats) =>
        {
            foreach (var cat in cats)
            {
                var skin=cat.skins[0];
                var triangles=skin.sharedMesh.triangles;
                var rest=skin.sharedMesh.vertices.Select(v => skin.bones[0].TransformPoint(skin.sharedMesh.bindposes[0].MultiplyPoint3x4(v))).ToArray();
                float height=rest.Max(v => v.y)-rest.Min(v => v.y), worst=0;
                int frame=0;
                foreach (float t in Act(cat))
                {
                    if (frame++%7!=0 || t>1.7f) continue;
                    var now=Posed(skin);
                    for (int i=0;i<triangles.Length;i+=3)
                        for (int k=0;k<3;k++)
                        {
                            int a=triangles[i+k], b=triangles[i+(k+1)%3];
                            worst=Mathf.Max(worst,(now[a]-now[b]).magnitude-(rest[a]-rest[b]).magnitude);
                        }
                }
                Assert.That(worst/height,Is.LessThan(.2f),cat.name+" tears");
            }
        });

        [Test]
        public void LessMotionKeepsEveryPartAsItWasModelled() => InTheShop((view,cats) =>
        {
            view.Still=true;
            foreach (var cat in cats)
            {
                foreach (float t in Act(cat))
                    foreach (var one in cat.rig.Soft)
                    {
                        Assert.That(one.Out,Is.EqualTo(0),cat.name+" "+one.Part.Name);
                        Assert.That(one.Side,Is.EqualTo(0),cat.name+" "+one.Part.Name);
                        Assert.That(one.Joint.localScale,Is.EqualTo(Vector3.one),cat.name+" "+one.Part.Name);
                    }
                // What is worn is where the head and the arms put it, without a loose end.
                if (!cat.guest) continue;
                var worn=cat.skins[1];
                Assert.That(Posed(worn).All(p => (p-cat.body.position).magnitude<2),cat.name);
            }
            view.Still=false;
            Assert.That(Act(cats[0]).Count(t => Most(cats[0],SoftKind.Ear)>8),Is.GreaterThan(3),"it swings again");
        });

        // A long wait is in the whole body: the head comes down and forward, the weight goes from one
        // leg to the other, the paws stay where they are and nothing tears.
        [Test]
        public void AWearyGuestSinksWithoutLeavingTheFloor() => InTheShop((view,cats) =>
        {
            foreach (var cat in cats.Where(c => c.guest))
            {
                var head=cat.body.Find("Look");
                var skin=cat.skins[0];
                var triangles=skin.sharedMesh.triangles;
                (Vector3 mean,float side,Vector3[] points) Stand(float mood,float nod)
                {
                    var sum=Vector3.zero;
                    float left=0, right=0;
                    int n=0;
                    for (float t=0;t<6;t+=1f/Rate)
                    {
                        cat.body.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                        cat.rig.Draw(t,0,1,0,0,0,nod,0,0,mood);
                        sum+=head.position;
                        n++;
                        left=Mathf.Min(left,head.position.x);
                        right=Mathf.Max(right,head.position.x);
                    }
                    return (sum/n,right-left,Posed(skin));
                }
                float height=cat.rig.Height;
                var fresh=Stand(0,0);
                var worn=Stand(-1,13);
                Assert.That(fresh.mean.y-worn.mean.y,Is.InRange(.01f*height,.06f*height),cat.name+" does not sink");
                Assert.That(worn.mean.z-fresh.mean.z,Is.InRange(.05f*height,.12f*height),cat.name+" does not slump");
                Assert.That(fresh.side,Is.LessThan(.001f),cat.name);
                Assert.That(worn.side,Is.InRange(.05f*height,.14f*height),cat.name+" does not shift its weight");
                Assert.That(worn.points.Min(p => p.y),Is.EqualTo(fresh.points.Min(p => p.y)).Within(.004f),cat.name+" leaves the floor");
                Assert.That(worn.points.All(p => skin.bounds.Contains(p)),cat.name+" leaves its bounds");
                float worst=0;
                for (int i=0;i<triangles.Length;i+=3)
                    for (int k=0;k<3;k++)
                    {
                        int a=triangles[i+k], b=triangles[i+(k+1)%3];
                        worst=Mathf.Max(worst,(worn.points[a]-worn.points[b]).magnitude-(fresh.points[a]-fresh.points[b]).magnitude);
                    }
                Assert.That(worst/height,Is.LessThan(.2f),cat.name+" tears");
                view.Still=true;
                Assert.That(Stand(-1,13).side,Is.LessThan(.001f),"Less motion still rocks "+cat.name);
                view.Still=false;
            }
        });

        // Bread arrives or the counter calls, and a guest who was at the end of their patience straightens
        // up. That takes a moment, so what they wear stays as quiet as on anybody else who stands.
        [Test]
        public void AChangeOfMoodDoesNotJerkWhatTheGuestWears() => InTheShop((view,cats) =>
        {
            foreach (var cat in cats.Where(c => c.guest))
            {
                var back=cat.body.Find("Breath");
                foreach (float after in new[] { .55f,0,-.95f })
                    for (float phase=0;phase<5;phase+=.5f)
                    {
                        float swing=0, turn=0;
                        var last=Quaternion.identity;
                        float from=100*(phase+1);
                        for (int i=0;i<300;i++)
                        {
                            cat.body.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                            cat.rig.Draw(from+phase+i/30f,0,1,0,0,0,0,0,0,i<150 ? (after<0 ? .3f : -.95f) : after);
                            if (i>=150)
                            {
                                turn=Mathf.Max(turn,Quaternion.Angle(last,back.localRotation));
                                swing=Mathf.Max(swing,cat.rig.Soft.Where(one => one.Part.Kind!=SoftKind.Ear)
                                    .Max(one => Mathf.Max(Mathf.Abs(one.Out),Mathf.Abs(one.Side))));
                            }
                            last=back.localRotation;
                        }
                        // The same limit as for guests at rest in the player.
                        Assert.That(swing,Is.LessThanOrEqualTo(3),$"{cat.name} is jerked at {phase} to {after}");
                        Assert.That(turn,Is.LessThan(1.5f),$"The back of {cat.name} jumps at {phase} to {after}");
                    }
            }
        });
    }
}
