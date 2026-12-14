using System.Globalization;
using System.Numerics;

namespace FlickerVoid.EditorLegacy.Assets.BlendSpaces;

/// <summary>
/// An example of the built blend space: its clip, its place on the first two axes, and whether it is a copy the build made of
/// one at the back of a direction axis, at its other end.
/// </summary>
public sealed record BlendSpaceExampleRow(int Index, string Name, string Clip, Vector2 Position, bool IsCopy)
{
    public string XText => Position.X.ToString("0.##", CultureInfo.InvariantCulture);

    public string YText => Position.Y.ToString("0.00", CultureInfo.InvariantCulture);
}
