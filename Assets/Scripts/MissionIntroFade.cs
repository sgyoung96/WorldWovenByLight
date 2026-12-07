using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
internal sealed class MissionIntroFade : MonoBehaviour
{
    private const float Duration = 2f;
    private const float FadeDuration = 0.4f;
    private CanvasGroup canvasGroup;
    private float startedAt = -1f;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
    }

    private void Update()
    {
        if (startedAt < 0f)
            startedAt = Time.unscaledTime;

        float elapsed = Time.unscaledTime - startedAt;
        float fadeTime = Mathf.Min(elapsed, Duration - elapsed);
        canvasGroup.alpha = Mathf.Clamp01(fadeTime / FadeDuration);
        if (elapsed >= Duration)
            Destroy(gameObject);
    }
}
