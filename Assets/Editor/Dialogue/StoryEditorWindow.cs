using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

internal sealed partial class StoryEditorWindow : EditorWindow
{
    private static readonly string[] TypeIds = { "", "Dialogue", "Narration", "Choice", "Unassigned" };
    private static readonly string[] TypeLabels = { "전체", "일반 대사", "내레이션", "선택지", "미참조" };

    [SerializeField] private DialogueTextTable table;
    [SerializeField] private string source;
    [SerializeField] private bool dirty;
    [SerializeField] private int selected = -1;
    [SerializeField] private int activeTab;

    private static readonly string[] Tabs = { "Dialogue", "Graph", "Character", "Preview", "Validation" };

    private StoryDialogueFiles files;
    private StoryDialogueReferences references;
    private ILookup<string, StoryDialogueReference> referencesByText;
    private Vector2 listScroll;
    private Vector2 detailScroll;
    private Vector2 messageScroll;
    private string search = "";
    private string chapter = "";
    private string character = "";
    private int typeIndex;
    private string message;
    private MessageType messageType;
    private GUIStyle rowButtonStyle;
    private GUIStyle rowIdStyle;
    private GUIStyle rowPreviewStyle;
    private GUIStyle detailTextStyle;

    [MenuItem("World Woven by Light/Story Editor")]
    private static void Open()
    {
        GetWindow<StoryEditorWindow>("Story Editor");
    }

    private void OnEnable()
    {
        minSize = new Vector2(550, 360);
        saveChangesMessage = "저장하지 않은 스토리 변경사항이 있습니다.";
        files = new StoryDialogueFiles(Path.GetDirectoryName(Application.dataPath));
        UpdateUnsavedState();

        if (hasUnsavedChanges)
        {
            if (characters == null || graphs == null)
                TryOperation(LoadStoryDocuments);
            TryOperation(RefreshReferences);
        }
        else
            TryOperation(Reload);
    }

    private void OnGUI()
    {
        activeTab = GUILayout.Toolbar(activeTab, Tabs);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (hasUnsavedChanges)
                GUILayout.Label("● 미저장", EditorStyles.miniLabel);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("JSON 불러오기", EditorStyles.toolbarButton) &&
                (!hasUnsavedChanges || EditorUtility.DisplayDialog("JSON 불러오기", "저장하지 않은 변경사항을 버릴까요?", "다시 불러오기", "취소")))
                TryOperation(Reload);

            using (new EditorGUI.DisabledScope(table == null || characters == null || graphs == null))
            {
                if (GUILayout.Button("검증", EditorStyles.toolbarButton))
                {
                    activeTab = 4;
                    TryOperation(RunFullValidation);
                }
            }

            using (new EditorGUI.DisabledScope(!hasUnsavedChanges || table == null || characters == null || graphs == null))
            {
                if (GUILayout.Button("JSON 저장", EditorStyles.toolbarButton))
                    SaveChanges();
            }
        }

        if (!string.IsNullOrEmpty(message))
            DrawMessage();

        switch (activeTab)
        {
            case 0: DrawDialogueTab(); break;
            case 1: DrawGraphTab(); break;
            case 2: DrawCharacterTab(); break;
            case 3: DrawPreviewTab(); break;
            case 4: DrawValidationTab(); break;
        }
    }

    private void DrawDialogueTab()
    {
        if (table == null || references == null)
            return;

        DrawFilters();
        float listWidth = Mathf.Max(220f, Mathf.Floor(position.width * 0.43f));
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawList(listWidth);
            DrawDetails(position.width - listWidth - 8f);
        }
    }

    public override void SaveChanges()
    {
        if (TryOperation(Save))
            base.SaveChanges();
    }

    public override void DiscardChanges()
    {
        dirty = charactersDirty = false;
        if (graphs != null)
        {
            foreach (var graph in graphs)
                graph.dirty = graph.layoutDirty = false;
        }
        base.DiscardChanges();
    }

    private void DrawFilters()
    {
        search = EditorGUILayout.TextField("ID 또는 내용 검색", search);
        chapter = DrawFilter("챕터", chapter, references.Chapters.OrderBy(id => id, StringComparer.Ordinal), id => id);
        character = DrawFilter("캐릭터", character,
            references.CharacterNames.Keys.Concat(references.Items.Select(item => item.CharacterId))
                .Where(id => id.Length > 0).Distinct().OrderBy(id => id, StringComparer.Ordinal),
            id => references.CharacterNames.TryGetValue(id, out string name) ? $"{name} ({id})" : id);
        typeIndex = EditorGUILayout.Popup("유형", typeIndex, TypeLabels);
    }

    private static string DrawFilter(string title, string current, IEnumerable<string> ids, Func<string, string> label)
    {
        var keys = new[] { "" }.Concat(ids).ToArray();
        var options = new[] { "전체" }.Concat(keys.Skip(1).Select(label)).ToArray();
        return keys[EditorGUILayout.Popup(title, Math.Max(0, Array.IndexOf(keys, current)), options)];
    }

    private void DrawMessage()
    {
        const float maxHeight = 88f;
        float height = EditorStyles.helpBox.CalcHeight(new GUIContent(message), Mathf.Max(1f, position.width - 44f));
        if (height <= maxHeight)
        {
            EditorGUILayout.HelpBox(message, messageType);
            return;
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(messageScroll, GUILayout.Height(maxHeight));
        messageScroll = scroll.scrollPosition;
        EditorGUILayout.HelpBox(message, messageType);
    }

    private void DrawList(float listWidth)
    {
        const float scrollBarSpace = 24f;
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(listWidth)))
        {
            if (GUILayout.Button("대사 추가"))
                AddText();

            int matches = 0;
            using (var scroll = new GUILayout.ScrollViewScope(listScroll, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Width(listWidth)))
            {
                listScroll = new Vector2(0f, scroll.scrollPosition.y);
                for (int i = 0; i < table.texts.Count; i++)
                {
                    var entry = table.texts[i];
                    if (!Matches(entry))
                        continue;

                    matches++;
                    DrawDialogueRow(entry, i, listWidth - scrollBarSpace);
                }

                if (matches == 0)
                    GUILayout.Label("검색 결과가 없습니다.", EditorStyles.miniLabel);
            }

            GUILayout.Label($"표시 {matches} / 전체 {table.texts.Count}", EditorStyles.miniLabel);
        }
    }

    private void DrawDialogueRow(DialogueTextEntry entry, int index, float width)
    {
        const float horizontalPadding = 8f;
        const float verticalPadding = 5f;
        const float lineSpacing = 2f;
        rowButtonStyle ??= new GUIStyle(EditorStyles.miniButton) { fixedHeight = 0f };
        rowIdStyle ??= new GUIStyle(EditorStyles.wordWrappedLabel) { fontStyle = FontStyle.Bold };
        rowPreviewStyle ??= new GUIStyle(EditorStyles.wordWrappedLabel);

        int lineBreak = entry.text.IndexOf('\n');
        string firstLine = lineBreak < 0 ? entry.text : entry.text.Substring(0, lineBreak).TrimEnd('\r');
        var id = new GUIContent(entry.id);
        var preview = new GUIContent(firstLine);
        float textWidth = width - horizontalPadding * 2f;
        float idHeight = rowIdStyle.CalcHeight(id, textWidth);
        float previewHeight = rowPreviewStyle.CalcHeight(preview, textWidth);
        float rowHeight = verticalPadding * 2f + idHeight + lineSpacing + previewHeight;
        var row = GUILayoutUtility.GetRect(width, rowHeight, GUILayout.ExpandWidth(false));

        if (GUI.Toggle(row, index == selected, GUIContent.none, rowButtonStyle) && index != selected)
        {
            selected = index;
            detailScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        var idRect = new Rect(row.x + horizontalPadding, row.y + verticalPadding, textWidth, idHeight);
        var previewRect = new Rect(idRect.x, idRect.yMax + lineSpacing, textWidth, previewHeight);
        GUI.Label(idRect, id, rowIdStyle);
        GUI.Label(previewRect, preview, rowPreviewStyle);
        GUILayout.Space(3f);
    }

    private void DrawDetails(float width)
    {
        using (new EditorGUILayout.VerticalScope(GUILayout.Width(width)))
        {
            if (selected < 0 || selected >= table.texts.Count)
            {
                EditorGUILayout.HelpBox("목록에서 대사를 선택하세요.", MessageType.Info);
                return;
            }

            var entry = table.texts[selected];
            var usage = referencesByText[entry.id].ToArray();
            bool requiredId = usage.Length > 0 && table.texts.Count(item => item.id == entry.id) == 1;

            detailScroll = GUILayout.BeginScrollView(detailScroll, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Width(width));
            detailScroll.x = 0f;
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(requiredId))
                entry.id = EditorGUILayout.TextField("대사 ID", entry.id);

            EditorGUILayout.LabelField("대사 내용", EditorStyles.boldLabel);
            detailTextStyle ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
            entry.text = EditorGUILayout.TextArea(entry.text, detailTextStyle, GUILayout.MinHeight(90));

            if (EditorGUI.EndChangeCheck())
                SetDirty(true);

            EditorGUILayout.LabelField($"그래프 참조 ({usage.Length})", EditorStyles.boldLabel);
            foreach (var reference in usage)
            {
                string speaker = references.CharacterNames.TryGetValue(reference.CharacterId, out string name)
                    ? name
                    : reference.CharacterId;
                int labelIndex = Array.IndexOf(TypeIds, reference.Type);
                string type = labelIndex > 0 ? TypeLabels[labelIndex] : reference.Type;
                EditorGUILayout.LabelField($"{reference.Location}\n{type}  {speaker}", EditorStyles.wordWrappedLabel);
            }

            if (requiredId)
                EditorGUILayout.HelpBox("그래프에서 참조하는 ID는 수정하거나 삭제할 수 없습니다.", MessageType.Info);

            GUILayout.EndScrollView();

            using (new EditorGUI.DisabledScope(requiredId))
            {
                if (GUILayout.Button("선택 대사 삭제"))
                    TryOperation(DeleteSelected);
            }
        }
    }

    private bool Matches(DialogueTextEntry entry)
    {
        if (entry.id.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
            entry.text.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        var usage = referencesByText[entry.id];
        if (TypeIds[typeIndex] == "Unassigned")
            return chapter.Length == 0 && character.Length == 0 && !usage.Any();

        if (chapter.Length == 0 && character.Length == 0 && typeIndex == 0)
            return true;

        return usage.Any(reference =>
            (chapter.Length == 0 || reference.ChapterId == chapter) &&
            (character.Length == 0 || reference.CharacterId == character) &&
            (typeIndex == 0 || reference.Type == TypeIds[typeIndex]));
    }

    private void AddText()
    {
        int suffix = 1;
        string id = $"new.line.{suffix}";
        while (table.texts.Any(entry => entry.id == id) || referencesByText.Contains(id))
            id = $"new.line.{++suffix}";

        table.texts.Add(new DialogueTextEntry { id = id, text = "" });
        selected = table.texts.Count - 1;
        search = chapter = character = "";
        typeIndex = 0;
        listScroll.y = float.MaxValue;
        detailScroll = Vector2.zero;
        SetDirty(true);
        GUI.FocusControl(null);
    }

    private void DeleteSelected()
    {
        RefreshReferences();
        var entry = table.texts[selected];
        var usage = referencesByText[entry.id].Select(reference => reference.Location).ToArray();
        if (usage.Length > 0 && table.texts.Count(item => item.id == entry.id) == 1)
            throw new InvalidDataException($"'{entry.id}'을 참조하는 그래프가 있습니다.\n{string.Join("\n", usage)}");

        if (!EditorUtility.DisplayDialog("대사 삭제", $"'{entry.id}' 항목을 삭제할까요?", "삭제", "취소"))
            return;

        table.texts.RemoveAt(selected);
        selected = -1;
        SetDirty(true);
    }

    private void LoadStoryDocuments()
    {
        var loadedCharacters = files.LoadCharacters(out string loadedCharacterSource);
        var loadedGraphs = files.LoadGraphs();
        characters = loadedCharacters;
        characterSource = loadedCharacterSource;
        graphs = loadedGraphs;
        graphId = graphs.Any(item => item.Id == graphId) ? graphId : graphs.FirstOrDefault()?.Id;
        selectedCharacter = characters.characters.Count > 0 ? 0 : -1;
        selectedNode = CurrentGraph?.graph.startNodeId;
        preview = null;
        previewGraph = previewNode = null;
        validation = null;
    }

    private void Reload()
    {
        var loaded = files.LoadTexts(out string loadedSource);
        LoadStoryDocuments();
        RefreshReferences();
        table = loaded;
        source = loadedSource;
        selected = -1;
        charactersDirty = false;
        SetDirty(false);
        ShowMessage($"대사 {table.texts.Count}개를 불러왔습니다.", MessageType.Info);
    }

    private void RefreshReferences()
    {
        references = characters != null && graphs != null
            ? StoryDialogueFiles.BuildReferences(characters, graphs)
            : files.LoadReferences();
        referencesByText = references.Items.ToLookup(reference => reference.TextId, StringComparer.Ordinal);
    }

    private void Save()
    {
        if (table == null || characters == null || graphs == null)
            throw new InvalidDataException("스토리 데이터를 불러온 뒤 저장하세요.");

        if (dirty || charactersDirty || graphs.Any(graph => graph.dirty))
        {
            RunFullValidation();
            if (validation.Errors.Count > 0)
            {
                activeTab = 4;
                throw new InvalidDataException($"저장하기 전에 Validation 탭의 오류 {validation.Errors.Count}개를 수정하세요.");
            }

            files.SaveStory(table, ref source, dirty, characters, ref characterSource, charactersDirty, graphs);
            if (dirty)
                AssetDatabase.ImportAsset(StoryDialogueFiles.TextsAssetPath);
            if (charactersDirty)
                AssetDatabase.ImportAsset(StoryDialogueFiles.CharactersAssetPath);
            dirty = charactersDirty = false;
            foreach (var graph in graphs.Where(graph => graph.dirty))
            {
                graph.dirty = false;
                AssetDatabase.ImportAsset(graph.path);
            }
            UpdateUnsavedState();
        }

        foreach (var graph in graphs.Where(graph => graph.layoutDirty))
        {
            files.SaveLayout(graph.Id, graph.positions);
            graph.layoutDirty = false;
            UpdateUnsavedState();
        }

        UpdateUnsavedState();
        ShowMessage("스토리 데이터를 저장했습니다. 이전 JSON은 UserSettings/StoryBackups에 있습니다.", MessageType.Info);
    }

    private bool TryOperation(Action operation)
    {
        try
        {
            operation();
            return true;
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                      error is InvalidDataException || error is JsonException)
        {
            ShowMessage(error.Message, MessageType.Error);
            return false;
        }
    }

    private void SetDirty(bool value)
    {
        dirty = value;
        UpdateUnsavedState();
    }

    private void UpdateUnsavedState()
    {
        validation = null;
        hasUnsavedChanges = dirty || charactersDirty ||
            (graphs != null && graphs.Any(graph => graph.dirty || graph.layoutDirty));
    }

    private void ShowMessage(string text, MessageType kind)
    {
        message = text;
        messageType = kind;
        messageScroll = Vector2.zero;
        Repaint();
    }
}
