using System.Collections.Generic;

namespace Straylight.Editor.Core.Environments;

/// <summary>A heading of the Day dock's values, such as Sun or Fog, and the values under it.</summary>
public sealed class EnvironmentGroupViewModel
{
    public EnvironmentGroupViewModel(string name, IReadOnlyList<EnvironmentValueViewModel> values)
    {
        Name = name;
        Values = values;
    }

    public string Name { get; }

    public IReadOnlyList<EnvironmentValueViewModel> Values { get; }
}
