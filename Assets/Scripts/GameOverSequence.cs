using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class GameOverSequence : MonoBehaviour
{
    private const float FadeDuration = 1f;
    private const float TitleDuration = 3f;

    internal static GameObject Show(Transform parent, Font font)
    {
        var overlay = CreateAnchoredRect("Game Over", parent, Vector2.zero, Vector2.one);
        var backdrop = overlay.gameObject.AddComponent<Image>();
        backdrop.color = DialogueUI.Backdrop;

        var title = CreateLabel(font, "Title", overlay, new Vector2(0f, 104f), 56);
        title.rectTransform.anchorMin = new Vector2(.05f, .5f);
        title.rectTransform.anchorMax = new Vector2(.95f, .5f);
        title.color = Color.white;
        title.fontStyle = FontStyle.Bold;
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 16;
        title.resizeTextMaxSize = 56;
        title.text = SystemText.Get("game.gameOver.title");
        title.gameObject.SetActive(false);

        var sequence = overlay.gameObject.AddComponent<GameOverSequence>();
        sequence.StartCoroutine(sequence.Play(backdrop, title.gameObject));
        return overlay.gameObject;
    }

    private IEnumerator Play(Image backdrop, GameObject title)
    {
        double start = Time.realtimeSinceStartupAsDouble;
        float progress = 0f;
        while (progress < 1f)
        {
            yield return null;
            progress = (float)((Time.realtimeSinceStartupAsDouble - start) / FadeDuration);
            backdrop.color = Color.Lerp(DialogueUI.Backdrop, Color.black, progress);
        }

        title.SetActive(true);
        yield return new WaitForSecondsRealtime(TitleDuration);
        GameRestart.ResetToPrologue();
    }
}
