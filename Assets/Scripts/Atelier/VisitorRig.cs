using System.Collections.Generic;
using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        readonly VisitorRig[] guestMotion;
        // The figures in line of the practice rounds.
        readonly VisitorRig[,] waiterMotion;
        int rigs;
        public VisitorRig GuestRig(int i) => guestMotion[i];
        public VisitorRig WaiterRig(int look,int copy) => waiterMotion[look,copy];
        // Less motion: ears, clothes and bags stay as they were modelled.
        public bool Still { get; set; }

        // Shop guests, window diners and employees share a standing skeleton.
        // Keep each model's original surface, UVs and import transform.
        public sealed class VisitorRig
        {
            readonly Transform head, spine, footL, footR, armL, armR, tail;
            readonly Vector3 sole, neck;
            readonly float height;
            readonly Bounds upright;
            // The same cat a second time wears the skins that were worked out for the first one.
            readonly VisitorRig twin;
            readonly List<SkinnedMeshRenderer> skins=new List<SkinnedMeshRenderer>();
            readonly BakehouseView room;
            readonly Transform visitor;
            // The joints that carry the skin and where each one rests.
            readonly Transform[] joints;
            readonly Vector3[] home;
            // A small habit of this guest, shown now and then while standing.
            public CustomerKind? Habit;
            // Every step carries the cat this far on, in heights: a planted paw stays where it is.
            public const float StepLength=.235f;
            public float Height => height*visitor.localScale.x;
            const int Root = 0, Chest = 1, Face = 2, Left = 3, Right = 4, HandL = 5, HandR = 6, Tip = 7;

            static float Ease(float low,float high,float v) =>
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(low,high,v));

            // Every point is shared out from the head down: what one part leaves goes to the next,
            // so the skin has no seam where two parts meet.
            static BoneWeight Weight(Vector3 p)
            {
                float x=Mathf.Abs(p.x), y=p.y, left=1;
                float Take(float share)
                {
                    share*=left;
                    left-=share;
                    return share;
                }
                float head=Take(Ease(.37f,.49f,y));
                // The tail by its depth: some curl round to the side, where the paws are.
                float trail=Take(Ease(.136f,.245f,-p.z)*(1-Ease(.27f,.37f,y)));
                // Front paws swing opposite their feet.
                float fore=Take(Ease(.128f,.228f,x)*Ease(.11f,.21f,y)*(1-Ease(.32f,.408f,y))*(1-Ease(.10f,.17f,-p.z)));
                // A round belly hangs over the feet and stays with the body.
                float thigh=Mathf.Lerp(.21f,.13f,Ease(.15f,.24f,p.z));
                float hind=Take((1-Ease(thigh*.41f,thigh,y))*(1-Ease(.09f,.24f,-p.z))), right=Ease(-.035f,.035f,p.x);
                float chest=Take(Ease(.075f,.25f,y));
                Give(head,Face);
                Give(trail,Tip);
                Give(fore,p.x<0 ? HandL : HandR);
                Give(hind*(1-right),Left);
                Give(hind*right,Right);
                Give(chest,Chest);
                Give(left,Root);
                return Most();
            }
            // The skin keeps what it had of its joints and gives a share to one loose part.
            static BoneWeight Share(BoneWeight w,int part,float pull)
            {
                if (pull<=0) return w;
                Give(pull,part);
                Give(w.weight0*(1-pull),w.boneIndex0);
                Give(w.weight1*(1-pull),w.boneIndex1);
                Give(w.weight2*(1-pull),w.boneIndex2);
                Give(w.weight3*(1-pull),w.boneIndex3);
                return Most();
            }
            // Thousands of points are shared out when the shop opens, so nothing is allocated for one:
            // the shares of a point are kept here, the strongest first, and the first four count.
            static readonly float[] shares=new float[8];
            static readonly int[] takers=new int[8];
            static int given;
            static void Give(float share,int joint)
            {
                int i=given++;
                for (;i>0 && shares[i-1]<share;i--)
                {
                    shares[i]=shares[i-1];
                    takers[i]=takers[i-1];
                }
                shares[i]=share;
                takers[i]=joint;
            }
            static BoneWeight Most()
            {
                float sum=shares[0]+shares[1]+shares[2]+shares[3];
                given=0;
                return new BoneWeight
                {
                    weight0=shares[0]/sum, boneIndex0=takers[0], weight1=shares[1]/sum, boneIndex1=takers[1],
                    weight2=shares[2]/sum, boneIndex2=takers[2], weight3=shares[3]/sum, boneIndex3=takers[3]
                };
            }

            // An ear, a scarf end or a bag: one more joint, hung from the skin around its hinge.
            public sealed class Loose
            {
                public readonly SoftPart Part;
                public readonly Transform Joint;
                // How far it leans now, in degrees: away from the body and to the side.
                public float Out { get; internal set; }
                public float Side { get; internal set; }
                internal readonly BoneWeight carrier;
                internal readonly Vector3 hinge, way, outward, sideward;
                internal readonly float length;
                internal SoftTip tip;
                readonly Vector3 outAxis, sideAxis;
                internal Loose(SoftPart part,Transform joint,BoneWeight carrier,Vector3 hinge,float height)
                {
                    Part=part;
                    Joint=joint;
                    this.carrier=carrier;
                    this.hinge=hinge;
                    length=part.Length*height;
                    way=new Vector3(part.TipX-part.X,part.TipY-part.Y,part.TipZ-part.Z).normalized;
                    outward=Vector3.ProjectOnPlane(new Vector3(part.OutX,part.OutY,part.OutZ),way).normalized;
                    // Ears lean to the face and back, everything else across its own width.
                    sideward=Vector3.Cross(way,outward);
                    if (Vector3.Dot(sideward,part.Kind==SoftKind.Ear ? Vector3.forward : Vector3.right)<0) sideward=-sideward;
                    outAxis=Vector3.Cross(way,outward);
                    sideAxis=Vector3.Cross(way,sideward);
                }
                internal Quaternion Lean(float outwards,float sideways) =>
                    Quaternion.AngleAxis(outwards,outAxis)*Quaternion.AngleAxis(sideways,sideAxis);
            }
            readonly List<Loose> loose=new List<Loose>();
            public IReadOnlyList<Loose> Soft => loose;
            public Transform Body => visitor;
            readonly int seed;
            float before=float.NaN;

            public VisitorRig(BakehouseView room,Transform visitor,VisitorRig twin=null)
            {
                this.room=room;
                this.visitor=visitor;
                this.twin=twin;
                seed=room.rigs++;
                var part=visitor.GetComponentInChildren<MeshFilter>();
                var model=part.transform;
                var renderer=part.GetComponent<MeshRenderer>();
                var mesh=twin==null ? room.Furnishing(part) : null;
                // The scarf cat is Z-up in its mesh, Y-up after its glTF node rotation.
                // Fit the joints and classify a scratch copy of the vertices in the
                // standing visitor's space. Bind poses keep the node transform exactly once.
                var toVisitor=visitor.worldToLocalMatrix*model.localToWorldMatrix;
                var vertices=twin==null ? mesh.vertices : System.Array.Empty<Vector3>();
                upright=twin==null ? new Bounds(toVisitor.MultiplyPoint3x4(vertices[0]),Vector3.zero) : twin.upright;
                for (int i=0;i<vertices.Length;i++)
                {
                    vertices[i]=toVisitor.MultiplyPoint3x4(vertices[i]);
                    upright.Encapsulate(vertices[i]);
                }
                height=upright.size.y;
                sole=upright.center-Vector3.up*(height*.5f);
                Transform At(string name,float y,float z=0,float x=0)
                {
                    var joint=Anchor(name,visitor);
                    joint.localPosition=sole+new Vector3(x,y,z)*height;
                    return joint;
                }
                spine=At("Breath",.18f);
                head=At("Look",.63f);
                neck=head.localPosition;
                footL=At("Step L",.08f);
                footR=At("Step R",.08f);
                armL=At("Arm L",.33f,.03f,-.162f);
                armR=At("Arm R",.33f,.03f,.162f);
                tail=At("Tail",.18f,-.135f);
                joints=new[] { visitor, spine, head, footL, footR, armL, armR, tail };
                home=System.Array.ConvertAll(joints,j => j==visitor ? Vector3.zero : j.localPosition);
                var parts=SoftBody.Of(visitor.name);
                foreach (var one in parts) Hang(one,Weight(new Vector3(one.X,one.Held,one.Z)));
                var weights=new BoneWeight[vertices.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    var p=(vertices[i]-sole)/height;
                    int most=0;
                    float pull=0;
                    for (int k=0;k<parts.Length;k++)
                    {
                        float v=parts[k].Pull(p.x,p.y,p.z);
                        if (v>pull) { pull=v; most=k; }
                    }
                    weights[i]=Share(Weight(p),joints.Length+most,pull);
                }
                Dress("Customer coat",mesh,model,renderer,weights,0,upright);
            }

            void Hang(SoftPart part,BoneWeight carrier)
            {
                var hinge=sole+new Vector3(part.X,part.Y,part.Z)*height;
                var joint=Anchor(part.Name,visitor);
                joint.localPosition=hinge;
                loose.Add(new Loose(part,joint,carrier,hinge,height));
            }

            // Draw the surface with the joints and the loose parts from first on, all at rest now.
            void Dress(string name,Mesh mesh,Transform model,Renderer renderer,BoneWeight[] weights,int first,Bounds box)
            {
                var bones=new List<Transform>(joints);
                for (int i=first;i<loose.Count;i++) bones.Add(loose[i].Joint);
                if (twin==null)
                {
                    mesh.bindposes=bones.ConvertAll(b => b.worldToLocalMatrix*model.localToWorldMatrix).ToArray();
                    mesh.boneWeights=weights;
                }
                else mesh=twin.skins[skins.Count].sharedMesh;
                var skin=Anchor(name,visitor).gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.rootBone=visitor;
                skin.bones=bones.ToArray();
                skin.sharedMesh=mesh;
                skin.sharedMaterial=renderer.sharedMaterial;
                // Up to four joints meet in the skin, also where the device's own setting is two.
                skin.quality=SkinQuality.Bone4;
                skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                skin.receiveShadows=false;
                skin.localBounds=twin==null ? new Bounds(box.center,box.size*1.47f) : twin.skins[skins.Count].localBounds;
                skins.Add(skin);
                renderer.enabled=false;
            }

            // What tells the five shop guests apart from above: hats turn with the head, the book
            // goes with its arm. Each piece is modelled on its own cat, with the origin between the
            // soles and the cat one unit tall. Its loose ends swing by themselves. Put it on before
            // the first Draw, while the joints rest.
            public void Wear(Transform item,CustomerKind whose)
            {
                item.SetParent(visitor,false);
                item.localPosition=sole;
                item.localScale=Vector3.one*height;
                var part=item.GetComponent<MeshFilter>();
                var mesh=twin==null ? room.Furnishing(part) : null;
                int holder=whose==CustomerKind.Reader ? HandL :
                    whose==CustomerKind.School || whose==CustomerKind.Foodie ? Chest : Face;
                var parts=SoftBody.Worn(whose);
                int first=loose.Count;
                var toVisitor=visitor.worldToLocalMatrix*item.localToWorldMatrix;
                var points=twin==null ? mesh.vertices : System.Array.Empty<Vector3>();
                var paint=twin==null ? mesh.colors : System.Array.Empty<Color>();
                var box=twin==null ? new Bounds(toVisitor.MultiplyPoint3x4(points[0]),Vector3.zero) : upright;
                BoneWeight On(Vector3 p,bool silk,int from)
                {
                    // Two quarters of a brim can meet at a point. A ribbon lies on top of them.
                    var w=new BoneWeight { boneIndex0=holder, weight0=1 };
                    float sum=0, over=0;
                    int ribbon=0;
                    for (int k=0;k<parts.Length;k++)
                    {
                        float v=parts[k].Pull(p.x,p.y,p.z,silk);
                        if (parts[k].Silk) { if (v>over) { over=v; ribbon=k; } continue; }
                        if (v<=0) continue;
                        w=sum==0 ? new BoneWeight { boneIndex0=from+k, weight0=1 } : Share(w,from+k,v/(sum+v));
                        sum+=v;
                    }
                    if (sum>0) w=Share(w,holder,1-sum);
                    return Share(w,from+ribbon,over);
                }
                // A ribbon hangs from the brim below its middle, everything else from the joint itself.
                foreach (var one in parts)
                    Hang(one,!one.Silk ? new BoneWeight { boneIndex0=holder, weight0=1 } :
                        On(new Vector3(one.X+one.TipX,one.Y+one.TipY,one.Z+one.TipZ)*.5f,false,joints.Length+first));
                var weights=new BoneWeight[points.Length];
                for (int i=0;i<points.Length;i++)
                {
                    var p=toVisitor.MultiplyPoint3x4(points[i]);
                    box.Encapsulate(p);
                    weights[i]=On((p-sole)/height,paint.Length>0 && SoftBody.IsSilk(paint[i].r,paint[i].g),joints.Length);
                }
                Dress(item.name+" worn",mesh,item,item.GetComponent<Renderer>(),weights,first,box);
            }

            void Step(Transform foot,float t,float intensity)
            {
                float swing = Mathf.Repeat(t,1);
                float contact = swing < .5f ? .5f - 2*swing : Mathf.SmoothStep(-.5f,.5f,swing*2-1);
                float lift = swing < .5f ? 0 : .054f * Mathf.Sin((2*swing-1)*Mathf.PI);
                foot.localPosition = sole + height*new Vector3(0,.08f+lift*intensity,StepLength*contact*intensity);
            }

            // How far the back is down, 0 to 1. It takes about a second to sink or to straighten up, however
            // fast the mood turns, so that nothing the guest wears is jerked. stood: 1 for somebody who
            // stands, 0 a quarter of a second after the first step.
            float low, lowering, stood;
            void Sink(float goal,float pace,float passed)
            {
                if (room.Still || !(passed>=0 && passed<.25f)) { low=goal; lowering=0; stood=1-pace; return; }
                stood=Mathf.MoveTowards(stood,1-pace,passed*4);
                const float quick=4;
                float off=low-goal, push=(lowering+quick*off)*passed, fade=Mathf.Exp(-quick*passed);
                low=goal+(off+push)*fade;
                lowering=(lowering-quick*push)*fade;
            }

            // nod lowers the head. toward turns it to something in the room, in degrees from
            // straight ahead, as far as glance (0 to 1) asks for.
            // mood, -1 to 1, is how the wait or the bread went. The ears show it, and below 0 so does the
            // whole cat: the back sinks forward and the weight goes from one leg to the other.
            public void Draw(float seconds,float progress,float attention,float pace,float joy,float holding,
                float nod=0,float toward=0,float glance=0,float mood=0)
            {
                float idle=Habit==null || pace>0 ? 0 : Mathf.Pow(Mathf.Max(0,Mathf.Sin(seconds*.83f+(int)Habit*1.9f)),5);
                float cycle=progress*6;
                Step(footL,cycle,pace);
                Step(footR,cycle+.5f,pace);
                float sway=Mathf.Cos(2*Mathf.PI*cycle)*pace;
                float bob=.011f*Mathf.Sin(seconds*3.9f)+.014f*pace*Mathf.Abs(sway)+.028f*joy;
                Sink(Mathf.Max(0,-mood),pace,seconds-before);
                float sag=Mathf.Max(0,low), shift=room.Still ? 0 : sag*stood*Mathf.Sin(seconds*1.25f);
                var slump=Quaternion.Euler(11*sag,0,6*shift);
                spine.localPosition=sole+Vector3.up*(height*(.18f+bob-.014f*sag));
                spine.localRotation=Quaternion.Euler(4*pace,0,3*sway)*slump;
                // Head and arms sit on the shoulders and go where the back takes them.
                Vector3 Carried(int joint) => slump*(home[joint]-home[Chest])-(home[joint]-home[Chest])-Vector3.up*(height*.014f*sag);
                head.localPosition=neck+Vector3.up*(height*bob)+Carried(Face);
                armL.localPosition=home[HandL]+Carried(HandL);
                armR.localPosition=home[HandR]+Carried(HandR);
                float sniff=Habit==CustomerKind.Foodie ? 9*idle : 0, tilt=Habit==CustomerKind.Reader ? 10*idle : 0;
                head.localRotation=Quaternion.Euler(-21-8*attention-8*joy+2*Mathf.Sin(seconds*2.7f)+nod-sniff,
                    Mathf.Lerp(-26*attention,Mathf.Clamp(toward,-40,40),glance),3*sway+2*Mathf.Sin(seconds*2.9f)+tilt+5*shift);
                float wag=Habit==CustomerKind.School ? 7.4f : Habit==CustomerKind.Neighbour ? 2.6f : 4.9f;
                tail.localRotation=Quaternion.Euler(-6*joy,16*Mathf.Sin(seconds*wag)+4*sway,0);
                float tap=Habit==CustomerKind.Commuter ? 15*idle*Mathf.Abs(Mathf.Sin(seconds*8)) : 0;
                armL.localRotation=Quaternion.Euler(34*sway-53*holding,0,10*holding);
                armR.localRotation=Quaternion.Euler(-34*sway-53*holding-tap,0,-10*holding);
                Swing(seconds,Mathf.Max(attention,joy),pace,sway,mood);
            }

            // Ears, clothes and bags follow what the joints have just done, late and with some spring.
            void Swing(float seconds,float attention,float pace,float sway,float mood)
            {
                float passed=float.IsNaN(before) ? -1 : seconds-before;
                before=seconds;
                int flick=pace>0 || room.Still ? 0 : SoftBody.Flick(seconds,seed);
                float size=visitor.lossyScale.x;
                foreach (var one in loose)
                {
                    var part=one.Part;
                    Carry(one,out var at,out var turn);
                    float wantOut=part.Kick*pace*Mathf.Abs(sway), wantSide=0;
                    if (part.Kind==SoftKind.Ear)
                    {
                        bool mine=flick!=0 && flick*part.X>0;
                        wantOut=SoftBody.EarOut(mood,attention)+(mine ? SoftBody.FlickOut : 0);
                        wantSide=SoftBody.EarForward(mood,attention)+(mine ? SoftBody.FlickBack : 0);
                    }
                    float reach=one.length*size, longer=1;
                    var goal=at+turn*(one.Lean(wantOut,wantSide)*one.way)*reach;
                    if (room.Still)
                    {
                        one.tip.Rest(goal.x,goal.y,goal.z);
                        one.Out=one.Side=0;
                    }
                    else
                    {
                        one.tip.Follow(goal.x,goal.y,goal.z,passed,part.Hertz,part.Damping,part.Drag);
                        var arm=Quaternion.Inverse(turn)*(new Vector3(one.tip.X,one.tip.Y,one.tip.Z)-at)/reach;
                        float along=Vector3.Dot(arm,one.way), ahead=Mathf.Max(.35f,along);
                        one.Out=SoftBody.Lean(Mathf.Atan2(Vector3.Dot(arm,one.outward),ahead)*Mathf.Rad2Deg,part.In,part.Out);
                        one.Side=SoftBody.Lean(Mathf.Atan2(Vector3.Dot(arm,one.sideward),ahead)*Mathf.Rad2Deg,part.Side,part.Side);
                        longer+=SoftBody.Lean(along-1,part.Give,part.Give);
                    }
                    one.Joint.SetPositionAndRotation(at,turn*one.Lean(one.Out,one.Side));
                    one.Joint.localScale=new Vector3(1/Mathf.Sqrt(longer),longer,1/Mathf.Sqrt(longer));
                }
            }

            // Where the skin at the hinge is now and how it is turned.
            void Carry(Loose one,out Vector3 at,out Quaternion turn)
            {
                var sum=Vector3.zero;
                var q=new Quaternion(0,0,0,0);
                void Add(int bone,float w)
                {
                    if (w<=0) return;
                    bool own=bone<joints.Length;
                    var joint=own ? joints[bone] : loose[bone-joints.Length].Joint;
                    sum+=joint.TransformPoint(one.hinge-(own ? home[bone] : loose[bone-joints.Length].hinge))*w;
                    var r=joint.rotation;
                    if (Quaternion.Dot(q,r)<0) w=-w;
                    q=new Quaternion(q.x+r.x*w,q.y+r.y*w,q.z+r.z*w,q.w+r.w*w);
                }
                Add(one.carrier.boneIndex0,one.carrier.weight0);
                Add(one.carrier.boneIndex1,one.carrier.weight1);
                Add(one.carrier.boneIndex2,one.carrier.weight2);
                Add(one.carrier.boneIndex3,one.carrier.weight3);
                at=sum;
                turn=Quaternion.Normalize(q);
            }
        }
    }
}
