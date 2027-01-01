using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class AriStatusMenu
{
    private static readonly Vector2 DesignSize = new(1120f, 618f);
    private static readonly Color Surface = new(.12f, .082f, .17f, .99f);
    private static readonly Color Card = new(.179f, .122f, .233f);
    private static readonly Color Tile = new(.233f, .158f, .298f);
    private static readonly Color Trim = new(.64f, .47f, .30f);
    private static readonly Color Muted = new(.76f, .68f, .80f);
    private static readonly Color HealthColor = new(.83f, .32f, .40f);
    private static readonly Color ManaColor = new(.35f, .64f, .90f);

    private readonly AriProgression progression;
    private readonly Font font;
    private readonly HudActionIcons icons;
    private readonly RectTransform overlay;
    private readonly RectTransform safeArea;
    private readonly RectTransform layout;
    private readonly Text balance;
    private readonly Text level;
    private readonly Text attack;
    private readonly Text skillCount;
    private readonly Text slotCount;
    private readonly Text skillName;
    private readonly Text skillDescription;
    private readonly (Text Label, RectTransform Fill) hp, mp, xp;
    private readonly (Button Button, Text Label) experienceExchange, attackExchange, improve;
    private readonly (Button Button, Text Label)[] equip = new (Button, Text)[AriProgression.SlotCount];
    private readonly (Button Button, Image Icon, Text Empty, Text Label)[] slots =
        new (Button, Image, Text, Text)[AriProgression.SlotCount];
    private readonly (Image Frame, Image Icon, Text Rank)[] tiles = new (Image, Image, Text)[AriSkills.All.Length];
    private float previousTimeScale;
    private int selectedSkill;

    internal bool IsOpen => overlay.gameObject.activeSelf;

    internal AriStatusMenu(RectTransform safeArea, Font font, HudActionIcons icons, Texture2D portrait,
        AriProgression progression)
    {
        this.safeArea = safeArea;
        this.font = font;
        this.icons = icons;
        this.progression = progression;
        overlay = CreateAnchoredRect("Ari Status Overlay", safeArea.parent, Vector2.zero, Vector2.one);
        overlay.gameObject.AddComponent<Image>().color = new Color(.055f, .034f, .086f, .80f);
        var contentArea = CreateAnchoredRect("Status Safe Area", overlay, Vector2.zero, Vector2.one);
        layout = CreateRect("Status Layout", contentArea, Vector2.one * .5f, DesignSize, Vector2.zero);

        Panel(layout, "Status Backing", 0f, 0f, 1120f, 618f, Surface, Trim);
        Control(layout, "Back", "←  뒤로", 24f, 20f, 110f, 43f, Close);
        Label(layout, "Title", "상태", 153f, 20f, 180f, 43f, 28, Gold, TextAnchor.MiddleLeft);
        var purse = Panel(layout, "Fragment Purse", 808f, 18f, 288f, 49f, Card, Trim);
        Glyph(purse, "Light Fragment", icons.Fragment, 12f, 6f, 36f, new Color(.82f, .72f, 1f));
        balance = Label(purse, "Fragment Balance", "", 58f, 0f, 216f, 49f, 23, Gold, TextAnchor.MiddleLeft);
        CreateProfile(portrait, out level, out hp, out mp, out xp, out attack);

        var growth = Panel(layout, "Growth", 338f, 83f, 758f, 163f, Card, Trim);
        SectionTitle(growth, "성장 강화", 758f);
        experienceExchange = ExchangeRow(growth, "EXP로 교환", "빛의 조각 1개   ›   EXP +100",
            icons.Skills[0], 43f, () => progression.ExchangeExperience());
        attackExchange = ExchangeRow(growth, "공격력으로 교환", "빛의 조각 1개   ›   공격력 +10",
            icons.Attack, 99f, () => progression.ExchangeAttack());

        var equipped = Panel(layout, "Equipped Skills", 338f, 261f, 166f, 333f, Card, Trim);
        slotCount = SectionTitle(equipped, "", 166f);
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            var plate = Control(equipped, $"Slot {i + 1}", "", 38f, 53f + i * 132f, 90f, 84f, () =>
            {
                int skill = progression.Equipped(slot);
                if (skill >= 0)
                    SelectSkill(skill);
                else
                    progression.ToggleEquipment(slot, selectedSkill);
            }, iconOnly: true);
            slots[i].Button = plate.Button;
            Frame(plate.Button.transform, 90f, 84f, Trim);
            slots[i].Empty = Label(plate.Button.transform, "Empty Slot", "+", 0f, 0f, 90f, 84f, 31, Muted);
            slots[i].Icon = Glyph(plate.Button.transform, "Equipped Icon", null, 19f, 16f, 52f, Gold);
            slots[i].Label = Label(equipped, "Equipped Skill Name", "", 8f, 138f + i * 132f, 150f, 31f, 14, Muted);
        }

        var list = Panel(layout, "Skill List", 519f, 261f, 577f, 333f, Card, Trim);
        skillCount = SectionTitle(list, "", 577f);
        for (int i = 0; i < tiles.Length; i++)
        {
            int skill = i;
            float x = 14f + (i % 5) * 111f;
            float y = 44f + (i / 5) * 78f;
            var control = Control(list, AriSkills.All[i].Name, "", x, y, 105f, 72f, () => SelectSkill(skill), iconOnly: true);
            var frame = Frame(control.Button.transform, 105f, 72f, Trim);
            var icon = Glyph(control.Button.transform, "Skill Icon", icons.Skills[i], 34f, 3f, 37f, AriSkills.All[i].Color);
            var glow = icon.gameObject.AddComponent<Shadow>();
            glow.effectColor = new Color(AriSkills.All[i].Color.r, AriSkills.All[i].Color.g, AriSkills.All[i].Color.b, .48f);
            glow.effectDistance = new Vector2(1.7f, -1.7f);
            var rank = Label(control.Button.transform, "Skill Rank", "", 2f, 41f, 101f, 23f, 15, Parchment);
            tiles[i] = (frame, icon, rank);
        }

        var detail = Panel(list, "Skill Details", 14f, 205f, 549f, 112f, Surface, Trim);
        skillName = Label(detail, "Selected Skill", "", 12f, 5f, 525f, 26f, 20, Gold, TextAnchor.MiddleLeft);
        skillDescription = Label(detail, "Skill Information", "", 12f, 30f, 525f, 23f, 15, Muted, TextAnchor.MiddleLeft);
        improve = Control(detail, "Improve Skill", "", 12f, 61f, 229f, 37f, () => progression.ImproveSkill(selectedSkill));
        for (int i = 0; i < equip.Length; i++)
        {
            int slot = i;
            equip[i] = Control(detail, $"Equip Slot {i + 1}", "", 253f + i * 143f, 61f, 136f, 37f,
                () => progression.ToggleEquipment(slot, selectedSkill));
        }

        overlay.gameObject.SetActive(false);
    }

    internal void Open()
    {
        if (IsOpen)
            return;

        progression.MarkFragmentsSeen();
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        Resize();
        Refresh();
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
    }

    internal void Close()
    {
        if (!IsOpen)
            return;

        overlay.gameObject.SetActive(false);
        Time.timeScale = previousTimeScale;
    }

    internal void Resize()
    {
        var contentArea = (RectTransform)layout.parent;
        contentArea.anchorMin = safeArea.anchorMin;
        contentArea.anchorMax = safeArea.anchorMax;
        var area = safeArea.rect.size - Vector2.one * 24f;
        float scale = Mathf.Max(.01f, Mathf.Min(area.x / DesignSize.x, area.y / DesignSize.y));
        layout.localScale = new Vector3(scale, scale, 1f);
    }

    internal void SetVitals(int health, int maxHealth, int mana, int maxMana)
    {
        SetMeter(hp, health, maxHealth);
        SetMeter(mp, mana, maxMana);
    }

    internal void Refresh()
    {
        long fragments = progression.Fragments;
        balance.text = $"빛의 조각  {fragments:N0}";
        level.text = $"Lv. {progression.Level:N0}";
        attack.text = progression.Attack.ToString("N0");
        SetMeter(xp, progression.Experience, progression.ExperienceToLevel);
        experienceExchange.Button.interactable = fragments >= 1;
        attackExchange.Button.interactable = fragments >= 1 && progression.Attack <= int.MaxValue - AriProgression.AttackIncrease;
        experienceExchange.Label.color = experienceExchange.Button.interactable ? Surface : Muted;
        attackExchange.Label.color = attackExchange.Button.interactable ? Surface : Muted;

        int unlocked = 0;
        for (int i = 0; i < tiles.Length; i++)
        {
            int rank = progression.Rank(i);
            if (rank > 0)
                unlocked++;
            tiles[i].Frame.color = i == selectedSkill ? Gold : Trim;
            tiles[i].Icon.color = rank > 0 || i == selectedSkill ? AriSkills.All[i].Color :
                Color.Lerp(AriSkills.All[i].Color, Card, .45f);
            tiles[i].Rank.text = rank == 0 ? "잠김" : $"Lv. {rank}/{AriProgression.MaxRank}";
            tiles[i].Rank.color = rank == 0 ? Muted : Parchment;
        }
        skillCount.text = $"스킬 목록  ({unlocked}/{tiles.Length})";

        int selectedRank = progression.Rank(selectedSkill);
        int equippedCount = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            int skill = progression.Equipped(i);
            bool occupied = skill >= 0;
            if (occupied)
                equippedCount++;
            slots[i].Button.interactable = occupied || selectedRank > 0;
            slots[i].Empty.enabled = !occupied;
            slots[i].Icon.enabled = occupied;
            slots[i].Icon.sprite = occupied ? icons.Skills[skill] : null;
            slots[i].Icon.color = occupied ? AriSkills.All[skill].Color : Gold;
            slots[i].Label.text = occupied ? AriSkills.All[skill].Name : $"슬롯 {i + 1} · 비어 있음";
            equip[i].Button.interactable = selectedRank > 0;
            equip[i].Label.text = skill == selectedSkill ? $"슬롯 {i + 1} 해제" : $"슬롯 {i + 1} 장착";
        }
        slotCount.text = $"스킬 장착  ({equippedCount}/{slots.Length})";

        skillName.text = AriSkills.All[selectedSkill].Name;
        skillName.color = AriSkills.All[selectedSkill].Color;
        skillDescription.text = selectedRank == 0
            ? $"해금 시 Lv. 1  ·  MP {AriProgression.SkillManaCost}"
            : $"Lv. {selectedRank}/{AriProgression.MaxRank}   ·   피해 {progression.SkillDamage(selectedSkill):N0}   ·   MP {AriProgression.SkillManaCost}";
        improve.Button.interactable = selectedRank < AriProgression.MaxRank && fragments >= AriProgression.SkillCost;
        improve.Label.text = selectedRank switch
        {
            0 => $"해금  ·  빛의 조각 {AriProgression.SkillCost}",
            AriProgression.MaxRank => "최대 등급",
            _ => $"강화  ·  빛의 조각 {AriProgression.SkillCost}"
        };
    }

    private void SelectSkill(int skill)
    {
        selectedSkill = skill;
        Refresh();
    }

    private void CreateProfile(Texture2D portrait, out Text level, out (Text, RectTransform) hp,
        out (Text, RectTransform) mp, out (Text, RectTransform) xp, out Text attack)
    {
        var profile = Panel(layout, "Ari Profile", 24f, 83f, 296f, 511f, Card, Trim);
        var portraitPlate = Panel(profile, "Portrait Frame", 18f, 17f, 260f, 252f, Surface, Trim);
        if (portrait)
        {
            var portraitImage = Place(portraitPlate, "Ari Portrait", 8f, 4f, 244f, 244f).gameObject.AddComponent<RawImage>();
            portraitImage.texture = portrait;
            portraitImage.raycastTarget = false;
        }
        else
        {
            Glyph(portraitPlate, "Ari Silhouette", icons.Status, 69f, 58f, 122f, Muted);
        }
        var nameplate = Panel(profile, "Nameplate", 30f, 253f, 236f, 36f, Tile, Trim);
        Label(nameplate, "Character Name", "아리", 0f, 0f, 236f, 36f, 22, Gold);
        level = Label(profile, "Level", "", 15f, 293f, 266f, 32f, 25, Parchment);
        hp = Meter(profile, "HP", 335f, HealthColor);
        mp = Meter(profile, "MP", 375f, ManaColor);
        xp = Meter(profile, "EXP", 415f, Gold);
        Glyph(profile, "Attack Symbol", icons.Attack, 21f, 463f, 28f, Gold);
        Label(profile, "Attack Label", "공격력", 57f, 461f, 94f, 31f, 20, Gold, TextAnchor.MiddleLeft);
        attack = Label(profile, "Attack Value", "", 145f, 461f, 127f, 31f, 21, Parchment, TextAnchor.MiddleRight);
    }

    private (Text, RectTransform) Meter(RectTransform parent, string name, float y, Color color)
    {
        Label(parent, name, name, 22f, y, 48f, 26f, 17, Parchment, TextAnchor.MiddleLeft);
        var track = Place(parent, name + " Track", 73f, y + 3f, 199f, 20f);
        track.gameObject.AddComponent<Image>().color = Surface;
        var fill = CreateAnchoredRect(name + " Fill", track, Vector2.zero, Vector2.one);
        fill.gameObject.AddComponent<Image>().color = color;
        var label = Label(parent, name + " Value", "", 73f, y, 193f, 26f, 15, Color.white, TextAnchor.MiddleRight);
        var shadow = label.gameObject.AddComponent<Shadow>();
        shadow.effectColor = Color.black;
        return (label, fill);
    }

    private static void SetMeter((Text Label, RectTransform Fill) meter, long amount, long max)
    {
        meter.Label.text = $"{amount:N0} / {max:N0}";
        meter.Fill.anchorMax = new Vector2(Mathf.Clamp01((float)amount / max), 1f);
    }

    private (Button Button, Text Label) ExchangeRow(RectTransform parent, string title, string rate,
        Sprite icon, float y, UnityAction exchange)
    {
        var row = Panel(parent, title, 14f, y, 730f, 49f, Tile, Trim);
        Glyph(row, "Exchange Icon", icon, 12f, 5f, 38f, Gold);
        Label(row, "Exchange Title", title, 62f, 0f, 206f, 49f, 20, Parchment, TextAnchor.MiddleLeft);
        Label(row, "Exchange Rate", rate, 276f, 0f, 304f, 49f, 18, Parchment, TextAnchor.MiddleLeft);
        return Control(row, "Exchange", "교환", 591f, 6f, 123f, 37f, exchange, true);
    }

    private Text SectionTitle(RectTransform parent, string title, float width) =>
        Label(parent, "Section Title", title, 15f, 3f, width - 30f, 37f, 20, Gold, TextAnchor.MiddleLeft);

    private RectTransform Panel(Transform parent, string name, float x, float y, float w, float h, Color fill, Color edge)
    {
        var rect = Place(parent, name, x, y, w, h);
        var image = Place(rect, "Surface", 2f, 2f, w - 4f, h - 4f).gameObject.AddComponent<Image>();
        image.color = fill;
        image.raycastTarget = false;
        Frame(rect, w, h, edge);
        return rect;
    }

    private Image Frame(Transform parent, float w, float h, Color color)
    {
        var edge = Place(parent, "Gold Trim", 0f, 0f, w, h).gameObject.AddComponent<Image>();
        edge.sprite = icons.Frame;
        edge.type = Image.Type.Sliced;
        edge.color = color;
        edge.raycastTarget = false;
        return edge;
    }

    private (Button Button, Text Label) Control(Transform parent, string name, string caption, float x, float y,
        float w, float h, UnityAction click, bool gold = false, bool iconOnly = false)
    {
        var rect = Place(parent, name, x, y, w, h);
        var face = rect.gameObject.AddComponent<Image>();
        face.sprite = icons.MenuTile;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Color normal = gold ? new Color(.85f, .65f, .38f) : Tile;
        button.colors = new ColorBlock
        {
            normalColor = normal,
            highlightedColor = Color.Lerp(normal, Color.white, .2f),
            pressedColor = Color.Lerp(normal, Color.black, .25f),
            selectedColor = normal,
            disabledColor = new Color(.26f, .21f, .29f),
            colorMultiplier = 1f,
            fadeDuration = .10f
        };
        button.onClick.AddListener(click);
        if (iconOnly)
            return (button, null);

        Frame(rect, w, h, gold ? Gold : Trim);
        var label = Label(rect, "Button Label", caption, 0f, 0f, w, h, 16, Parchment);
        return (button, label);
    }

    private Text Label(Transform parent, string name, string value, float x, float y, float w, float h,
        int size, Color color, TextAnchor alignment = TextAnchor.MiddleCenter)
    {
        var label = Place(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontStyle = FontStyle.Bold;
        label.fontSize = size;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 11;
        label.resizeTextMaxSize = size;
        label.alignment = alignment;
        label.color = color;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }

    private static Image Glyph(Transform parent, string name, Sprite sprite, float x, float y, float size, Color color)
    {
        var image = Place(parent, name, x, y, size, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Place(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = CreateRect(name, parent, Vector2.up, new Vector2(w, h), Vector2.zero);
        rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }
}
