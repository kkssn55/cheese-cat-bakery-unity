using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    public sealed partial class BakehouseView
    {
        // Capture the six residents and the mill after Unity updates the bones.
        // The terrain, roofs and plants use the original one-shot TownShade.
        sealed class VillageFootprints
        {
            const CameraEvent When=CameraEvent.BeforeForwardOpaque;
            readonly Camera camera;
            readonly RenderTexture mask;
            readonly Material graphite;
            readonly CommandBuffer projection;
            bool attached;

            public VillageFootprints(Camera camera,Material ground,Material bridge,VillageCat[] cats,
                SkinnedMeshRenderer mill)
            {
                if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return;
                this.camera=camera;
                var extent=ground.GetVector("_Extent");
                graphite=new Material(ground.shader) { name="Moving paws" };
                graphite.SetVector("_Extent",extent);
                graphite.SetFloat("_Cast",2);
                graphite.SetInt("_Under",(int)BlendMode.One);
                graphite.SetInt("_Overlap",(int)BlendOp.Max);
                var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                    ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
                mask=new RenderTexture(512,512,0,format,RenderTextureReadWrite.Linear)
                {
                    name="Paws and tails", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Trilinear,
                    useMipMap=true, autoGenerateMips=false
                };
                projection=new CommandBuffer { name="Village contact shadows" };
                projection.SetRenderTarget(mask);
                projection.ClearRenderTarget(false,true,Color.black);
                projection.DrawRenderer(mill,graphite,0,0);
                foreach (var cat in cats) projection.DrawRenderer(cat.Skin,graphite,0,0);
                projection.GenerateMips(mask);
                projection.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                ground.SetTexture("_Moving",mask);
                bridge.SetVector("_Extent",extent);
                bridge.SetTexture("_Moving",mask);
            }

            public void Active(bool visible)
            {
                if (projection==null || !camera) return;
                if (visible && !mask.IsCreated() && !mask.Create()) visible=false;
                if (visible==attached) return;
                if (visible) camera.AddCommandBuffer(When,projection);
                else camera.RemoveCommandBuffer(When,projection);
                attached=visible;
            }

            public void Dispose()
            {
                Active(false);
                projection?.Release();
                if (mask) { mask.Release(); Release(mask); }
                if (graphite) Release(graphite);
            }
        }
    }
}
