using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static HudWidgets;

internal sealed class SettingsMenu
{
    private readonly RectTransform overlay;
    private readonly Text title;
    private readonly Text warning;
    private readonly Text cancelLabel;
    private readonly Button resetButton;
    private readonly Button cancelButton;
    private bool confirmingReset;

    internal bool IsOpen => overlay.gameObject.activeSelf;

    internal SettingsMenu(RectTransform safeArea, Font font)
    {
        Vector2 center = Vector2.one * 0.5f;
        overlay = CreateRect("Settings Menu", safeArea, Vector2.zero, Vector2.zero, Vector2.zero);
        overlay.anchorMax = Vector2.one;
        overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        var panel = CreateRect("Settings Panel", overlay, center, new Vector2(258f, 212f), Vector2.zero);
        panel.gameObject.AddComponent<Image>().color = new Color(Ink.r, Ink.g, Ink.b);
        title = CreateLabel(font, "Title", panel, new Vector2(234f, 34f), 24);
        title.rectTransform.anchoredPosition = new Vector2(0f, 74f);
        title.fontStyle = FontStyle.Bold;
        warning = CreateLabel(font, "Reset Warning", panel, new Vector2(234f, 44f), 16);
        warning.rectTransform.anchoredPosition = new Vector2(0f, 29f);
        warning.text = SystemText.Get("game.settings.resetWarning");

        resetButton = CreateButton(panel, font, "Reset Game", SystemText.Get("game.settings.resetGame"),
            -19f, new Color(0.48f, 0.20f, 0.25f), ConfirmOrReset, out _);
        cancelButton = CreateButton(panel, font, "Cancel", string.Empty,
            -69f, new Color(0.22f, 0.17f, 0.32f), Cancel, out cancelLabel);
        Close();
    }

    internal void Open()
    {
        SetConfirmation(false);
        overlay.gameObject.SetActive(true);
    }

    internal void Close() => overlay.gameObject.SetActive(false);

    private void SetConfirmation(bool confirm)
    {
        confirmingReset = confirm;
        title.text = SystemText.Get(confirm ? "game.settings.resetGame" : "game.settings.title");
        warning.gameObject.SetActive(confirm);
        cancelLabel.text = SystemText.Get(confirm ? "game.settings.cancel" : "game.action.close");
    }

    private void Cancel()
    {
        if (confirmingReset)
            SetConfirmation(false);
        else
            Close();
    }

    private void ConfirmOrReset()
    {
        if (!confirmingReset)
        {
            SetConfirmation(true);
            return;
        }

        resetButton.interactable = false;
        cancelButton.interactable = false;
        MissionRepository.ResetAllGameData();
        SceneManager.LoadSceneAsync("Prologue");
    }

    private static Button CreateButton(RectTransform panel, Font font, string name, string text,
        float y, Color color, UnityAction action, out Text label)
    {
        var rect = CreateRect(name, panel, Vector2.one * 0.5f, new Vector2(218f, 44f), new Vector2(0f, y));
        var background = rect.gameObject.AddComponent<Image>();
        background.color = color;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(action);
        label = CreateLabel(font, "Label", rect, rect.sizeDelta, 18);
        label.text = text;
        return button;
    }
}
