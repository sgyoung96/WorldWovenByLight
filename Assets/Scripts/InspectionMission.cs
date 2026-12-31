using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class InspectionMission : MonoBehaviour
{
    [SerializeField] private string missionId;

    private MissionCatalog.Definition definition;
    private string[] requiredPageIds = Array.Empty<string>();
    private PrismProximity[] objectives = Array.Empty<PrismProximity>();

    internal string Id => missionId;
    internal MissionCatalog.Definition Definition => definition;
    public string Title => definition?.title ?? string.Empty;
    public string Description => definition?.description ?? string.Empty;
    public int ObjectiveCount => objectives.Length;
    internal bool IsComplete => definition != null && MissionRepository.IsCompleted(missionId);

    public PrismProximity GetObjective(int index) => objectives[index];

    internal bool TryInitialize()
    {
        if (!MissionCatalog.TryGet(missionId, out var mission))
        {
            Debug.LogError($"Mission '{missionId}' is missing from Missions.json.", this);
            return false;
        }

        var targets = mission.inspectionObjectives;
        if (targets == null || targets.Length == 0)
        {
            Debug.LogError($"Mission '{missionId}' needs at least one inspection objective.", this);
            return false;
        }

        var scenePrisms = gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<PrismProximity>(true)).ToArray();
        var configuredObjectives = new PrismProximity[targets.Length];
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < targets.Length; index++)
        {
            var target = targets[index];
            string targetId = target?.id;
            if (string.IsNullOrWhiteSpace(targetId) || !seenIds.Add(targetId))
            {
                Debug.LogError($"Mission '{missionId}' has a blank or repeated inspection objective: '{targetId}'.", this);
                return false;
            }

            if (target.pageIds == null || target.pageIds.Length == 0 ||
                Array.Exists(target.pageIds, string.IsNullOrWhiteSpace))
            {
                Debug.LogError($"Inspection objective '{targetId}' in mission '{missionId}' needs valid page IDs.", this);
                return false;
            }

            var matches = Array.FindAll(scenePrisms, prism => prism.InspectionId == targetId);
            if (matches.Length != 1)
            {
                Debug.LogError($"Mission '{missionId}' needs one inspection object for '{targetId}', found {matches.Length}.", this);
                return false;
            }

            configuredObjectives[index] = matches[0];
        }

        definition = mission;
        objectives = configuredObjectives;
        for (int index = 0; index < objectives.Length; index++)
            objectives[index].ConfigureInspectionPages(targets[index].pageIds);

        requiredPageIds = targets.SelectMany(target => target.pageIds).ToArray();
        MissionRepository.RecordInspectionPages(missionId, requiredPageIds);
        if (definition.collectLightFragments)
        {
            foreach (PrismProximity objective in objectives)
            {
                if (MissionRepository.HasCollectedLightFragment(missionId, objective.InspectionId))
                    objective.HideLightFragment();
            }
        }

        return true;
    }

    internal bool TryCollectLightFragment(PrismProximity prism)
    {
        if (definition?.collectLightFragments != true || Array.IndexOf(objectives, prism) < 0 ||
            !MissionRepository.TryCollectLightFragment(missionId, prism.InspectionId))
            return false;

        prism.HideLightFragment();
        return true;
    }

    public bool RecordPageOpened(PrismProximity prism, int page)
    {
        if (Array.IndexOf(objectives, prism) < 0)
            return false;

        return MissionRepository.RecordInspectionPages(missionId, requiredPageIds, prism.GetInspectionPageKey(page));
    }

    internal bool TryComplete() => MissionRepository.RecordInspectionPages(missionId, requiredPageIds, requiredPageIds);

    public int GetOpenedPageCount(PrismProximity prism)
    {
        int count = 0;
        for (int page = 0; page < prism.InspectionPageCount; page++)
        {
            if (MissionRepository.HasOpenedPage(missionId, prism.GetInspectionPageKey(page)))
                count++;
        }

        return count;
    }
}
