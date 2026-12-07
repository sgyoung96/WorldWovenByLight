using System;
using UnityEngine;

internal static class MissionRepository
{
    internal static event Action<string> ProgressSaved;

    internal static bool HasOpenedPage(string missionId, string pageId) =>
        !string.IsNullOrWhiteSpace(pageId) && PlayerPrefs.HasKey(PageKey(missionId, pageId));

    internal static bool RecordPageOpened(string missionId, string pageId)
    {
        if (string.IsNullOrWhiteSpace(missionId) || string.IsNullOrWhiteSpace(pageId) || HasOpenedPage(missionId, pageId))
            return false;

        PlayerPrefs.SetInt(PageKey(missionId, pageId), 1);
        PlayerPrefs.Save();
        ProgressSaved?.Invoke(missionId);
        return true;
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
}
