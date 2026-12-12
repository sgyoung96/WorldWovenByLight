using System;
using UnityEngine;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class DialogueUI
{
    internal static readonly Color Backdrop = new(0f, 0f, 0f, 0.28f);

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
        overlay.gameObject.AddComponent<Image>().color = Backdrop;
        return overlay;
    }

    private static Button CreatePanel(RectTransform safeArea, Font font, string speaker,
        out Text line, bool showSpeaker = true)
    {
        var panel = CreateAnchoredRect("Dialogue Panel", safeArea, new Vector2(.07f, .035f), new Vector2(.93f, .26f));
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

    private static Button CreateChoiceButton(RectTransform parent, Font font, string text, float bottom, float top)
    {
        var rect = CreateAnchoredRect("Dialogue Choice", parent, new Vector2(0f, bottom), new Vector2(1f, top));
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

    private static Button CreateNodePanel(RectTransform parent, Font font, MissionDialogue dialogue, StoryDialogueNode node)
    {
        var button = CreatePanel(parent, font, dialogue.GetSpeaker(node.characterId), out var line,
            showSpeaker: node.characterId != "system");
        line.text = dialogue.GetText(node.textId);
        return button;
    }

    private static RectTransform CreateChoices(RectTransform parent, Font font, MissionDialogue dialogue, StoryDialogueNode node, Action<string> showNode)
    {
        var step = CreateAnchoredRect("Dialogue Choices", parent, Vector2.zero, Vector2.one);
        var choiceArea = CreateAnchoredRect("Choice Buttons", step, new Vector2(.07f, .035f), new Vector2(.93f, .29f));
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
            var prompt = CreateNodePanel(step, font, dialogue, node);
            var rect = (RectTransform)prompt.transform;
            rect.anchorMin = new Vector2(.07f, .31f);
            rect.anchorMax = new Vector2(.93f, .535f);
            prompt.interactable = false;
        }

        return step;
    }
}
