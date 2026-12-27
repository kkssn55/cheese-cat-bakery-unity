using UnityEngine;
#if UNITY_EDITOR
using System.Collections.Generic;
using static CheeseCat.Atelier.VillageJoints;
#endif

namespace CheeseCat.Atelier
{
    static class VillageJoints
    {
        public const int Pelvis=0, Spine=1, Head=2, Tail=3, Tip=4;
        public const int Hip=5, Knee=6, Ankle=7, Shoulder=8, Elbow=9, Mirror=5, Count=15;
        // The kittens' paws rest far enough back to clear the round belly.
        // The neighbour in glasses holds both paws in front, by the bow tie.
        public static float ArmZ(int cat) => cat<2 ? -.028f : cat==3 ? .08f : .016f;
    }

    // Bake the influences into the build copy of Main. No GLB edits or triangle
    // walks on the phone. Each joint index fits in four bits.
    [System.Serializable]
    sealed class VillageBinding
    {
        [SerializeField] int[] joints;
        [SerializeField] Vector4[] strength;

        public BoneWeight[] Weights(int count)
        {
            if (joints.Length!=count || strength.Length!=count)
                throw new System.InvalidOperationException("Wrong village coat");
            var result=new BoneWeight[count];
            for (int i=0;i<count;i++)
            {
                int j=joints[i];
                Vector4 w=strength[i];
                result[i]=new BoneWeight
                {
                    boneIndex0=j&15, boneIndex1=(j>>4)&15, boneIndex2=(j>>8)&15, boneIndex3=j>>12,
                    weight0=w.x, weight1=w.y, weight2=w.z, weight3=w.w
                };
            }
            return result;
        }

#if UNITY_EDITOR
        // Measured across the six original coats, in units of standing height.
        static readonly float[] Arms={ .14f,.15f,.22f,.25f,.216f,.24f };
        static readonly float[] Tails={ .115f,.168f,.209f,.21f,.225f,.161f };
        static float Blend(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

        static void Fit(int id,Vector3 p,float[] weights,int start)
        {
            bool small=id<2, carrying=id==5;
            int side=p.x<0 ? 0 : Mirror;
            float x=Mathf.Abs(p.x), y=p.y;
            float foot=Blend(small ? .122f : .089f,small ? .058f : .033f,y);
            float shin=Blend(.18f,small ? .096f : .075f,y);
            // Keep the centre of the belly on the pelvis as the legs separate.
            float leg=Blend(small ? .196f : .167f,small ? .08f : .058f,y)
                     *Blend(.005f,.06f,x)*(1-.68f*Blend(.13f,.232f,Mathf.Abs(p.z)));
            float arm=Arms[id];
            float fore=carrying ? 0 : Blend(arm-.012f,arm+.064f,x)*Blend(.095f,.195f,y)
                         *Blend(.415f,.299f,y)*(1-Blend(.084f,.18f,Mathf.Abs(p.z-ArmZ(id))));
            float head=carrying ? Blend(.339f,.453f,y-.023f*Blend(.175f,.28f,p.z)) :
                Blend(.335f,small ? .466f : .434f,y);
            float root=Tails[id];
            float trail=(id==0 ? .65f : 1)*Blend(root-.03f,root+.069f,-p.z)*Blend(.325f,.224f,y);
            float tip=Blend(root+.013f,root+(id==0 ? .05f : .105f),-p.z);
            weights[start+Tail]=trail*(1-tip);
            weights[start+Tip]=trail*tip;
            weights[start+Head]=(1-trail)*head;
            float upper=(1-trail)*(1-head);
            float elbow=Blend(.33f,.22f,y);
            weights[start+Elbow+side]=upper*fore*elbow;
            weights[start+Shoulder+side]=upper*fore*(1-elbow);
            float body=upper*(1-fore);
            weights[start+Ankle+side]=body*leg*foot;
            weights[start+Knee+side]=body*leg*(1-foot)*shin;
            weights[start+Hip+side]=body*leg*(1-foot)*(1-shin);
            float chest=Blend(.118f,.29f,y);
            weights[start+Spine]=body*(1-leg)*chest;
            weights[start+Pelvis]=body*(1-leg)*(1-chest);
        }

        public static VillageBinding Bake(GameObject model,int id)
        {
            var mesh=model.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            var v=mesh.vertices;
            var box=mesh.bounds;
            var sole=box.center-Vector3.up*box.extents.y;
            var shared=new Dictionary<Vector3,int>();
            var row=new int[v.Length];
            var weights=new float[v.Length*Count];
            for (int i=0;i<v.Length;i++)
            {
                // UV seams duplicate vertices. Give both copies exactly the same pose.
                if (!shared.TryGetValue(v[i],out int index))
                {
                    index=shared.Count;
                    shared.Add(v[i],index);
                    Fit(id,(v[i]-sole)/box.size.y,weights,index*Count);
                }
                row[i]=index;
            }

            // Diffuse across connected edges only. Whiskers, the bow and the
            // little space between a paw and a tail retain separate weights.
            int[] corners=mesh.triangles;
            var degree=new int[shared.Count];
            for (int i=0;i<corners.Length;i++)
            {
                corners[i]=row[corners[i]];
                degree[corners[i]]+=2;
            }
            var around=new float[shared.Count*Count];
            for (int pass=0;pass<4;pass++)
            {
                System.Array.Clear(around,0,around.Length);
                for (int i=0;i<corners.Length;i+=3)
                {
                    int a=corners[i]*Count, b=corners[i+1]*Count, c=corners[i+2]*Count;
                    for (int k=0;k<Count;k++)
                    {
                        around[a+k]+=weights[b+k]+weights[c+k];
                        around[b+k]+=weights[c+k]+weights[a+k];
                        around[c+k]+=weights[a+k]+weights[b+k];
                    }
                }
                for (int i=0;i<degree.Length;i++)
                {
                    if (degree[i]==0) continue;
                    float factor=.6f/degree[i];
                    for (int j=i*Count;j<(i+1)*Count;j++) weights[j]=.4f*weights[j]+factor*around[j];
                }
            }
            var result=new VillageBinding { joints=new int[v.Length], strength=new Vector4[v.Length] };
            for (int i=0;i<v.Length;i++)
            {
                int at=row[i]*Count;
                var top=Vector4.zero;
                int code=0;
                for (int j=0;j<Count;j++)
                {
                    float w=weights[at+j];
                    for (int k=0;k<4;k++)
                    {
                        if (w<=top[k]) continue;
                        for (int l=3;l>k;l--) top[l]=top[l-1];
                        top[k]=w;
                        int bits=k*4, mask=(1<<bits)-1;
                        code=(code&mask)|(j<<bits)|(((code&~mask)<<4)&65535);
                        break;
                    }
                }
                result.strength[i]=top/(top.x+top.y+top.z+top.w);
                result.joints[i]=code;
            }
            return result;
        }
#endif
    }
}
