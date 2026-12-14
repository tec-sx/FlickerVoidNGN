using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// An entity drawn in the Timelines view's preview as the box round its model, as it stands: its binding, its name and the box's
/// eight corners in the world, and its binding's icon.
/// </summary>
public sealed record ShotBox(string Binding, string Name, Vector3[] Corners)
{
    public string Icon { get; init; } = "Entity";
}
