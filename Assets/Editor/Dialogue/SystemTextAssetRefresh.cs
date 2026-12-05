using System;
using UnityEditor;
using UnityEngine;

internal sealed class SystemTextAssetRefresh : AssetPostprocessor
{
    private const string AssetPath = "Assets/Resources/SystemText.json";

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (!ContainsTable(imported) && !ContainsTable(deleted) && !ContainsTable(moved) && !ContainsTable(movedFrom))
            return;

        SystemText.Invalidate();
        foreach (var window in Resources.FindObjectsOfTypeAll<StoryEditorWindow>())
            window.RefreshSystemText();
    }

    private static bool ContainsTable(string[] paths) =>
        Array.Exists(paths, path => string.Equals(path, AssetPath, StringComparison.Ordinal));
}
