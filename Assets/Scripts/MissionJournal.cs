using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class MissionJournal
{
    private static readonly Color SelectedColor = new(.34f, .236f, .363f);
    private static readonly Color DividerColor = new(.32f, .25f, .41f);
    private static readonly Color FragmentColor = new(.82f, .72f, 1f);
    private const float SidebarWidth = 272f;
    private const float PanelInset = 24f;

    private readonly RectTransform safeArea;
    private readonly Font font;
    private readonly HudActionIcons icons;
    private readonly RectTransform overlay;
    private readonly RectTransform journalArea;
    private readonly RectTransform panel;
    private readonly (Button Button, Image Trim, Text Label) mainTab;
    private readonly (Button Button, Image Trim, Text Label) subTab;
    private readonly ScrollRect list;
    private readonly ScrollRect details;
    private MissionCatalog.Category category;
    private string selectedId;

    internal bool IsOpen => overlay.gameObject.activeSelf;

    internal MissionJournal(RectTransform safeArea, Font font, HudActionIcons icons)
    {
        this.safeArea = safeArea;
        this.font = font;
        this.icons = icons;
        overlay = CreateAnchoredRect("Mission Journal", safeArea.parent, Vector2.zero, Vector2.one);
        var backdrop = AddButton(CreateAnchoredRect("Dismiss Journal", overlay, Vector2.zero, Vector2.one),
            MenuBackdrop, Close);
        backdrop.transition = Selectable.Transition.None;

        journalArea = CreateAnchoredRect("Journal Safe Area", overlay, safeArea.anchorMin, safeArea.anchorMax);
        panel = CreateRect("Journal Panel", journalArea, Vector2.one * .5f, Vector2.zero, Vector2.zero);
        AddSurface(panel, MenuSurface);
        panel.GetComponent<Image>().raycastTarget = true;

        var back = CreateRect("Close", panel, Vector2.up, new Vector2(110f, 43f), new Vector2(79f, -42f));
        AddButton(back, MenuTile, Close);
        CreateMenuFrame(back, icons.Frame, MenuTrim);
        AddButtonLabel(back, "←  뒤로", 17, Parchment);
        CreateDiscImage(icons.Mission, "Mission Icon", panel, Vector2.up, 32f, new Vector2(170f, -42f), Gold);
        var heading = CreateLabel(font, "Journal Title", panel, new Vector2(138f, 43f), 28);
        heading.rectTransform.anchorMin = heading.rectTransform.anchorMax = Vector2.up;
        heading.rectTransform.anchoredPosition = new Vector2(264f, -42f);
        heading.alignment = TextAnchor.MiddleLeft;
        heading.fontStyle = FontStyle.Bold;
        heading.text = SystemText.Get("game.mission.title");
        heading.color = Gold;

        var sidebar = CreateAnchoredRect("Mission Sidebar", panel, Vector2.zero, Vector2.up);
        sidebar.offsetMin = new Vector2(PanelInset, PanelInset);
        sidebar.offsetMax = new Vector2(PanelInset + SidebarWidth, -83f);
        AddSurface(sidebar, MenuCard);

        mainTab = CreateTab(sidebar, "Main", 12f, MissionCatalog.Category.Main);
        subTab = CreateTab(sidebar, "Sub", 139f, MissionCatalog.Category.Sub);
        list = CreateScrollArea("Mission List", sidebar, new Vector2(12f, 12f), new Vector2(-12f, -65f), 2, 8f);

        var detailPanel = CreateAnchoredRect("Mission Detail Panel", panel, Vector2.zero, Vector2.one);
        detailPanel.offsetMin = new Vector2(PanelInset + SidebarWidth + 16f, PanelInset);
        detailPanel.offsetMax = new Vector2(-PanelInset, -83f);
        AddSurface(detailPanel, MenuCard);
        details = CreateScrollArea("Mission Details", detailPanel, new Vector2(12f, 12f),
            new Vector2(-12f, -12f), 8, 12f);
        Close();
    }

    internal void Resize()
    {
        journalArea.anchorMin = safeArea.anchorMin;
        journalArea.anchorMax = safeArea.anchorMax;
        Vector2 size = safeArea.rect.size - Vector2.one * PanelInset;
        panel.sizeDelta = new Vector2(Mathf.Clamp(size.x, 620f, 1120f), Mathf.Clamp(size.y, 370f, 618f));
        float scale = Mathf.Clamp(Mathf.Min(size.x / panel.sizeDelta.x, size.y / panel.sizeDelta.y), .01f, 1f);
        panel.localScale = new Vector3(scale, scale, 1f);
    }

    internal void Open()
    {
        overlay.SetAsLastSibling();
        Resize();
        overlay.gameObject.SetActive(true);
        Refresh();
        ScrollToTop(details);
    }

    internal void Close() => overlay.gameObject.SetActive(false);

    internal void Refresh()
    {
        var accepted = MissionCatalog.All
            .Where(mission => mission.MissionCategory == category && MissionRepository.IsAccepted(mission.id))
            .OrderBy(mission => mission.Number).ToArray();
        var active = accepted.Where(mission => !MissionRepository.IsCompleted(mission.id)).ToArray();
        var completed = accepted.Where(mission => MissionRepository.IsCompleted(mission.id)).ToArray();
        var selected = Array.Find(accepted, mission => mission.id == selectedId) ??
            active.FirstOrDefault() ?? completed.FirstOrDefault();
        bool selectionChanged = selectedId != selected?.id;
        selectedId = selected?.id;

        Clear(list.content);
        AddMissionRows(active, "game.mission.active");
        AddMissionRows(completed, "game.mission.complete");
        RenderDetails(selected);
        if (selectionChanged)
            ScrollToTop(details);
    }

    private void SelectCategory(MissionCatalog.Category nextCategory)
    {
        if (category == nextCategory)
            return;

        category = nextCategory;
        SetTabSelected(mainTab, category == MissionCatalog.Category.Main);
        SetTabSelected(subTab, category == MissionCatalog.Category.Sub);
        selectedId = null;
        Refresh();
        ScrollToTop(list);
        ScrollToTop(details);
    }

    private void AddMissionRows(MissionCatalog.Definition[] missions, string headingKey)
    {
        if (missions.Length == 0)
            return;

        var heading = AddText(list.content, "Section", SystemText.Get(headingKey), 17, Gold, emphasized: true);
        heading.alignment = TextAnchor.MiddleLeft;
        heading.gameObject.AddComponent<LayoutElement>().minHeight = 31f;
        foreach (var mission in missions)
        {
            string rowText = MissionNumber(mission);
            bool selected = mission.id == selectedId;
            var row = CreateRect(rowText, list.content, Vector2.up, Vector2.zero, Vector2.zero);
            row.gameObject.AddComponent<LayoutElement>().minHeight = 49f;
            AddButton(row, selected ? SelectedColor : MenuTile, () =>
            {
                if (mission.id == selectedId)
                    return;

                selectedId = mission.id;
                Refresh();
                ScrollToTop(details);
            });
            CreateMenuFrame(row, icons.Frame, selected ? Gold : MenuTrim);
            Color textColor = selected ? Gold : Parchment;
            CreateDiscImage(icons.Mission, "Mission Icon", row, new Vector2(0f, .5f), 22f, new Vector2(24f, 0f), textColor);
            var label = AddButtonLabel(row, rowText, 17, textColor);
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(45f, 2f);
        }
    }

    private void RenderDetails(MissionCatalog.Definition mission)
    {
        Clear(details.content);
        if (mission == null)
        {
            var empty = CreateRect("Empty State", details.content, Vector2.up, Vector2.zero, Vector2.zero);
            empty.gameObject.AddComponent<LayoutElement>().minHeight = 181f;
            CreateDiscImage(icons.Mission, "Empty Icon", empty, new Vector2(.5f, 1f), 45f,
                new Vector2(0f, -73f), MenuTrim);
            var message = AddButtonLabel(empty, SystemText.Get("game.mission.empty"), 19, MenuMuted);
            message.rectTransform.offsetMax = new Vector2(-4f, -86f);
            return;
        }

        var header = CreateDetailCard("Mission Header", MenuSurface);
        var meta = CreateDetailRow(header, "Mission Metadata", 28f);
        var number = AddText(meta, "Mission Number", MissionNumber(mission), 17, Gold, emphasized: true);
        AllowTextToWrap(number);
        number.alignment = TextAnchor.MiddleLeft;

        bool complete = MissionRepository.IsCompleted(mission.id);
        var badge = CreateRect("Status Badge", meta, Vector2.up, Vector2.zero, Vector2.zero);
        var badgeSize = badge.gameObject.AddComponent<LayoutElement>();
        badgeSize.minWidth = 78f;
        badgeSize.minHeight = 28f;
        AddSurface(badge, complete ? SelectedColor : MenuTile);
        AddButtonLabel(badge, SystemText.Get(complete ? "game.mission.complete" : "game.mission.active"),
            15, complete ? Gold : Parchment);
        AddText(header, "Title", mission.title, 29, Parchment, emphasized: true);

        var conditions = CreateDetailCard("Conditions Card", MenuTile);
        AddText(conditions, "Section Heading", SystemText.Get("game.mission.conditions"), 19, Gold, emphasized: true);
        AddText(conditions, "Conditions", mission.description, 19, Parchment);
        if (mission.inspectionObjectives?.Length > 0)
        {
            var divider = CreateRect("Objective Divider", conditions, Vector2.up, Vector2.zero, Vector2.zero);
            var rule = divider.gameObject.AddComponent<Image>();
            rule.color = DividerColor;
            rule.raycastTarget = false;
            divider.gameObject.AddComponent<LayoutElement>().minHeight = 1f;

            foreach (var objective in mission.inspectionObjectives)
            {
                if (objective?.pageIds == null || objective.pageIds.Length == 0)
                    continue;

                int opened = objective.pageIds.Count(pageId => MissionRepository.HasOpenedPage(mission.id, pageId));
                bool objectiveComplete = opened == objective.pageIds.Length;
                var row = CreateDetailRow(conditions, "Objective Row", 27f);
                var marker = CreateRect("Objective Gem", row, Vector2.up, Vector2.zero, Vector2.zero);
                var markerSize = marker.gameObject.AddComponent<LayoutElement>();
                markerSize.minWidth = markerSize.minHeight = 17f;
                CreateDiscImage(icons.Fragment, "Gem", marker, Vector2.one * .5f, 16f, Vector2.zero,
                    objectiveComplete ? Gold : MenuMuted);
                AllowTextToWrap(AddText(row, "Objective", SystemText.Get(objective.id), 17, Parchment));

                string progress = SystemText.Format("game.mission.progress", opened, objective.pageIds.Length);
                var count = AddText(row, "Progress", progress, 17, objectiveComplete ? Gold : MenuMuted, emphasized: true);
                count.alignment = TextAnchor.MiddleRight;
            }
        }

        var rewardCard = CreateDetailCard("Reward Card", MenuTile);
        AddText(rewardCard, "Section Heading", SystemText.Get("game.mission.reward"), 19, Gold, emphasized: true);
        if (mission.lightFragmentReward > 0)
        {
            var rewardRow = CreateDetailRow(rewardCard, "Fragment Reward", 37f);
            var icon = CreateRect("Reward Icon", rewardRow, Vector2.up, Vector2.zero, Vector2.zero);
            var iconSize = icon.gameObject.AddComponent<LayoutElement>();
            iconSize.minWidth = iconSize.minHeight = 36f;
            CreateDiscImage(icons.Fragment, "Light Fragment", icon, Vector2.one * .5f, 35f, Vector2.zero, FragmentColor);
            string reward = SystemText.Format("game.mission.fragmentReward", mission.lightFragmentReward);
            AllowTextToWrap(AddText(rewardRow, "Reward", reward, 21, Parchment, emphasized: true));
        }
        else
        {
            AddText(rewardCard, "Reward", SystemText.Get("game.mission.noReward"), 19, MenuMuted);
        }
    }

    private static string MissionNumber(MissionCatalog.Definition mission) => SystemText.Format("game.mission.number",
        MissionCatalog.GetCategoryText(mission.MissionCategory), mission.Number);

    private RectTransform CreateDetailCard(string name, Color fill)
    {
        var card = CreateRect(name, details.content, Vector2.up, Vector2.zero, Vector2.zero);
        AddSurface(card, fill);
        AddVerticalLayout(card, 16, 7f);
        return card;
    }

    private void AddSurface(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        CreateMenuFrame(rect, icons.Frame, MenuTrim);
    }

    private static RectTransform CreateDetailRow(RectTransform parent, string name, float height)
    {
        var row = CreateRect(name, parent, Vector2.up, Vector2.zero, Vector2.zero);
        row.gameObject.AddComponent<LayoutElement>().minHeight = height;
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 9f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return row;
    }

    private static void AllowTextToWrap(Text label)
    {
        var width = label.gameObject.AddComponent<LayoutElement>();
        width.preferredWidth = 0f;
        width.flexibleWidth = 1f;
    }

    private (Button Button, Image Trim, Text Label) CreateTab(RectTransform parent, string caption, float x,
        MissionCatalog.Category tabCategory)
    {
        var rect = CreateRect(caption, parent, Vector2.up, new Vector2(121f, 42f), new Vector2(x + 60.5f, -34f));
        var tab = (AddButton(rect, MenuTile, () => SelectCategory(tabCategory)),
            CreateMenuFrame(rect, icons.Frame, MenuTrim), AddButtonLabel(rect, caption, 18, Parchment));
        SetTabSelected(tab, category == tabCategory);
        return tab;
    }

    private static void SetTabSelected((Button Button, Image Trim, Text Label) tab, bool selected)
    {
        tab.Button.targetGraphic.color = selected ? SelectedColor : MenuTile;
        tab.Trim.color = selected ? Gold : MenuTrim;
        tab.Label.color = selected ? Gold : Parchment;
    }

    private static Button AddButton(RectTransform rect, Color color, UnityAction action)
    {
        var background = rect.gameObject.AddComponent<Image>();
        background.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(action);
        return button;
    }

    private Text AddButtonLabel(RectTransform parent, string text, int size, Color color)
    {
        var label = CreateLabel(font, "Label", parent, Vector2.zero, size);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(4f, 2f);
        label.rectTransform.offsetMax = new Vector2(-4f, -2f);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 11;
        label.resizeTextMaxSize = size;
        label.fontStyle = FontStyle.Bold;
        label.color = color;
        label.text = text;
        return label;
    }

    private Text AddText(RectTransform parent, string name, string text, int size, Color color, bool emphasized = false)
    {
        var label = CreateLabel(font, name, parent, Vector2.zero, size);
        label.alignment = TextAnchor.UpperLeft;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.fontStyle = emphasized ? FontStyle.Bold : FontStyle.Normal;
        label.color = color;
        label.text = text;
        return label;
    }

    private static ScrollRect CreateScrollArea(string name, RectTransform parent,
        Vector2 minOffset, Vector2 maxOffset, int padding, float spacing)
    {
        var viewport = CreateAnchoredRect(name, parent, Vector2.zero, Vector2.one);
        viewport.offsetMin = minOffset;
        viewport.offsetMax = maxOffset;
        var scrollTarget = viewport.gameObject.AddComponent<Image>();
        scrollTarget.color = Color.clear;
        scrollTarget.canvasRenderer.cullTransparentMesh = false;
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = CreateAnchoredRect("Content", viewport, Vector2.up, Vector2.one);
        content.pivot = Vector2.up;
        AddVerticalLayout(content, padding, spacing);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 24f;
        return scroll;
    }

    private static void AddVerticalLayout(RectTransform parent, int padding, float spacing)
    {
        var layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
    }

    private static void ScrollToTop(ScrollRect scroll)
    {
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;
    }

    private static void Clear(RectTransform content)
    {
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }
}
