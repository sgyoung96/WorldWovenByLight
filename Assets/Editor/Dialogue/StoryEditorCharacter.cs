using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal sealed partial class StoryEditorWindow
{
    private static readonly string[] Positions = { "Left", "Center", "Right" };

    [SerializeField] private StoryCharacterTable characters;
    [SerializeField] private string characterSource;
    [SerializeField] private bool charactersDirty;
    [SerializeField] private int selectedCharacter = -1;
    private Vector2 characterScroll;

    private void DrawCharacterTab()
    {
        if (characters == null)
        {
            if (GUILayout.Button(SystemText.Get("editor.character.reload")))
                TryOperation(LoadStoryDocuments);
            return;
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(characterScroll);
        characterScroll = scroll.scrollPosition;
        using (new EditorGUILayout.HorizontalScope())
        {
            string[] options = new[] { SystemText.Get("editor.common.empty") }.Concat(characters.characters.Select(item => SystemText.Format("editor.dialogue.namedId", item.name, item.id))).ToArray();
            selectedCharacter = EditorGUILayout.Popup(SystemText.Get("editor.label.character"), selectedCharacter + 1, options) - 1;
            if (GUILayout.Button(SystemText.Get("editor.character.add"), GUILayout.ExpandWidth(false)))
                AddCharacter();
        }

        if (selectedCharacter < 0 || selectedCharacter >= characters.characters.Count)
            return;

        var current = characters.characters[selectedCharacter];
        string proposedId = EditorGUILayout.DelayedTextField(SystemText.Get("editor.character.id"), current.id ?? "");
        if (proposedId != current.id)
            TryOperation(() => RenameCharacter(current, proposedId));

        EditorGUI.BeginChangeCheck();
        current.name = EditorGUILayout.TextField(SystemText.Get("editor.character.name"), current.name ?? "");
        current.defaultPosition = SelectValue(SystemText.Get("editor.character.position"), current.defaultPosition, Positions, display: value => DisplayOption("editor.position", value, Positions));
        current.portraitGuid = DrawImage(SystemText.Get("editor.character.portrait"), current.portraitGuid);
        current.bodyGuid = DrawImage(SystemText.Get("editor.character.body"), current.bodyGuid);
        current.spiritGuid = DrawImage(SystemText.Get("editor.character.spirit"), current.spiritGuid);

        EditorGUILayout.LabelField(SystemText.Get("editor.character.expressions"), EditorStyles.boldLabel);
        int delete = -1;
        if (current.expressions != null)
        {
            for (int i = 0; i < current.expressions.Count; i++)
            {
                var expression = current.expressions[i];
                using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                expression.id = EditorGUILayout.DelayedTextField(SystemText.Get("editor.character.expressionId"), expression.id ?? "");
                expression.imageGuid = DrawImage(SystemText.Get("editor.character.expressionImage"), expression.imageGuid);
                if (GUILayout.Button(SystemText.Get("editor.character.removeExpression")))
                    delete = i;
            }
        }

        if (delete >= 0)
        {
            current.expressions.RemoveAt(delete);
            GUI.changed = true;
        }

        if (GUILayout.Button(SystemText.Get("editor.character.addExpression")))
        {
            current.expressions ??= new System.Collections.Generic.List<StoryPortrait>();
            current.expressions.Add(new StoryPortrait());
            GUI.changed = true;
        }

        if (EditorGUI.EndChangeCheck())
            MarkCharactersDirty();

        if (GUILayout.Button(SystemText.Get("editor.character.delete")))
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
            throw new InvalidDataException(SystemText.Get("editor.character.invalidId"));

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
            throw new InvalidDataException(SystemText.Get("editor.character.referenced"));

        if (!EditorUtility.DisplayDialog(SystemText.Get("editor.character.delete"), SystemText.Format("editor.character.confirmDelete", characterData.id), SystemText.Get("editor.common.delete"), SystemText.Get("editor.common.cancel")))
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
            EditorGUILayout.HelpBox(SystemText.Format("editor.character.missingImage", guid), MessageType.Warning);
            if (GUILayout.Button(SystemText.Get("editor.character.clearMissingImage")))
            {
                guid = "";
                GUI.changed = true;
            }
        }
        return guid;
    }
}
