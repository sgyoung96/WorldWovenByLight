using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class DialogueTextTable
{
    public List<DialogueTextEntry> texts = new List<DialogueTextEntry>();
}

[Serializable]
public sealed class DialogueTextEntry
{
    public string id;
    public string text;
}

[Serializable]
public sealed class StoryCharacterTable
{
    public List<StoryCharacter> characters = new List<StoryCharacter>();
}

[Serializable]
public sealed class StoryCharacter
{
    public string id;
    public string name;
    public string defaultPosition;
    public string portraitGuid;
    public string bodyGuid;
    public string spiritGuid;
    public List<StoryPortrait> expressions;
}

[Serializable]
public sealed class StoryPortrait
{
    public string id;
    public string imageGuid;
}

[Serializable]
public sealed class StoryDialogueGraph
{
    public string chapterId;
    public string startNodeId;
    public List<StoryDialogueNode> nodes;

    public static bool TryReadLines(TextAsset textsAsset, string[] ids, out string[] lines)
    {
        lines = Array.Empty<string>();
        if (textsAsset == null || ids == null || ids.Length == 0)
            return false;

        try
        {
            var table = JsonUtility.FromJson<DialogueTextTable>(textsAsset.text);
            if (table?.texts == null)
                return false;

            var resolved = new string[ids.Length];
            for (int index = 0; index < ids.Length; index++)
            {
                string id = ids[index];
                var entry = table.texts.Find(item => item?.id == id);
                if (string.IsNullOrWhiteSpace(entry?.text))
                    return false;
                resolved[index] = entry.text;
            }

            lines = resolved;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static bool TryReadIntro(TextAsset textsAsset, TextAsset graphAsset, out string[] lines)
    {
        lines = Array.Empty<string>();
        if (textsAsset == null || graphAsset == null)
            return false;

        try
        {
            var table = JsonUtility.FromJson<DialogueTextTable>(textsAsset.text);
            var graph = JsonUtility.FromJson<StoryDialogueGraph>(graphAsset.text);
            if (table?.texts == null || graph?.nodes == null)
                return false;

            var result = new List<string>();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            string nodeId = graph.startNodeId;
            while (!string.IsNullOrEmpty(nodeId) && visited.Add(nodeId))
            {
                var node = graph.nodes.Find(item => item?.id == nodeId);
                if (node?.type == "End" && result.Count > 0)
                {
                    lines = result.ToArray();
                    return true;
                }

                if (node?.type != "Dialogue" && node?.type != "Narration")
                    return false;

                var entry = table.texts.Find(item => item?.id == node.textId);
                if (string.IsNullOrWhiteSpace(entry?.text))
                    return false;

                result.Add(entry.text);
                nodeId = node.nextNodeId;
            }
        }
        catch (ArgumentException)
        {
            return false;
        }

        return false;
    }
}

internal sealed class MissionDialogue
{
    private readonly StoryDialogueGraph graph;
    private readonly DialogueTextTable texts;
    private readonly StoryCharacterTable characters;

    internal string StartNodeId => graph.startNodeId;

    private MissionDialogue(StoryDialogueGraph graph, DialogueTextTable texts, StoryCharacterTable characters)
    {
        this.graph = graph;
        this.texts = texts;
        this.characters = characters;
    }

    internal static MissionDialogue Load(TextAsset graphAsset, TextAsset textAsset, TextAsset characterAsset)
    {
        if (!graphAsset)
            return null;

        if (!textAsset || !characterAsset)
        {
            Debug.LogWarning("Mission dialogue needs text and character data.", graphAsset);
            return null;
        }

        try
        {
            var graph = JsonUtility.FromJson<StoryDialogueGraph>(graphAsset.text);
            var texts = JsonUtility.FromJson<DialogueTextTable>(textAsset.text);
            var characters = JsonUtility.FromJson<StoryCharacterTable>(characterAsset.text);
            if (graph?.nodes != null && texts?.texts != null && characters?.characters != null)
                return new MissionDialogue(graph, texts, characters);
        }
        catch (ArgumentException error)
        {
            Debug.LogWarning(error.Message, graphAsset);
            return null;
        }

        Debug.LogWarning("Mission dialogue data is incomplete.", graphAsset);
        return null;
    }

    internal StoryDialogueNode FindNode(string id) =>
        string.IsNullOrEmpty(id) ? null : graph.nodes.Find(node => node?.id == id);

    internal string GetText(string id) =>
        texts.texts.Find(entry => entry?.id == id)?.text ?? string.Empty;

    internal string GetSpeaker(string id) => FindCharacter(id)?.name ?? string.Empty;

    internal bool ShouldShowPortrait(string id)
    {
        var character = FindCharacter(id);
        return character == null || !string.IsNullOrEmpty(character.portraitGuid);
    }

    private StoryCharacter FindCharacter(string id) =>
        characters.characters.Find(character => character != null && character.id == id);
}

[Serializable]
public sealed class StoryDialogueNode
{
    public string id;
    public string type;
    public string characterId;
    public string textId;
    public string nextNodeId;
    public List<StoryDialogueChoice> choices;
    public string conditionType;
    public string conditionKey;
    public string conditionValue;
    public int conditionAmount;
    public string trueNodeId;
    public string falseNodeId;
    public string actionType;
    public string actionKey;
    public string actionValue;
    public int actionAmount;
    public string targetGraph;
    public string endMode;
}

[Serializable]
public sealed class StoryDialogueChoice
{
    public string id;
    public string textId;
    public string nextNodeId;
}


[Serializable]
public sealed class PlayerSaveData
{
    public List<string> choices = new List<string>();
    public List<StoryProgressValue> missions = new List<StoryProgressValue>();
    public int hp = 100;
    public int exp;
    public string graphId;
    public string nodeId;
    public string outcome;
}

[Serializable]
public sealed class StoryProgressValue
{
    public string id;
    public string value;
}
