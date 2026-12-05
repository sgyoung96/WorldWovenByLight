using System;
using System.Collections.Generic;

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
        Log.Add($"선택: {choice.id}");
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
                Fail($"노드를 찾을 수 없습니다. {graphId} / {nodeId}");
                return;
            }

            if (node.type == "End")
            {
                Status = State.outcome = StoryFlow.EndMode(node);
                Log.Add($"종료: {Status}");
                return;
            }
            if (node.type == "Dialogue" || node.type == "Narration" || node.type == "Choice")
                return;

            string missionState = string.Join("|", State.missions.ConvertAll(item => item.id + "=" + item.value));
            if (!autoVisits.Add((graphId, nodeId, State.hp, State.exp, missionState)))
            {
                Fail($"상태가 변하지 않는 자동 순환입니다. {graphId} / {nodeId}");
                return;
            }

            switch (node.type)
            {
                case "Condition":
                    bool? result = Evaluate(node);
                    if (!result.HasValue)
                    {
                        Fail($"등록되지 않은 조건입니다. {node.conditionType}");
                        return;
                    }
                    Log.Add($"조건 {node.id}: {(result.Value ? "참" : "기본 경로")}");
                    nodeId = result.Value ? node.trueNodeId : node.falseNodeId;
                    break;
                case "Action":
                    if (!Apply(node))
                    {
                        Fail($"액션을 실행할 수 없습니다. {node.actionType} ({node.id})");
                        return;
                    }
                    nodeId = node.nextNodeId;
                    break;
                case "Jump":
                    (graphId, nodeId) = StoryFlow.JumpTarget(graphId, node);
                    break;
                default:
                    Fail($"등록되지 않은 노드 유형입니다. {node.type}");
                    return;
            }
        }
        Fail("하나의 진행에서 자동 노드를 256개 초과했습니다.");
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
                Log.Add($"HP {node.actionAmount:+0;-0;0} → {State.hp}");
                return true;
            case "ChangeExp":
                State.exp = (int)Math.Min(int.MaxValue, Math.Max(0L, (long)State.exp + node.actionAmount));
                Log.Add($"EXP {node.actionAmount:+0;-0;0} → {State.exp}");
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
                Log.Add($"미션 {mission.id}: {mission.value}");
                return true;
            case "GameEvent":
                if (string.IsNullOrWhiteSpace(node.actionKey))
                    return false;
                Log.Add($"게임 이벤트: {node.actionKey}");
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
