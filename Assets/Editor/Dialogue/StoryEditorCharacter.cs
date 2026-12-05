using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal sealed partial class StoryEditorWindow
{
    [SerializeField] private StoryCharacterTable characters;
    [SerializeField] private string characterSource;
    [SerializeField] private bool charactersDirty;
    [SerializeField] private int selectedCharacter = -1;
    private Vector2 characterScroll;

    private void DrawCharacterTab()
    {
        if (characters == null)
        {
            if (GUILayout.Button("캐릭터 다시 불러오기"))
                TryOperation(LoadStoryDocuments);
            return;
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(characterScroll);
        characterScroll = scroll.scrollPosition;
        using (new EditorGUILayout.HorizontalScope())
        {
            string[] options = new[] { "—" }.Concat(characters.characters.Select(item => $"{item.name} ({item.id})")).ToArray();
            selectedCharacter = EditorGUILayout.Popup("캐릭터", selectedCharacter + 1, options) - 1;
            if (GUILayout.Button("캐릭터 추가", GUILayout.ExpandWidth(false)))
                AddCharacter();
        }

        if (selectedCharacter < 0 || selectedCharacter >= characters.characters.Count)
            return;

        var current = characters.characters[selectedCharacter];
        string proposedId = EditorGUILayout.DelayedTextField("캐릭터 ID", current.id ?? "");
        if (proposedId != current.id)
            TryOperation(() => RenameCharacter(current, proposedId));

        EditorGUI.BeginChangeCheck();
        current.name = EditorGUILayout.TextField("이름", current.name ?? "");
        current.defaultPosition = SelectValue("대화창 위치", current.defaultPosition, new[] { "Left", "Center", "Right" });
        current.portraitGuid = DrawImage("기본 일러스트", current.portraitGuid);
        current.bodyGuid = DrawImage("육체 이미지", current.bodyGuid);
        current.spiritGuid = DrawImage("영체 이미지", current.spiritGuid);

        EditorGUILayout.LabelField("표정별 이미지", EditorStyles.boldLabel);
        int delete = -1;
        if (current.expressions != null)
        {
            for (int i = 0; i < current.expressions.Count; i++)
            {
                var expression = current.expressions[i];
                using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                expression.id = EditorGUILayout.DelayedTextField("표정 ID", expression.id ?? "");
                expression.imageGuid = DrawImage("표정 이미지", expression.imageGuid);
                if (GUILayout.Button("표정 삭제"))
                    delete = i;
            }
        }

        if (delete >= 0)
        {
            current.expressions.RemoveAt(delete);
            GUI.changed = true;
        }

        if (GUILayout.Button("표정 추가"))
        {
            current.expressions ??= new System.Collections.Generic.List<StoryPortrait>();
            current.expressions.Add(new StoryPortrait());
            GUI.changed = true;
        }

        if (EditorGUI.EndChangeCheck())
            MarkCharactersDirty();

        if (GUILayout.Button("캐릭터 삭제"))
            TryOperation(() => DeleteCharacter(current));
    }

    private void AddCharacter()
    {
        int suffix = characters.characters.Count + 1;
        while (characters.characters.Any(item => item.id == $"character_{suffix}"))
            suffix++;
        characters.characters.Add(new StoryCharacter { id = $"character_{suffix}", defaultPosition = "Left" });
        selectedCharacter = characters.characters.Count - 1;
        MarkCharactersDirty();
    }

    private void RenameCharacter(StoryCharacter characterData, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || characters.characters.Any(item => item.id == id))
            throw new InvalidDataException("비어 있거나 이미 사용 중인 캐릭터 ID입니다.");

        foreach (var graph in graphs)
        {
            foreach (var node in graph.graph.nodes)
            {
                if (!string.IsNullOrEmpty(characterData.id) && node.characterId == characterData.id)
                {
                    node.characterId = id;
                    graph.dirty = true;
                }
            }
        }

        characterData.id = id;
        MarkCharactersDirty();
    }

    private void DeleteCharacter(StoryCharacter characterData)
    {
        if (graphs.Any(graph => graph.graph.nodes.Any(node => node.characterId == characterData.id)))
            throw new InvalidDataException("그래프에서 참조하는 캐릭터는 해당 참조를 해제한 뒤 삭제하세요.");

        if (!EditorUtility.DisplayDialog("캐릭터 삭제", $"'{characterData.id}' 캐릭터를 삭제할까요?", "삭제", "취소"))
            return;

        characters.characters.Remove(characterData);
        selectedCharacter = -1;
        MarkCharactersDirty();
    }

    private void MarkCharactersDirty()
    {
        charactersDirty = true;
        UpdateUnsavedState();
        TryOperation(RefreshReferences);
    }

    private static string DrawImage(string label, string guid)
    {
        string path = string.IsNullOrEmpty(guid) ? "" : AssetDatabase.GUIDToAssetPath(guid);
        var texture = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var image = EditorGUILayout.ObjectField(label, texture, typeof(Texture2D), false) as Texture2D;
        if (image != texture)
        {
            texture = image;
            guid = texture == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(texture));
        }

        if (texture != null)
        {
            float width = Mathf.Min(180f, texture.width);
            float height = Mathf.Min(96f, texture.height);
            var rect = GUILayoutUtility.GetRect(width, height, GUILayout.ExpandWidth(false));
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
        }
        else if (!string.IsNullOrEmpty(guid))
        {
            EditorGUILayout.HelpBox($"프로젝트에서 이미지를 찾을 수 없습니다. {guid}", MessageType.Warning);
            if (GUILayout.Button("깨진 이미지 참조 지우기"))
            {
                guid = "";
                GUI.changed = true;
            }
        }
        return guid;
    }
}
