using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal sealed partial class StoryEditorWindow
{
    private StoryPreviewSession preview;
    private string previewGraph;
    private string previewNode;
    private Vector2 previewScroll;
    private string previewChoice = "";
    private GUIStyle previewOptionStyle;

    private void StartPreviewFrom(string id, string node)
    {
        activeTab = 3;
        previewGraph = id;
        previewNode = node;
        preview ??= new StoryPreviewSession(graphs);
        preview.Start(id, node);
    }

    private void DrawPreviewTab()
    {
        if (graphs == null || graphs.Count == 0)
        {
            EditorGUILayout.HelpBox("미리볼 그래프를 먼저 추가하세요.", MessageType.Info);
            return;
        }

        preview ??= new StoryPreviewSession(graphs);
        previewGraph ??= CurrentGraph?.Id ?? graphs[0].Id;
        string nextGraph = SelectValue("미리볼 그래프", previewGraph, graphs.Select(document => document.Id), false);
        if (nextGraph != previewGraph)
        {
            previewGraph = nextGraph;
            previewNode = null;
        }

        var document = graphs.Find(item => item.Id == previewGraph);
        if (document == null)
            return;

        previewNode = SelectValue("시작 노드", previewNode, document.graph.nodes.Select(node => node.id));
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("미리보기 시작"))
                preview.Start(document.Id, string.IsNullOrEmpty(previewNode) ? document.graph.startNodeId : previewNode);
            if (GUILayout.Button("선택 기록 초기화"))
                preview.State.choices.Clear();
            if (GUILayout.Button("시뮬레이션 초기화"))
                preview = new StoryPreviewSession(graphs);
        }

        using var scroll = new EditorGUILayout.ScrollViewScope(previewScroll);
        previewScroll = scroll.scrollPosition;
        using (new EditorGUILayout.HorizontalScope())
        {
            preview.State.hp = Mathf.Max(0, EditorGUILayout.IntField("HP", preview.State.hp));
            preview.State.exp = Mathf.Max(0, EditorGUILayout.IntField("EXP", preview.State.exp));
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            var choiceIds = graphs.SelectMany(graph => graph.graph.nodes)
                .Where(node => node.type == "Choice" && node.choices != null)
                .SelectMany(node => node.choices).Select(option => option.id);
            previewChoice = SelectValue("과거 선택 기록", previewChoice, choiceIds);
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(previewChoice) || preview.State.choices.Contains(previewChoice)))
            {
                if (GUILayout.Button("기록 추가", GUILayout.ExpandWidth(false)))
                    preview.State.choices.Add(previewChoice);
            }
        }
        if (preview.State.choices.Count > 0)
            EditorGUILayout.LabelField(string.Join(", ", preview.State.choices), EditorStyles.wordWrappedLabel);
        foreach (var mission in preview.State.missions)
            EditorGUILayout.LabelField($"{mission.id}: {mission.value}");

        var current = preview.Current;
        if (current != null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"{preview.State.graphId} / {current.id} · {current.type}", EditorStyles.boldLabel);
            var speaker = characters?.characters.Find(item => item.id == current.characterId);
            if (speaker != null)
                EditorGUILayout.LabelField(speaker.name, EditorStyles.boldLabel);

            if ((current.type == "Dialogue" || current.type == "Narration" || current.type == "Choice") &&
                !string.IsNullOrEmpty(current.textId))
                EditorGUILayout.LabelField(PreviewText(current.textId), EditorStyles.wordWrappedLabel);

            if (preview.Status == "Pause" && GUILayout.Button("대화 재개"))
                preview.Resume();
            else if (preview.Status == null && (current.type == "Dialogue" || current.type == "Narration") && GUILayout.Button("다음"))
                preview.Continue();
            else if (preview.Status == null && current.type == "Choice" && current.choices != null)
            {
                previewOptionStyle ??= new GUIStyle(GUI.skin.button)
                {
                    wordWrap = true, fixedHeight = 0f, alignment = TextAnchor.MiddleLeft
                };

                foreach (var option in current.choices)
                {
                    if (GUILayout.Button(PreviewText(option.textId), previewOptionStyle, GUILayout.MinHeight(25f)))
                    {
                        preview.Choose(option);
                        break;
                    }
                }
            }
        }

        if (!string.IsNullOrEmpty(preview.Status))
            EditorGUILayout.HelpBox(preview.Status, preview.Status == "Error" ? MessageType.Error : MessageType.Info);
        if (preview.Log.Count > 0)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("실행 로그", EditorStyles.boldLabel);
            foreach (string line in preview.Log)
                EditorGUILayout.LabelField(line, EditorStyles.wordWrappedLabel);
        }
    }

    private string PreviewText(string id) =>
        table?.texts.Find(entry => entry.id == id)?.text ?? $"[대사 누락: {id}]";
}
