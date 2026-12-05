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
            if (GUILayout.Button("전체 스토리 검사"))
                TryOperation(RunFullValidation);
        }

        if (validation == null)
        {
            EditorGUILayout.HelpBox("현재 편집 중인 대사, 캐릭터, 그래프를 검사합니다.", MessageType.Info);
            return;
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(validationScroll);
        validationScroll = scroll.scrollPosition;
        EditorGUILayout.LabelField($"오류 {validation.Errors.Count}개 · 경고 {validation.Warnings.Count}개",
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
