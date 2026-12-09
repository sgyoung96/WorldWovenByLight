using System;
using UnityEngine;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class GameplayHud
{
    private readonly RectTransform safeArea;
    private readonly Font font;
    private readonly Sprite disc;
    private readonly InspectionMission inspectionMission;
    private readonly SettingsMenu settingsMenu;
    private const float HudInset = 18f;
    private const float SettingsIconSize = 48f;

    private Button missionButton;
    private RectTransform missionDetails;
    private Text missionStatus;
    private Text[] missionObjectiveProgress;
    private GameObject missionDialogue;
    private RectTransform dialogueSafeArea;

    internal bool IsModalOpen => settingsMenu.IsOpen || missionDialogue;
    private static string GetMissionCategoryText(MissionCatalog.Category category) =>
        SystemText.Get(category == MissionCatalog.Category.Main ? "game.mission.main" : "game.mission.sub");

    internal GameplayHud(RectTransform safeArea, Font font, Sprite disc, InspectionMission inspectionMission,
        string sceneMissionId, Action releaseJoystick)
    {
        this.safeArea = safeArea;
        this.font = font;
        this.disc = disc;
        this.inspectionMission = inspectionMission;
        Image settingsIcon = CreateSettingsIcon();
        if (inspectionMission && inspectionMission.TryInitialize())
            CreateMissionHud(inspectionMission.Category, inspectionMission.Title, inspectionMission.Description,
                inspectionMission.ObjectiveCount);
        else if (!string.IsNullOrEmpty(sceneMissionId) && MissionCatalog.TryGet(sceneMissionId, out var mission))
            CreateMissionHud(mission.MissionCategory, mission.title, mission.description);
        settingsMenu = new SettingsMenu(safeArea, font);
        settingsIcon.raycastTarget = true;
        var settingsButton = settingsIcon.gameObject.AddComponent<Button>();
        settingsButton.targetGraphic = settingsIcon;
        settingsButton.navigation = new Navigation { mode = Navigation.Mode.None };
        settingsButton.onClick.AddListener(() =>
        {
            releaseJoystick();
            settingsMenu.Open();
        });
    }

    internal void Enable()
    {
        MissionRepository.ProgressSaved += OnProgressSaved;
        if (!missionStatus)
            return;

        RefreshMissionHud();
        if (inspectionMission.TryStartIntro())
            ShowMissionIntro(inspectionMission.Category, inspectionMission.Title);
    }

    internal void ShowMissionIntro(MissionCatalog.Definition mission, Texture2D portrait,
        Texture2D ariPortrait, MissionDialogue dialogue)
    {
        if (dialogue != null)
            ShowMissionDialogue(dialogue, portrait, ariPortrait);

        ShowMissionIntro(mission.MissionCategory, mission.title, safeArea.parent);
    }

    private void ShowMissionIntro(MissionCatalog.Category category, string missionTitle, Transform parent = null)
    {
        var title = CreateLabel(font, "Mission Intro", parent ?? safeArea, new Vector2(0f, 104f), 40);
        title.rectTransform.anchorMin = new Vector2(0.05f, 0.5f);
        title.rectTransform.anchorMax = new Vector2(0.95f, 0.5f);
        title.fontStyle = FontStyle.Bold;
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 16;
        title.resizeTextMaxSize = 40;
        title.text = $"{GetMissionCategoryText(category)}. {missionTitle}";
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(2f, -2f);
        title.gameObject.AddComponent<MissionIntroFade>();
    }

    private void ShowMissionDialogue(MissionDialogue dialogue, Texture2D portrait, Texture2D ariPortrait)
    {
        var overlay = CreateDialogueRect("Mission Dialogue", safeArea.parent, Vector2.zero, Vector2.one);
        missionDialogue = overlay.gameObject;
        overlay.gameObject.AddComponent<Image>().color = DialogueBackdrop;

        var missionArtwork = CreateMissionPortrait(overlay, "Mission Portrait", portrait, false);
        var ariArtwork = CreateMissionPortrait(overlay, "Ari Portrait", ariPortrait, true);

        dialogueSafeArea = CreateDialogueRect("Safe Area", overlay, safeArea.anchorMin, safeArea.anchorMax);
        RectTransform step = null;
        ShowNode(dialogue.StartNodeId);

        void ShowNode(string nodeId)
        {
            if (step)
            {
                step.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(step.gameObject);
            }

            var node = dialogue.FindNode(nodeId);
            if (node != null && (node.type != "Choice" || !string.IsNullOrEmpty(node.textId)))
            {
                bool ariSpeaking = ariArtwork && node.characterId == "ari";
                if (ariArtwork)
                    ariArtwork.SetActive(ariSpeaking);
                if (missionArtwork)
                    missionArtwork.SetActive(!ariSpeaking);
            }

            switch (node?.type)
            {
                case "Dialogue":
                case "Narration":
                {
                    var button = CreateDialoguePanel(dialogueSafeArea, font, dialogue.GetSpeaker(node.characterId), out var line);
                    line.text = dialogue.GetText(node.textId);
                    step = (RectTransform)button.transform;
                    button.onClick.AddListener(() => ShowNode(node.nextNodeId));
                    break;
                }
                case "Choice" when node.choices?.Count > 0:
                    step = ShowMissionChoices(dialogue, node, ShowNode);
                    break;
                case "End":
                    CloseMissionDialogue();
                    break;
                default:
                    Debug.LogWarning($"Cannot show mission dialogue node '{nodeId}' ({node?.type ?? "missing"}).");
                    CloseMissionDialogue();
                    break;
            }
        }
    }

    private static GameObject CreateMissionPortrait(RectTransform overlay, string name, Texture2D texture, bool left)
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
        frame.gameObject.SetActive(!left);
        return frame.gameObject;
    }

    private RectTransform ShowMissionChoices(MissionDialogue dialogue, StoryDialogueNode node, Action<string> showNode)
    {
        var step = CreateDialogueRect("Dialogue Choices", dialogueSafeArea, Vector2.zero, Vector2.one);
        var choiceArea = CreateDialogueRect("Choice Buttons", step, new Vector2(.07f, .035f), new Vector2(.93f, .29f));
        for (int index = 0; index < node.choices.Count; index++)
        {
            var option = node.choices[index];
            float top = 1f - (float)index / node.choices.Count;
            float bottom = top - .88f / node.choices.Count;
            var choice = CreateDialogueChoice(choiceArea, font, dialogue.GetText(option.textId), bottom, top);
            choice.onClick.AddListener(() => showNode(option.nextNodeId));
        }

        if (!string.IsNullOrEmpty(node.textId))
        {
            var prompt = CreateDialoguePanel(step, font, dialogue.GetSpeaker(node.characterId), out var line);
            var rect = (RectTransform)prompt.transform;
            rect.anchorMin = new Vector2(.07f, .31f);
            rect.anchorMax = new Vector2(.93f, .535f);
            line.text = dialogue.GetText(node.textId);
            prompt.interactable = false;
        }

        return step;
    }

    private void CloseMissionDialogue()
    {
        missionDialogue.SetActive(false);
        UnityEngine.Object.Destroy(missionDialogue);
        missionDialogue = null;
        dialogueSafeArea = null;
    }

    internal void Disable()
    {
        MissionRepository.ProgressSaved -= OnProgressSaved;
        settingsMenu.Close();
    }

    private void OnProgressSaved(string missionId)
    {
        if (missionStatus && inspectionMission.Id == missionId)
            RefreshMissionHud();
    }

    internal void SetInspecting(bool inspecting)
    {
        if (missionButton)
        {
            missionButton.interactable = !inspecting;
            if (inspecting)
                missionDetails.gameObject.SetActive(false);
        }
    }

    private void CreateMissionHud(MissionCatalog.Category missionCategory, string title, string description,
        int inspectionCount = 0)
    {
        var header = CreateRect("Mission", safeArea, Vector2.one, new Vector2(242f, 62f), Vector2.zero);
        header.pivot = Vector2.one;
        var background = header.gameObject.AddComponent<Image>();
        background.color = Ink;
        missionButton = header.gameObject.AddComponent<Button>();
        missionButton.targetGraphic = background;
        missionButton.transition = Selectable.Transition.None;
        missionButton.navigation = new Navigation { mode = Navigation.Mode.None };
        missionButton.onClick.AddListener(() => missionDetails.gameObject.SetActive(!missionDetails.gameObject.activeSelf));

        for (int line = 0; line < 3; line++)
        {
            float y = -21f - 8f * line;
            CreateMissionMark(header, new Vector2(15f, y), new Vector2(4f, 4f));
            CreateMissionMark(header, new Vector2(23f, y), new Vector2(15f, 4f));
        }

        var category = CreateMissionLabel(header, "Category", GetMissionCategoryText(missionCategory),
            new Vector2(51f, -8f), new Vector2(132f, 20f), 15);
        category.color = Gold;
        float titleWidth = inspectionCount > 0 ? 132f : 175f;
        CreateMissionLabel(header, "Title", title,
            new Vector2(51f, -29f), new Vector2(titleWidth, 25f), 21).fontStyle = FontStyle.Bold;

        missionDetails = CreateRect(inspectionCount > 0 ? "Mission Checklist" : "Mission Details",
            safeArea, Vector2.one, new Vector2(278f, 52f + 34f * inspectionCount), Vector2.zero);
        missionDetails.pivot = Vector2.one;
        PositionMissionHud();
        missionDetails.gameObject.AddComponent<Image>().color = Ink;
        CreateMissionLabel(missionDetails, "Instructions", description,
            new Vector2(16f, -10f), new Vector2(246f, 30f), 16);
        missionDetails.gameObject.SetActive(false);

        if (inspectionCount == 0)
            return;

        missionStatus = CreateMissionLabel(header, "Status", string.Empty,
            new Vector2(187f, 0f), new Vector2(41f, 62f), 17);
        missionObjectiveProgress = new Text[inspectionCount];
        for (int index = 0; index < inspectionCount; index++)
        {
            float y = -44f - 34f * index;
            CreateMissionLabel(missionDetails, "Objective", inspectionMission.GetObjective(index).ProximityText,
                new Vector2(16f, y), new Vector2(193f, 34f), 18);
            missionObjectiveProgress[index] = CreateMissionLabel(missionDetails, "Pages Opened", string.Empty,
                new Vector2(220f, y), new Vector2(42f, 34f), 17);
        }
    }

    private Image CreateSettingsIcon()
    {
        float inset = HudInset + SettingsIconSize * 0.5f;
        var outline = CreateDiscImage(disc, "Settings Icon", safeArea, Vector2.up, SettingsIconSize,
            new Vector2(inset, -inset), Gold);
        Transform icon = outline.transform;
        icon.SetAsFirstSibling();
        Vector2 center = Vector2.one * 0.5f;
        var surface = new Color(Ink.r, Ink.g, Ink.b);
        CreateDiscImage(disc, "Background", icon, center, SettingsIconSize - 3f, Vector2.zero, surface);

        for (int index = 0; index < 4; index++)
        {
            var teeth = CreateRect("Gear Teeth", icon, center, new Vector2(5f, 30f), Vector2.zero);
            teeth.localRotation = Quaternion.Euler(0f, 0f, 45f * index);
            var image = teeth.gameObject.AddComponent<Image>();
            image.color = Parchment;
            image.raycastTarget = false;
        }

        CreateDiscImage(disc, "Gear Body", icon, center, 24f, Vector2.zero, Parchment);
        CreateDiscImage(disc, "Gear Center", icon, center, 10f, Vector2.zero, surface);
        return outline;
    }

    internal void PositionMissionHud()
    {
        if (dialogueSafeArea)
        {
            dialogueSafeArea.anchorMin = safeArea.anchorMin;
            dialogueSafeArea.anchorMax = safeArea.anchorMax;
        }

        if (!missionButton)
            return;

        const float gap = 10f;
        var header = (RectTransform)missionButton.transform;
        float minimumWidth = HudInset * 2f + SettingsIconSize + gap + header.rect.width;
        float rowOffset = safeArea.rect.width < minimumWidth ? SettingsIconSize + gap : 0f;
        float top = HudInset + rowOffset;
        header.anchoredPosition = new Vector2(-HudInset, -top);
        missionDetails.anchoredPosition = new Vector2(-HudInset, -(top + header.rect.height + 7f));
    }

    private void RefreshMissionHud()
    {
        int completed = 0;
        int objectiveCount = inspectionMission.ObjectiveCount;
        for (int index = 0; index < objectiveCount; index++)
        {
            PrismProximity objective = inspectionMission.GetObjective(index);
            int opened = inspectionMission.GetOpenedPageCount(objective);
            bool objectiveComplete = opened == objective.InspectionPageCount;
            if (objectiveComplete)
                completed++;

            missionObjectiveProgress[index].text = SystemText.Format("game.mission.progress", opened, objective.InspectionPageCount);
            missionObjectiveProgress[index].color = objectiveComplete ? Gold : Parchment;
        }

        bool complete = completed == objectiveCount;
        missionStatus.text = complete ? SystemText.Get("game.mission.complete") :
            SystemText.Format("game.mission.progress", completed, objectiveCount);
        missionStatus.color = complete ? Gold : Parchment;
    }

    private Text CreateMissionLabel(Transform parent, string name, string text, Vector2 position,
        Vector2 size, int fontSize)
    {
        Text label = CreateLabel(font, name, parent, size, fontSize);
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = position;
        label.alignment = TextAnchor.MiddleLeft;
        label.text = text;
        return label;
    }

    private static void CreateMissionMark(Transform parent, Vector2 position, Vector2 size)
    {
        var rect = CreateRect("Checklist Icon", parent, Vector2.up, size, Vector2.zero);
        rect.pivot = Vector2.up;
        rect.anchoredPosition = position;
        var mark = rect.gameObject.AddComponent<Image>();
        mark.color = Gold;
        mark.raycastTarget = false;
    }
}
