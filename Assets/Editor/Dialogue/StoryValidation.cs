using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using NodeKey = System.ValueTuple<string, string>;

internal sealed class StoryValidationResult
{
    internal readonly List<string> Errors = new List<string>();
    internal readonly List<string> Warnings = new List<string>();
}

internal static class StoryValidation
{
    internal static StoryValidationResult Check(DialogueTextTable texts, StoryCharacterTable characters,
        IReadOnlyList<StoryGraphDocument> documents)
    {
        var result = new StoryValidationResult();
        var textIds = CheckIds(texts.texts, entry => entry.id, SystemText.Get("editor.validation.text"), result);
        foreach (var line in texts.texts)
        {
            if (string.IsNullOrWhiteSpace(line.text))
                result.Errors.Add(SystemText.Format("editor.validation.blankText", line.id));
        }

        var characterIds = CheckIds(characters.characters, entry => entry.id, SystemText.Get("editor.label.character"), result);
        foreach (var character in characters.characters)
        {
            if (string.IsNullOrWhiteSpace(character.name))
                result.Errors.Add(SystemText.Format("editor.validation.blankCharacterName", character.id));
            if (character.defaultPosition != "Left" && character.defaultPosition != "Center" && character.defaultPosition != "Right")
                result.Errors.Add(SystemText.Format("editor.validation.invalidPosition", character.id));
            CheckImage(character.portraitGuid, SystemText.Format("editor.validation.portrait", character.id), result);
            CheckImage(character.bodyGuid, SystemText.Format("editor.validation.body", character.id), result);
            CheckImage(character.spiritGuid, SystemText.Format("editor.validation.spirit", character.id), result);
            if (character.expressions == null)
                continue;
            CheckIds(character.expressions, expression => expression.id, SystemText.Format("editor.validation.expressions", character.id), result);
            foreach (var expression in character.expressions)
                CheckImage(expression.imageGuid, SystemText.Format("editor.validation.expression", character.id, expression.id), result, true);
        }

        CheckIds(documents, document => document.Id, SystemText.Get("editor.label.graph"), result, StringComparer.OrdinalIgnoreCase);
        var nodes = new Dictionary<NodeKey, StoryDialogueNode>();
        var roots = new List<NodeKey>();
        var choices = new List<StoryDialogueChoice>();
        foreach (var document in documents)
        {
            if (string.IsNullOrWhiteSpace(document.graph.chapterId))
                result.Errors.Add(SystemText.Format("editor.validation.blankChapter", document.Id));
            CheckIds(document.graph.nodes, node => node.id, SystemText.Format("editor.validation.nodes", document.Id), result);
            foreach (var node in document.graph.nodes)
            {
                if (!string.IsNullOrWhiteSpace(node.id))
                    nodes.TryAdd((document.Id, node.id), node);
                if (node.type == "Choice" && node.choices != null)
                    choices.AddRange(node.choices);
            }
            roots.Add((document.Id, document.graph.startNodeId));
        }

        var choiceIds = CheckIds(choices, option => option.id, SystemText.Get("editor.validation.choiceRecord"), result);
        foreach (var root in roots)
        {
            if (!nodes.ContainsKey(root))
                result.Errors.Add(SystemText.Format("editor.validation.missingStart", Format(root)));
        }

        var edges = new Dictionary<NodeKey, List<NodeKey>>();
        var reverse = nodes.Keys.ToDictionary(key => key, _ => new List<NodeKey>());
        foreach (var item in nodes)
        {
            var key = item.Key;
            var node = item.Value;
            string location = Format(key);
            CheckNode(node, location, textIds, characterIds, choiceIds, result);
            var targets = new List<NodeKey>();
            foreach (var target in StoryFlow.Targets(key.Item1, node))
            {
                if (!nodes.ContainsKey(target))
                    result.Errors.Add(SystemText.Format("editor.validation.missingNode", location, Format(target)));
                else
                {
                    targets.Add(target);
                    reverse[target].Add(key);
                }
            }
            edges.Add(key, targets);
        }

        var reachable = Reach(roots.Where(nodes.ContainsKey), edges);
        foreach (var node in nodes.Keys.Where(key => !reachable.Contains(key)))
            result.Warnings.Add(SystemText.Format("editor.validation.unreachable", Format(node)));

        var terminal = nodes.Keys.Where(key => nodes[key].type == "End" && StoryFlow.EndMode(nodes[key]) != "Pause");
        var canFinish = Reach(terminal, reverse);
        foreach (var cycle in Cycles(edges, reverse, reachable))
        {
            string location = string.Join(", ", cycle.Select(Format));
            if (!canFinish.Contains(cycle[0]))
                result.Errors.Add(SystemText.Format("editor.validation.closedLoop", location));
        }

        var automatic = reachable.Where(key => StoryFlow.IsAutomatic(nodes[key])).ToHashSet();
        foreach (var cycle in Cycles(edges, reverse, automatic))
        {
            if (canFinish.Contains(cycle[0]))
                result.Warnings.Add(SystemText.Format("editor.validation.automaticLoop", string.Join(", ", cycle.Select(Format))));
        }

        return result;
    }

    private static void CheckNode(StoryDialogueNode node, string location, HashSet<string> textIds,
        HashSet<string> characterIds, HashSet<string> choiceIds, StoryValidationResult result)
    {
        if (!string.IsNullOrEmpty(node.characterId) && !characterIds.Contains(node.characterId) &&
            (node.type == "Dialogue" || node.type == "Narration" || node.type == "Choice"))
            result.Errors.Add(SystemText.Format("editor.validation.missingCharacter", location, node.characterId));

        switch (node.type)
        {
            case "Dialogue":
            case "Narration":
                CheckText(node.textId, location, textIds, result);
                break;
            case "Choice":
                if (!string.IsNullOrEmpty(node.textId))
                    CheckText(node.textId, location, textIds, result);
                if (node.choices == null || node.choices.Count == 0)
                    result.Errors.Add(SystemText.Format("editor.validation.noChoices", location));
                else
                {
                    foreach (var choice in node.choices)
                        CheckText(choice.textId, $"{location} / {choice.id}", textIds, result);
                }
                break;
            case "Condition":
                if (!StoryFlow.Conditions.Contains(node.conditionType))
                    result.Errors.Add(SystemText.Format("editor.validation.unknownCondition", location, node.conditionType));
                if (string.IsNullOrWhiteSpace(node.falseNodeId))
                    result.Errors.Add(SystemText.Format("editor.validation.noDefault", location));
                if (node.conditionType == "ChoiceRecorded" && !choiceIds.Contains(node.conditionKey))
                    result.Errors.Add(SystemText.Format("editor.validation.missingChoice", location, node.conditionKey));
                if (node.conditionType == "MissionStatus" &&
                    (string.IsNullOrWhiteSpace(node.conditionKey) || !StoryFlow.MissionStatuses.Contains(node.conditionValue)))
                    result.Errors.Add(SystemText.Format("editor.validation.invalidMissionCondition", location));
                break;
            case "Action":
                if (!StoryFlow.Actions.Contains(node.actionType))
                    result.Errors.Add(SystemText.Format("editor.validation.unknownAction", location, node.actionType));
                if ((node.actionType == "GameEvent" || node.actionType == "SetMissionStatus") &&
                    string.IsNullOrWhiteSpace(node.actionKey))
                    result.Errors.Add(SystemText.Format("editor.validation.missingMissionEvent", location));
                if (node.actionType == "SetMissionStatus" && !StoryFlow.MissionStatuses.Contains(node.actionValue))
                    result.Errors.Add(SystemText.Format("editor.validation.invalidMissionStatus", location, node.actionValue));
                break;
            case "End":
                if (!StoryFlow.EndModes.Contains(StoryFlow.EndMode(node)))
                    result.Errors.Add(SystemText.Format("editor.validation.invalidEndMode", location, node.endMode));
                break;
            case "Jump":
                break;
            default:
                result.Errors.Add(SystemText.Format("editor.validation.unknownNode", location, node.type));
                break;
        }
    }

    private static void CheckText(string id, string location, HashSet<string> textIds, StoryValidationResult result)
    {
        if (!textIds.Contains(id))
            result.Errors.Add(SystemText.Format("editor.validation.missingText", location, id));
    }

    private static void CheckImage(string guid, string location, StoryValidationResult result, bool required = false)
    {
        if (string.IsNullOrEmpty(guid) && !required)
            return;
        string path = string.IsNullOrEmpty(guid) ? "" : AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
            result.Errors.Add(SystemText.Format("editor.validation.missingImage", location, guid));
    }

    private static HashSet<string> CheckIds<T>(IEnumerable<T> entries, Func<T, string> readId, string category,
        StoryValidationResult result, StringComparer comparer = null)
    {
        var ids = new HashSet<string>(comparer ?? StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            string id = readId(entry);
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                result.Errors.Add(SystemText.Format("editor.validation.badId", category, id));
            else if (!ids.Add(id))
                result.Errors.Add(SystemText.Format("editor.validation.duplicateId", category, id));
        }
        return ids;
    }

    private static HashSet<NodeKey> Reach(IEnumerable<NodeKey> initial, Dictionary<NodeKey, List<NodeKey>> edges)
    {
        var seen = new HashSet<NodeKey>();
        var pending = new Stack<NodeKey>(initial);
        while (pending.Count > 0)
        {
            var key = pending.Pop();
            if (!seen.Add(key))
                continue;
            foreach (var next in edges[key])
                pending.Push(next);
        }
        return seen;
    }

    private static IEnumerable<List<NodeKey>> Cycles(Dictionary<NodeKey, List<NodeKey>> edges,
        Dictionary<NodeKey, List<NodeKey>> reverse, HashSet<NodeKey> included)
    {
        var visited = new HashSet<NodeKey>();
        var completed = new Stack<NodeKey>();
        var pending = new Stack<(NodeKey node, bool expanded)>();
        foreach (var root in included)
        {
            pending.Push((root, false));
            while (pending.Count > 0)
            {
                var item = pending.Pop();
                if (item.expanded)
                {
                    completed.Push(item.node);
                    continue;
                }
                if (!visited.Add(item.node))
                    continue;
                pending.Push((item.node, true));
                foreach (var next in edges[item.node].Where(included.Contains))
                    pending.Push((next, false));
            }
        }

        visited.Clear();
        while (completed.Count > 0)
        {
            var root = completed.Pop();
            var component = new List<NodeKey>();
            pending.Push((root, false));
            while (pending.Count > 0)
            {
                var current = pending.Pop().node;
                if (!visited.Add(current))
                    continue;
                component.Add(current);
                foreach (var next in reverse[current].Where(included.Contains))
                    pending.Push((next, false));
            }
            if (component.Count > 1 || (component.Count == 1 && edges[root].Contains(root)))
                yield return component;
        }
    }

    private static string Format(NodeKey key) => $"{key.Item1} / {key.Item2}";
}
