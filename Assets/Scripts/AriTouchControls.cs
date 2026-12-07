using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class AriTouchControls : MonoBehaviour
{
    [SerializeField] private PrismProximityDisplay proximityDisplay;
    [SerializeField] private Font font;
    [SerializeField] private InspectionMission inspectionMission;

    private static readonly Color Ink = new(0.11f, 0.08f, 0.19f, 0.86f);
    private static readonly Color Gold = new(0.96f, 0.81f, 0.52f, 0.92f);
    private static readonly Color Parchment = new(1f, 0.95f, 0.82f);

    private GameObject uiRoot;
    private RectTransform safeArea;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private Sprite disc;
    private AriJoystick joystick;
    private Button actionButton;
    private Image actionRing;
    private Text actionLabel;
    private GameObject inspectionTapArea;
    private GameObject inspectionPanel;
    private Text inspectionText;
    private int inspectionPage;
    private PrismProximity inspectedPrism;
    private Button missionButton;
    private RectTransform missionChecklist;
    private Text missionStatus;
    private Text[] missionObjectiveProgress;

    public Vector2 Direction => joystick ? joystick.Direction : Vector2.zero;

    private void Awake()
    {
        if (!FindAnyObjectByType<EventSystem>())
        {
            var input = new GameObject("UI Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(transform, false);
        }

        disc = CreateDisc();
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

        var stick = CreateDiscImage("Joystick", safeArea, Vector2.zero, 112f,
            new Vector2(86f, 86f), Gold);
        stick.raycastTarget = true;
        CreateDiscImage("Joystick Surface", stick.transform, Vector2.one * 0.5f, 108f, Vector2.zero, Ink);
        var thumb = CreateDiscImage("Thumb", stick.transform, Vector2.one * 0.5f, 40f, Vector2.zero, Parchment);
        joystick = stick.gameObject.AddComponent<AriJoystick>();
        joystick.Initialize(thumb.rectTransform, 34f);

        // The tap area sits above the joystick and beneath the action button.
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

        actionRing = CreateDiscImage("Action Outline", safeArea, Vector2.right, 104f,
            new Vector2(-82f, 82f), Gold);
        var actionFace = CreateDiscImage("Inspect", actionRing.transform, Vector2.one * 0.5f,
            100f, Vector2.zero, Color.white);
        actionFace.raycastTarget = true;
        actionButton = actionFace.gameObject.AddComponent<Button>();
        actionButton.targetGraphic = actionFace;
        actionButton.navigation = new Navigation { mode = Navigation.Mode.None };
        actionButton.colors = new ColorBlock
        {
            normalColor = Ink,
            highlightedColor = new Color(0.27f, 0.17f, 0.34f, 0.96f),
            pressedColor = new Color(0.42f, 0.27f, 0.42f, 1f),
            selectedColor = Ink,
            disabledColor = new Color(0.10f, 0.08f, 0.15f, 0.86f),
            colorMultiplier = 1f,
            fadeDuration = 0.10f
        };
        actionButton.onClick.AddListener(PerformInspectionAction);
        actionLabel = CreateLabel("Action Label", actionFace.transform, new Vector2(96f, 96f), 18);

        var panelRect = CreateRect("Inspection", safeArea, Vector2.one * 0.5f,
            new Vector2(0f, 136f), new Vector2(0f, 64f));
        panelRect.anchorMin = new Vector2(0.10f, 0.5f);
        panelRect.anchorMax = new Vector2(0.90f, 0.5f);
        inspectionPanel = panelRect.gameObject;
        var backing = inspectionPanel.AddComponent<Image>();
        backing.color = Ink;
        backing.raycastTarget = false;
        inspectionText = CreateLabel("Body", panelRect, Vector2.zero, 30);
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

        if (inspectionMission && inspectionMission.TryInitialize())
            CreateMissionHud();
    }

    private void OnEnable()
    {
        uiRoot.SetActive(true);
    }

    private void LateUpdate()
    {
        Rect area = Screen.safeArea;
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        if (area != lastSafeArea || screenSize != lastScreenSize)
        {
            safeArea.anchorMin = new Vector2(area.xMin / screenSize.x, area.yMin / screenSize.y);
            safeArea.anchorMax = new Vector2(area.xMax / screenSize.x, area.yMax / screenSize.y);
            lastSafeArea = area;
            lastScreenSize = screenSize;
        }

        if (inspectionPanel.activeSelf && !proximityDisplay.CanInspect(inspectedPrism))
            ShowInspection(null);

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
        if (missionButton)
        {
            missionButton.interactable = !prism;
            if (prism)
                missionChecklist.gameObject.SetActive(false);
        }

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

        if (inspectedPrism && inspectionMission && inspectionMission.RecordPageOpened(inspectedPrism, inspectionPage))
            RefreshMissionHud();
    }

    private void CreateMissionHud()
    {
        var header = CreateRect("Mission", safeArea, Vector2.one, new Vector2(242f, 62f), Vector2.zero);
        header.pivot = Vector2.one;
        header.anchoredPosition = new Vector2(-18f, -18f);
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

        string categoryKey = inspectionMission.Category == MissionCatalog.Category.Main ? "game.mission.main" : "game.mission.sub";
        var category = CreateMissionLabel(header, "Category", SystemText.Get(categoryKey),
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
        missionChecklist.anchoredPosition = new Vector2(-18f, -87f);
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
        RefreshMissionHud();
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
        Text label = CreateLabel(name, parent, size, fontSize);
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

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && joystick)
            joystick.Release();
    }

    private void OnDisable()
    {
        ShowInspection(null);
        uiRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (disc)
        {
            Destroy(disc.texture);
            Destroy(disc);
        }
    }

    private Image CreateDiscImage(string objectName, Transform parent, Vector2 anchor,
        float diameter, Vector2 position, Color color)
    {
        RectTransform rect = CreateRect(objectName, parent, anchor, Vector2.one * diameter, position);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = disc;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text CreateLabel(string objectName, Transform parent, Vector2 size, int fontSize)
    {
        RectTransform rect = CreateRect(objectName, parent, Vector2.one * 0.5f, size, Vector2.zero);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Parchment;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform CreateRect(string objectName, Transform parent, Vector2 anchor,
        Vector2 size, Vector2 position)
    {
        var rect = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        return rect;
    }

    private static Sprite CreateDisc()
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
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(radius + 0.5f - distance) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect);
    }
}
