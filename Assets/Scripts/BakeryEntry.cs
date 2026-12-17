#if UNITY_EDITOR // Preserved only for the CounterStudy regression fixture.
using System;
using CheeseCat;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The scene holds hard references only to the first playable loop, not the full migration library.
public sealed class BakeryEntry : MonoBehaviour
{
    public static readonly Rect StartCaption = Rect.MinMaxRect(.18f, .18f, .82f, .52f);
    public static readonly Color32 StartInk = new Color32(68, 32, 16, 255);
    [SerializeField] Texture2D title;
    [SerializeField] Texture2D wordmark;
    [SerializeField] Texture2D bakery;
    [SerializeField] Texture2D cheese;
    [SerializeField] Sprite open;
    [SerializeField] Sprite pressed;
    [SerializeField] Font jua;

    [SerializeField] BakeryArt counter;
    BakeryGuest guest;
    BakeryPanel panel;
    RawImage backdrop, logo;
    Button startButton;
    Text label;
    RectTransform safe;
    Rect lastSafe;
    int lastWidth, lastHeight;
    bool inside, paused;
    static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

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
        label.color = StartInk;
        label.font = jua;
        label.alignment = TextAnchor.MiddleCenter;
        label.rectTransform.anchorMin = StartCaption.min;
        label.rectTransform.anchorMax = StartCaption.max;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.rectTransform.anchoredPosition = Vector2.zero;
        Show(false);
    }

    public BakeryPanel CreateCounter(Transform area, BakeryLoop loop, Func<long> clock, Action persist, Action home) =>
        new BakeryPanel(area, counter, cheese, jua, loop, clock, persist, home);

    void Show(bool openBakery)
    {
        if (openBakery && !inside)
        {
            if (guest == null)
            {
                guest = new BakeryGuest(Now());
                panel = CreateCounter(safe, guest.Loop, Now, guest.Save, () => Show(false));
            }
            else
            {
                panel.SetVisible(true);
                panel.Resume(Now());
            }
        }
        else if (!openBakery && inside)
        {
            Checkpoint();
            panel.SetVisible(false);
        }
        inside = openBakery;
        backdrop.texture = inside ? bakery : title;
        logo.gameObject.SetActive(!inside);
        startButton.gameObject.SetActive(!inside);
        Arrange();
    }

    void Update()
    {
        if (inside && !paused)
        {
            panel.Update(Now());
            if (Input.GetKeyDown(KeyCode.Escape) && !panel.Back()) Show(false);
        }
        if (Screen.width != lastWidth || Screen.height != lastHeight || lastSafe != Screen.safeArea)
            Arrange();
    }

    void Checkpoint()
    {
        if (!inside || paused) return;
        guest.Loop.Advance(Now());
        guest.Save();
    }

    void OnApplicationPause(bool pause)
    {
        if (paused == pause) return;
        if (pause) Checkpoint();
        paused = pause;
        if (!paused && inside) panel.Resume(Now());
    }

    void OnApplicationQuit() => Checkpoint();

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
        panel?.Arrange(lastSafe.width, lastSafe.height);
    }

    static void Place(RectTransform rect, float edge, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, edge);
        rect.anchoredPosition = new Vector2(0, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
#endif
