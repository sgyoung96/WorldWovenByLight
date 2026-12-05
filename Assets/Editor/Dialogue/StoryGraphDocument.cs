using System;
using System.Collections.Generic;
using System.IO;

[Serializable]
internal sealed class StoryGraphDocument
{
    public string path;
    public string source;
    public bool dirty;
    public StoryDialogueGraph graph;
    public List<StoryNodePosition> positions;
    public bool layoutDirty;
    public bool layoutLoaded;

    public string Id => path.Substring(StoryDialogueFiles.GraphsAssetPath.Length + 1,
        path.Length - StoryDialogueFiles.GraphsAssetPath.Length - 1 - Path.GetExtension(path).Length);
}

[Serializable]
internal sealed class StoryNodePosition
{
    public string id;
    public float x;
    public float y;
}
