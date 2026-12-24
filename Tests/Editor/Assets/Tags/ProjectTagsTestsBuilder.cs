using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Editor.Assets.Tags;
using Straylight.Editor.Core.Tags;
using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Tests.Tags;

/// <summary>A content folder of a scene whose trigger areas hold tags, and the project's tags over it.</summary>
internal sealed class ProjectTagsTestsBuilder : IDisposable
{
    public const string TagsFile = "Config/Town.sltags";

    public const string Scene = """
        { "entities": [
          { "id": "0000000000000001", "name": "Inn Room", "trigger": { "requiredTags": ["Character.Fox", "Music.Drums"] } },
          { "id": "0000000000000002", "name": "Cellar", "trigger": { "requiredTags": ["Music.Drums.Cellar"] } }
        ] }
        """;

    private readonly string _root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly string _folder;
    private string? _busy;

    public ProjectTagsTestsBuilder()
    {
        _folder = Path.Combine(_root, "Built");
        Directory.CreateDirectory(_folder);
        string source = Path.Combine(_root, "Source");
        string[] manifest = new string[]
        {
            "folder=" + source + "|",
            "folder=" + Path.Combine(_root, "Handling") + "|Kits/Handling",
            "engine=" + _root + "|Engine",
            "engine=" + _root + "|Extensions/Props",
        };
        WithFile(ContentBuildManifest.FileName, string.Join('\n', manifest));
        WithFile("Main.slscene", Scene);
        WithFile("Engine/Skip.slscene", Scene);
        WithFile("Extensions/Props/Skip.slscene", Scene);
    }

    public TagCatalog Catalog { get; } = new TagCatalog();

    public List<string> Rewritten { get; } = new List<string>();

    public ProjectTagsTestsBuilder WithFile(string path, string text)
    {
        string fullPath = Path.Combine(_folder, path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllText(fullPath, text);
        return this;
    }

    /// <summary>Makes the project say it can't rewrite files now, as with unsaved work.</summary>
    public ProjectTagsTestsBuilder Busy(string why)
    {
        _busy = why;
        return this;
    }

    public ProjectTags Build()
    {
        ContentManager manager = new ContentManager(_folder);
        UnsavedContent content = new UnsavedContent(manager);
        ProjectTags tags = new ProjectTags(content, TagsFile, GetBusy);
        tags.Rewritten += HandleRewritten;
        tags.Load(Catalog);
        return tags;
    }

    public string ReadFile(string path)
    {
        string fullPath = Path.Combine(_folder, path);
        return File.ReadAllText(fullPath);
    }

    public bool HasFile(string path)
    {
        string fullPath = Path.Combine(_folder, path);
        return File.Exists(fullPath);
    }

    public void Dispose()
    {
        Directory.Delete(_root, true);
    }

    private string? GetBusy()
    {
        return _busy;
    }

    private void HandleRewritten(IReadOnlyList<string> paths)
    {
        Rewritten.AddRange(paths);
    }
}
