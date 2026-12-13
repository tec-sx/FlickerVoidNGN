using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Characters;

/// <summary>Builds character files over files held in memory by their path, as JSON written by hand.</summary>
internal sealed class CharacterFilesTestsBuilder
{
    private readonly Dictionary<string, string> _files = new(StringComparer.Ordinal);

    public CharacterFilesTestsBuilder WithFile(string path, string json)
    {
        _files[path] = json;
        return this;
    }

    public CharacterFiles Build()
    {
        return new CharacterFiles(Read);
    }

    private JsonObject? Read(string path)
    {
        if (!_files.TryGetValue(path, out string? json))
        {
            return null;
        }

        JsonNode? node = JsonNode.Parse(json);
        return node?.AsObject();
    }
}
