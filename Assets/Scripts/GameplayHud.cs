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
    private const float StatusPanelWidth = 184f;
    private const float StatusPanelHeight = 102f;
    private const float SettingsIconSize = 48f;

    private RectTransform healthFill;

    private Text healthAmount;

    internal void SetHealth(int current, int maximum)
    {
        healthFill.anchorMax = new Vector2((float)current / maximum, 1f);
        healthAmount.text = $"{current}/{maximum}";
    }

    private Button missionButton;
    private GameObject missionBadge;
    private RectTransform missionDismissArea;
    private Text missionCategory;
    private Text missionTitle;
    private Text missionInstructions;
    private RectTransform missionDetails;
    private Text missionStatus;
    private Text[] missionObjectiveProgress;
    private MissionCatalog.Definition currentMission;
    private bool missionComplete;
    private DialogueUI missionDialogue;
    private GameObject gameOverScreen;

    internal bool IsModalOpen => settingsMenu.IsOpen || missionDetails.gameObject.activeSelf || missionDialogue != null || gameOverScreen;
    internal bool CanCompleteMainMission => currentMission?.MissionCategory == MissionCatalog.Category.Main && !missionComplete;
    private static string GetMissionCategoryText(MissionCatalog.Category category) =>
        SystemText.Get(category == MissionCatalog.Category.Main ? "game.mission.main" : "game.mission.sub");

    internal GameplayHud(RectTransform safeArea, Font font, Sprite disc, InspectionMission inspectionMission,
        Action releaseJoystick)
    {
        this.safeArea = safeArea;
        this.font = font;
        this.disc = disc;
        this.inspectionMission = inspectionMission;
        Image settingsIcon = CreateSettingsIcon();
        CreateAriStatusPanel();
        CreateMissionHud(releaseJoystick);
        if (inspectionMission && inspectionMission.TryInitialize())
            SetMission(inspectionMission.Definition, inspectionMission.ObjectiveCount);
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
        RefreshMissionHud();
        if (missionObjectiveProgress != null && inspectionMission.TryStartIntro())
            ShowMissionIntro(inspectionMission.Category, inspectionMission.Title);
    }

    internal bool TryCompleteMainMission()
    {
        if (!CanCompleteMainMission)
            return false;

        return missionObjectiveProgress != null ? inspectionMission.TryComplete() :
            MissionRepository.TryMarkCompleted(currentMission.id);
    }

    internal void ShowMissionIntro(MissionCatalog.Definition mission, Texture2D portrait,
        Texture2D ariPortrait, MissionDialogue dialogue, Action startCombat)
    {
        if (currentMission?.id != mission.id)
        {
            SetMission(mission);
            RefreshMissionHud();
        }

        if (currentMission.id == mission.id && missionComplete)
            return;

        SetMissionDetailsOpen(false);
        string savedNode = MissionRepository.ReadDialogueNode(mission.id);
        if (dialogue != null)
            ShowMissionDialogue(dialogue, portrait, ariPortrait, savedNode, startCombat);

        if (string.IsNullOrEmpty(savedNode))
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

    private void ShowMissionDialogue(MissionDialogue dialogue, Texture2D portrait, Texture2D ariPortrait,
        string savedNode, Action startCombat)
    {
        missionDialogue = new DialogueUI("Mission Dialogue", safeArea.parent, font, ariPortrait, portrait);
        missionDialogue.SetSafeArea(safeArea.anchorMin, safeArea.anchorMax);
        missionDialogue.ShowGraph(dialogue, savedNode, node => MissionRepository.SaveDialogueNode(currentMission.id, node), endMode =>
        {
            missionDialogue.Root.SetActive(false);
            UnityEngine.Object.Destroy(missionDialogue.Root);
            missionDialogue = null;

            if (endMode == "GameOver")
                gameOverScreen = GameOverSequence.Show(safeArea.parent, font);
            else if (endMode == "StartCombat")
                startCombat();
        });
    }

    internal void Disable()
    {
        MissionRepository.ProgressSaved -= OnProgressSaved;
        settingsMenu.Close();
        SetMissionDetailsOpen(false);
    }

    private void OnProgressSaved(string missionId)
    {
        if (currentMission?.id == missionId)
            RefreshMissionHud();
    }

    internal void SetInspecting(bool inspecting)
    {
        missionButton.interactable = !inspecting;
        if (inspecting)
            SetMissionDetailsOpen(false);
    }

    private void SetMissionDetailsOpen(bool open)
    {
        missionDismissArea.gameObject.SetActive(open);
        missionDetails.gameObject.SetActive(open);
    }

    private void CreateMissionHud(Action releaseJoystick)
    {
        missionDismissArea = CreateAnchoredRect("Dismiss Mission Details", safeArea, Vector2.zero, Vector2.one);
        var outside = missionDismissArea.gameObject.AddComponent<Image>();
        outside.color = Color.clear;
        var dismiss = outside.gameObject.AddComponent<Button>();
        dismiss.targetGraphic = outside;
        dismiss.transition = Selectable.Transition.None;
        dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
        dismiss.onClick.AddListener(() => SetMissionDetailsOpen(false));

        var icon = CreateDiscImage(disc, "Mission Icon", safeArea, Vector2.one, SettingsIconSize, Vector2.zero, Gold);
        icon.rectTransform.pivot = Vector2.one;
        var center = Vector2.one * .5f;
        CreateDiscImage(disc, "Background", icon.transform, center, SettingsIconSize - 3f, Vector2.zero,
            new Color(Ink.r, Ink.g, Ink.b));
        for (int line = 0; line < 3; line++)
        {
            float y = -15f - 7f * line;
            CreateMissionMark(icon.transform, new Vector2(12f, y), new Vector2(4f, 4f));
            CreateMissionMark(icon.transform, new Vector2(20f, y), new Vector2(16f, 4f));
        }

        missionBadge = CreateDiscImage(disc, "Active Mission Badge", icon.transform, Vector2.one, 13f,
            new Vector2(-5f, -5f), new Color(1f, .42f, .26f)).gameObject;
        missionBadge.SetActive(false);
        icon.raycastTarget = true;
        missionButton = icon.gameObject.AddComponent<Button>();
        missionButton.targetGraphic = icon;
        missionButton.transition = Selectable.Transition.None;
        missionButton.navigation = new Navigation { mode = Navigation.Mode.None };
        missionButton.onClick.AddListener(() =>
        {
            if (!missionDetails.gameObject.activeSelf)
                releaseJoystick();
            SetMissionDetailsOpen(!missionDetails.gameObject.activeSelf);
        });

        missionDetails = CreateRect("Mission Details", safeArea, Vector2.one, new Vector2(278f, 108f), Vector2.zero);
        missionDetails.pivot = Vector2.one;
        missionDetails.gameObject.AddComponent<Image>().color = Ink;
        missionCategory = CreateMissionLabel(missionDetails, "Category", string.Empty,
            new Vector2(16f, -8f), new Vector2(170f, 20f), 15);
        missionCategory.color = Gold;
        missionTitle = CreateMissionLabel(missionDetails, "Title", SystemText.Get("game.mission.empty"),
            new Vector2(16f, -32f), new Vector2(246f, 28f), 21);
        missionTitle.fontStyle = FontStyle.Bold;
        missionStatus = CreateMissionLabel(missionDetails, "Status", string.Empty,
            new Vector2(190f, -8f), new Vector2(72f, 20f), 17);
        missionStatus.alignment = TextAnchor.MiddleRight;
        missionInstructions = CreateMissionLabel(missionDetails, "Instructions", string.Empty,
            new Vector2(16f, -62f), new Vector2(246f, 36f), 16);
        PositionMissionHud();
        SetMissionDetailsOpen(false);
    }

    private void SetMission(MissionCatalog.Definition mission, int inspectionCount = 0)
    {
        if (missionObjectiveProgress != null)
        {
            foreach (var progress in missionObjectiveProgress)
                UnityEngine.Object.Destroy(progress.transform.parent.gameObject);
            missionObjectiveProgress = null;
        }
        currentMission = mission;
        missionCategory.text = GetMissionCategoryText(mission.MissionCategory);
        missionTitle.text = mission.title;
        missionInstructions.text = mission.description;
        missionDetails.sizeDelta = new Vector2(278f, 108f + 34f * inspectionCount);
        if (inspectionCount == 0)
            return;

        missionObjectiveProgress = new Text[inspectionCount];
        for (int index = 0; index < inspectionCount; index++)
        {
            var row = CreateRect("Objective Row", missionDetails, Vector2.up, new Vector2(278f, 34f),
                new Vector2(0f, -98f - 34f * index));
            row.pivot = Vector2.up;
            CreateMissionLabel(row, "Objective", inspectionMission.GetObjective(index).ProximityText,
                new Vector2(16f, 0f), new Vector2(193f, 34f), 18);
            missionObjectiveProgress[index] = CreateMissionLabel(row, "Pages Opened", string.Empty,
                new Vector2(220f, 0f), new Vector2(42f, 34f), 17);
        }
    }

    private void CreateAriStatusPanel()
    {
        var panel = CreateRect("Ari Status", safeArea, Vector2.up, new Vector2(StatusPanelWidth, StatusPanelHeight),
            new Vector2(HudInset, -HudInset));
        panel.pivot = Vector2.up;
        var background = panel.gameObject.AddComponent<Image>();
        background.color = Ink;
        background.raycastTarget = false;

        var level = CreateLabel(font, "Level", panel, Vector2.zero, 16);
        level.rectTransform.anchorMin = Vector2.up;
        level.rectTransform.anchorMax = Vector2.one;
        level.rectTransform.offsetMin = new Vector2(10f, -27f);
        level.rectTransform.offsetMax = new Vector2(-10f, -3f);
        level.alignment = TextAnchor.MiddleLeft;
        level.fontStyle = FontStyle.Bold;
        level.color = Gold;
        level.text = SystemText.Format("game.stat.level", 1);

        healthFill = CreateStatBar(panel, "HP", SystemText.Get("game.stat.hp"), -39f, 1f, new Color(.93f, .38f, .38f));
        healthAmount = CreateLabel(font, "HP Amount", healthFill.parent, new Vector2(100f, 22f), 14);
        healthAmount.fontStyle = FontStyle.Bold;
        var shadow = healthAmount.gameObject.AddComponent<Shadow>();
        shadow.effectColor = Color.black;
        shadow.effectDistance = new Vector2(1f, -1f);
        CreateStatBar(panel, "MP", SystemText.Get("game.stat.mp"), -63f, 1f, new Color(.37f, .69f, .96f));
        CreateStatBar(panel, "EXP", SystemText.Get("game.stat.exp"), -87f, 0f, Gold);
    }

    private RectTransform CreateStatBar(RectTransform panel, string name, string caption, float y, float fraction, Color color)
    {
        var label = CreateLabel(font, name + " Label", panel, new Vector2(40f, 24f), 16);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.up;
        label.rectTransform.anchoredPosition = new Vector2(30f, y);
        label.alignment = TextAnchor.MiddleLeft;
        label.fontStyle = FontStyle.Bold;
        label.text = caption;

        var track = CreateRect(name + " Track", panel, Vector2.up, new Vector2(122f, 10f), new Vector2(112f, y));
        var trackImage = track.gameObject.AddComponent<Image>();
        trackImage.color = new Color(.31f, .28f, .35f);
        trackImage.raycastTarget = false;
        var fill = CreateAnchoredRect(name + " Fill", track, Vector2.zero, new Vector2(fraction, 1f));
        var fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = color;
        fillImage.raycastTarget = false;
        return fill;
    }

    private Image CreateSettingsIcon()
    {
        float inset = HudInset + SettingsIconSize * 0.5f;
        var outline = CreateDiscImage(disc, "Settings Icon", safeArea, Vector2.up, SettingsIconSize,
            new Vector2(inset, -(inset + StatusPanelHeight + 8f)), Gold);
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
        missionDialogue?.SetSafeArea(safeArea.anchorMin, safeArea.anchorMax);

        var canvasSize = ((RectTransform)safeArea.parent).rect.size;
        missionDismissArea.offsetMin = -Vector2.Scale(safeArea.anchorMin, canvasSize);
        missionDismissArea.offsetMax = Vector2.Scale(Vector2.one - safeArea.anchorMax, canvasSize);

        const float gap = 10f;
        var header = (RectTransform)missionButton.transform;
        float minimumWidth = HudInset * 2f + StatusPanelWidth + gap + header.rect.width;
        float rowOffset = safeArea.rect.width < minimumWidth ? StatusPanelHeight + gap : 0f;
        float top = HudInset + rowOffset;
        header.anchoredPosition = new Vector2(-HudInset, -top);
        missionDetails.anchoredPosition = new Vector2(-HudInset, -(top + header.rect.height + 7f));
    }

    private void RefreshMissionHud()
    {
        if (currentMission == null)
            return;

        if (missionObjectiveProgress == null)
        {
            missionComplete = MissionRepository.IsCompleted(currentMission.id);
            missionStatus.text = missionComplete ? SystemText.Get("game.mission.complete") : string.Empty;
            missionStatus.color = Gold;
            missionBadge.SetActive(!missionComplete);
            return;
        }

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

        missionComplete = completed == objectiveCount;
        missionBadge.SetActive(!missionComplete);
        missionStatus.text = missionComplete ? SystemText.Get("game.mission.complete") :
            SystemText.Format("game.mission.progress", completed, objectiveCount);
        missionStatus.color = missionComplete ? Gold : Parchment;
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
