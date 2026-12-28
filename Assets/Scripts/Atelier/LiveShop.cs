using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

namespace CheeseCat.Atelier
{
    public sealed partial class WorkshopEntry
    {
        readonly ShopCadence cadence=new ShopCadence();
        RawImage livePaper;
        RenderTexture kitchenView;
        int contactFrame=-1;
        bool skippedScene,shiftUnsupported;
        Rect kitchenSafe;
        Matrix4x4 lastView;
        ShopRun pictured;
        float shownTime;

        // A press can reuse the live background only while it still represents the
        // same customer, order and counter. Never reuse a frame across a purchase,
        // delivery, ticket change or camera move.
        (int day,int customer,BuyerStep phase,int cash,int stock,BakeStep oven,int bowl,int side,int carried) lastService;

        void TouchFeedback()
        {
            contactFrame=Time.frameCount;
            if (audible) sound.Play(1.94f,.055f);
        }

        void ReleaseShift()
        {
            ForgetGarden();
            gardenUnavailable=false;
            cadence.Reset();
            if (!kitchenView && !livePaper && !skippedScene) return;
            if (livePaper)
            {
                livePaper.gameObject.SetActive(false);
                Destroy(livePaper.gameObject);
                livePaper=null;
            }
            if (lens && skippedScene) lens.enabled=true;
            skippedScene=false;
            pictured=null;
            if (!kitchenView) return;
            if (lens && lens.targetTexture==kitchenView) lens.targetTexture=null;
            kitchenView.Release();
            Destroy(kitchenView);
            kitchenView=null;
        }

        bool StartShiftView()
        {
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32) ||
                Screen.width>SystemInfo.maxTextureSize || Screen.height>SystemInfo.maxTextureSize) return false;
            int samples=lens.allowMSAA ? Mathf.Max(1,QualitySettings.antiAliasing) : 1;
            // Colour, depth and resolve. Don't allocate an unbounded buffer for
            // high DPI desktops, or silently drop antialiasing on a mobile GPU.
            if (!ShopCadence.Fits(Screen.width,Screen.height,samples,false)) return false;
            var target=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32)
            {
                name="Bakery service", filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,
                antiAliasing=samples
            };
            if (!target.Create() || target.antiAliasing!=samples)
            {
                Destroy(target);
                return false;
            }
            kitchenSafe=Safe;
            kitchenView=target;
            lens.targetTexture=target;
            livePaper=hud.UnderPaper();
            livePaper.name="Live bakery";
            livePaper.texture=target;
            return true;
        }

        // Metal's backbuffer and the live multisample texture differed at
        // 72,250 pixels on iPhone 17. Keep the scene on the native drawable.
        // The overlay and tap response still run every frame. A paused ledger
        // uses its own, independently verified resolve in DrawBehindPaper.
        void DrawShift()
        {
            if (SystemInfo.graphicsDeviceType==GraphicsDeviceType.Metal) return;
            if (memoryWarning || shiftUnsupported || paused || !managing || hud.Blocked || hud.Arranging || !owner.Store.Continuous ||
                lens.targetTexture!=kitchenView || !lens.enabled && !skippedScene ||
                kitchenView && (!kitchenView.IsCreated() || kitchenView.width!=Screen.width ||
                    kitchenView.height!=Screen.height || kitchenSafe!=Safe))
            {
                ReleaseShift();
                return;
            }
            var s=owner.Store;
            var view=lens.projectionMatrix*lens.worldToCameraMatrix;
            // Looking and waiting use the same pose at the counter. Only
            // the order button changes when the customer's wait begins.
            var pose=s.Customer==BuyerStep.Waiting ? BuyerStep.Looking : s.Customer;
            var service=(s.Day,s.Completed,pose,s.Cash,s.OnDisplay,s.Step,s.InBowl,s.SideBatch.count,s.Delivery.count);
            bool changed=pictured!=owner || view!=lastView || service!=lastService ||
                shopTime<shownTime || shopTime-shownTime>.125f ||
                multi || panning || CameraPlan.Focusing || floor.Pleased ||
                s.Customer==BuyerStep.Leaving && s.VisitTime<320-BakeryBusiness.Exit;
            bool reuse=cadence.Present(Time.unscaledDeltaTime,changed,contactFrame==Time.frameCount);
            if (!cadence.Active)
            {
                if (kitchenView) ReleaseShift();
                return;
            }
            if (!kitchenView && !StartShiftView())
            {
                // Direct rendering still works. Don't retry a failed allocation every frame.
                shiftUnsupported=true;
                ReleaseShift();
                return;
            }
            bool drawn=!reuse && DrawAgainstGarden(view,s.FloorLevel);
            skippedScene=reuse || drawn;
            lens.enabled=!skippedScene;
            if (!reuse)
            {
                pictured=owner;
                shownTime=shopTime;
                lastView=view;
                lastService=service;
            }
        }
    }
}
