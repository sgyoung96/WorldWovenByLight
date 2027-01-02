using System;
using System.Linq;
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
    private readonly AriStatusMenu statusMenu;
    private readonly AriProgression progression;
    private readonly RectTransform systemNoticeLayer;
    private const float HudInset = 18f;
    private const float StatusPanelWidth = 184f;
    private const float StatusPanelHeight = 102f;
    private const float MenuButtonSize = 52f;
    private const float MenuButtonGap = 7f;
    private const int MenuButtonCount = 4;
    private const float SystemNoticeTopInset = 46f;
    private const float SystemNoticeRowHeight = 44f;
    private const float SystemNoticeHoldSeconds = 3f;
    private static readonly Color MenuButtonColor = new(0.14f, 0.13f, 0.22f, 0.93f);

    private RectTransform healthFill, manaFill, experienceFill;
    private Text healthAmount, manaAmount, level;

    internal void SetVitals(int health, int maxHealth, int mana, int maxMana)
    {
        healthFill.anchorMax = new Vector2((float)health / maxHealth, 1f);
        healthAmount.text = $"{health}/{maxHealth}";
        manaFill.anchorMax = new Vector2((float)mana / maxMana, 1f);
        manaAmount.text = $"{mana}/{maxMana}";
        statusMenu.SetVitals(health, maxHealth, mana, maxMana);
    }

    internal bool IsStatusOpen => statusMenu.IsOpen;

    private RectTransform menuRow;
    private Button missionButton;
    private Button settingsButton;
    private Button statusButton;
    private GameObject statusBadge;
    private GameObject missionBadge;
    private readonly MissionJournal missionJournal;
    private MissionCatalog.Definition currentMission;
    private DialogueUI missionDialogue;
    private GameObject gameOverScreen;
    private GameObject missionAcceptanceNotice;
    private GameObject lightFragmentNotice;
    private GameObject missionRewardNotice;
    private GameObject levelUpNotice;
    private GameObject attackIncreaseNotice;

    internal bool IsModalOpen => statusMenu.IsOpen || settingsMenu.IsOpen || missionJournal.IsOpen || missionDialogue != null || gameOverScreen;
    internal bool CanCompleteMainMission => currentMission?.MissionCategory == MissionCatalog.Category.Main &&
        !MissionRepository.IsCompleted(currentMission.id);

    internal GameplayHud(RectTransform safeArea, Font font, Sprite disc, HudActionIcons icons,
        InspectionMission inspectionMission, Action releaseJoystick, Texture2D portrait, AriProgression progression)
    {
        this.safeArea = safeArea;
        this.font = font;
        this.disc = disc;
        this.inspectionMission = inspectionMission;
        this.progression = progression;
        CreateAriStatusPanel();
        if (inspectionMission && inspectionMission.TryInitialize())
            currentMission = inspectionMission.Definition;
        CreateMenuRow(icons, releaseJoystick);
        missionJournal = new MissionJournal(safeArea, font, icons);
        settingsMenu = new SettingsMenu(safeArea, font);
        statusMenu = new AriStatusMenu(safeArea, font, icons, portrait, progression);
        PositionMissionHud();
        statusButton.onClick.AddListener(() =>
        {
            if (IsModalOpen)
                return;
            releaseJoystick();
            statusMenu.Open();
            RefreshStatusBadge();
        });
        systemNoticeLayer = CreateAnchoredRect("System Notices", safeArea, Vector2.zero, Vector2.one);
        var noticeCanvas = systemNoticeLayer.gameObject.AddComponent<Canvas>();
        noticeCanvas.overrideSorting = true;
        noticeCanvas.sortingOrder = 1;
        settingsButton.onClick.AddListener(() =>
        {
            releaseJoystick();
            missionJournal.Close();
            settingsMenu.Open();
        });
    }

    internal void Enable()
    {
        MissionRepository.RestoreCompletionRewards();
        progression.Changed += RefreshGrowth;
        progression.LeveledUp += ShowLevelUp;
        progression.AttackIncreased += ShowAttackIncrease;
        RefreshGrowth();
        RefreshStatusBadge();
        MissionRepository.ProgressSaved += OnProgressSaved;
        MissionRepository.LightFragmentRewardGranted += ShowMissionReward;
        RefreshMissionHud();
        if (inspectionMission && inspectionMission.Definition != null)
            TryShowMissionAcceptanceNotice(inspectionMission.Definition);
    }

    internal bool TryCompleteMainMission()
    {
        if (!CanCompleteMainMission)
            return false;

        return inspectionMission && currentMission == inspectionMission.Definition ? inspectionMission.TryComplete() :
            MissionRepository.TryMarkCompleted(currentMission.id);
    }

    internal void StartDialogueMission(MissionCatalog.Definition mission, Texture2D portrait,
        Texture2D ariPortrait, MissionDialogue dialogue, Action startCombat)
    {
        currentMission = mission;
        if (MissionRepository.IsCompleted(mission.id))
            return;

        missionJournal.Close();
        string savedNode = MissionRepository.ReadDialogueNode(mission.id);
        if (dialogue != null)
            ShowMissionDialogue(mission.id, dialogue, portrait, ariPortrait, savedNode, startCombat);

        if (string.IsNullOrEmpty(savedNode))
            TryShowMissionAcceptanceNotice(mission);
    }

    private void ShowMissionDialogue(string missionId, MissionDialogue dialogue, Texture2D portrait, Texture2D ariPortrait,
        string savedNode, Action startCombat)
    {
        missionDialogue = new DialogueUI("Mission Dialogue", safeArea.parent, font, ariPortrait, portrait);
        missionDialogue.SetSafeArea(safeArea.anchorMin, safeArea.anchorMax);
        missionDialogue.ShowGraph(dialogue, savedNode, node => MissionRepository.SaveDialogueNode(missionId, node), endMode =>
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
        MissionRepository.LightFragmentRewardGranted -= ShowMissionReward;
        progression.Changed -= RefreshGrowth;
        progression.LeveledUp -= ShowLevelUp;
        progression.AttackIncreased -= ShowAttackIncrease;
        statusMenu.Close();
        settingsMenu.Close();
        missionJournal.Close();
        UnityEngine.Object.Destroy(missionAcceptanceNotice);
        UnityEngine.Object.Destroy(lightFragmentNotice);
        UnityEngine.Object.Destroy(missionRewardNotice);
        UnityEngine.Object.Destroy(levelUpNotice);
        UnityEngine.Object.Destroy(attackIncreaseNotice);
    }

    private void TryShowMissionAcceptanceNotice(MissionCatalog.Definition mission)
    {
        if (!MissionRepository.TryMarkIntroSeen(mission.id))
            return;

        string message = SystemText.Format("game.mission.acceptance",
            MissionCatalog.GetCategoryText(mission.MissionCategory), mission.Number, mission.title);
        ShowTimedNotice(ref missionAcceptanceNotice, "Mission Acceptance Notice", message);
    }

    internal void ShowLightFragmentCollected()
    {
        RefreshStatusBadge();
        UnityEngine.Object.Destroy(lightFragmentNotice);
        lightFragmentNotice = CreateSystemNotice("Light Fragment Notice",
            SystemText.Format("game.notice.lightFragmentCollected", 1));
        lightFragmentNotice.AddComponent<MissionIntroFade>();
        PositionSystemNotices();
    }

    private void ShowMissionReward(int amount)
    {
        RefreshStatusBadge();
        string reward = SystemText.Format("game.notice.lightFragmentCollected", amount);
        ShowTimedNotice(ref missionRewardNotice, "Mission Reward Notice", SystemText.Format("game.notice.missionReward", reward));
    }

    private void ShowLevelUp(int level) =>
        ShowTimedNotice(ref levelUpNotice, "Level Up Notice", SystemText.Format("game.notice.levelUp", level));

    private void ShowAttackIncrease(int amount) =>
        ShowTimedNotice(ref attackIncreaseNotice, "Attack Increase Notice", SystemText.Format("game.notice.attackIncrease", amount));

    private void ShowTimedNotice(ref GameObject notice, string name, string message)
    {
        if (notice)
        {
            notice.SetActive(false);
            UnityEngine.Object.Destroy(notice);
        }

        notice = CreateSystemNotice(name, message);
        notice.AddComponent<MissionIntroFade>().ShowThenFade(SystemNoticeHoldSeconds);
        PositionSystemNotices();
    }

    private void PositionSystemNotices()
    {
        float topInset = SystemNoticeTopInset;
        foreach (var notice in new[] { levelUpNotice, attackIncreaseNotice, missionAcceptanceNotice, missionRewardNotice, lightFragmentNotice })
        {
            if (!notice)
                continue;

            ((RectTransform)notice.transform).anchoredPosition = new Vector2(0f, -topInset);
            topInset += SystemNoticeRowHeight;
        }
    }

    private GameObject CreateSystemNotice(string name, string message)
    {
        var label = CreateLabel(font, name, systemNoticeLayer, new Vector2(0f, SystemNoticeRowHeight), 30);
        label.rectTransform.anchorMin = new Vector2(0.05f, 1f);
        label.rectTransform.anchorMax = new Vector2(0.95f, 1f);
        label.fontStyle = FontStyle.Bold;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 16;
        label.resizeTextMaxSize = 30;
        label.text = message;
        label.color = Color.white;
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(1f, -1f);
        return label.gameObject;
    }

    private void OnProgressSaved(string _) => RefreshMissionHud();

    internal void SetInspecting(bool inspecting)
    {
        missionButton.interactable = !inspecting;
        settingsButton.interactable = !inspecting;
        statusButton.interactable = !inspecting;
        if (inspecting)
            missionJournal.Close();
    }

    private void CreateAriStatusPanel()
    {
        var panel = CreateRect("Ari Status", safeArea, Vector2.up, new Vector2(StatusPanelWidth, StatusPanelHeight),
            new Vector2(HudInset, -HudInset));
        panel.pivot = Vector2.up;
        var background = panel.gameObject.AddComponent<Image>();
        background.color = Ink;
        background.raycastTarget = false;

        level = CreateLabel(font, "Level", panel, Vector2.zero, 16);
        level.rectTransform.anchorMin = Vector2.up;
        level.rectTransform.anchorMax = Vector2.one;
        level.rectTransform.offsetMin = new Vector2(10f, -27f);
        level.rectTransform.offsetMax = new Vector2(-10f, -3f);
        level.alignment = TextAnchor.MiddleLeft;
        level.fontStyle = FontStyle.Bold;
        level.color = Gold;


        healthFill = CreateStatBar(panel, "HP", SystemText.Get("game.stat.hp"), -39f, 1f, new Color(.93f, .38f, .38f));
        healthAmount = CreateStatAmount("HP Amount", healthFill.parent);
        manaFill = CreateStatBar(panel, "MP", SystemText.Get("game.stat.mp"), -63f, 1f, new Color(.37f, .69f, .96f));
        manaAmount = CreateStatAmount("MP Amount", manaFill.parent);
        experienceFill = CreateStatBar(panel, "EXP", SystemText.Get("game.stat.exp"), -87f, 0f, Gold);
    }

    private Text CreateStatAmount(string name, Transform parent)
    {
        var amount = CreateLabel(font, name, parent, new Vector2(114f, 22f), 14);
        amount.fontStyle = FontStyle.Bold;
        var shadow = amount.gameObject.AddComponent<Shadow>();
        shadow.effectColor = Color.black;
        shadow.effectDistance = new Vector2(1f, -1f);
        return amount;
    }

    private void RefreshGrowth()
    {
        level.text = SystemText.Format("game.stat.level", progression.Level);
        experienceFill.anchorMax = new Vector2((float)progression.Experience / progression.ExperienceToLevel, 1f);
        if (statusMenu.IsOpen)
            statusMenu.Refresh();
    }

    private void RefreshStatusBadge() => statusBadge.SetActive(progression.HasNewFragments);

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

    private void CreateMenuRow(HudActionIcons icons, Action releaseJoystick)
    {
        float width = MenuButtonCount * MenuButtonSize + (MenuButtonCount - 1) * MenuButtonGap;
        menuRow = CreateRect("HUD Menu", safeArea, Vector2.one, new Vector2(width, MenuButtonSize), Vector2.zero);
        menuRow.pivot = Vector2.one;

        missionButton = CreateMenuButton("Mission", icons.MenuTile, icons.Mission, 0, true);
        statusButton = CreateMenuButton("Status", icons.MenuTile, icons.Status, 1, true);
        statusBadge = CreateDiscImage(disc, "New Light Fragments Badge", statusButton.transform, Vector2.one, 11f,
            new Vector2(-6f, -6f), new Color(1f, .24f, .29f)).gameObject;
        statusBadge.SetActive(false);
        CreateMenuButton("Collection", icons.MenuTile, icons.Collection, 2, false);
        settingsButton = CreateMenuButton("Settings", icons.MenuTile, icons.Settings, 3, true);

        missionButton.onClick.AddListener(() =>
        {
            releaseJoystick();
            missionJournal.Open();
        });
        missionBadge = CreateDiscImage(disc, "Active Mission Badge", missionButton.transform, Vector2.one, 11f,
            new Vector2(-6f, -6f), new Color(1f, .24f, .29f)).gameObject;
        missionBadge.SetActive(false);
    }

    private Button CreateMenuButton(string name, Sprite tile, Sprite icon, int column, bool available)
    {
        float halfSize = MenuButtonSize * 0.5f;
        float x = halfSize + column * (MenuButtonSize + MenuButtonGap);
        var face = CreateDiscImage(tile, name, menuRow, Vector2.up, MenuButtonSize,
            new Vector2(x, -halfSize), Color.white);
        face.raycastTarget = available;
        var glyphColor = available ? Parchment : new Color(0.86f, 0.83f, 0.89f);
        CreateDiscImage(icon, "Icon", face.transform, Vector2.one * 0.5f, 29f, Vector2.zero, glyphColor);

        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = new ColorBlock
        {
            normalColor = MenuButtonColor,
            highlightedColor = Color.Lerp(MenuButtonColor, Color.white, 0.12f),
            pressedColor = Color.Lerp(MenuButtonColor, Color.black, 0.22f),
            selectedColor = MenuButtonColor,
            disabledColor = new Color(0.14f, 0.13f, 0.22f, 0.82f),
            colorMultiplier = 1f,
            fadeDuration = 0.1f
        };
        button.interactable = available;
        return button;
    }

    internal void PositionMissionHud()
    {
        missionDialogue?.SetSafeArea(safeArea.anchorMin, safeArea.anchorMax);

        missionJournal.Resize();
        statusMenu.Resize();

        const float gap = 10f;
        float minimumWidth = HudInset * 2f + StatusPanelWidth + gap + menuRow.rect.width;
        float rowOffset = safeArea.rect.width < minimumWidth ? StatusPanelHeight + gap : 0f;
        float top = HudInset + rowOffset;
        menuRow.anchoredPosition = new Vector2(-HudInset, -top);
    }

    private void RefreshMissionHud()
    {
        missionBadge.SetActive(MissionCatalog.All.Any(mission =>
            MissionRepository.IsAccepted(mission.id) && !MissionRepository.IsCompleted(mission.id)));
        if (missionJournal.IsOpen)
            missionJournal.Refresh();
    }
}
