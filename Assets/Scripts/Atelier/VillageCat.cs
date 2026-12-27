using UnityEngine;
using UnityEngine.Rendering;
using static CheeseCat.Atelier.VillageJoints;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        // A village instance owns a copy of its skin. The customer in the shop
        // and the Oven Rush models never inherit these joints or materials.
        sealed class VillageCat
        {
            const float HelloSeconds=1.44f;
            readonly Transform[] joints=new Transform[Count];
            readonly Vector3 sole;
            readonly float height, reach, ankle, footZ;
            readonly int id;
            readonly bool carrying, small;
            readonly Transform model;
            readonly float[] boards;
            public readonly SkinnedMeshRenderer Skin;
            public readonly float Size;
            public float GreetedAt { get; private set; }=-10;
            int nearPaw;
            public float Reply { get; private set; }

            public VillageCat(BakehouseView room,int id,Transform walker,Material coat,float size)
            {
                this.id=id;
                Size=size;
                small=id<=1;
                carrying=id==5;
                var part=walker.GetComponentInChildren<MeshFilter>();
                model=part.transform;
                var mesh=room.Furnishing(part);
                var box=mesh.bounds;
                height=box.size.y;
                sole=box.center-Vector3.up*(height*.5f);
                reach=small ? .166f : id==3 ? .273f : .221f;
                ankle=small ? .053f : .042f;
                footZ=small ? -.035f : VillageFooting.FootZ;
                if (id==VillageSquare.BridgeWalker) boards=room.streetArt.bridgeLandings;
                joints[Pelvis]=model;
                Joint(Spine,Pelvis,"Chest",0,.18f,0);
                Joint(Head,Spine,"Look",0,carrying ? .47f : .519f,0);
                Joint(Tail,Pelvis,"Tail",0,.158f,small ? -.124f : -.164f);
                Joint(Tip,Tail,"Tail end",0,.177f,small ? -.22f : -.27f);
                for (int i=0;i<2;i++)
                {
                    int k=i*Mirror, sign=i==0 ? -1 : 1;
                    string side=i==0 ? " L" : " R";
                    float x=sign*(small ? .079f : .112f);
                    Joint(Hip+k,Pelvis,"Hip"+side,x,.193f,footZ);
                    Joint(Knee+k,Hip+k,"Knee"+side,x,.116f,footZ);
                    Joint(Ankle+k,Knee+k,"Paw"+side,x,ankle,footZ);
                    Joint(Shoulder+k,Spine,"Shoulder"+side,sign*reach,.361f,ArmZ(id));
                    Joint(Elbow+k,Shoulder+k,"Elbow"+side,sign*(reach+.052f),.285f,ArmZ(id)+.011f);
                }
                var bind=new Matrix4x4[joints.Length];
                for (int i=0;i<bind.Length;i++) bind[i]=joints[i].worldToLocalMatrix*model.localToWorldMatrix;
                mesh.bindposes=bind;
                mesh.boneWeights=room.streetArt.Coat(id,mesh.vertexCount);
                Skin=Anchor("Neighbour",model).gameObject.AddComponent<SkinnedMeshRenderer>();
                Skin.sharedMesh=mesh;
                Skin.bones=joints;
                Skin.quality=SkinQuality.Bone4;
                Skin.rootBone=model;
                Skin.sharedMaterial=coat;
                Skin.localBounds=new Bounds(box.center,box.size*1.7f);
                Skin.shadowCastingMode=ShadowCastingMode.Off;
                Skin.receiveShadows=false;
                Skin.updateWhenOffscreen=true;
                part.GetComponent<MeshRenderer>().enabled=false;
            }

            void Joint(int slot,int parent,string name,float x,float y,float z)
            {
                var bone=Anchor(name,model);
                bone.localPosition=sole+height*new Vector3(x,y,z);
                if (parent!=Pelvis) bone.SetParent(joints[parent],true);
                joints[slot]=bone;
            }

            public void Greet(float clock)
            {
                // Repeated taps must not snap a raised paw back to its side.
                if (clock-GreetedAt<HelloSeconds) return;
                GreetedAt=clock;
                // Pick the paw facing the camera once, before the resident turns.
                nearPaw=model.forward.x>0 ? -1 : 1;
            }

            void Step(int side,float phase,GuestLine.Spot path)
            {
                // A planted paw travels backwards in local space exactly as fast
                // as the root advances. Only the returning leg clears the boards.
                float u=Mathf.Repeat(side==0 ? phase : phase+.5f,1);
                float contact=u<.5f ? .5f-2*u : Mathf.SmoothStep(-.5f,.5f,u*2-1);
                float kick=u<.5f ? 0 : Mathf.Sin((2*u-1)*Mathf.PI)*path.Pace;
                float stride=boards!=null ? VillageSquare.CrossingStride : id==5 ? .52f : .508f;
                float along=.5f*stride*contact*path.Pace;
                float offset=boards==null ? 0 :
                    VillageFooting.Height(boards,phase,side!=0)-VillageSquare.Deck(path.Z);
                float forward=along/Size;
                float knee=kick*36;
                var thigh=joints[Hip+side];
                thigh.localRotation=Quaternion.Euler(-forward*213-knee*.5f,0,0);
                joints[Knee+side].localRotation=Quaternion.Euler(knee,0,0);
                // Solve the planted end in model space after the hip and knee.
                var paw=joints[Ankle+side];
                var foot=sole+height*new Vector3((side==0 ? -1 : 1)*(small ? .079f : .112f),
                    ankle+.068f*kick+offset/Size,footZ+forward);
                paw.position=model.TransformPoint(foot);
                paw.rotation=model.rotation*Quaternion.Euler(-12*kick,0,0);
            }

            public void Draw(GuestLine.Spot path,float clock)
            {
                float phase=path.Steps*6;
                Step(0,phase,path);
                Step(Mirror,phase,path);
                float time=clock+id*1.67f;
                float swing=Mathf.Cos(2*Mathf.PI*phase)*path.Pace;
                float greeting=VillageSquare.Greeting(id,clock);
                float hello=VillageSquare.Wave(clock-GreetedAt,HelloSeconds);
                Reply=Mathf.Max(greeting,hello);
                float breath=.009f*Mathf.Sin(time*3.1f);
                float lift=breath+.02f*Mathf.Abs(swing)+.018f*Reply;
                joints[Spine].localPosition=sole+height*new Vector3(.016f*swing,.18f+lift,0);
                // Turn the chest part way before raising the near paw. The
                // head can then turn toward a visitor without hiding the arm.
                float look=Mathf.Clamp(BakerPath.Delta(path.Yaw,0),-97,97);
                float turn=look*(carrying ? .15f*hello : .32f*Reply+.08f*hello);
                joints[Spine].localRotation=Quaternion.Euler(3*path.Pace,turn,4*swing-4*Reply);
                float nod=Reply*Mathf.Sin(time*11);
                joints[Head].localRotation=Quaternion.Euler(-26-5*Reply+8*nod+2*Mathf.Sin(time*2.7f),
                    look*(.32f+.14f*hello+.02f*greeting),-2*swing+3*Mathf.Sin(time*2.9f)+6*Reply);
                joints[Tail].localRotation=Quaternion.Euler(-10*Reply,21*Mathf.Sin(time*3.7f)+5*swing,0);
                joints[Tip].localRotation=Quaternion.Euler(9*Mathf.Sin(time*5.1f),19*Mathf.Sin(time*3.7f-1.1f),0);
                if (carrying) return; // The baker nods, keeping both paws on the cheese.
                for (int side=0;side<=Mirror;side+=Mirror)
                {
                    int sign=side==0 ? -1 : 1;
                    // A tap during a neighbour's greeting can reach the other
                    // paw. Let each finish its own motion through the overlap.
                    int hand=id%2==0 ? -1 : 1;
                    float wave=Mathf.Max(sign==hand ? greeting : 0,sign==nearPaw ? hello : 0);
                    float flick=Mathf.Sin(time*14)*wave;
                    // The kitten's paw starts behind its belly. Lift it higher
                    // for a clear silhouette without pulling the bigger coats.
                    float liftArm=small ? 54 : 40;
                    joints[Shoulder+side].localRotation=Quaternion.Euler(
                        sign*34*swing*(1-wave)-25*wave+5*flick,sign*42*wave,sign*(7+liftArm*wave));
                    joints[Elbow+side].localRotation=Quaternion.Euler(
                        -9-16*Mathf.Abs(swing)*(1-wave)-11*wave+15*flick,sign*5*wave,sign*(15*wave+38*flick));
                }
            }
        }
    }
}
