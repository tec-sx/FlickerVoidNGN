using System.Collections.Generic;

using Straylight.Editor.Inspector;

namespace Straylight.Editor.Shell;

/// <summary>A component of the chosen entity in the inspector: its name over its fields.</summary>
public sealed class ComponentCard
{
    public ComponentCard(string name, List<FieldItem> fields)
    {
        Name = name;
        Fields = fields;
    }

    public string Name { get; }

    public List<FieldItem> Fields { get; }
}
