using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Interface.Input.Tests;

/// <summary>Reads maps as files give them, over one tag registry, and keeps what was told.</summary>
public sealed class InputMapTestsBuilder
{
    public TagRegistry Tags { get; } = new TagRegistry();

    public List<string> Problems { get; } = new List<string>();

    public InputMap Read(string json)
    {
        Problems.Clear();
        return InputMap.Read(json, "Controls.slinput", Tags, Problems);
    }

    public Tag Tag(string name)
    {
        return Tags.Get(name);
    }
}
