using System;
using System.Collections.Generic;
using System.Linq;

internal static class StoryFlow
{
    internal static readonly string[] NodeTypes = { "Dialogue", "Narration", "Choice", "Condition", "Action", "Jump", "End" };
    internal static readonly string[] Conditions = { "ChoiceRecorded", "MissionStatus", "HpAtLeast", "ExpAtLeast" };
    internal static readonly string[] Actions = { "ChangeHp", "ChangeExp", "SetMissionStatus", "GameEvent" };
    internal static readonly string[] MissionStatuses = { "Accepted", "Deferred", "Declined" };
    internal static readonly string[] EndModes = { "Complete", "Pause", "GameOver", "Ending", "StartCombat" };

    internal static string EndMode(StoryDialogueNode node) =>
        string.IsNullOrEmpty(node.endMode) ? "Complete" : node.endMode;

    internal static (string graphId, string nodeId) JumpTarget(string graphId, StoryDialogueNode node) =>
        (string.IsNullOrEmpty(node.targetGraph) ? graphId : node.targetGraph, node.nextNodeId);

    internal static IEnumerable<(string graphId, string nodeId)> Targets(string graphId, StoryDialogueNode node)
    {
        switch (node.type)
        {
            case "Choice":
                if (node.choices != null)
                {
                    foreach (var option in node.choices)
                        yield return (graphId, option.nextNodeId);
                }
                break;
            case "Condition":
                yield return (graphId, node.trueNodeId);
                yield return (graphId, node.falseNodeId);
                break;
            case "Jump":
                yield return JumpTarget(graphId, node);
                break;
            case "End":
                if (EndMode(node) == "Pause")
                    yield return (graphId, node.nextNodeId);
                break;
            default:
                yield return (graphId, node.nextNodeId);
                break;
        }
    }

    internal static StoryDialogueNode FindNode(IEnumerable<StoryGraphDocument> graphs, string graphId, string nodeId) =>
        string.IsNullOrEmpty(nodeId) ? null :
            graphs.FirstOrDefault(graph => graph.Id == graphId)?.graph.nodes.Find(node => node.id == nodeId);

    internal static bool IsAutomatic(StoryDialogueNode node) =>
        node.type == "Condition" || node.type == "Action" || node.type == "Jump";
}
