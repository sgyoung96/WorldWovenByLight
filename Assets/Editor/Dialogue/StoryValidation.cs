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
        var textIds = CheckIds(texts.texts, entry => entry.id, "대사", result);
        foreach (var line in texts.texts)
        {
            if (string.IsNullOrWhiteSpace(line.text))
                result.Errors.Add($"대사 내용이 비어 있습니다. {line.id}");
        }

        var characterIds = CheckIds(characters.characters, entry => entry.id, "캐릭터", result);
        foreach (var character in characters.characters)
        {
            if (string.IsNullOrWhiteSpace(character.name))
                result.Errors.Add($"캐릭터 이름이 비어 있습니다. {character.id}");
            if (character.defaultPosition != "Left" && character.defaultPosition != "Center" && character.defaultPosition != "Right")
                result.Errors.Add($"대화창 위치가 올바르지 않습니다. {character.id}");
            CheckImage(character.portraitGuid, $"{character.id} / 기본", result);
            CheckImage(character.bodyGuid, $"{character.id} / 육체", result);
            CheckImage(character.spiritGuid, $"{character.id} / 영체", result);
            if (character.expressions == null)
                continue;
            CheckIds(character.expressions, expression => expression.id, $"{character.id}의 표정", result);
            foreach (var expression in character.expressions)
                CheckImage(expression.imageGuid, $"{character.id} / 표정 {expression.id}", result, true);
        }

        CheckIds(documents, document => document.Id, "그래프", result, StringComparer.OrdinalIgnoreCase);
        var nodes = new Dictionary<NodeKey, StoryDialogueNode>();
        var roots = new List<NodeKey>();
        var choices = new List<StoryDialogueChoice>();
        foreach (var document in documents)
        {
            if (string.IsNullOrWhiteSpace(document.graph.chapterId))
                result.Errors.Add($"챕터 ID가 비어 있습니다. {document.Id}");
            CheckIds(document.graph.nodes, node => node.id, $"{document.Id}의 노드", result);
            foreach (var node in document.graph.nodes)
            {
                if (!string.IsNullOrWhiteSpace(node.id))
                    nodes.TryAdd((document.Id, node.id), node);
                if (node.type == "Choice" && node.choices != null)
                    choices.AddRange(node.choices);
            }
            roots.Add((document.Id, document.graph.startNodeId));
        }

        var choiceIds = CheckIds(choices, option => option.id, "선택 기록", result);
        foreach (var root in roots)
        {
            if (!nodes.ContainsKey(root))
                result.Errors.Add($"시작 노드 누락: {Format(root)}");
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
                    result.Errors.Add($"노드 참조 누락: {location} → {Format(target)}");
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
            result.Warnings.Add($"도달 불가능한 노드: {Format(node)}");

        var terminal = nodes.Keys.Where(key => nodes[key].type == "End" && StoryFlow.EndMode(nodes[key]) != "Pause");
        var canFinish = Reach(terminal, reverse);
        foreach (var cycle in Cycles(edges, reverse, reachable))
        {
            string location = string.Join(", ", cycle.Select(Format));
            if (!canFinish.Contains(cycle[0]))
                result.Errors.Add($"종료 경로가 없는 순환: {location}");
        }

        var automatic = reachable.Where(key => StoryFlow.IsAutomatic(nodes[key])).ToHashSet();
        foreach (var cycle in Cycles(edges, reverse, automatic))
        {
            if (canFinish.Contains(cycle[0]))
                result.Warnings.Add($"조건에 따라 입력 없이 반복될 수 있는 자동 순환: {string.Join(", ", cycle.Select(Format))}");
        }

        return result;
    }

    private static void CheckNode(StoryDialogueNode node, string location, HashSet<string> textIds,
        HashSet<string> characterIds, HashSet<string> choiceIds, StoryValidationResult result)
    {
        if (!string.IsNullOrEmpty(node.characterId) && !characterIds.Contains(node.characterId) &&
            (node.type == "Dialogue" || node.type == "Narration" || node.type == "Choice"))
            result.Errors.Add($"캐릭터 참조 누락: {location} → {node.characterId}");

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
                    result.Errors.Add($"선택지가 없는 노드: {location}");
                else
                {
                    foreach (var choice in node.choices)
                        CheckText(choice.textId, $"{location} / {choice.id}", textIds, result);
                }
                break;
            case "Condition":
                if (!StoryFlow.Conditions.Contains(node.conditionType))
                    result.Errors.Add($"등록되지 않은 조건: {location} → {node.conditionType}");
                if (string.IsNullOrWhiteSpace(node.falseNodeId))
                    result.Errors.Add($"조건 분기에 기본 경로가 없습니다. {location}");
                if (node.conditionType == "ChoiceRecorded" && !choiceIds.Contains(node.conditionKey))
                    result.Errors.Add($"선택 기록 ID 누락: {location} → {node.conditionKey}");
                if (node.conditionType == "MissionStatus" &&
                    (string.IsNullOrWhiteSpace(node.conditionKey) || !StoryFlow.MissionStatuses.Contains(node.conditionValue)))
                    result.Errors.Add($"미션 조건에는 미션 ID와 등록된 상태가 필요합니다. {location}");
                break;
            case "Action":
                if (!StoryFlow.Actions.Contains(node.actionType))
                    result.Errors.Add($"등록되지 않은 Action Type: {location} → {node.actionType}");
                if ((node.actionType == "GameEvent" || node.actionType == "SetMissionStatus") &&
                    string.IsNullOrWhiteSpace(node.actionKey))
                    result.Errors.Add($"미션/이벤트 ID가 비어 있습니다. {location}");
                if (node.actionType == "SetMissionStatus" && !StoryFlow.MissionStatuses.Contains(node.actionValue))
                    result.Errors.Add($"등록되지 않은 미션 상태: {location} → {node.actionValue}");
                break;
            case "End":
                if (!StoryFlow.EndModes.Contains(StoryFlow.EndMode(node)))
                    result.Errors.Add($"등록되지 않은 종료 방식: {location} → {node.endMode}");
                break;
            case "Jump":
                break;
            default:
                result.Errors.Add($"등록되지 않은 노드 유형: {location} → {node.type}");
                break;
        }
    }

    private static void CheckText(string id, string location, HashSet<string> textIds, StoryValidationResult result)
    {
        if (!textIds.Contains(id))
            result.Errors.Add($"대사 참조 누락: {location} → {id}");
    }

    private static void CheckImage(string guid, string location, StoryValidationResult result, bool required = false)
    {
        if (string.IsNullOrEmpty(guid) && !required)
            return;
        string path = string.IsNullOrEmpty(guid) ? "" : AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path) || AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
            result.Errors.Add($"이미지 참조 누락: {location} → {guid}");
    }

    private static HashSet<string> CheckIds<T>(IEnumerable<T> entries, Func<T, string> readId, string category,
        StoryValidationResult result, StringComparer comparer = null)
    {
        var ids = new HashSet<string>(comparer ?? StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            string id = readId(entry);
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
                result.Errors.Add($"{category} ID가 비어 있거나 앞뒤 공백이 있습니다. {id}");
            else if (!ids.Add(id))
                result.Errors.Add($"중복 {category} ID: {id}");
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
