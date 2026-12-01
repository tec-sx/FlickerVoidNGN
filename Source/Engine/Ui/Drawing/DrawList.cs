namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>
/// What the interface draws, kept between frames: the quads in drawing order, and the placements they stand at. Placement 0 is the
/// window's pixels. A placement changed in place moves its quads without them being written again; quads are added again when the
/// content changes. Versions say what changed since a renderer last drew the list, and nothing is allocated unless an array grows.
/// </summary>
public sealed class DrawList
{
    private UiQuad[] _quads = new UiQuad[64];
    private UiPlacement[] _placements = new UiPlacement[16];
    private int _quadCount;
    private int _placementCount;

    public DrawList()
    {
        AddPlacement(UiPlacement.Identity);
    }

    public ReadOnlySpan<UiQuad> Quads => _quads.AsSpan(0, _quadCount);

    public ReadOnlySpan<UiPlacement> Placements => _placements.AsSpan(0, _placementCount);

    /// <summary>Goes up whenever a quad is added or the quads are cleared.</summary>
    public int QuadVersion { get; private set; }

    /// <summary>Goes up whenever a placement is added or changed.</summary>
    public int PlacementVersion { get; private set; }

    public int AddPlacement(in UiPlacement placement)
    {
        if (_placementCount == _placements.Length)
        {
            Array.Resize(ref _placements, _placements.Length * 2);
        }

        _placements[_placementCount] = placement;
        PlacementVersion++;
        return _placementCount++;
    }

    public UiPlacement GetPlacement(int index)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_placementCount, nameof(index));
        return _placements[index];
    }

    /// <summary>Changes a placement; an equal one changes nothing.</summary>
    public void SetPlacement(int index, in UiPlacement placement)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_placementCount, nameof(index));
        if (_placements[index] == placement)
        {
            return;
        }

        _placements[index] = placement;
        PlacementVersion++;
    }

    public void Add(in UiQuad quad)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)quad.Placement, (uint)_placementCount, nameof(quad));
        if (_quadCount == _quads.Length)
        {
            Array.Resize(ref _quads, _quads.Length * 2);
        }

        _quads[_quadCount++] = quad;
        QuadVersion++;
    }

    /// <summary>Removes every quad and keeps the placements.</summary>
    public void ClearQuads()
    {
        if (_quadCount == 0)
        {
            return;
        }

        _quadCount = 0;
        QuadVersion++;
    }

    /// <summary>Removes every quad and every placement but the window's.</summary>
    public void Clear()
    {
        ClearQuads();
        _placementCount = 1;
        _placements[0] = UiPlacement.Identity;
        PlacementVersion++;
    }
}
