using UnityEngine;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        // Reuse only the static garden outside the kitchen, and only on the slow
        // path. The orchard crosses in front of the walls. Colour alone would
        // paint the wall over its branches. Keep the full multisample depth too.
        RenderTexture gardenColour, gardenDepth, roomDepth;
        Matrix4x4 gardenView;
        int gardenLevel;
        bool gardenUnavailable;

        static void DiscardBuffer(ref RenderTexture image)
        {
            if (!image) return;
            image.Release();
            Destroy(image);
            image=null;
        }

        void ForgetGarden()
        {
            DiscardBuffer(ref gardenColour);
            DiscardBuffer(ref gardenDepth);
            DiscardBuffer(ref roomDepth);
        }

        bool GardenValid => gardenColour && gardenDepth && roomDepth &&
            gardenColour.IsCreated() && gardenDepth.IsCreated() && roomDepth.IsCreated();

        bool PrepareGarden()
        {
            int w=kitchenView.width,h=kitchenView.height,samples=kitchenView.antiAliasing;
            if (GardenValid)
                return true;
            ForgetGarden();
            if (!ShopCadence.Fits(w,h,samples,true) ||
                (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic)==0 ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Depth)) return false;
            var colour=kitchenView.descriptor;
            colour.depthBufferBits=0;
            gardenColour=new RenderTexture(colour) { name="Kitchen garden" };
            gardenDepth=new RenderTexture(w,h,24,RenderTextureFormat.Depth)
                { name="Garden depth", antiAliasing=samples };
            roomDepth=new RenderTexture(gardenDepth.descriptor) { name="Kitchen depth" };
            return gardenColour.Create() && gardenDepth.Create() && roomDepth.Create() &&
                gardenDepth.depthStencilFormat==roomDepth.depthStencilFormat &&
                gardenDepth.depthStencilFormat==kitchenView.depthStencilFormat &&
                gardenColour.antiAliasing==samples && gardenColour.graphicsFormat==kitchenView.graphicsFormat &&
                gardenDepth.antiAliasing==samples && roomDepth.antiAliasing==samples;
        }

        bool DrawAgainstGarden(Matrix4x4 view,int floorLevel)
        {
            // Don't take a picture on every frame of a pan, pinch or expansion.
            // Wait for two consecutive full renders with the same view.
            if (gardenUnavailable || multi || panning || CameraPlan.Focusing ||
                (lens.cullingMask & BakehouseView.GardenMask)==0) return false;
            bool refill=!GardenValid || view!=gardenView || floorLevel!=gardenLevel;
            if (refill && view!=lastView) return false;
            var active=RenderTexture.active;
            var clear=lens.clearFlags;
            int mask=lens.cullingMask;
            try
            {
                if (refill)
                {
                    if (!PrepareGarden())
                    {
                        gardenUnavailable=true;
                        return false;
                    }
                    lens.cullingMask=BakehouseView.GardenMask;
                    lens.SetTargetBuffers(gardenColour.colorBuffer,gardenDepth.depthBuffer);
                    lens.Render();
                    gardenLevel=floorLevel;
                    gardenView=view;
                }
                Graphics.CopyTexture(gardenColour,kitchenView);
                Graphics.CopyTexture(gardenDepth,roomDepth);
                lens.cullingMask=mask & ~BakehouseView.GardenMask;
                lens.clearFlags=CameraClearFlags.Nothing;
                lens.SetTargetBuffers(kitchenView.colorBuffer,roomDepth.depthBuffer);
                lens.Render();
                return true;
            }
            catch (UnityException error)
            {
                Debug.LogWarning("Drawing the garden with the shop. "+error.Message);
                gardenUnavailable=true;
                return false;
            }
            finally
            {
                lens.targetTexture=kitchenView;
                lens.clearFlags=clear;
                lens.cullingMask=mask;
                RenderTexture.active=active;
                if (gardenUnavailable) ForgetGarden();
            }
        }
    }
}
