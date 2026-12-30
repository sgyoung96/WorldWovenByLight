using System;
using System.Collections.Generic;
using UnityEngine;

internal static class MissionRepository
{
    internal static event Action<string> ProgressSaved;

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

    internal static bool RecordPageOpened(string missionId, string pageId)
    {
        if (!MarkPageOpened(missionId, pageId))
            return false;

        SaveProgress(missionId);
        return true;
    }

    internal static bool RecordPagesOpened(string missionId, IEnumerable<string> pageIds)
    {
        bool changed = false;
        foreach (string pageId in pageIds)
            changed |= MarkPageOpened(missionId, pageId);

        if (changed)
            SaveProgress(missionId);
        return changed;
    }

    private static string DialogueNodeKey(string missionId) => $"mission.{missionId}.dialogueNode";

    internal static bool HasDialogueMission(string missionId) => PlayerPrefs.HasKey(DialogueNodeKey(missionId));

    internal static void BeginDialogueMission(string missionId)
    {
        if (!HasDialogueMission(missionId) && !IsCompleted(missionId))
            SaveDialogueNode(missionId, string.Empty);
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
        SaveProgress(missionId);
        return true;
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
        string key = $"mission.{missionId}.introSeen";
        if (PlayerPrefs.HasKey(key))
            return false;

        PlayerPrefs.SetInt(key, 1);
        PlayerPrefs.Save();
        return true;
    }

    private static string PageKey(string missionId, string pageId) => $"mission.{missionId}.opened.{pageId}";
    private static string LightFragmentKey(string missionId, string inspectionId) =>
        $"mission.{missionId}.lightFragment.{inspectionId}";
    private static string CompletionKey(string missionId) => $"mission.{missionId}.completed";
}
