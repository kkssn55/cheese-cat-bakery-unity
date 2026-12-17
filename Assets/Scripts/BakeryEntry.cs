using CheeseCat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The scene holds hard references only to the opening art, not the full migration library.
public sealed class BakeryEntry : MonoBehaviour
{
    [SerializeField] Texture2D title;
    [SerializeField] Texture2D wordmark;
    [SerializeField] Texture2D bakery;
    [SerializeField] Texture2D cheese;
    [SerializeField] Sprite open;
    [SerializeField] Sprite pressed;
    [SerializeField] Font jua;

    RawImage backdrop, logo, cat;
    Button startButton;
    Text label;
    RectTransform safe;
    Rect lastSafe;
    int lastWidth, lastHeight;
    bool inside;

    static RectTransform Child(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static RawImage Picture(string name, Transform parent, Texture2D texture)
    {
        var image = Child(name, parent).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    void Awake()
    {
        if (EventSystem.current == null)
        {
            var events = new GameObject("Input", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(transform, false);
        }

        var canvas = new GameObject("Bakery", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        backdrop = Picture("Background", canvas.transform, title);
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.rectTransform.sizeDelta = Vector2.zero;

        safe = Child("Safe area", canvas.transform);
        logo = Picture("치즈냥 베이커리", safe, wordmark);
        // The bottom 165 rows of the approved 800 x 728 texture contain only the Korean lettering.
        logo.uvRect = new Rect(0, 0, 1, 165f / wordmark.height);
        cat = Picture("치즈", safe, cheese);
        var image = Child("Open", safe).gameObject.AddComponent<Image>();
        image.sprite = open;
        startButton = image.gameObject.AddComponent<Button>();
        startButton.targetGraphic = image;
        startButton.transition = Selectable.Transition.SpriteSwap;
        startButton.spriteState = new SpriteState { pressedSprite = pressed };
        startButton.onClick.AddListener(() => Show(true));

        label = Child("Label", image.transform).gameObject.AddComponent<Text>();
        label.raycastTarget = false;
        label.text = "빵집 문 열기";
        label.color = new Color32(68, 32, 16, 255);
        label.font = jua;
        label.alignment = TextAnchor.MiddleCenter;
        label.rectTransform.anchorMin = new Vector2(.11f, .085f);
        label.rectTransform.anchorMax = new Vector2(.89f, .605f);
        label.rectTransform.sizeDelta = Vector2.zero;
        label.rectTransform.anchoredPosition = Vector2.zero;
        Show(false);
    }

    void Show(bool openBakery)
    {
        inside = openBakery;
        backdrop.texture = inside ? bakery : title;
        logo.gameObject.SetActive(!inside);
        startButton.gameObject.SetActive(!inside);
        cat.gameObject.SetActive(inside);
        Arrange();
    }

    void Update()
    {
        if (inside && Input.GetKeyDown(KeyCode.Escape)) Show(false);
        if (Screen.width != lastWidth || Screen.height != lastHeight || lastSafe != Screen.safeArea)
            Arrange();
    }

    void Arrange()
    {
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        lastSafe = Screen.safeArea;
        if (lastWidth == 0 || lastHeight == 0 || lastSafe.width <= 0 || lastSafe.height <= 0) return;
        safe.anchorMin = new Vector2(lastSafe.xMin / lastWidth, lastSafe.yMin / lastHeight);
        safe.anchorMax = new Vector2(lastSafe.xMax / lastWidth, lastSafe.yMax / lastHeight);
        safe.offsetMin = safe.offsetMax = Vector2.zero;

        var frame = new EntryLayout(lastSafe.width, lastSafe.height, Screen.dpi / 160f);
        var art = backdrop.texture;
        var crop = EntryLayout.Cover((float)lastWidth / lastHeight, (float)art.width / art.height);
        backdrop.uvRect = new Rect(crop.x, crop.y, crop.width, crop.height);
        Place(logo.rectTransform, 1f, -frame.Inset, frame.LogoWidth, frame.LogoHeight);
        Place(startButton.GetComponent<RectTransform>(), 0, frame.Inset, frame.ButtonWidth, frame.ButtonHeight);
        label.fontSize = Mathf.RoundToInt(Mathf.Min(frame.ButtonWidth / 8.7f, frame.ButtonHeight * .31f));
        Place(cat.rectTransform, 0, lastSafe.height * .105f,
              frame.CatHeight * cheese.width / cheese.height, frame.CatHeight);
    }

    static void Place(RectTransform rect, float edge, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, edge);
        rect.anchoredPosition = new Vector2(0, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
