using System;
using System.Collections.Generic;
using UnityEngine;

internal static class MissionCatalog
{
    internal enum Category { Main, Sub }

    [Serializable]
    internal sealed class InspectionObjective
    {
        public string id;
        public string[] pageIds;
    }

    [Serializable]
    internal sealed class Definition
    {
        public string id;
        public string title;
        public string description;
        public int lightFragmentReward;
        public bool collectLightFragments;
        public bool repeatCombatOnReentry;
        public InspectionObjective[] inspectionObjectives;
        internal Category MissionCategory { get; set; }
        internal int Number { get; set; }
    }

    [Serializable]
    private sealed class Table
    {
        public Definition[] mainMissions;
        public Definition[] subMissions;
    }

    private static Dictionary<string, Definition> definitions;

    internal static IEnumerable<Definition> All => (definitions ??= Load()).Values;

    internal static string GetCategoryText(Category category) =>
        SystemText.Get(category == Category.Main ? "game.mission.main" : "game.mission.sub");

    internal static bool TryGet(string id, out Definition definition)
    {
        definitions ??= Load();
        return definitions.TryGetValue(id ?? string.Empty, out definition);
    }

    private static Dictionary<string, Definition> Load()
    {
        var result = new Dictionary<string, Definition>(StringComparer.Ordinal);
        var asset = Resources.Load<TextAsset>("Missions");
        if (asset == null)
        {
            Debug.LogError("Cannot load Resources/Missions.json.");
            return result;
        }

        try
        {
            var table = JsonUtility.FromJson<Table>(asset.text);
            AddMissions(result, table?.mainMissions, Category.Main, asset);
            AddMissions(result, table?.subMissions, Category.Sub, asset);
        }
        catch (ArgumentException error)
        {
            Debug.LogError($"Missions.json could not be parsed: {error.Message}", asset);
        }

        return result;
    }

    private static void AddMissions(Dictionary<string, Definition> result, Definition[] missions,
        Category category, TextAsset asset)
    {
        if (missions == null)
            return;

        for (int index = 0; index < missions.Length; index++)
        {
            Definition mission = missions[index];
            if (string.IsNullOrWhiteSpace(mission?.id) || string.IsNullOrWhiteSpace(mission.title))
            {
                Debug.LogError($"Missions.json contains a {category} mission without an ID or title.", asset);
                continue;
            }

            mission.MissionCategory = category;
            mission.Number = index + 1;
            if (!result.TryAdd(mission.id, mission))
                Debug.LogError($"Missions.json contains a duplicate mission ID: {mission.id}", asset);
        }
    }
}
