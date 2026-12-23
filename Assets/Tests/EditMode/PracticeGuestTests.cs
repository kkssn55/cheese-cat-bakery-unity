using System;
using System.Collections.Generic;
using System.Linq;
using CheeseCat.Atelier;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CheeseCat.Tests
{
    // The guests of the practice rounds, in line and at the counter, on the imported models: the same
    // joints and loose parts as in the shop (VisitorRigTests), driven by the round itself.
    public sealed class PracticeGuestTests
    {
        static void InTheRoom(Action<BakehouseView,CounterScene> check)
        {
            var parent=new GameObject("Practice guests test");
            var camera=parent.AddComponent<Camera>();
            camera.enabled=false;
            try
            {
                using (var view=new BakehouseView(WorkshopArt.Load(),parent.transform,camera))
                {
                    var safe=new Rect(0,0,Acceptance.CompactWidth,Acceptance.CompactHeight);
                    view.Frame(1,safe,safe.width,safe.height);
                    check(view,new CounterScene(view));
                }
            }
            finally { Object.DestroyImmediate(parent); }
        }

        // One second-day round, thirty times a second: a guest walks in, two more line up, the first is
        // served a golden bread and leaves, and the line moves up.
        sealed class Shift
        {
            public readonly OvenDay day;
            readonly BakerPath path=new BakerPath();
            readonly BakehouseView view;
            readonly CounterScene scene;
            public float clock;
            public Shift(BakehouseView view,CounterScene scene)
            {
                this.view=view;
                this.scene=scene;
                var save=new OvenDay().Snapshot(path);
                save.day=2;
                save.queue[0].look=1;
                save.nextGuest=2000;
                day=OvenDay.Restore(save,path);
                Assert.That((day.Day,day.Guest,day.Waiting),Is.EqualTo((2,1,1)));
            }
            public IEnumerable<int> Play(int frames)
            {
                for (int i=0;i<frames && !day.Settling;i++)
                {
                    clock+=1f/30;
                    day.Advance(i%3==0 ? 34 : 33);
                    day.DrainCues();
                    if (!day.Busy)
                    {
                        bool ready=day.Phase==Service.Order || day.Phase==Service.Bread || day.CanFan ||
                            day.Phase==Service.Dough && day.Waiting==3 && scene.Line.Walkers.All(w => w.Standing) ||
                            day.CanTake && day.Heat==BakeGrade.Perfect && day.Elapsed>=day.BakeMs;
                        if (ready && !path.Travelling) path.Approach(day.Target);
                        var at=path.Advance(1f/30);
                        if (at!=Station.None) day.Use(at);
                    }
                    view.Baker.SetPositionAndRotation(BakehouseView.World(path.X,.006f,path.Z),Quaternion.Euler(0,-path.Yaw,0));
                    scene.Draw(day,path,clock,1f/30);
                    yield return i;
                }
            }
            public List<(Transform figure,BakehouseView.VisitorRig rig,int look)> Guests()
            {
                var all=scene.Line.Walkers.Select(w => (scene.DrawnFor(w),scene.RigFor(w),w.Look)).ToList();
                if (view.Visitor!=null) all.Add((view.Visitor,view.GuestRig(day.Guest),day.Guest));
                return all;
            }
        }

        static float Most(BakehouseView.VisitorRig rig,SoftKind kind) => rig.Soft.Where(o => o.Part.Kind==kind)
            .Select(o => Mathf.Max(Mathf.Abs(o.Out),Mathf.Abs(o.Side))).DefaultIfEmpty(0).Max();

        [Test]
        public void EveryFigureHasJointsOfItsOwnUnderTheSkinOfItsLook() => InTheRoom((view,scene) =>
        {
            Assert.That(view.Looks,Is.EqualTo(OvenDay.Looks));
            for (int look=0;look<view.Looks;look++)
            {
                var figures=new List<BakehouseView.VisitorRig> { view.GuestRig(look) };
                for (int k=0;k<BakehouseView.WaiterCopies;k++) figures.Add(view.WaiterRig(look,k));
                var first=figures[0].Body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var rig in figures)
                {
                    var skins=rig.Body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    // The coat and what the guest wears. The rigid models under them are not drawn.
                    Assert.That(skins.Length,Is.EqualTo(2),rig.Body.name);
                    Assert.That(rig.Body.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.enabled),Is.False,rig.Body.name);
                    Assert.That(rig.Soft.Count(o => o.Part.Kind==SoftKind.Ear),Is.EqualTo(2),rig.Body.name);
                    Assert.That(rig.Soft.Any(o => o.Part.Kind==SoftKind.Kept),rig.Body.name);
                    for (int i=0;i<skins.Length;i++)
                    {
                        Assert.That(skins[i].sharedMesh,Is.SameAs(first[i].sharedMesh),"One skin for all figures of a look");
                        Assert.That(skins[i].bones.Length,Is.EqualTo(skins[i].sharedMesh.bindposes.Length));
                        Assert.That(skins[i].bones.All(b => b==rig.Body || b.IsChildOf(rig.Body)),rig.Body.name+" is moved by another figure");
                        Assert.That(skins[i].quality,Is.EqualTo(SkinQuality.Bone4));
                    }
                    foreach (var one in rig.Soft) Assert.That(skins.Count(s => s.bones.Contains(one.Joint)),Is.EqualTo(1),one.Part.Name);
                }
            }
        });

        [Test]
        public void EarsHatsAndBagsSwingOnTheWayInTheWaitAndTheThanks() => InTheRoom((view,scene) =>
        {
            var shift=new Shift(view,scene);
            var ear=new float[view.Looks];
            var kept=new float[view.Looks];
            var rest=new float[view.Looks];
            var last=new Dictionary<Transform,(Vector3 at,float yaw,int still)>();
            var heads=new Dictionary<Transform,Quaternion>();
            Transform next=null;
            float twitch=0, thanks=0;
            bool line=false, up=false;
            float sunk=0, lifted=0;
            foreach (int i in shift.Play(1500))
            {
                var day=shift.day;
                line|=day.Waiting==3;
                up|=line && day.Waiting<3 && !scene.Line.HeadWalking && day.Phase!=Service.Thanks;
                var all=shift.Guests();
                Assert.That(all.Select(g => g.figure).Distinct().Count(),Is.EqualTo(all.Count));
                // Whoever walked up from the line is served in the same figure, so nothing on it jumps.
                if (next!=null && !scene.Line.HeadWalking) Assert.That(view.Visitor,Is.SameAs(next));
                var ahead=scene.Line.Walkers.FirstOrDefault(w => w.Place==0);
                next=ahead==null ? null : scene.DrawnFor(ahead);
                foreach (var (figure,rig,look) in all)
                {
                    Assert.That(figure!=null && figure.gameObject.activeSelf && rig.Body==figure);
                    bool known=last.TryGetValue(figure,out var was) && (figure.position-was.at).magnitude<.4f;
                    bool moving=!known || figure.position!=was.at || Mathf.Abs(Mathf.DeltaAngle(was.yaw,figure.eulerAngles.y))>.02f ||
                        scene.Looking || figure==view.Visitor && (day.Phase==Service.Serving || day.Phase==Service.Thanks);
                    int still=moving ? 0 : was.still+1;
                    last[figure]=(figure.position,figure.eulerAngles.y,still);
                    // The paws of the drawn skin stay on the floor: they do not sink in, and one always carries.
                    if (i%6==0 && !(figure==view.Visitor && day.Phase==Service.Thanks))
                    {
                        float low=figure.GetComponentsInChildren<SkinnedMeshRenderer>().Min(s => VisitorRigTests.Posed(s).Min(p => p.y));
                        sunk=Mathf.Min(sunk,low);
                        lifted=Mathf.Max(lifted,low);
                    }
                    foreach (var one in rig.Soft)
                    {
                        Assert.That(one.Out,Is.InRange(-one.Part.In-.01f,one.Part.Out+.01f),one.Part.Name);
                        Assert.That(Mathf.Abs(one.Side),Is.LessThanOrEqualTo(one.Part.Side+.01f),one.Part.Name);
                    }
                    if (moving)
                    {
                        ear[look]=Mathf.Max(ear[look],Most(rig,SoftKind.Ear));
                        kept[look]=Mathf.Max(kept[look],Most(rig,SoftKind.Kept));
                    }
                    if (figure==view.Visitor && day.Phase==Service.Thanks) thanks=Mathf.Max(thanks,Most(rig,SoftKind.Kept));
                    if (still>60)
                    {
                        rest[look]=Mathf.Max(rest[look],Most(rig,SoftKind.Kept));
                        twitch=Mathf.Max(twitch,Most(rig,SoftKind.Ear));
                    }
                    // The head never jumps, not from the line to the counter either.
                    var head=figure.Find("Look").rotation;
                    if (known && heads.TryGetValue(figure,out var before) && day.Phase!=Service.Thanks)
                        Assert.That(Quaternion.Angle(before,head),Is.LessThan(24),$"{figure.name} in {day.Phase} at {shift.clock:F2}");
                    heads[figure]=head;
                }
                if (up && rest.All(r => r>0)) break;
            }
            Assert.That(line && up,"The line filled and moved up");
            for (int look=0;look<view.Looks;look++)
            {
                Assert.That(ear[look],Is.GreaterThan(6),"ears of look "+look);
                Assert.That(kept[look],Is.GreaterThan(4),"what look "+look+" wears");
                Assert.That(rest[look],Is.GreaterThan(0).And.LessThan(3),"look "+look+" at rest");
            }
            Assert.That(sunk,Is.GreaterThan(-.005f),"A guest sinks into the floor");
            Assert.That(lifted,Is.LessThan(.005f),"A guest floats");
            Assert.That(twitch,Is.GreaterThan(6),"No ear twitches in the wait");
            Assert.That(thanks,Is.GreaterThan(10),"The brim does not swing in the thanks");
        });

        [Test]
        public void LessMotionKeepsEveryGuestOfTheLineAsModelledAndOnTheFloor() => InTheRoom((view,scene) =>
        {
            scene.Calm=true;
            Assert.That(scene.Calm && view.Still);
            var shift=new Shift(view,scene);
            int walked=0, thanked=0, lined=0;
            var last=new Dictionary<Transform,Vector3>();
            foreach (int _ in shift.Play(1500))
            {
                foreach (var (figure,rig,_) in shift.Guests())
                {
                    Assert.That(rig.Habit,Is.Null,figure.name);
                    Assert.That(figure.position.y,Is.EqualTo(0).Within(.001f),figure.name+" hops");
                    foreach (var one in rig.Soft)
                    {
                        Assert.That(one.Out,Is.EqualTo(0),figure.name+" "+one.Part.Name);
                        Assert.That(one.Side,Is.EqualTo(0),figure.name+" "+one.Part.Name);
                        Assert.That(one.Joint.localScale,Is.EqualTo(Vector3.one),figure.name+" "+one.Part.Name);
                    }
                    // They still walk, line up and take their bread.
                    if (last.TryGetValue(figure,out var was) && was!=figure.position) walked++;
                    last[figure]=figure.position;
                }
                if (shift.day.Phase==Service.Thanks) thanked++;
                if (shift.day.Waiting==3) lined++;
                if (thanked>0 && shift.day.Phase!=Service.Thanks) break;
            }
            Assert.That(walked>100 && thanked>30 && lined>30,$"{walked} {thanked} {lined}");

            // Back on, the same guests swing again.
            scene.Calm=false;
            Assert.That(view.Still,Is.False);
            float ear=0;
            foreach (int _ in shift.Play(90))
                foreach (var (_,rig,_) in shift.Guests())
                {
                    Assert.That(rig.Habit,Is.Not.Null);
                    ear=Mathf.Max(ear,Most(rig,SoftKind.Ear));
                }
            Assert.That(ear,Is.GreaterThan(5));
        });
    }
}
