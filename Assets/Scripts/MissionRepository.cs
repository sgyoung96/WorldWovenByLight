using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static class MissionRepository
{
    private const string DroppedLightFragmentCountKey = "inventory.lightFragments.enemyDrops";

    internal static event Action<string> ProgressSaved;
    internal static event Action<int> LightFragmentRewardGranted;

    internal static long TotalLightFragments
    {
        get
        {
            long total = PlayerPrefs.GetInt(DroppedLightFragmentCountKey);
            foreach (var mission in MissionCatalog.All)
            {
                total += PlayerPrefs.GetInt(RewardKey(mission.id));
                if (!mission.collectLightFragments || mission.inspectionObjectives == null)
                    continue;

                foreach (var objective in mission.inspectionObjectives)
                {
                    if (objective != null && HasCollectedLightFragment(mission.id, objective.id))
                        total++;
                }
            }

            return total;
        }
    }

    internal static bool HasOpenedPage(string missionId, string pageId) =>
        !string.IsNullOrWhiteSpace(pageId) && PlayerPrefs.HasKey(PageKey(missionId, pageId));

    internal static bool HasCollectedLightFragment(string missionId, string inspectionId) =>
        PlayerPrefs.HasKey(LightFragmentKey(missionId, inspectionId));

    internal static bool TryCollectLightFragment(string missionId, string inspectionId)
    {
        if (HasCollectedLightFragment(missionId, inspectionId))
            return false;

        PlayerPrefs.SetInt(LightFragmentKey(missionId, inspectionId), 1);
        PlayerPrefs.Save();
        return true;
    }

    internal static void CollectDroppedLightFragment()
    {
        int collected = PlayerPrefs.GetInt(DroppedLightFragmentCountKey);
        PlayerPrefs.SetInt(DroppedLightFragmentCountKey, collected + 1);
        PlayerPrefs.Save();
    }

    internal static bool RecordInspectionPages(string missionId, IReadOnlyList<string> requiredPageIds,
        params string[] openedPageIds)
    {
        bool changed = !IsAccepted(missionId);
        if (changed)
            PlayerPrefs.SetInt(AcceptanceKey(missionId), 1);

        foreach (string pageId in openedPageIds)
            changed |= MarkPageOpened(missionId, pageId);

        if (!IsCompleted(missionId) && requiredPageIds.Count > 0 &&
            requiredPageIds.All(pageId => HasOpenedPage(missionId, pageId)))
        {
            return TryMarkCompleted(missionId);
        }

        if (changed)
            SaveProgress(missionId);
        return changed;
    }

    private static string DialogueNodeKey(string missionId) => $"mission.{missionId}.dialogueNode";

    internal static bool HasDialogueMission(string missionId) => PlayerPrefs.HasKey(DialogueNodeKey(missionId));

    internal static bool IsAccepted(string missionId) =>
        PlayerPrefs.HasKey(AcceptanceKey(missionId)) || PlayerPrefs.HasKey(IntroKey(missionId)) ||
        HasDialogueMission(missionId) || IsCompleted(missionId);

    internal static void BeginDialogueMission(string missionId)
    {
        if (HasDialogueMission(missionId) || IsCompleted(missionId))
            return;

        PlayerPrefs.SetString(DialogueNodeKey(missionId), string.Empty);
        SaveProgress(missionId);
    }

    internal static string ReadDialogueNode(string missionId) => PlayerPrefs.GetString(DialogueNodeKey(missionId));

    internal static void SaveDialogueNode(string missionId, string nodeId)
    {
        PlayerPrefs.SetString(DialogueNodeKey(missionId), nodeId);
        PlayerPrefs.Save();
    }

    internal static bool IsCompleted(string missionId) => PlayerPrefs.HasKey(CompletionKey(missionId));

    internal static bool TryMarkCompleted(string missionId)
    {
        if (string.IsNullOrWhiteSpace(missionId) || IsCompleted(missionId))
            return false;

        PlayerPrefs.SetInt(CompletionKey(missionId), 1);
        int reward = MissionCatalog.TryGet(missionId, out var mission) ? StoreLightFragmentReward(mission) : 0;
        SaveProgress(missionId);
        if (reward > 0)
            LightFragmentRewardGranted?.Invoke(reward);
        return true;
    }

    internal static void RestoreCompletionRewards()
    {
        bool changed = false;
        foreach (var mission in MissionCatalog.All)
        {
            if (mission.lightFragmentReward > 0 && IsCompleted(mission.id))
                changed |= StoreLightFragmentReward(mission) > 0;
        }

        if (changed)
            PlayerPrefs.Save();
    }

    private static int StoreLightFragmentReward(MissionCatalog.Definition mission)
    {
        string key = RewardKey(mission.id);
        if (mission.lightFragmentReward <= 0 || PlayerPrefs.HasKey(key))
            return 0;

        PlayerPrefs.SetInt(key, mission.lightFragmentReward);
        return mission.lightFragmentReward;
    }

    private static bool MarkPageOpened(string missionId, string pageId)
    {
        if (string.IsNullOrWhiteSpace(missionId) || string.IsNullOrWhiteSpace(pageId) || HasOpenedPage(missionId, pageId))
            return false;

        PlayerPrefs.SetInt(PageKey(missionId, pageId), 1);
        return true;
    }

    private static void SaveProgress(string missionId)
    {
        PlayerPrefs.Save();
        ProgressSaved?.Invoke(missionId);
    }

    internal static void ResetAllGameData()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
    }

    internal static bool TryMarkIntroSeen(string missionId)
    {
        string key = IntroKey(missionId);
        if (PlayerPrefs.HasKey(key))
            return false;

        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        return true;
    }

    private static string PageKey(string missionId, string pageId) => $"mission.{missionId}.opened.{pageId}";
    private static string LightFragmentKey(string missionId, string inspectionId) =>
        $"mission.{missionId}.lightFragment.{inspectionId}";
    private static string RewardKey(string missionId) => $"mission.{missionId}.lightFragmentReward";
    private static string IntroKey(string missionId) => $"mission.{missionId}.introSeen";
    private static string AcceptanceKey(string missionId) => $"mission.{missionId}.accepted";
    private static string CompletionKey(string missionId) => $"mission.{missionId}.completed";
}
