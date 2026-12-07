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
    private RectTransform missionChecklist;
    private Text missionStatus;
    private Text[] missionObjectiveProgress;

    internal bool IsSettingsOpen => settingsMenu.IsOpen;
    private string MissionCategoryText => SystemText.Get(
        inspectionMission.Category == MissionCatalog.Category.Main ? "game.mission.main" : "game.mission.sub");

    internal GameplayHud(RectTransform safeArea, Font font, Sprite disc, InspectionMission inspectionMission,
        Action releaseJoystick)
    {
        this.safeArea = safeArea;
        this.font = font;
        this.disc = disc;
        this.inspectionMission = inspectionMission;
        Image settingsIcon = CreateSettingsIcon();
        if (inspectionMission && inspectionMission.TryInitialize())
            CreateMissionHud();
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
        if (!missionButton)
            return;

        RefreshMissionHud();
        if (inspectionMission.TryStartIntro())
            ShowMissionIntro();
    }

    private void ShowMissionIntro()
    {
        var title = CreateLabel(font, "Mission Intro", safeArea, new Vector2(0f, 104f), 40);
        title.rectTransform.anchorMin = new Vector2(0.05f, 0.5f);
        title.rectTransform.anchorMax = new Vector2(0.95f, 0.5f);
        title.fontStyle = FontStyle.Bold;
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 16;
        title.resizeTextMaxSize = 40;
        title.text = $"{MissionCategoryText}. {inspectionMission.Title}";
        var outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(2f, -2f);
        title.gameObject.AddComponent<MissionIntroFade>();
    }

    internal void Disable()
    {
        MissionRepository.ProgressSaved -= OnProgressSaved;
        settingsMenu.Close();
    }

    private void OnProgressSaved(string missionId)
    {
        if (missionButton && inspectionMission.Id == missionId)
            RefreshMissionHud();
    }

    internal void SetInspecting(bool inspecting)
    {
        if (missionButton)
        {
            missionButton.interactable = !inspecting;
            if (inspecting)
                missionChecklist.gameObject.SetActive(false);
        }
    }

    private void CreateMissionHud()
    {
        var header = CreateRect("Mission", safeArea, Vector2.one, new Vector2(242f, 62f), Vector2.zero);
        header.pivot = Vector2.one;
        var background = header.gameObject.AddComponent<Image>();
        background.color = Ink;
        missionButton = header.gameObject.AddComponent<Button>();
        missionButton.targetGraphic = background;
        missionButton.transition = Selectable.Transition.None;
        missionButton.navigation = new Navigation { mode = Navigation.Mode.None };
        missionButton.onClick.AddListener(() => missionChecklist.gameObject.SetActive(!missionChecklist.gameObject.activeSelf));

        for (int line = 0; line < 3; line++)
        {
            float y = -21f - 8f * line;
            CreateMissionMark(header, new Vector2(15f, y), new Vector2(4f, 4f));
            CreateMissionMark(header, new Vector2(23f, y), new Vector2(15f, 4f));
        }

        var category = CreateMissionLabel(header, "Category", MissionCategoryText,
            new Vector2(51f, -8f), new Vector2(132f, 20f), 15);
        category.color = Gold;
        CreateMissionLabel(header, "Title", inspectionMission.Title,
            new Vector2(51f, -29f), new Vector2(132f, 25f), 21).fontStyle = FontStyle.Bold;
        missionStatus = CreateMissionLabel(header, "Status", string.Empty,
            new Vector2(187f, 0f), new Vector2(41f, 62f), 17);

        int count = inspectionMission.ObjectiveCount;
        missionChecklist = CreateRect("Mission Checklist", safeArea, Vector2.one,
            new Vector2(278f, 52f + 34f * count), Vector2.zero);
        missionChecklist.pivot = Vector2.one;
        PositionMissionHud();
        missionChecklist.gameObject.AddComponent<Image>().color = Ink;
        CreateMissionLabel(missionChecklist, "Instructions", inspectionMission.Description,
            new Vector2(16f, -10f), new Vector2(246f, 30f), 16);

        missionObjectiveProgress = new Text[count];
        for (int index = 0; index < count; index++)
        {
            float y = -44f - 34f * index;
            CreateMissionLabel(missionChecklist, "Objective", inspectionMission.GetObjective(index).ProximityText,
                new Vector2(16f, y), new Vector2(193f, 34f), 18);
            missionObjectiveProgress[index] = CreateMissionLabel(missionChecklist, "Pages Opened", string.Empty,
                new Vector2(220f, y), new Vector2(42f, 34f), 17);
        }

        missionChecklist.gameObject.SetActive(false);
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
        if (!missionButton)
            return;

        const float gap = 10f;
        var header = (RectTransform)missionButton.transform;
        float minimumWidth = HudInset * 2f + SettingsIconSize + gap + header.rect.width;
        float rowOffset = safeArea.rect.width < minimumWidth ? SettingsIconSize + gap : 0f;
        float top = HudInset + rowOffset;
        header.anchoredPosition = new Vector2(-HudInset, -top);
        missionChecklist.anchoredPosition = new Vector2(-HudInset, -(top + header.rect.height + 7f));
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
