using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Core.Tests.Viewports;

/// <summary>Builds the view settings over a mood's values by name, a file's or the default mood's, with the content files given to <see cref="WithFiles"/>.</summary>
internal sealed class ViewSettingsViewModelTestsBuilder
{
    private readonly List<string> _files = new List<string>();
    private bool _sparse;

    public JsonObject Mood { get; } = new JsonObject();

    public ViewSettingsViewModelTestsBuilder WithFiles(params string[] paths)
    {
        _files.AddRange(paths);
        return this;
    }

    public ViewSettingsViewModelTestsBuilder WithValue(string name, JsonNode value)
    {
        Mood[name] = value;
        return this;
    }

    /// <summary>The default mood, which keeps only the values that differ from the Engine's defaults.</summary>
    public ViewSettingsViewModelTestsBuilder AsDefaultMood()
    {
        _sparse = true;
        return this;
    }

    public ViewSettingsViewModel Build()
    {
        return new ViewSettingsViewModel(Mood, _sparse, Find);
    }

    private IReadOnlyList<string> Find(IReadOnlyList<string> extensions, string? dataType, string? kind)
    {
        List<string> found = new List<string>();
        foreach (string path in _files)
        {
            for (int i = 0; i < extensions.Count; i++)
            {
                if (path.EndsWith(extensions[i], StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(path);
                    break;
                }
            }
        }

        return found;
    }
}
