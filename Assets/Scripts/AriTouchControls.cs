using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static HudWidgets;

public sealed class AriTouchControls : MonoBehaviour
{
    private static readonly Color UtilityButtonColor = new Color(0.30f, 0.25f, 0.45f, 0.94f);
    private static readonly Color AttackButtonColor = new Color(0.65f, 0.46f, 0.24f, 0.98f);
    private static readonly Color ActionIconColor = new Color(1f, 0.97f, 0.92f);
    private static readonly Color DisabledIconColor = new Color(0.83f, 0.79f, 0.89f, 0.82f);
    private const float DamageNumberDuration = 1f;

    [SerializeField] private PrismProximityDisplay proximityDisplay;
    [SerializeField] private SpriteRenderer ariSprite;
    [SerializeField] private Font font;
    [SerializeField] private InspectionMission inspectionMission;
    [SerializeField] private string sceneMissionId;
    [SerializeField] private Texture2D ariDialoguePortrait;
    [SerializeField] private GameObject combatEnemies;
    [SerializeField] private Texture2D missionPortrait;
    [SerializeField] private TextAsset missionDialogueGraph;
    [SerializeField] private TextAsset dialogueTexts;
    [SerializeField] private TextAsset dialogueCharacters;

    private GameObject uiRoot;
    private RectTransform damageNumbers;
    private RectTransform safeArea;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private Sprite disc;
    private Sprite joystickRim;
    private AriJoystick joystick;
    private HudActionIcons actionIcons;
    private GameObject combatActions;
    private readonly (Button Button, Image Icon)[] skillButtons = new (Button, Image)[AriProgression.SlotCount];
    private Button inspectionButton;
    private Image inspectionIcon;
    private Text inspectionButtonLabel;
    private GameObject inspectionTapArea;
    private GameObject inspectionPanel;
    private Text inspectionText;
    private int inspectionPage;
    private PrismProximity inspectedPrism;
    private GameplayHud hud;
    private AriMissionTapTarget missionTapTarget;

    public Vector2 Direction => joystick ? joystick.Direction : Vector2.zero;
    private AriProgression progression;
    internal AriProgression Progression => progression ??= new AriProgression();
    internal bool IsStatusOpen => hud != null && hud.IsStatusOpen;
    internal void SetVitals(int health, int maxHealth, int mana, int maxMana)
    {
        hud.SetVitals(health, maxHealth, mana, maxMana);
        RefreshSkillButtons(mana);
    }
    internal void ShowLightFragmentCollected() => hud.ShowLightFragmentCollected();
    internal bool IsModalOpen => hud != null && hud.IsModalOpen;
    internal bool BlocksAttack => IsModalOpen || inspectedPrism;
    internal event Action AttackPressed;
    internal event Action<int> SkillPressed;

    internal void ShowDamageNumber(int damage, Vector3 hitPosition)
    {
        if (!isActiveAndEnabled)
            return;

        if (!damageNumbers)
        {
            var layer = new GameObject("Damage Numbers", typeof(RectTransform), typeof(Canvas));
            damageNumbers = (RectTransform)layer.transform;
            damageNumbers.SetParent(transform, false);
            damageNumbers.localScale = Vector3.one * .01f;
            var canvas = layer.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
        }

        var label = CreateLabel(font, "Damage", damageNumbers, new Vector2(100f, 40f), 28);
        label.text = damage.ToString();
        label.fontStyle = FontStyle.Bold;
        label.color = Gold;
        var outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        Vector3 start = hitPosition + Vector3.up * 1.65f;
        label.rectTransform.position = start;
        Destroy(label.gameObject, DamageNumberDuration);
        StartCoroutine(RiseDamageNumber(label.rectTransform, start));
    }

    private static IEnumerator RiseDamageNumber(RectTransform label, Vector3 start)
    {
        const float riseHeight = .65f;
        float startedAt = Time.time;
        while (label)
        {
            float progress = Mathf.Clamp01((Time.time - startedAt) / DamageNumberDuration);
            label.position = start + Vector3.up * (riseHeight * progress);
            yield return null;
        }
    }

    private bool CanCompleteMainMission => !BlocksAttack && hud.CanCompleteMainMission &&
        (!combatEnemies || combatEnemies.activeInHierarchy);

    private void Start()
    {
        if (string.IsNullOrEmpty(sceneMissionId) || !MissionCatalog.TryGet(sceneMissionId, out var mission))
            return;

        if (MissionRepository.IsCompleted(sceneMissionId))
        {
            if (mission.repeatCombatOnReentry)
                StartCombat();
            return;
        }

        if (!MissionRepository.HasDialogueMission(sceneMissionId))
            return;

        var dialogue = MissionDialogue.Load(missionDialogueGraph, dialogueTexts, dialogueCharacters);
        hud.StartDialogueMission(mission, missionPortrait, ariDialoguePortrait, dialogue, StartCombat);
    }

    private void StartCombat()
    {
        if (combatEnemies)
            combatEnemies.SetActive(true);
    }

    internal void OnEnemyDefeated(SatanAttack enemy)
    {
        if (combatEnemies && enemy.transform.IsChildOf(combatEnemies.transform) &&
            !combatEnemies.GetComponentInChildren<SatanAttack>())
            CompleteMainMission();
    }

    private void CompleteMainMission()
    {
        if (CanCompleteMainMission && hud.TryCompleteMainMission() && combatEnemies)
            combatEnemies.SetActive(false);
    }

    private void Awake()
    {
        if (!FindAnyObjectByType<EventSystem>())
        {
            var input = new GameObject("UI Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);
        }

        disc = CreateDisc();
        joystickRim = CreateDisc(rimWidth: 2f);
        uiRoot = new GameObject("Touch HUD", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        uiRoot.transform.SetParent(transform, false);
        var canvas = uiRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = uiRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 1f;

        safeArea = CreateRect("Safe Area", uiRoot.transform, Vector2.zero, Vector2.zero, Vector2.zero);
        SetSafeAreaAnchors(Screen.safeArea, new Vector2Int(Screen.width, Screen.height));

        const float stickDiameter = 112f;
        var stick = CreateDiscImage(disc, "Joystick", safeArea, Vector2.zero, stickDiameter,
            new Vector2(86f, 86f), new Color(0.12f, 0.11f, 0.17f, 0.48f));
        stick.raycastTarget = true;
        CreateDiscImage(joystickRim, "Joystick Rim", stick.transform, Vector2.one * 0.5f,
            stickDiameter, Vector2.zero, new Color(0.84f, 0.82f, 0.90f, 0.42f));
        var thumb = CreateDiscImage(disc, "Thumb", stick.transform, Vector2.one * 0.5f,
            44f, Vector2.zero, new Color(0.94f, 0.92f, 0.97f, 0.72f));
        joystick = stick.gameObject.AddComponent<AriJoystick>();
        joystick.Initialize(thumb.rectTransform, 34f);

        actionIcons = new HudActionIcons();
        var combatArea = CreateAnchoredRect("Combat Actions", safeArea, Vector2.zero, Vector2.one);
        combatActions = combatArea.gameObject;
        CreateActionButton("Spirit Shift", combatArea, new Vector2(-108f, 138f), 58f,
            actionIcons.Shift, UtilityButtonColor);
        for (int i = 0; i < skillButtons.Length; i++)
        {
            int slot = i;
            skillButtons[i] = CreateActionButton($"Skill {i + 1}", combatArea, new Vector2(-214f + i * 70f, 45f), 64f,
                actionIcons.Skills[i], UtilityButtonColor, () => SkillPressed?.Invoke(slot));
        }
        CreateActionButton("Attack", combatArea, new Vector2(-58f, 58f), 90f,
            actionIcons.Attack, AttackButtonColor, () => AttackPressed?.Invoke());

        // The inspection tap area covers the movement and attack controls.
        var tapRect = CreateRect("Inspection Tap Area", safeArea, Vector2.zero, Vector2.zero, Vector2.zero);
        tapRect.anchorMax = Vector2.one;
        inspectionTapArea = tapRect.gameObject;
        var tapImage = inspectionTapArea.AddComponent<Image>();
        tapImage.color = new Color(0f, 0f, 0f, 0.18f);
        var tapButton = inspectionTapArea.AddComponent<Button>();
        tapButton.transition = Selectable.Transition.None;
        tapButton.navigation = new Navigation { mode = Navigation.Mode.None };
        tapButton.onClick.AddListener(AdvanceInspection);
        inspectionTapArea.SetActive(false);

        (inspectionButton, inspectionIcon) = CreateActionButton("Inspect", safeArea, new Vector2(-44f, 138f), 58f,
            actionIcons.Inspect, UtilityButtonColor, PerformInspectionAction);
        inspectionButtonLabel = CreateLabel(font, "Inspection Button Label", inspectionButton.transform,
            new Vector2(54f, 54f), 17);
        inspectionButtonLabel.enabled = false;
        SetInspectionAvailable(false);

        var panelRect = CreateRect("Inspection", safeArea, Vector2.one * 0.5f,
            new Vector2(0f, 136f), new Vector2(0f, 64f));
        panelRect.anchorMin = new Vector2(0.10f, 0.5f);
        panelRect.anchorMax = new Vector2(0.90f, 0.5f);
        inspectionPanel = panelRect.gameObject;
        var backing = inspectionPanel.AddComponent<Image>();
        backing.color = Ink;
        backing.raycastTarget = false;
        inspectionText = CreateLabel(font, "Body", panelRect, Vector2.zero, 30);
        inspectionText.rectTransform.anchorMin = Vector2.zero;
        inspectionText.rectTransform.anchorMax = Vector2.one;
        inspectionText.rectTransform.offsetMin = new Vector2(18f, 12f);
        inspectionText.rectTransform.offsetMax = new Vector2(-18f, -12f);
        inspectionText.resizeTextForBestFit = true;
        inspectionText.resizeTextMinSize = 16;
        inspectionText.resizeTextMaxSize = 30;
        inspectionPanel.SetActive(false);
        hud = new GameplayHud(safeArea, font, disc, actionIcons, inspectionMission, joystick.Release, ariDialoguePortrait, Progression);

        var tapTarget = CreateRect("Ari Mission Tap Target", safeArea, Vector2.zero, Vector2.zero, Vector2.zero);
        tapTarget.anchorMax = Vector2.one;
        tapTarget.SetAsFirstSibling();
        missionTapTarget = tapTarget.gameObject.AddComponent<AriMissionTapTarget>();
        missionTapTarget.Initialize(ariSprite, Camera.main, CompleteMainMission);
        missionTapTarget.enabled = false;
    }

    private (Button button, Image icon) CreateActionButton(string name, Transform parent, Vector2 position, float diameter,
        Sprite icon, Color color, UnityAction onClick = null)
    {
        bool hasAction = onClick != null;
        var face = CreateDiscImage(disc, name, parent, Vector2.right, diameter, position, Color.white);
        face.raycastTarget = hasAction;
        var glyph = CreateDiscImage(icon, "Icon", face.transform, Vector2.one * 0.5f, diameter * 0.52f, Vector2.zero,
            hasAction ? ActionIconColor : DisabledIconColor);
        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = new ColorBlock
        {
            normalColor = color,
            highlightedColor = Color.Lerp(color, Color.white, 0.12f),
            pressedColor = Color.Lerp(color, Color.black, 0.22f),
            selectedColor = color,
            disabledColor = new Color(0.26f, 0.22f, 0.37f, 0.83f),
            colorMultiplier = 1f,
            fadeDuration = 0.10f
        };
        button.interactable = hasAction;
        if (hasAction)
            button.onClick.AddListener(onClick);
        return (button, glyph);
    }

    private void RefreshSkillButtons(int mana)
    {
        for (int i = 0; i < skillButtons.Length; i++)
        {
            int skill = Progression.Equipped(i);
            bool equipped = skill >= 0;
            var (button, icon) = skillButtons[i];
            button.interactable = equipped && mana >= AriProgression.SkillManaCost;
            button.targetGraphic.raycastTarget = equipped;
            icon.sprite = actionIcons.Skills[equipped ? skill : i];
            icon.color = button.interactable ? AriSkills.All[skill].Color : DisabledIconColor;
        }
    }

    internal void ShowSkillEffect(int skill, Vector2 position)
    {
        var effect = new GameObject(AriSkills.All[skill].Name, typeof(SpriteRenderer));
        effect.transform.SetParent(transform.parent, false);
        effect.transform.position = position;
        var renderer = effect.GetComponent<SpriteRenderer>();
        renderer.sprite = actionIcons.Skills[skill];
        renderer.sortingLayerID = ariSprite.sortingLayerID;
        renderer.sortingOrder = ariSprite.sortingOrder + 1;
        Destroy(effect, .34f);
        StartCoroutine(FadeSkillEffect(renderer, AriSkills.All[skill].Color));
    }

    private static IEnumerator FadeSkillEffect(SpriteRenderer effect, Color color)
    {
        float start = Time.time;
        while (effect)
        {
            float elapsed = Mathf.Clamp01((Time.time - start) / .34f);
            color.a = 1f - elapsed;
            effect.color = color;
            effect.transform.localScale = Vector3.one * Mathf.Lerp(1.1f, 3.8f, elapsed);
            yield return null;
        }
    }

    private void OnEnable()
    {
        uiRoot.SetActive(true);
        hud.Enable();
        RefreshSkillButtons(Progression.MaxMana);
    }

    private void SetSafeAreaAnchors(Rect area, Vector2Int screenSize)
    {
        if (screenSize.x <= 0 || screenSize.y <= 0)
            return;

        safeArea.anchorMin = new Vector2(area.xMin / screenSize.x, area.yMin / screenSize.y);
        safeArea.anchorMax = new Vector2(area.xMax / screenSize.x, area.yMax / screenSize.y);
    }

    private void LateUpdate()
    {
        Rect area = Screen.safeArea;
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        if (area != lastSafeArea || screenSize != lastScreenSize)
        {
            SetSafeAreaAnchors(area, screenSize);
            hud.PositionMissionHud();
            lastSafeArea = area;
            lastScreenSize = screenSize;
        }

        if (inspectionPanel.activeSelf && !proximityDisplay.CanInspect(inspectedPrism))
            ShowInspection(null);

        bool showCombatActions = !BlocksAttack;
        if (combatActions.activeSelf != showCombatActions)
            combatActions.SetActive(showCombatActions);

        missionTapTarget.enabled = CanCompleteMainMission;

        bool available = inspectedPrism || proximityDisplay.FindClosest();
        if (inspectionButton.interactable != available)
            SetInspectionAvailable(available);
    }

    private void SetInspectionAvailable(bool available)
    {
        inspectionButton.interactable = available;
        inspectionIcon.color = available ? ActionIconColor : DisabledIconColor;
    }

    private void PerformInspectionAction()
    {
        if (inspectedPrism)
        {
            AdvanceInspection();
            return;
        }

        var prism = proximityDisplay.FindClosest();
        ShowInspection(prism);
        if (prism && inspectionMission && inspectionMission.TryCollectLightFragment(prism))
            ShowLightFragmentCollected();
    }

    private void AdvanceInspection()
    {
        if (!proximityDisplay.CanInspect(inspectedPrism) || inspectionPage + 1 >= inspectedPrism.InspectionPageCount)
        {
            ShowInspection(null);
            return;
        }

        inspectionPage++;
        RefreshInspectionPage();
    }

    private void ShowInspection(PrismProximity prism)
    {
        inspectedPrism = prism;
        inspectionPage = 0;
        proximityDisplay.SuppressHint = prism;
        inspectionTapArea.SetActive(prism);
        inspectionPanel.SetActive(prism);
        hud.SetInspecting(prism);

        if (prism)
            joystick.Release();

        RefreshInspectionPage();
    }

    private void RefreshInspectionPage()
    {
        inspectionText.text = inspectedPrism ? inspectedPrism.GetInspectionText(inspectionPage) : string.Empty;
        bool hasNextPage = inspectedPrism && inspectionPage + 1 < inspectedPrism.InspectionPageCount;
        inspectionIcon.enabled = !inspectedPrism;
        inspectionButtonLabel.enabled = inspectedPrism;
        inspectionButtonLabel.text = SystemText.Get(hasNextPage ? "game.action.next" : "game.action.close");

        if (inspectedPrism && inspectionMission)
            inspectionMission.RecordPageOpened(inspectedPrism, inspectionPage);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && joystick)
            joystick.Release();
    }

    private void OnDisable()
    {
        hud.Disable();
        ShowInspection(null);
        uiRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        actionIcons?.Destroy();
        DestroyDisc(joystickRim);
        DestroyDisc(disc);
    }

    private static void DestroyDisc(Sprite sprite)
    {
        if (!sprite)
            return;

        Destroy(sprite.texture);
        Destroy(sprite);
    }

    private static Sprite CreateDisc(float rimWidth = 0f)
    {
        const int size = 128;
        const float radius = (size - 2) * 0.5f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        Vector2 center = Vector2.one * ((size - 1) * 0.5f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                float coverage = Mathf.Clamp01(radius + 0.5f - distance);
                if (rimWidth > 0f)
                    coverage = Mathf.Min(coverage, Mathf.Clamp01(distance - (radius - rimWidth) + 0.5f));

                byte alpha = (byte)Mathf.RoundToInt(coverage * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
    }
}
