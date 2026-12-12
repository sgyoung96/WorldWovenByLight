using UnityEngine;
using UnityEngine.UI;

internal static class HudWidgets
{
    internal static readonly Color Ink = new(0.11f, 0.08f, 0.19f, 0.86f);
    internal static readonly Color Gold = new(0.96f, 0.81f, 0.52f, 0.92f);
    internal static readonly Color Parchment = new(1f, 0.95f, 0.82f);

    internal static readonly Color DialogueBackdrop = new(0f, 0f, 0f, 0.28f);

    internal static Button CreateDialoguePanel(RectTransform safeArea, Font font, string speaker,
        out Text line, bool showSpeaker = true)
    {
        var panel = CreateDialogueRect("Dialogue Panel", safeArea, new Vector2(.07f, .035f), new Vector2(.93f, .26f));
        var surface = panel.gameObject.AddComponent<Image>();
        surface.color = new Color(Ink.r, Ink.g, Ink.b, .94f);
        panel.gameObject.AddComponent<Outline>().effectColor = Gold;

        if (showSpeaker)
        {
            var name = CreateDialogueLabel(font, "Speaker", panel, new Vector2(.06f, .63f), new Vector2(.94f, .9f), 24);
            name.text = speaker;
            name.color = Gold;
            name.fontStyle = FontStyle.Bold;
        }

        line = CreateDialogueLabel(font, "Line", panel, new Vector2(.06f, .12f),
            new Vector2(.94f, showSpeaker ? .64f : .88f), 30);

        var button = panel.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    internal static Button CreateDialogueChoice(RectTransform parent, Font font, string text, float bottom, float top)
    {
        var rect = CreateDialogueRect("Dialogue Choice", parent, new Vector2(0f, bottom), new Vector2(1f, top));
        var surface = rect.gameObject.AddComponent<Image>();
        surface.color = new Color(Ink.r, Ink.g, Ink.b, .94f);
        rect.gameObject.AddComponent<Outline>().effectColor = Gold;

        var label = CreateDialogueLabel(font, "Choice Text", rect, new Vector2(.06f, .12f), new Vector2(.94f, .88f), 28);
        label.text = text;
        label.alignment = TextAnchor.MiddleCenter;

        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, .93f, .77f);
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1.2f;
        button.colors = colors;
        return button;
    }

    internal static GameObject CreateDialoguePortrait(RectTransform overlay, string name, Texture2D texture, bool left)
    {
        if (!texture)
            return null;

        var frame = CreateDialogueRect(name, overlay,
            new Vector2(left ? 0f : .38f, 0f), new Vector2(left ? .62f : 1f, .96f));
        var rect = CreateDialogueRect("Portrait", frame, Vector2.zero, Vector2.one);
        rect.pivot = left ? Vector2.zero : Vector2.right;
        var artwork = rect.gameObject.AddComponent<RawImage>();
        artwork.texture = texture;
        artwork.raycastTarget = false;
        var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)texture.width / texture.height;
        return frame.gameObject;
    }

    internal static RectTransform CreateDialogueRect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = CreateRect(name, parent, min, Vector2.zero, Vector2.zero);
        rect.anchorMax = max;
        return rect;
    }

    private static Text CreateDialogueLabel(Font font, string name, Transform parent, Vector2 min, Vector2 max, int size)
    {
        var label = CreateLabel(font, name, parent, Vector2.zero, size);
        label.rectTransform.anchorMin = min;
        label.rectTransform.anchorMax = max;
        label.alignment = TextAnchor.MiddleLeft;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        return label;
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
