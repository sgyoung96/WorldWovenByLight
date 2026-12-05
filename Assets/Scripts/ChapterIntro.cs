using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class ChapterIntro : MonoBehaviour
{
    [SerializeField] private Texture2D illustration;
    [SerializeField] private Texture2D character;
    [SerializeField] private Font font;
    [SerializeField] private string chapterTitleKey;
    [SerializeField, HideInInspector] private string chapterTitle;
    [SerializeField] private TextAsset dialogueTexts;
    [SerializeField] private TextAsset dialogueGraph;
    [SerializeField] private string[] fallbackLineIds;
    [SerializeField, HideInInspector] private string[] lines;
    [SerializeField] private string nextScene;

    private GameObject titleScreen;
    private GameObject dialogueScreen;
    private Text dialogue;
    private Button dialogueButton;
    private RectTransform safeContent;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private string[] activeLines;
    private int lineIndex;

    private void Awake()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        gameObject.AddComponent<GraphicRaycaster>();

        var input = new GameObject("UI Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
        input.transform.SetParent(transform, false);

        CreateArtwork("Scene illustration", transform, Vector2.zero, Vector2.one,
            illustration, AspectRatioFitter.AspectMode.EnvelopeParent, new Vector2(0.5f, 0.5f));

        var titleOverlay = CreateRect("Chapter title", transform, Vector2.zero, Vector2.one);
        titleScreen = titleOverlay.gameObject;
        var titleButton = CreateButton(titleOverlay, new Color(0.025f, 0.035f, 0.065f, 0.38f));
        titleButton.onClick.AddListener(ShowDialogue);
        var title = CreateText("Title", titleOverlay, new Vector2(0.06f, 0.35f), new Vector2(0.94f, 0.65f), 48);
        title.text = string.IsNullOrEmpty(chapterTitleKey) ? chapterTitle : SystemText.Get(chapterTitleKey);
        title.fontStyle = FontStyle.Bold;
        var titleShadow = title.gameObject.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0.02f, 0.025f, 0.05f, 0.85f);
        titleShadow.effectDistance = new Vector2(2f, -3f);

        var dialogueRoot = CreateRect("Dialogue", transform, Vector2.zero, Vector2.one);
        dialogueScreen = dialogueRoot.gameObject;
        CreateArtwork("Character illustration", dialogueRoot, new Vector2(0f, 0.19f), new Vector2(0.62f, 0.96f),
            character, AspectRatioFitter.AspectMode.FitInParent, new Vector2(0f, 0.5f));

        safeContent = CreateRect("Safe area", dialogueRoot, Vector2.zero, Vector2.one);
        var panel = CreateRect("Dialogue box", safeContent, new Vector2(0.07f, 0.035f), new Vector2(0.93f, 0.26f));
        dialogueButton = CreateButton(panel, new Color(0.065f, 0.055f, 0.12f, 0.94f));
        dialogueButton.onClick.AddListener(AdvanceDialogue);
        var border = panel.gameObject.AddComponent<Outline>();
        border.effectColor = new Color(0.88f, 0.72f, 0.42f, 0.90f);
        border.effectDistance = new Vector2(2f, 2f);

        dialogue = CreateText("Line", panel, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.88f), 30);
        dialogue.alignment = TextAnchor.MiddleLeft;
        dialogueScreen.SetActive(false);
    }

    private void Update()
    {
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        var safeArea = Screen.safeArea;
        if (screenSize == lastScreenSize && safeArea == lastSafeArea)
            return;

        lastScreenSize = screenSize;
        lastSafeArea = safeArea;
        var screen = new Vector2(screenSize.x, screenSize.y);
        safeContent.anchorMin = safeArea.min / screen;
        safeContent.anchorMax = safeArea.max / screen;
    }

    private void ShowDialogue()
    {
        if (!StoryDialogueGraph.TryReadIntro(dialogueTexts, dialogueGraph, out activeLines))
        {
            if (dialogueTexts != null || dialogueGraph != null)
                Debug.LogWarning(SystemText.Get("game.dialogue.fallbackWarning"), this);
            if (!StoryDialogueGraph.TryReadLines(dialogueTexts, fallbackLineIds, out activeLines))
                activeLines = lines;
        }

        titleScreen.SetActive(false);
        if (activeLines == null || activeLines.Length == 0)
        {
            SceneManager.LoadSceneAsync(nextScene);
            return;
        }

        lineIndex = 0;
        dialogue.text = activeLines[lineIndex];
        dialogueScreen.SetActive(true);
    }

    private void AdvanceDialogue()
    {
        lineIndex++;
        if (lineIndex < activeLines.Length)
        {
            dialogue.text = activeLines[lineIndex];
            return;
        }

        dialogueButton.interactable = false;
        SceneManager.LoadSceneAsync(nextScene);
    }

    private Text CreateText(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, int size)
    {
        var rect = CreateRect(objectName, parent, anchorMin, anchorMax);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 0.96f, 0.85f);
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateButton(RectTransform rect, Color color)
    {
        var surface = rect.gameObject.AddComponent<Image>();
        surface.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    private static void CreateArtwork(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Texture2D texture, AspectRatioFitter.AspectMode aspectMode, Vector2 pivot)
    {
        var frame = CreateRect(objectName, parent, anchorMin, anchorMax);
        var rect = CreateRect("Image", frame, Vector2.zero, Vector2.one);
        rect.pivot = pivot;
        var artwork = rect.gameObject.AddComponent<RawImage>();
        artwork.texture = texture;
        artwork.raycastTarget = false;
        var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = aspectMode;
        fit.aspectRatio = (float)texture.width / texture.height;
    }

    private static RectTransform CreateRect(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
    {
        var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
