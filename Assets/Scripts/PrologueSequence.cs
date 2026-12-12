using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class PrologueSequence : MonoBehaviour
{
    [SerializeField] private Texture2D illustration;
    [SerializeField] private Font font;
    [SerializeField] private TextAsset prophecy;
    [SerializeField, Min(1f)] private float scrollSpeed = 34f;
    [SerializeField, Min(1f)] private float fastScrollMultiplier = 2.5f;
    [SerializeField, Min(0f)] private float endingPause = 3f;

    private const float MaxScrollFrameTime = 0.05f;
    private const int SkipTapCount = 3;
    private const double MaxSkipTapInterval = 0.5;

    private RectTransform safeContent;
    private RectTransform viewport;
    private Text passage;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private float scrollPosition;
    private float startPosition;
    private float endPosition;
    private float endingTime;
    private double lastTapTime;
    private int consecutiveTaps;
    private bool fastScroll;
    private bool loading;

    private void Awake()
    {
        var canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var background = CreateRect("Ernaviel", transform, Vector2.zero, Vector2.one);
        var artwork = background.gameObject.AddComponent<RawImage>();
        artwork.texture = illustration;
        artwork.raycastTarget = false;
        var fit = background.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        fit.aspectRatio = (float)illustration.width / illustration.height;

        var panel = CreateRect("Reading panel", transform, Vector2.zero, new Vector2(1f, 0.48f));
        var shade = panel.gameObject.AddComponent<Image>();
        shade.color = new Color(0.025f, 0.035f, 0.065f, 0.93f);
        shade.raycastTarget = false;

        safeContent = CreateRect("Safe area", transform, Vector2.zero, Vector2.one);
        var title = CreateText("Title", safeContent, new Vector2(0.08f, 0.38f), new Vector2(0.92f, 0.46f), 30);
        title.text = SystemText.Get("game.prologue.title");
        title.color = new Color(1f, 0.86f, 0.59f);

        viewport = CreateRect("Scroll viewport", safeContent, new Vector2(0.10f, 0.08f), new Vector2(0.90f, 0.37f));
        viewport.gameObject.AddComponent<RectMask2D>();

        passage = CreateText("Prophecy", viewport, Vector2.up, Vector2.one, 27);
        passage.rectTransform.pivot = new Vector2(0.5f, 1f);
        passage.alignment = TextAnchor.UpperCenter;
        passage.lineSpacing = 1.2f;
        passage.verticalOverflow = VerticalWrapMode.Overflow;
        passage.text = prophecy.text.TrimEnd();
    }

    private void Update()
    {
        if (loading)
            return;

        var touchPress = Touchscreen.current?.primaryTouch.press;
        var mousePress = Mouse.current?.leftButton;
        if (consecutiveTaps == SkipTapCount)
        {
            // Finish the skip gesture before the chapter title can receive pointer input.
            if (touchPress?.isPressed != true && mousePress?.isPressed != true)
                LoadChapterIntro();
            return;
        }

        bool layoutChanged = UpdateLayout();
        if (touchPress?.wasPressedThisFrame == true || mousePress?.wasPressedThisFrame == true)
        {
            double tapTime = Time.unscaledTimeAsDouble;
            if (tapTime - lastTapTime > MaxSkipTapInterval)
                consecutiveTaps = 0;

            lastTapTime = tapTime;
            if (++consecutiveTaps == SkipTapCount)
                return;

            fastScroll = !fastScroll;
        }

        if (layoutChanged)
            return;

        float deltaTime = Time.unscaledDeltaTime;
        if (scrollPosition < endPosition)
        {
            float speed = scrollSpeed * (fastScroll ? fastScrollMultiplier : 1f);
            float scrollFrameTime = Mathf.Min(deltaTime, MaxScrollFrameTime);
            scrollPosition = Mathf.MoveTowards(scrollPosition, endPosition, speed * scrollFrameTime);
            passage.rectTransform.anchoredPosition = new Vector2(0f, scrollPosition);
            return;
        }

        endingTime += deltaTime;
        if (endingTime >= endingPause)
            LoadChapterIntro();
    }

    private void LoadChapterIntro()
    {
        loading = true;
        SceneManager.LoadSceneAsync("Chapter1Intro");
    }

    private bool UpdateLayout()
    {
        var screenSize = new Vector2Int(Screen.width, Screen.height);
        var safeArea = Screen.safeArea;
        if (screenSize == lastScreenSize && safeArea == lastSafeArea)
            return false;

        float progress = Mathf.InverseLerp(startPosition, endPosition, scrollPosition);
        lastScreenSize = screenSize;
        lastSafeArea = safeArea;
        var screen = new Vector2(screenSize.x, screenSize.y);
        safeContent.anchorMin = safeArea.min / screen;
        safeContent.anchorMax = safeArea.max / screen;
        Canvas.ForceUpdateCanvases();

        float textHeight = passage.preferredHeight;
        passage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textHeight);
        float viewportHeight = viewport.rect.height;
        startPosition = -viewportHeight;
        endPosition = textHeight - viewportHeight * 0.55f;
        scrollPosition = Mathf.Lerp(startPosition, endPosition, progress);
        passage.rectTransform.anchoredPosition = new Vector2(0f, scrollPosition);
        return true;
    }

    private Text CreateText(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, int size)
    {
        var rect = CreateRect(objectName, parent, anchorMin, anchorMax);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 0.97f, 0.88f);
        label.raycastTarget = false;
        return label;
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
