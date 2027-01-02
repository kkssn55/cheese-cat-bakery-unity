using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        // The sails are part of the gingerbread mill GLB. Turn the four
        // original vanes as a rigid unit about its slightly tipped spindle.
        static readonly Vector3 Shaft=new Vector3(0,.118f,1).normalized;
        Transform sails;

#if UNITY_EDITOR
        internal static byte[] MillWeights(Mesh mill)
        {
            var v=mill.vertices;
            var moving=new byte[v.Length];
            for (int i=0;i<v.Length;i++)
            {
                // In this GLB the door and lintel stand proud of the facade
                // just below the spindle. Leave them on the fixed joint.
                Vector3 p=v[i];
                if (p.y>.25f && (p.y>.45f || Mathf.Abs(p.x)>.074f) &&
                    p.z+.118f*p.y>.314f) moving[i]=1;
            }
            return moving;
        }
#endif

        SkinnedMeshRenderer Mill(MeshRenderer source)
        {
            Transform frame=source.transform;
            sails=Anchor("Sails",frame);
            sails.localPosition=new Vector3(0,.63f,.3f);
            var mesh=Furnishing(source.GetComponent<MeshFilter>());
            var weights=new BoneWeight[mesh.vertexCount];
            var mask=new Color32[weights.Length];
            var moving=streetArt.millSails;
            for (int i=0;i<weights.Length;i++)
            {
                weights[i]=new BoneWeight { boneIndex0=moving[i], weight0=1 };
                // The shader uses the same mask to make the frosted sails
                // stand out against the roof. It follows the rotor through a full turn.
                mask[i]=new Color32((byte)(255*moving[i]),0,0,255);
            }
            mesh.bindposes=new[] { Matrix4x4.identity, sails.worldToLocalMatrix*frame.localToWorldMatrix };
            mesh.boneWeights=weights;
            mesh.colors32=mask;
            var skin=Anchor("Windmill",frame).gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;
            skin.bones=new[] { frame,sails };
            skin.quality=SkinQuality.Bone1;
            skin.rootBone=frame;
            skin.sharedMaterial=source.sharedMaterial;
            skin.sharedMaterial.SetFloat("_Mill",1);
            skin.localBounds=new Bounds(mesh.bounds.center,mesh.bounds.size*1.55f);
            skin.shadowCastingMode=ShadowCastingMode.Off;
            skin.receiveShadows=false;
            skin.updateWhenOffscreen=true;
            source.enabled=false;
            // Keep the turning tips in front of the projecting window sill.
            sails.localPosition+=.028f*Shaft;
            return skin;
        }
    }
}
