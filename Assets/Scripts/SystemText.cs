using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public static class SystemText
{
    private const string ResourceName = "SystemText";
    private static readonly HashSet<string> ReportedKeys = new HashSet<string>(StringComparer.Ordinal);
    private static Dictionary<string, string> entries;

    public static string Get(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;

        entries ??= Load();
        if (entries.TryGetValue(key, out string value))
            return value;

        return ReportMissing(key, "Missing system text key");
    }

    public static string Format(string key, params object[] arguments)
    {
        string template = Get(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, arguments);
        }
        catch (FormatException)
        {
            return ReportMissing(key, "Invalid system text template");
        }
    }

#if UNITY_EDITOR
    public static void Invalidate()
    {
        entries = null;
        ReportedKeys.Clear();
    }
#endif

    private static Dictionary<string, string> Load()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var asset = Resources.Load<TextAsset>(ResourceName);
        if (asset == null)
        {
            Debug.LogError("Cannot load Resources/SystemText.json.");
            return result;
        }

        try
        {
            var table = JsonUtility.FromJson<TextTable>(asset.text);
            if (table?.texts == null)
            {
                Debug.LogError("SystemText.json requires a texts array.", asset);
                return result;
            }

            foreach (var entry in table.texts)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.id) || entry.text == null)
                    Debug.LogError("SystemText.json contains an entry without an ID or text.", asset);
                else if (!result.TryAdd(entry.id, entry.text))
                    Debug.LogError($"SystemText.json contains a duplicate ID: {entry.id}", asset);
            }
        }
        catch (ArgumentException error)
        {
            Debug.LogError($"SystemText.json could not be parsed: {error.Message}", asset);
        }

        return result;
    }

    private static string ReportMissing(string key, string reason)
    {
        if (ReportedKeys.Add(key))
            Debug.LogWarning($"{reason}: {key}");
        return $"[{key}]";
    }

    [Serializable]
    private sealed class TextTable
    {
        public TextEntry[] texts;
    }

    [Serializable]
    private sealed class TextEntry
    {
        public string id;
        public string text;
    }
}
