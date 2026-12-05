using UnityEditor;
using UnityEngine;

internal sealed partial class StoryEditorWindow
{
    private StoryValidationResult validation;
    private Vector2 validationScroll;

    private void DrawValidationTab()
    {
        using (new EditorGUI.DisabledScope(table == null || characters == null || graphs == null))
        {
            if (GUILayout.Button(SystemText.Get("editor.validation.run")))
                TryOperation(RunFullValidation);
        }

        if (validation == null)
        {
            EditorGUILayout.HelpBox(SystemText.Get("editor.validation.scope"), MessageType.Info);
            return;
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(validationScroll);
        validationScroll = scroll.scrollPosition;
        EditorGUILayout.LabelField(SystemText.Format("editor.validation.totals", validation.Errors.Count, validation.Warnings.Count),
            EditorStyles.boldLabel);
        foreach (string error in validation.Errors)
            EditorGUILayout.HelpBox(error, MessageType.Error);
        foreach (string warning in validation.Warnings)
            EditorGUILayout.HelpBox(warning, MessageType.Warning);
    }

    private void RunFullValidation()
    {
        validation = StoryValidation.Check(table, characters, graphs);
        validationScroll = Vector2.zero;
    }
}
