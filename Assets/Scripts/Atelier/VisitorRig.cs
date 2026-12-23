using UnityEngine;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        readonly VisitorRig[] guestMotion;
        public VisitorRig GuestRig(int i) => guestMotion[i];

        // Shop guests, window diners and employees share a standing skeleton.
        // Keep each model's original surface, UVs and import transform.
        public sealed class VisitorRig
        {
            readonly Transform head, spine, footL, footR, armL, armR, tail;
            readonly Vector3 sole, neck;
            readonly float height;
            // A small habit of this guest, shown now and then while standing.
            public CustomerKind? Habit;
            const int Root = 0, Chest = 1, Face = 2, Left = 3, Right = 4, HandL = 5, HandR = 6, Tip = 7;

            static float Ease(float low,float high,float v) =>
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(low,high,v));

            static BoneWeight Weight(Vector3 p)
            {
                float x = Mathf.Abs(p.x), y=p.y;
                // Front paws swing opposite their feet. Use the back of the body for
                // the tail so dark and light coats keep the same silhouette.
                float head = Ease(.37f,.49f,y);
                float hind = (1-Ease(.087f,.21f,y)) * (1-Ease(.09f,.24f,-p.z));
                float fore = Ease(.128f,.228f,x) * Ease(.11f,.21f,y) * (1-Ease(.32f,.408f,y));
                float trail = Ease(.136f,.245f,-p.z)*(1-Ease(.22f,.33f,y));
                float chest = Ease(.075f,.25f,y);
                if (head>0 && head>fore) return Joint(Face,Chest,head);
                if (trail>fore && trail>hind && trail>0) return Joint(Tip,Root,trail);
                if (hind>fore && hind>0) return Joint(p.x<0 ? Left : Right,Root,hind);
                if (fore>0) return Joint(p.x<0 ? HandL : HandR,Chest,fore);
                return Joint(Chest,Root,chest);
            }

            static BoneWeight Joint(int a,int b,float w) => new BoneWeight
            {
                boneIndex0 = w>=.5f ? a : b,
                boneIndex1 = w>=.5f ? b : a,
                weight0 = Mathf.Max(w,1-w), weight1 = Mathf.Min(w,1-w)
            };

            public VisitorRig(BakehouseView room,Transform visitor)
            {
                var part=visitor.GetComponentInChildren<MeshFilter>();
                var model=part.transform;
                var renderer=part.GetComponent<MeshRenderer>();
                var mesh=room.Furnishing(part);
                // The scarf cat is Z-up in its mesh, Y-up after its glTF node rotation.
                // Fit the joints and classify a scratch copy of the vertices in the
                // standing visitor's space. Bind poses keep the node transform exactly once.
                var toVisitor=visitor.worldToLocalMatrix*model.localToWorldMatrix;
                var vertices=mesh.vertices;
                var upright=new Bounds(toVisitor.MultiplyPoint3x4(vertices[0]),Vector3.zero);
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
                var bones=new[] { visitor, spine, head, footL, footR, armL, armR, tail };
                var bind=new Matrix4x4[bones.Length];
                for(int i=0;i<bind.Length;i++) bind[i]=bones[i].worldToLocalMatrix*model.localToWorldMatrix;
                var weights=new BoneWeight[vertices.Length];
                for(int i=0;i<vertices.Length;i++) weights[i]=Weight((vertices[i]-sole)/height);
                mesh.bindposes=bind;
                mesh.boneWeights=weights;
                var skin=Anchor("Customer coat",visitor).gameObject.AddComponent<SkinnedMeshRenderer>();
                skin.rootBone=visitor;
                skin.bones=bones;
                skin.sharedMesh=mesh;
                skin.sharedMaterial=renderer.sharedMaterial;
                skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                skin.receiveShadows=false;
                skin.localBounds=new Bounds(upright.center,upright.size*1.47f);
                renderer.enabled=false;
            }

            // What tells the five shop guests apart from above: hats turn with the head, the book
            // goes with its arm. Each piece is modelled on its own cat, with the origin between the
            // soles and the cat one unit tall. Put it on before the first Draw, while the joints rest.
            public void Wear(Transform item,CustomerKind whose)
            {
                item.SetParent(spine.parent,false);
                item.localPosition=sole;
                item.localScale=Vector3.one*height;
                item.SetParent(whose==CustomerKind.Reader ? armL :
                    whose==CustomerKind.School || whose==CustomerKind.Foodie ? spine : head,true);
            }

            void Step(Transform foot,float t,float intensity)
            {
                float swing = Mathf.Repeat(t,1);
                float contact = swing < .5f ? .5f - 2*swing : Mathf.SmoothStep(-.5f,.5f,swing*2-1);
                float lift = swing < .5f ? 0 : .054f * Mathf.Sin((2*swing-1)*Mathf.PI);
                foot.localPosition = sole + height*new Vector3(0,.08f+lift*intensity,.235f*contact*intensity);
            }

            // nod lowers the head. toward turns it to something in the room, in degrees from
            // straight ahead, as far as glance (0 to 1) asks for.
            public void Draw(float seconds,float progress,float attention,float pace,float joy,float holding,
                float nod=0,float toward=0,float glance=0)
            {
                float idle=Habit==null || pace>0 ? 0 : Mathf.Pow(Mathf.Max(0,Mathf.Sin(seconds*.83f+(int)Habit*1.9f)),5);
                float cycle=progress*6;
                Step(footL,cycle,pace);
                Step(footR,cycle+.5f,pace);
                float sway=Mathf.Cos(2*Mathf.PI*cycle)*pace;
                float bob=.011f*Mathf.Sin(seconds*3.9f)+.014f*pace*Mathf.Abs(sway)+.028f*joy;
                spine.localPosition=sole+Vector3.up*(height*(.18f+bob));
                spine.localRotation=Quaternion.Euler(4*pace,0,3*sway);
                head.localPosition=neck+Vector3.up*(height*bob);
                float sniff=Habit==CustomerKind.Foodie ? 9*idle : 0, tilt=Habit==CustomerKind.Reader ? 10*idle : 0;
                head.localRotation=Quaternion.Euler(-21-8*attention-8*joy+2*Mathf.Sin(seconds*2.7f)+nod-sniff,
                    Mathf.Lerp(-26*attention,Mathf.Clamp(toward,-40,40),glance),3*sway+2*Mathf.Sin(seconds*2.9f)+tilt);
                float wag=Habit==CustomerKind.School ? 7.4f : Habit==CustomerKind.Neighbour ? 2.6f : 4.9f;
                tail.localRotation=Quaternion.Euler(-6*joy,16*Mathf.Sin(seconds*wag)+4*sway,0);
                float tap=Habit==CustomerKind.Commuter ? 15*idle*Mathf.Abs(Mathf.Sin(seconds*8)) : 0;
                armL.localRotation=Quaternion.Euler(34*sway-53*holding,0,10*holding);
                armR.localRotation=Quaternion.Euler(-34*sway-53*holding-tap,0,-10*holding);
            }
        }
    }
}
