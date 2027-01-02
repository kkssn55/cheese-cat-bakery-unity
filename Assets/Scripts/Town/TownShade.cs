using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    // One silhouette of the actual roofs and foliage. Reuse it for every pan,
    // zoom and night level, rebuilding only for construction or context loss.
    sealed class TownShade
    {
        readonly Material stamp, ground;
        readonly RenderTexture atlas;
        readonly MeshFilter[] casters;

        public TownShade(Shader brush, Material ground, MeshFilter[] casters, float z, float span)
        {
            this.casters=casters;
            this.ground=ground;
            var extent=new Vector4(0,z,1/span,1/span);
            ground.SetVector("_Extent",extent);
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
            stamp=new Material(brush) { name="Outdoor shadow pass" };
            stamp.SetFloat("_Cast",1);
            stamp.SetVector("_Extent",extent);
            atlas=new RenderTexture(1024,1024,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
            {
                name="Shade under village trees", wrapMode=TextureWrapMode.Clamp,
                useMipMap=true, autoGenerateMips=false, filterMode=FilterMode.Trilinear
            };
        }

        public void Refresh(bool changed=false)
        {
            if (!atlas || (!changed && atlas.IsCreated())) return;
            if (!atlas.IsCreated() && !atlas.Create()) return;
            using (var shadow=new CommandBuffer { name="Project the village once" })
            {
                shadow.SetRenderTarget(atlas);
                shadow.ClearRenderTarget(false,true,Color.black);
                foreach (var caster in casters)
                    if (caster.gameObject.activeInHierarchy)
                        shadow.DrawMesh(caster.sharedMesh,caster.transform.localToWorldMatrix,stamp);
                shadow.GenerateMips(atlas);
                Graphics.ExecuteCommandBuffer(shadow);
            }
            ground.SetTexture("_Shade",atlas);
        }

        public void Dispose()
        {
            if (!atlas) return;
            atlas.Release();
            if (Application.isPlaying) { Object.Destroy(atlas); Object.Destroy(stamp); }
            else { Object.DestroyImmediate(atlas); Object.DestroyImmediate(stamp); }
        }
    }
}
