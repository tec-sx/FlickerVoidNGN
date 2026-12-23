using Straylight.Editor.Core.Architect;

namespace Straylight.Editor.Viewports;

/// <summary>One line of an elevator's stops: a storey it stops at or passes.</summary>
public sealed class ElevatorStopRow
{
    private readonly ArchitectMode _mode;
    private readonly int _index;

    public ElevatorStopRow(ArchitectMode mode, int index, string name)
    {
        _mode = mode;
        _index = index;
        Name = name;
    }

    public string Name { get; }

    public bool Stops
    {
        get { return _mode.SelectedElevator is not null && _mode.StopsAt(_mode.SelectedElevator, _index); }
        set { _mode.SetStop(_index, value); }
    }
}
