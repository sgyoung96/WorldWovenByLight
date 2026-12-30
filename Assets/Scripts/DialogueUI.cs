using System;
using UnityEngine;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class DialogueUI
{
    internal static readonly Color Backdrop = new(0f, 0f, 0f, 0.28f);
    private static readonly Color DialogueBackdrop = new(0.035f, 0.045f, 0.095f, 0.17f);
    private static readonly Color DialogueText = new(0.96f, 0.97f, 1f);
    private static readonly Color DialogueAccent = new(0.74f, 0.77f, 1f);
    private static readonly Color PanelFill = new(0.083f, 0.095f, 0.18f, 0.96f);
    private static readonly Color PanelEdge = new(0.41f, 0.45f, 0.66f, 0.86f);
    private static Sprite panelSprite;

    internal GameObject Root { get; }
    private RectTransform Content { get; }

    private readonly Font font;
    private readonly GameObject missionArtwork;
    private readonly GameObject ariArtwork;

    internal DialogueUI(string name, Transform parent, Font font, Texture2D ariPortrait, Texture2D missionPortrait = null)
    {
        this.font = font;
        var overlay = CreateOverlay(name, parent);
        Root = overlay.gameObject;
        missionArtwork = CreatePortrait(overlay, "Mission Portrait", missionPortrait, left: false);
        ariArtwork = CreatePortrait(overlay, "Ari Portrait", ariPortrait, left: true);
        Content = CreateAnchoredRect("Safe Area", overlay, Vector2.zero, Vector2.one);
    }

    internal void SetSafeArea(Vector2 min, Vector2 max)
    {
        Content.anchorMin = min;
        Content.anchorMax = max;
    }

    internal Button CreatePanel(string speaker, out Text line) => CreatePanel(Content, font, speaker, out line);

    internal void ShowGraph(MissionDialogue dialogue, string savedNode, Action<string> onNodeShown, Action<string> onFinished)
    {
        if (ariArtwork)
            ariArtwork.SetActive(false);

        RectTransform step = null;
        ShowNode(dialogue.FindNode(savedNode) != null ? savedNode : dialogue.StartNodeId);

        void ShowNode(string nodeId)
        {
            if (step)
            {
                step.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(step.gameObject);
            }

            var node = dialogue.FindNode(nodeId);
            if (node != null && nodeId != savedNode)
            {
                onNodeShown(nodeId);
                savedNode = nodeId;
            }
            if (node != null && (node.type != "Choice" || !string.IsNullOrEmpty(node.textId)))
            {
                bool showPortrait = dialogue.ShouldShowPortrait(node.characterId);
                bool ariSpeaking = ariArtwork && node.characterId == "ari";
                if (ariArtwork)
                    ariArtwork.SetActive(showPortrait && ariSpeaking);
                if (missionArtwork)
                    missionArtwork.SetActive(showPortrait && !ariSpeaking);
            }

            switch (node?.type)
            {
                case "Dialogue":
                case "Narration":
                {
                    var button = CreateNodePanel(Content, font, dialogue, node);
                    step = (RectTransform)button.transform;
                    button.onClick.AddListener(() => ShowNode(node.nextNodeId));
                    break;
                }
                case "Choice" when node.choices?.Count > 0:
                    step = CreateChoices(Content, font, dialogue, node, ShowNode);
                    break;
                case "End":
                    onFinished(node.endMode);
                    break;
                default:
                    Debug.LogWarning($"Cannot show mission dialogue node '{nodeId}' ({node?.type ?? "missing"}).");
                    onFinished(null);
                    break;
            }
        }
    }

    private static RectTransform CreateOverlay(string name, Transform parent)
    {
        var overlay = CreateAnchoredRect(name, parent, Vector2.zero, Vector2.one);
        overlay.gameObject.AddComponent<Image>().color = DialogueBackdrop;
        return overlay;
    }

    private static Button CreatePanel(RectTransform safeArea, Font font, string speaker,
        out Text line, bool showSpeaker = true, bool showAdvance = true)
    {
        var panel = CreateAnchoredRect("Dialogue Panel", safeArea, new Vector2(.075f, .045f), new Vector2(.925f, .275f));
        var button = CreateSurfaceButton(panel);

        if (showSpeaker)
        {
            var name = CreateDialogueLabel(font, "Speaker", panel, .64f, .9f, 22, left: 41f);
            name.text = speaker;
            name.color = DialogueAccent;
            name.fontStyle = FontStyle.Bold;
            var accent = CreateRect("Speaker Accent", panel, new Vector2(0f, .77f), new Vector2(3f, 16f),
                new Vector2(32f, 0f));
            var mark = accent.gameObject.AddComponent<Image>();
            mark.color = DialogueAccent;
            mark.raycastTarget = false;
        }

        line = CreateDialogueLabel(font, "Line", panel, .13f, showSpeaker ? .64f : .87f, 30,
            right: showAdvance ? 62f : 32f);
        if (showAdvance)
            CreateChevron(panel, .33f, 0f);

        button.transition = Selectable.Transition.None;
        return button;
    }

    private static Button CreateChoiceButton(RectTransform parent, Font font, string text, float bottom, float top)
    {
        var rect = CreateAnchoredRect("Dialogue Choice", parent, new Vector2(0f, bottom), new Vector2(1f, top));
        var button = CreateSurfaceButton(rect);
        var label = CreateDialogueLabel(font, "Choice Text", rect, .12f, .88f, 25, right: 62f);
        label.text = text;
        CreateChevron(rect, .5f, 90f);

        var colors = button.colors;
        colors.normalColor = new Color(.8f, .83f, .94f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.64f, .68f, .90f);
        colors.colorMultiplier = 1.2f;
        button.colors = colors;
        return button;
    }

    private static Button CreateSurfaceButton(RectTransform rect)
    {
        if (!panelSprite)
            panelSprite = CreatePanelSprite();

        var surface = rect.gameObject.AddComponent<Image>();
        surface.sprite = panelSprite;
        surface.type = Image.Type.Sliced;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    private static Sprite CreatePanelSprite()
    {
        const int size = 36;
        const float radius = 14f;
        const float straightHalfExtent = size * 0.5f - radius - 1f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x + .5f - size * .5f) - straightHalfExtent);
                float dy = Mathf.Max(0f, Mathf.Abs(y + .5f - size * .5f) - straightHalfExtent);
                float distance = radius - new Vector2(dx, dy).magnitude;
                Color pixel = Color.Lerp(PanelEdge, PanelFill, Mathf.Clamp01(distance - .7f));
                pixel.a *= Mathf.Clamp01(distance + .5f);
                pixels[y * size + x] = pixel;
            }
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100f, 0,
            SpriteMeshType.FullRect, Vector4.one * 16f);
    }

    private static void CreateChevron(Transform parent, float height, float rotation)
    {
        var chevron = CreateRect("Dialogue Chevron", parent, new Vector2(1f, height), Vector2.zero,
            new Vector2(-31f, 0f));
        chevron.localRotation = Quaternion.Euler(0f, 0f, rotation);
        for (int side = -1; side <= 1; side += 2)
        {
            var stroke = CreateRect("Stroke", chevron, Vector2.one * .5f, new Vector2(9f, 2f),
                new Vector2(side * 3f, 0f));
            stroke.localRotation = Quaternion.Euler(0f, 0f, side * 38f);
            var image = stroke.gameObject.AddComponent<Image>();
            image.color = DialogueAccent;
            image.raycastTarget = false;
        }
    }

    private static GameObject CreatePortrait(RectTransform overlay, string name, Texture2D texture, bool left)
    {
        if (!texture)
            return null;

        var frame = CreateAnchoredRect(name, overlay,
            new Vector2(left ? 0f : .38f, 0f), new Vector2(left ? .62f : 1f, .96f));
        var rect = CreateAnchoredRect("Portrait", frame, Vector2.zero, Vector2.one);
        rect.pivot = left ? Vector2.zero : Vector2.right;
        var artwork = rect.gameObject.AddComponent<RawImage>();
        artwork.texture = texture;
        artwork.raycastTarget = false;
        var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)texture.width / texture.height;
        return frame.gameObject;
    }

    private static Text CreateDialogueLabel(Font font, string name, Transform parent, float bottom, float top,
        int size, float left = 32f, float right = 32f)
    {
        var label = CreateLabel(font, name, parent, Vector2.zero, size);
        label.rectTransform.anchorMin = new Vector2(0f, bottom);
        label.rectTransform.anchorMax = new Vector2(1f, top);
        label.rectTransform.offsetMin = new Vector2(left, 0f);
        label.rectTransform.offsetMax = new Vector2(-right, 0f);
        label.alignment = TextAnchor.MiddleLeft;
        label.color = DialogueText;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        return label;
    }

    private static Button CreateNodePanel(RectTransform parent, Font font, MissionDialogue dialogue, StoryDialogueNode node,
        bool showAdvance = true)
    {
        var button = CreatePanel(parent, font, dialogue.GetSpeaker(node.characterId), out var line,
            showSpeaker: node.characterId != "system", showAdvance: showAdvance);
        line.text = dialogue.GetText(node.textId);
        return button;
    }

    private static RectTransform CreateChoices(RectTransform parent, Font font, MissionDialogue dialogue, StoryDialogueNode node, Action<string> showNode)
    {
        var step = CreateAnchoredRect("Dialogue Choices", parent, Vector2.zero, Vector2.one);
        var choiceArea = CreateAnchoredRect("Choice Buttons", step, new Vector2(.075f, .045f), new Vector2(.925f, .29f));
        for (int index = 0; index < node.choices.Count; index++)
        {
            var option = node.choices[index];
            float top = 1f - (float)index / node.choices.Count;
            float bottom = top - .88f / node.choices.Count;
            var choice = CreateChoiceButton(choiceArea, font, dialogue.GetText(option.textId), bottom, top);
            choice.onClick.AddListener(() => showNode(option.nextNodeId));
        }

        if (!string.IsNullOrEmpty(node.textId))
        {
            var prompt = CreateNodePanel(step, font, dialogue, node, showAdvance: false);
            var rect = (RectTransform)prompt.transform;
            rect.anchorMin = new Vector2(.075f, .31f);
            rect.anchorMax = new Vector2(.925f, .54f);
            prompt.interactable = false;
        }

        return step;
    }
}
