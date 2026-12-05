using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal sealed partial class StoryEditorWindow
{
    private const float NodeWidth = 166f;
    private const float NodeHeight = 46f;

    [SerializeField] private List<StoryGraphDocument> graphs;
    [SerializeField] private string graphId;
    [SerializeField] private string selectedNode;
    private string newGraphId = "";
    private Vector2 canvasScroll;
    private Vector2 nodeScroll;
    private string draggingNode;

    private StoryGraphDocument CurrentGraph => graphs?.Find(document => document.Id == graphId);

    private void DrawGraphTab()
    {
        if (graphs == null)
        {
            if (GUILayout.Button(SystemText.Get("editor.graph.reload")))
                TryOperation(LoadStoryDocuments);
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            string nextGraph = SelectValue(SystemText.Get("editor.label.graph"), graphId, graphs.Select(document => document.Id));
            if (nextGraph != graphId)
            {
                graphId = nextGraph;
                selectedNode = CurrentGraph?.graph.startNodeId;
                canvasScroll = nodeScroll = Vector2.zero;
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            newGraphId = EditorGUILayout.TextField(SystemText.Get("editor.graph.newId"), newGraphId);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newGraphId)))
            {
                if (GUILayout.Button(SystemText.Get("editor.graph.add"), GUILayout.ExpandWidth(false)))
                    TryOperation(AddGraph);
            }
        }

        var document = CurrentGraph;
        if (document == null)
            return;

        if (!document.layoutLoaded && !TryOperation(() =>
            {
                document.positions = files.LoadLayout(document.Id);
                document.layoutLoaded = true;
            }))
            return;

        var graph = document.graph;
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUI.BeginChangeCheck();
            graph.chapterId = EditorGUILayout.DelayedTextField(SystemText.Get("editor.graph.chapterId"), graph.chapterId);
            graph.startNodeId = SelectValue(SystemText.Get("editor.graph.startNode"), graph.startNodeId, graph.nodes.Select(node => node.id));
            if (EditorGUI.EndChangeCheck())
                MarkGraphDirty(document);
        }

        float canvasWidth = Mathf.Max(200f, Mathf.Floor(position.width * 0.54f));
        using (new EditorGUILayout.HorizontalScope())
        {
            DrawCanvas(document, canvasWidth);
            float inspectorWidth = Mathf.Max(140f, position.width - canvasWidth - 10f);
            float originalLabelWidth = EditorGUIUtility.labelWidth;
            try
            {
                EditorGUIUtility.labelWidth = Mathf.Min(116f, inspectorWidth * 0.4f);
                DrawNodeInspector(document, inspectorWidth);
            }
            finally
            {
                EditorGUIUtility.labelWidth = originalLabelWidth;
            }
        }
    }

    private void AddGraph()
    {
        string id = newGraphId.Trim();
        if (id.Length == 0 || id.Any(character => !char.IsLetterOrDigit(character) && character != '_' && character != '-'))
            throw new InvalidDataException(SystemText.Get("editor.graph.invalidGraphId"));
        if (graphs.Any(document => string.Equals(document.Id, id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException(SystemText.Format("editor.graph.duplicateGraphId", id));

        var node = new StoryDialogueNode { id = "end", type = "End", endMode = "Complete" };
        var document = new StoryGraphDocument
        {
            path = $"{StoryDialogueFiles.GraphsAssetPath}/{id}.json",
            graph = new StoryDialogueGraph { chapterId = id, startNodeId = node.id, nodes = new List<StoryDialogueNode> { node } },
            positions = new List<StoryNodePosition>(),
            layoutLoaded = true
        };
        graphs.Add(document);
        graphId = id;
        selectedNode = node.id;
        canvasScroll = nodeScroll = Vector2.zero;
        newGraphId = "";
        MarkGraphDirty(document);
    }

    private void DrawCanvas(StoryGraphDocument document, float width)
    {
        using var panel = new EditorGUILayout.VerticalScope(GUILayout.Width(width));
        if (GUILayout.Button(SystemText.Get("editor.graph.addNode")))
        {
            int suffix = document.graph.nodes.Count + 1;
            while (document.graph.nodes.Any(node => node.id == $"node_{suffix}"))
                suffix++;
            selectedNode = $"node_{suffix}";
            document.graph.nodes.Add(new StoryDialogueNode { id = selectedNode, type = "Dialogue" });
            MarkGraphDirty(document);
        }

        var boxes = new Dictionary<string, Rect>(StringComparer.Ordinal);
        for (int i = 0; i < document.graph.nodes.Count; i++)
        {
            var node = document.graph.nodes[i];
            if (string.IsNullOrEmpty(node.id) || boxes.ContainsKey(node.id))
                continue;
            var location = FindPosition(document, node.id, i);
            boxes.Add(node.id, new Rect(location.x, location.y, NodeWidth, NodeHeight));
        }

        Rect viewport = GUILayoutUtility.GetRect(width, 180f, GUILayout.ExpandHeight(true));
        float contentWidth = Mathf.Max(width - 20f, boxes.Values.Select(box => box.xMax + 54f).DefaultIfEmpty().Max());
        float contentHeight = Mathf.Max(viewport.height - 18f, boxes.Values.Select(box => box.yMax + 30f).DefaultIfEmpty().Max());
        canvasScroll = GUI.BeginScrollView(viewport, canvasScroll, new Rect(0, 0, contentWidth, contentHeight));
        EditorGUI.DrawRect(new Rect(0, 0, contentWidth, contentHeight), EditorGUIUtility.isProSkin
            ? new Color(0.13f, 0.13f, 0.13f) : new Color(0.8f, 0.8f, 0.8f));

        if (Event.current.type == EventType.Repaint)
        {
            Handles.BeginGUI();
            foreach (var node in document.graph.nodes)
            {
                if (!boxes.TryGetValue(node.id ?? "", out Rect from))
                    continue;
                foreach (var target in StoryFlow.Targets(document.Id, node))
                {
                    if (target.graphId != document.Id || !boxes.TryGetValue(target.nodeId ?? "", out Rect to))
                        continue;
                    DrawConnection(from, to, target.nodeId == node.id);
                }
            }
            Handles.EndGUI();
        }

        for (int i = 0; i < document.graph.nodes.Count; i++)
        {
            var node = document.graph.nodes[i];
            if (!boxes.TryGetValue(node.id ?? "", out Rect box))
                continue;

            var input = Event.current;
            switch (input.type)
            {
                case EventType.MouseDown when input.button == 0 && box.Contains(input.mousePosition):
                    selectedNode = draggingNode = node.id;
                    GUI.FocusControl(null);
                    input.Use();
                    Repaint();
                    break;
                case EventType.MouseDrag when draggingNode == node.id:
                    var location = FindPosition(document, node.id, i);
                    location.x = Mathf.Max(0, location.x + input.delta.x);
                    location.y = Mathf.Max(0, location.y + input.delta.y);
                    document.layoutDirty = true;
                    UpdateUnsavedState();
                    input.Use();
                    Repaint();
                    break;
                case EventType.MouseUp when draggingNode == node.id:
                    draggingNode = null;
                    input.Use();
                    break;
            }

            if (node.id == selectedNode)
                EditorGUI.DrawRect(new Rect(box.x - 2, box.y - 2, box.width + 4, box.height + 4), new Color(0.28f, 0.55f, 0.9f));
            GUI.Box(box, GUIContent.none, EditorStyles.helpBox);
            GUI.Label(new Rect(box.x + 7, box.y + 4, box.width - 14, 18), node.id, EditorStyles.boldLabel);
            GUI.Label(new Rect(box.x + 7, box.y + 23, box.width - 14, 18),
                node.id == document.graph.startNodeId
                    ? SystemText.Format("editor.graph.startBadge", DisplayOption("editor.nodeType", node.type, StoryFlow.NodeTypes))
                    : DisplayOption("editor.nodeType", node.type, StoryFlow.NodeTypes), EditorStyles.miniLabel);
        }

        GUI.EndScrollView();
    }

    private static void DrawConnection(Rect from, Rect to, bool self)
    {
        Vector2 start;
        Vector2 end;
        Vector2 direction;
        Vector2 approach;
        if (self)
        {
            start = new Vector2(from.xMax, from.y + 9f);
            end = new Vector2(from.xMax, from.yMax - 9f);
            direction = Vector2.right;
            approach = Vector2.left;
        }
        else if (Mathf.Abs(from.center.x - to.center.x) >= NodeWidth)
        {
            direction = to.center.x > from.center.x ? Vector2.right : Vector2.left;
            approach = direction;
            start = from.center + direction * (NodeWidth * 0.5f);
            end = to.center - approach * (NodeWidth * 0.5f);
        }
        else
        {
            direction = to.center.y >= from.center.y ? Vector2.up : Vector2.down;
            approach = direction;
            start = from.center + direction * (NodeHeight * 0.5f);
            end = to.center - approach * (NodeHeight * 0.5f);
        }

        var color = new Color(0.38f, 0.62f, 0.9f);
        Handles.DrawBezier(start, end, start + direction * 34f, end - approach * 34f, color, null, 2f);
        Vector2 tipBase = end - approach * 9f;
        Vector2 side = new Vector2(-approach.y, approach.x) * 4f;
        using (new Handles.DrawingScope(color))
            Handles.DrawAAConvexPolygon(end, tipBase + side, tipBase - side);
    }

    private static StoryNodePosition FindPosition(StoryGraphDocument document, string id, int index)
    {
        var location = document.positions.Find(item => item.id == id);
        if (location == null)
        {
            location = new StoryNodePosition { id = id, x = 18f, y = 18f + index * 86f };
            document.positions.Add(location);
        }
        return location;
    }

    private void DrawNodeInspector(StoryGraphDocument document, float width)
    {
        using var panel = new EditorGUILayout.VerticalScope(GUILayout.Width(width));
        using var scroll = new GUILayout.ScrollViewScope(nodeScroll, GUIStyle.none, GUI.skin.verticalScrollbar,
            GUILayout.Width(width));
        nodeScroll = new Vector2(0f, scroll.scrollPosition.y);
        var graph = document.graph;
        selectedNode = SelectValue(SystemText.Get("editor.graph.node"), selectedNode, graph.nodes.Select(node => node.id));
        var node = graph.nodes.Find(item => item.id == selectedNode);
        if (node == null)
            return;

        string proposedId = EditorGUILayout.DelayedTextField(SystemText.Get("editor.graph.nodeId"), node.id);
        if (proposedId != node.id)
            TryOperation(() => RenameNode(document, node, proposedId));

        var nodeIds = graph.nodes.Select(item => item.id).ToArray();
        EditorGUI.BeginChangeCheck();
        node.type = SelectValue(SystemText.Get("editor.label.type"), node.type, StoryFlow.NodeTypes, false, display: value => DisplayOption("editor.nodeType", value, StoryFlow.NodeTypes));
        switch (node.type)
        {
            case "Dialogue":
            case "Narration":
            case "Choice":
                node.characterId = SelectValue(SystemText.Get("editor.graph.speaker"), node.characterId, characters?.characters.Select(item => item.id));
                node.textId = SelectValue(SystemText.Get("editor.label.textId"), node.textId, table?.texts.Select(item => item.id));
                if (node.type == "Choice")
                    DrawChoices(node, nodeIds);
                else
                    node.nextNodeId = SelectValue(SystemText.Get("editor.graph.nextNode"), node.nextNodeId, nodeIds);
                break;
            case "Condition":
                node.conditionType = SelectValue(SystemText.Get("editor.graph.condition"), node.conditionType, StoryFlow.Conditions, display: value => DisplayOption("editor.conditionType", value, StoryFlow.Conditions));
                if (node.conditionType == "ChoiceRecorded" || node.conditionType == "MissionStatus")
                    node.conditionKey = EditorGUILayout.TextField(SystemText.Get("editor.graph.recordId"), node.conditionKey ?? "");
                if (node.conditionType == "MissionStatus")
                    node.conditionValue = SelectValue(SystemText.Get("editor.graph.missionStatus"), node.conditionValue, StoryFlow.MissionStatuses, display: value => DisplayOption("editor.missionStatus", value, StoryFlow.MissionStatuses));
                if (node.conditionType == "HpAtLeast" || node.conditionType == "ExpAtLeast")
                    node.conditionAmount = EditorGUILayout.IntField(SystemText.Get("editor.graph.threshold"), node.conditionAmount);
                node.trueNodeId = SelectValue(SystemText.Get("editor.graph.trueBranch"), node.trueNodeId, nodeIds);
                node.falseNodeId = SelectValue(SystemText.Get("editor.graph.defaultBranch"), node.falseNodeId, nodeIds);
                break;
            case "Action":
                node.actionType = SelectValue(SystemText.Get("editor.graph.action"), node.actionType, StoryFlow.Actions, display: value => DisplayOption("editor.actionType", value, StoryFlow.Actions));
                if (node.actionType == "ChangeHp" || node.actionType == "ChangeExp")
                    node.actionAmount = EditorGUILayout.IntField(SystemText.Get("editor.graph.amount"), node.actionAmount);
                if (node.actionType == "SetMissionStatus" || node.actionType == "GameEvent")
                    node.actionKey = EditorGUILayout.TextField(SystemText.Get("editor.graph.missionEventId"), node.actionKey ?? "");
                if (node.actionType == "SetMissionStatus")
                    node.actionValue = SelectValue(SystemText.Get("editor.graph.missionStatus"), node.actionValue, StoryFlow.MissionStatuses, display: value => DisplayOption("editor.missionStatus", value, StoryFlow.MissionStatuses));
                node.nextNodeId = SelectValue(SystemText.Get("editor.graph.nextNode"), node.nextNodeId, nodeIds);
                break;
            case "Jump":
                node.targetGraph = SelectValue(SystemText.Get("editor.graph.jumpGraph"), node.targetGraph, graphs.Select(item => item.Id));
                var destination = string.IsNullOrEmpty(node.targetGraph) ? document : graphs.Find(item => item.Id == node.targetGraph);
                node.nextNodeId = SelectValue(SystemText.Get("editor.graph.jumpNode"), node.nextNodeId, destination?.graph.nodes.Select(item => item.id));
                break;
            case "End":
                node.endMode = SelectValue(SystemText.Get("editor.graph.endMode"), StoryFlow.EndMode(node), StoryFlow.EndModes, false, display: value => DisplayOption("editor.endMode", value, StoryFlow.EndModes));
                if (node.endMode == "Pause")
                    node.nextNodeId = SelectValue(SystemText.Get("editor.graph.resumeNode"), node.nextNodeId, nodeIds);
                break;
        }
        if (EditorGUI.EndChangeCheck())
            MarkGraphDirty(document);

        if (GUILayout.Button(SystemText.Get("editor.graph.previewFromNode")))
            StartPreviewFrom(document.Id, node.id);

        if (GUILayout.Button(SystemText.Get("editor.graph.deleteNode")))
            TryOperation(() => DeleteNode(document, node));
    }

    private void DrawChoices(StoryDialogueNode node, string[] nodeIds)
    {
        int delete = -1;
        if (node.choices != null)
        {
            for (int i = 0; i < node.choices.Count; i++)
            {
                var choice = node.choices[i];
                using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                choice.id = EditorGUILayout.DelayedTextField(SystemText.Get("editor.graph.choiceRecordId"), choice.id ?? "");
                choice.textId = SelectValue(SystemText.Get("editor.graph.choiceTextId"), choice.textId, table?.texts.Select(item => item.id));
                choice.nextNodeId = SelectValue(SystemText.Get("editor.graph.choiceDestination"), choice.nextNodeId, nodeIds);
                if (GUILayout.Button(SystemText.Get("editor.graph.deleteChoice")))
                    delete = i;
            }
        }

        if (delete >= 0)
        {
            node.choices.RemoveAt(delete);
            GUI.changed = true;
        }
        if (GUILayout.Button(SystemText.Get("editor.graph.addChoice")))
        {
            node.choices ??= new List<StoryDialogueChoice>();
            node.choices.Add(new StoryDialogueChoice { id = Guid.NewGuid().ToString("N") });
            GUI.changed = true;
        }
    }

    private void RenameNode(StoryGraphDocument document, StoryDialogueNode node, string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || document.graph.nodes.Any(item => item.id == id))
            throw new InvalidDataException(SystemText.Get("editor.graph.invalidNodeId"));

        string old = node.id;
        foreach (var candidate in graphs)
        {
            bool changed = false;
            foreach (var item in candidate.graph.nodes)
            {
                if (item.type == "Jump")
                {
                    if (StoryFlow.JumpTarget(candidate.Id, item) == (document.Id, old))
                        changed |= ReplaceLink(ref item.nextNodeId, old, id);
                    continue;
                }
                if (candidate != document)
                    continue;
                changed |= ReplaceLink(ref item.nextNodeId, old, id);
                changed |= ReplaceLink(ref item.trueNodeId, old, id);
                changed |= ReplaceLink(ref item.falseNodeId, old, id);
                if (item.choices != null)
                {
                    foreach (var choice in item.choices)
                        changed |= ReplaceLink(ref choice.nextNodeId, old, id);
                }
            }
            if (changed)
                candidate.dirty = true;
        }

        ReplaceLink(ref document.graph.startNodeId, old, id);
        node.id = selectedNode = id;
        var location = document.positions.Find(item => item.id == old);
        if (location != null)
        {
            location.id = id;
            document.layoutDirty = true;
        }
        MarkGraphDirty(document);
    }

    private static bool ReplaceLink(ref string value, string previous, string replacement)
    {
        if (value != previous)
            return false;
        value = replacement;
        return true;
    }

    private void DeleteNode(StoryGraphDocument document, StoryDialogueNode node)
    {
        if (node.id == document.graph.startNodeId || graphs.Any(graph => graph.graph.nodes.Any(candidate =>
                candidate != node && StoryFlow.Targets(graph.Id, candidate).Contains((document.Id, node.id)))))
            throw new InvalidDataException(SystemText.Get("editor.graph.referencedNode"));

        if (!EditorUtility.DisplayDialog(SystemText.Get("editor.graph.deleteNode"), SystemText.Format("editor.graph.confirmDeleteNode", node.id), SystemText.Get("editor.common.delete"), SystemText.Get("editor.common.cancel")))
            return;

        document.graph.nodes.Remove(node);
        document.positions.RemoveAll(item => item.id == node.id);
        document.layoutDirty = true;
        selectedNode = null;
        MarkGraphDirty(document);
    }

    private void MarkGraphDirty(StoryGraphDocument document)
    {
        document.dirty = true;
        UpdateUnsavedState();
        TryOperation(RefreshReferences);
    }

    private static string DisplayOption(string prefix, string value, IEnumerable<string> known) =>
        known.Contains(value) ? SystemText.Get($"{prefix}.{value}") : value;

    private static string SelectValue(string label, string current, IEnumerable<string> values,
        bool allowEmpty = true, Func<string, string> display = null)
    {
        var choices = (values ?? Enumerable.Empty<string>()).Where(value => !string.IsNullOrEmpty(value)).Distinct().ToList();
        if (allowEmpty || string.IsNullOrEmpty(current))
            choices.Insert(0, "");
        if (!string.IsNullOrEmpty(current) && !choices.Contains(current))
            choices.Insert(0, current);

        string[] labels = choices.Select(value => value.Length == 0 ? SystemText.Get("editor.common.empty") : display?.Invoke(value) ?? value).ToArray();
        int index = Mathf.Max(0, choices.IndexOf(current ?? ""));
        int selectedIndex = EditorGUILayout.Popup(label, index, labels);
        return selectedIndex == index ? current : choices[selectedIndex];
    }
}
