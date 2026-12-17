#if UNITY_EDITOR // Preserved only for the CounterStudy regression fixture.
using System;
using UnityEngine;
using UnityEngine.UI;

// Coordinates are relative to the top left of a 640 x 360 safe-area canvas.
// Hit rectangles and text are separate from the non-interactive illustration layers.
internal sealed class BakeryWidgets
{
    readonly Font font;
    public BakeryWidgets(Font font) { this.font = font; }

    public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    public static Image Art(Transform parent, string name, Sprite sprite, float x, float y, float w, float h,
                            bool preserve = true)
    {
        var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = preserve;
        image.raycastTarget = false;
        return image;
    }

    public Text Label(Transform parent, string name, float x, float y, float w, float h, int size = 18)
    {
        var label = Box(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        label.raycastTarget = false;
        label.font = font;
        label.color = new Color32(66, 30, 19, 255);
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        label.supportRichText = false;
        return label;
    }

    public Button Tap(Transform parent, string name, Sprite sprite, int x, int y, int w, int h,
                      Action action, string caption = null, int size = 18)
    {
        var image = Art(parent, name, sprite, x, y, w, h, false);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = button.colors;
        colors.disabledColor = new Color(.94f, .94f, .94f, 1);
        colors.pressedColor = new Color(.94f, .86f, .79f, 1);
        button.colors = colors;
        button.onClick.AddListener(() => action());
        if (caption != null)
        {
            // Keep lettering off the bow on the left and the stitched edge on the right.
            float left = w >= 260 ? .15f : .26f;
            Label(image.transform, "Label", w * left, h * .26f, w * (.89f - left), h * .51f, size).text = caption;
        }
        return button;
    }
}
#endif
