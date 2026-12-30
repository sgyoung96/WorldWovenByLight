using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static HudWidgets;

public sealed class AriTouchControls : MonoBehaviour
{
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
    private RectTransform safeArea;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private Sprite disc;
    private Sprite joystickRim;
    private AriJoystick joystick;
    private Image attackRing;
    private Button actionButton;
    private Image actionRing;
    private Text actionLabel;
    private GameObject inspectionTapArea;
    private GameObject inspectionPanel;
    private Text inspectionText;
    private int inspectionPage;
    private PrismProximity inspectedPrism;
    private GameplayHud hud;
    private AriMissionTapTarget missionTapTarget;

    public Vector2 Direction => joystick ? joystick.Direction : Vector2.zero;
    internal void SetHealth(int current, int maximum) => hud.SetHealth(current, maximum);
    internal bool IsModalOpen => hud != null && hud.IsModalOpen;
    internal bool BlocksAttack => IsModalOpen || inspectedPrism;
    internal event Action AttackPressed;

    private bool CanUseMissionEasterEgg => !BlocksAttack && hud.CanCompleteMainMission &&
        (!combatEnemies || combatEnemies.activeInHierarchy);

    private void Start()
    {
        if (string.IsNullOrEmpty(sceneMissionId) ||
            (!MissionRepository.HasDialogueMission(sceneMissionId) && !MissionRepository.IsCompleted(sceneMissionId)) ||
            !MissionCatalog.TryGet(sceneMissionId, out var mission))
            return;

        var dialogue = MissionDialogue.Load(missionDialogueGraph, dialogueTexts, dialogueCharacters);
        hud.ShowMissionIntro(mission, missionPortrait, ariDialoguePortrait, dialogue, StartCombat);
    }

    private void StartCombat()
    {
        if (combatEnemies)
            combatEnemies.SetActive(true);
    }

    private void CompleteMainMission()
    {
        if (CanUseMissionEasterEgg && hud.TryCompleteMainMission() && combatEnemies)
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

        attackRing = CreateDiscImage(disc, "Attack Outline", safeArea, Vector2.right,
            88f, new Vector2(-82f, 188f), Gold);
        var attackButton = CreateCircleButton("Attack", attackRing.transform, 84f, () => AttackPressed?.Invoke());
        var attackLabel = CreateLabel(font, "Attack Label", attackButton.transform, new Vector2(80f, 80f), 20);
        attackLabel.text = SystemText.Get("game.action.attack");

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

        actionRing = CreateDiscImage(disc, "Action Outline", safeArea, Vector2.right, 104f,
            new Vector2(-82f, 82f), Gold);
        actionButton = CreateCircleButton("Inspect", actionRing.transform, 100f, PerformInspectionAction);
        actionLabel = CreateLabel(font, "Action Label", actionButton.transform, new Vector2(96f, 96f), 18);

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
        actionLabel.text = SystemText.Get("game.action.inspect");
        SetActionAvailable(false);

        hud = new GameplayHud(safeArea, font, disc, inspectionMission, joystick.Release);

        var tapTarget = CreateRect("Ari Mission Tap Target", safeArea, Vector2.zero, Vector2.zero, Vector2.zero);
        tapTarget.anchorMax = Vector2.one;
        tapTarget.SetAsFirstSibling();
        missionTapTarget = tapTarget.gameObject.AddComponent<AriMissionTapTarget>();
        missionTapTarget.Initialize(ariSprite, Camera.main, CompleteMainMission);
        missionTapTarget.enabled = false;
    }

    private Button CreateCircleButton(string name, Transform parent, float diameter, UnityAction onClick)
    {
        var face = CreateDiscImage(disc, name, parent, Vector2.one * 0.5f, diameter, Vector2.zero, Color.white);
        face.raycastTarget = true;
        var button = face.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = new ColorBlock
        {
            normalColor = Ink,
            highlightedColor = new Color(0.27f, 0.17f, 0.34f, 0.96f),
            pressedColor = new Color(0.42f, 0.27f, 0.42f, 1f),
            selectedColor = Ink,
            disabledColor = new Color(0.10f, 0.08f, 0.15f, 0.86f),
            colorMultiplier = 1f,
            fadeDuration = 0.10f
        };
        button.onClick.AddListener(onClick);
        return button;
    }

    private void OnEnable()
    {
        uiRoot.SetActive(true);
        hud.Enable();
    }

    private void LateUpdate()
    {
        Rect area = Screen.safeArea;
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        if (area != lastSafeArea || screenSize != lastScreenSize)
        {
            safeArea.anchorMin = new Vector2(area.xMin / screenSize.x, area.yMin / screenSize.y);
            safeArea.anchorMax = new Vector2(area.xMax / screenSize.x, area.yMax / screenSize.y);
            hud.PositionMissionHud();
            lastSafeArea = area;
            lastScreenSize = screenSize;
        }

        if (inspectionPanel.activeSelf && !proximityDisplay.CanInspect(inspectedPrism))
            ShowInspection(null);

        bool showAttackButton = !BlocksAttack;
        if (attackRing.gameObject.activeSelf != showAttackButton)
            attackRing.gameObject.SetActive(showAttackButton);

        missionTapTarget.enabled = CanUseMissionEasterEgg;

        bool available = inspectedPrism || proximityDisplay.FindClosest();
        if (actionButton.interactable != available)
            SetActionAvailable(available);
    }

    private void SetActionAvailable(bool available)
    {
        actionButton.interactable = available;
        actionLabel.color = available ? Parchment : new Color(0.78f, 0.73f, 0.71f);
        actionRing.color = available ? Gold : new Color(0.73f, 0.66f, 0.56f, 0.64f);
    }

    private void PerformInspectionAction()
    {
        if (inspectedPrism)
            AdvanceInspection();
        else
            ShowInspection(proximityDisplay.FindClosest());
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
        string actionKey = !inspectedPrism ? "game.action.inspect" : hasNextPage ? "game.action.next" : "game.action.close";
        actionLabel.text = SystemText.Get(actionKey);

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
