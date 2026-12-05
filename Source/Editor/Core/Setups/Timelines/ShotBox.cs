using System.Numerics;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>An entity drawn in the Timelines view's preview as the box round its model, as it stands: its binding, its name and the box's eight corners in the world.</summary>
public sealed record ShotBox(string Binding, string Name, Vector3[] Corners);
