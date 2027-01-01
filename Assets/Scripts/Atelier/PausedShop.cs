using UnityEngine;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    public sealed partial class ShopHud
    {
        internal Transform StillPage => Blocked && !StreetOpen && !Scheduling && !Posing &&
            page!=Page.Picture && sheet ? sheet.transform : null;

        UnderSheet dimCrop, roomCrop;

        // Both layers fully cover this canvas. Wait for the transition to
        // settle. Keep all painted corners, plus two pixels of inner bleed.
        Rect CoveredPaper()
        {
            if (turn.Moving || ink.alpha<1 || !Centred || !StillPage) return default;
            var paper=sheet.GetComponent<PaperSurface>();
            if (!paper || !paper.Ground.isActiveAndEnabled || !paper.Ground.fillCenter ||
                paper.Ground.color.a<1 || paper.Face.localScale!=Vector3.one) return default;
            var face=paper.Face;
            var pad=Vector2.one*(paper.Radius+2/scale);
            var frame=canvas.transform;
            Vector2 lo=frame.InverseTransformPoint(face.TransformPoint(face.rect.min+pad));
            Vector2 hi=frame.InverseTransformPoint(face.TransformPoint(face.rect.max-pad));
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }

        internal void CropBackdrop(RawImage room)
        {
            // Metal renders the room directly. Keep the native path intact.
            if (!room && !dimCrop) return;
            var area=room && room.isActiveAndEnabled ? CoveredPaper() : default;
            if (area.width>0 && area.height>0)
            {
                if (!dimCrop) dimCrop=shade.gameObject.AddComponent<UnderSheet>();
                if (!roomCrop || roomCrop.transform!=room.transform)
                    roomCrop=room.gameObject.AddComponent<UnderSheet>();
            }
            if (dimCrop) dimCrop.Omit(area);
            if (roomCrop) roomCrop.Omit(area);
        }

        internal RawImage UnderPaper()
        {
            var layer=Box(canvas.transform,"Paused bakery");
            layer.SetAsFirstSibling();
            layer.anchorMin=Vector2.zero;
            layer.anchorMax=Vector2.one;
            layer.offsetMin=layer.offsetMax=Vector2.zero;
            var print=layer.gameObject.AddComponent<RawImage>();
            print.raycastTarget=false;
            return print;
        }
    }

    public sealed partial class WorkshopEntry
    {
        Transform heldPage;
        int steadyFrames;
        Rect heldSafe;
        RawImage backdrop;
        RenderTexture still;
        bool memoryWarning;

        void OnEnable() => Application.lowMemory+=OnLowMemory;

        void OnDisable()
        {
            Application.lowMemory-=OnLowMemory;
            ReleaseShift();
            ReleasePaper();
        }

        void OnLowMemory()
        {
            memoryWarning=true;
            ReleaseShift();
            ReleasePaper();
        }

        // The ledger stops the shop clock even when we draw the room directly.
        // Reuse a settled view only on backends with matching edge coverage.
        // Never hold it over a live shift, staff schedule, village or photo.
        void DrawBehindPaper()
        {
            if (memoryWarning || DirectKitchen) return;
            var page=managing && !paused ? hud.StillPage : null;
            if (!page && still==null && steadyFrames==0 && !heldPage) return;
            if (!page || heldPage!=page || Safe!=heldSafe ||
                still && (still.width!=Screen.width || still.height!=Screen.height || !still.IsCreated()))
            {
                ReleasePaper();
                heldPage=page;
                heldSafe=Safe;
                return;
            }
            if (still || ++steadyFrames!=2 || !lens.enabled || lens.targetTexture ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32) ||
                Screen.width>SystemInfo.maxTextureSize || Screen.height>SystemInfo.maxTextureSize) return;

            // Keep one resolved colour buffer, not a second screen's worth of
            // depth and multisample storage for the whole time the ledger is open.
            var target=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32)
            {
                name="Menu view", filterMode=FilterMode.Point, wrapMode=TextureWrapMode.Clamp
            };
            var active=RenderTexture.active;
            RenderTexture room=null;
            try
            {
                if (!target.Create()) return;
                int samples=lens.allowMSAA ? Mathf.Max(1,QualitySettings.antiAliasing) : 1;
                room=RenderTexture.GetTemporary(target.width,target.height,24,target.format,
                    RenderTextureReadWrite.Default,samples);
                if (!room || room.antiAliasing<samples || !room.IsCreated() && !room.Create()) return;
                lens.targetTexture=room;
                lens.Render();
                Graphics.Blit(room,target);
                backdrop=hud.UnderPaper();
                backdrop.texture=target;
                still=target;
                lens.enabled=false;
            }
            finally
            {
                lens.targetTexture=null;
                RenderTexture.active=active;
                if (room) RenderTexture.ReleaseTemporary(room);
                if (!still) Destroy(target);
            }
        }

        void ReleasePaper()
        {
            steadyFrames=0;
            heldPage=null;
            if (backdrop)
            {
                hud.CropBackdrop(null);
                backdrop.gameObject.SetActive(false);
                Destroy(backdrop.gameObject);
                // Destroy is deferred. A later pass in this frame must not
                // reapply the old cut to the next page's dimming image.
                backdrop=null;
            }
            if (!still) return;
            if (lens) lens.enabled=true;
            still.Release();
            Destroy(still);
            still=null;
        }
    }
}
