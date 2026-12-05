using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal sealed class StoryDialogueFiles
{
    internal const string TextsAssetPath = "Assets/Story/DialogueTexts.json";
    private readonly string projectRoot;

    internal StoryDialogueFiles(string projectRoot)
    {
        this.projectRoot = projectRoot;
    }

    internal DialogueTextTable LoadTexts(out string source)
    {
        source = File.ReadAllText(Path.Combine(projectRoot, TextsAssetPath));
        return ParseTexts(source);
    }

    internal StoryDialogueReferences LoadReferences()
    {
        string storyPath = Path.Combine(projectRoot, "Assets", "Story");
        var characters = ReadObject(File.ReadAllText(Path.Combine(storyPath, "Characters.json")));
        var result = new StoryDialogueReferences();
        foreach (var character in ReadObjects(characters, "characters"))
        {
            string id = ReadString(character, "id");
            if (string.IsNullOrWhiteSpace(id) || !result.CharacterNames.TryAdd(id, ReadString(character, "name")))
                throw new InvalidDataException(SystemText.Format("editor.files.invalidCharacterId", id));
        }

        string graphPath = Path.Combine(storyPath, "DialogueGraphs");
        foreach (string file in Directory.GetFiles(graphPath, "*.json", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            try
            {
                ReadGraph(ReadObject(File.ReadAllText(file)), result, Path.GetFileName(file));
            }
            catch (Exception error) when (error is JsonException || error is InvalidDataException)
            {
                throw new InvalidDataException(SystemText.Format("editor.files.fileError", file, error.Message), error);
            }
        }

        return result;
    }

    internal const string CharactersAssetPath = "Assets/Story/Characters.json";
    internal const string GraphsAssetPath = "Assets/Story/DialogueGraphs";

    internal StoryCharacterTable LoadCharacters(out string source)
    {
        source = File.ReadAllText(Path.Combine(projectRoot, CharactersAssetPath));
        var root = ReadObject(source);
        foreach (var character in ReadObjects(root, "characters"))
        {
            if (character["expressions"] != null)
                ReadObjects(character, "expressions").ToArray();
        }

        return root.ToObject<StoryCharacterTable>(CreateDataReader());
    }

    internal List<StoryGraphDocument> LoadGraphs()
    {
        return Directory.GetFiles(Path.Combine(projectRoot, GraphsAssetPath), "*.json", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.Ordinal)
            .Select(path =>
            {
                string source = File.ReadAllText(path);
                string assetPath = Path.GetRelativePath(projectRoot, path).Replace(Path.DirectorySeparatorChar, '/');
                try
                {
                    var root = ReadObject(source);
                    foreach (var node in ReadObjects(root, "nodes"))
                    {
                        if (node["choices"] != null)
                            ReadObjects(node, "choices").ToArray();
                    }

                    return new StoryGraphDocument
                    {
                        path = assetPath, source = source, graph = root.ToObject<StoryDialogueGraph>(CreateDataReader())
                    };
                }
                catch (Exception error) when (error is JsonException || error is InvalidDataException)
                {
                    throw new InvalidDataException(SystemText.Format("editor.files.fileError", assetPath, error.Message), error);
                }
            }).ToList();
    }

    internal void VerifyStorySources(string texts, string characters, List<StoryGraphDocument> graphs)
    {
        Verify(TextsAssetPath, texts);
        Verify(CharactersAssetPath, characters);
        foreach (var graph in graphs)
            Verify(graph.path, graph.source);

        var known = new HashSet<string>(graphs.Select(graph => graph.path), StringComparer.Ordinal);
        var found = Directory.GetFiles(Path.Combine(projectRoot, GraphsAssetPath), "*.json", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(projectRoot, path).Replace(Path.DirectorySeparatorChar, '/'));
        if (found.Any(path => !known.Contains(path)))
            throw new InvalidDataException(SystemText.Get("editor.files.graphsAdded"));
    }

    private void Verify(string assetPath, string expected)
    {
        string path = Path.Combine(projectRoot, assetPath);
        string actual = File.Exists(path) ? File.ReadAllText(path) : null;
        if (actual != (string.IsNullOrEmpty(expected) ? null : expected))
            throw new InvalidDataException(SystemText.Format("editor.files.externallyChanged", assetPath));
    }

    internal void SaveStory(DialogueTextTable texts, ref string textSource, bool textsDirty,
        StoryCharacterTable characters, ref string characterSource, bool charactersDirty, List<StoryGraphDocument> graphs)
    {
        VerifyStorySources(textSource, characterSource, graphs);
        var updates = new List<(string path, string previous, string next)>();
        if (textsDirty)
        {
            string updated = FormatData(texts);
            Validate(ParseTexts(updated), BuildReferences(characters, graphs));
            updates.Add((TextsAssetPath, textSource, updated));
        }
        if (charactersDirty)
            updates.Add((CharactersAssetPath, characterSource, FormatData(characters)));
        updates.AddRange(graphs.Where(graph => graph.dirty).Select(graph => (graph.path, graph.source, FormatData(graph.graph))));

        var written = new Stack<(string path, string previous, string next, string backup)>();
        try
        {
            foreach (var update in updates)
            {
                SaveJson(update.path, update.next, update.previous, out string backup);
                written.Push((update.path, update.previous, update.next, backup));
            }
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException)
        {
            var failed = new List<string>();
            while (written.Count > 0)
            {
                var update = written.Pop();
                try
                {
                    Verify(update.path, update.next);
                    string destination = Path.Combine(projectRoot, update.path);
                    if (update.backup == null)
                        File.Delete(destination);
                    else
                        File.Replace(update.backup, destination, null);
                }
                catch (Exception restoreError) when (restoreError is IOException || restoreError is UnauthorizedAccessException ||
                                                       restoreError is InvalidDataException)
                {
                    failed.Add(update.backup ?? update.path);
                }
            }

            if (failed.Count > 0)
                throw new InvalidDataException(SystemText.Format("editor.files.rollbackFailed", error.Message, string.Join(", ", failed)), error);
            throw;
        }

        foreach (var update in updates)
        {
            if (update.path == TextsAssetPath)
                textSource = update.next;
            else if (update.path == CharactersAssetPath)
                characterSource = update.next;
            else
                graphs.Find(document => document.path == update.path).source = update.next;
        }
    }

    private static string FormatData(object value)
    {
        string json = JsonConvert.SerializeObject(value, Formatting.Indented,
            new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }) + "\n";
        ReadObject(json);
        return json;
    }

    private static JsonSerializer CreateDataReader() =>
        JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });

    internal List<StoryNodePosition> LoadLayout(string graphId)
    {
        string path = Path.Combine(projectRoot, LayoutPath(graphId));
        if (!File.Exists(path))
            return new List<StoryNodePosition>();
        return ReadObject(File.ReadAllText(path))["positions"]?.ToObject<List<StoryNodePosition>>() ??
               new List<StoryNodePosition>();
    }

    internal void SaveLayout(string graphId, List<StoryNodePosition> positions)
    {
        string path = LayoutPath(graphId);
        string fullPath = Path.Combine(projectRoot, path);
        SaveJson(path, FormatData(new { positions }), File.Exists(fullPath) ? File.ReadAllText(fullPath) : null, out _);
    }

    private static string LayoutPath(string graphId) => $"UserSettings/StoryGraphLayouts/{graphId}.json";

    internal static StoryDialogueReferences BuildReferences(StoryCharacterTable characters, IEnumerable<StoryGraphDocument> graphs)
    {
        var result = new StoryDialogueReferences();
        foreach (var character in characters.characters)
            result.CharacterNames.TryAdd(character.id ?? "", character.name ?? "");

        var serializer = JsonSerializer.Create(new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
        foreach (var document in graphs)
            ReadGraph(JObject.FromObject(document.graph, serializer), result, document.Id);
        return result;
    }

    private string SaveJson(string assetPath, string updated, string expectedSource, out string backupPath)
    {
        string destination = Path.Combine(projectRoot, assetPath);
        string tempPath = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string backupDirectory = Path.Combine(projectRoot, "UserSettings", "StoryBackups");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        backupPath = null;

        try
        {
            File.WriteAllText(tempPath, updated, new UTF8Encoding(false));
            if (string.IsNullOrEmpty(expectedSource))
            {
                File.Move(tempPath, destination);
                return updated;
            }

            if (!File.Exists(destination) || File.ReadAllText(destination) != expectedSource)
                throw new InvalidDataException(SystemText.Format("editor.files.externallyChanged", assetPath));

            Directory.CreateDirectory(backupDirectory);
            backupPath = Path.Combine(backupDirectory,
                $"{Path.GetFileNameWithoutExtension(assetPath)}-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}.json");
            File.Copy(destination, backupPath);
            File.Replace(tempPath, destination, null);
            return updated;
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    internal static void Validate(DialogueTextTable table, StoryDialogueReferences references)
    {
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < table.texts.Count; i++)
        {
            var entry = table.texts[i];
            if (string.IsNullOrWhiteSpace(entry.id) || entry.id != entry.id.Trim())
                errors.Add(SystemText.Format("editor.files.invalidTextId", i + 1));
            else if (!ids.Add(entry.id))
                errors.Add(SystemText.Format("editor.files.duplicateTextId", entry.id));

            if (string.IsNullOrWhiteSpace(entry.text))
                errors.Add(SystemText.Format("editor.files.blankText", i + 1, entry.id));
        }

        foreach (var reference in references.Items)
        {
            if (!ids.Contains(reference.TextId))
                errors.Add(SystemText.Format("editor.files.missingText", reference.TextId, reference.Location));
            if (reference.CharacterId.Length > 0 && !references.CharacterNames.ContainsKey(reference.CharacterId))
                errors.Add(SystemText.Format("editor.files.missingCharacter", reference.CharacterId, reference.Location));
        }

        if (errors.Count > 0)
            throw new InvalidDataException(string.Join("\n", errors.Distinct()));
    }

    private static DialogueTextTable ParseTexts(string source)
    {
        var root = ReadObject(source);
        if (root.Count != 1)
            throw new InvalidDataException(SystemText.Get("editor.files.textRoot"));

        var table = new DialogueTextTable();
        foreach (var entry in ReadObjects(root, "texts"))
        {
            if (entry.Count != 2)
                throw new InvalidDataException(SystemText.Get("editor.files.textEntry"));
            table.texts.Add(new DialogueTextEntry { id = ReadString(entry, "id"), text = ReadString(entry, "text") });
        }

        return table;
    }

    private static void ReadGraph(JObject graph, StoryDialogueReferences result, string fileName)
    {
        string chapterId = OptionalString(graph, "chapterId");
        result.Chapters.Add(chapterId);

        foreach (var node in ReadObjects(graph, "nodes"))
        {
            string nodeId = OptionalString(node, "id");
            string type = OptionalString(node, "type");
            string characterId = OptionalString(node, "characterId");
            string location = $"{chapterId} / {fileName} / {nodeId}";

            if (type == "Dialogue" || type == "Narration" ||
                (type == "Choice" && !string.IsNullOrEmpty(OptionalString(node, "textId"))))
                result.Items.Add(new StoryDialogueReference(
                    OptionalString(node, "textId"), chapterId, characterId, type, location));

            if (type != "Choice" || node["choices"] == null)
                continue;

            int option = 0;
            foreach (var choice in ReadObjects(node, "choices"))
            {
                result.Items.Add(new StoryDialogueReference(
                    OptionalString(choice, "textId"), chapterId, characterId, "Choice", $"{location} / {++option}"));
            }
        }
    }

    private static JObject ReadObject(string source)
    {
        using var reader = new JsonTextReader(new StringReader(source)) { DateParseHandling = DateParseHandling.None };
        var result = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (reader.Read())
            throw new InvalidDataException(SystemText.Get("editor.files.trailingJson"));
        return result;
    }

    private static IEnumerable<JObject> ReadObjects(JObject parent, string name)
    {
        if (!(parent[name] is JArray array))
            throw new InvalidDataException(SystemText.Format("editor.files.expectedArray", name));

        foreach (var item in array)
        {
            if (!(item is JObject element))
                throw new InvalidDataException(SystemText.Format("editor.files.expectedObject", name));
            yield return element;
        }
    }

    private static string OptionalString(JObject parent, string name) =>
        parent[name] == null ? "" : ReadString(parent, name);

    private static string ReadString(JObject parent, string name)
    {
        var value = parent[name];
        if (value?.Type != JTokenType.String)
            throw new InvalidDataException(SystemText.Format("editor.files.expectedString", name));
        return (string)value;
    }
}

internal sealed class StoryDialogueReferences
{
    internal readonly HashSet<string> Chapters = new HashSet<string>(StringComparer.Ordinal);
    internal readonly Dictionary<string, string> CharacterNames = new Dictionary<string, string>(StringComparer.Ordinal);
    internal readonly List<StoryDialogueReference> Items = new List<StoryDialogueReference>();
}

internal sealed class StoryDialogueReference
{
    internal readonly string TextId;
    internal readonly string ChapterId;
    internal readonly string CharacterId;
    internal readonly string Type;
    internal readonly string Location;

    internal StoryDialogueReference(string textId, string chapterId, string characterId, string type, string location)
    {
        TextId = textId;
        ChapterId = chapterId;
        CharacterId = characterId;
        Type = type;
        Location = location;
    }
}
