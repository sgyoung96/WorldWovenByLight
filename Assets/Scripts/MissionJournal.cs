using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class MissionJournal
{
    private static readonly Color PanelColor = new(Ink.r, Ink.g, Ink.b);
    private static readonly Color ListColor = new(.16f, .12f, .24f);
    private static readonly Color ButtonColor = new(.23f, .18f, .33f);
    private static readonly Color SelectedColor = new(.36f, .27f, .46f);
    private static readonly Color ConditionsColor = new(.16f, .12f, .24f);
    private static readonly Color RewardColor = new(.21f, .15f, .26f);
    private static readonly Color GoldRule = new(Gold.r, Gold.g, Gold.b, .5f);
    private static readonly Color DividerColor = new(.32f, .25f, .41f);
    private static readonly Color MutedText = new(.82f, .77f, .88f);

    private readonly RectTransform safeArea;
    private readonly Font font;
    private readonly RectTransform overlay;
    private readonly RectTransform panel;
    private readonly Button mainTab;
    private readonly Button subTab;
    private readonly ScrollRect list;
    private readonly ScrollRect details;
    private MissionCatalog.Category category;
    private string selectedId;

    internal bool IsOpen => overlay.gameObject.activeSelf;

    internal MissionJournal(RectTransform safeArea, Font font)
    {
        this.safeArea = safeArea;
        this.font = font;
        overlay = CreateAnchoredRect("Mission Journal", safeArea, Vector2.zero, Vector2.one);
        var backdropRect = CreateAnchoredRect("Dismiss Journal", overlay, Vector2.zero, Vector2.one);
        var backdrop = AddButton(backdropRect, new Color(0f, 0f, 0f, .55f), Close);
        backdrop.transition = Selectable.Transition.None;

        panel = CreateRect("Journal Panel", overlay, Vector2.one * .5f, Vector2.zero, Vector2.zero);
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        mainTab = CreateTab("Main", 12f, MissionCatalog.Category.Main);
        subTab = CreateTab("Sub", 102f, MissionCatalog.Category.Sub);

        var close = CreateRect("Close", panel, Vector2.one, new Vector2(64f, 40f), new Vector2(-12f, -12f));
        close.pivot = Vector2.one;
        AddButton(close, ButtonColor, Close);
        AddButtonLabel(close, SystemText.Get("game.action.close"), 17);

        list = CreateScrollArea("Mission List", new Vector2(0f, 0f), new Vector2(.36f, 1f),
            new Vector2(12f, 12f), new Vector2(-4f, -62f), ListColor, 6);
        details = CreateScrollArea("Mission Details", new Vector2(.36f, 0f), Vector2.one,
            new Vector2(4f, 12f), new Vector2(-12f, -62f), PanelColor, 10, 12f);
        Close();
    }

    internal void Resize()
    {
        Vector2 size = safeArea.rect.size;
        panel.sizeDelta = new Vector2(Mathf.Clamp(size.x - 28f, 0f, 660f),
            Mathf.Clamp(size.y - 32f, 0f, 460f));
    }

    internal void Open()
    {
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
        selectedId = null;
        mainTab.targetGraphic.color = category == MissionCatalog.Category.Main ? SelectedColor : ButtonColor;
        subTab.targetGraphic.color = category == MissionCatalog.Category.Sub ? SelectedColor : ButtonColor;
        Refresh();
        ScrollToTop(list);
        ScrollToTop(details);
    }

    private void AddMissionRows(MissionCatalog.Definition[] missions, string headingKey)
    {
        if (missions.Length == 0)
            return;

        AddText(list.content, "Section", SystemText.Get(headingKey), 16, Gold, emphasized: true);
        foreach (var mission in missions)
        {
            string rowText = SystemText.Format("game.mission.number",
                MissionCatalog.GetCategoryText(mission.MissionCategory), mission.Number);
            var row = CreateRect(rowText, list.content, Vector2.up, Vector2.zero, Vector2.zero);
            row.gameObject.AddComponent<LayoutElement>().minHeight = 40f;
            AddButton(row, mission.id == selectedId ? SelectedColor : ButtonColor, () =>
            {
                if (mission.id == selectedId)
                    return;

                selectedId = mission.id;
                Refresh();
                ScrollToTop(details);
            });
            AddButtonLabel(row, rowText, 17);
        }
    }

    private void RenderDetails(MissionCatalog.Definition mission)
    {
        Clear(details.content);
        if (mission == null)
        {
            AddText(details.content, "Empty", SystemText.Get("game.mission.empty"), 19, Parchment);
            return;
        }

        var header = CreateDetailRow(details.content, "Mission Header", 38f);
        var title = AddText(header, "Title", mission.title, 27, Parchment, emphasized: true);
        AllowTextToWrap(title);

        bool complete = MissionRepository.IsCompleted(mission.id);
        var badge = CreateRect("Status Badge", header, Vector2.up, Vector2.zero, Vector2.zero);
        var badgeSize = badge.gameObject.AddComponent<LayoutElement>();
        badgeSize.minWidth = 66f;
        badgeSize.minHeight = 26f;
        badge.gameObject.AddComponent<Image>().color = complete ? RewardColor : ButtonColor;
        AddButtonLabel(badge, SystemText.Get(complete ? "game.mission.complete" : "game.mission.active"), 15)
            .color = complete ? Gold : MutedText;

        var conditions = CreateDetailCard("Conditions Card", "game.mission.conditions", ConditionsColor, GoldRule);
        AddText(conditions, "Conditions", mission.description, 18, Parchment);
        if (mission.inspectionObjectives?.Length > 0)
        {
            var divider = CreateRect("Objective Divider", conditions, Vector2.up, Vector2.zero, Vector2.zero);
            divider.gameObject.AddComponent<Image>().color = DividerColor;
            divider.gameObject.AddComponent<LayoutElement>().minHeight = 1f;

            var objectives = CreateRect("Objectives", conditions, Vector2.up, Vector2.zero, Vector2.zero);
            AddVerticalLayout(objectives, 0, 3f);
            foreach (var objective in mission.inspectionObjectives)
            {
                if (objective?.pageIds == null || objective.pageIds.Length == 0)
                    continue;

                var row = CreateDetailRow(objectives, "Objective Row", 22f);
                AllowTextToWrap(AddText(row, "Objective", SystemText.Get(objective.id), 17, Parchment));

                int opened = objective.pageIds.Count(pageId => MissionRepository.HasOpenedPage(mission.id, pageId));
                string progress = SystemText.Format("game.mission.progress", opened, objective.pageIds.Length);
                var count = AddText(row, "Progress", progress, 16,
                    opened == objective.pageIds.Length ? Gold : MutedText, emphasized: true);
                count.alignment = TextAnchor.MiddleRight;
            }
        }

        var rewardCard = CreateDetailCard("Reward Card", "game.mission.reward", RewardColor, Gold);
        string reward = mission.lightFragmentReward > 0
            ? SystemText.Format("game.notice.lightFragmentCollected", mission.lightFragmentReward)
            : SystemText.Get("game.mission.noReward");
        AddText(rewardCard, "Reward", reward, 19, Parchment, emphasized: true);
    }

    private RectTransform CreateDetailCard(string name, string headingKey, Color fill, Color accent)
    {
        var card = CreateRect(name, details.content, Vector2.up, Vector2.zero, Vector2.zero);
        card.gameObject.AddComponent<Image>().color = fill;
        AddVerticalLayout(card, 13, 7f);

        var rule = CreateAnchoredRect("Gold Rule", card, Vector2.up, Vector2.one);
        rule.offsetMin = new Vector2(0f, -1.5f);
        rule.offsetMax = Vector2.zero;
        rule.gameObject.AddComponent<Image>().color = accent;
        rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        AddText(card, "Section Heading", SystemText.Get(headingKey), 17, Gold, emphasized: true);
        return card;
    }

    private static RectTransform CreateDetailRow(RectTransform parent, string name, float height)
    {
        var row = CreateRect(name, parent, Vector2.up, Vector2.zero, Vector2.zero);
        row.gameObject.AddComponent<LayoutElement>().minHeight = height;
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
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

    private Button CreateTab(string caption, float x, MissionCatalog.Category tabCategory)
    {
        var tab = CreateRect(caption, panel, Vector2.up, new Vector2(82f, 40f), new Vector2(x, -12f));
        tab.pivot = Vector2.up;
        var button = AddButton(tab, category == tabCategory ? SelectedColor : ButtonColor, () => SelectCategory(tabCategory));
        AddButtonLabel(tab, caption, 18);
        return button;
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

    private Text AddButtonLabel(RectTransform parent, string text, int size)
    {
        var label = CreateLabel(font, "Label", parent, Vector2.zero, size);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(4f, 2f);
        label.rectTransform.offsetMax = new Vector2(-4f, -2f);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 10;
        label.resizeTextMaxSize = size;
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

    private ScrollRect CreateScrollArea(string name, Vector2 minAnchor, Vector2 maxAnchor,
        Vector2 minOffset, Vector2 maxOffset, Color color, int padding, float spacing = 7f)
    {
        var viewport = CreateAnchoredRect(name, panel, minAnchor, maxAnchor);
        viewport.offsetMin = minOffset;
        viewport.offsetMax = maxOffset;
        viewport.gameObject.AddComponent<Image>().color = color;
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
