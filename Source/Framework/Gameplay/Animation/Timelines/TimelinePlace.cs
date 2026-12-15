using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A place on a bound entity: where it stands (no place), where it is reached (<c>Reach</c>, its use point turned into its face),
/// a place a finder an extension added knows (as the Character extension's <c>Stand</c>), a joint of its pose, or a named place of
/// its reach row.
/// </summary>
public sealed class TimelinePlace : IAnimationData
{
    /// <summary>The role of the point a character reaches on the entity, its use point or its origin.</summary>
    public const string Reach = "Reach";

    public string Binding = "";

    public string Place = "";

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Binding = reader.ReadString(data, "binding", Binding);
        Place = reader.ReadString(data, "place", Place);
    }
}
