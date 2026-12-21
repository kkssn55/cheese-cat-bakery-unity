using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CheeseCat.Atelier
{
    // Positions are in points relative to the safe area. Ink bounds stay inside the paper artwork.
    public sealed partial class ShopHud : System.IDisposable
    {
        public static readonly Color32 Ink = new Color32(66, 30, 19, 255);
        public readonly RectTransform Safe;
        readonly Canvas canvas;
        readonly Image shade;
        readonly WorkshopArt art;
#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
        public readonly Button Open, Home;
        readonly RawImage logo;
        readonly RectTransform welcome, shop;
#endif
        Rect last, given;
        int width, height;
        float scale;

        public ShopHud(Transform parent, WorkshopArt art)
        {
            this.art = art;
            if (EventSystem.current == null)
                new GameObject("Controls",typeof(EventSystem),typeof(StandaloneInputModule)).transform.SetParent(parent,false);
            canvas = new GameObject("Shop canvas",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster))
                .GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.transform.SetParent(parent,false);
            // Span the whole display behind the safe-area controls, including both cutouts.
            shade = Picture(canvas.transform,"Receipt shade",art.receiptPaper);
            shade.raycastTarget = true;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;
            shade.color = new Color(1,1,1,.35f);
            Safe = Box(canvas.transform,"Safe area");
            shade.gameObject.SetActive(false);
        }

#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
        public ShopHud(Transform parent, WorkshopArt art, UnityAction open, UnityAction home) : this(parent, art)
        {
            welcome = Layer("Welcome");
            shop = Layer("Shift");
            logo = Box(welcome,"치즈냥 베이커리").gameObject.AddComponent<RawImage>();
            logo.texture = art.lettering;
            logo.uvRect = new Rect(0,0,1,165f/art.lettering.height);
            logo.raycastTarget = false;
            Open = Press(welcome,"Open",art.door,open);
            Open.transition = Selectable.Transition.SpriteSwap;
            Open.spriteState = new SpriteState { pressedSprite = art.down };
            Caption(Open.transform, "빵집 문 열기", 21, .18f,.18f,.82f,.52f);
            Home = Press(shop,"Home",art.home,home);
            Place(Home.transform,0,0,34,35,50,50);
            Show(false);
        }

#endif

        RectTransform Layer(string name)
        {
            var layer = Box(Safe,name);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.sizeDelta = Vector2.zero;
            return layer;
        }

#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
        public void Show(bool inside)
        {
            welcome.gameObject.SetActive(!inside);
            shop.gameObject.SetActive(inside);
            shade.gameObject.SetActive(inside && report != null && report.gameObject.activeSelf);
        }

#endif

        public void Dispose()
        {
#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
            ReleaseSprite(stripes);
            stripes=null;
#endif
            ReleasePapers();
        }

        static void ReleaseSprite(Sprite owned)
        {
            if (!owned) return;
            if (Application.isPlaying) Object.Destroy(owned);
            else Object.DestroyImmediate(owned);
        }

        static RectTransform Box(Transform parent, string name)
        {
            var rc = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rc.SetParent(parent,false);
            return rc;
        }

        static void Place(Transform obj, float ax, float ay, float x, float y, float width, float height)
        {
            var r = (RectTransform)obj;
            r.anchorMin = r.anchorMax = new Vector2(ax,ay);
            r.sizeDelta = new Vector2(width,height);
            r.anchoredPosition = new Vector2(x,y);
        }

        static Image Picture(Transform parent, string name, Sprite sprite)
        {
            var image = Box(parent,name).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        static Button Press(Transform parent, string name, Sprite sprite, UnityAction action) =>
            Press<Button>(parent,name,sprite,action);

        static T Press<T>(Transform parent, string name, Sprite sprite, UnityAction action) where T : Button
        {
            var image = Picture(parent,name,sprite);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<T>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var palette = button.colors;
            palette.highlightedColor = palette.selectedColor = Color.white;
            palette.pressedColor = new Color(.94f,.86f,.79f,1);
            palette.disabledColor = new Color(.89f,.89f,.89f,1);
            button.colors = palette;
            button.onClick.AddListener(action);
            return button;
        }

        Text Caption(Transform parent, string words, int size, float x0, float y0, float x1, float y1)
        {
            var text = Box(parent,"Ink").gameObject.AddComponent<Text>();
            text.rectTransform.anchorMin = new Vector2(x0,y0);
            text.rectTransform.anchorMax = new Vector2(x1,y1);
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.font = art.jua;
            text.fontSize = size;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 13;
            text.resizeTextMaxSize = size;
            text.supportRichText = false;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.color = Ink;
            text.text = words;
            return text;
        }

#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
        public bool Contains(Vector2 pixel) =>
            shop && shop.gameObject.activeSelf && OnShopUI(pixel);
#endif

        // Side clearance for every HUD control, in points: the deepest landscape cutout we
        // test (59pt). A phone that reports a shallower inset still keeps the HUD this far in.
        public static float EdgeGuide(float density) => Acceptance.WideCutout * Mathf.Max(1,density);

        // A phone can report e.g. 460/160 DPI units per point for a 3x
        // display. Keep the whole on-screen target when the shop scales up.
        public static float StationRadius(float density,float canvasScale) =>
            Mathf.Ceil(Mathf.Max(Mathf.Max(1,density),canvasScale)*Acceptance.MinTouchPoints*.5f);
        public float StationHalfSize { get; private set; }

        public void Fit(Rect safe, int screenWidth, int screenHeight, float density)
        {
            if (safe == given && screenWidth == width && screenHeight == height) return;
            given = safe;
            width = screenWidth;
            height = screenHeight;
            scale = Mathf.Min(safe.width / 562f, safe.height / Acceptance.CompactHeight);
            float touch = Mathf.Max(1,density) * Acceptance.MinTouchPoints / 50f;
            canvas.scaleFactor = scale = Mathf.Max(scale, Mathf.Min(touch, safe.width / 494, safe.height / 297));
            StationHalfSize=StationRadius(density,scale);
            // Sizes follow the reported safe area. Only the HUD's left and right edges move in.
            float guide = EdgeGuide(density);
            last = Rect.MinMaxRect(Mathf.Max(safe.xMin,guide), safe.yMin,
                Mathf.Min(safe.xMax,screenWidth-guide), safe.yMax);
            Safe.anchorMin = Safe.anchorMax = Vector2.zero;
            Safe.pivot = Vector2.zero;
            Safe.anchoredPosition = last.min / scale;
            Safe.sizeDelta = last.size / scale;
#if UNITY_EDITOR || UNITY_STANDALONE_LINUX
            if (!welcome) return;
            if (progress != null) FitBadges();
            Place(logo.transform,.5f,1,0,-32,233,233*165f/800);
            Place(Open.transform,.5f,0,0,42,164,70);
#endif
        }
    }
}
