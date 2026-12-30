using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // All HUD coordinates and radii are canvas units. Safe is the interactive rectangle,
    // not the camera viewport. The store and the village still fill the display.
    public sealed partial class ShopHud
    {
        public readonly RectTransform Safe;
        public readonly Button Open, Home;
        readonly Canvas canvas;
        readonly PaperContact contact=new PaperContact();
        internal void Pinching(bool active)
        {
            if (contact.Pinching==active) return;
            contact.Pinching=active;
            if (active) InterruptTouch();
        }

        internal void InterruptTouch()
        {
            contact.Interrupt();
            if (roster!=null)
                foreach (var drag in roster.drag) if (drag) drag.StopDrag();
        }

        internal System.Action TapSound;
        void ClickSound() => TapSound?.Invoke();
        readonly Image shade;
        readonly WorkshopArt art;
        readonly RawImage logo;
        readonly RectTransform welcome, shop;
        Rect last, given;
        int width, height;
        float scale, pixelsPerPoint;

        public ShopHud(Transform parent, WorkshopArt art, UnityAction open, UnityAction home,
            System.Func<double> noticeClock=null)
        {
            this.art=art;
            noticeTime=noticeClock ?? (()=>Time.unscaledTimeAsDouble);
            stock=new PaperStock(art,ShowHint);
            if (EventSystem.current==null)
                new GameObject("Controls",typeof(EventSystem),typeof(StandaloneInputModule)).transform.SetParent(parent,false);
            canvas=new GameObject("Shop canvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster))
                .GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.transform.SetParent(parent,false);
            var scaler=canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=Theme.reference;
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight=Theme.match;

            shade=Picture(canvas.transform,"Receipt shade",art.receiptPaper);
            shade.preserveAspect=false;
            shade.material=stock.Print(0);
            shade.raycastTarget=true;
            shade.rectTransform.anchorMin=Vector2.zero;
            shade.rectTransform.anchorMax=Vector2.one;
            shade.rectTransform.sizeDelta=Vector2.zero;
            shade.color=Theme.Tint(Pigment.Cocoa900,Theme.dimOpacity);
            Safe=Box(canvas.transform,"Safe area");
            ink=Safe.gameObject.AddComponent<CanvasGroup>();
            Fit(new Rect(0,0,Screen.width,Screen.height),Screen.width,Screen.height,Screen.dpi/160);
            welcome=Layer("Welcome");
            shop=Layer("Shift");
            logo=Box(welcome,"치즈냥 베이커리").gameObject.AddComponent<RawImage>();
            logo.texture=art.lettering;
            logo.uvRect=new Rect(0,0,1,165f/art.lettering.height);
            logo.material=stock.Print(3,picture:Illustration.Title);
            logo.raycastTarget=false;
            Open=Key(welcome,"Open",open,0,0,U(264),ActionHeight,"빵집 문 열기",PaperRole.Primary);
            Home=Key(shop,"Home",home,0,0,IconSize,IconSize,null,PaperRole.Icon,true);
            Surface(Home).Hint="첫 화면으로";
            Symbol(Face(Home),art.home,0,0,U(36));
            FitWelcome();
            Show(false);
        }

        RectTransform Layer(string name) => Relative(Safe,name,0,0,1,1);

        public void Show(bool inside)
        {
            welcome.gameObject.SetActive(!inside);
            shop.gameObject.SetActive(inside);
            SetShade(!inside || report && report.gameObject.activeSelf);
        }

        static RectTransform Box(Transform parent,string name)
        {
            var rc=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rc.SetParent(parent,false);
            return rc;
        }

        static void Place(Transform obj,float ax,float ay,float x,float y,float width,float height)
        {
            var r=(RectTransform)obj;
            r.anchorMin=r.anchorMax=new Vector2(ax,ay);
            r.sizeDelta=new Vector2(width,height);
            r.anchoredPosition=new Vector2(x,y);
        }

        public bool Contains(Vector2 pixel) => shop.gameObject.activeSelf && OnShopUI(pixel);

        public static float EdgeGuide(float density) => Acceptance.WideCutout*Mathf.Max(1,density);
        internal float PixelDensity => pixelsPerPoint;
        // Below the reference size the type and illustrations grow for
        // legibility. Keep paper and strokes on that same optical scale.
        public float PaperScale => stock.Units;

#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern float CheeseCatViewScale();
#endif

        public static float TouchDensity(int width,int height,float density,float viewScale)
        {
            // Keep the physical minimum on dense displays and the full 56
            // UIKit points. For example, an iPad reports 264/160 but draws at 2x.
            density=Mathf.Max(1,density);
            if (viewScale>0) return Mathf.Max(density,viewScale);
            // Preserve the wide-screen fallback before the first iOS view
            // becomes available and in the Linux gallery.
            return width>=2*height ? Mathf.Max(density,Mathf.Min(3,height/393f)) : density;
        }

        public void Fit(Rect safe,int screenWidth,int screenHeight,float density)
        {
            UpdateNotice();
            float viewScale=0;
#if UNITY_IOS && !UNITY_EDITOR
            viewScale=CheeseCatViewScale();
#endif
            density=TouchDensity(screenWidth,screenHeight,density,viewScale);
            if (safe==given && screenWidth==width && screenHeight==height && density==pixelsPerPoint) return;
            InterruptTouch();
            given=safe;
            width=screenWidth;
            height=screenHeight;
            pixelsPerPoint=density;
            float sx=width/Theme.reference.x,sy=height/Theme.reference.y;
            // Same logarithmic match as CanvasScaler, also before its first pre-render pass.
            canvas.scaleFactor=scale=Mathf.Pow(sx,1-Theme.match)*Mathf.Pow(sy,Theme.match);
            Touch=Mathf.Max(Theme.touch,Mathf.Ceil(Theme.touch*density/scale));
            // At 568 x 320 pt the two rows have space for full-size taps,
            // but growing all the words by that factor wraps the first action.
            float fit=Mathf.Min(1,screenWidth/(density*Acceptance.CompactWidth));
            // The 360 px design uses a 12 px raster floor. Below it, scale
            // these two pixel hints together, keeping the theme size and
            // the physical touch target independent.
            // Short safe areas need room for both action rows. Compress the
            // space between them without shrinking taps or the text floor.
            float reserved=2*Touch*scale;
            float design=Mathf.Min(height,CompactHeight*density);
            float fitY=safe.height<design && design>reserved
                ? Mathf.Clamp01((safe.height-reserved)/(design-reserved)) : 1;
            Unit=Mathf.Max(1,Mathf.Max(TypeUnit,Touch/104f*fit)*fitY);
            if (stock.Units!=Unit)
            {
                stock.Units=Unit;
                foreach (var surface in canvas.GetComponentsInChildren<PaperSurface>(true))
                    surface.Reprint();
            }
            float margin=Mathf.Ceil(Theme.inset*scale)+1;
            float guide=EdgeGuide(density)+1;
            last=Rect.MinMaxRect(Mathf.Max(safe.xMin+margin,guide),safe.yMin+margin,
                Mathf.Min(safe.xMax-margin,width-guide),safe.yMax-margin);
            Safe.anchorMin=Safe.anchorMax=Vector2.zero;
            Safe.pivot=Vector2.zero;
            Safe.anchoredPosition=last.min/scale;
            Safe.sizeDelta=last.size/scale;
            FitCover();
            if (logo) FitWelcome();
            if (progress) FitBadges();
            if (service)
            {
                FitBench();
                if (Blocked) ShowPage(page);
            }
        }

        const float CompactHeight=320;
        float TypeUnit => .60f*SmallScreenScale/scale;
        float SmallScreenScale => Mathf.Min(1,(float)height/Acceptance.CompactHeight);

        void FitWelcome()
        {
            FitLettering();
            Place(Open.transform,.5f,0,0,ActionHeight*.5f,U(264),ActionHeight);
            Place(Home.transform,0,0,IconSize/2,IconSize/2+(StackHome ? Touch+Gap : 0),IconSize,IconSize);
        }

        void FitLettering()
        {
            float w=Mathf.Min(U(496),Safe.sizeDelta.x*.48f);
            if (profile)
            {
                // Reserve the Open key and its gap before sizing the logo.
                float room=(Safe.sizeDelta.y-profile.rectTransform.rect.height)*.5f;
                float lift=Mathf.Max(0,ActionHeight+Gap-room);
                profile.rectTransform.anchoredPosition=new Vector2(profile.rectTransform.rect.width*.5f,lift);
                float spare=room-lift-Gap;
                w=Mathf.Min(w,Mathf.Max(U(180),spare*800/165));
            }
            float h=w*165/800;
            Place(logo.transform,.5f,1,0,-h*.5f,w,h);
        }
    }
}
