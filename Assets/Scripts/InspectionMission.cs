using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed class InspectionMission : MonoBehaviour
{
    [SerializeField] private string missionId;
    [SerializeField] private bool showIntroOnFirstEntry;

    private MissionCatalog.Definition definition;
    private PrismProximity[] objectives = Array.Empty<PrismProximity>();

    internal string Id => missionId;
    internal MissionCatalog.Definition Definition => definition;
    public string Title => definition?.title ?? string.Empty;
    public string Description => definition?.description ?? string.Empty;
    internal MissionCatalog.Category Category => definition.MissionCategory;
    public int ObjectiveCount => objectives.Length;
    internal bool IsComplete => objectives.Length > 0 &&
        objectives.All(objective => GetOpenedPageCount(objective) == objective.InspectionPageCount);

    public PrismProximity GetObjective(int index) => objectives[index];

    internal bool TryStartIntro() =>
        showIntroOnFirstEntry && MissionRepository.TryMarkIntroSeen(missionId);

    internal bool TryInitialize()
    {
        if (!MissionCatalog.TryGet(missionId, out var mission))
        {
            Debug.LogError($"Mission '{missionId}' is missing from Missions.json.", this);
            return false;
        }

        string[] targetIds = mission.inspectionObjectives;
        if (targetIds == null || targetIds.Length == 0)
        {
            Debug.LogError($"Mission '{missionId}' needs at least one inspection objective.", this);
            return false;
        }

        var scenePrisms = gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<PrismProximity>(true)).ToArray();
        var configuredObjectives = new PrismProximity[targetIds.Length];
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < targetIds.Length; index++)
        {
            string targetId = targetIds[index];
            if (string.IsNullOrWhiteSpace(targetId) || !seenIds.Add(targetId))
            {
                Debug.LogError($"Mission '{missionId}' has a blank or repeated inspection objective: '{targetId}'.", this);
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

        return MissionRepository.RecordPageOpened(missionId, prism.GetInspectionPageKey(page));
    }

    internal bool TryComplete() => MissionRepository.RecordPagesOpened(missionId, GetObjectivePageKeys());

    private IEnumerable<string> GetObjectivePageKeys()
    {
        foreach (PrismProximity objective in objectives)
        {
            for (int page = 0; page < objective.InspectionPageCount; page++)
                yield return objective.GetInspectionPageKey(page);
        }
    }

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
