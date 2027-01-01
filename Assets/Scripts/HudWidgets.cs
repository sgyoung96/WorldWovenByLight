using UnityEngine;
using UnityEngine.UI;

internal static class HudWidgets
{
    internal static readonly Color Ink = new(0.11f, 0.08f, 0.19f, 0.86f);
    internal static readonly Color Gold = new(0.96f, 0.81f, 0.52f, 0.92f);
    internal static readonly Color Parchment = new(1f, 0.95f, 0.82f);

    internal static readonly Color MenuBackdrop = new(.055f, .034f, .086f, .80f);
    internal static readonly Color MenuSurface = new(.12f, .082f, .17f, .99f);
    internal static readonly Color MenuCard = new(.179f, .122f, .233f);
    internal static readonly Color MenuTile = new(.233f, .158f, .298f);
    internal static readonly Color MenuTrim = new(.64f, .47f, .30f);
    internal static readonly Color MenuMuted = new(.76f, .68f, .80f);

    internal static Image CreateMenuFrame(Transform parent, Sprite sprite, Color color)
    {
        var rect = CreateAnchoredRect("Gold Trim", parent, Vector2.zero, Vector2.one);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = false;
        rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return image;
    }

    internal static RectTransform CreateAnchoredRect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = CreateRect(name, parent, min, Vector2.zero, Vector2.zero);
        rect.anchorMax = max;
        return rect;
    }

    internal static Image CreateDiscImage(Sprite disc, string objectName, Transform parent, Vector2 anchor,
        float diameter, Vector2 position, Color color)
    {
        RectTransform rect = CreateRect(objectName, parent, anchor, Vector2.one * diameter, position);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = disc;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    internal static Text CreateLabel(Font font, string objectName, Transform parent, Vector2 size, int fontSize)
    {
        RectTransform rect = CreateRect(objectName, parent, Vector2.one * 0.5f, size, Vector2.zero);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Parchment;
        label.raycastTarget = false;
        return label;
    }

    internal static RectTransform CreateRect(string objectName, Transform parent, Vector2 anchor,
        Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }
}
