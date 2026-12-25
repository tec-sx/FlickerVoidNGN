using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets.Moods;

namespace Straylight.Editor.Assets.Tests.Moods;

/// <summary>Builds a mood document over Night.slmood in a temporary content folder, with the editor's unsaved content.</summary>
internal sealed class MoodDocumentTestsBuilder : IDisposable
{
    public const string Night = "Night.slmood";

    private readonly UnsavedContentTestsBuilder _files = new UnsavedContentTestsBuilder();

    public MoodDocumentTestsBuilder()
    {
        _files.WithFile(Night, "{ \"$schema\": \"../.schemas/mood.schema.json\", \"exposure\": 0.5 }");
        Content = _files.Build();
    }

    public UnsavedContent Content { get; }

    public MoodDocument Build()
    {
        return new MoodDocument(Content, Night);
    }

    /// <summary>The file as the editor holds it, unsaved edits included.</summary>
    public JsonObject Load()
    {
        byte[] contents = Content.Read(Night);
        JsonNode? root = JsonNode.Parse(contents);
        return root!.AsObject();
    }

    public string ReadFile()
    {
        return _files.ReadFile(Night);
    }

    public void Dispose()
    {
        _files.Dispose();
    }
}
