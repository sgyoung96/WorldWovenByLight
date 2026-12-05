using System;
using System.Collections.Generic;
using System.Linq;

internal sealed class StoryPreviewSession
{
    private readonly List<StoryGraphDocument> graphs;

    internal PlayerSaveData State { get; } = new PlayerSaveData();
    internal List<string> Log { get; } = new List<string>();
    internal StoryDialogueNode Current => StoryFlow.FindNode(graphs, State.graphId, State.nodeId);
    internal string Status { get; private set; }

    internal StoryPreviewSession(List<StoryGraphDocument> graphs)
    {
        this.graphs = graphs;
    }

    internal void Start(string graph, string node)
    {
        Log.Clear();
        Status = null;
        State.outcome = null;
        MoveTo(graph, node);
    }

    internal void Continue()
    {
        var node = Current;
        if (node == null || (node.type != "Dialogue" && node.type != "Narration"))
            return;
        MoveTo(State.graphId, node.nextNodeId);
    }

    internal void Choose(StoryDialogueChoice choice)
    {
        if (Current?.type != "Choice" || Current.choices == null || !Current.choices.Contains(choice))
            return;

        if (!string.IsNullOrWhiteSpace(choice.id) && !State.choices.Contains(choice.id))
            State.choices.Add(choice.id);
        Log.Add(SystemText.Format("editor.preview.loggedChoice", choice.id));
        MoveTo(State.graphId, choice.nextNodeId);
    }

    internal void Resume()
    {
        if (Status != "Pause" || Current == null)
            return;
        Status = null;
        State.outcome = null;
        MoveTo(State.graphId, Current.nextNodeId);
    }

    private void MoveTo(string graphId, string nodeId)
    {
        var autoVisits = new HashSet<(string graphId, string nodeId, int hp, int exp, string missions)>();
        for (int steps = 0; steps < 256; steps++)
        {
            State.graphId = graphId;
            State.nodeId = nodeId;
            var node = Current;
            if (node == null)
            {
                Fail(SystemText.Format("editor.preview.nodeMissing", graphId, nodeId));
                return;
            }

            if (node.type == "End")
            {
                Status = State.outcome = StoryFlow.EndMode(node);
                Log.Add(SystemText.Format("editor.preview.loggedOutcome", StoryFlow.EndModes.Contains(Status) ? SystemText.Get($"editor.endMode.{Status}") : Status));
                return;
            }
            if (node.type == "Dialogue" || node.type == "Narration" || node.type == "Choice")
                return;

            string missionState = string.Join("|", State.missions.ConvertAll(item => item.id + "=" + item.value));
            if (!autoVisits.Add((graphId, nodeId, State.hp, State.exp, missionState)))
            {
                Fail(SystemText.Format("editor.preview.loop", graphId, nodeId));
                return;
            }

            switch (node.type)
            {
                case "Condition":
                    bool? result = Evaluate(node);
                    if (!result.HasValue)
                    {
                        Fail(SystemText.Format("editor.preview.missingCondition", node.conditionType));
                        return;
                    }
                    Log.Add(SystemText.Format("editor.preview.loggedCondition", node.id, (result.Value ? SystemText.Get("editor.preview.conditionTrue") : SystemText.Get("editor.graph.defaultBranch"))));
                    nodeId = result.Value ? node.trueNodeId : node.falseNodeId;
                    break;
                case "Action":
                    if (!Apply(node))
                    {
                        Fail(SystemText.Format("editor.preview.actionFailed", node.actionType, node.id));
                        return;
                    }
                    nodeId = node.nextNodeId;
                    break;
                case "Jump":
                    (graphId, nodeId) = StoryFlow.JumpTarget(graphId, node);
                    break;
                default:
                    Fail(SystemText.Format("editor.preview.unknownNode", node.type));
                    return;
            }
        }
        Fail(SystemText.Get("editor.preview.stepLimit"));
    }

    private bool? Evaluate(StoryDialogueNode node)
    {
        switch (node.conditionType)
        {
            case "ChoiceRecorded":
                return State.choices.Contains(node.conditionKey);
            case "MissionStatus":
                return State.missions.Exists(mission => mission.id == node.conditionKey && mission.value == node.conditionValue);
            case "HpAtLeast":
                return State.hp >= node.conditionAmount;
            case "ExpAtLeast":
                return State.exp >= node.conditionAmount;
            default:
                return null;
        }
    }

    private bool Apply(StoryDialogueNode node)
    {
        switch (node.actionType)
        {
            case "ChangeHp":
                State.hp = (int)Math.Min(int.MaxValue, Math.Max(0L, (long)State.hp + node.actionAmount));
                Log.Add(SystemText.Format("editor.preview.hpChange", node.actionAmount, State.hp));
                return true;
            case "ChangeExp":
                State.exp = (int)Math.Min(int.MaxValue, Math.Max(0L, (long)State.exp + node.actionAmount));
                Log.Add(SystemText.Format("editor.preview.expChange", node.actionAmount, State.exp));
                return true;
            case "SetMissionStatus":
                if (string.IsNullOrWhiteSpace(node.actionKey) || Array.IndexOf(StoryFlow.MissionStatuses, node.actionValue) < 0)
                    return false;
                var mission = State.missions.Find(item => item.id == node.actionKey);
                if (mission == null)
                {
                    mission = new StoryProgressValue { id = node.actionKey };
                    State.missions.Add(mission);
                }
                mission.value = node.actionValue;
                Log.Add(SystemText.Format("editor.preview.loggedMission", mission.id, SystemText.Get($"editor.missionStatus.{mission.value}")));
                return true;
            case "GameEvent":
                if (string.IsNullOrWhiteSpace(node.actionKey))
                    return false;
                Log.Add(SystemText.Format("editor.preview.loggedEvent", node.actionKey));
                return true;
            default:
                return false;
        }
    }

    private void Fail(string message)
    {
        Status = "Error";
        Log.Add(message);
    }
}
